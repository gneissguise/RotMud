using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The compact object list <c>inventory</c> and <c>look in</c> share: one line per object,
/// with a count for anything that holds things.
/// </summary>
/// <remarks>
/// This is the reading part of <c>show_list_to_char</c> (<c>act_info.c:2543</c>), which both
/// callers use in ROT. The fuller form there colours by item type, merges identical objects,
/// and expands a container's contents; those arrive with the affects and container
/// milestones.
/// </remarks>
internal static class ObjectList
{
    /// <summary>Writes one line per object in a list.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="list">Head of the list to print.</param>
    internal static void Write(in CommandContext context, GameObject? list)
    {
        for (GameObject? item = list; item is not null; item = item.NextContent)
        {
            SendToCharacter.Write(context, "( {x" + item.ShortDescription + "{x )");

            int count = item.ContentsCount;

            if (count > 0)
            {
                SendToCharacter.Write(context, " (" + VerbText.Number(count) + ")");
            }

            SendToCharacter.WriteLine(context, "");
        }
    }
}
