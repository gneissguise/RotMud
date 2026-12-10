// Ported from RoT 1.4 (rot14-src/src/olc_act.c and rot14-src/src/olc.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.MobCmds;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Olc;

/// <summary>
/// The mobile editor's commands, the <c>medit_table</c> rows of <c>olc_act.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The record being edited is the session's target vnum, not the room the builder stands in,
/// because <c>EDIT_MOB</c> reads <c>ch-&gt;desc-&gt;pEdit</c> where the room editor reads
/// <c>ch-&gt;in_room</c>. A builder can therefore keep editing one mobile while walking around,
/// which is what makes <c>goto</c> from inside the editor safe here and not in <c>redit</c>.
/// </para>
/// <para>
/// Two rows are not registered. <c>addmprog</c> and <c>delmprog</c> bind and unbind a
/// <c>#MOBPROGS</c> program, and binding is the data half of the MobProg engine in Phase 5;
/// the rows land with <c>mpedit</c>, which is what makes a program worth binding.
/// </para>
/// <para>
/// One source function has no row and is deliberately not ported: <c>medit_shield</c> exists in
/// <c>olc_act.c</c> and toggles <c>shielded_by</c>, but <c>medit_table</c> never names it, so a
/// builder can read the shield column in <c>show</c> and cannot edit it. <c>flag mob &lt;x&gt;
/// shd</c> is the row that does.
/// </para>
/// </remarks>
public static partial class MobileEditor
{
    /// <summary>Sets or lists the group, the <c>medit_group</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Number, or <c>show</c> and a number.</param>
    /// <returns>Whether the record changed.</returns>
    public static bool Group(in CommandContext context, OlcSession session, ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        if (argument.Trim().IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: group [number]");
            SendToCharacter.WriteLine(context, "        group show [number]");
            return false;
        }

        if (TryNumber(argument, out int value))
        {
            mobile.Group = value;
            SendToCharacter.WriteLine(context, "Group set.");
            return true;
        }

        ReadOnlySpan<char> command = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (command.Equals("show", StringComparison.Ordinal)
            && TryNumber(rest, out int wanted))
        {
            if (wanted == 0)
            {
                SendToCharacter.WriteLine(context, "Are you crazy?");
                return false;
            }

            StringBuilder text = new();
            int found = 0;

            foreach (Area area in context.World.Areas)
            {
                foreach (MobileData peer in area.Mobiles)
                {
                    if (peer.Group == wanted)
                    {
                        text.Append('[').Append(Pad(peer.Vnum, VnumColumn)).Append("] ")
                            .Append(peer.PlayerName).Append('\n').Append('\r');
                        found++;
                    }
                }
            }

            if (found == 0)
            {
                SendToCharacter.WriteLine(context, "No mobs in that group.");
                return false;
            }

            context.Sink.Page(context.Character, text.ToString());
            return false;
        }

        return false;
    }
}
