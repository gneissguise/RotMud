using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Server.Boot;
using RotMud.Server.Configuration;
using RotMud.Server.Persistence;

namespace RotMud.TestKit;

/// <summary>
/// The checked-in fixture corpus under <c>tests/fixtures</c>, with the counts a boot is expected to
/// produce.
/// </summary>
/// <remarks>
/// <para>
/// The corpus is small on purpose. It carries one of every record a boot reads that a test can
/// count, so a loader change that drops or duplicates a record fails a known number rather than a
/// description. It is read from the repository rather than copied to the output directory, because
/// the paths a boot resolves are the paths an operator sees.
/// </para>
/// <para>
/// The door resets are not part of <see cref="Resets"/>. A <c>D</c> reset edits a room exit while
/// the area loads and is never stored in <see cref="RotMud.Core.Domain.RoomData.Resets"/>, so a
/// count taken from the rooms cannot see it.
/// </para>
/// </remarks>
public static class FixtureCorpus
{
    /// <summary>Areas listed by <c>area.lst</c>, which includes the help file.</summary>
    public const int Areas = 2;

    /// <summary>Rooms in the corpus.</summary>
    public const int Rooms = 2;

    /// <summary>Mobile prototypes in the corpus.</summary>
    public const int Mobiles = 2;

    /// <summary>Object prototypes in the corpus.</summary>
    public const int Objects = 3;

    /// <summary>Stored room resets, which excludes the two door resets.</summary>
    public const int Resets = 5;

    /// <summary>Shops in the corpus.</summary>
    public const int Shops = 1;

    /// <summary>Special procedures in the corpus.</summary>
    public const int Specials = 1;

    /// <summary>Help entries a boot reads from the corpus plus the licence file.</summary>
    public const int Helps = 4;

    /// <summary>Notes the legacy board file imports on the first boot.</summary>
    public const int Notes = 1;

    /// <summary>Directory holding this fixture family.</summary>
    public static string Root { get; } = Path.Combine(
        ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory),
        "tests",
        "fixtures");

    /// <summary>Area corpus directory.</summary>
    public static string AreaDirectory => Path.Combine(Root, "area");

    /// <summary>Path of the fixture <c>area.lst</c>.</summary>
    public static string AreaListPath => Path.Combine(AreaDirectory, "area.lst");

    /// <summary>Path of the fixture licence help file.</summary>
    public static string LicensingHelpPath => Path.Combine(Root, "licensing.are");

    /// <summary>Directory holding the legacy note board file.</summary>
    public static string BoardsDirectory => Path.Combine(Root, "boards");

    /// <summary>Directory holding the fixture migrations.</summary>
    public static string MigrationsDirectory => Path.Combine(Root, "migrations");

    /// <summary>Builds boot options pointed at the fixture corpus.</summary>
    /// <returns>Options a boot can run with.</returns>
    public static WorldBootOptions CreateOptions() => new()
    {
        AreasEnabled = true,
        AreasDirectory = AreaDirectory,
        AreasListPath = AreaListPath,
        LicensingHelpPath = LicensingHelpPath,
        BoardsDirectory = BoardsDirectory,
    };

    /// <summary>Boots the fixture corpus.</summary>
    /// <param name="areas">Store the area documents are applied from.</param>
    /// <param name="database">Database the boards and roster are read from.</param>
    /// <returns>What the boot produced.</returns>
    public static WorldBootResult Boot(AreaStore areas, IDatabase database) =>
        WorldBoot.Run(CreateOptions(), areas, database, NullLoggerFactory.Instance);
}
