using System.Globalization;

namespace RotMud.Core.Dice;

/// <summary>
/// A ROT dice expression: <see cref="Count"/> dice of <see cref="Sides"/> faces
/// plus a flat <see cref="Bonus"/>. Mirrors <c>dice()</c> in
/// <c>rot14-src/src/db.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// The C function returns <c>0</c> when <c>size</c> is 0 and <c>number</c> when
/// <c>size</c> is 1, consuming no randomness in either case. This type keeps
/// those branches and adds the bonus itself, matching callers such as
/// <c>create_mobile</c>, which computes <c>dice(hit[0], hit[1]) + hit[2]</c>.
/// </para>
/// <para>
/// Instances are immutable and can be rolled repeatedly. Gameplay rolls use
/// <see cref="GameplayRandom.Shared"/>; the <see cref="Roll(Random)"/> overload exists
/// so tests can supply a seeded generator.
/// </para>
/// </remarks>
public readonly record struct DiceRoll
{
    /// <summary>Creates a dice expression.</summary>
    /// <param name="count">Number of dice, zero or more.</param>
    /// <param name="sides">Faces per die, zero or more.</param>
    /// <param name="bonus">Flat modifier added after the dice are summed.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A parameter is negative, or the largest possible result does not fit in
    /// an <see cref="int"/>.
    /// </exception>
    public DiceRoll(int count, int sides, int bonus = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfNegative(sides);

        long maximum = ComputeMaximum(count, sides, bonus);
        if (maximum is > int.MaxValue or < int.MinValue)
        {
            throw new ArgumentOutOfRangeException(
                nameof(count),
                maximum,
                "The largest possible result of the dice expression must fit in an Int32.");
        }

        Count = count;
        Sides = sides;
        Bonus = bonus;
    }

    /// <summary>Number of dice rolled.</summary>
    public int Count { get; }

    /// <summary>Faces per die. Zero and one are the degenerate cases from <c>dice()</c>.</summary>
    public int Sides { get; }

    /// <summary>Flat modifier added after the dice are summed.</summary>
    public int Bonus { get; }

    /// <summary>Smallest possible result.</summary>
    public int Minimum => (Sides == 0 ? 0 : Count) + Bonus;

    /// <summary>Largest possible result.</summary>
    public int Maximum => checked((int)ComputeMaximum(Count, Sides, Bonus));

    /// <summary>Rolls the expression on <see cref="GameplayRandom.Shared"/>.</summary>
    public int Roll() => Roll(GameplayRandom.Shared);

    /// <summary>Rolls the expression using <paramref name="random"/>.</summary>
    /// <param name="random">Generator to draw from, typically seeded in tests.</param>
    /// <returns>A result in the inclusive range <see cref="Minimum"/> to <see cref="Maximum"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
    public int Roll(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        int sum = Sides switch
        {
            0 => 0,
            1 => Count,
            _ => RollDice(random),
        };

        return unchecked(sum + Bonus);
    }

    /// <summary>Formats the expression as <c>NdS</c>, <c>NdS+B</c>, or <c>NdS-B</c>.</summary>
    public override string ToString()
    {
        // Sections are positive; negative; zero, so a zero bonus adds no suffix.
        return string.Create(CultureInfo.InvariantCulture, $"{Count}d{Sides}{Bonus:+0;-0;''}");
    }

    private int RollDice(Random random)
    {
        int sum = 0;
        for (int die = 0; die < Count; die++)
        {
            // dice() in db.c adds number_range(1, size) for each die.
            sum = unchecked(sum + RotMud.Core.Dice.Roll.Range(random, 1, Sides));
        }

        return sum;
    }

    private static long ComputeMaximum(int count, int sides, int bonus)
        => ((long)count * sides) + bonus;
}
