using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Tests.Unit;

[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class InterpreterTests
{
    private static (MudWorld World, Character Character) Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Square", "A wide square.\n\r"));

        Character character = CommandFixtures.CreatePlayer(world, "Tester", world.GetRoom(3001)!);
        return (world, character);
    }

    [Fact]
    public void UnknownWordSaysHuh()
    {
        (MudWorld world, Character character) = Setup();

        Assert.Equal("Huh?\n", CommandFixtures.Run(world, character, "womble"));
    }

    [Fact]
    public void EveryRowOfTheTableCarriesAHandler()
    {
        MudWorld world = CommandFixtures.CreateWorld(
            CommandFixtures.CreateRoomData(3001, "The Square", "A wide square.\n\r"));

        Character character = CommandFixtures.CreatePlayer(
            world,
            "Tester",
            world.GetRoom(3001)!,
            level: Levels.Immortal);

        // mpedit was the last row with no handler, and 5.7 bound it, so "That command is not
        // available yet." is now unreachable through the table.
        Assert.DoesNotContain("That command is not available yet.",
            CommandFixtures.Run(world, character, "mpedit"),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("l")]
    [InlineData("lo")]
    [InlineData("look")]
    public void ShortestPrefixReachesAnImplementedCommand(string typed)
    {
        (MudWorld world, Character character) = Setup();

        Assert.Contains("The Square", CommandFixtures.Run(world, character, typed), StringComparison.Ordinal);
    }

    [Fact]
    public void LookFromSleepingIsRefused()
    {
        (MudWorld world, Character character) = Setup();
        character.Position = Positions.Sleeping;

        Assert.Equal("In your dreams, or what?\n", CommandFixtures.Run(world, character, "look"));
    }

    [Theory]
    [InlineData(Positions.Dead, "Lie still; you are DEAD.\n")]
    [InlineData(Positions.Mortal, "You are hurt far too bad for that.\n")]
    [InlineData(Positions.Incap, "You are hurt far too bad for that.\n")]
    [InlineData(Positions.Stunned, "You are too stunned to do that.\n")]
    [InlineData(Positions.Sleeping, "In your dreams, or what?\n")]
    [InlineData(Positions.Resting, "Nah... You feel too relaxed...\n")]
    [InlineData(Positions.Sitting, "Better stand up first.\n")]
    [InlineData(Positions.Fighting, "No way!  You are still fighting!\n")]
    public void PositionGateUsesTheSourceMessages(int position, string expected)
    {
        (MudWorld world, Character character) = Setup();
        character.Position = position;

        Assert.Equal(expected, CommandFixtures.Run(world, character, "north"));
        Assert.Same(world.GetRoom(3001), character.InRoom);
    }

    [Fact]
    public void FrozenPlayerCannotAct()
    {
        (MudWorld world, Character character) = Setup();
        character.Act = (ActFlags)((ulong)character.Act | (ulong)PlayerFlags.Freeze);

        Assert.Equal("You're totally frozen!\n", CommandFixtures.Run(world, character, "look"));
    }

    [Fact]
    public void LevelGateTreatsAGatedCommandAsUnknown()
    {
        (MudWorld world, Character character) = Setup();
        character.Level = 10;

        // at is level 104, and no other row starts with "at", so the scan finds
        // nothing and reports the same Huh? an unknown word produces.
        Assert.Equal("Huh?\n", CommandFixtures.Run(world, character, "at"));
    }

    [Fact]
    public void AnyCommandClearsHide()
    {
        (MudWorld world, Character character) = Setup();
        character.AffectedBy |= AffectedBy.Hide;

        CommandFixtures.Run(world, character, "womble");

        Assert.Equal(AffectedBy.None, character.AffectedBy & AffectedBy.Hide);
    }

    [Fact]
    public void BlankLineDoesNothing()
    {
        (MudWorld world, Character character) = Setup();

        Assert.Equal("", CommandFixtures.Run(world, character, "   "));
    }

    [Fact]
    public void TildeBecomesADash()
    {
        (MudWorld world, Character character) = Setup();

        Assert.Contains("he-llo", CommandFixtures.Run(world, character, "say he~llo"), StringComparison.Ordinal);
    }

    [Fact]
    public void ArgumentKeepsItsCapitalisation()
    {
        (MudWorld world, Character character) = Setup();

        Assert.Contains("Hello There", CommandFixtures.Run(world, character, "say Hello There"), StringComparison.Ordinal);
    }

    [Fact]
    public void LeadingWhitespaceIsIgnored()
    {
        (MudWorld world, Character character) = Setup();

        Assert.Contains("The Square", CommandFixtures.Run(world, character, "     look"), StringComparison.Ordinal);
    }

    [Fact]
    public void SingleQuoteIsAnAliasForSay()
    {
        (MudWorld world, Character character) = Setup();

        string text = CommandFixtures.Run(world, character, "'greetings");

        Assert.Contains("greetings", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Huh?", text, StringComparison.Ordinal);
    }

    [Fact]
    public void PunctuationCommandsResolve()
    {
        (MudWorld world, Character character) = Setup();

        // '?' is the help alias. An empty world has no entries, so help reports a
        // miss rather than treating the word as unknown.
        Assert.Equal("No help on that word.\n", CommandFixtures.Run(world, character, "?"));
    }
}
