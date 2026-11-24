namespace RotMud.TestKit;

/// <summary>
/// A clock that answers whatever instant a test sets, so a stored stamp is a fact.
/// </summary>
public sealed class FakeTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo _zone;
    private DateTimeOffset _now;

    /// <summary>Creates a clock at a fixed instant, in UTC unless a zone is given.</summary>
    /// <param name="now">Instant to answer.</param>
    /// <param name="zone">
    /// Zone the clock reports as local. UTC is the default so a case that formats a local time is
    /// the same on every machine; a test that is about the zone passes one instead.
    /// </param>
    public FakeTimeProvider(DateTimeOffset now, TimeZoneInfo? zone = null)
    {
        _now = now;
        _zone = zone ?? TimeZoneInfo.Utc;
    }

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <inheritdoc />
    public override TimeZoneInfo LocalTimeZone => _zone;

    /// <summary>Moves the clock.</summary>
    /// <param name="now">New instant.</param>
    public void SetUtcNow(DateTimeOffset now) => _now = now;
}
