namespace RotMud.TestKit;

/// <summary>
/// A generator that answers a scripted run of values in order, then zero.
/// </summary>
/// <remarks>
/// <para>
/// Use this when one test needs a different answer per draw: a miss and then a hit, a wander
/// direction and then a scavenge roll. The run is consumed in order, and a draw after the last
/// value answers zero, which every runtime site in the engine treats as the "nothing" outcome.
/// </para>
/// <para>
/// <see cref="ScriptedRandom"/> is the other shape: one value that never runs out. Reach for it
/// when the outcome should stay constant for the whole test, and for this one when the order of
/// the draws is what the test is about.
/// </para>
/// </remarks>
public sealed class ScriptedSequence : Random, RotMud.Core.Dice.INumberSource, RotMud.Core.Dice.IPercentSource, RotMud.Core.Dice.IScriptedRandom
{
    private readonly Queue<int> _values;

    /// <summary>Creates a generator that answers each value once, in order.</summary>
    /// <param name="values">Answers to give, one per draw.</param>
    public ScriptedSequence(params int[] values) => _values = new Queue<int>(values);

    /// <inheritdoc />
    public int NumberMm() => _values.Count > 0 ? _values.Dequeue() : 0;

    /// <inheritdoc />
    public int Percent() => _values.Count > 0 ? 1 + (_values.Dequeue() % 100) : 1;

    /// <inheritdoc />
    public int Range(int from, int to) =>
        to <= from ? from : from + (Take() % (to - from + 1));

    /// <inheritdoc />
    public int Bits(int width) => Take() & ((1 << width) - 1);

    private int Take() => _values.Count > 0 ? _values.Dequeue() : 0;

    /// <inheritdoc />
    public override int Next(int maxValue) => _values.Count > 0 ? _values.Dequeue() % maxValue : 0;

    /// <inheritdoc />
    public override int Next(int minValue, int maxValue) =>
        _values.Count > 0 ? minValue + (_values.Dequeue() % (maxValue - minValue)) : minValue;
}
