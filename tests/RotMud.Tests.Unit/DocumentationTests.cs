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

    /// <summary>Every Markdown file the rules apply to, as a path relative to the repository.</summary>
    public static TheoryData<string> Documents { get; } = new(EnumerateDocuments());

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

        string[] head = File.ReadAllLines(Path.Combine(Root, document))
            .Take(8)
            .ToArray();

        Assert.Contains(head, line => line.StartsWith("**Status:**", StringComparison.Ordinal));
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
        string[] roots =
        [
            "README.md",
            "ROADMAP.md",
            "CHANGELOG.md",
            "CONTRIBUTING.md",
        ];

        IEnumerable<string> docs = Directory
            .EnumerateFiles(Path.Combine(Root, "docs"), "*.md", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'));

        return [.. roots, .. docs.Order(StringComparer.Ordinal)];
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
