using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RotMud.Tests;

/// <summary>
/// The test tree's shape: where test code may live, what it is called, and how the projects relate.
/// </summary>
/// <remarks>
/// These rules hold before and after the five-project split. They are the part of the architecture
/// that does not need the split to exist, which is why they land with 12.14 rather than 12.17: the
/// split depends on this milestone, so a layout test that waited for the split would be a cycle.
/// </remarks>
public class TestLayoutTests
{
    private static readonly string Root = FindRepositoryRoot();

    private static readonly Regex TestAttribute = new(
        @"^\s*\[\s*(Fact|Theory)\b",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex Declaration = new(
        @"^\s*(?:public|internal)\s+(?:(?:sealed|static|abstract|partial)\s+)*class\s+([A-Za-z0-9_]+)",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly Regex Namespace = new(
        @"^\s*namespace\s+([A-Za-z0-9_.]+)\s*;",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    private static readonly string[] AllowedNamespacePrefixes =
    [
        "RotMud.Tests",
        "RotMud.TestKit",
        "RotMud.Fuzz",
        "RotMud.LoadTests",
    ];

    [Fact]
    public void NoTestAttributesOutsideTheTestTree()
    {
        List<string> offenders = [];

        foreach (string root in new[] { "src", "benchmarks", "tools" })
        {
            string path = Path.Combine(Root, root);

            if (!Directory.Exists(path))
            {
                continue;
            }

            offenders.AddRange(
                Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories)
                    .Where(IsSourceFile)
                    .Where(file => TestAttribute.IsMatch(File.ReadAllText(file)))
                    .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/')));
        }

        Assert.True(
            offenders.Count == 0,
            $"Tests belong under tests/. Found attributes in: {string.Join(", ", offenders)}.");
    }

    [Fact]
    public void EveryTestFileDeclaresATestNamespace()
    {
        List<string> offenders = [];

        foreach (string file in TestSourceFiles())
        {
            Match match = Namespace.Match(File.ReadAllText(file));

            if (!match.Success
                || !AllowedNamespacePrefixes.Any(prefix =>
                    match.Groups[1].Value.Equals(prefix, StringComparison.Ordinal)
                    || match.Groups[1].Value.StartsWith(prefix + ".", StringComparison.Ordinal)))
            {
                offenders.Add(Path.GetRelativePath(Root, file).Replace('\\', '/'));
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"Every test file names a namespace under {string.Join(", ", AllowedNamespacePrefixes)}. Found: {string.Join(", ", offenders)}.");
    }

    [Fact]
    public void EveryFileWithTestsHasAMatchingTestClass()
    {
        List<string> offenders = [];

        foreach (string file in TestSourceFiles())
        {
            string text = File.ReadAllText(file);

            if (!TestAttribute.IsMatch(text))
            {
                continue;
            }

            string stem = Path.GetFileNameWithoutExtension(file);
            string[] classes =
            [
                .. Declaration.Matches(text).Select(match => match.Groups[1].Value),
            ];

            if (!classes.Contains(stem, StringComparer.Ordinal)
                || !classes.Any(name => name.EndsWith("Tests", StringComparison.Ordinal)))
            {
                offenders.Add(Path.GetRelativePath(Root, file).Replace('\\', '/'));
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"A file with tests is named for one of its classes and declares a class ending in Tests. Found: {string.Join(", ", offenders)}.");
    }

    [Fact]
    public void TestClassNamesAreUnique()
    {
        Dictionary<string, string> seen = new(StringComparer.Ordinal);
        List<string> duplicates = [];

        foreach (string file in TestSourceFiles())
        {
            string text = File.ReadAllText(file);

            if (!TestAttribute.IsMatch(text))
            {
                continue;
            }

            string relative = Path.GetRelativePath(Root, file).Replace('\\', '/');

            foreach (Match match in Declaration.Matches(text))
            {
                string name = match.Groups[1].Value;

                if (!name.EndsWith("Tests", StringComparison.Ordinal))
                {
                    continue;
                }

                if (seen.TryGetValue(name, out string? first))
                {
                    duplicates.Add($"{name} in {first} and {relative}");
                }
                else
                {
                    seen[name] = relative;
                }
            }
        }

        Assert.True(
            duplicates.Count == 0,
            $"A test class name is declared once. Duplicates: {string.Join(", ", duplicates)}.");
    }

    [Fact]
    public void TestProjectsDoNotReferenceOtherTestProjects()
    {
        List<string> offenders = [];

        foreach (string project in TestProjects())
        {
            string name = Path.GetFileNameWithoutExtension(project);

            if (!IsTestProject(name))
            {
                continue;
            }

            foreach (string reference in ProjectReferences(project))
            {
                string referencedName = Path.GetFileNameWithoutExtension(reference);

                bool allowed = referencedName.StartsWith("RotMud.", StringComparison.Ordinal)
                    ? referencedName == "RotMud.TestKit"
                        || (!referencedName.StartsWith("RotMud.Tests", StringComparison.Ordinal)
                            && referencedName is not ("RotMud.Benchmarks" or "RotMud.Fuzz" or "RotMud.LoadTests"))
                    : true;

                if (!allowed)
                {
                    offenders.Add($"{name} -> {referencedName}");
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"A test project references production code and RotMud.TestKit only. Found: {string.Join(", ", offenders)}.");
    }

    [Fact]
    public void EveryTestProjectIsRegisteredInTheSolution()
    {
        XDocument solution = XDocument.Load(Path.Combine(Root, "RotMud.slnx"));

        HashSet<string> listed = new(
            solution.Descendants()
                .Where(element => element.Name.LocalName == "Project")
                .Select(element => (string?)element.Attribute("Path"))
                .Where(path => !string.IsNullOrEmpty(path))
                .Select(path => Normalize(path!)),
            StringComparer.OrdinalIgnoreCase);

        List<string> missing =
        [
            .. TestProjects()
                .Where(project => !listed.Contains(Normalize(project)))
                .Select(project => Path.GetRelativePath(Root, project).Replace('\\', '/')),
        ];

        Assert.True(
            missing.Count == 0,
            $"Every test project is listed in RotMud.slnx. Missing: {string.Join(", ", missing)}.");
    }

    [Fact]
    public void EveryTestProjectIsANonPackableXunitProject()
    {
        List<string> offenders = [];

        foreach (string project in TestProjects())
        {
            if (!IsTestProject(Path.GetFileNameWithoutExtension(project)))
            {
                continue;
            }

            XDocument document = XDocument.Load(project);

            bool nonPackable = document.Descendants()
                .Any(element => element.Name.LocalName == "IsPackable"
                    && string.Equals(element.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase));

            bool runner = document.Descendants()
                .Any(element => element.Name.LocalName == "PackageReference"
                    && string.Equals((string?)element.Attribute("Include"), "xunit.runner.visualstudio", StringComparison.Ordinal));

            if (!nonPackable || !runner)
            {
                offenders.Add(Path.GetRelativePath(Root, project).Replace('\\', '/'));
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"A test project is non-packable and references the xUnit runner. Found: {string.Join(", ", offenders)}.");
    }

    private static IEnumerable<string> TestSourceFiles()
    {
        string tests = Path.Combine(Root, "tests");

        return Directory.GetFiles(tests, "*.cs", SearchOption.AllDirectories).Where(IsSourceFile);
    }

    private static IEnumerable<string> TestProjects() =>
        Directory.GetFiles(Path.Combine(Root, "tests"), "*.csproj", SearchOption.AllDirectories)
            .Where(IsSourceFile);

    private static bool IsSourceFile(string path)
    {
        string normalized = path.Replace('\\', '/');

        return !normalized.Contains("/obj/", StringComparison.Ordinal)
            && !normalized.Contains("/bin/", StringComparison.Ordinal)
            && !normalized.Contains("/TestResults/", StringComparison.Ordinal);
    }

    private static bool IsTestProject(string name) =>
        name.StartsWith("RotMud.Tests", StringComparison.Ordinal);

    private static IEnumerable<string> ProjectReferences(string project)
    {
        XDocument document = XDocument.Load(project);
        string directory = Path.GetDirectoryName(project)!;

        foreach (XElement element in document.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference"))
        {
            string? include = (string?)element.Attribute("Include");

            if (!string.IsNullOrEmpty(include))
            {
                yield return Path.GetFullPath(Path.Combine(directory, include.Replace('\\', '/')));
            }
        }
    }

    private static string Normalize(string path) =>
        Path.GetFullPath(Path.Combine(Root, path.Replace('\\', '/')));

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);

        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "RotMud.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not find RotMud.slnx above the test output.");
    }
}
