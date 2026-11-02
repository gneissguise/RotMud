namespace RotMud.Server.Configuration;

/// <summary>What one <see cref="DotEnv"/> load found.</summary>
/// <param name="Applied">How many variables the file set.</param>
/// <param name="Warnings">Lines that could not be read, each naming its line number.</param>
public readonly record struct DotEnvResult(int Applied, IReadOnlyList<string> Warnings)
{
    /// <summary>A load that set nothing and found nothing wrong.</summary>
    public static DotEnvResult Empty { get; } = new(0, []);
}

/// <summary>
/// Reads a <c>.env</c> file into the process environment.
/// </summary>
/// <remarks>
/// <para>
/// A developer needs to hand the process a password without putting it in a shell profile, a
/// command line, or the repository. This is the smallest thing that does that: one <c>KEY=VALUE</c>
/// per line, read once at startup, before any option binds.
/// </para>
/// <para>
/// A variable that is already defined always wins, so a container's environment or a CI secret is
/// never overwritten by a file that happens to be lying beside the binary. Blank lines and lines
/// beginning with <c>#</c> are skipped, a leading <c>export </c> is tolerated because half the
/// shell examples in the world write it, and one layer of matching single or double quotes is
/// stripped so a value with spaces can be written plainly.
/// </para>
/// <para>
/// A line that cannot be read is reported by line number and never by content: the warning goes to
/// the startup log, and a value that leaked into a log line would defeat the file's purpose.
/// </para>
/// </remarks>
public static class DotEnv
{
    /// <summary>The file name this reads, resolved against the content root.</summary>
    public const string FileName = ".env";

    /// <summary>Reads <c>.env</c> from the content root, if it exists.</summary>
    /// <param name="contentRoot">Directory the file is expected in.</param>
    /// <returns>The number of variables set, and one warning per unreadable line.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="contentRoot"/> is null.</exception>
    public static DotEnvResult Load(string contentRoot)
    {
        ArgumentNullException.ThrowIfNull(contentRoot);

        string path = Path.Combine(contentRoot, FileName);

        if (!File.Exists(path))
        {
            return DotEnvResult.Empty;
        }

        string[] lines = File.ReadAllLines(path);
        List<string> warnings = [];
        int applied = 0;

        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index].Trim();

            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            int separator = line.IndexOf('=');

            if (separator <= 0)
            {
                warnings.Add($"{FileName} line {index + 1}: no KEY=VALUE pair, so the line was skipped.");
                continue;
            }

            string key = line[..separator].Trim();
            string value = Unquote(line[(separator + 1)..].Trim());

            if (key.Length == 0)
            {
                warnings.Add($"{FileName} line {index + 1}: no KEY=VALUE pair, so the line was skipped.");
                continue;
            }

            if (Environment.GetEnvironmentVariable(key) is not null)
            {
                // A real environment wins, which is what keeps a stray file from shadowing a
                // deployment's own configuration.
                continue;
            }

            Environment.SetEnvironmentVariable(key, value);
            applied++;
        }

        return new DotEnvResult(applied, warnings);
    }

    private static string Unquote(string value)
    {
        if (value.Length < 2)
        {
            return value;
        }

        char first = value[0];

        return first == value[^1] && (first == '"' || first == '\'')
            ? value[1..^1]
            : value;
    }
}
