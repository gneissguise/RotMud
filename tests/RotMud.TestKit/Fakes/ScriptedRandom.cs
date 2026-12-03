namespace RotMud.TestKit;

/// <summary>
/// A generator that answers every roll from one fixed value, so a combat outcome or a
/// wander direction is a fact of the test rather than a lottery.
/// </summary>
/// <remarks>
/// <para>
/// The two useful values for combat are <c>0</c> and <c>19</c>. The attack roll is a five
/// bit draw, and <c>one_hit</c> treats a zero as a guaranteed miss and a nineteen as a
/// guaranteed hit, so those two values make the blow deterministic without depending on
/// anyone's thac0 or armour.
/// </para>
/// <para>
/// A percentage roll with this generator answers <c>1 + value % 100</c>, so a value of zero
/// means every skill check succeeds.
/// </para>
/// </remarks>
public sealed class ScriptedRandom : Random, RotMud.Core.Dice.INumberSource, RotMud.Core.Dice.IPercentSource, RotMud.Core.Dice.IScriptedRandom
{
    private readonly int _value;

    /// <summary>Creates a generator that always answers <paramref name="value"/>.</summary>
    /// <param name="value">Scripted answer.</param>
    public ScriptedRandom(int value) => _value = value;

    /// <inheritdoc />
    public int NumberMm() => _value & 0x1FFFFFF;

    /// <inheritdoc />
    public int Percent() => 1 + (_value % 100);

    /// <inheritdoc />
    public int Range(int from, int to) => to <= from ? from : from + (_value % (to - from + 1));

    /// <inheritdoc />
    public int Bits(int width) => _value & ((1 << width) - 1);

    /// <inheritdoc />
    public override int Next(int maxValue) => maxValue <= 0 ? 0 : _value % maxValue;

    /// <inheritdoc />
    public override int Next(int minValue, int maxValue) =>
        maxValue <= minValue ? minValue : minValue + (_value % (maxValue - minValue));
}
