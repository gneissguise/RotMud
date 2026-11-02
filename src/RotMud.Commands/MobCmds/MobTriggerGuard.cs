// Ported from RoT 1.4 (ROT1_4Src/src/mob_cmds.c, the MOBtrigger global).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The <c>MOBtrigger</c> switch: whether an <c>act</c> line may start a MobProg.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C keeps this in a global that <c>do_mpasound</c> clears around its six echoes, because an
/// echo into a neighbouring room would otherwise fire that room's <c>act</c> triggers and a
/// program could bounce between two rooms for ever. The port holds the same switch here, and the
/// <c>act</c> trigger in <c>RotMud.Commands.MobProg</c> reads it.
/// </para>
/// <para>
/// It is a plain static because the source's is: there is one engine, one pulse thread, and one
/// nested call at a time. Nothing else may run while a program is between <c>Suppress</c> and its
/// matching restore.
/// </para>
/// </remarks>
public static class MobTriggerGuard
{
    /// <summary>Whether an <c>act</c> line may fire a program.</summary>
    public static bool Enabled { get; private set; } = true;

    /// <summary>Clears the switch, the <c>MOBtrigger = FALSE</c> assignment.</summary>
    /// <returns>The value to hand back to <see cref="Restore"/>.</returns>
    public static bool Disable()
    {
        bool previous = Enabled;
        Enabled = false;
        return previous;
    }

    /// <summary>Puts the switch back, the <c>MOBtrigger = TRUE</c> assignment.</summary>
    /// <param name="previous">Value <see cref="Disable"/> returned.</param>
    public static void Restore(bool previous) => Enabled = previous;
}
