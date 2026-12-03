using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ScoreCommandTests
{
    private static (MudWorld World, Character Actor, RecordingSink Sink) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Room room = world.GetRoom(3001)!;
        Character actor = CommandFixtures.CreatePlayer(world, "Tester", room);

        actor.Race = RaceTable.Lookup("human")!.Index;
        actor.Class = 3;
        actor.Level = 1;
        actor.Sex = 1;
        actor.Title = " the Swordpupil";
        actor.PermStats = [13, 13, 13, 13, 13];
        actor.CreationPoints = 0;
        actor.Experience = 250;
        actor.Currency = new Currency(1, 2, 3);
        actor.ArmorClass = [100, 100, 100, 100];

        return (world, actor, new RecordingSink());
    }

    [Fact]
    public void Execute_ShowsTheTitleLevelAndExperience()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You are {GTester{x the Swordpupil{x", text, StringComparison.Ordinal);
        Assert.Contains("Level {B1{x,  {B17{x years old.", text, StringComparison.Ordinal);
        Assert.Contains("You have scored {C250{x exp. You need {C1750{x exp to level.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsRaceSexAndClass()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Sex = 2;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("Race: {Mhuman{x", text, StringComparison.Ordinal);
        Assert.Contains("Sex: {Mfemale{x", text, StringComparison.Ordinal);
        Assert.Contains("Class:  {Mwarrior{x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsVitalsAttributesAndCurrency()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Vitals.Hit = 90;
        actor.Vitals.MaxHit = 100;
        actor.Vitals.Mana = 80;
        actor.Vitals.MaxMana = 110;
        actor.Vitals.Move = 70;
        actor.Vitals.MaxMove = 120;

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You have {G90{x/{B100{x hit, {G80{x/{B110{x mana, {G70{x/{B120{x movement.", text, StringComparison.Ordinal);
        Assert.Contains("Str: {R13{x({r13{x)  Int: {R13{x({r13{x)  Wis: {R13{x({r13{x)  Dex: {R13{x({r13{x)  Con: {R13{x({r13{x)", text, StringComparison.Ordinal);
        Assert.Contains("You have {Y1{x platinum, {Y2{x gold and {Y3{x silver coins.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheTrustLineOnlyForATrueTrustOverride()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");
        Assert.DoesNotContain("trusted at level", sink.TextFor(actor), StringComparison.Ordinal);

        // get_trust only honours the field when the flag is on.
        actor.Trust = 104;
        sink = new RecordingSink();
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");
        Assert.DoesNotContain("trusted at level", sink.TextFor(actor), StringComparison.Ordinal);

        actor.Comm |= Core.Flags.CommFlags.TrueTrust;
        sink = new RecordingSink();
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("You are trusted at level {B104{x.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsThePosition()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Position = Positions.Resting;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("{BYou are resting.{x", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_DescribesEveryArmourSlot()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You are {Rdefenseless against piercing.{x", text, StringComparison.Ordinal);
        Assert.Contains("You are {Rdefenseless against bashing.{x", text, StringComparison.Ordinal);
        Assert.Contains("You are {Rdefenseless against slashing.{x", text, StringComparison.Ordinal);
        Assert.Contains("You are {Rdefenseless against magic.{x", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Armor: pierce:", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheArmourSummaryFromLevelTwentyFive()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Level = 25;
        actor.ArmorClass = [10, 20, 30, 40];

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains(
            "Armor: pierce: {G10{x  bash: {G20{x  slash: {G30{x  magic: {G40{x",
            sink.TextFor(actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheEffectiveAttributeNotJustThePermanentOne()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.ModStats[Stats.Strength] = 4;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("Str: {R13{x({r17{x)", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void InterpreterDispatchesScoreToTheSheet()
    {
        (MudWorld world, Character actor, _) = Setup();
        RecordingSink sink = new();

        new Interpreter().Execute(new CommandContext(actor, world, sink), "sc");

        Assert.Contains("You are {GTester{x the Swordpupil{x", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheAgeFromThePlayedClock()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        // Forty banked hours is two years, so the sheet reads nineteen.
        actor.Played = 144_000;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("Level {B1{x,  {B19{x years old.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_CountsTheCurrentSessionInTheAge()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        long now = world.NowSeconds;

        // Twenty banked hours plus another twenty this session is the year after next.
        actor.Played = 72_000;
        actor.Logon = now - 72_000;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains("Level {B1{x,  {B19{x years old.", sink.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsPracticesTrainingAndTheCarriedLoad()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Practice = 3;
        actor.Train = 2;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("You have {B3{x practices and {B2{x training sessions.", text, StringComparison.Ordinal);
        Assert.Contains("items with weight {G0{x/{B", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsWimpyAndTheConditionFlags()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Wimpy = 25;
        actor.Conditions[Conditions.Drunk] = 11;
        actor.Conditions[Conditions.Thirst] = 0;
        actor.Conditions[Conditions.Hunger] = 0;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.Contains("Wimpy set to 25 hit points.", text, StringComparison.Ordinal);
        Assert.Contains("{yYou are drunk.{x", text, StringComparison.Ordinal);
        Assert.Contains("{yYou are thirsty.{x", text, StringComparison.Ordinal);
        Assert.Contains("{yYou are hungry.{x", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_KeepsTheWimpyLineOffWhenUnset()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Conditions[Conditions.Drunk] = 10;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        string text = sink.TextFor(actor);

        Assert.DoesNotContain("Wimpy set to", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You are drunk.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheWizinvisBlockForAnImmortal()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Level = Levels.Immortal;
        actor.Act = (ActFlags)((ulong)actor.Act | (ulong)PlayerFlags.HolyLight);
        actor.InvisLevel = 105;
        actor.IncogLevel = 106;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains(
            "Holy Light: on  Invisible: level 105  Incognito: level 106",
            sink.TextFor(actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheCombatRollsFromLevelFifteen()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");
        string young = sink.TextFor(actor);

        actor.Level = 15;
        RecordingSink later = new();
        ScoreCommand.Execute(new CommandContext(actor, world, later), "");

        Assert.DoesNotContain("Hitroll:", young, StringComparison.Ordinal);
        Assert.Contains("Hitroll: {G", later.TextFor(actor), StringComparison.Ordinal);
        Assert.Contains("Damroll: {G", later.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_NamesTheAlignmentBandFromLevelTen()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Level = 10;
        actor.Alignment = 500;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains(
            "{xAlignment: {B500{x.  {xYou are {wgood{x.",
            sink.TextFor(actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsTheQuestPointTotal()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.QuestPoints = 1;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");
        string single = sink.TextFor(actor);

        actor.QuestPoints = 3;
        RecordingSink plural = new();
        ScoreCommand.Execute(new CommandContext(actor, world, plural), "");

        Assert.Contains("You have {M1{x quest point.", single, StringComparison.Ordinal);
        Assert.Contains("You have {M3{x quest points.", plural.TextFor(actor), StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_ShowsAnOutstandingClanInvitation()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        actor.Invited = 2;
        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.Contains(
            "You have been invited to join clan {x[{B Unused {x]",
            sink.TextFor(actor),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Execute_KeepsAnEmptyClanInvitationOff()
    {
        (MudWorld world, Character actor, RecordingSink sink) = Setup();

        ScoreCommand.Execute(new CommandContext(actor, world, sink), "");

        Assert.DoesNotContain("invited to join clan", sink.TextFor(actor), StringComparison.Ordinal);
    }
}
