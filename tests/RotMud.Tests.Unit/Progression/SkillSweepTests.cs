using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit.Progression;

/// <summary>
/// The <c>skill_table</c> sweep: every non-spell row is either a verb this suite types or a passive
/// with a written reason, and every verb runs for a character who knows it.
/// </summary>
/// <remarks>
/// <para>
/// The audit that reopened Phase 12 found the skill verbs covered by a handful of cases each, chosen
/// by hand, so a row could sit in the table with nothing exercising it and a handler could throw on
/// an unusual world without anyone noticing until a player found it. This sweep divides the
/// forty-six non-spell rows into the nineteen a player types and the twenty-seven that are applied
/// by the engine, and it keeps the second list honest by writing down why each one is there.
/// </para>
/// <para>
/// Three things keep it from passing by asserting nothing. Every row must appear in exactly one of
/// the two lists, so a new row fails the guard rather than going unlisted. Every verb must resolve to
/// the skill row it names and to a real command, so a renamed verb fails. And every verb row declares
/// the effect it is supposed to have, so <c>bash</c> is not satisfied by any message at all: it is
/// satisfied by a dazed victim.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SkillSweepTests
{
    /// <summary>What a verb owes when the character knows it and the roll goes its way.</summary>
    public enum Effect
    {
        /// <summary>The verb answers, and its own cases elsewhere pin what it does.</summary>
        Answers,

        /// <summary>The victim is left with a stun counter to spend.</summary>
        DazesVictim,

        /// <summary>The victim is blinded.</summary>
        BlindsVictim,

        /// <summary>The victim loses hit points.</summary>
        DamagesVictim,

        /// <summary>The character picks up an affect of their own.</summary>
        AffectsSelf,

        /// <summary>The victim loses the weapon they were holding.</summary>
        DisarmsVictim,

        /// <summary>The weapon in hand takes a poison affect.</summary>
        EnvenomsWeapon,

        /// <summary>The character is moved to the temple.</summary>
        MovesToTemple,

        /// <summary>The character takes over a fight somebody else was losing.</summary>
        TakesOverTheFight,
    }

    /// <summary>The room every verb is typed in.</summary>
    private const int ArenaVnum = 3101;

    /// <summary>
    /// The nineteen rows a player types, with the line typed, whether the character is mid-fight, and
    /// the effect the verb owes.
    /// </summary>
    public static TheoryData<string, string, bool, Effect> Verbs { get; } = new()
    {
        { "backstab", "backstab goblin", false, Effect.DamagesVictim },
        { "bash", "bash", true, Effect.DazesVictim },
        { "berserk", "berserk", true, Effect.AffectsSelf },
        { "circle", "circle", true, Effect.DamagesVictim },
        { "dirt kicking", "dirt", true, Effect.BlindsVictim },
        { "disarm", "disarm", true, Effect.DisarmsVictim },
        { "envenom", "envenom sword", false, Effect.EnvenomsWeapon },
        { "feed", "feed", true, Effect.DamagesVictim },
        { "gouge", "gouge", true, Effect.BlindsVictim },
        { "hide", "hide", false, Effect.AffectsSelf },
        { "kick", "kick", true, Effect.DamagesVictim },
        { "peek", "peek goblin", false, Effect.Answers },
        { "pick lock", "pick sack", false, Effect.Answers },
        { "recall", "recall", false, Effect.MovesToTemple },
        { "rescue", "rescue friend", false, Effect.TakesOverTheFight },
        { "sneak", "sneak", false, Effect.AffectsSelf },
        { "steal", "steal coins goblin", false, Effect.Answers },
        { "track", "track goblin", false, Effect.Answers },
        { "trip", "trip", true, Effect.DazesVictim },
    };

    /// <summary>
    /// The twenty-seven non-spell rows with no verb of their own, each with the reason it has none.
    /// </summary>
    /// <remarks>
    /// The reason matters more than the list. A row belongs here because the engine applies it, not
    /// because nobody wrote a case: the weapon proficiencies scale a swing, the defensive skills answer
    /// one, and the rest are read by a shop, an item, or the tick. A row that gains a command has to
    /// move to <see cref="Verbs"/>, which is what makes this table the sweep's second guard.
    /// </remarks>
    private static readonly Dictionary<string, string> Passives = new(StringComparer.Ordinal)
    {
        ["axe"] = "weapon proficiency: scales a swing made with an axe",
        ["dagger"] = "weapon proficiency: scales a swing made with a dagger",
        ["flail"] = "weapon proficiency: scales a swing made with a flail",
        ["mace"] = "weapon proficiency: scales a swing made with a mace",
        ["polearm"] = "weapon proficiency: scales a swing made with a polearm",
        ["spear"] = "weapon proficiency: scales a swing made with a spear",
        ["sword"] = "weapon proficiency: scales a swing made with a sword",
        ["whip"] = "weapon proficiency: scales a swing made with a whip",
        ["hand to hand"] = "weapon proficiency: scales an unarmed swing",
        ["shield block"] = "defensive: answers an incoming blow, read by check_shield_block",
        ["dodge"] = "defensive: answers an incoming blow, read by check_dodge",
        ["parry"] = "defensive: answers an incoming blow, read by check_parry",
        ["dual wield"] = "defensive: the second weapon's swing, read by multi_hit",
        ["enhanced damage"] = "passive: scales every landed blow, read by one_hit",
        ["second attack"] = "passive: an extra swing, read by multi_hit",
        ["third attack"] = "passive: an extra swing, read by multi_hit",
        ["fourth attack"] = "passive: an extra swing, read by multi_hit",
        ["fifth attack"] = "passive: an extra swing, read by multi_hit",
        ["grip"] = "defensive: keeps a weapon through a disarm, read by do_disarm",
        ["stun"] = "passive: extends a bash or a trip, read by the skill that lands",
        ["fast healing"] = "regeneration: read by the tick, not typed by a player",
        ["meditation"] = "regeneration: read by the tick, not typed by a player",
        ["haggle"] = "shop: read by the price a shopkeeper quotes",
        ["lore"] = "shop: read by the appraise and identify paths",
        ["scrolls"] = "item use: read by recite, not typed by a player",
        ["staves"] = "item use: read by brandish, not typed by a player",
        ["wands"] = "item use: read by zap, not typed by a player",
    };

    /// <summary>
    /// Every non-spell row is either a verb in the theory or a passive with a reason, so a row added
    /// to the table cannot arrive without a decision about it.
    /// </summary>
    [Fact]
    public void EveryNonSpellRowIsAVerbOrADocumentedPassive()
    {
        HashSet<string> verbs = [];
        List<string> unlisted = [];

        foreach (ITheoryDataRow row in Verbs)
        {
            verbs.Add((string)row.GetData()[0]!);
        }

        for (int skill = 1; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.IsSpell(skill))
            {
                continue;
            }

            string name = SkillTable.NameOf(skill).ToString();

            if (verbs.Contains(name) || Passives.ContainsKey(name))
            {
                continue;
            }

            unlisted.Add(name);
        }

        Assert.True(
            unlisted.Count == 0,
            "These non-spell skill rows are neither a verb in the theory nor a documented passive: "
            + string.Join(", ", unlisted));

        Assert.All(Passives, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Value)));
        Assert.Equal(46, verbs.Count + Passives.Count);
    }

    /// <summary>
    /// The passive list is a claim that these rows have no command, and a claim is worth checking.
    /// </summary>
    [Fact]
    public void EveryPassiveNamesNoCommand()
    {
        List<string> named = [];

        foreach (string name in Passives.Keys)
        {
            if (CommandTable.TryResolve(name, trust: 0, characterClass: 0, level: 0, out CommandDef entry))
            {
                named.Add(entry.Name);
            }
        }

        Assert.True(named.Count == 0, "These passives do name a command: " + string.Join(", ", named));
    }

    /// <summary>
    /// Every verb names a row that exists and a command that exists, and the command lets the row's
    /// own minimum position through.
    /// </summary>
    [Fact]
    public void EveryVerbNamesItsSkillRowAndARealCommand()
    {
        foreach (ITheoryDataRow row in Verbs)
        {
            object?[] data = row.GetData();
            string skillName = (string)data[0]!;
            string line = (string)data[1]!;
            int skill = SkillTable.Lookup(skillName);

            Assert.True(skill > 0, $"No skill row is called '{skillName}'.");
            Assert.False(SkillTable.IsSpell(skill), $"'{skillName}' is a spell row and belongs to 12.56.");
            Assert.True(
                CommandTable.TryResolve(Word(line), trust: 0, characterClass: 0, level: 0, out CommandDef entry),
                $"'{line}' does not resolve to a command.");

            Assert.True(
                entry.Position <= SkillTable.MinimumPositionOf(skill),
                $"'{skillName}' needs position {SkillTable.MinimumPositionOf(skill)} but '{entry.Name}' is gated at {entry.Position}.");
        }
    }

    /// <summary>
    /// Every verb answers with text for a character who knows it at the level their class teaches it,
    /// and the effect the row declares is the effect it has.
    /// </summary>
    /// <param name="skillName">Skill row.</param>
    /// <param name="line">Line a player types.</param>
    /// <param name="engaged">Whether the character is already fighting.</param>
    /// <param name="effect">What the verb owes.</param>
    [Theory]
    [MemberData(nameof(Verbs))]
    public void EveryVerbAnswersAndLeavesItsMark(
        string skillName,
        string line,
        bool engaged,
        Effect effect)
    {
        int skill = SkillTable.Lookup(skillName);
        Arena arena = new(skillName, engaged);

        Assert.Equal(100, CombatMath.SkillPercent(arena.Actor, skill));

        string text = arena.Run(line);

        Assert.False(string.IsNullOrWhiteSpace(text), $"'{line}' answered with nothing.");

        switch (effect)
        {
            case Effect.Answers:
                break;
            case Effect.DazesVictim:
                Assert.True(arena.Goblin.Daze > 0, $"'{line}' left the victim undazed: {text}");
                break;
            case Effect.BlindsVictim:
                Assert.True(
                    (arena.Goblin.AffectedBy & AffectedBy.Blind) != 0,
                    $"'{line}' did not blind the victim: {text}");
                break;
            case Effect.DamagesVictim:
                Assert.True(
                    arena.Goblin.Vitals.Hit < arena.Goblin.Vitals.MaxHit,
                    $"'{line}' did not hurt the victim: {text}");
                break;
            case Effect.AffectsSelf:
                Assert.NotEqual(0UL, (ulong)arena.Actor.AffectedBy);
                break;
            case Effect.DisarmsVictim:
                Assert.True(arena.Goblin.GetEquipment(WearSlots.Wield) is null, $"not disarmed: {text}");
                break;
            case Effect.EnvenomsWeapon:
                Assert.NotEmpty(arena.Actor.GetEquipment(WearSlots.Wield)!.Affects);
                break;
            case Effect.MovesToTemple:
                Assert.Equal(RoomVnums.Temple, arena.Actor.InRoom?.Vnum);
                break;
            case Effect.TakesOverTheFight:
                Assert.Same(arena.Ogre, arena.Actor.Fighting);
                break;
        }
    }

    /// <summary>
    /// A character one level below the one their class learns the skill at has no chance, and the verb
    /// refuses without touching anybody.
    /// </summary>
    /// <param name="skillName">Skill row.</param>
    /// <param name="line">Line a player types.</param>
    /// <param name="engaged">Whether the character is already fighting.</param>
    /// <param name="effect">Unused; the data is shared with the case above.</param>
    [Theory]
    [MemberData(nameof(Verbs))]
    public void EveryVerbIsRefusedBelowItsLearningLevel(
        string skillName,
        string line,
        bool engaged,
        Effect effect)
    {
        _ = effect;

        int skill = SkillTable.Lookup(skillName);
        int below = SkillTable.LevelOf(skill, LearningClass(skill)) - 1;
        Arena arena = new(skillName, engaged, level: below);

        Assert.Equal(0, CombatMath.SkillPercent(arena.Actor, skill));

        int hit = arena.Goblin.Vitals.Hit;
        string text = arena.Run(line);

        Assert.False(string.IsNullOrWhiteSpace(text), $"'{line}' answered with nothing at level {below}.");
        Assert.Equal(hit, arena.Goblin.Vitals.Hit);
        Assert.Equal(0, arena.Goblin.Daze);
        Assert.Equal(AffectedBy.None, arena.Goblin.AffectedBy);
    }

    /// <summary>
    /// One position below the row's own requirement, the interpreter refuses before the handler runs.
    /// </summary>
    /// <param name="skillName">Skill row.</param>
    /// <param name="line">Line a player types.</param>
    /// <param name="engaged">Whether the character is already fighting.</param>
    /// <param name="effect">Unused; the data is shared with the case above.</param>
    [Theory]
    [MemberData(nameof(Verbs))]
    public void EveryVerbIsRefusedOnePositionShort(
        string skillName,
        string line,
        bool engaged,
        Effect effect)
    {
        _ = effect;

        Assert.True(
            CommandTable.TryResolve(Word(line), trust: 0, characterClass: 0, level: 0, out CommandDef entry),
            $"'{line}' does not resolve to a command.");

        Arena arena = new(skillName, engaged);

        arena.Actor.Position = entry.Position - 1;
        string text = arena.Run(line);

        Assert.Contains(Refusal(entry.Position - 1), text, StringComparison.Ordinal);
        Assert.Equal(entry.Position - 1, arena.Actor.Position);
        Assert.Same(arena.Home, arena.Actor.InRoom);
    }

    /// <summary>
    /// The first-letter buckets still answer every full name, every one-short prefix the way an
    /// unbucketed scan would, and refuse an ambiguous prefix.
    /// </summary>
    [Fact]
    public void LookupAnswersEveryNameAndPrefixThroughItsBucket()
    {
        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            ReadOnlySpan<char> name = SkillTable.NameOf(skill);

            Assert.False(name.IsEmpty);
            Assert.Equal(skill, SkillTable.Lookup(name));
            Assert.Equal(skill, SkillTable.Lookup(name.ToString().ToUpperInvariant()));

            if (name.Length < 2)
            {
                continue;
            }

            ReadOnlySpan<char> prefix = name[..^1];
            int exact = FirstExactMatch(prefix);
            int expected = exact >= 0
                ? exact
                : CountPrefixMatches(prefix, out int only) == 1 ? only : -1;

            Assert.Equal(expected, SkillTable.Lookup(prefix));
        }

        // fireball, fireproof, and fireshield share the prefix, and no row is named "fire".
        Assert.Equal(-1, SkillTable.Lookup("fire"));
    }

    /// <summary>The spell lookup uses the same bucket, including its fallback to the first match.</summary>
    [Fact]
    public void FindSpellScansTheSameBucketAsLookup()
    {
        Arena arena = new("fireball", engaged: false);

        Assert.Equal(SkillTable.Lookup("fireb"), SkillTable.FindSpell("fireb", arena.Actor));

        // "fire" names no row, so Lookup refuses it and FindSpell keeps its first prefix match.
        Assert.Equal(-1, SkillTable.Lookup("fire"));
        Assert.Equal(SkillTable.Lookup("fireball"), SkillTable.FindSpell("fire", arena.Actor));
    }

    /// <summary>The row whose name exactly equals a word, or -1 when no row does.</summary>
    private static int FirstExactMatch(ReadOnlySpan<char> word)
    {
        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.NameOf(skill).Equals(word, StringComparison.OrdinalIgnoreCase))
            {
                return skill;
            }
        }

        return -1;
    }

    /// <summary>How many names start with a prefix, and the first of them.</summary>
    private static int CountPrefixMatches(ReadOnlySpan<char> prefix, out int only)
    {
        int count = 0;
        only = -1;

        for (int skill = 0; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.NameOf(skill).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                if (count == 0)
                {
                    only = skill;
                }

                count++;
            }
        }

        return count;
    }

    /// <summary>The line the interpreter sends for a position, the <c>WritePositionRefusal</c> table.</summary>
    /// <param name="position">Position the character is in.</param>
    /// <returns>The refusal line, or an empty string for a position that is never refused.</returns>
    private static string Refusal(int position) => position switch
    {
        Positions.Dead => "Lie still; you are DEAD.",
        Positions.Mortal or Positions.Incap => "You are hurt far too bad for that.",
        Positions.Stunned => "You are too stunned to do that.",
        Positions.Sleeping => "In your dreams, or what?",
        Positions.Resting => "Nah... You feel too relaxed...",
        Positions.Sitting => "Better stand up first.",
        Positions.Fighting => "No way!  You are still fighting!",
        _ => "",
    };

    /// <summary>The command word of a line, which is what the table resolves.</summary>
    private static string Word(string line)
    {
        int end = line.IndexOf(' ');

        return end < 0 ? line : line[..end];
    }

    /// <summary>The class whose table teaches a skill at the lowest level, or 0 when nobody learns it.</summary>
    private static int LearningClass(int skill)
    {
        int best = 0;
        int bestLevel = int.MaxValue;

        for (int cls = 0; cls < SkillTable.ClassCount; cls++)
        {
            int level = SkillTable.LevelOf(skill, cls);

            if (level < bestLevel)
            {
                bestLevel = level;
                best = cls;
            }
        }

        return best;
    }

    /// <summary>
    /// The room a verb is typed in: a temple for <c>recall</c> to reach, an arena with a goblin to
    /// fight or rob, a friend already losing a fight to an ogre, and a locked sack to pick.
    /// </summary>
    private sealed class Arena
    {
        public Arena(string skillName, bool engaged, int? level = null)
        {
            int skill = SkillTable.Lookup(skillName);
            int actorClass = LearningClass(skill);
            int actorLevel = level ?? Math.Max(20, SkillTable.LevelOf(skill, actorClass) + 5);

            MudWorld world = CommandFixtures.CreateWorld(
                CommandFixtures.CreateRoomData(RoomVnums.Temple),
                CommandFixtures.CreateRoomData(ArenaVnum),
                CommandFixtures.CreateRoomData(ArenaVnum + 1));

            World = world;
            Home = world.GetRoom(ArenaVnum)!;
            Room here = Home;

            Actor = CommandFixtures.CreatePlayer(world, "Tester", here, level: actorLevel);
            Actor.Class = actorClass;
            Actor.PermStats = [13, 13, 13, 13, 13];
            Actor.ArmorClass = [100, 100, 100, 100];
            Actor.Vitals.MaxHit = 1000;
            Actor.Vitals.Hit = 1000;
            Actor.SetLearned(skill, 100);

            GameObject sword = Weapon(world, 3110);

            Actor.AddCarried(sword);
            Actor.Wear(sword, WearSlots.Wield);

            // A trained hand with the weapon in it, because the disarm and swing arithmetic read the
            // weapon skill rather than the skill being swept.
            Actor.SetLearned(CombatMath.WeaponSkillSlot(Actor), 100);

            GameObject sack = new(new ObjectData
            {
                Vnum = 5401,
                Name = "sack",
                ShortDescription = "a sack",
                Description = "",
                ItemType = ItemTypes.Container,
                WearFlags = WearFlags.Take,
                Value =
                [
                    100,
                    ContainerFlags.Closeable | ContainerFlags.Closed | ContainerFlags.Locked,
                    7777,
                    100,
                    100,
                ],
            });

            world.AddGameObject(sack);
            Actor.AddCarried(sack);

            Goblin = CommandFixtures.CreateMobile(world, "goblin", "the goblin", here);
            Goblin.Level = 20;
            Goblin.ArmorClass = [100, 100, 100, 100];
            Goblin.Vitals.MaxHit = 1000;
            Goblin.Vitals.Hit = 1000;

            GameObject club = Weapon(world, 3111);

            Goblin.AddCarried(club);
            Goblin.Wear(club, WearSlots.Wield);

            Friend = CommandFixtures.CreatePlayer(world, "friend", here, level: 20);
            Friend.ArmorClass = [100, 100, 100, 100];
            Friend.Vitals.MaxHit = 1000;
            Friend.Vitals.Hit = 1000;
            Friend.Leader = Actor;

            Ogre = CommandFixtures.CreateMobile(world, "ogre", "the ogre", here);
            Ogre.Level = 20;
            Ogre.ArmorClass = [100, 100, 100, 100];
            Ogre.Vitals.MaxHit = 1000;
            Ogre.Vitals.Hit = 1000;

            Ogre.StartFighting(Friend);
            Friend.StartFighting(Ogre);

            if (engaged)
            {
                Actor.StartFighting(Goblin);
                Goblin.StartFighting(Actor);
            }
        }

        public MudWorld World { get; }

        public Room Home { get; }

        public Character Actor { get; }

        public Character Goblin { get; }

        public Character Friend { get; }

        public Character Ogre { get; }

        public RecordingSink Sink { get; } = new();

        public string Run(string line)
        {
            // Nineteen is the roll that lands: a five bit draw of zero is a guaranteed miss, so a
            // scripted zero would leave every attacking verb reporting a miss.
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(19));

            new Interpreter().Execute(context, line);

            return ColourText.Plain(Sink.TextFor(Actor));
        }

        private static GameObject Weapon(MudWorld world, int vnum)
        {
            GameObject weapon = new(new ObjectData
            {
                Vnum = vnum,
                Name = "sword",
                ShortDescription = "a sword",
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Value = [3, 1, 6, 1, 0],
                NewFormat = true,
            });

            world.AddGameObject(weapon);
            return weapon;
        }
    }
}
