using System.Security.Cryptography;
using System.Text;

namespace RotMud.Server.Persistence.Migrations;

/// <summary>
/// One version of the schema: a directory holding the statement that applies it and the statement
/// that takes it back out again.
/// </summary>
/// <remarks>
/// A version is a directory named <c>NNNN_name</c> under the migrations root, where the leading
/// digits are the version and the rest names it. Both <c>up.sql</c> and <c>down.sql</c> are
/// required: a version a database cannot leave is a version nobody can test, so a half-written
/// migration is refused at load rather than when an operator needs the way out.
/// </remarks>
public sealed record MigrationScript
{
    /// <summary>Name of the statement that applies a version.</summary>
    public const string UpFileName = "up.sql";

    /// <summary>Name of the statement that reverts a version.</summary>
    public const string DownFileName = "down.sql";

    private MigrationScript(
        int version,
        string name,
        string upSql,
        string downSql,
        string checksum,
        string downChecksum)
    {
        Version = version;
        Name = name;
        UpSql = upSql;
        DownSql = downSql;
        Checksum = checksum;
        DownChecksum = downChecksum;
    }

    /// <summary>Version number, which is the leading digits of the directory name.</summary>
    public int Version { get; }

    /// <summary>Name from the directory, after the digits.</summary>
    public string Name { get; }

    /// <summary>Statement that applies the version, read from <c>up.sql</c>.</summary>
    public string UpSql { get; }

    /// <summary>Statement that reverts the version, read from <c>down.sql</c>.</summary>
    public string DownSql { get; }

    /// <summary>Lowercase hex SHA-256 of <c>up.sql</c>, which is what the ledger records.</summary>
    public string Checksum { get; }

    /// <summary>
    /// Lowercase hex SHA-256 of <c>down.sql</c>, recorded alongside the up checksum so both halves
    /// of a version are immutable once it has run.
    /// </summary>
    public string DownChecksum { get; }

    /// <summary>What a log line or an error calls this version, for example <c>0001_initial_schema</c>.</summary>
    public string Label => Version.ToString("D4", System.Globalization.CultureInfo.InvariantCulture) + "_" + Name;

    /// <summary>Reads one version from a directory.</summary>
    /// <param name="directory">Directory holding <c>up.sql</c> and <c>down.sql</c>.</param>
    /// <returns>The version.</returns>
    /// <exception cref="MigrationException">
    /// The directory is not named for a version, or a statement is missing.
    /// </exception>
    public static MigrationScript Load(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        string folder = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));

        if (!TryParseName(folder, out int version, out string name))
        {
            throw new MigrationException(
                $"Migration directory '{folder}' is not named <NNNN>_<name>, for example 0001_initial_schema.");
        }

        string upPath = Path.Combine(directory, UpFileName);
        string downPath = Path.Combine(directory, DownFileName);

        if (!File.Exists(upPath))
        {
            throw new MigrationException($"Migration {folder} has no {UpFileName}.");
        }

        if (!File.Exists(downPath))
        {
            throw new MigrationException(
                $"Migration {folder} has no {DownFileName}. A version the database cannot leave is not accepted.");
        }

        byte[] image = File.ReadAllBytes(upPath);
        byte[] downImage = File.ReadAllBytes(downPath);

        return new MigrationScript(
            version,
            name,
            Encoding.UTF8.GetString(image),

            // ReadAllText rather than a decode of the bytes, because it drops a byte order mark that
            // SQLite would otherwise see as the first token of the statement.
            File.ReadAllText(downPath),
            Convert.ToHexString(SHA256.HashData(image)).ToLowerInvariant(),
            Convert.ToHexString(SHA256.HashData(downImage)).ToLowerInvariant());
    }

    /// <summary>Splits a directory name into a version and a name.</summary>
    /// <param name="folder">Directory name, for example <c>0001_initial_schema</c>.</param>
    /// <param name="version">Parsed version.</param>
    /// <param name="name">Parsed name.</param>
    /// <returns>Whether the name is a version directory.</returns>
    /// <remarks>
    /// The digits are not padded to four everywhere: <c>1_a</c> is version one, because ordering is
    /// numeric rather than lexical and a project that reaches ten scripts should not have to know.
    /// </remarks>
    public static bool TryParseName(string folder, out int version, out string name)
    {
        version = 0;
        name = "";

        if (string.IsNullOrEmpty(folder))
        {
            return false;
        }

        int split = folder.IndexOf('_', StringComparison.Ordinal);

        if (split <= 0 || split == folder.Length - 1)
        {
            return false;
        }

        if (!int.TryParse(
            folder.AsSpan(0, split),
            System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture,
            out version) || version < 1)
        {
            return false;
        }

        name = folder[(split + 1)..];

        return true;
    }
}

/// <summary>
/// Every version the build ships, in the order they apply.
/// </summary>
/// <remarks>
/// The catalogue is read once from disk and reused, because the checksums are computed while
/// reading and a process needs them for one boot. It is an immutable input, like the area corpus:
/// the process reads these files and never writes them.
/// </remarks>
public sealed class MigrationCatalog
{
    private static readonly Lazy<MigrationCatalog> LazyShipped = new(() => Load(ResolveShippedDirectory()));

    private readonly Dictionary<int, MigrationScript> _byVersion;

    private MigrationCatalog(IReadOnlyList<MigrationScript> scripts)
    {
        Scripts = scripts;
        _byVersion = scripts.ToDictionary(script => script.Version);
    }

    /// <summary>The migrations that ship with this build, loaded from the directory above the binaries.</summary>
    public static MigrationCatalog Shipped => LazyShipped.Value;

    /// <summary>Scripts in ascending version order.</summary>
    public IReadOnlyList<MigrationScript> Scripts { get; }

    /// <summary>Highest version a build knows about, or zero when it ships none.</summary>
    public int NewestVersion => Scripts.Count == 0 ? 0 : Scripts[^1].Version;

    /// <summary>Reads every version from a directory.</summary>
    /// <param name="directory">Directory holding one subdirectory per version.</param>
    /// <returns>The catalogue, in ascending order.</returns>
    /// <exception cref="MigrationException">
    /// The directory does not exist, two versions share a number, or a version is malformed.
    /// </exception>
    public static MigrationCatalog Load(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        if (!Directory.Exists(directory))
        {
            throw new MigrationException(
                $"The migrations directory '{directory}' does not exist. Bake it into the image, or set RotMud:MigrationsDirectory.");
        }

        List<MigrationScript> scripts = [];

        foreach (string child in Directory.GetDirectories(directory))
        {
            scripts.Add(MigrationScript.Load(child));
        }

        scripts.Sort((left, right) => left.Version.CompareTo(right.Version));

        for (int index = 1; index < scripts.Count; index++)
        {
            if (scripts[index].Version == scripts[index - 1].Version)
            {
                throw new MigrationException(
                    $"Migrations {scripts[index - 1].Label} and {scripts[index].Label} both claim version "
                    + $"{scripts[index].Version.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
            }
        }

        return new MigrationCatalog(scripts);
    }

    /// <summary>Finds one version.</summary>
    /// <param name="version">Version to look for.</param>
    /// <returns>The script, or null when this build does not ship it.</returns>
    public MigrationScript? Find(int version) => _byVersion.GetValueOrDefault(version);

    /// <summary>
    /// Finds the shipped directory by walking up from the binaries, which is what makes a test host
    /// and a development run agree about where the scripts live.
    /// </summary>
    /// <returns>Absolute path of the migrations directory.</returns>
    /// <exception cref="MigrationException">No <c>migrations</c> directory exists above the binaries.</exception>
    private static string ResolveShippedDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "content", "migrations");

            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new MigrationException(
            $"No content/migrations directory was found above '{AppContext.BaseDirectory}'. A host that loads the "
            + "shipped migrations has to be started from the repository or a published image that carries them.");
    }
}
