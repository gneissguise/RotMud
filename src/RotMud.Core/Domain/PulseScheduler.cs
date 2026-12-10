namespace RotMud.Core.Domain;

/// <summary>
/// Counts down the timed phases exactly as <c>update_handler</c> does
/// (<c>rot14-src/src/update.c:1178</c>).
/// </summary>
/// <remarks>
/// The C counters are file-scope statics initialised to zero, and each is
/// pre-decremented before the <c>&lt;= 0</c> test. Every phase therefore fires
/// on the very first pulse and afterwards once per period. This type keeps that
/// behaviour instead of scheduling the first run a full period out.
/// </remarks>
public sealed class PulseScheduler
{
    private int _area;
    private int _music;
    private int _mobile;
    private int _violence;
    private int _tick;

    /// <summary>Advances one pulse and reports the phases that are now due.</summary>
    public PulseDue Advance()
    {
        PulseDue due = PulseDue.None;

        if (--_area <= 0)
        {
            _area = PulseConstants.PulseArea;
            due |= PulseDue.Area;
        }

        if (--_music <= 0)
        {
            _music = PulseConstants.PulseMusic;
            due |= PulseDue.Music;
        }

        if (--_mobile <= 0)
        {
            _mobile = PulseConstants.PulseMobile;
            due |= PulseDue.Mobile;
        }

        if (--_violence <= 0)
        {
            _violence = PulseConstants.PulseViolence;
            due |= PulseDue.Violence;
        }

        if (--_tick <= 0)
        {
            _tick = PulseConstants.PulseTick;
            due |= PulseDue.Tick;
        }

        return due;
    }

    /// <summary>Restores the boot state, so the next <see cref="Advance"/> fires every phase.</summary>
    public void Reset()
    {
        _area = 0;
        _music = 0;
        _mobile = 0;
        _violence = 0;
        _tick = 0;
    }
}
