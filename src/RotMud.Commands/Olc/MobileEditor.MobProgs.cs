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
    /// <summary>Binds a program to the mobile, the <c>medit_addmprog</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">Program vnum, trigger word, and phrase.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The binding goes to the head of the list and the trigger bit is set on the prototype, which
    /// is what <c>list-&gt;next = pMob-&gt;mprogs; pMob-&gt;mprogs = list</c> and
    /// <c>SET_BIT</c> do. A phrase is required even for a trigger that ignores it, because the
    /// source demands one before it looks the program up.
    /// </remarks>
    public static bool AddMobProg(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> triggerWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> phrase = ArgumentReader.Word(rest2, out _);

        if (!MobProgRuntime.IsNumber(word) || triggerWord.IsEmpty || phrase.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:   addmprog [vnum] [trigger] [phrase]");
            return false;
        }

        if (!FlagTables.TryMatch(FlagTable.MobProg, triggerWord, out ulong bit))
        {
            SendToCharacter.WriteLine(context, "Valid flags are:");

            foreach (FlagEntry entry in FlagTables.EntriesOf(FlagTable.MobProg))
            {
                SendToCharacter.WriteLine(context, entry.Name);
            }

            return false;
        }

        int vnum = (int)MobProgRuntime.ParseNumber(word);

        if (MobStatements.FindProgram(context.World, vnum) is not MobProgData program)
        {
            SendToCharacter.WriteLine(context, "No such MOBProgram.");
            return false;
        }

        MobProgTrigger trigger = (MobProgTrigger)bit;

        mobile.MobProgs.Insert(0, new MobProgBinding
        {
            Trigger = trigger,
            Vnum = vnum,
            Phrase = phrase.ToString(),
            Code = program,
        });

        mobile.MobProgFlags |= trigger;

        SendToCharacter.WriteLine(context, "Mprog Added.");
        return true;
    }

    /// <summary>Unbinds a program, the <c>medit_delmprog</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="session">Descriptor's editor state.</param>
    /// <param name="argument">One-based position in the binding list, or zero for the head.</param>
    /// <returns>Whether the record changed.</returns>
    /// <remarks>
    /// The walk keeps the source's shape, which stops one node short: <c>0</c> means the head, and
    /// any other number removes the node before that many steps rather than that many steps in.
    /// </remarks>
    public static bool DeleteMobProg(
        in CommandContext context,
        OlcSession session,
        ReadOnlySpan<char> argument)
    {
        if (Editing(context, session) is not MobileData mobile)
        {
            return false;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty || !MobProgRuntime.IsNumber(word))
        {
            SendToCharacter.WriteLine(context, "Syntax:  delmprog [#mprog]");
            return false;
        }

        int value = (int)MobProgRuntime.ParseNumber(word);

        if (value < 0)
        {
            SendToCharacter.WriteLine(context, "Only non-negative mprog-numbers allowed.");
            return false;
        }

        if (mobile.MobProgs.Count == 0)
        {
            SendToCharacter.WriteLine(context, "MEdit:  Non existant mprog.");
            return false;
        }

        if (value == 0)
        {
            mobile.MobProgFlags &= ~mobile.MobProgs[0].Trigger;
            mobile.MobProgs.RemoveAt(0);
            SendToCharacter.WriteLine(context, "Mprog removed.");
            return true;
        }

        int index = 0;

        while (index + 1 < mobile.MobProgs.Count && ++index < value)
        {
            // The walk advances one node at a time, exactly as the source's loop does.
        }

        if (index + 1 < mobile.MobProgs.Count)
        {
            MobProgBinding removed = mobile.MobProgs[index + 1];
            mobile.MobProgFlags &= ~removed.Trigger;
            mobile.MobProgs.RemoveAt(index + 1);
            SendToCharacter.WriteLine(context, "Mprog removed.");
            return true;
        }

        SendToCharacter.WriteLine(context, "No such mprog.");
        return false;
    }
}
