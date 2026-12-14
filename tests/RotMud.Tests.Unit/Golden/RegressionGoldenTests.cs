using System.Buffers;
using System.Globalization;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using RotMud.Commands.Interp;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Serialization;
using RotMud.IO.Ansi;
using RotMud.IO.Area;
using RotMud.Server.Configuration;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit.Golden;

/// <summary>
/// The committed regression corpus: what a family of subjects produced when the goldens were last
/// reviewed, compared line for line so a change in the output is a failure rather than a new
/// expectation.
/// </summary>
/// <remarks>
/// <para>
/// A golden is a whole document rather than one asserted field, which is what makes it a
/// regression net: a field added to a save document, a colour code that shifts by one, an area
/// section that reorders, or a prompt token that loses a space all show up here, and none of them
/// would be named by the cases that cover the same subject one behaviour at a time.
/// </para>
/// <para>
/// The comparison is line oriented, so a golden is portable across the line endings a checkout
/// gives it. The byte-level contract for a prompt's missing trailing break is
/// <c>PromptByteTests</c>' job; this suite is about the text.
/// </para>
/// <para>
/// To accept a deliberate change, run the suite once with <c>ROTMUD_GOLDEN_REFRESH=1</c>, read the
/// diff, and commit the rewritten files. The variable rewrites every golden it compares and leaves
/// the case passing, so the review is the diff rather than the run.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class RegressionGoldenTests
{
    private const string RefreshVariable = "ROTMUD_GOLDEN_REFRESH";

    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    private static readonly string GoldenRoot = Path.Combine(Root, "tests", "golden");

    private static readonly DateTimeOffset SavedAt = new(2026, 11, 15, 9, 30, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions GoldenOptions = new(CharacterSaveJsonContext.Default.Options)
    {
        WriteIndented = true,
    };

    /// <summary>Every golden file and the subject that reproduces it.</summary>
    /// <remarks>
    /// Written out rather than discovered, because a golden with no subject is an orphan and a
    /// subject with no golden is a case that never runs. <see cref="EveryGoldenFileHasASubject"/>
    /// closes the other direction.
    /// </remarks>
    private static readonly Dictionary<string, Func<string>> Subjects = new(StringComparer.Ordinal)
    {
        ["ansi/colours.txt"] = AnsiColours,
        ["areas/fixture.are"] = FixtureArea,
        ["characters/fresh.json"] = FreshCharacter,
        ["characters/rich.json"] = RichCharacter,
        ["commands/command-table.txt"] = OrderedCommandTable,
        ["help/index.txt"] = HelpIndex,
        ["prompts/afk.txt"] = () => Prompt(static (_, character) => character.Comm |= CommFlags.Afk),
        ["prompts/coloured.txt"] = ColouredPrompt,
        ["prompts/default.txt"] = DefaultPrompt,
        ["prompts/immortal-tokens.txt"] = ImmortalTokens,
        ["prompts/mortal-tokens.txt"] = MortalTokens,
    };

    /// <summary>The golden files, as paths relative to <c>tests/golden</c>.</summary>
    public static TheoryData<string> Goldens { get; } = new(Subjects.Keys);

    [Theory]
    [MemberData(nameof(Goldens))]
    public void TheGoldenFileMatchesItsSubject(string path) =>
        Compare(path, Subjects[path]());

    [Fact]
    public void EveryGoldenFileHasASubject()
    {
        string[] onDisk =
        [
            .. Directory
                .EnumerateFiles(GoldenRoot, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(GoldenRoot, file).Replace('\\', '/'))
                .Order(StringComparer.Ordinal),
        ];

        string[] expected = [.. Subjects.Keys.Order(StringComparer.Ordinal)];

        Assert.Equal(expected, onDisk);
    }

    [Fact]
    public void TheDiffNamesTheFirstLineThatDrifted()
    {
        // The report is the only thing standing between a reviewer and a wall of text, so its
        // shape is pinned here rather than trusted.
        string? diff = Difference("notes.txt", "alpha\nbravo\ncharlie\n", "alpha\ndelta\ncharlie\n");

        Assert.NotNull(diff);
        Assert.Contains("notes.txt drifted at line 2", diff, StringComparison.Ordinal);
        Assert.Contains("bravo", diff, StringComparison.Ordinal);
        Assert.Contains("delta", diff, StringComparison.Ordinal);

        Assert.Null(Difference("notes.txt", "same\n", "same\r\n"));
    }

    private static readonly (string Name, string Source, bool Enabled, byte Foreground)[] AnsiCases =
    [
        ("base", "{rred{x", true, 0),
        ("bright", "{Rred{x", true, 0),
        ("alias", "{1one{7seven{x", true, 0),
        ("dark", "{Dgrey{x", true, 0),
        ("blink", "{zblink{x", true, 0),
        ("literal-brace", "{{not a token{x", true, 0),
        ("unknown", "{qzap{x", true, 0),
        ("channel", "{Ssay{x{Tshout{x", true, 0),
        ("witness", "{kwitness{x", true, 0),
        ("default-foreground", "{qred{x", true, 7),
        ("plain", "{rred{x", false, 0),
        ("no-tokens", "nothing to transform", true, 0),
    ];

    private static string AnsiColours()
    {
        StringBuilder text = new();

        text.Append("# case\tsource\ttransformed, with \\e for the escape byte and \\\\ for a backslash\n");

        foreach ((string name, string source, bool enabled, byte foreground) in AnsiCases)
        {
            AnsiColorState state = new(enabled, foreground, null);

            text.Append(name)
                .Append('\t')
                .Append(Escape(source))
                .Append('\t')
                .Append(Escape(Transform(source, state)))
                .Append('\n');
        }

        return text.ToString();
    }

    private static string Transform(string source, in AnsiColorState state)
    {
        ArrayBufferWriter<byte> buffer = new();

        AnsiParser.Write(source, buffer, state);

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static string Escape(string text)
    {
        StringBuilder builder = new(text.Length + 8);

        foreach (char value in text)
        {
            if (value == '\\')
            {
                builder.Append(@"\\");
            }
            else if (value == '\u001b')
            {
                builder.Append(@"\e");
            }
            else
            {
                builder.Append(value);
            }
        }

        return builder.ToString();
    }

    private static string FixtureArea()
    {
        // Load then write, so the golden covers the pair rather than the writer alone: a record the
        // loader reads and the writer drops is exactly the drift this is meant to catch.
        AreaFile file = AreaLoader.Load(Path.Combine(Root, "tests", "fixtures", "area", "test.are"));

        return AreaWriter.Write(WorldAssembler.Assemble([file]).Areas[0]);
    }

    private static string FreshCharacter() =>
        Document(CharacterSaveData.FromCharacter(new Character(1, "Recruit"), SavedAt));

    private static string RichCharacter()
    {
        MudWorld world = new();

        Area area = new(new AreaHeader
        {
            FileName = "golden.are",
            Name = "Golden",
            MinVnum = 3000,
            MaxVnum = 3999,
        })
        {
            Rooms = [CommandFixtures.CreateRoomData(3001)],
            Objects =
            [
                new ObjectData
                {
                    Vnum = 3101,
                    Name = "vest leather",
                    ShortDescription = "a leather vest",
                    Description = "A leather vest lies here.",
                    ItemType = ItemTypes.Clothing,
                    WearFlags = WearFlags.Take | WearFlags.WearBody,
                },
                new ObjectData
                {
                    Vnum = 3102,
                    Name = "pack backpack",
                    ShortDescription = "a backpack",
                    Description = "A backpack lies here.",
                    ItemType = ItemTypes.Container,
                    WearFlags = WearFlags.Take,
                },
                new ObjectData
                {
                    Vnum = 3103,
                    Name = "bread loaf",
                    ShortDescription = "a loaf of bread",
                    Description = "A loaf of bread lies here.",
                    ItemType = ItemTypes.Food,
                    WearFlags = WearFlags.Take,
                },
            ],
        };

        world.AddArea(area);

        Character character = CommandFixtures.CreatePlayer(world, "Ameroth", world.GetRoom(3001)!);

        character.ShortDescription = "Ameroth the Swift";
        character.LongDescription = "Ameroth stands here.";
        character.Description = "A lean figure.";
        character.Level = 42;
        character.Sex = 1;
        character.Class = 3;
        character.Race = 5;
        character.Position = Positions.Sitting;
        character.Title = "the Swift";
        character.Act = (ActFlags)(ulong)PlayerFlags.Colour;
        character.AffectedBy = AffectedBy.DetectInvis;
        character.ShieldedBy = ShieldFlags.Sanctuary;
        character.Comm = CommFlags.Compact | CommFlags.Prompt;
        character.Prompt = "<%hhp %mm %vmv> ";
        character.Prefix = "Ameroth> ";
        character.Color = 7;
        character.Experience = 123456;
        character.Alignment = -250;
        character.HitRoll = 4;
        character.DamRoll = 6;
        character.Damage = new DiceRoll(3, 8, 12);
        character.DamageType = 3;
        character.ArmorClass = [10, 20, 30, 40];
        character.Offense = OffenseFlags.Fast;
        character.Immunity = ImmunityFlags.Fire;
        character.Resistance = ResistanceFlags.Cold;
        character.Vulnerability = VulnerabilityFlags.Lightning;
        character.Form = FormFlags.Biped;
        character.Parts = PartFlags.Head;
        character.Size = 2;
        character.Material = "flesh";
        character.Conditions = [12, 30, 48, 7];
        character.Wimpy = 25;
        character.SavingThrow = -10;
        character.Currency = new Currency(2, 35, 90);
        character.Practice = 3;
        character.Train = 1;

        character.Vitals.Hit = 900;
        character.Vitals.MaxHit = 1000;
        character.Vitals.Mana = 300;
        character.Vitals.MaxMana = 400;
        character.Vitals.Move = 80;
        character.Vitals.MaxMove = 120;

        character.Dupes.Add("Shade");
        character.Tier = Character.RerollTier;

        GameObject vest = Spawn(world, 3101);
        GameObject pack = Spawn(world, 3102);
        GameObject loaf = Spawn(world, 3103);

        character.AddCarried(vest);
        character.AddCarried(pack);
        character.Wear(vest, WearSlots.Body);
        pack.AddContent(loaf);

        return Document(CharacterSaveData.FromCharacter(character, SavedAt));
    }

    private static GameObject Spawn(MudWorld world, int vnum)
    {
        GameObject item = GameObject.FromPrototype(world.GetObjectPrototype(vnum)!);
        world.AddGameObject(item);
        return item;
    }

    private static string Document(CharacterSaveData save) =>
        // The stored document is one line, which is unreadable as a diff. The golden is the same
        // document with the context's own options and indentation on, so the property names and
        // values are still the generator's; CharacterSaveDataTests pins the compact form.
        JsonSerializer.Serialize(save, GoldenOptions) + "\n";

    private static string OrderedCommandTable()
    {
        StringBuilder text = new();

        text.Append("# name\tposition\tlevel\ttier\tlog\tshow\n");

        foreach (CommandDef entry in CommandTable.Entries)
        {
            text.Append(entry.Name)
                .Append('\t')
                .Append(Number(entry.Position))
                .Append('\t')
                .Append(Number(entry.Level))
                .Append('\t')
                .Append(Number(entry.Tier))
                .Append('\t')
                .Append(entry.Log)
                .Append('\t')
                .Append(entry.Show ? "show" : "hide")
                .Append('\n');
        }

        return text.ToString();
    }

    private static string HelpIndex()
    {
        MudWorld world = WorldAssembler.Assemble(
        [
            AreaLoader.Load(Path.Combine(Root, "tests", "fixtures", "area", "help.are")),
            AreaLoader.Load(Path.Combine(Root, "content", "licensing.are")),
        ]);

        StringBuilder text = new();

        text.Append("# level\tkeywords\n");

        foreach (HelpData help in world.Helps)
        {
            text.Append(Number(help.Level))
                .Append('\t')
                .Append(help.Keywords)
                .Append('\n');
        }

        return text.ToString();
    }

    private static string DefaultPrompt() => Prompt(static (_, character) =>
    {
        character.Prompt = Character.DefaultPrompt;
    });

    private static string ColouredPrompt() => Prompt(static (_, character) =>
    {
        character.Act = (ActFlags)(ulong)PlayerFlags.Colour;
        character.Prompt = "{c<%h{whp{x {g%m{yM{x {b%v{mv{x} ";
    });

    private static string ImmortalTokens() => Prompt(static (_, character) =>
    {
        character.Level = 102;
        character.Prompt = "<%h %o %z %O %R> ";
    });

    private static string MortalTokens() => Prompt(static (_, character) =>
    {
        character.Prompt = "<%h/%H %m/%M %v/%V %x/%X %a %p,%g,%s %e %r %o %z %O %R%c>";
        character.Experience = 4200;
        character.Alignment = 750;
        character.Currency = new Currency(1, 2, 3);
        character.Vitals.Hit = 42;
        character.Vitals.MaxHit = 90;
    });

    private static string Prompt(Action<MudWorld, Character> configure)
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001, "The Golden Room"));
        Character character = CommandFixtures.CreatePlayer(world, "Golden", world.GetRoom(3001)!);
        character.Comm = CommFlags.Prompt;

        DescriptorData session = new(1, new ConnectionChannel(), new OutboundBuffer(), "golden");
        session.TrySetState(ConnectionState.Playing);
        session.Character = character;

        configure(world, character);

        session.PromptPending = true;
        new PromptWriter(world).Flush(session);

        return Text(session);
    }

    private static string Text(DescriptorData session)
    {
        StringBuilder builder = new();

        while (session.Output.TryRead(out OutboundChunk chunk))
        {
            if (chunk.MessageType == WebSocketMessageType.Text)
            {
                builder.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
            }

            session.Output.Release(chunk);
        }

        return builder.ToString();
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static void Compare(string path, string actual)
    {
        string file = Path.Combine(GoldenRoot, path);

        if (Environment.GetEnvironmentVariable(RefreshVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, actual);
            return;
        }

        Assert.True(
            File.Exists(file),
            $"tests/golden/{path} is missing. Run the suite with {RefreshVariable}=1 to write it, then read the diff.");

        string? difference = Difference(path, File.ReadAllText(file), actual);

        Assert.True(difference is null, difference);
    }

    /// <summary>Describes how two documents differ, or null when they are the same text.</summary>
    /// <remarks>
    /// A line count on its own says nothing about what changed, so the report names the first
    /// differing line, quotes both sides, and shows the lines either side of it. Line endings are
    /// normalised first, because a golden's checkout should not decide whether the suite passes.
    /// </remarks>
    private static string? Difference(string path, string expected, string actual)
    {
        string[] want = Lines(expected);
        string[] got = Lines(actual);

        int shared = Math.Min(want.Length, got.Length);
        int index = 0;

        while (index < shared && want[index].Equals(got[index], StringComparison.Ordinal))
        {
            index++;
        }

        if (index == want.Length && index == got.Length)
        {
            return null;
        }

        StringBuilder message = new();

        message.Append("tests/golden/")
            .Append(path)
            .Append(" drifted at line ")
            .Append(Number(index + 1))
            .Append(" (golden ")
            .Append(Number(want.Length))
            .Append(" lines, output ")
            .Append(Number(got.Length))
            .Append(" lines).\n");

        message.Append("  golden: ").Append(index < want.Length ? want[index] : "(ends here)").Append('\n');
        message.Append("  output: ").Append(index < got.Length ? got[index] : "(ends here)").Append('\n');

        for (int before = Math.Max(0, index - 2); before < index; before++)
        {
            message.Append("  before: ")
                .Append(Number(before + 1))
                .Append(": ")
                .Append(want[before])
                .Append('\n');
        }

        for (int after = index + 1; after < Math.Min(index + 3, shared); after++)
        {
            message.Append("  after:  ")
                .Append(Number(after + 1))
                .Append(": ")
                .Append(want[after])
                .Append('\n');
        }

        return message.Append("Run the suite with ").Append(RefreshVariable).Append("=1 to accept the new output.").ToString();
    }

    private static string[] Lines(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
}
