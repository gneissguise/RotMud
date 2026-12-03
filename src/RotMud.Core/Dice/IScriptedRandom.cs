namespace RotMud.Core.Dice;

/// <summary>
/// A test generator that answers whole rolls directly instead of exposing raw draws.
/// </summary>
/// <remarks>
/// The production helpers reproduce the C masks and rejection loops. A scripted generator that
/// always answers one raw value can make a rejection loop retry forever, so a test fake can
/// implement this interface and answer the roll the test meant. A parity run never implements it,
/// which keeps <see cref="ParityRandom"/> on the shared C stream.
/// </remarks>
public interface IScriptedRandom
{
    /// <summary>Returns a value in the inclusive range.</summary>
    /// <param name="from">Lowest value.</param>
    /// <param name="to">Highest value.</param>
    /// <returns>The scripted value.</returns>
    int Range(int from, int to);

    /// <summary>Returns a value in the low bits.</summary>
    /// <param name="width">Bit width.</param>
    /// <returns>The scripted value.</returns>
    int Bits(int width);

    /// <summary>Returns a percentage from 1 to 100.</summary>
    /// <returns>The scripted percentage.</returns>
    int Percent();
}
