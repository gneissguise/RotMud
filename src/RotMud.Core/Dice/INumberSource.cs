namespace RotMud.Core.Dice;

/// <summary>
/// A generator that can expose the C <c>number_mm()</c> draw, which is
/// <c>random() &gt;&gt; 6</c> in <c>db.c</c>.
/// </summary>
/// <remarks>
/// The gameplay helpers need the raw 25-bit value to reproduce the masks and rejection
/// loops in <c>number_range</c>, <c>number_percent</c>, and <c>number_bits</c>. A plain
/// <see cref="Random"/> is still accepted by treating <c>Next() &gt;&gt; 6</c> as the raw
/// draw, but only a source implementing this interface can promise the C stream.
/// </remarks>
public interface INumberSource
{
    /// <summary>Returns the next raw draw, the <c>number_mm()</c> value.</summary>
    /// <returns>A value in the low 25 bits.</returns>
    int NumberMm();
}
