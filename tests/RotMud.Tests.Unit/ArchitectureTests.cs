using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RotMud.Tests.Unit;

/// <summary>
/// The boundaries the test architecture depends on, checked against the source rather than trusted.
/// </summary>
/// <remarks>
/// These are source scans in the style of <see cref="FileSystemWriteAuditTests"/>: a rule that lives
/// only in a document is a rule that drifts. Comment lines are skipped, so prose about an API does
/// not trip the scan.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class ArchitectureTests
{
    private static readonly string Root = FindRepositoryRoot();

    private static readonly Regex SharedRandom = new(@"\bRandom\.Shared\b", RegexOptions.CultureInvariant);

    private static readonly Regex LocalWallClock = new(
        @"\bDateTime(Offset)?\.Now\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex RuntimeReflection = new(
        @"\b(?:Activator\.CreateInstance|Type\.GetType|Expression\.Compile|MethodInfo|FieldInfo|PropertyInfo|GetMethod\s*\(|GetField\s*\(|GetProperty\s*\(|GetProperties\s*\(|GetTypes\s*\(|GetCustomAttribute|Assembly\.Load|MakeGenericType|MakeGenericMethod)\b",
        RegexOptions.CultureInvariant);

    // Match a GameObject property write such as `item.WearLoc = slot`, not the save DTO's
    // `WearLoc = item.WearLoc` initializer, which reads the property rather than writing it.
    private static readonly Regex WearLocAssignment = new(
        @"\b[A-Za-z_]\w*\.WearLoc\s*=(?!=)",
        RegexOptions.CultureInvariant);

    private static readonly Regex EntityLinkAssignment = new(
        @"\b(?:NextInRoom|PrevInRoom|NextContent|PrevContent|NextLive|PrevLive)\s*=(?!=)",
        RegexOptions.CultureInvariant);


    [Fact]
    public void TheApplicationStaysOffTheRoslynHost()
    {
        XDocument server = XDocument.Load(Path.Combine(Root, "src/RotMud.Server/RotMud.Server.csproj"));
        Assert.Contains(server.Descendants("PublishAot"), element => element.Value == "true");
        Assert.Contains(server.Descendants("OptimizationPreference"), element => element.Value == "Speed");

        foreach (string project in new[] { "RotMud.Scripting", "RotMud.Scripting.Client", "RotMud.Scripting.Sidecar", "RotMud.Server.Repl", "RotMud.Headless" })
        {
            Assert.False(
                Directory.Exists(Path.Combine(Root, "src", project)),
                $"{project} was absorbed into RotMud.Server and must not return as a project.");
        }

        foreach (string project in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            XDocument document = XDocument.Load(project);

            Assert.DoesNotContain(
                document.Descendants("PackageReference"),
                element => ((string?)element.Attribute("Include"))?.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal) == true);
            Assert.DoesNotContain(
                document.Descendants("ProjectReference"),
                element => ((string?)element.Attribute("Include"))?.Contains("RotMud.Scripting", StringComparison.Ordinal) == true);
        }

        XDocument props = XDocument.Load(Path.Combine(Root, "Directory.Build.props"));
        Assert.Contains(props.Descendants("IsAotCompatible"), element => element.Value == "true");
        Assert.Contains(props.Descendants("EnableTrimAnalyzer"), element => element.Value == "true");
    }

    [Fact]
    public void RuntimeSourceContainsNoDynamicCode()
    {
        Regex dynamicCode = new(
            @"\b(?:Assembly\.Load|AssemblyLoadContext|Expression\.Compile|Activator\.CreateInstance|Reflection\.Emit|MakeGenericType|MakeGenericMethod|Type\.GetType|RequiresDynamicCode|RequiresUnreferencedCode|Microsoft\.CodeAnalysis)\b",
            RegexOptions.CultureInvariant);

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => entry.Path.StartsWith("src/", StringComparison.Ordinal))
                .Where(entry => dynamicCode.IsMatch(entry.Line))
                .Select(entry => $"{entry.Path}: {entry.Line.Trim()}")
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Runtime code must stay reflection free. Found: {string.Join(" | ", hits)}");
    }

    [Fact]
    public void SharedRandomAppearsOnlyInGameplayRandom()
    {
        const string allowed = "src/RotMud.Core/Dice/GameplayRandom.cs";

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => SharedRandom.IsMatch(entry.Line))
                .Select(entry => entry.Path)
                .Where(path => !string.Equals(path, allowed, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Random.Shared belongs to {allowed} only. Found it in: {string.Join(", ", hits)}.");
    }

    [Fact]
    public void LocalWallClockIsNeverRead()
    {
        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => LocalWallClock.IsMatch(entry.Line))
                .Select(entry => entry.Path)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Read UTC through an injected TimeProvider instead. Local clock found in: {string.Join(", ", hits)}.");
    }

    [Fact]
    public void ConsoleIsConfinedToTheHostAndTheLastResortLog()
    {
        string[] allowed =
        [
            "src/RotMud.Server/Hosting/ServerProgram.cs",
            "src/RotMud.Server/Logging/FileLogWriter.cs",
            "src/RotMud.Server/Program.cs",
        ];

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => entry.Line.Contains("Console.", StringComparison.Ordinal))
                .Select(entry => entry.Path)
                .Where(path => !allowed.Contains(path, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Console is host wiring, not engine output. Found it in: {string.Join(", ", hits)}.");
    }


    [Fact]
    public void CoreAndIoHotPathsContainNoLinkingApis()
    {
        Regex linking = new(
            @"\.(Where|Select|SelectMany|ToList|ToArray|Any|FirstOrDefault|Split|Substring|Replace)\s*\(|\bRegex\.",
            RegexOptions.CultureInvariant);

        string[] hotRoots = ["src/RotMud.Core", "src/RotMud.IO"];

        // The in-memory source is a test seam, not a parse path: it normalizes a path with
        // Replace so a Windows-built and a Linux-built key match, and nothing calls it on a pulse.
        string[] exempt = ["src/RotMud.IO/Area/IAreaFileSource.cs"];

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => hotRoots.Any(root => entry.Path.StartsWith(root + "/", StringComparison.Ordinal)))
                .Where(entry => !exempt.Contains(entry.Path, StringComparer.Ordinal))
                .Where(entry => linking.IsMatch(entry.Line))
                .Select(entry => entry.Path)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Core and IO run on the hot path. Use spans instead of LINQ, Split, Substring, Replace, or Regex: {string.Join(", ", hits)}.");
    }

    [Fact]
    public void EngineLayersContainNoRuntimeReflection()
    {
        string[] engineRoots = ["src/RotMud.Core", "src/RotMud.IO", "src/RotMud.Commands"];

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => engineRoots.Any(root => entry.Path.StartsWith(root + "/", StringComparison.Ordinal)))
                .Where(entry => RuntimeReflection.IsMatch(entry.Line))
                .Select(entry => $"{entry.Path}: {entry.Line.Trim()}")
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Core, IO, and Commands are the engine tier and must stay reflection free. Found: {string.Join(" | ", hits)}.");
    }

    [Fact]
    public void WearLocIsAssignedOnlyInTheDomain()
    {
        // SetWearLoc and RebuildEquipment are the two domain writers; the GameObject
        // constructor seeds WearLoc. The list is a ratchet: any new writer fails.
        string[] allowed =
        [
            "src/RotMud.Core/Domain/Character.Equipment.cs",
            "src/RotMud.Core/Domain/GameObject.cs",
            "src/RotMud.Server/Scripting/MemberRegistry.Generated.cs",
        ];

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => WearLocAssignment.IsMatch(entry.Line))
                .Select(entry => entry.Path)
                .Where(path => !allowed.Contains(path, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"WearLoc is written only by SetWearLoc, RebuildEquipment, and the GameObject constructor. Found a new writer in: {string.Join(", ", hits)}.");
    }

    [Fact]
    public void EntityLinksAreAssignedOnlyInTheDomain()
    {
        string[] allowed =
        [
            "src/RotMud.Core/Domain/Character.Equipment.cs",
            "src/RotMud.Core/Domain/GameObject.cs",
            "src/RotMud.Core/Domain/LiveObjectList.cs",
            "src/RotMud.Core/Domain/Room.cs",
            "src/RotMud.Server/Scripting/MemberRegistry.Generated.cs",
        ];

        List<string> hits =
        [
            .. ScanSource()
                .Where(entry => EntityLinkAssignment.IsMatch(entry.Line))
                .Select(entry => entry.Path)
                .Where(path => !allowed.Contains(path, StringComparer.Ordinal))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            hits.Count == 0,
            $"Entity links are maintained by Room, Character.Equipment, GameObject, and LiveObjectList only. Found: {string.Join(", ", hits)}.");
    }

    [Fact]
    public void ProjectReferencesFormNoCycle()
    {
        Dictionary<string, string[]> graph = ReadProjectReferences();
        HashSet<string> visited = new(StringComparer.Ordinal);
        HashSet<string> visiting = new(StringComparer.Ordinal);

        foreach (string project in graph.Keys)
        {
            Visit(project, graph, visited, visiting);
        }

        static void Visit(
            string project,
            Dictionary<string, string[]> graph,
            HashSet<string> visited,
            HashSet<string> visiting)
        {
            if (visited.Contains(project))
            {
                return;
            }

            Assert.True(visiting.Add(project), $"Project reference cycle through {project}.");

            if (graph.TryGetValue(project, out string[]? references))
            {
                foreach (string reference in references)
                {
                    Visit(reference, graph, visited, visiting);
                }
            }

            visiting.Remove(project);
            visited.Add(project);
        }
    }

    /// <summary>
    /// The non-test assemblies that may see internals: the two harnesses built from this repository
    /// that are not xUnit projects. The load harness is JavaScript, so there is no third name.
    /// </summary>
    private static readonly string[] AllowedInternalsTargets = ["RotMud.Benchmarks", "RotMud.Fuzz"];

    [Fact]
    public void EveryAllowedInternalsTargetIsAProject()
    {
        HashSet<string> projects = new(
            Directory.GetFiles(Root, "*.csproj", SearchOption.AllDirectories)
                .Where(IsRepositoryProject)
                .Select(project => Path.GetFileNameWithoutExtension(project)),
            StringComparer.Ordinal);

        // An allowance for an assembly that no longer exists reads as if the boundary were still in
        // use, and it hides the moment somebody grants internals to nothing.
        List<string> orphans =
        [
            .. AllowedInternalsTargets.Where(target => !projects.Contains(target)),
        ];

        Assert.True(
            orphans.Count == 0,
            $"Internals may be granted only to a project in this repository. Found: {string.Join(", ", orphans)}.");
    }

    [Fact]
    public void InternalsVisibleToNamesOnlyTestAssemblies()
    {
        Regex declaration = new(@"InternalsVisibleTo\s*\(?\s*(?:Include\s*=\s*)?""([^""]+)""", RegexOptions.CultureInvariant);
        string[] allowed = AllowedInternalsTargets;

        List<string> offenders = [];

        foreach (string file in Directory.GetFiles(Path.Combine(Root, "src"), "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root, file).Replace('\\', '/');

            if ((!relative.EndsWith(".cs", StringComparison.Ordinal)
                    && !relative.EndsWith(".csproj", StringComparison.Ordinal))
                || relative.Contains("/obj/", StringComparison.Ordinal)
                || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match match in declaration.Matches(File.ReadAllText(file)))
            {
                string name = match.Groups[1].Value;

                if (!name.StartsWith("RotMud.Tests", StringComparison.Ordinal)
                    && !allowed.Contains(name, StringComparer.Ordinal))
                {
                    offenders.Add($"{relative}: {name}");
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"Internals belong to the test assemblies only. Found: {string.Join(", ", offenders)}.");
    }

    [Fact]
    public void TheServerNeverReadsTheReferenceTree()
    {
        // The corpus and the help files ship under content/; rot14-src/ is read-only ground truth
        // for the port, never an input to a running server.
        List<(string Path, string Line)> offenders =
        [
            .. ScanSource().Where(line => line.Line.Contains("rot14-src", StringComparison.Ordinal)),
        ];

        Assert.True(
            offenders.Count == 0,
            $"Only content/ is read at runtime. Found: {string.Join(", ", offenders.Select(line => line.Path))}.");
    }

    private static Dictionary<string, string[]> ReadProjectReferences()
    {
        Dictionary<string, string[]> graph = new(StringComparer.Ordinal);
        XNamespace msbuild = "http://schemas.microsoft.com/developer/msbuild/2003";

        foreach (string file in Directory.GetFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            XDocument document = XDocument.Load(file);
            string project = Path.GetFileNameWithoutExtension(file);

            string[] references =
            [
                .. document.Descendants(msbuild + "ProjectReference")
                    .Select(element => (string?)element.Attribute("Include"))
                    .Where(include => !string.IsNullOrEmpty(include))
                    .Select(include => Path.GetFileNameWithoutExtension(include!.Replace('\\', '/')))
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal),
            ];

            graph[project] = references;
        }

        return graph;
    }

    private static IEnumerable<(string Path, string Line)> ScanSource()
    {
        string source = Path.Combine(Root, "src");

        foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(Root, file).Replace('\\', '/');

            if (relative.Contains("/obj/", StringComparison.Ordinal)
                || relative.Contains("/bin/", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string line in File.ReadLines(file))
            {
                ReadOnlySpan<char> trimmed = line.AsSpan().TrimStart();

                if (trimmed.StartsWith("//") || trimmed.StartsWith("/*") || trimmed.StartsWith("*"))
                {
                    continue;
                }

                yield return (relative, line);
            }
        }
    }

    private static bool IsRepositoryProject(string path)
    {
        string normalized = path.Replace('\\', '/');

        return !normalized.Contains("/obj/", StringComparison.Ordinal)
            && !normalized.Contains("/bin/", StringComparison.Ordinal);
    }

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
