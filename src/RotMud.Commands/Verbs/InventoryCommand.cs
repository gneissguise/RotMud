using RotMud.Commands.Interp;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_inventory</c> port from <c>act_info.c:2797</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Kept: the header, then one line per carried object in list order, with the markers
/// <see cref="ObjectList.Format"/> adds and the merging and <c>Nothing.</c> tail the source's
/// <c>show_list_to_char</c> supplies.
/// </para>
/// <para>
/// The listing itself is <see cref="ObjectList"/>, which the peek skill, <c>look in</c>, and
/// the equipment sheet share, so the decorations, the merging, and the <c>Nothing.</c> tail are
/// one implementation for all four. There is nothing left over: <c>show_list_to_char</c> has no
/// nested container branch in the source, and the list is written whole rather than paged, which
/// is what the port does everywhere outside <c>help</c> and the OLC record dumps.
/// </para>
/// </remarks>
public static class InventoryCommand
{
    /// <summary>Runs <c>inventory</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_inventory</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, "You are carrying:");
        ObjectList.Write(context, context.Character.Carrying);
    }
}
