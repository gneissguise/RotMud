using System.Reflection;
using System.Text.RegularExpressions;
using RotMud.Server.Configuration;

namespace RotMud.Tests.Unit.Golden;

/// <summary>
/// Every Phase 11 bug-ledger entry names the case that would fail if the defect came back, and that
/// case still exists under that name.
/// </summary>
/// <remarks>
/// <para>
/// The ledger's value is the pair: a symptom, and a case that fails when the symptom returns. A
/// milestone whose "Verify" sentence names a case that has since been renamed, folded into another
/// class, or deleted reads exactly like one that is still guarded, which is the failure this
/// catches. The mapping is written out rather than parsed from the prose because a sentence can name
/// a file, a constant, or a group of cases, and only a reader can say which one is the guard.
/// </para>
/// <para>
/// The map is checked against the roadmap in three directions: it covers every closed entry and no
/// other, each entry's own words name at least one of its guards, and every named case is found in
/// the unit assembly. Together they make a missing mapping, a stale mapping, and a renamed case the
/// same kind of failure.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LedgerMapTests
{
    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    /// <summary>The regression case, or cases, that guard each closed Phase 11 entry.</summary>
    /// <remarks>
    /// Where an entry named its guard by class or described it in prose rather than naming every
    /// case, each case of that group is listed, so 11.5's four counted-argument cases all appear.
    /// </remarks>
    private static readonly Dictionary<string, string[]> Cases = new(StringComparer.Ordinal)
    {
        ["11.1"] = ["Look_AnnouncesTheLookToTheTarget"],
        ["11.2"] = ["Peek_AnnouncesAnOrdinaryPeekerToTheTarget", "Peek_IsNoticedByThePersonPeekedAt"],
        ["11.3"] = ["Surrender_AnnouncesTheSurrendererToTheMobile"],
        ["11.4"] = ["LookAtTheSecondCarriedMapShowsThatMapsDescription"],
        ["11.5"] =
        [
            "Get_TheSecondOfTwoMatchesTakesTheSecondOne",
            "Drop_TheSecondOfTwoMatchesDropsTheSecondOne",
            "Wear_TheSecondOfTwoMatchesWearsTheSecondOne",
            "LookAtTheSecondOfTwoGuardsShowsTheSecondOne",
        ],
        ["11.6"] = ["LookIAcceptsTheContainerShortcuts"],
        ["11.7"] =
        [
            "Drop_OfAWornItem_Refuses",
            "Wear_OfAnAlreadyWornItem_Refuses",
            "Sell_RefusesAWornItem",
            "Restring_RefusesAWornPiece",
        ],
        ["11.8"] = ["LookAtSelf_AnnouncesTheLookToTheRoom", "Cast_ArmorOnOwnName_ProtectsTheCaster"],
        ["11.9"] = ["Wear_AnnouncesTheRoomLineInTheThirdPerson"],
        ["11.10"] = ["Wear_ANeckItemNamesNoSide"],
        ["11.11"] =
        [
            "Frenzy_ACalmVictimIsDescribedWithTheVictimsPronoun",
            "ChangeSex_ASecondCastingDescribesTheVictimWithTheVictimsPronoun",
        ],
        ["11.12"] = ["Arrival_ReachesReadersWhoAskedForEitherChannel"],
        ["11.13"] =
        [
            "Stat_ObjectReportsTheInstanceWearBitsNotThePrototypes",
            "Stat_ObjectDumpsThePrototypeAndTheInstance",
        ],
        ["11.14"] =
        [
            "Load_ObjIgnoresTheLevelForACopiedPrototype",
            "Load_ObjHonoursTheLevelForABuilderMadePrototype",
        ],
        ["11.15"] = ["LookIn_FindsAContainerWornAboutTheBody"],
        ["11.16"] = ["LookIn_CountsTheInventoryBeforeTheFloor"],
        ["11.17"] = ["FindLocation_CountsTheSecondCharacter", "FindLocation_CountsTheSecondObject"],
        ["11.18"] = ["FindObject_CountsTheNewestMatchFirst", "FindCharacter_CountsTheNewestMatchFirst"],
    };

    private static readonly Regex LedgerEntry = new(
        @"^- \[x\] \*\*(11\.\d+)\*\*",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    [Fact]
    public void TheMapCoversExactlyTheEntriesInTheLedger()
    {
        string[] ledger = [.. Entries().Keys.Order(StringComparer.Ordinal)];
        string[] mapped = [.. Cases.Keys.Order(StringComparer.Ordinal)];

        Assert.Equal(ledger, mapped);
    }

    [Fact]
    public void EveryEntryNamesOneOfItsGuards()
    {
        List<string> silent =
        [
            .. Entries()
                .Where(entry => Cases.TryGetValue(entry.Key, out string[]? names)
                    && !names.Any(name => entry.Value.Contains(name, StringComparison.Ordinal)))
                .Select(entry => entry.Key),
        ];

        Assert.True(
            silent.Count == 0,
            $"A ledger entry's own text must name its regression case. No mapped case appears in: {string.Join(", ", silent)}.");
    }

    [Fact]
    public void EveryMappedCaseExists()
    {
        HashSet<string> found = new(TestCaseNames(), StringComparer.Ordinal);

        List<string> missing = [];

        foreach ((string entry, string[] names) in Cases.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            missing.AddRange(names.Where(name => !found.Contains(name)).Select(name => $"{entry} names {name}"));
        }

        Assert.True(
            missing.Count == 0,
            $"A ledger entry names a regression case the test tree does not have: {string.Join(", ", missing)}.");
    }

    /// <summary>The closed Phase 11 entries, keyed by milestone id, each with its whole text.</summary>
    private static Dictionary<string, string> Entries()
    {
        string text = File.ReadAllText(Path.Combine(Root, "ROADMAP.md"));

        int start = text.IndexOf("## Phase 11: Bug Ledger", StringComparison.Ordinal);
        int end = text.IndexOf("## Phase 12:", start, StringComparison.Ordinal);

        Assert.True(start >= 0 && end > start, "ROADMAP.md no longer has a Phase 11 section above Phase 12.");

        string phase = text[start..end];
        MatchCollection matches = LedgerEntry.Matches(phase);
        Dictionary<string, string> entries = new(StringComparer.Ordinal);

        for (int index = 0; index < matches.Count; index++)
        {
            int from = matches[index].Index;
            int to = index + 1 < matches.Count ? matches[index + 1].Index : phase.Length;

            entries[matches[index].Groups[1].Value] = phase[from..to];
        }

        return entries;
    }

    /// <summary>Every fact and theory in the unit assembly, by the name its runner reports.</summary>
    private static IEnumerable<string> TestCaseNames()
    {
        foreach (Type type in typeof(LedgerMapTests).Assembly.GetTypes())
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (method.GetCustomAttributes<Xunit.FactAttribute>(inherit: true).Any())
                {
                    yield return method.Name;
                }
            }
        }
    }
}
