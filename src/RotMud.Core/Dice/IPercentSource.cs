namespace RotMud.Core.Dice;

/// <summary>
/// A test generator that supplies a whole percentage draw directly.
/// </summary>
/// <remarks>
/// The production helpers reproduce <c>number_percent</c>'s rejection loop. A scripted
/// test generator that always answers the same raw value can make that loop retry
/// forever, so a fake may implement this interface and answer the percentage itself.
/// The parity generator does not implement it, which keeps the real C loop on the shared
/// stream.
/// </remarks>
public interface IPercentSource
{
    /// <summary>Returns a value from 1 to 100.</summary>
    /// <returns>The scripted percentage.</returns>
    int Percent();
}
