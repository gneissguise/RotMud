// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The verbs that report or change how much a character hears: <c>channels</c>, <c>deaf</c>,
/// <c>quiet</c>, <c>afk</c>, and <c>replay</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>channels</c> carries the whole source listing, including the snoop-proof line and the two
/// scroll lines. The scroll pair says nothing at the boot page length, which is what the source
/// does too, so only a character who has changed it reads one of them.
/// </para>
/// </remarks>
public static class CommSettingCommands
{
    /// <summary>Runs <c>channels</c>, the status listing.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Channels(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        SendToCharacter.WriteLine(context, "   channel     status");
        SendToCharacter.WriteLine(context, "---------------------");

        ChannelStatus(context, actor, "gossip         ", CommFlags.NoGossip, off: false);
        ChannelStatus(context, actor, "clan gossip    ", CommFlags.NoCGossip, off: false);
        ChannelStatus(context, actor, "quest gossip   ", CommFlags.NoCGossip, off: false);
        ChannelStatus(context, actor, "ooc            ", CommFlags.NoOoc, off: false);
        ChannelStatus(context, actor, "music          ", CommFlags.NoMusic, off: false);
        ChannelStatus(context, actor, "Q/A            ", CommFlags.NoAsk, off: false);
        ChannelStatus(context, actor, "Quote          ", CommFlags.NoQuote, off: false);
        ChannelStatus(context, actor, "grats          ", CommFlags.NoGrats, off: false);

        if (actor.IsImmortal)
        {
            ChannelStatus(context, actor, "god channel    ", CommFlags.NoWiz, off: false);
        }

        ChannelStatus(context, actor, "shouts         ", CommFlags.ShoutsOff, off: false);
        ChannelStatus(context, actor, "tells          ", CommFlags.Deaf, off: false);

        // Quiet mode reads the opposite way: the bit being set means it is on.
        ChannelStatus(context, actor, "quiet mode     ", CommFlags.Quiet, off: true);

        if ((actor.Comm & CommFlags.Afk) != 0)
        {
            SendToCharacter.WriteLine(context, "You are AFK.");
        }

        if ((actor.Comm & CommFlags.Store) != 0)
        {
            SendToCharacter.WriteLine(context, "You store tells during fights.");
        }

        if ((actor.Comm & CommFlags.SnoopProof) != 0)
        {
            SendToCharacter.WriteLine(context, "You are immune to snooping.");
        }

        // The source says nothing at the boot page length, which is why only a character who
        // has changed it reads a line here.
        if (actor.Lines != PageLengths.Default)
        {
            if (actor.Lines > 0)
            {
                Span<char> buffer = stackalloc char[64];
                PhraseBuilder phrase = new(buffer);
                phrase.Append("You display ");
                phrase.Append(actor.Lines + PageLengths.Overhead);
                phrase.Append(" lines of scroll.");
                SendToCharacter.WriteLine(context, phrase.Text);
            }
            else
            {
                SendToCharacter.WriteLine(context, "Scroll buffering is off.");
            }
        }

        if (!string.IsNullOrEmpty(actor.Prompt))
        {
            SendToCharacter.Write(context, "Your current prompt is: ");
            SendToCharacter.WriteLine(context, actor.Prompt);
        }

        if ((actor.Comm & CommFlags.NoShout) != 0)
        {
            SendToCharacter.WriteLine(context, "You cannot shout.");
        }

        if ((actor.Comm & CommFlags.NoTell) != 0)
        {
            SendToCharacter.WriteLine(context, "You cannot use tell.");
        }

        if ((actor.Comm & CommFlags.NoChannels) != 0)
        {
            SendToCharacter.WriteLine(context, "You cannot use channels.");
        }

        if ((actor.Comm & CommFlags.NoEmote) != 0)
        {
            SendToCharacter.WriteLine(context, "You cannot show emotions.");
        }
    }

    /// <summary>Runs <c>deaf</c>, which turns the private channel off entirely.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Deaf(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if ((actor.Comm & CommFlags.Deaf) != 0)
        {
            SendToCharacter.WriteLine(context, "You can now hear tells again.");
            actor.Comm &= ~CommFlags.Deaf;
        }
        else
        {
            SendToCharacter.WriteLine(context, "From now on, you won't hear tells.");
            actor.Comm |= CommFlags.Deaf;
        }
    }

    /// <summary>Runs <c>quiet</c>, which leaves only says and emotes.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Quiet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if ((actor.Comm & CommFlags.Quiet) != 0)
        {
            SendToCharacter.WriteLine(context, "Quiet mode removed.");
            actor.Comm &= ~CommFlags.Quiet;
        }
        else
        {
            SendToCharacter.WriteLine(context, "From now on, you will only hear says and emotes.");
            actor.Comm |= CommFlags.Quiet;
        }
    }

    /// <summary>Runs <c>afk</c>, reporting how many tells are waiting.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Afk(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if ((actor.Comm & CommFlags.Afk) == 0)
        {
            SendToCharacter.WriteLine(context, "You are now in AFK mode.");
            actor.Comm |= CommFlags.Afk;
            return;
        }

        actor.Comm &= ~CommFlags.Afk;

        if (actor.Tells == 0)
        {
            SendToCharacter.WriteLine(context, "AFK mode removed.  You have no tells waiting.");
            return;
        }

        SendToCharacter.Write(context, "AFK mode removed.  You have {R");
        SendToCharacter.Write(context, actor.Tells.ToString(System.Globalization.CultureInfo.InvariantCulture));
        SendToCharacter.WriteLine(context, "{x tells waiting.");
        SendToCharacter.WriteLine(context, "Type 'replay' to see tells.");
    }

    /// <summary>Runs <c>replay</c>, draining the held tells.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Replay(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.IsNpc)
        {
            SendToCharacter.WriteLine(context, "You can't replay.");
            return;
        }

        if (actor.BufferedTells.Count == 0)
        {
            SendToCharacter.WriteLine(context, "You have no tells to replay.");
            return;
        }

        foreach (string line in actor.BufferedTells)
        {
            SendToCharacter.WriteLine(context, line);
        }

        actor.BufferedTells.Clear();
    }

    /// <summary>Writes one <c>channels</c> row.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character reading the list.</param>
    /// <param name="label">Left column, padded to line up.</param>
    /// <param name="flag">Bit the row reports.</param>
    /// <param name="off">Whether a set bit means the row reads ON.</param>
    private static void ChannelStatus(
        in CommandContext context,
        Character actor,
        string label,
        CommFlags flag,
        bool off)
    {
        bool set = (actor.Comm & flag) != 0;

        SendToCharacter.Write(context, label);
        SendToCharacter.WriteLine(context, set == off ? "ON" : "OFF");
    }
}
