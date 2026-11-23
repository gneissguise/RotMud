using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>cast</c> command and the spells this slice ports: the refusals, the mana, the
/// incantation, and the effect each spell has.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class CastCommandTests
{
    [Fact]
    public void Cast_WithoutAName_AsksForOne()
    {
        (MudWorld world, Character mage, _) = Setup();

        Assert.Contains("Cast which what where?", CommandFixtures.Run(world, mage, "cast"));
    }

    [Fact]
    public void Cast_AnUnknownSpell_SaysSo()
    {
        (MudWorld world, Character mage, _) = Setup();

        Assert.Contains(
            "You don't know any spells of that name.",
            CommandFixtures.Run(world, mage, "cast flibbertigibbet"));
    }

    [Fact]
    public void Cast_ASpellAboveTheClassLevel_SaysSo()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.Level = 5;

        Assert.Contains(
            "You don't know any spells of that name.",
            CommandFixtures.Run(world, mage, "cast armor"));
    }

    [Fact]
    public void Cast_WhileStunned_Refuses()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.Vitals.Stun = 2;

        Assert.Contains("You're still a little woozy.", CommandFixtures.Run(world, mage, "cast armor"));
    }

    [Fact]
    public void Cast_WithoutMana_Refuses()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.Vitals.Mana = 0;

        Assert.Contains("You don't have enough mana.", CommandFixtures.Run(world, mage, "cast armor"));
    }

    [Fact]
    public void Cast_Armor_GivesTwentyOffEveryArmourSlotAndCostsMana()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.ArmorClass = [100, 100, 100, 100];
        short mana = mage.Vitals.Mana;

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(mage, world, sink, new ScriptedRandom(1)), "cast armor");

        Assert.All(mage.ArmorClass, value => Assert.Equal(80, value));
        Assert.True(mage.Vitals.Mana < mana);
        Assert.Single(mage.Affects);
        Assert.Contains("You feel someone protecting you.", sink.TextFor(mage));
    }

    [Fact]
    public void Cast_ArmorOnOwnName_ProtectsTheCaster()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.ArmorClass = [100, 100, 100, 100];

        RecordingSink sink = new();
        new Interpreter().Execute(
            new CommandContext(mage, world, sink, new ScriptedRandom(1)),
            "cast armor Tester");

        // get_char_room returns the speaker for their own name, so a defensive spell can name
        // the caster instead of relying on the empty-target branch.
        Assert.All(mage.ArmorClass, value => Assert.Equal(80, value));
        Assert.Single(mage.Affects);
    }

    [Fact]
    public void Cast_ArmorTwice_SaysAlreadyArmoured()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.ArmorClass = [100, 100, 100, 100];

        Run(world, mage, "cast armor");
        string second = Run(world, mage, "cast armor");

        Assert.Contains("You are already armored.", second);
        Assert.All(mage.ArmorClass, value => Assert.Equal(80, value));
    }

    [Fact]
    public void Cast_ImprovesTheSpellSkill()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mage = Mage(world, world.GetRoom(3001)!);
        int armor = SkillTable.Lookup("armor");

        mage.SetLearned(armor, 10);

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(mage, world, sink, new ScriptedRandom(0)), "cast armor");

        Assert.Equal(11, mage.GetLearned(armor));
        Assert.Contains("You have become better at armor!", sink.TextFor(mage));
    }

    [Fact]
    public void Cast_Sanctuary_SetsTheShieldBit()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character cleric = Cleric(world, world.GetRoom(3001)!, level: 40);
        Learn(cleric, "sanctuary");

        string cast = Run(world, cleric, "cast sanctuary");

        Assert.True((cleric.ShieldedBy & ShieldFlags.Sanctuary) != 0);
        Assert.Contains("You are surrounded by a white aura.", cast);
        Assert.Contains("Spell: sanctuary", Run(world, cleric, "affects"));
    }

    [Fact]
    public void Cast_Heal_RestoresHitPoints()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character cleric = Cleric(world, world.GetRoom(3001)!, level: 40);
        Learn(cleric, "heal");
        cleric.Vitals.MaxHit = 200;
        cleric.Vitals.Hit = 50;

        Run(world, cleric, "cast heal");

        Assert.Equal(150, cleric.Vitals.Hit);
    }

    [Fact]
    public void Cast_MagicMissile_HurtsTheTargetAndStartsAFight()
    {
        (MudWorld world, Character mage, Character mobile) = Setup();
        Learn(mage, "magic missile");
        mage.Level = 20;
        mage.Vitals.Mana = 100;

        RecordingSink sink = new();
        new Interpreter().Execute(
            new CommandContext(mage, world, sink, new ScriptedRandom(1)),
            "cast 'magic missile' guard");

        Assert.True(mobile.Vitals.Hit < mobile.Vitals.MaxHit);
        Assert.Same(mage, mobile.Fighting);
    }

    [Fact]
    public void Cast_OnASafeTarget_Refuses()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, flags: RoomFlags.Safe));

        Room room = world.GetRoom(3001)!;
        Character mage = Mage(world, room);
        CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        Learn(mage, "magic missile");

        Assert.Contains("Not on that target.", CommandFixtures.Run(world, mage, "cast 'magic missile' guard"));
    }

    [Fact]
    public void Cast_ByAClassThatCannotLearnTheSpell_IsRefused()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character warrior = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!, level: 40);

        warrior.Class = 3;
        warrior.Vitals.Mana = 500;
        warrior.Vitals.MaxMana = 500;
        Learn(warrior, "armor");

        // Every non-mana class has a spell level of 102 or more in the table, so the learned
        // percentage never matters and the row is refused.
        Assert.Contains(
            "You don't know any spells of that name.",
            Run(world, warrior, "cast armor"));
        Assert.Empty(warrior.Affects);
    }

    [Fact]
    public void Cast_ASkillTheTablePointsAtSpellNull_SaysItIsNotASpell()
    {
        (MudWorld world, Character mage, _) = Setup();

        // recall is a command rather than a spell, so const.c points its row at spell_null and
        // no routine answers it.
        int slot = SkillTable.Lookup("recall");
        Assert.Null(Spells.Find(slot));

        Learn(mage, "recall");
        mage.Vitals.Mana = 500;

        string text = Run(world, mage, "cast recall");

        Assert.Contains("That's not a spell!", text);
        Assert.True(mage.Vitals.Mana < 500, "the source spends the mana before the placeholder answers");
    }

    [Fact]
    public void Cast_RestoreMana_CostsOneManaWhateverTheFormulaSays()
    {
        (MudWorld world, Character mage, _) = Setup();

        // The row every class learns at 102, where the ladder would otherwise charge fifty.
        Assert.Equal(50, SpellSave.ManaCost(1, 102, 102));

        mage.Level = 102;
        mage.Vitals.MaxMana = 500;
        mage.Vitals.Mana = 1;
        Learn(mage, "restore mana");

        string text = Run(world, mage, "cast 'restore mana'");

        // One point out and fifty one back: a fifty point price would have refused the cast.
        Assert.DoesNotContain("You don't have enough mana.", text);
        Assert.Contains("You feel more focused.", text);
        Assert.Equal(51, (int)mage.Vitals.Mana);
    }

    [Fact]
    public void SaySpell_ClassmatesHearTheRealNameAndOthersTheIncantation()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character mage = Mage(world, room);
        Character fellow = CommandFixtures.CreatePlayer(world, "Fellow", room, level: 20);
        Character fighter = CommandFixtures.CreatePlayer(world, "Fighter", room, level: 20);

        fellow.Class = 0;
        fighter.Class = 3;
        Learn(mage, "armor");

        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(mage, world, sink, new ScriptedRandom(1)), "cast armor");

        Assert.Contains("utters the words, 'armor'", sink.TextFor(fellow));
        Assert.Contains("utters the words, 'abrazak'", sink.TextFor(fighter));
        Assert.DoesNotContain("utters the words", sink.TextFor(mage));
    }

    [Fact]
    public void IncantationOf_RunsTheNameThroughTheSyllableTable()
    {
        Assert.Equal("abrazak", SaySpell.IncantationOf("armor"));
    }

    [Fact]
    public void Affects_WithNothingOn_ListsNothing()
    {
        (MudWorld world, Character mage, _) = Setup();

        Assert.Contains(
            "You are not affected by any spells.",
            CommandFixtures.Run(world, mage, "affects"));
    }

    [Fact]
    public void Affects_BelowLevelTwentyShowsOnlyTheNames()
    {
        (MudWorld world, Character mage, _) = Setup();
        mage.Level = 19;
        AffectEngine.Add(mage, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("armor"),
            Level = 19,
            Duration = 12,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        string output = CommandFixtures.Run(world, mage, "affects");

        Assert.Contains("Spell: armor", output);
        Assert.DoesNotContain("armor class", output);
    }

    [Fact]
    public void Affects_AtLevelTwentyShowsTheLocationAndTheTime()
    {
        (MudWorld world, Character mage, _) = Setup();
        AffectEngine.Add(mage, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("armor"),
            Level = 20,
            Duration = 12,
            Location = ApplyLocations.ArmorClass,
            Modifier = -20,
        });

        string output = CommandFixtures.Run(world, mage, "affects");

        Assert.Contains(": modifies armor class by -20 for 12 hours", output);
    }

    private static string Run(MudWorld world, Character character, string line)
    {
        RecordingSink sink = new();
        new Interpreter().Execute(new CommandContext(character, world, sink, new ScriptedRandom(1)), line);
        return sink.TextFor(character);
    }

    private static void Learn(Character character, string spell)
    {
        int skill = SkillTable.Lookup(spell);
        character.SetLearned(skill, 100);
    }

    private static Character Cleric(MudWorld world, Room room, int level)
    {
        Character cleric = CommandFixtures.CreatePlayer(world, "Cleric", room, level: level);
        cleric.Class = 1;
        cleric.Vitals.MaxMana = 500;
        cleric.Vitals.Mana = 500;
        return cleric;
    }

    private static Character Mage(MudWorld world, Room room)
    {
        Character mage = CommandFixtures.CreatePlayer(world, "Tester", room, level: 20);
        mage.Class = 0;
        mage.Vitals.MaxMana = 500;
        mage.Vitals.Mana = 500;
        return mage;
    }

    private static (MudWorld World, Character Mage, Character Mobile) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001),
            CommandFixtures.CreateRoomData(3002));

        Room room = world.GetRoom(3001)!;
        Character mage = Mage(world, room);
        Character mobile = CommandFixtures.CreateMobile(world, "guard", "the guard", room);

        mobile.Vitals.MaxHit = 200;
        mobile.Vitals.Hit = 200;
        mobile.ArmorClass = [100, 100, 100, 100];

        Learn(mage, "armor");
        Learn(mage, "magic missile");

        return (world, mage, mobile);
    }
}
