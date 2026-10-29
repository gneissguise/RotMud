namespace RotMud.Tests;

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
internal sealed class ScriptedRandom : Random
{
    private readonly int _value;

    /// <summary>Creates a generator that always answers <paramref name="value"/>.</summary>
    /// <param name="value">Scripted answer.</param>
    public ScriptedRandom(int value) => _value = value;

    /// <inheritdoc />
    public override int Next(int maxValue) => maxValue <= 0 ? 0 : _value % maxValue;

    /// <inheritdoc />
    public override int Next(int minValue, int maxValue) =>
        maxValue <= minValue ? minValue : minValue + (_value % (maxValue - minValue));
}
