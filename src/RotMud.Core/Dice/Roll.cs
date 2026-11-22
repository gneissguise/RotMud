namespace RotMud.Core.Dice;

/// <summary>
/// The <c>number_range</c>, <c>number_fuzzy</c>, <c>number_bits</c>, and
/// <c>number_percent</c> helpers from <c>db.c:3459-3530</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C versions read a shared linear congruential generator. The port takes a
/// <see cref="Random"/> so a test can seed it and the caller decides whether gameplay
/// randomness (<see cref="GameplayRandom.Shared"/>) or a local generator is right.
/// </para>
/// </remarks>
public static class Roll
{
    /// <summary>A uniform value in an inclusive range, <c>number_range</c>.</summary>
    /// <param name="random">Generator to draw from.</param>
    /// <param name="from">Lowest value.</param>
    /// <param name="to">Highest value.</param>
    /// <returns>The value, or <paramref name="from"/> when the range is empty.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public static int Range(Random random, int from, int to)
    {
        ArgumentNullException.ThrowIfNull(random);

        return to <= from ? from : random.Next(from, to + 1);
    }

    /// <summary>
    /// A value one either side of a base, <c>number_fuzzy</c>: one quarter low, one
    /// quarter high, half unchanged.
    /// </summary>
    /// <param name="random">Generator to draw from.</param>
    /// <param name="number">Base value.</param>
    /// <returns>The base, one less, or one more.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public static int Fuzzy(Random random, int number) => Bits(random, 2) switch
    {
        0 => number - 1,
        3 => number + 1,
        _ => number,
    };

    /// <summary>A value in the low <paramref name="width"/> bits of the generator.</summary>
    /// <param name="random">Generator to draw from.</param>
    /// <param name="width">Bit width, from 1 to 30.</param>
    /// <returns>A value from 0 to 2^width - 1.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="width"/> is outside 1 to 30.</exception>
    public static int Bits(Random random, int width)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 30);

        return random.Next(1 << width);
    }

    /// <summary>A percentage roll from 1 to 100, <c>number_percent</c>.</summary>
    /// <param name="random">Generator to draw from.</param>
    /// <returns>The roll.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public static int Percent(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        return random.Next(1, 101);
    }
}
