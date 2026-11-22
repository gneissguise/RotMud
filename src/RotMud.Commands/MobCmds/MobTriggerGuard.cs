// Ported from RoT 1.4 (ROT1_4Src/src/mob_cmds.c, the MOBtrigger global).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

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
/// program could bounce between two rooms for ever. The port keeps the same switch on the world
/// rather than in a process static, so two worlds in one process do not share it. On the one pulse
/// thread a world-scoped value and the source global behave the same way. Nothing may run between
/// <see cref="Disable"/> and its matching <see cref="Restore"/>.
/// </para>
/// </remarks>
public static class MobTriggerGuard
{
    /// <summary>Whether an <c>act</c> line may fire a program in this world.</summary>
    /// <param name="world">World the switch belongs to.</param>
    /// <returns>The current value.</returns>
    public static bool Enabled(MudWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        return world.MobTriggerEnabled;
    }

    /// <summary>Clears the switch, the <c>MOBtrigger = FALSE</c> assignment.</summary>
    /// <param name="world">World the switch belongs to.</param>
    /// <returns>The value to hand back to <see cref="Restore"/>.</returns>
    public static bool Disable(MudWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        bool previous = world.MobTriggerEnabled;
        world.MobTriggerEnabled = false;
        return previous;
    }

    /// <summary>Puts the switch back, the <c>MOBtrigger = TRUE</c> assignment.</summary>
    /// <param name="world">World the switch belongs to.</param>
    /// <param name="previous">Value <see cref="Disable"/> returned.</param>
    public static void Restore(MudWorld world, bool previous)
    {
        ArgumentNullException.ThrowIfNull(world);

        world.MobTriggerEnabled = previous;
    }
}
