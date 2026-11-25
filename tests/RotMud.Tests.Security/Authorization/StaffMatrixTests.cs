using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.TestKit;

namespace RotMud.Tests.Security;

/// <summary>
/// The staff matrix: which rows of the command table four rank bands can reach, and that no row
/// reaches a band before its own.
/// </summary>
/// <remarks>
/// <para>
/// The bands are the levels the source's gates actually turn on: a mortal below the hero mark, the
/// first hero level, the first immortal level, and the top of the trust ladder. A player's trust is
/// its level, which <c>TrustResolverTests</c> pins, so each band is one number here.
/// </para>
/// <para>
/// The row counts are written out rather than derived, because that is the point of a matrix: a row
/// whose level or tier moves changes what a rank can reach, and the number that moves is what makes
/// somebody look at the row. The behavioural half is the part a table cannot state: a mortal typing
/// a staff word has to be told the same thing as a mortal typing nonsense, or the refusal itself
/// becomes a map of what exists.
/// </para>
/// </remarks>
[Trait("Suite", "Security")]
[Trait("Speed", "Fast")]
public class StaffMatrixTests
{
    private const int MortalLevel = 10;
    private const int MortalClass = 0;

    /// <summary>
    /// The bands, with the number of command-table rows each one resolves.
    /// </summary>
    /// <remarks>
    /// The counts are two short of the number of rows whose gates allow them, because two rows are
    /// shadowed by an earlier row an abbreviation reaches first: <c>go</c> resolves to <c>gossip</c>
    /// and <c>qui</c> to <c>quiet</c>, which is what the source's first-match prefix scan does with
    /// them. Both are old client aliases the table keeps and cannot reach, and
    /// <see cref="ATwoShortAliasesAreShadowedByTheRowsBeforeThem"/> names them.
    /// </remarks>
    private static readonly (string Name, int Level, int Rows)[] Bands =
    [
        ("mortal", MortalLevel, 199),
        ("hero", Levels.Hero, 215),
        ("immortal", Levels.Immortal, 247),
        ("implementor", Levels.Implementor, 306),
    ];

    /// <summary>Every row of the table, which a span cannot hand to LINQ.</summary>
    private static readonly CommandDef[] Rows = CommandTable.Entries.ToArray();

    /// <summary>Rows whose level or tier keeps them out of a mortal's reach.</summary>
    private static IEnumerable<CommandDef> StaffRows =>
        Rows.Where(row => row.Level > MortalLevel || row.Tier != 1);

    public static TheoryData<string> BandNames { get; } = new(Bands.Select(band => band.Name));

    [Theory]
    [MemberData(nameof(BandNames))]
    public void EachBandReachesTheNumberOfRowsTheMatrixRecords(string band)
    {
        (string _, int level, int expected) = Bands.Single(entry => entry.Name == band);

        int reachable = Rows.Count(row => ResolvesAt(row, level));

        Assert.Equal(expected, reachable);
    }

    [Fact]
    public void TheBandsOnlyGrow()
    {
        // A band that reached fewer rows than the one below it would mean a gate that closes as
        // trust rises, which no rule in the source produces.
        int[] counts = [.. Bands.Select(band => Rows.Count(row => ResolvesAt(row, band.Level)))];

        for (int index = 1; index < counts.Length; index++)
        {
            Assert.True(
                counts[index] >= counts[index - 1],
                $"{Bands[index].Name} reaches {counts[index]} rows, fewer than {Bands[index - 1].Name}'s {counts[index - 1]}.");
        }
    }

    [Fact]
    public void EveryStaffRowFailsBelowItsOwnBandAndResolvesAtIt()
    {
        List<string> offenders = [];

        foreach (CommandDef row in StaffRows)
        {
            int band = BandOf(row);

            if (band < 0)
            {
                offenders.Add($"{row.Name} never resolves, even at {Levels.Implementor}");
                continue;
            }

            for (int lower = 0; lower < band; lower++)
            {
                if (ResolvesAt(row, Bands[lower].Level))
                {
                    offenders.Add($"{row.Name} resolves at {Bands[lower].Name} but is gated at {row.Level}/tier {row.Tier}");
                }
            }

            if (!ResolvesAt(row, Bands[band].Level))
            {
                offenders.Add($"{row.Name} does not resolve at its own band {Bands[band].Name}");
            }
        }

        Assert.True(offenders.Count == 0, string.Join(Environment.NewLine, offenders));
    }

    [Fact]
    public void TheImplementorReachesEveryStaffRowByName()
    {
        List<string> missing =
        [
            .. StaffRows
                .Where(row => !(CommandTable.TryResolve(
                        row.Name,
                        Levels.Implementor,
                        MortalClass,
                        Levels.Implementor,
                        out CommandDef found)
                    && found.Name == row.Name))
                .Select(row => row.Name),
        ];

        Assert.True(missing.Count == 0, $"An implementor cannot resolve: {string.Join(", ", missing)}.");
    }

    [Theory]
    [InlineData(0, Levels.Hero, true)]
    [InlineData(0, Levels.Immortal, true)]
    [InlineData(Levels.TierClassMinimum, 1, true)]
    [InlineData(Levels.TierClassMinimum - 1, 1, false)]
    [InlineData(MortalClass, MortalLevel, false)]
    public void ATierRowOpensAtTheTopClassOrTheHeroMark(int characterClass, int level, bool expected)
    {
        // interp.c:534, the one gate that reads a class: a row whose tier is not 1 is for a class at
        // or above MAX_CLASS / 2, or for a hero of any class. Nothing else opens it.
        CommandDef row = Rows.First(entry => entry.Tier == 2 && entry.Level == 0);

        Assert.Equal(expected, ResolvesAt(row, level, characterClass));
    }

    [Fact]
    public void AnAbbreviationSharesTheGateOfItsLongForm()
    {
        (string Short, string Long)[] pairs =
        [
            ("reboo", "reboot"),
            ("shutdow", "shutdown"),
            ("rerol", "reroll"),
            ("prefi", "prefix"),
        ];

        foreach ((string shortName, string longName) in pairs)
        {
            CommandDef shortRow = Row(shortName);
            CommandDef longRow = Row(longName);

            Assert.Equal(shortRow.Level, longRow.Level);
            Assert.Equal(shortRow.Tier, longRow.Tier);
            Assert.Equal(BandOf(shortRow), BandOf(longRow));
        }
    }

    [Fact]
    public void AMortalCannotTellAStaffWordFromNonsense()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character mortal = CommandFixtures.CreatePlayer(world, "Novice", world.GetRoom(3001)!, MortalLevel);

        string staffWord = CommandFixtures.Run(world, mortal, "stat self");
        string nonsense = CommandFixtures.Run(world, mortal, "zzzznonsense");

        Assert.Equal(nonsense, staffWord);
        Assert.Contains("Huh?", staffWord, StringComparison.Ordinal);
    }

    [Fact]
    public void TheFirstImmortalLevelReachesStatAndTheHeroMarkDoesNot()
    {
        MudWorld world = CommandFixtures.CreateWorld(CommandFixtures.CreateRoomData(3001));
        Character hero = CommandFixtures.CreatePlayer(world, "Hero", world.GetRoom(3001)!, Levels.Hero);
        Character immortal = CommandFixtures.CreatePlayer(world, "Wizard", world.GetRoom(3001)!, Levels.Immortal);

        Assert.Contains("Huh?", CommandFixtures.Run(world, hero, "stat self"), StringComparison.Ordinal);
        Assert.DoesNotContain("Huh?", CommandFixtures.Run(world, immortal, "stat self"), StringComparison.Ordinal);
    }

    [Fact]
    public void ATwoShortAliasesAreShadowedByTheRowsBeforeThem()
    {
        // The scan takes the first row whose name starts with what was typed, so a short alias
        // declared after a longer row that begins with it can never be reached. The source keeps
        // both rows; this is what typing them answers.
        Assert.Equal("gossip", ResolveName("go", MortalLevel));
        Assert.Equal("quiet", ResolveName("qui", MortalLevel));
    }

    [Fact]
    public void AGatedRowTakesOverAnAbbreviationOnceItOpens()
    {
        // The same scan explains the other direction: goto sits before go and its gate is closed to
        // a mortal, so the abbreviation falls through to gossip; at the immortal mark the row opens
        // and "go" means teleport. An abbreviation is a function of rank, not of the word.
        Assert.Equal("gossip", ResolveName("go", MortalLevel));
        Assert.Equal("goto", ResolveName("go", Levels.Immortal));
    }

    private static string ResolveName(string word, int level) =>
        CommandTable.TryResolve(word, level, MortalClass, level, out CommandDef found) ? found.Name : "";

    private static CommandDef Row(string name) =>
        Rows.Single(entry => entry.Name == name);

    /// <summary>The first band that resolves a row, or -1 when none does.</summary>
    private static int BandOf(CommandDef row)
    {
        for (int band = 0; band < Bands.Length; band++)
        {
            if (ResolvesAt(row, Bands[band].Level))
            {
                return band;
            }
        }

        return -1;
    }

    /// <summary>Whether a player at <paramref name="level"/> resolves exactly this row.</summary>
    private static bool ResolvesAt(CommandDef row, int level, int characterClass = MortalClass) =>
        CommandTable.TryResolve(row.Name, level, characterClass, level, out CommandDef found)
        && found.Name == row.Name;
}
