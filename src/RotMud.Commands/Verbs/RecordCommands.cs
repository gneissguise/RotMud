// Ported from RoT 1.4 (rot14-src/src/act_comm.c, rot14-src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The verbs a player runs against their own record: <c>delete</c>, <c>reroll</c>, and
/// <c>restring</c>, with the two abbreviation rows <c>delet</c> and <c>rerol</c> whose only
/// job is to demand the full spelling.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>delete</c> and <c>reroll</c> are one shape twice: a staged confirmation on the
/// character, an argument to withdraw it, and a <c>wiznet</c> line at each step. Confirming
/// ends the session the way <c>quit</c> does, which is the source's own <c>do_quit(ch, "")</c>
/// call, and the two differ only in what survives: <c>delete</c> removes the stored record,
/// while <c>reroll</c> marks the character so the next login throws the body away and runs
/// creation again from the race prompt.
/// </para>
/// <para>
/// <c>restring</c> is the odd one out and does far less than its name suggests. It rewrites
/// the object's <c>short_descr</c> only, appending <c>{x</c> so a player cannot leave the
/// colour state open, and it does that through a mobile carrying <c>ACT_GAIN</c> for six quest
/// points. The keywords, the long description, and the extra descriptions are untouched,
/// which is what the C does.
/// </para>
/// </remarks>
public static class RecordCommands
{
    /// <summary>Reply when <c>delet</c> is typed instead of the full word.</summary>
    public const string DeleteNeedsFullWordLine =
        "You must type the full command to delete yourself.";

    /// <summary>Reply when <c>rerol</c> is typed instead of the full word.</summary>
    public const string RerollNeedsFullWordLine =
        "You must type the full command to reroll yourself.";

    /// <summary>Reply when a confirming <c>delete</c> is given an argument.</summary>
    public const string DeleteWithdrawnLine = "Delete status removed.";

    /// <summary>Reply when a <c>delete</c> that is not confirming is given an argument.</summary>
    public const string DeleteNoArgumentLine = "Just type delete. No argument.";

    /// <summary>First line of the delete confirmation.</summary>
    public const string DeleteConfirmLine = "Type delete again to confirm this command.";

    /// <summary>Second line of the delete confirmation.</summary>
    public const string DeleteWarningLine = "WARNING: this command is irreversible.";

    /// <summary>Third line of the delete confirmation.</summary>
    public const string DeleteHowToUndoLine =
        "Typing delete with an argument will undo delete status.";

    /// <summary>Reply when a confirming <c>reroll</c> is given an argument.</summary>
    public const string RerollWithdrawnLine = "Reroll status removed.";

    /// <summary>Reply when a <c>reroll</c> that is not confirming is given an argument.</summary>
    public const string RerollNoArgumentLine = "Just type reroll. No argument.";

    /// <summary>First line of the reroll confirmation.</summary>
    public const string RerollConfirmLine = "Type reroll again to confirm this command.";

    /// <summary>Second line of the reroll confirmation.</summary>
    public const string RerollWarningLine = "WARNING: this command is irreversible.";

    /// <summary>Third line of the reroll confirmation.</summary>
    public const string RerollHowToUndoLine =
        "Typing reroll with an argument will undo reroll status.";

    /// <summary>Refusal for a first-tier character who is not a hero.</summary>
    public const string RerollTierLine =
        "You must be a Hero in the first tier to reroll.";

    /// <summary>The line both confirmations announce to the staff.</summary>
    public const string LineNoiseLine = "$N turns $Mself into line noise.";

    /// <summary>What the staff reads while a character is deciding.</summary>
    public const string DeletePendingLine = "$N is contemplating deletion.";

    /// <summary>What the staff reads while a character is deciding, for <c>reroll</c>.</summary>
    public const string RerollPendingLine = "$N is contemplating rerolling.";

    /// <summary>Refusal when no trainer carrying <c>ACT_GAIN</c> is in sight.</summary>
    public const string RestringNoTrainerLine = "You can't do that here.";

    /// <summary>Refusal for a bare <c>restring</c>.</summary>
    public const string RestringSyntaxLine = "Restring what to what?";

    /// <summary>Refusal when the keyword names nothing carried.</summary>
    public const string RestringNotCarriedLine = "You do not have that item.";

    /// <summary>Refusal when the piece is worn.</summary>
    public const string RestringWornLine = "You must remove it first.";

    /// <summary>Refusal when the purse of quest points is short.</summary>
    public const string RestringCostLine =
        "Restrings cost 6 quest points, you do not have enough.";

    /// <summary>What a restring costs from <c>ch-&gt;qps</c>.</summary>
    public const int RestringCost = 6;

    /// <summary>Runs <c>delet</c>: the refusal twin that demands the full spelling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void DeleteShort(in CommandContext context, ReadOnlySpan<char> argument) =>
        SendToCharacter.WriteLine(context, DeleteNeedsFullWordLine);

    /// <summary>Runs <c>rerol</c>: the refusal twin that demands the full spelling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void RerollShort(in CommandContext context, ReadOnlySpan<char> argument) =>
        SendToCharacter.WriteLine(context, RerollNeedsFullWordLine);

    /// <summary>Runs <c>delete</c>: stage a confirmation, then quit and remove the record.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Anything at all withdraws the staged confirmation.</param>
    public static void Delete(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (actor.ConfirmDelete)
        {
            if (!word.IsEmpty)
            {
                SendToCharacter.WriteLine(context, DeleteWithdrawnLine);
                actor.ConfirmDelete = false;
                return;
            }

            Commit(context, actor, LineNoiseLine);
            DropFromRoster(context, actor);
            QuitCommand.Execute(context, default);
            context.Sink.DeleteCharacter(actor);
            return;
        }

        if (!word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, DeleteNoArgumentLine);
            return;
        }

        SendToCharacter.WriteLine(context, DeleteConfirmLine);
        SendToCharacter.WriteLine(context, DeleteWarningLine);
        SendToCharacter.WriteLine(context, DeleteHowToUndoLine);
        actor.ConfirmDelete = true;

        WiznetBroadcast.Send(
            context,
            DeletePendingLine,
            actor,
            WiznetFlags.None,
            WiznetFlags.None,
            TrustResolver.Resolve(actor));
    }

    /// <summary>Runs <c>reroll</c>: stage a confirmation, then mark the record and quit.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Anything at all withdraws the staged confirmation.</param>
    public static void Reroll(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        // Only a second-tier class or a hero has anything to reroll into.
        if (actor.Class < Levels.TierClassMinimum && actor.Level < Levels.Hero)
        {
            SendToCharacter.WriteLine(context, RerollTierLine);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (actor.ConfirmReroll)
        {
            if (!word.IsEmpty)
            {
                SendToCharacter.WriteLine(context, RerollWithdrawnLine);
                actor.ConfirmReroll = false;
                return;
            }

            Commit(context, actor, LineNoiseLine);
            actor.Act |= (ActFlags)PlayerFlags.Reroll;
            actor.Tier = Character.RerollTier;
            DropFromRoster(context, actor);
            QuitCommand.Execute(context, default);
            return;
        }

        if (!word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, RerollNoArgumentLine);
            return;
        }

        SendToCharacter.WriteLine(context, RerollConfirmLine);
        SendToCharacter.WriteLine(context, RerollWarningLine);
        SendToCharacter.WriteLine(context, RerollHowToUndoLine);
        actor.ConfirmReroll = true;

        WiznetBroadcast.Send(
            context,
            RerollPendingLine,
            actor,
            WiznetFlags.None,
            WiznetFlags.None,
            TrustResolver.Resolve(actor));
    }

    /// <summary>Runs <c>restring</c>: the trainer renames one carried object's short line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object keyword, then the new short description.</param>
    public static void Restring(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (actor.IsNpc)
        {
            return;
        }

        ReadOnlySpan<char> keyword = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        Character? trainer = RoomSearch.FindMobileWithAct(actor.InRoom, ActFlags.Gain);

        if (trainer is null || !Visibility.CanSee(actor, trainer, context.World))
        {
            SendToCharacter.WriteLine(context, RestringNoTrainerLine);
            return;
        }

        if (keyword.IsEmpty || rest.IsEmpty)
        {
            SendToCharacter.WriteLine(context, RestringSyntaxLine);
            return;
        }

        if (ObjectSearch.FindCarriedUnworn(actor, keyword) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, RestringNotCarriedLine);
            return;
        }

        if (item.WearLoc != WearSlots.None)
        {
            SendToCharacter.WriteLine(context, RestringWornLine);
            return;
        }

        if (actor.QuestPoints < RestringCost)
        {
            SendToCharacter.WriteLine(context, RestringCostLine);
            return;
        }

        string renamed = SmashTilde(rest.Trim()) + "{x";

        Act.Write(context, "You give $p to $N.", ActTarget.ToChar, victim: trainer, item: item);
        Act.Write(context, "$n gives $p to $N.", ActTarget.ToNotVictim, victim: trainer, item: item);

        item.ShortDescription = renamed;
        actor.QuestPoints -= RestringCost;

        Act.Write(context, "$N gives $p to you.", ActTarget.ToChar, victim: trainer, item: item);
        Act.Write(context, "$N gives $p to $n.", ActTarget.ToNotVictim, victim: trainer, item: item);
    }

    /// <summary>
    /// The first half of both confirmation tails: the <c>wiznet</c> line and the fight release.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character leaving the world.</param>
    /// <param name="format">Wiznet format to announce.</param>
    private static void Commit(in CommandContext context, Character actor, ReadOnlySpan<char> format)
    {
        WiznetBroadcast.Send(
            context,
            format,
            actor,
            WiznetFlags.None,
            WiznetFlags.None,
            0);

        if (actor.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(actor, true);
        }
    }

    /// <summary>The second half: <c>update_wizlist(ch, 1)</c>, which only ever removes.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character leaving the world.</param>
    /// <remarks>
    /// The two clan list rewrites the source runs first are dropped with the roster itself:
    /// every row of <c>clan_table</c> is marked unused, so <c>update_clanlist</c> finds nothing
    /// to write.
    /// </remarks>
    private static void DropFromRoster(in CommandContext context, Character actor)
    {
        if (actor.Level > Levels.Hero && context.World.Wizards.Remove(actor.Name))
        {
            context.Sink.SaveWizards(context.World.Wizards);
        }
    }

    private static string SmashTilde(ReadOnlySpan<char> text) =>
        text.IndexOf('~') < 0 ? text.ToString() : text.ToString().Replace('~', '-');
}
