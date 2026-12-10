namespace RotMud.Core.Dice;

/// <summary>
/// The deterministic generator the parity harness shares with the original C engine.
/// </summary>
/// <remarks>
/// <para>
/// This is a 31-bit linear congruential generator, not a production source. It exists so a
/// parity run can give the C container and the port the same <c>number_mm()</c> stream and
/// compare experience and maximum-hit rolls exactly. The port keeps
/// <see cref="GameplayRandom.Shared"/> unless a parity seed is configured.
/// </para>
/// <para>
/// <see cref="NumberMm"/> returns <c>state &gt;&gt; 6</c>, which is the C <c>number_mm()</c>
/// value. <see cref="Next()"/> returns the full 31-bit state, so callers that still use the
/// base <see cref="Random"/> methods consume one draw the same way.
/// </para>
/// </remarks>
public sealed class ParityRandom : Random, INumberSource, IDisposable
{
    private const ulong Multiplier = 1103515245UL;
    private const ulong Increment = 12345UL;
    private const ulong Mask = 0x7FFFFFFFUL;

    private ulong _state;
    private readonly StreamWriter? _trace;

    /// <summary>Creates a generator from a seed.</summary>
    /// <param name="seed">Seed shared with the C shim.</param>
    /// <param name="tracePath">Optional path that receives every raw draw.</param>
    public ParityRandom(int seed, string? tracePath = null)
    {
        _state = (uint)seed & Mask;

        if (!string.IsNullOrWhiteSpace(tracePath))
        {
            _trace = new StreamWriter(tracePath, append: false) { AutoFlush = true };
        }
    }

    /// <summary>Returns the C <c>number_mm()</c> draw.</summary>
    /// <returns>A value in the low 25 bits.</returns>
    public int NumberMm() => (int)(Step() >> 6);

    /// <inheritdoc />
    public override int Next() => (int)Step();

    /// <summary>Closes the optional draw trace.</summary>
    public void Dispose()
    {
        _trace?.Dispose();
        GC.SuppressFinalize(this);
    }

    private ulong Step()
    {
        _state = ((_state * Multiplier) + Increment) & Mask;
        _trace?.WriteLine(_state);
        return _state;
    }
}
