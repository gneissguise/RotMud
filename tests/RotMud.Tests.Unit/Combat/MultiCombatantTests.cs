using System.Diagnostics;
using System.Globalization;
using System.Text;
using RotMud.Commands.Combat;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Loop;

namespace RotMud.Tests.Unit.Combat;

/// <summary>
/// Fights at the size a busy evening reaches: four grouped players against four mobiles for
/// hundreds of rounds, and the loop cadence that drives them.
/// </summary>
/// <remarks>
/// <para>
/// Every existing combat case is a bout: one attacker, one victim, one round. That shape proves the
/// arithmetic and says nothing about what hundreds of rounds do to the world's collections, which is
/// where the engine's cyclic graph is actually tested. A round walks the world list, can kill a
/// mobile out of it, clears two back-pointers, splits an award across a group, and moves a body and
/// its belongings; repeating that two hundred times is the exercise those steps get.
/// </para>
/// <para>
/// The generator is a seeded <see cref="Random"/> rather than a scripted answer, so the run has to
/// stay coherent whatever the rolls are. The digest case is what makes that a statement instead of a
/// hope: the same seed has to replay the same battle, and a different seed has to diverge.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class MultiCombatantTests
{
    private const int Arena = 3001;

    private static readonly TimeSpan Ceiling = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Two hundred rounds of four against four: every fighter is hit, nobody is lost, and every
    /// pairing still points at a character in the room.
    /// </summary>
    /// <remarks>
    /// The hit pools are deep enough that the case is about the rounds rather than the deaths, so a
    /// fighter that stops swinging shows up as full hit points and not as a missing corpse.
    /// </remarks>
    [Fact]
    public void FourAgainstFour_TwoHundredRoundsReachEveryFighter()
    {
        (MudWorld world, List<Character> players, List<Character> mobs) = WarParty(hit: 30_000);
        Fight fight = new(world, new RecordingSink(), new Random(20261130));

        Stopwatch elapsed = Stopwatch.StartNew();

        for (int round = 0; round < 200; round++)
        {
            fight.ViolenceUpdate();
        }

        elapsed.Stop();

        foreach (Character player in players)
        {
            Assert.True(player.Vitals.Hit < player.Vitals.MaxHit, $"{player.Name} was never struck.");
            Assert.Contains(player.Fighting, mobs);
            Assert.Same(player, player.Fighting!.Fighting);
        }

        foreach (Character mob in mobs)
        {
            Assert.True(mob.Vitals.Hit < mob.Vitals.MaxHit, $"{mob.Name} was never struck.");
            Assert.Contains(mob.Fighting, players);
            Assert.Same(mob, mob.Fighting!.Fighting);
        }

        Assert.Equal(8, world.Characters.Count);
        Assert.Equal(8, Roommates(world.GetRoom(Arena)!));
        Assert.True(elapsed.Elapsed < Ceiling, $"Two hundred rounds took {elapsed.Elapsed}.");
    }

    /// <summary>
    /// A death in the middle of the battle takes the body out of the world and leaves no pointer
    /// behind on either side, while the other three fights carry on untouched.
    /// </summary>
    /// <remarks>
    /// The two pointers are read on the round the body falls, not after two hundred rounds, because
    /// a pair that is left pointing at a corpse is repaired by the next round's "opponent left the
    /// room" check. Reading the end state only would pass with the death path's own clear removed.
    /// </remarks>
    [Fact]
    public void FourAgainstFour_ACasualtyLeavesNoDanglingPointer()
    {
        (MudWorld world, List<Character> players, List<Character> mobs) = WarParty(hit: 400);
        Character doomed = mobs[3];
        Character killer = players[3];

        doomed.Vitals.Hit = 1;

        Fight fight = new(world, new RecordingSink(), new Random(7));
        bool died = false;

        for (int round = 0; round < 200 && !died; round++)
        {
            fight.ViolenceUpdate();
            died = doomed.Position == Positions.Dead;
        }

        Assert.True(died, "The doomed mobile survived two hundred rounds.");
        Assert.DoesNotContain(doomed, world.Characters);
        Assert.Null(doomed.Fighting);
        Assert.Null(killer.Fighting);

        for (int round = 0; round < 200; round++)
        {
            fight.ViolenceUpdate();
        }

        Assert.Equal(7, world.Characters.Count);

        // The victim's opponent is the only one whose fight a death can end, and every other
        // character has to still point at somebody who is both alive and in the room.
        foreach (Character character in world.Characters)
        {
            if (character.Fighting is Character opponent)
            {
                Assert.Contains(opponent, world.Characters);
                Assert.Same(character.InRoom, opponent.InRoom);
            }

            if (character.Leader is Character leader)
            {
                Assert.Contains(leader, world.Characters);
            }
        }

        _ = players;
    }

    /// <summary>
    /// A round is owed on the first pulse and once every twelve after it, read through the real
    /// combat handler on the real loop rather than through a counter.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>FakeTimerTests</c> proves the phase cadence with a recording handler. This case proves the
    /// engine is what that phase runs, which is the wiring as well as the interval.
    /// </para>
    /// <para>
    /// The first round arriving on the very first pulse is the source's own behaviour rather than an
    /// accident: the counters in <c>update_handler</c> are static zeroes, each is pre-decremented, so
    /// every phase fires immediately and then once per period.
    /// </para>
    /// </remarks>
    [Fact]
    public void RoundsAdvanceOncePerViolencePeriod()
    {
        (MudWorld world, Character _, Character mobile) = Bout();
        CombatHandler combat = new(world, new RecordingSink(), new ScriptedRandom(19));
        GameLoop loop = new(world, handlers: [combat]);
        int start = mobile.Vitals.Hit;

        Assert.Equal(PulsePhase.Violence, combat.Phase);

        loop.Step();

        int afterFirstRound = mobile.Vitals.Hit;

        Assert.True(afterFirstRound < start, "The first pulse owed a round and did not run one.");

        // Eleven more pulses are one short of the period, and none of them may swing.
        for (int pulse = 0; pulse < Fight.PulseViolence - 1; pulse++)
        {
            loop.Step();
        }

        Assert.Equal(afterFirstRound, mobile.Vitals.Hit);

        loop.Step();

        Assert.True(mobile.Vitals.Hit < afterFirstRound, "The second period did not run a round.");
    }

    /// <summary>
    /// The group award is divided by the group's level total, so a member of four takes home a
    /// fraction of what the same kill pays one character alone.
    /// </summary>
    /// <remarks>
    /// The scripted generator answers the low end of every range, which is what makes four equal
    /// members get equal awards: <c>xp_compute</c> rolls each member's award from a range, so an
    /// unscripted generator would leave the comparison at "roughly".
    /// </remarks>
    [Fact]
    public void TheGroupAwardIsDividedByTheGroupsLevelTotal()
    {
        List<long> grouped = KillAward(groupOfFour: true);
        List<long> alone = KillAward(groupOfFour: false);

        Assert.Equal(4, grouped.Count);
        Assert.All(grouped, award => Assert.True(award > 0));
        Assert.Single(alone);
        Assert.All(grouped, award => Assert.True(award < alone[0], $"{award} against {alone[0]} alone."));
        Assert.Single(grouped.Distinct());
    }

    /// <summary>
    /// Loot lands in the body's corpse, which is where the next character finds it.
    /// </summary>
    [Fact]
    public void ACorpseHoldsWhatTheBodyCarried()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 20);
        Character mobile = CommandFixtures.CreateMobile(world, "goblin", "the goblin", room);

        world.AddObjectPrototype(new ObjectData
        {
            Vnum = ObjectVnums.CorpseNpc,
            Name = "corpse",
            ShortDescription = "the corpse of %s",
            Description = "The corpse of %s is lying here.",
            ItemType = ItemTypes.CorpseNpc,
            WearFlags = WearFlags.Take,
        });

        GameObject rock = new(new ObjectData
        {
            Vnum = 3120,
            Name = "rock",
            ShortDescription = "a rock",
            Description = "",
            WearFlags = WearFlags.Take,
        });

        world.AddGameObject(rock);
        mobile.AddCarried(rock);
        mobile.Vitals.MaxHit = 100;
        mobile.Vitals.Hit = 1;

        new Fight(world, new RecordingSink(), new ScriptedRandom(19))
            .Damage(player, mobile, 20, AttackTable.TypeHit, DamageClass.Slash, true);

        GameObject? corpse = null;

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            if (item.ItemType == ItemTypes.CorpseNpc)
            {
                corpse = item;
            }
        }

        Assert.NotNull(corpse);
        Assert.Same(rock, corpse.Contains);
        Assert.Equal("the corpse of the goblin", corpse.ShortDescription);
        Assert.Null(mobile.InRoom);
    }

    /// <summary>
    /// A thousand rounds replay exactly from the same seed and diverge from another one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The digest carries hit points, positions, opponents, experience, and what is left in the room,
    /// so it moves when anything the fight actually does moves. Two comparisons say so: the same seed
    /// replays the same battle, a different seed diverges, and a battle fought with different weapons
    /// diverges as well, which is what proves the line is reading the damage rather than only the
    /// sequence of rolls.
    /// </para>
    /// <para>
    /// The rehearsal also reports how many fighters were still engaged at the end, because a contest
    /// that collapsed into four resting characters would replay just as exactly and would be pinning
    /// nothing.
    /// </para>
    /// </remarks>
    [Fact]
    public void AThousandRoundsAreTheSameBattleTwice()
    {
        (string first, int engaged) = Rehearsal(seed: 4242, rounds: 1_000);
        (string second, int _) = Rehearsal(seed: 4242, rounds: 1_000);
        (string otherSeed, int _) = Rehearsal(seed: 4243, rounds: 1_000);
        (string unarmed, int _) = Rehearsal(seed: 4242, rounds: 1_000, armed: false);

        Assert.Equal(8, engaged);
        Assert.Equal(first, second);
        Assert.NotEqual(first, otherSeed);
        Assert.NotEqual(first, unarmed);
    }

    /// <summary>A parry turns a landed blow into a miss and tells both sides.</summary>
    [Fact]
    public void Parry_TurnsAsideALandedBlow()
    {
        (MudWorld world, Character attacker, Character victim) = ParryBout(parry: 100, weapon: true);
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        int before = victim.Vitals.Hit;

        fight.Damage(attacker, victim, 10, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.Equal(before, victim.Vitals.Hit);
        Assert.Contains("You parry ", ColourText.Plain(sink.TextFor(victim)));
        Assert.Contains("parries your attack.", ColourText.Plain(sink.TextFor(attacker)));
    }

    /// <summary>A character with empty hands has no parry at all, which is the player half of the source's weapon test.</summary>
    [Fact]
    public void Parry_AHandlessPlayerCannotParry()
    {
        (MudWorld world, Character attacker, Character victim) = ParryBout(parry: 100, weapon: false);
        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(19));

        int before = victim.Vitals.Hit;

        fight.Damage(attacker, victim, 10, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.True(victim.Vitals.Hit < before, "A handless player parried a blow the source refuses.");
    }

    /// <summary>
    /// A mobile with no weapon parries at half its chance, so the same roll parries once it picks
    /// something up.
    /// </summary>
    /// <remarks>
    /// The mobile is level twenty against a level ten attacker, which is what puts the two
    /// thresholds either side of one roll: five plus ten is below a seventeen, ten plus ten is
    /// above it.
    /// </remarks>
    [Fact]
    public void Parry_AMobileWithoutAWeaponParriesAtHalfItsChance()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character attacker = CommandFixtures.CreatePlayer(world, "Tester", room, level: 10);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mobile.Level = 20;
        mobile.Offense |= OffenseFlags.Parry;
        mobile.Vitals.MaxHit = 100;
        mobile.Vitals.Hit = 100;

        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(16));

        int before = mobile.Vitals.Hit;

        fight.Damage(attacker, mobile, 10, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.True(mobile.Vitals.Hit < before, "A bare-handed mobile parried at its armed chance.");

        GameObject club = new(new ObjectData
        {
            Vnum = 3110,
            Name = "club",
            ShortDescription = "a club",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Value = [0, 1, 4, 3, 0],
            NewFormat = true,
        });

        world.AddGameObject(club);
        mobile.AddCarried(club);
        Assert.True(mobile.Wear(club, WearSlots.Wield));

        before = mobile.Vitals.Hit;

        fight.Damage(attacker, mobile, 10, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.Equal(before, mobile.Vitals.Hit);
    }

    /// <summary>A stunned victim holds no parry, because the stun counter is what the round spends first.</summary>
    [Fact]
    public void Parry_SpendsNoChanceWhileStunned()
    {
        (MudWorld world, Character attacker, Character victim) = ParryBout(parry: 100, weapon: true);
        RecordingSink sink = new();
        Fight fight = new(world, sink, new ScriptedRandom(19));

        victim.Vitals.Stun = 1;
        int before = victim.Vitals.Hit;

        fight.Damage(attacker, victim, 10, AttackTable.TypeHit, DamageClass.Slash, true);

        Assert.True(victim.Vitals.Hit < before, "A stunned victim parried: " + sink.Text);
    }

    private static int Roommates(Room room)
    {
        int count = 0;

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            count++;
        }

        return count;
    }

    /// <summary>
    /// Four grouped players against four mobiles, paired one to one, so a round has eight fighters
    /// and every pairing is mutual.
    /// </summary>
    private static (MudWorld World, List<Character> Players, List<Character> Mobs) WarParty(
        short hit,
        int level = 10,
        bool armed = false)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        List<Character> players = [];
        List<Character> mobs = [];

        for (int index = 0; index < 4; index++)
        {
            Character player = CommandFixtures.CreatePlayer(world, "Player" + index, room, level: level);

            player.Class = 3;
            player.PermStats = [13, 13, 13, 13, 13];
            player.ArmorClass = [100, 100, 100, 100];
            player.Vitals.MaxHit = hit;
            player.Vitals.Hit = hit;
            player.Leader = index == 0 ? null : players[0];

            if (armed)
            {
                GameObject sword = Sword(world, 3111 + index);

                player.AddCarried(sword);
                Assert.True(player.Wear(sword, WearSlots.Wield));

                // A trained fighter, because a fresh character has learned no weapon at all and a
                // swing at twenty per cent is a swing that lands for one point.
                player.SetLearned(CombatMath.WeaponSkillSlot(player), 100);
            }

            Character mob = CommandFixtures.CreateMobile(world, "mob" + index, "the mob", room);

            mob.Level = level;
            mob.ArmorClass = [100, 100, 100, 100];
            mob.Vitals.MaxHit = hit;
            mob.Vitals.Hit = hit;

            player.StartFighting(mob);
            mob.StartFighting(player);

            players.Add(player);
            mobs.Add(mob);
        }

        return (world, players, mobs);
    }

    /// <summary>A one-handed weapon a character can wield, registered with the world it belongs to.</summary>
    private static GameObject Sword(MudWorld world, int vnum)
    {
        GameObject sword = new(new ObjectData
        {
            Vnum = vnum,
            Name = "sword",
            ShortDescription = "a sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Value = [0, 1, 6, 3, 0],
            NewFormat = true,
        });

        world.AddGameObject(sword);
        return sword;
    }

    /// <summary>One player against one mobile, both fighting, for the loop and parry cases.</summary>
    private static (MudWorld World, Character Player, Character Mobile) Bout()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character player = CommandFixtures.CreatePlayer(world, "Tester", room, level: 1);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mobile.Vitals.MaxHit = 100;
        mobile.Vitals.Hit = 100;
        mobile.ArmorClass = [100, 100, 100, 100];

        player.StartFighting(mobile);
        mobile.StartFighting(player);

        return (world, player, mobile);
    }

    /// <summary>
    /// A level thirty warrior who knows parry at the given percentage, and a mobile striking them.
    /// </summary>
    /// <remarks>
    /// The attacker is a mobile because <c>is_safe</c> refuses one clanless player's blow at another
    /// before any damage routine runs, which would leave the parry branch unreachable.
    /// </remarks>
    private static (MudWorld World, Character Attacker, Character Victim) ParryBout(int parry, bool weapon)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character attacker = CommandFixtures.CreateMobile(world, "guard", "the guard", room);
        Character victim = CommandFixtures.CreatePlayer(world, "Defender", room, level: 30);

        attacker.Level = 30;

        victim.Class = 3;
        victim.SetLearned(CombatSkills.Parry, parry);

        // Dodge would answer the same blow, so the case pins parry alone.
        victim.SetLearned(CombatSkills.Dodge, 0);
        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 100;

        if (weapon)
        {
            GameObject sword = Sword(world, 3120);

            victim.AddCarried(sword);
            Assert.True(victim.Wear(sword, WearSlots.Wield));
        }

        // The pair is already engaged, because engaging a character clears their stun counter and
        // the stunned case has to keep the one it set.
        attacker.StartFighting(victim);
        victim.StartFighting(attacker);

        return (world, attacker, victim);
    }

    /// <summary>
    /// The experience a member was told about, read from the award line. The stored total cannot be
    /// used because <c>Experience.Grant</c> floors it at the cost of the current level, so a small
    /// award leaves the number unchanged.
    /// </summary>
    private static long Awarded(RecordingSink sink, Character member)
    {
        const string marker = "You receive ";

        string text = ColourText.Plain(sink.TextFor(member));
        int at = text.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"{member.Name} was told nothing about experience: {text}");

        ReadOnlySpan<char> rest = text.AsSpan(at + marker.Length);

        return long.Parse(rest[..rest.IndexOf(' ')], CultureInfo.InvariantCulture);
    }

    /// <summary>The award each grouped member takes home from one kill, or the single award alone.</summary>
    private static List<long> KillAward(bool groupOfFour)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(Arena));
        Room room = world.GetRoom(Arena)!;
        Character killer = CommandFixtures.CreatePlayer(world, "Killer", room, level: 10);

        killer.Class = 3;
        killer.ArmorClass = [100, 100, 100, 100];
        killer.Vitals.MaxHit = 100;
        killer.Vitals.Hit = 100;

        List<Character> members = [killer];

        if (groupOfFour)
        {
            for (int index = 1; index < 4; index++)
            {
                Character member = CommandFixtures.CreatePlayer(world, "Member" + index, room, level: 10);

                member.Class = 3;
                member.Leader = killer;
                member.ArmorClass = [100, 100, 100, 100];
                member.Vitals.MaxHit = 100;
                member.Vitals.Hit = 100;
                members.Add(member);
            }
        }

        Character victim = CommandFixtures.CreateMobile(world, "goblin", "the goblin", room);

        victim.Level = 10;
        victim.ArmorClass = [100, 100, 100, 100];
        victim.Vitals.MaxHit = 100;
        victim.Vitals.Hit = 1;

        RecordingSink sink = new();

        new Fight(world, sink, new ScriptedRandom(0))
            .Damage(killer, victim, 20, AttackTable.TypeHit, DamageClass.Slash, true);

        return [.. members.Select(member => Awarded(sink, member))];
    }

    /// <summary>
    /// One rehearsal of the same battle, reduced to a line: every fighter's state after the last
    /// round, plus what the room holds, plus how many fighters were still trading blows.
    /// </summary>
    /// <remarks>
    /// The pools are deep and both sides are armed, so a thousand rounds stay a battle: a contest
    /// that ended in the first hundred would replay just as exactly and would say nothing about the
    /// nine hundred after it.
    /// </remarks>
    private static (string Digest, int Engaged) Rehearsal(int seed, int rounds, bool armed = true)
    {
        (MudWorld world, List<Character> players, List<Character> mobs) = WarParty(
            hit: 30_000,
            level: 30,
            armed: armed);

        // A level up and played time read the wall clock, so the battle is run on a fixed one.
        world.Clock = new FakeTimeProvider(DateTimeOffset.UnixEpoch);

        Fight fight = new(world, new RecordingSink(), new Random(seed));

        for (int round = 0; round < rounds; round++)
        {
            fight.ViolenceUpdate();
        }

        StringBuilder digest = new();
        Room room = world.GetRoom(Arena)!;
        int engaged = 0;

        foreach (Character character in players.Concat(mobs))
        {
            if (character.Fighting is not null)
            {
                engaged++;
            }

            digest.Append(character.Name).Append(':')
                .Append(character.Vitals.Hit).Append('/')
                .Append(character.Position).Append('/')
                .Append(character.Fighting?.Name ?? "-").Append('/')
                .Append(character.Experience).Append(';');
        }

        digest.Append("room:").Append(Roommates(room)).Append('/').Append(world.Characters.Count);

        return (digest.ToString(), engaged);
    }
}
