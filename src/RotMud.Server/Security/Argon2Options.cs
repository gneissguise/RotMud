namespace RotMud.Server.Security;

/// <summary>
/// Argon2id parameters for one hasher.
/// </summary>
/// <remarks>
/// <para>
/// The production values meet the project floor: 64 MiB of memory, three iterations, two lanes,
/// and a 16-byte salt. They are constants in spirit, but a test that seeds a login should not pay
/// 64 MiB per hash, so the hasher takes an options instance and the login suites use
/// <see cref="CheapForTests"/>.
/// </para>
/// <para>
/// <see cref="ValidateProduction"/> is the gate a host uses: it refuses a profile below the floor.
/// The hasher itself only checks that the values are positive, so a test can construct a cheap one.
/// </para>
/// </remarks>
public sealed class Argon2Options
{
    /// <summary>Production memory cost in kibibytes, which is the floor.</summary>
    public const int ProductionMemoryKibibytes = 64 * 1024;

    /// <summary>Production iteration count, which is the floor.</summary>
    public const int ProductionIterations = 3;

    /// <summary>Production lane count, which is the floor.</summary>
    public const int ProductionParallelism = 2;

    /// <summary>Production salt length in bytes, which is the floor.</summary>
    public const int ProductionSaltLength = 16;

    /// <summary>Derived key length in bytes.</summary>
    public const int ProductionHashLength = 32;

    /// <summary>Ceiling for the memory cost a stored hash may ask for, four times the floor.</summary>
    public const int MaximumMemoryCeiling = 4 * ProductionMemoryKibibytes;

    /// <summary>Ceiling for the iteration count a stored hash may ask for.</summary>
    public const int MaximumIterationsCeiling = 100;

    /// <summary>Ceiling for the lane count a stored hash may ask for.</summary>
    public const int MaximumParallelismCeiling = 16;

    /// <summary>The production profile.</summary>
    public static Argon2Options Production { get; } = new();

    /// <summary>
    /// A cheap profile for tests that only need a round trip. Never use it for a served host.
    /// </summary>
    public static Argon2Options CheapForTests { get; } = new()
    {
        MemoryKibibytes = 1024,
        Iterations = 1,
        Parallelism = 1,
    };

    /// <summary>Memory cost in kibibytes.</summary>
    public int MemoryKibibytes { get; init; } = ProductionMemoryKibibytes;

    /// <summary>Iteration count.</summary>
    public int Iterations { get; init; } = ProductionIterations;

    /// <summary>Lane count.</summary>
    public int Parallelism { get; init; } = ProductionParallelism;

    /// <summary>Salt length written for a new hash.</summary>
    public int SaltLength { get; init; } = ProductionSaltLength;

    /// <summary>Derived key length.</summary>
    public int HashLength { get; init; } = ProductionHashLength;

    /// <summary>Ceiling for the memory cost a stored hash may ask for.</summary>
    public int MaximumMemoryKibibytes { get; init; } = MaximumMemoryCeiling;

    /// <summary>Ceiling for the iteration count a stored hash may ask for.</summary>
    public int MaximumIterations { get; init; } = MaximumIterationsCeiling;

    /// <summary>Ceiling for the lane count a stored hash may ask for.</summary>
    public int MaximumParallelism { get; init; } = MaximumParallelismCeiling;

    /// <summary>Whether these values meet every production floor.</summary>
    public bool MeetsProductionFloor =>
        MemoryKibibytes >= ProductionMemoryKibibytes
        && Iterations >= ProductionIterations
        && Parallelism >= ProductionParallelism
        && SaltLength >= ProductionSaltLength
        && HashLength >= ProductionHashLength;

    /// <summary>Checks that every value is positive and the ceilings are above the costs.</summary>
    /// <param name="options">Options to check.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A value is not positive or a ceiling is too low.</exception>
    public static void Validate(Argon2Options options)
    {
        ArgumentNullException.ThrowIfNull(options);

        ArgumentOutOfRangeException.ThrowIfLessThan(options.MemoryKibibytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Iterations, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Parallelism, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.SaltLength, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.HashLength, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumMemoryKibibytes, options.MemoryKibibytes);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumIterations, options.Iterations);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumParallelism, options.Parallelism);
    }

    /// <summary>Checks that a served host is using at least the production floor.</summary>
    /// <param name="options">Options the host will use.</param>
    /// <exception cref="InvalidOperationException">A value is below the floor.</exception>
    public static void ValidateProduction(Argon2Options options)
    {
        Validate(options);

        if (!options.MeetsProductionFloor)
        {
            throw new InvalidOperationException(
                "Argon2id options are below the production floor: 64 MiB, three iterations, two lanes, and a 16-byte salt.");
        }
    }
}
