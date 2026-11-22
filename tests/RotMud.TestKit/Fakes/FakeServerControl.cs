using RotMud.Commands.Interp;

namespace RotMud.TestKit;

/// <summary>
/// An <see cref="IServerControl"/> that records what a verb asked the host to do.
/// </summary>
public sealed class FakeServerControl : IServerControl
{
    /// <summary>Halts requested, in order.</summary>
    public List<(ServerHalt Halt, string Message)> Halts { get; } = [];

    /// <inheritdoc />
    public bool WizardLock { get; private set; }

    /// <inheritdoc />
    public bool NewPlayerLock { get; private set; }

    /// <inheritdoc />
    public int RebootCounter { get; private set; } = 1440;

    /// <inheritdoc />
    public void SetWizardLock(bool locked) => WizardLock = locked;

    /// <inheritdoc />
    public void SetNewPlayerLock(bool locked) => NewPlayerLock = locked;

    /// <inheritdoc />
    public void SetRebootCounter(int ticks) => RebootCounter = ticks;

    /// <inheritdoc />
    public void Halt(ServerHalt halt, ReadOnlySpan<char> message) =>
        Halts.Add((halt, message.ToString()));
}
