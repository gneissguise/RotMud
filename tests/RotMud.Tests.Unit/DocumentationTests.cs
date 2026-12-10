using System.Text.RegularExpressions;

namespace RotMud.Tests.Unit;

/// <summary>
/// The documentation set stays honest: every relative link resolves, no page uses an em or en
/// dash, every reference page says what it is, and the index lists every page.
/// </summary>
/// <remarks>
/// These are the four rules the 2026-11-04 documentation pass left behind, and each one caught a
/// real fault while the reference set was being split into subsystem pages. The checks read the
/// files straight from disk because the question is about the repository rather than about a
/// running host, and none of them needs a fixture.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class DocumentationTests
{
    private static readonly string Root = FindRepositoryRoot();

    private static readonly string Docs = Path.Combine(Root, "docs");

    /// <summary>
    /// The Markdown files at the repository root, which the rules apply to along with every page
    /// under <c>docs/</c>.
    /// </summary>
    /// <remarks>
    /// Written out rather than scanned, so a new root document is a deliberate edit here. The
    /// licensing notice belongs on the list for the obvious reason: it is the page a reader is told
    /// to consult before touching upstream code, so a dead link in it is worse than anywhere else.
    /// </remarks>
    private static readonly string[] RootDocuments =
    [
        "README.md",
        "ARCHITECTURE.md",
        "ROADMAP.md",
        "CHANGELOG.md",
        "CONTRIBUTING.md",
        "THIRD-PARTY-NOTICES.md",
    ];

    /// <summary>Every Markdown file the rules apply to, as a path relative to the repository.</summary>
    public static TheoryData<string> Documents { get; } = [.. EnumerateDocuments()];

    [Theory]
    [MemberData(nameof(Documents))]
    public void EveryRelativeLinkResolves(string document)
    {
        string path = Path.Combine(Root, document);
        string directory = Path.GetDirectoryName(path)!;
        string text = File.ReadAllText(path);

        foreach (Match match in Regex.Matches(text, @"\]\(([^)\s]+)\)"))
        {
            string target = match.Groups[1].Value;

            if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
                || target.StartsWith('#'))
            {
                continue;
            }

            int anchor = target.IndexOf('#');
            if (anchor >= 0)
            {
                target = target[..anchor];
            }

            if (target.Length == 0)
            {
                continue;
            }

            string resolved = Path.GetFullPath(Path.Combine(directory, target));

            Assert.True(
                File.Exists(resolved),
                $"{document} links to {target}, which does not exist.");
        }
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void NoDocumentUsesAnEmOrEnDash(string document)
    {
        string text = File.ReadAllText(Path.Combine(Root, document));

        Assert.DoesNotContain('\u2014', text);
        Assert.DoesNotContain('\u2013', text);
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void EveryReferencePageOpensWithAStatusLine(string document)
    {
        // The four living documents at the repository root are not reference pages, and the index
        // is navigation rather than a page about the engine, so neither carries a status line.
        if (!document.StartsWith("docs/", StringComparison.Ordinal)
            || string.Equals(document, "docs/README.md", StringComparison.Ordinal))
        {
            return;
        }

        string[] head =
        [
            .. File.ReadAllLines(Path.Combine(Root, document)).Take(8),
        ];

        Assert.Contains(head, line => line.StartsWith("**Status:**", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryRootDocumentIsAudited()
    {
        HashSet<string> audited = new(RootDocuments, StringComparer.Ordinal);

        List<string> missing =
        [
            .. Directory.EnumerateFiles(Root, "*.md")
                .Select(file => Path.GetFileName(file))
                .Where(name => !audited.Contains(name))
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            missing.Count == 0,
            $"A Markdown file at the repository root has to be added to RootDocuments so the link, dash, and status rules reach it. Missing: {string.Join(", ", missing)}.");
    }

    [Fact]
    public void EveryNamedRootDocumentExists()
    {
        List<string> gone =
        [
            .. RootDocuments.Where(name => !File.Exists(Path.Combine(Root, name))),
        ];

        Assert.True(
            gone.Count == 0,
            $"RootDocuments names a file that is not there, so the rules audit nothing. Missing: {string.Join(", ", gone)}.");
    }

    [Fact]
    public void EveryReferencePageIsIndexed()
    {
        string index = File.ReadAllText(Path.Combine(Docs, "README.md"));

        IEnumerable<string> pages = Directory
            .EnumerateFiles(Docs, "*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Docs, file).Replace('\\', '/'))
            .Where(page => !string.Equals(page, "README.md", StringComparison.Ordinal));

        // A page nobody can reach from the index is a page nobody reads, which is how the old set
        // drifted out of date in the first place.
        Assert.All(
            pages,
            page => Assert.Contains($"({page}", index, StringComparison.Ordinal));
    }

    private static string[] EnumerateDocuments()
    {
        IEnumerable<string> docs = Directory
            .EnumerateFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'));

        return [.. RootDocuments, .. docs.Order(StringComparer.Ordinal)];
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RotMud.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Could not find the repository root above the test binary.");
    }
}
