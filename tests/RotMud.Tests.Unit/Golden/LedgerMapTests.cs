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
/// other, each entry's own words name at least one of its guards, and every named case is declared
/// under <c>tests/</c>. Together they make a missing mapping, a stale mapping, and a renamed case the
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

        // The entries found while Phase 12 was built, where the fault was in the harness rather than
        // in the game: a gate that reported a rate it never launched, a gate whose parsing had no
        // case, a case that passed with its guard removed, and two journeys that read an outcome
        // before it existed.
        ["11.19"] =
        [
            "AStepThatLaunchedItsRateHolds",
            "AStepTheExecutorCouldNotLaunchIsNotARateThatHeld",
            "AnAbsentDroppedCountReadsAsZero",
        ],
        ["11.20"] = ["AnAuditThatCouldNotAnswerIsNotAPass", "TheGateIsWiredIntoTheSecurityCheck"],
        ["11.21"] = ["ASnapshotNameMustBeASafeIdentifier", "AValidSnapshotNameStillWritesOneVersion"],
        ["11.22"] = ["ShellLoadsConnectsAndShowsTheBanner"],
        ["11.23"] =
        [
            "APlayedChangeIsSavedAndReadBackByTheNextLogin",
            "EveryCreationStateIsAnsweredAndTheCharacterSurvivesARelog",
        ],

        // Documentation rather than code, but the same test: a page promised the credential was
        // hidden and the only thing that is true is the listener's silence, which is what the case
        // named here pins.
        ["11.24"] = ["ThePasswordIsNeverWrittenBack", "ACorrectPasswordAndAnImmortalNameOpensTheSession"],

        // The two the dashboard work found, on the first run that read the host's own payload rather
        // than a summary: a server that answered before it had published its world, and a wrapper
        // that judged that answer once.
        ["11.25"] = ["RunAsync_PublishesTheCountsBeforeTheFirstPulse"],
        ["11.26"] = ["TheWorldGateIsPolledRatherThanReadOnce"],

        // The one the directory cases found: a swap that swept the snoops a live descriptor holds,
        // which the comment beside the pointer said it kept.
        ["11.27"] =
        [
            "SwitchInto_KeepsTheSnoopTheStaffHeld",
            "ReturnToBody_KeepsTheSnoopTheStaffHeld",
            "RebindCharacterKeepsTheSnoopsTheSessionHolds",
            "RebindCharacterLeavesAnEntryItDoesNotOwn",
        ],

        // The one the spell sweep found: a chain that arcs more times than its level pays for
        // reached a dice roll with a negative count and threw where the source dealt nothing.
        ["11.28"] = ["ChainLightningBeyondItsLevelIsWorthNothing"],

        // The one the expansion sweep found: the eight tokens that read the trigger's second argument
        // were reading the character the trigger fired for.
        ["11.29"] = ["EveryTokenNamesItsOwnActor"],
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

    /// <summary>
    /// Every fact in the test tree, by the name its runner reports.
    /// </summary>
    /// <remarks>
    /// Read from the sources rather than reflected from this assembly, because a guard belongs in
    /// whichever classification the fault showed up in: a flaky journey is watched by an E2E case and
    /// a gate's verdict by a Performance one, and neither assembly is loaded here. A name counts when
    /// it declares a method, so a mention in a comment does not satisfy the map.
    /// </remarks>
    private static IEnumerable<string> TestCaseNames()
    {
        Regex declaration = new(
            @"\b(?:void|Task|ValueTask)\s+([A-Za-z0-9_]+)\s*\(",
            RegexOptions.CultureInvariant);

        foreach (string file in Directory.EnumerateFiles(Path.Combine(Root, "tests"), "*.cs", SearchOption.AllDirectories))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);

            // [BrowserFact] wraps a fact in another attribute name, so the test is on the word
            // rather than on the attribute spelling.
            if (!text.Contains("Fact", StringComparison.Ordinal)
                && !text.Contains("Theory", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match match in declaration.Matches(text))
            {
                yield return match.Groups[1].Value;
            }
        }
    }
}
