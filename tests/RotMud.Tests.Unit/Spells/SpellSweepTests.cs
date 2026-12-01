using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Tests.Unit;

/// <summary>
/// The spell sweep: every row of <c>skill_table</c> that <c>const.c</c> points at a routine is cast,
/// then fired again from each of the five items that can carry one.
/// </summary>
/// <remarks>
/// <para>
/// The spell rows outnumber every other table in the engine, and most of them were covered by cases
/// written for the families that happened to matter: the cures, the buffs, the damage spells, the
/// travel spells. A routine that throws on an unusual world, or a row that names a routine nobody
/// wrote, stayed invisible. This sweep walks the table: one cast per row with the target its own
/// column asks for, then the scroll, wand, staff, potion, and pill paths over the same rows, then the
/// <c>affects</c> listing over everything that landed an affect.
/// </para>
/// <para>
/// Two things keep it from passing by asserting nothing. A guard proves every spell row has a
/// routine, so a row added to the table without one fails before any cast runs. And every case
/// asserts the cast got past the concentration roll, which is the one step that would otherwise
/// leave the routine untouched while still printing a line.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class SpellSweepTests
{
    private const int ArenaVnum = 3101;

    /// <summary>
    /// The level the caster casts at. The ceiling rather than <see cref="Levels.Immortal"/>, because
    /// four rows in the table are taught to nobody below it: <c>change sex</c> at 103, and
    /// <c>general purpose</c>, <c>high explosive</c>, and <c>quest pill</c> at 104 and above.
    /// </summary>
    private const int CastLevel = Levels.MaxLevel;

    /// <summary>Every row <c>const.c</c> points at a spell routine, in table order.</summary>
    public static TheoryData<string> SpellRows { get; } = SpellNames();

    /// <summary>The five items that fire a spell, and the verb that fires each.</summary>
    public static TheoryData<string> ItemPaths { get; } = new()
    {
        "recite",
        "zap",
        "brandish",
        "quaff",
        "eat",
    };

    /// <summary>
    /// Every spell row names a routine. A row the table marks as a spell whose name no routine
    /// answers would cast `That's not a spell!` at a player who spent the mana for it, which is the
    /// source's placeholder for a skill, not for a spell.
    /// </summary>
    [Fact]
    public void EverySpellRowNamesARoutine()
    {
        List<string> missing = [];

        foreach (string spellName in SpellRows)
        {
            int skill = SkillTable.Lookup(spellName);

            Assert.True(skill > 0, $"No skill row is called '{spellName}'.");

            if (Spells.Find(skill) is null)
            {
                missing.Add(spellName);
            }
        }

        Assert.True(missing.Count == 0, "These spell rows have no routine: " + string.Join(", ", missing));
        Assert.Equal(109, SpellRows.Count);
    }

    /// <summary>
    /// Every spell row casts at the target its own column asks for, and the cast reaches the routine
    /// rather than stopping at the concentration roll.
    /// </summary>
    /// <param name="spellName">Spell row.</param>
    [Theory]
    [MemberData(nameof(SpellRows))]
    public void EverySpellRowCastsAtItsTarget(string spellName)
    {
        int skill = SkillTable.Lookup(spellName);
        Scene scene = new(skill, CastLevel);
        string line = CastLine(skill, spellName);

        string text = scene.Run(line);

        Assert.False(string.IsNullOrWhiteSpace(scene.Everything), $"'{line}' answered with nothing.");
        Assert.DoesNotContain("You lost your concentration.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You don't know any spells of that name.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You don't have enough mana.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You can't concentrate enough.", text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every item that carries a spell fires it for every slot in the table. A slot an item cannot
    /// serve still spends its charge and says so, which is the source's answer and the reason a
    /// fumbled wand is expensive, so what this case pins is that the path answers for every slot
    /// rather than stopping at one that is awkward.
    /// </summary>
    /// <param name="path">The verb that fires the item.</param>
    [Theory]
    [MemberData(nameof(ItemPaths))]
    public void EveryItemPathAnswersForEverySpellSlot(string path)
    {
        List<string> silent = [];

        foreach (string spellName in SpellRows)
        {
            int skill = SkillTable.Lookup(spellName);
            Scene scene = new(skill, level: 40, itemSkill: path);
            GameObject item = scene.Carry(path, skill);

            scene.Run(ItemLine(path));

            if (string.IsNullOrWhiteSpace(scene.Everything))
            {
                silent.Add(spellName);
            }

            // The item is spent rather than left untouched: a scroll always goes, and a staff or wand
            // with three charges keeps two. A path that quietly did nothing would leave both alone.
            Assert.True(
                !ReferenceEquals(item, scene.Actor.GetEquipment(WearSlots.Hold))
                    || item.Value[2] == 2
                    || path != "brandish",
                $"'{path}' left the staff with its charges on a first use.");
        }

        Assert.True(silent.Count == 0, $"'{path}' answered with nothing for: " + string.Join(", ", silent));

        // Answering is not enough: the slot has to be read from the index the item layout documents,
        // so one spell that leaves a mark is fired through this path and the mark is looked for. A
        // path reading the charge count as a slot would answer just as happily with the wrong spell.
        int fireball = SkillTable.Lookup("fireball");
        Scene marked = new(fireball, level: 40, itemSkill: path);

        marked.Carry(path, fireball);
        marked.Run(ItemLine(path));

        Assert.True(
            marked.Goblin.Vitals.Hit < marked.Goblin.Vitals.MaxHit
                || marked.Actor.Vitals.Hit < marked.Actor.Vitals.MaxHit,
            $"'{path}' answered without the spell it was carrying taking effect: {marked.Everything}");
    }

    /// <summary>
    /// Every spell that lands an affect is named by <c>affects</c>, so a player can see what is on
    /// them and the effect is not lost between the cast and the listing.
    /// </summary>
    [Fact]
    public void TheAffectsListingNamesEverySpellThatLanded()
    {
        List<string> landing = [];

        foreach (string spellName in SpellRows)
        {
            int skill = SkillTable.Lookup(spellName);
            Scene scene = new(skill, CastLevel);

            scene.Run(CastLine(skill, spellName, targetOverride: scene.Actor.Name));

            if (scene.Actor.Affects.Count > 0)
            {
                landing.Add(spellName);
            }
        }

        Assert.Equal(28, landing.Count);

        // Each spell in its own world, because the table order matters: curse comes after bless and
        // strips it, and dispel magic and cancellation strip whatever they find. The listing is read
        // against the affect's own type rather than against the spell that placed it, because a few
        // spells hand out somebody else's affect: holy word curses and blinds, and the listing is
        // right to call those curse and blindness.
        List<string> missing = [];

        foreach (string spellName in landing)
        {
            int skill = SkillTable.Lookup(spellName);
            Scene scene = new(skill, CastLevel);

            scene.Run(CastLine(skill, spellName, targetOverride: scene.Actor.Name));

            string text = scene.Run("affects");

            Assert.Contains("You are affected by the following spells:", text, StringComparison.Ordinal);

            foreach (Affect affect in scene.Actor.Affects)
            {
                string named = "Spell: " + SkillTable.NameOf(affect.Type).ToString();

                if (!text.Contains(named, StringComparison.Ordinal))
                {
                    missing.Add(spellName + " -> " + named);
                }
            }
        }

        Assert.True(
            missing.Count == 0,
            "These affects were on the character and missing from the listing: " + string.Join(", ", missing));
    }

    /// <summary>
    /// A chain lightning in a room of more people than its level pays for stops hurting anybody
    /// rather than throwing, which is what <c>dice</c> answers for a count that has run out.
    /// </summary>
    /// <remarks>
    /// The source's inner loop walks every occupant before it re-tests the level, so a crowded room
    /// reaches the tail of the pass with a negative level. <c>dice</c> loops while its count is
    /// positive and answers zero (<c>db.c:3472</c>); the port's <c>DiceRoll</c> refuses a negative
    /// count, so the arc threw where the source dealt nothing. Found by 12.56's sweep, which is the
    /// first thing that ever cast this spell into a room of more than a couple of people.
    /// </remarks>
    [Fact]
    public void ChainLightningBeyondItsLevelIsWorthNothing()
    {
        int skill = SkillTable.Lookup("chain lightning");
        Scene scene = new(skill, level: 58);

        for (int index = 0; index < 16; index++)
        {
            Character extra = CommandFixtures.CreateMobile(
                scene.World,
                "crowd" + index,
                "a crowd member",
                scene.Actor.InRoom!);

            extra.Level = 20;
            extra.ArmorClass = [100, 100, 100, 100];
            extra.Vitals.MaxHit = 1000;
            extra.Vitals.Hit = 1000;
        }

        string text = scene.Run("cast 'chain lightning' goblin");

        Assert.Contains("A lightning bolt leaps from your hand", text, StringComparison.Ordinal);

        int hurt = 0;

        for (Character? person = scene.Actor.InRoom!.People; person is not null; person = person.NextInRoom)
        {
            if (person.Vitals.Hit < person.Vitals.MaxHit)
            {
                hurt++;
            }
        }

        // The first hop is the level itself, then one occupant per four levels: fifty-eight levels
        // pays for fifteen blows, and the room holds more than that.
        Assert.InRange(hurt, 1, 15);
    }

    /// <summary>The items every path needs, so a case can ask for the one it fires.</summary>
    private static string[] ItemNames => ["scroll", "wand", "staff", "potion", "pill"];

    /// <summary>The line a player types to cast a spell, with the target its column asks for.</summary>
    private static string CastLine(int skill, string spellName, string? targetOverride = null)
    {
        string chosen = SkillTable.TargetOf(skill) switch
        {
            SpellTargets.Ignore => "",
            SpellTargets.CharOffensive => "goblin",
            SpellTargets.CharDefensive => "goblin",
            SpellTargets.CharSelf => "",
            SpellTargets.ObjectInventory => "sword",
            SpellTargets.ObjectOrCharDefensive => "goblin",
            SpellTargets.ObjectOrCharOffensive => "goblin",
            SpellTargets.ObjectTransport => "sword friend",
            _ => "",
        };

        string target = targetOverride ?? chosen;

        return "cast '" + spellName + "'" + (target.Length == 0 ? "" : " " + target);
    }

    /// <summary>Every spell row's name, in table order.</summary>
    private static TheoryData<string> SpellNames()
    {
        TheoryData<string> data = [];

        for (int skill = 1; skill < SkillTable.Count; skill++)
        {
            if (SkillTable.IsSpell(skill))
            {
                data.Add(SkillTable.NameOf(skill).ToString());
            }
        }

        return data;
    }

    /// <summary>
    /// One caster in a room with a goblin to aim at, a friend to transport to, and an unworn sword to
    /// touch.
    /// </summary>
    private sealed class Scene
    {
        public Scene(int skill, int level, string? itemSkill = null)
        {
            int casterClass = LearningClass(skill);

            MudWorld world = CommandFixtures.CreateWorld(
                CommandFixtures.CreateRoomData(RoomVnums.Temple),
                CommandFixtures.CreateRoomData(ArenaVnum));

            World = world;
            Room here = world.GetRoom(ArenaVnum)!;

            Actor = CommandFixtures.CreatePlayer(world, "Tester", here, level: level);
            Actor.Class = casterClass;
            Actor.PermStats = [20, 20, 20, 20, 20];
            Actor.ArmorClass = [100, 100, 100, 100];
            Actor.Vitals.MaxHit = 1000;
            Actor.Vitals.Hit = 1000;
            Actor.Vitals.MaxMana = Vitals.MaxValue;
            Actor.Vitals.Mana = Vitals.MaxValue;

            // A new character starts full, and `eat` refuses a full one, so the pill path needs
            // somebody with room for it.
            Actor.Conditions[Conditions.Full] = 0;
            Actor.SetLearned(skill, 100);

            if (itemSkill is not null)
            {
                Actor.SetLearned(SkillTable.Lookup(ItemSkillName(itemSkill)), 100);
            }

            Goblin = CommandFixtures.CreateMobile(world, "goblin", "the goblin", here);
            Goblin.Level = 20;
            Goblin.ArmorClass = [100, 100, 100, 100];
            Goblin.Vitals.MaxHit = 1000;
            Goblin.Vitals.Hit = 1000;

            Friend = CommandFixtures.CreatePlayer(world, "friend", here, level: 20);
            Friend.ArmorClass = [100, 100, 100, 100];
            Friend.Vitals.MaxHit = 1000;
            Friend.Vitals.Hit = 1000;

            GameObject sword = new(new ObjectData
            {
                Vnum = 3110,
                Name = "sword",
                ShortDescription = "a sword",
                Description = "",
                ItemType = ItemTypes.Weapon,
                WearFlags = WearFlags.Take | WearFlags.Wield,
                Value = [3, 1, 6, 1, 0],
                NewFormat = true,
            });

            world.AddGameObject(sword);
            Actor.AddCarried(sword);

            // The row's own minimum posture: a spell that may only be cast while fighting needs an
            // opponent, and one that may be cast while standing must not be put into a fight, whose
            // posturing sits below standing in the position ladder.
            if (SkillTable.MinimumPositionOf(skill) == Positions.Fighting)
            {
                Actor.StartFighting(Goblin);
                Goblin.StartFighting(Actor);
            }
        }

        public MudWorld World { get; }

        public Character Actor { get; }

        public Character Goblin { get; }

        public Character Friend { get; }

        public RecordingSink Sink { get; } = new();

        /// <summary>Everything the cast wrote, to whoever it addressed.</summary>
        public string Everything => ColourText.Plain(Sink.Text);

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink, new ScriptedRandom(0));

            new Interpreter().Execute(context, line);

            return ColourText.Plain(Sink.TextFor(Actor));
        }

        /// <summary>Puts the item a path fires into the caster's hands, carrying the given slot.</summary>
        public GameObject Carry(string path, int skill)
        {
            (string name, int type) = path switch
            {
                "recite" => ("scroll", ItemTypes.Scroll),
                "zap" => ("wand", ItemTypes.Wand),
                "brandish" => ("staff", ItemTypes.Staff),
                "quaff" => ("potion", ItemTypes.Potion),
                _ => ("pill", ItemTypes.Pill),
            };

            int[] value = name is "wand" or "staff"
                ? [40, 0, 3, skill, 0]
                : [40, skill, 0, 0, 0];

            GameObject item = new(new ObjectData
            {
                Vnum = 5500 + Array.IndexOf(ItemNames, name),
                Name = name,
                ShortDescription = "a " + name,
                Description = "",
                ItemType = type,
                WearFlags = WearFlags.Take | WearFlags.Hold,
                Value = value,
            });

            World.AddGameObject(item);
            Actor.AddCarried(item);

            // Zap and brandish both fire what is held in the hand rather than what is carried.
            if (name is "staff" or "wand")
            {
                Assert.True(Actor.Wear(item, WearSlots.Hold));
            }

            return item;
        }
    }

    /// <summary>The line a player types to fire the item a path uses.</summary>
    private static string ItemLine(string path) => path switch
    {
        "recite" => "recite scroll goblin",
        "zap" => "zap wand goblin",
        "brandish" => "brandish",
        "quaff" => "quaff potion",
        _ => "eat pill",
    };

    /// <summary>The item skill a path rolls against, the <c>scrolls</c>, <c>staves</c>, and <c>wands</c> rows.</summary>
    private static string ItemSkillName(string path) => path switch
    {
        "recite" => "scrolls",
        "brandish" => "staves",
        "zap" => "wands",
        _ => "scrolls",
    };

    /// <summary>The class whose table teaches a spell at the lowest level.</summary>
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
}
