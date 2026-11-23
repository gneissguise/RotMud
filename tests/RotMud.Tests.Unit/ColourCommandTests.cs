using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Ansi;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;

namespace RotMud.Tests.Unit;

/// <summary>
/// The <c>colour</c>, <c>color</c>, and <c>ansi</c> rows, which are the same handler in the
/// source, plus the save round trip for the per-channel overrides.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ColourCommandTests
{
    [Fact]
    public void PaletteCountMatchesTheChannelEnum()
    {
        // The override array is sized from Count, so a channel added to the enum must not leave it
        // one short at runtime.
        Assert.Equal(Enum.GetValues<AnsiChannel>().Length, AnsiChannelPalette.Count);

        AnsiChannelPalette palette = new();
        palette[Enum.GetValues<AnsiChannel>().Max()] = 7;

        Assert.Equal(7, palette[Enum.GetValues<AnsiChannel>().Max()]);
    }

    [Fact]
    public void Colour_WithNoArgument_TurnsColourOn()
    {
        Fixture f = Setup();

        string text = f.Run("colour");

        Assert.Contains("Way Cool!", text, StringComparison.Ordinal);
        Assert.NotEqual(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.Colour));
    }

    [Fact]
    public void Colour_SecondTime_TurnsItOffWithoutAColourCode()
    {
        Fixture f = Setup();

        f.Actor.Act |= (ActFlags)PlayerFlags.Colour;

        string text = f.Run("colour");

        Assert.Contains(ColourCommands.ColourOffLine, text, StringComparison.Ordinal);
        Assert.DoesNotContain("{", text, StringComparison.Ordinal);
        Assert.Equal(0UL, (ulong)(f.Actor.Act & (ActFlags)PlayerFlags.Colour));
    }

    [Fact]
    public void ColourList_PrintsThePaletteAndTheChannelWords()
    {
        Fixture f = Setup();

        string text = f.Run("colour list");

        Assert.Contains("Colors:", text, StringComparison.Ordinal);
        Assert.Contains("17 - None", text, StringComparison.Ordinal);
        Assert.Contains("Channels:", text, StringComparison.Ordinal);
        Assert.Contains("qgossip", text, StringComparison.Ordinal);
        Assert.Contains("For a more detailed list, see HELP COLORS", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ColourNumber_SetsTheDefaultForeground()
    {
        Fixture f = Setup();

        Assert.Contains("{xOK", f.Run("colour 12"), StringComparison.Ordinal);
        Assert.Equal(12, f.Actor.Color);
    }

    [Fact]
    public void ColourSeventeen_IsStoredAsThePlainDefault()
    {
        Fixture f = Setup();

        f.Run("colour 17");

        Assert.Equal(0, f.Actor.Color);
    }

    [Fact]
    public void ColourChannel_SetsTheOverrideAndConfirms()
    {
        Fixture f = Setup();

        string text = f.Run("colour gossip 5");

        Assert.Contains("gossip channel set.", text, StringComparison.Ordinal);
        Assert.Equal(5, f.Actor.ChannelColours[AnsiChannel.Gossip]);
    }

    [Fact]
    public void ColourChannel_AcceptsTheLongestChannelWordFirst()
    {
        Fixture f = Setup();

        f.Run("colour cgossip 3");

        Assert.Equal(3, f.Actor.ChannelColours[AnsiChannel.ClanGossip]);
        Assert.Equal(0, f.Actor.ChannelColours[AnsiChannel.Gossip]);
    }

    [Fact]
    public void ColourChannel_RefusesASelectionPastThePalette()
    {
        Fixture f = Setup();

        string text = f.Run("colour gossip 18");

        Assert.Contains(ColourCommands.OutOfRangeLine, text, StringComparison.Ordinal);
        Assert.Equal(0, f.Actor.ChannelColours[AnsiChannel.Gossip]);
    }

    [Fact]
    public void Colour_WithOnlyAChannel_PrintsTheSyntax()
    {
        Fixture f = Setup();

        Assert.Contains(
            ColourCommands.SyntaxLine,
            f.Run("colour gossip"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Colour_WithAnUnknownChannel_PrintsTheSyntax()
    {
        Fixture f = Setup();

        Assert.Contains(
            ColourCommands.SyntaxLine,
            f.Run("colour nonsense 2"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Colour_WithANonNumber_PrintsTheSyntax()
    {
        Fixture f = Setup();

        Assert.Contains(
            ColourCommands.SyntaxLine,
            f.Run("colour gossip red"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Ansi_WorksWhileAsleep()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        actor.Position = Positions.Sleeping;

        string text = CommandFixtures.Run(world, actor, "ansi gossip 4");

        Assert.Contains("gossip channel set.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void ChannelOverrides_SurviveASaveAndLoad()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        actor.Color = 9;
        actor.ChannelColours[AnsiChannel.Say] = 14;
        actor.ChannelColours[AnsiChannel.QuestGossip] = 2;

        CharacterSaveData document = CharacterSaveData.FromCharacter(actor, DateTimeOffset.UnixEpoch);
        Character reloaded = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        document.ApplyTo(reloaded);

        Assert.Equal(9, reloaded.Color);
        Assert.Equal(14, reloaded.ChannelColours[AnsiChannel.Say]);
        Assert.Equal(2, reloaded.ChannelColours[AnsiChannel.QuestGossip]);
        Assert.Equal(0, reloaded.ChannelColours[AnsiChannel.Gossip]);
    }

    [Fact]
    public void AliasesAndForgottenNames_SurviveASaveAndLoad()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        actor.Aliases.Add(new CommandAlias("k", "kill"));
        actor.Aliases.Add(new CommandAlias("gc", "gossip"));
        actor.Forgotten.Add("troll");

        CharacterSaveData document = CharacterSaveData.FromCharacter(actor, DateTimeOffset.UnixEpoch);
        Character reloaded = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        document.ApplyTo(reloaded);

        Assert.Equal(["k", "gc"], reloaded.Aliases.Select(alias => alias.Name));
        Assert.Equal("kill", reloaded.Aliases[0].Substitution);
        Assert.Equal(["troll"], reloaded.Forgotten);
    }

    [Fact]
    public void ALongerAliasListInTheDocument_IsCutToTheLimit()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        CharacterSaveData document = new()
        {
            Aliases = [.. Enumerable.Range(0, 9).Select(index => new AliasSaveData
            {
                Name = $"a{index}",
                Substitution = "say",
            })],
            Forgotten = [.. Enumerable.Range(0, 9).Select(index => $"name{index}")],
        };

        document.ApplyTo(actor);

        Assert.Equal(PlayerLimits.MaxAliases, actor.Aliases.Count);
        Assert.Equal(PlayerLimits.MaxForget, actor.Forgotten.Count);
    }

    private static Fixture Setup()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character actor = CommandFixtures.CreatePlayer(world, "Actor", world.GetRoom(3001)!);

        return new Fixture(world, actor);
    }

    private sealed class Fixture(MudWorld world, Character actor)
    {
        public MudWorld World { get; } = world;

        public Character Actor { get; } = actor;

        private RecordingSink Sink { get; } = new();

        public string Run(string line)
        {
            CommandContext context = new(Actor, World, Sink);
            new Interpreter().Execute(context, line);

            return Sink.TextFor(Actor);
        }
    }
}
