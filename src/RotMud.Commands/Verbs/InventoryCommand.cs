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
/// Kept: the header, then one line per carried object in list order, with a
/// <c>(count)</c> suffix on a container that holds more than one item, which is the part
/// of <c>show_list_to_char</c> a player actually reads.
/// </para>
/// <para>
/// The listing itself is <see cref="ObjectList"/>, which <c>look in</c> shares.
/// Deferred: colouring by item type, merging identical items into a single line, the
/// nested <c>show_obj_to_char</c> block that describes a container's contents, and the
/// pager.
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
