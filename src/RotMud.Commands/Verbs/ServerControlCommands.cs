// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The six rows that lock or stop the server: <c>wizlock</c>, <c>newlock</c>, <c>reboot</c>
/// and its refusal twin <c>reboo</c>, <c>shutdown</c> and its twin <c>shutdow</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The two refusal twins exist because a typed prefix can reach them: <c>reboo</c> and
/// <c>shutdow</c> answer with a demand for the full spelling, which is the source's answer to
/// a slip of the finger on a command that ends the process.
/// </para>
/// <para>
/// The halt itself is the host's business, so it goes through <see cref="IServerControl"/>,
/// which announces, saves every player, closes every session, and then stops the host.
/// </para>
/// </remarks>
public static class ServerControlCommands
{
    private const string NoControl = "The server control surface is not available here.";

    /// <summary><c>wizlock</c>: refuses every non-immortal login at the door.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored by the source.</param>
    public static void WizLock(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.ServerControl is not IServerControl control)
        {
            SendToCharacter.WriteLine(context, NoControl);
            return;
        }

        bool locked = !control.WizardLock;
        control.SetWizardLock(locked);

        if (locked)
        {
            WiznetBroadcast.Send(
                context, "$N has wizlocked the game.", context.Character, WiznetFlags.None, WiznetFlags.None, 0);
            SendToCharacter.WriteLine(context, "Game wizlocked.");
        }
        else
        {
            WiznetBroadcast.Send(
                context, "$N removes wizlock.", context.Character, WiznetFlags.None, WiznetFlags.None, 0);
            SendToCharacter.WriteLine(context, "Game un-wizlocked.");
        }
    }

    /// <summary><c>newlock</c>: refuses characters that do not exist yet.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored by the source.</param>
    public static void NewLock(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.ServerControl is not IServerControl control)
        {
            SendToCharacter.WriteLine(context, NoControl);
            return;
        }

        bool locked = !control.NewPlayerLock;
        control.SetNewPlayerLock(locked);

        if (locked)
        {
            WiznetBroadcast.Send(
                context, "$N locks out new characters.", context.Character, WiznetFlags.None, WiznetFlags.None, 0);
            SendToCharacter.WriteLine(context, "New characters have been locked out.");
        }
        else
        {
            WiznetBroadcast.Send(
                context, "$N allows new characters back in.", context.Character, WiznetFlags.None, WiznetFlags.None, 0);
            SendToCharacter.WriteLine(context, "Newlock removed.");
        }
    }

    /// <summary><c>reboo</c>: demands the full spelling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void RebootSpelled(in CommandContext context, ReadOnlySpan<char> argument) =>
        SendToCharacter.WriteLine(context, "If you want to REBOOT, spell it out.");

    /// <summary><c>shutdow</c>: demands the full spelling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void ShutdownSpelled(in CommandContext context, ReadOnlySpan<char> argument) =>
        SendToCharacter.WriteLine(context, "If you want to SHUTDOWN, spell it out.");

    /// <summary><c>reboot</c>: schedules, cancels, reports, or performs a reboot.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">One of <c>now</c>, <c>cancel</c>, <c>status</c>, or a tick count.</param>
    public static void Reboot(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.ServerControl is not IServerControl control)
        {
            SendToCharacter.WriteLine(context, NoControl);
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Usage: reboot now");
            SendToCharacter.WriteLine(context, "Usage: reboot <ticks to reboot>");
            SendToCharacter.WriteLine(context, "Usage: reboot cancel");
            SendToCharacter.WriteLine(context, "Usage: reboot status");
            return;
        }

        if (Matches(word, "cancel"))
        {
            control.SetRebootCounter(-1);
            SendToCharacter.WriteLine(context, "Reboot canceled.");
            return;
        }

        if (Matches(word, "now"))
        {
            control.Halt(ServerHalt.Reboot, "Realms of Darkness is going down for rebooting NOW!");
            return;
        }

        if (Matches(word, "status"))
        {
            SendToCharacter.WriteLine(
                context,
                control.RebootCounter == -1
                    ? "Automatic rebooting is inactive."
                    : "Reboot in " + control.RebootCounter.ToString(System.Globalization.CultureInfo.InvariantCulture) + " minutes.");
            return;
        }

        if (int.TryParse(word, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int ticks))
        {
            control.SetRebootCounter(ticks);
            SendToCharacter.WriteLine(
                context,
                "Rot will reboot in " + ticks.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ticks.");
            return;
        }

        // Anything else falls through to the usage block, which is what do_reboot(ch, "")
        // does at the end of its ladder.
        Reboot(context, "");
    }

    /// <summary><c>shutdown</c>: ends the process.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">The source ignores the argument beyond recording it.</param>
    public static void Shutdown(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.ServerControl is not IServerControl control)
        {
            SendToCharacter.WriteLine(context, NoControl);
            return;
        }

        Character actor = context.Character;
        bool visible = TrustResolver.Resolve(actor) < Levels.Hero;
        string message = visible ? "Shutdown by " + actor.Name + "." : "";

        if (visible)
        {
            // The source appends this line to shutdown.txt. The pulse loop may not touch the
            // disk, so it goes through the queued report channel the boards already use.
            context.Sink.LogReport("shutdown", actor, message.AsSpan());
        }

        control.Halt(ServerHalt.Shutdown, message);
    }

    /// <summary>The <c>is_name</c> test the source uses for its one-word keywords.</summary>
    private static bool Matches(ReadOnlySpan<char> word, string keyword) =>
        keyword.AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase);
}
