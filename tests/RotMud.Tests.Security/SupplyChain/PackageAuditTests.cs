using System.Diagnostics;
using System.Text.RegularExpressions;
using RotMud.Server.Configuration;
using RotMud.TestKit;

namespace RotMud.Tests.Security;

/// <summary>
/// The vulnerable-package gate: an advisory fails it, an audit that could not answer is not a pass,
/// and every reference in the tree is pinned to a version rather than a range.
/// </summary>
/// <remarks>
/// <para>
/// The gate is <c>tools/package_audit.py</c>, the program <c>tools/security-check.sh</c> runs on the
/// output of <c>dotnet list package --vulnerable</c>. It moved out of the shell script for this
/// suite: the three exit codes are the decision, and a decision nobody can feed a fixture to is a
/// decision nobody has tested. The cases read committed JSON rather than asking NuGet, because an
/// advisory feed is a network service and a suite that needs one is a suite that fails on a train.
/// </para>
/// <para>
/// The last case is the other half of the supply chain: a floating version picks up a new package
/// without a review, so every <c>PackageReference</c> in the tree has to name an exact version.
/// </para>
/// </remarks>
[Trait("Suite", "Security")]
[Trait("Speed", "Slow")]
public class PackageAuditTests
{
    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    private static readonly string Audit = Path.Combine(Root, "tools", "package_audit.py");

    private static readonly Regex PinnedVersion = new(
        @"Version=""\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?""",
        RegexOptions.CultureInvariant);

    private static readonly Regex Reference = new(
        """<PackageReference\s+Include="([^"]+)"(?<rest>[^>]*)>""",
        RegexOptions.CultureInvariant);

    [Fact]
    public void AnAdvisoryFailsTheGate()
    {
        using TempDirectory directory = new();

        (int exit, string output) = Run(directory, """
            {
              "version": 1,
              "sources": [ "https://api.nuget.org/v3/index.json" ],
              "projects": [
                {
                  "path": "/src/RotMud.Server/RotMud.Server.csproj",
                  "frameworks": [
                    {
                      "framework": "net10.0",
                      "topLevelPackages": [
                        {
                          "id": "Example.Package",
                          "requestedVersion": "1.0.0",
                          "resolvedVersion": "1.0.0",
                          "vulnerabilities": [
                            { "severity": "High", "advisoryurl": "https://example.test/GHSA-1" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """);

        Assert.Equal(1, exit);
        Assert.Contains("RotMud.Server.csproj: Example.Package 1.0.0 High https://example.test/GHSA-1", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ATransitiveAdvisoryIsFoundInTheSamePass()
    {
        using TempDirectory directory = new();

        (int exit, string output) = Run(directory, """
            {
              "sources": [ "https://api.nuget.org/v3/index.json" ],
              "projects": [
                {
                  "path": "/tests/RotMud.Tests.Unit/RotMud.Tests.Unit.csproj",
                  "frameworks": [
                    {
                      "framework": "net10.0",
                      "transitivePackages": [
                        {
                          "id": "Deep.Dependency",
                          "resolvedVersion": "2.3.4",
                          "vulnerabilities": [
                            { "severity": "Critical", "advisoryurl": "https://example.test/GHSA-2" }
                          ]
                        }
                      ]
                    }
                  ]
                }
              ]
            }
            """);

        Assert.Equal(1, exit);
        Assert.Contains("Deep.Dependency 2.3.4 Critical", output, StringComparison.Ordinal);
    }

    [Fact]
    public void ACleanAuditPassesWithNoOutput()
    {
        using TempDirectory directory = new();

        (int exit, string output) = Run(directory, """
            {
              "sources": [ "https://api.nuget.org/v3/index.json" ],
              "projects": [ { "path": "/src/RotMud.Core/RotMud.Core.csproj", "frameworks": [ { "framework": "net10.0" } ] } ]
            }
            """);

        Assert.Equal(0, exit);
        Assert.True(output.Length == 0, $"A clean audit printed: {output}");
    }

    [Theory]
    [InlineData("""{ "projects": [] }""", "no advisory source")]
    [InlineData("""{ "sources": [], "projects": [] }""", "no advisory source")]
    [InlineData("not json", "not readable JSON")]
    [InlineData("", "not readable JSON")]
    public void AnAuditThatCouldNotAnswerIsNotAPass(string document, string expected)
    {
        using TempDirectory directory = new();

        (int exit, string output) = Run(directory, document);

        Assert.Equal(2, exit);
        Assert.Contains(expected, output, StringComparison.Ordinal);
    }

    [Fact]
    public void TheGateIsWiredIntoTheSecurityCheck()
    {
        string script = File.ReadAllText(Path.Combine(Root, "tools", "security-check.sh"));

        Assert.Contains("tools/package_audit.py", script, StringComparison.Ordinal);
        Assert.Contains("\"$out/vulnerable-packages.json\"", script, StringComparison.Ordinal);

        // The check has to run the gate rather than its own copy of the parsing.
        Assert.DoesNotContain("the audit output is not readable JSON", script, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryPackageReferenceIsPinnedToAnExactVersion()
    {
        List<string> offenders = [];

        foreach (string project in ProjectFiles())
        {
            foreach (Match match in Reference.Matches(File.ReadAllText(project)))
            {
                if (!PinnedVersion.IsMatch(match.Groups["rest"].Value))
                {
                    offenders.Add($"{Path.GetFileName(project)}: {match.Groups[1].Value}");
                }
            }
        }

        Assert.True(
            offenders.Count == 0,
            $"A package without an exact version is a package nobody reviewed: {string.Join(", ", offenders)}.");
    }

    private static (int Exit, string Output) Run(TempDirectory directory, string document)
    {
        string path = Path.Combine(directory.Path, "audit.json");
        File.WriteAllText(path, document);

        ProcessStartInfo start = new("python3")
        {
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        start.ArgumentList.Add(Audit);
        start.ArgumentList.Add(path);

        using Process process = Process.Start(start)!;

        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();

        return (process.ExitCode, output);
    }

    private static IEnumerable<string> ProjectFiles() =>
        Directory
            .EnumerateFiles(Root, "*.csproj", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
}
