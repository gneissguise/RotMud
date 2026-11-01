using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_equipment</c> port from <c>act_info.c:2810</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Walks <c>where_order</c> so the sheet reads light, fingers, neck, torso, head, face, and
/// so on rather than in slot-number order, and prints the <c>where_name</c> label before the
/// object. An empty sheet says <c>Nothing.</c>
/// </para>
/// <para>
/// Each line carries the <c>format_obj_to_char</c> markers through
/// <see cref="ObjectList.Format"/>, so an invisible, glowing, or humming piece is named as such.
/// </para>
/// </remarks>
public static class EquipmentCommand
{
    /// <summary>Runs <c>equipment</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_equipment</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character character = context.Character;
        SendToCharacter.WriteLine(context, "You are using:");

        bool found = false;

        foreach (int slot in WearSlots.Order)
        {
            if (character.GetEquipment(slot) is not GameObject item)
            {
                continue;
            }

            found = true;
            SendToCharacter.Write(context, WearSlots.NameOf(slot));

            SendToCharacter.WriteLine(
                context,
                Visibility.CanSeeObject(character, item)
                    ? ObjectList.Format(character, item, shortForm: true)
                    : "something.");
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, "Nothing.");
        }
    }
}
