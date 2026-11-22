namespace RotMud.Tests;

/// <summary>
/// A clock that answers whatever instant a test sets, so a stored stamp is a fact.
/// </summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    /// <summary>Creates a clock at a fixed instant.</summary>
    /// <param name="now">Instant to answer.</param>
    public FakeTimeProvider(DateTimeOffset now) => _now = now;

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <summary>Moves the clock.</summary>
    /// <param name="now">New instant.</param>
    public void SetUtcNow(DateTimeOffset now) => _now = now;
}
