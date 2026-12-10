using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Tests.Unit;

/// <summary>
/// The combat skills of <c>fight.c</c> and the <c>mob_hit</c> pick that reaches for them.
/// Every chance is built from the same numbers the source uses, so the fixtures pin the
/// learned percentages and the levels rather than trusting the class tables.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CombatSkillTests
{
    [Fact]
    public void Bash_RefusesSomeoneWhoNeverLearnedIt()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, learned: 0);

        string text = Run(world, ch, 0, "bash");

        Assert.Contains("Bashing? What's that?", text);
        Assert.True(victim.Vitals.Hit == victim.Vitals.MaxHit);
    }

    [Fact]
    public void Bash_WithoutAnOpponentAsksForAFight()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.StopFighting();

        string text = Run(world, ch, 0, "bash");

        Assert.Contains("But you aren't fighting anyone!", text);
    }

    [Fact]
    public void Bash_DazesTheVictimAndCostsTheAttackerALag()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        string text = Run(world, ch, 0, "bash");

        // The damage that follows the knockdown puts the victim back in the fighting
        // position, exactly as the source's damage() does; the daze is what keeps them
        // from answering at full strength.
        Assert.Equal(3 * Fight.PulseViolence, victim.Daze);
        Assert.Equal(SkillTable.BeatsOf(CombatSkills.Bash), ch.Wait);
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.Contains("You slam into", text);
    }

    [Fact]
    public void Bash_AMissPutsTheAttackerOnTheFloor()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, learned: 10);

        string text = Run(world, ch, 50, "bash");

        Assert.Equal(Positions.Resting, ch.Position);
        Assert.Equal(Positions.Fighting, victim.Position);
        Assert.Equal(SkillTable.BeatsOf(CombatSkills.Bash) * 3 / 2, ch.Wait);
        Assert.Contains("You fall flat on your face!", text);
    }

    [Fact]
    public void Trip_RefusesAVictimWhoseFeetAreOffTheGround()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        victim.AffectedBy |= AffectedBy.Flying;

        string text = Run(world, ch, 0, "trip");

        Assert.Contains("feet aren't on the ground", text);
        Assert.Equal(Positions.Fighting, victim.Position);
    }

    [Fact]
    public void Trip_DazesTheVictimForTwoRounds()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        Run(world, ch, 0, "trip");

        Assert.Equal(2 * Fight.PulseViolence, victim.Daze);
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
    }

    [Fact]
    public void Kick_WithoutAnOpponentSaysSo()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.StopFighting();

        string text = Run(world, ch, 0, "kick");

        Assert.Contains("You aren't fighting anyone.", text);
    }

    [Fact]
    public void Kick_NeedsTheClassToKnowIt()
    {
        (MudWorld world, Character ch, _) = Bout(level: 1);

        string text = Run(world, ch, 0, "kick");

        Assert.Contains("You better leave the martial arts to fighters.", text);
    }

    [Fact]
    public void Dirt_BlindsTheVictim()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        string text = Run(world, ch, 0, "dirt");

        Assert.True((victim.AffectedBy & AffectedBy.Blind) != 0);
        Assert.Contains("You can't see a thing!", text);
        Assert.NotNull(AffectFind(victim, CombatSkills.Dirt));
    }

    [Fact]
    public void Dirt_FindsNothingToKickInTheWater()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, sectorType: Sectors.WaterNoSwim));

        (Character ch, Character victim) = Pair(world, level: 40);

        ch.StartFighting(victim);
        victim.StartFighting(ch);

        string text = Run(world, ch, 0, "dirt");

        Assert.Contains("There isn't any dirt to kick.", text);
        Assert.True((victim.AffectedBy & AffectedBy.Blind) == 0);
    }

    [Fact]
    public void Disarm_RefusesAnUnarmedAttacker()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        string text = Run(world, ch, 0, "disarm");

        Assert.Contains("You must wield a weapon to disarm.", text);
    }

    [Fact]
    public void Disarm_RefusesAVictimWhoIsNotWielding()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        GiveSword(world, ch, learned: 100);

        string text = Run(world, ch, 0, "disarm");

        Assert.Contains("Your opponent is not wielding a weapon.", text);
        Assert.True((victim.Vitals.Hit) > 0);
    }

    [Fact]
    public void Disarm_PutsTheWeaponOnTheFloor()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        GiveSword(world, ch, learned: 100);
        GameObject weapon = GiveSword(world, victim, learned: 0);

        // A lagged mobile leaves the weapon where it lands.
        victim.Wait = 5;

        string text = Run(world, ch, 0, "disarm");

        Assert.Contains("You disarm", text);
        Assert.Null(victim.GetEquipment(WearSlots.Wield));
        Assert.Same(weapon, world.GetRoom(3001)!.Contents);
    }

    [Fact]
    public void Disarm_LeavesANoRemoveWeaponInPlace()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        GiveSword(world, ch, learned: 100);
        GameObject weapon = GiveSword(world, victim, learned: 0);
        weapon.ExtraFlags |= ExtraFlags.NoRemove;

        string text = Run(world, ch, 0, "disarm");

        Assert.Contains("weapon won't budge", text);
        Assert.Same(weapon, victim.GetEquipment(WearSlots.Wield));
    }

    [Fact]
    public void Backstab_RefusesWhileAlreadyFighting()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        GiveSword(world, ch, learned: 100);

        string text = Run(world, ch, 0, $"backstab {victim.Name}");

        Assert.Contains("You're facing the wrong end.", text);
    }

    [Fact]
    public void Backstab_RefusesAWoundedTarget()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        ch.StopFighting();
        victim.StopFighting();
        GiveSword(world, ch, learned: 100);
        victim.Vitals.Hit = 3;

        string text = Run(world, ch, 0, $"backstab {victim.Name}");

        Assert.Contains("hurt and suspicious", text);
    }

    [Fact]
    public void Backstab_OpensTheFightWithAnAimedBlow()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        ch.StopFighting();
        victim.StopFighting();
        GiveSword(world, ch, learned: 100);
        victim.Vitals.MaxHit = 500;
        victim.Vitals.Hit = 500;

        // Nineteen makes every hit roll land, so the aimed blow is what is being tested here
        // rather than the thac0 draw.
        Run(world, ch, 19, $"backstab {victim.Name}");

        Assert.Same(victim, ch.Fighting);
        Assert.True(victim.Vitals.Hit < 500);
    }

    [Fact]
    public void Circle_NeedsAWieldedWeapon()
    {
        (MudWorld world, Character ch, _) = Bout(level: 60, classIndex: 2);

        string text = Run(world, ch, 0, "circle");

        Assert.Contains("You need to wield a primary weapon to circle.", text);
    }

    [Fact]
    public void Circle_StrikesFromBehind()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        GiveSword(world, ch, learned: 100);

        string text = Run(world, ch, 19, "circle");

        Assert.Contains("You circle around", text);
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
    }

    [Fact]
    public void Berserk_NeedsTheEnergy()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.Vitals.Mana = 20;

        string text = Run(world, ch, 0, "berserk");

        Assert.Contains("You can't get up enough energy.", text);
    }

    [Fact]
    public void Berserk_SpendsManaAndRaisesThreeAffects()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.Vitals.Mana = 100;
        ch.Vitals.Move = 100;
        ch.Vitals.MaxHit = 200;
        ch.Vitals.Hit = 100;

        Run(world, ch, 0, "berserk");

        Assert.True((ch.AffectedBy & AffectedBy.Berserk) != 0);
        Assert.Equal(50, ch.Vitals.Mana);
        Assert.Equal(50, ch.Vitals.Move);
        Assert.Equal(180, ch.Vitals.Hit);
        Assert.Equal(3, CountAffects(ch, CombatSkills.Berserk));
    }

    [Fact]
    public void Berserk_RefusesASecondTime()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.Vitals.Mana = 100;
        Run(world, ch, 0, "berserk");

        string text = Run(world, ch, 0, "berserk");

        Assert.Contains("You get a little madder.", text);
    }

    [Fact]
    public void Violence_AMobileBashKnocksThePlayerDown()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character player = CommandFixtures.CreatePlayer(world, "Hero", room, level: 40);
        Character mobile = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        mobile.Level = 40;
        mobile.Offense |= OffenseFlags.Bash;
        mobile.Vitals.MaxHit = 5000;
        mobile.Vitals.Hit = 5000;
        player.Vitals.MaxHit = 5000;
        player.Vitals.Hit = 5000;

        player.StartFighting(mobile);
        mobile.StartFighting(player);

        Fight fight = new(world, new RecordingSink(), new ScriptedRandom(0));
        fight.ViolenceUpdate();

        // A scripted zero picks case 0 out of the nine, which is bash, and lands it.
        Assert.True(player.Daze > 0);
        Assert.Equal(3 * Fight.PulseViolence, player.Daze);
    }

    [Fact]
    public void SkillPercent_ADrunkCharacterLosesATenthOfTheirChance()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        ch.SetLearned(CombatSkills.Bash, 100);
        int sober = CombatMath.SkillPercent(ch, CombatSkills.Bash);

        ch.Conditions[Conditions.Drunk] = 11;
        int drunk = CombatMath.SkillPercent(ch, CombatSkills.Bash);

        Assert.Equal(100, sober);
        Assert.Equal(90, drunk);
    }

    [Fact]
    public void Gouge_RefusesSomeoneWhoNeverLearnedIt()
    {
        // Only the third class learns gouge, and not until level 52.
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, learned: 0, classIndex: 2);

        string text = Run(world, ch, 0, "gouge");

        Assert.Contains("Gouge?  What's that?", text);
        Assert.Equal(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
    }

    [Fact]
    public void Gouge_WithoutAnOpponentSaysYouAreNotInCombat()
    {
        (MudWorld world, Character ch, _) = Bout(level: 60, classIndex: 2);

        ch.StopFighting();

        Assert.Contains("But you aren't in combat!", Run(world, ch, 0, "gouge"));
    }

    [Fact]
    public void Gouge_BlindsTheVictim()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(ch, world, sink, new ScriptedRandom(0)), "gouge");

        Assert.NotEqual(0UL, (ulong)(victim.AffectedBy & AffectedBy.Blind));
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
        Assert.Equal(SkillTable.BeatsOf(CombatSkills.Gouge), ch.Wait);
        Assert.Contains("You see nothing but stars!", sink.TextFor(victim));
        Assert.Contains("is blinded by a poke in the eyes!", sink.TextFor(ch));
    }

    [Fact]
    public void Gouge_RefusesAVictimWhoIsAlreadyBlind()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 60, classIndex: 2);

        victim.AffectedBy |= AffectedBy.Blind;

        Assert.Contains("already been blinded", Run(world, ch, 0, "gouge"));
        Assert.Equal(0, ch.Wait);
    }

    [Fact]
    public void Gouge_OnYourselfIsVeryFunny()
    {
        (MudWorld world, Character ch, _) = Bout(level: 60, classIndex: 2);

        Assert.Contains("Very funny.", Run(world, ch, 0, "gouge hero"));
    }

    [Fact]
    public void Feed_RefusesSomeoneWhoNeverLearnedIt()
    {
        // Only the seventh class learns feed, and not until level 29.
        (MudWorld world, Character ch, _) = Bout(level: 40, learned: 0, classIndex: 6);

        Assert.Contains("Feed? What's that?", Run(world, ch, 0, "feed"));
    }

    [Fact]
    public void Feed_WithoutAnOpponentAsksForAFight()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40, classIndex: 6);

        ch.StopFighting();

        Assert.Contains("You aren't fighting anyone.", Run(world, ch, 0, "feed"));
    }

    [Fact]
    public void Feed_RefusesAVictimWhoIsNearlyDead()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, classIndex: 6);

        victim.Vitals.Hit = (short)(victim.Vitals.MaxHit / 7);

        Assert.Contains("hurt and suspicious", Run(world, ch, 0, "feed"));
        Assert.Equal(0, ch.Wait);
    }

    [Fact]
    public void Feed_BitesForNegativeEnergy()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, classIndex: 6);

        int before = victim.Vitals.Hit;

        // Level 40 against the fixture's level 10 victim: (20 + 5) / 3 is 8, so the range is
        // 8 to 16 and a scripted zero takes the low end.
        string text = Run(world, ch, 0, "feed");

        int dealt = before - victim.Vitals.Hit;

        Assert.Contains("You bite the brute.", text);
        Assert.InRange(dealt, 1, 16);
        Assert.Equal(SkillTable.BeatsOf(CombatSkills.Feed), ch.Wait);
    }

    [Fact]
    public void Feed_LandsOnASleepingVictimWhateverTheRoll()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, classIndex: 6);

        victim.Position = Positions.Sleeping;

        // A scripted 99 is a percentage roll of 100, which no chance beat.
        string text = Run(world, ch, 99, "feed");

        Assert.Contains("You bite the brute.", text);
        Assert.True(victim.Vitals.Hit < victim.Vitals.MaxHit);
    }

    [Fact]
    public void Feed_MissesAndChompsAir()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40, classIndex: 6);

        int before = victim.Vitals.Hit;

        string text = Run(world, ch, 99, "feed");

        Assert.Contains("You chomp a mouthfull of air.", text);
        Assert.Equal(before, victim.Vitals.Hit);
    }

    [Fact]
    public void Rescue_WithoutANameAsksWhom()
    {
        (MudWorld world, Character ch, _) = Bout(level: 40);

        Assert.Contains("Rescue whom?", Run(world, ch, 0, "rescue"));
    }

    [Fact]
    public void Rescue_RefusesItselfAndMobiles()
    {
        (MudWorld world, Character ch, Character victim) = Bout(level: 40);

        Assert.Contains("instead?", Run(world, ch, 0, "rescue hero"));
        Assert.Contains("Doesn't need your help!", Run(world, ch, 0, "rescue brute"));
        Assert.NotEqual(0, victim.Level);
    }

    [Fact]
    public void Rescue_RefusesAVictimWhoIsNotFighting()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character rescuer = CommandFixtures.CreatePlayer(world, "Hero", room, level: 40);
        Character friend = CommandFixtures.CreatePlayer(world, "Ally", room, level: 40);

        rescuer.Class = 3;
        rescuer.SetLearned(CombatSkills.Rescue, 100);

        Assert.Contains("not fighting right now", Run(world, rescuer, 0, "rescue ally"));
        Assert.Null(friend.Fighting);
    }

    [Fact]
    public void Rescue_RefusesAPartyItIsNotIn()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character rescuer = CommandFixtures.CreatePlayer(world, "Hero", room, level: 40);
        Character friend = CommandFixtures.CreatePlayer(world, "Ally", room, level: 40);
        Character brute = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        rescuer.Class = 3;
        rescuer.SetLearned(CombatSkills.Rescue, 100);
        brute.Level = 40;

        friend.StartFighting(brute);
        brute.StartFighting(friend);

        Assert.Contains("Kill stealing is not permitted.", Run(world, rescuer, 0, "rescue ally"));
        Assert.Null(rescuer.Fighting);
    }

    [Fact]
    public void Rescue_TakesOverTheFight()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character rescuer = CommandFixtures.CreatePlayer(world, "Hero", room, level: 40);
        Character friend = CommandFixtures.CreatePlayer(world, "Ally", room, level: 40);
        Character brute = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        rescuer.Class = 3;
        rescuer.SetLearned(CombatSkills.Rescue, 100);
        brute.Level = 40;

        friend.Leader = rescuer;
        friend.StartFighting(brute);
        brute.StartFighting(friend);

        string text = Run(world, rescuer, 0, "rescue ally");

        Assert.Contains("You rescue Ally!", text);
        Assert.Same(brute, rescuer.Fighting);
        Assert.Same(rescuer, brute.Fighting);
        Assert.Null(friend.Fighting);
    }

    [Fact]
    public void Rescue_FailsTheRollAndLeavesTheFightAlone()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character rescuer = CommandFixtures.CreatePlayer(world, "Hero", room, level: 40);
        Character friend = CommandFixtures.CreatePlayer(world, "Ally", room, level: 40);
        Character brute = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        rescuer.Class = 3;
        rescuer.SetLearned(CombatSkills.Rescue, 50);
        brute.Level = 40;

        friend.Leader = rescuer;
        friend.StartFighting(brute);
        brute.StartFighting(friend);

        // A scripted 99 is a percentage roll of 100, above the fifty percent chance.
        string text = Run(world, rescuer, 99, "rescue ally");

        Assert.Contains("You fail the rescue.", text);
        Assert.Null(rescuer.Fighting);
        Assert.Same(brute, friend.Fighting);
    }

    private static string Run(MudWorld world, Character ch, int scripted, string line)
    {
        RecordingSink sink = new();
        CommandContext context = new(ch, world, sink, new ScriptedRandom(scripted));
        new Interpreter().Execute(context, line);
        return sink.Text;
    }

    /// <summary>Builds a room with two characters already trading blows.</summary>
    /// <param name="level">Level for both characters.</param>
    /// <param name="learned">Learned percentage for the player's combat skills.</param>
    /// <param name="classIndex">Class index both characters use.</param>
    /// <returns>The world, the player, and the mobile they are fighting.</returns>
    private static (MudWorld World, Character Player, Character Mobile) Bout(
        int level,
        int learned = 100,
        int classIndex = 3)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        (Character ch, Character victim) = Pair(world, level, learned, classIndex);

        ch.StartFighting(victim);
        victim.StartFighting(ch);

        return (world, ch, victim);
    }

    private static (Character Player, Character Mobile) Pair(
        MudWorld world,
        int level,
        int learned = 100,
        int classIndex = 3)
    {
        Room room = world.GetRoom(3001)!;
        Character ch = CommandFixtures.CreatePlayer(world, "Hero", room, level);
        Character victim = CommandFixtures.CreateMobile(world, "brute", "the brute", room);

        ch.Class = classIndex;
        ch.SetLearned(CombatSkills.Bash, learned);
        ch.SetLearned(CombatSkills.Trip, learned);
        ch.SetLearned(CombatSkills.Kick, learned);
        ch.SetLearned(CombatSkills.Dirt, learned);
        ch.SetLearned(CombatSkills.Disarm, learned);
        ch.SetLearned(CombatSkills.Backstab, learned);
        ch.SetLearned(CombatSkills.Circle, learned);
        ch.SetLearned(CombatSkills.Berserk, learned);
        ch.SetLearned(CombatSkills.Gouge, learned);
        ch.SetLearned(CombatSkills.Feed, learned);
        ch.SetLearned(CombatSkills.Rescue, learned);

        victim.Level = 10;
        victim.Vitals.MaxHit = 500;
        victim.Vitals.Hit = 500;
        victim.Vitals.MaxMana = 500;
        victim.Vitals.Mana = 500;
        victim.Vitals.MaxMove = 500;
        victim.Vitals.Move = 500;

        ch.Vitals.MaxHit = 500;
        ch.Vitals.Hit = 500;
        ch.Vitals.MaxMana = 500;
        ch.Vitals.Mana = 500;
        ch.Vitals.MaxMove = 500;
        ch.Vitals.Move = 500;

        return (ch, victim);
    }

    private static GameObject GiveSword(MudWorld world, Character owner, int learned)
    {
        GameObject sword = new(new ObjectData
        {
            Vnum = 3400,
            Name = "sword",
            ShortDescription = "a long sword",
            Description = "",
            ItemType = ItemTypes.Weapon,
            WearFlags = WearFlags.Take | WearFlags.Wield,
            Value = [WeaponTypes.Sword, 2, 6, 3, 0],
            Weight = 50,
        });

        world.AddGameObject(sword);
        owner.AddCarried(sword);
        Assert.True(owner.Wear(sword, WearSlots.Wield));

        if (learned > 0)
        {
            owner.SetLearned(CombatSkills.Sword, learned);
        }

        return sword;
    }

    private static Core.Domain.Affect? AffectFind(Character ch, int skill)
    {
        foreach (Core.Domain.Affect affect in ch.Affects)
        {
            if (affect.Type == skill)
            {
                return affect;
            }
        }

        return null;
    }

    private static int CountAffects(Character ch, int skill)
    {
        int count = 0;

        foreach (Core.Domain.Affect affect in ch.Affects)
        {
            if (affect.Type == skill)
            {
                count++;
            }
        }

        return count;
    }
}
