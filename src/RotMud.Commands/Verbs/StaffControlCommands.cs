// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Buffers;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The verbs that reach across sessions: <c>force</c>, <c>snoop</c>, <c>switch</c>,
/// <c>return</c>, and <c>log</c>, all from <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>force</c> is the only player-facing verb that runs another character's command line,
/// and it does it exactly the way <c>at</c> does: dispatch the remainder through a fresh
/// interpreter with a context anchored on the victim, so every refusal, gate, and reply is
/// the victim's own. The three audience words are the dangerous ones and each needs a
/// different floor, which is why the source checks trust three times.
/// </para>
/// <para>
/// <c>switch</c> and <c>return</c> move a connection between bodies. The descriptors belong
/// to the transport, so the swap itself is asked of the connection directory; what stays
/// here is every refusal and the wiznet line.
/// </para>
/// </remarks>
public static class StaffControlCommands
{
    /// <summary>Refusal for a bare <c>force</c>.</summary>
    public const string ForceLine = "Force whom to do what?";

    /// <summary>Refusal for the two words that would let a forced line undo a character.</summary>
    public const string ForceRefusedLine = "That will NOT be done.";

    /// <summary>Refusal for a forced audience above the speaker's rank.</summary>
    public const string ForceTrustLine = "Not at your level!";

    /// <summary>Reply to <c>force</c> aimed at the speaker.</summary>
    public const string ForceSelfLine = "Aye aye, right away!";

    /// <summary>Reply when the target outranks the speaker or is a protected player.</summary>
    public const string ForceDoItYourselfLine = "Do it yourself!";

    /// <summary>Reply after a force, whichever audience it reached.</summary>
    public const string ForceOkLine = "Ok.";

    /// <summary>Refusal for a bare <c>snoop</c>.</summary>
    public const string SnoopWhomLine = "Snoop whom?";

    /// <summary>Reply when the target has no connection.</summary>
    public const string SnoopNoDescriptorLine = "No descriptor to snoop.";

    /// <summary>Reply when the speaker cancels their own snoops.</summary>
    public const string SnoopCancelLine = "Cancelling all snoops.";

    /// <summary>Reply when somebody already reads the target.</summary>
    public const string SnoopBusyLine = "Busy already.";

    /// <summary>Reply when the target is behind a private room.</summary>
    public const string SnoopPrivateLine = "That character is in a private room.";

    /// <summary>Reply when the target outranks the speaker or is snoop proof.</summary>
    public const string SnoopFailedLine = "You failed.";

    /// <summary>Reply when the snoop would close a loop.</summary>
    public const string SnoopLoopLine = "No snoop loops.";

    /// <summary>Reply after a snoop is established.</summary>
    public const string SnoopOkLine = "Ok.";

    /// <summary>Refusal for a bare <c>switch</c>.</summary>
    public const string SwitchWhomLine = "Switch into whom?";

    /// <summary>Refusal when the speaker is already puppeting a body.</summary>
    public const string SwitchAlreadyLine = "You are already switched.";

    /// <summary>Refusal for a player target.</summary>
    public const string SwitchMobileLine = "You can only switch into mobiles.";

    /// <summary>Refusal for a mobile above the speaker's level.</summary>
    public const string SwitchTooPowerfulLine = "That character is too powerful for you to handle.";

    /// <summary>Refusal when the body is already driven by another connection.</summary>
    public const string SwitchInUseLine = "Character in use.";

    /// <summary>Reply after a switch, sent to the body.</summary>
    public const string SwitchOkLine = "Ok.";

    /// <summary>Reply to <c>return</c> when the speaker is not switched.</summary>
    public const string ReturnNotSwitchedLine = "You aren't switched.";

    /// <summary>Reply to a successful <c>return</c>.</summary>
    public const string ReturnLine =
        "You return to your original body. Type replay to see any missed tells.";

    /// <summary>Refusal for a bare <c>log</c>.</summary>
    public const string LogWhomLine = "Log whom?";

    /// <summary>Reply when the global switch goes on.</summary>
    public const string LogAllOnLine = "Log ALL on.";

    /// <summary>Reply when the global switch goes off.</summary>
    public const string LogAllOffLine = "Log ALL off.";

    /// <summary>Refusal for a mobile target.</summary>
    public const string LogMobileLine = "Not on NPC's.";

    /// <summary>Reply when the flag is cleared.</summary>
    public const string LogRemovedLine = "LOG removed.";

    /// <summary>Reply when the flag is set.</summary>
    public const string LogSetLine = "LOG set.";

    /// <summary>Reply when a target is not found.</summary>
    public const string TheyArentHereLine = "They aren't here.";

    /// <summary>Runs <c>force</c>: make another character run a command line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, then the line to force.</param>
    public static void Force(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> line);

        if (target.IsEmpty || line.IsEmpty)
        {
            SendToCharacter.WriteLine(context, ForceLine);
            return;
        }

        ReadOnlySpan<char> verb = ArgumentReader.Word(line, out _);

        if (verb.Equals("delete", StringComparison.OrdinalIgnoreCase)
            || verb.Equals("reroll", StringComparison.OrdinalIgnoreCase)
            || "mob".StartsWith(verb, StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, ForceRefusedLine);
            return;
        }

        string announcement = string.Concat("$n forces you to '", line.ToString(), "'.");
        int trust = TrustResolver.Resolve(actor);

        if (target.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            if (trust < Levels.MaxLevel - 3)
            {
                SendToCharacter.WriteLine(context, ForceTrustLine);
                return;
            }

            ForceEverybody(context, announcement, line, trust, minimumLevel: int.MinValue, maximumLevel: int.MaxValue);
            SendToCharacter.WriteLine(context, ForceOkLine);
            return;
        }

        if (target.Equals("players", StringComparison.OrdinalIgnoreCase))
        {
            if (trust < Levels.MaxLevel - 2)
            {
                SendToCharacter.WriteLine(context, ForceTrustLine);
                return;
            }

            ForceEverybody(
                context,
                announcement,
                line,
                trust,
                minimumLevel: int.MinValue,
                maximumLevel: Levels.Hero - 1);

            SendToCharacter.WriteLine(context, ForceOkLine);
            return;
        }

        if (target.Equals("gods", StringComparison.OrdinalIgnoreCase))
        {
            if (trust < Levels.MaxLevel - 2)
            {
                SendToCharacter.WriteLine(context, ForceTrustLine);
                return;
            }

            ForceEverybody(
                context,
                announcement,
                line,
                trust,
                minimumLevel: Levels.Hero,
                maximumLevel: int.MaxValue);

            SendToCharacter.WriteLine(context, ForceOkLine);
            return;
        }

        Character? victim = WorldSearch.FindCharacter(context, target);

        if (victim is null || (victim.Level >= actor.Level && victim.Level == Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, ForceSelfLine);
            return;
        }

        if (victim.InRoom is Room room
            && !ReferenceEquals(room, actor.InRoom)
            && Visibility.RoomIsPrivate(actor, room)
            && TrustResolver.Resolve(actor) < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, ForcePrivateLine);
            return;
        }

        bool speakerHoldsKey = ((ulong)actor.Act & (ulong)PlayerFlags.Key) != 0;
        bool targetHoldsKey = !victim.IsNpc && ((ulong)victim.Act & (ulong)PlayerFlags.Key) != 0;

        if ((!speakerHoldsKey
                && TrustResolver.Resolve(victim) >= trust
                && victim.Level != Levels.MaxLevel)
            || (targetHoldsKey && actor.Level != Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, ForceDoItYourselfLine);
            return;
        }

        if (!victim.IsNpc && trust < Levels.MaxLevel - 3)
        {
            SendToCharacter.WriteLine(context, ForceTrustLine);
            return;
        }

        Act.Write(context, announcement, ActTarget.ToVictim, victim);
        new Interpreter().Execute(context.For(victim), line);
        SendToCharacter.WriteLine(context, ForceOkLine);
    }

    /// <summary>Runs <c>disconnect</c>: close another connection.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">A connection number, or a character name.</param>
    public static void Disconnect(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Disconnect whom?");
            return;
        }

        if (context.Connections is not IConnectionDirectory connections)
        {
            SendToCharacter.WriteLine(context, SnoopNoDescriptorLine);
            return;
        }

        // A number names a connection that may not have reached a character, so only the
        // highest trust may use it and the source refuses the rest in silence.
        if (int.TryParse(
                word,
                System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out int sessionId))
        {
            if (actor.Level < Levels.MaxLevel)
            {
                return;
            }

            if (connections.Disconnect(sessionId))
            {
                SendToCharacter.WriteLine(context, "Ok.");
                return;
            }
        }

        if (WorldSearch.FindCharacter(context, word) is not Character victim
            || (victim.Level > actor.Level && victim.Level == Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (!connections.HasSession(victim))
        {
            Act.Write(context, "$N doesn't have a descriptor.", ActTarget.ToChar, victim);
            return;
        }

        // PLR_KEY turns the command back on the speaker, which is the source's own trap for a
        // staff member trying to boot somebody the owners protected.
        if ((victim.Act & (ActFlags)(ulong)PlayerFlags.Key) != 0 && actor.Level < Levels.MaxLevel)
        {
            context.Sink.SaveCharacter(actor);
            context.Sink.CloseSession(actor);
            return;
        }

        context.Sink.SaveCharacter(victim);
        context.Sink.CloseSession(victim);
        SendToCharacter.WriteLine(context, "Ok.");
    }

    /// <summary>Runs <c>snoop</c>: read another character's input.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Snoop(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, SnoopWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (context.Connections is not IConnectionDirectory connections)
        {
            SendToCharacter.WriteLine(context, SnoopNoDescriptorLine);
            return;
        }

        if (!connections.HasSession(victim))
        {
            SendToCharacter.WriteLine(context, SnoopNoDescriptorLine);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, SnoopCancelLine);

            if (TrustResolver.Resolve(actor) < Levels.MaxLevel)
            {
                WiznetBroadcast.Send(
                    context,
                    "$N stops being such a snoop.",
                    actor,
                    WiznetFlags.Snoops,
                    WiznetFlags.Secure,
                    TrustResolver.Resolve(actor));
            }

            connections.ClearSnoops(actor);
            return;
        }

        if (victim.InRoom is Room room
            && !ReferenceEquals(room, actor.InRoom)
            && Visibility.RoomIsPrivate(actor, room)
            && TrustResolver.Resolve(actor) < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, SnoopPrivateLine);
            return;
        }

        bool snoopProof = (victim.Comm & CommFlags.SnoopProof) != 0;

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor)
            || (snoopProof && TrustResolver.Resolve(actor) < Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, SnoopFailedLine);
            return;
        }

        switch (connections.Snoop(actor, victim))
        {
            case SnoopResult.Started:
                break;

            case SnoopResult.NoSession:
                SendToCharacter.WriteLine(context, SnoopNoDescriptorLine);
                return;

            case SnoopResult.Busy:
                SendToCharacter.WriteLine(context, SnoopBusyLine);
                return;

            default:
                SendToCharacter.WriteLine(context, SnoopLoopLine);
                return;
        }

        if (TrustResolver.Resolve(actor) < Levels.MaxLevel)
        {
            string described = victim.IsNpc ? victim.ShortDescription : victim.Name;

            WiznetBroadcast.Send(
                context,
                $"$N starts snooping on {described}",
                actor,
                WiznetFlags.Snoops,
                WiznetFlags.Secure,
                TrustResolver.Resolve(actor));
        }

        SendToCharacter.WriteLine(context, SnoopOkLine);
    }

    /// <summary>Runs <c>switch</c>: drive a mobile through your own connection.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile name.</param>
    public static void Switch(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, SwitchWhomLine);
            return;
        }

        if (context.Connections is not IConnectionDirectory connections || !connections.HasSession(actor))
        {
            return;
        }

        if (IsPuppeteering(context, actor))
        {
            SendToCharacter.WriteLine(context, SwitchAlreadyLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, SwitchOkLine);
            return;
        }

        if (!victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, SwitchMobileLine);
            return;
        }

        if (victim.Level > actor.Level)
        {
            SendToCharacter.WriteLine(context, SwitchTooPowerfulLine);
            return;
        }

        if (victim.InRoom is Room room
            && !ReferenceEquals(room, actor.InRoom)
            && Visibility.RoomIsPrivate(actor, room)
            && TrustResolver.Resolve(actor) < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, SwitchPrivateLine);
            return;
        }

        if (connections.HasSession(victim))
        {
            SendToCharacter.WriteLine(context, SwitchInUseLine);
            return;
        }

        WiznetBroadcast.Send(
            context,
            $"$N switches into {victim.ShortDescription}",
            actor,
            WiznetFlags.Switches,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));

        victim.Prompt = actor.Prompt;
        victim.Comm = actor.Comm;

        if (!connections.SwitchInto(actor, victim))
        {
            SendToCharacter.WriteLine(context, SwitchInUseLine);
            return;
        }

        SendToCharacter.WriteLine(context.For(victim), SwitchOkLine);
    }

    /// <summary>Runs <c>return</c>: give a puppeted body back to its owner.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Unused.</param>
    public static void Return(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character body = context.Character;

        if (body.Original is not Character staff)
        {
            SendToCharacter.WriteLine(context, ReturnNotSwitchedLine);
            return;
        }

        if (context.Connections is not IConnectionDirectory connections || !connections.HasSession(body))
        {
            return;
        }

        SendToCharacter.WriteLine(context, ReturnLine);

        // The source frees the body's prompt and nothing else; the copied comm word stays
        // behind on the mobile, which is the C behaviour rather than an oversight to fix.
        body.Prompt = "";

        if (TrustResolver.Resolve(staff) < Levels.MaxLevel)
        {
            WiznetBroadcast.Send(
                context.For(staff),
                $"$N returns from {body.ShortDescription}.",
                staff,
                WiznetFlags.Switches,
                WiznetFlags.Secure,
                TrustResolver.Resolve(body));
        }

        connections.ReturnToBody(body);
    }

    /// <summary>Runs <c>log</c>: log one character's commands, or everybody's.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name, or <c>all</c>.</param>
    public static void Log(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, LogWhomLine);
            return;
        }

        if (name.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            context.World.LogAllCommands = !context.World.LogAllCommands;
            SendToCharacter.WriteLine(
                context,
                context.World.LogAllCommands ? LogAllOnLine : LogAllOffLine);

            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, LogMobileLine);
            return;
        }

        if (((ulong)victim.Act & (ulong)PlayerFlags.Log) != 0)
        {
            victim.Act &= ~(ActFlags)PlayerFlags.Log;
            SendToCharacter.WriteLine(context, LogRemovedLine);
            return;
        }

        victim.Act |= (ActFlags)PlayerFlags.Log;
        SendToCharacter.WriteLine(context, LogSetLine);
    }

    /// <summary>Refusal for <c>force</c> when the target sits behind a private room.</summary>
    private const string ForcePrivateLine = "That character is in a private room.";

    /// <summary>Refusal for <c>switch</c> when the body sits behind a private room.</summary>
    private const string SwitchPrivateLine = "That character is in a private room.";

    /// <summary>
    /// Forces every player below the speaker's rank whose level falls in a band, which is the
    /// shared body of the three audience words.
    /// </summary>
    /// <remarks>
    /// The character list is copied first because a forced line can remove its own target,
    /// exactly as <c>at 3001 quit</c> can, and walking a list that shrinks under the loop
    /// would skip the next candidate.
    /// </remarks>
    private static void ForceEverybody(
        in CommandContext context,
        ReadOnlySpan<char> announcement,
        ReadOnlySpan<char> line,
        int trust,
        int minimumLevel,
        int maximumLevel)
    {
        int count = context.World.Characters.Count;

        if (count == 0)
        {
            return;
        }

        Character[] candidates = ArrayPool<Character>.Shared.Rent(count);
        int live = 0;

        try
        {
            foreach (Character candidate in context.World.Characters)
            {
                if (candidate.IsNpc
                    || TrustResolver.Resolve(candidate) >= trust
                    || candidate.Level < minimumLevel
                    || candidate.Level > maximumLevel)
                {
                    continue;
                }

                candidates[live++] = candidate;
            }

            for (int index = 0; index < live; index++)
            {
                Character victim = candidates[index];

                Act.Write(context, announcement, ActTarget.ToVictim, victim);
                new Interpreter().Execute(context.For(victim), line);
            }
        }
        finally
        {
            ArrayPool<Character>.Shared.Return(candidates);
        }
    }

    /// <summary>
    /// Whether a character is currently driving somebody else's body, the
    /// <c>ch-&gt;desc-&gt;original != NULL</c> test read from the other end.
    /// </summary>
    private static bool IsPuppeteering(in CommandContext context, Character actor)
    {
        foreach (Character candidate in context.World.Characters)
        {
            if (ReferenceEquals(candidate.Original, actor))
            {
                return true;
            }
        }

        return false;
    }
}
