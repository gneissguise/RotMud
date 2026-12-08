using System.Text.RegularExpressions;

namespace RotMud.Tests.Unit;

/// <summary>
/// The static half of the one-writable-path rule: no file in the server opens anything for
/// writing except the log sink and the SQLite file the database lives in.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="ReadOnlyCorpusTests"/> is the runtime proof, but it only covers the paths a session
/// happens to reach. This test reads the source instead, so a store that reaches for the disk fails
/// the suite even if no probe exercises it. The inventory is exact in both directions: a new writer
/// fails it, and so does an allowlisted file that stopped writing, because either way the list here
/// is no longer the truth.
/// </para>
/// <para>
/// The scan covers <c>src/</c> only. Tests write temporary files on purpose, and the harnesses
/// under <c>benchmarks/</c> measure in process and are never part of the server image. Both
/// boundaries are named below rather than implied, and a project outside the scanned roots has to
/// be added to the exempt list on purpose, so a second host cannot quietly escape the rule.
/// </para>
/// <para>
/// The pattern matches the shapes a path-taking call actually takes: the <see cref="File"/> and
/// <see cref="Directory"/> mutation methods, the write-capable <c>FileMode</c> and <c>FileAccess</c>
/// values, <c>new FileStream</c>, and a <c>StreamWriter</c> constructed over a path or a file rather
/// than over a stream. A <c>StreamWriter</c> over a socket, which the REPL uses, is not a filesystem
/// write and is deliberately not matched. Comment lines are skipped, so prose about a write API does
/// not trip it. A regex is a backstop and not a proof; the runtime probe is the proof.
/// </para>
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FileSystemWriteAuditTests
{
    /// <summary>The only files allowed to name a write API, and why.</summary>
    private static readonly string[] Allowed =
    [
        // The backup writer: it creates the copy, switches it out of WAL so it is one portable
        // file, and prunes the ones retention drops. It runs from a verb an operator starts and
        // from the nightly worker, and it never writes the database itself.
        "src/RotMud.Server/Backups/SqliteBackup.cs",

        // The opt-in log sink: the one diagnostics path, off unless Logging:File:Enabled is set.
        "src/RotMud.Server/Logging/FileLogWriter.cs",

        // The verifier: it replays the shipped history into a throwaway database and deletes it
        // again, so an operator can prove a version applies and reverts without touching theirs.
        "src/RotMud.Server/Migrations/MigrationVerifier.cs",

        // The maintenance half of the ledger: `--migrate snapshot` writes the two scripts it
        // generates into the migrations directory, and the temporary file it proves them on. It
        // runs from an operator's checkout and is never reached from a boot, so the serving
        // process still writes only its database.
        "src/RotMud.Server/Migrations/SnapshotWriter.cs",

        // The database itself: it creates the directory its own file lives in, and nothing else.
        "src/RotMud.Server/Persistence/SqliteDatabase.cs",
    ];

    /// <summary>
    /// The directories whose projects must obey the rule. A new top-level project has to be placed
    /// under one of these or added to <see cref="ExemptRoots"/> with its reason.
    /// </summary>
    private static readonly string[] ScannedRoots = ["src"];

    /// <summary>Directories whose projects are outside the rule, and why.</summary>
    private static readonly (string Root, string Reason)[] ExemptRoots =
    [
        // A test writes a temporary file by design: the database, the log line, the crash input.
        ("tests", "test code writes temporary files on purpose"),

        // The benchmark harness runs in process against the libraries and never hosts a server.
        ("benchmarks", "the benchmark harness is not part of the server image"),

        // The registry generator is a build-time tool. It writes the generated source file and
        // nothing in the server image.
        ("tools", "the registry generator is a build-time tool"),
    ];

    private static readonly Regex WriteCalls = new(
        """
        \bFile\.(WriteAllText|WriteAllBytes|WriteAllLines|AppendAllText|AppendAllLines|AppendText|CreateText|Create|Copy|Move|Delete|Replace|OpenWrite|SetUnixFileMode|SetAttributes|SetLastWriteTime|SetCreationTime)\b
        | \bDirectory\.(CreateDirectory|Delete|Move)\b
        | \bFileMode\.(Create|CreateNew|Append|OpenOrCreate|Truncate)\b
        | \bFileAccess\.(Write|ReadWrite)\b
        | new\s+FileStream\b
        | new\s+StreamWriter\(\s*(?:new\s+FileStream|File\.|Path\.|IOPath\.|"|@")
        """,
        RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant);

    [Fact]
    public void OnlyTheLogSinkAndTheDatabaseOpenAnythingForWriting()
    {
        string root = RepositoryRoot();
        List<string> writers = [];

        foreach (string scanned in ScannedRoots)
        {
            string source = Path.Combine(root, scanned);

            Assert.True(Directory.Exists(source), $"Expected the source tree at {source}.");

            writers.AddRange(
                Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                    .Where(IsSourceFile)
                    .Where(CallsAWrite)
                    .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')));
        }

        Assert.Equal(Allowed, writers.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryProjectIsUnderAScannedOrAnExemptRoot()
    {
        string root = RepositoryRoot();

        List<string> unplaced =
        [
            .. Directory.GetFiles(root, "*.csproj", SearchOption.AllDirectories)
                .Where(IsSourceFile)
                .Select(project => Path.GetRelativePath(root, project).Replace('\\', '/'))
                .Where(project =>
                {
                    string top = project.Split('/')[0];

                    return !ScannedRoots.Contains(top, StringComparer.Ordinal)
                        && !ExemptRoots.Any(exempt => exempt.Root.Equals(top, StringComparison.Ordinal));
                })
                .Order(StringComparer.Ordinal),
        ];

        Assert.True(
            unplaced.Count == 0,
            $"A project outside the scanned roots has to be listed in ExemptRoots with its reason, or the write audit will never look at it. Found: {string.Join(", ", unplaced)}.");
    }

    [Fact]
    public void EveryExemptRootExists()
    {
        string root = RepositoryRoot();

        List<string> ghosts =
        [
            .. ExemptRoots
                .Where(exempt => !Directory.Exists(Path.Combine(root, exempt.Root)))
                .Select(exempt => exempt.Root),
        ];

        Assert.True(
            ghosts.Count == 0,
            $"An exemption for a directory that is gone reads as if the boundary were still in use. Found: {string.Join(", ", ghosts)}.");
    }

    /// <summary>Reads one source file, skipping comment lines.</summary>
    /// <param name="path">File to scan.</param>
    /// <returns>Whether any code line names a write API.</returns>
    private static bool CallsAWrite(string path)
    {
        foreach (string line in File.ReadLines(path))
        {
            ReadOnlySpan<char> trimmed = line.AsSpan().TrimStart();

            // // and /// are the two doc and line comment shapes, and * is a block continuation.
            if (trimmed.StartsWith("//", StringComparison.Ordinal)
                || trimmed.StartsWith("*", StringComparison.Ordinal))
            {
                continue;
            }

            if (WriteCalls.IsMatch(line))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSourceFile(string path)
    {
        string normalized = path.Replace('\\', '/');

        return !normalized.Contains("/obj/", StringComparison.Ordinal)
            && !normalized.Contains("/bin/", StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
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

        throw new InvalidOperationException("Could not find RotMud.slnx above the test binaries.");
    }
}
