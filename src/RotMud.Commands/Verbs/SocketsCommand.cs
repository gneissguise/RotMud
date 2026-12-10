// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_sockets</c> port from <c>act_wiz.c:5226</c>: one line per live
/// connection.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source walks <c>descriptor_list</c> directly. The command layer cannot see
/// the transport, so it asks <see cref="IConnectionDirectory"/> for a copy instead,
/// which is also what keeps this routine from racing a client that is connecting or
/// leaving. A context with no transport behind it says so rather than pretending
/// there are no sockets, because "nobody is connected" and "I cannot see the
/// connections" are different answers.
/// </para>
/// </remarks>
public static class SocketsCommand
{
    /// <summary>Reply for a context with no transport, which is every unit test.</summary>
    public const string NoTransportLine = "You cannot see the connections from here.";

    /// <summary>Reply when nothing matched.</summary>
    public const string NoOneConnectedLine = "No one by that name is connected.";

    /// <summary>Runs <c>sockets</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional name to filter on.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (context.Connections is not IConnectionDirectory directory)
        {
            SendToCharacter.WriteLine(context, NoTransportLine);
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);
        int count = 0;

        foreach (SessionInfo connection in directory.Snapshot())
        {
            if (connection.Character is not Character owner
                || owner.IsNpc
                || owner.Level > actor.Level
                || !Visibility.CanSee(actor, owner, context.World))
            {
                continue;
            }

            if (!name.IsEmpty && !KeywordResolver.IsName(name, owner.Name))
            {
                continue;
            }

            count++;

            SendToCharacter.WriteLine(
                context,
                "[" + VerbText.PadNumber((int)connection.Id, 3)
                + " " + VerbText.PadNumber(connection.State, 2)
                + "] " + owner.Name + "@" + connection.Host);
        }

        if (count == 0)
        {
            SendToCharacter.WriteLine(context, NoOneConnectedLine);
            return;
        }

        SendToCharacter.WriteLine(
            context,
            VerbText.Number(count) + (count == 1 ? " user" : " users"));
    }
}
