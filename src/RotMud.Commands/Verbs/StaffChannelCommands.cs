// Ported from RoT 1.4 (rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The staff chat surface: <c>wiznet</c> and the five echoes, all from
/// <c>act_wiz.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The echoes share one shape: pick an audience, and for each member send an optional
/// prefix of angled brackets followed by the raw argument. The prefix is sent only when the
/// reader's level reaches the speaker's, which is how a staff member sees where a line came
/// from without the staff below them seeing the same marker.
/// </para>
/// <para>
/// <c>wecho</c> is the emergency echo: it repeats three times so a dropped frame cannot hide
/// it, then restores and pacifies the whole world through <c>StaffWorldCommands.Restore</c> and
/// <c>StaffPunishmentCommands.AllPeace</c>, in the order the source uses.
/// </para>
/// </remarks>
public static class StaffChannelCommands
{
    /// <summary>Reply when <c>wiznet</c> is switched on.</summary>
    public const string WiznetOnLine = "Welcome to Wiznet!";

    /// <summary>Reply when <c>wiznet</c> is switched off.</summary>
    public const string WiznetOffLine = "Signing off of Wiznet.";

    /// <summary>Header of the <c>wiznet status</c> listing.</summary>
    public const string WiznetStatusHeader = "Wiznet status:";

    /// <summary>Header of the <c>wiznet show</c> listing.</summary>
    public const string WiznetShowHeader = "Wiznet options available to you are:";

    /// <summary>Reply for a word the table does not hold, or one above the reader's trust.</summary>
    public const string WiznetNoSuchOptionLine = "No such option.";

    /// <summary>Refusal for a bare <c>gecho</c>.</summary>
    public const string GlobalEchoLine = "Global echo what?";

    /// <summary>Refusal for a bare <c>echo</c>.</summary>
    public const string LocalEchoLine = "Local echo what?";

    /// <summary>Refusal for a bare <c>zecho</c>.</summary>
    public const string ZoneEchoLine = "Zone echo what?";

    /// <summary>Refusal for a bare <c>wecho</c>.</summary>
    public const string WarnEchoLine = "Warn echo what?";

    /// <summary>Refusal for a bare <c>pecho</c>.</summary>
    public const string PersonalEchoLine = "Personal echo what?";

    /// <summary>Reply when <c>pecho</c> names nobody.</summary>
    public const string PersonalEchoTargetLine = "Target not found.";

    /// <summary>Design that wraps a <c>wecho</c> line.</summary>
    public const string WarnEchoFormat = "{z{B***{x {R";

    /// <summary>Design that closes a <c>wecho</c> line.</summary>
    public const string WarnEchoTrailer = "{x {z{B***{x";

    /// <summary>How many times <c>wecho</c> repeats its line.</summary>
    public const int WarnEchoRepeats = 3;

    /// <summary>Runs <c>wiznet</c>: the staff preference toggles.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Option word, or one of <c>on</c>, <c>off</c>, <c>status</c>, and <c>show</c>.</param>
    public static void Wiznet(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        if (text.IsEmpty)
        {
            Toggle(context, actor, WiznetFlags.On, WiznetOffLine, WiznetOnLine);
            return;
        }

        if (IsPrefixOf(text, "on"))
        {
            actor.Wiznet |= WiznetFlags.On;
            SendToCharacter.WriteLine(context, WiznetOnLine);
            return;
        }

        if (IsPrefixOf(text, "off"))
        {
            actor.Wiznet &= ~WiznetFlags.On;
            SendToCharacter.WriteLine(context, WiznetOffLine);
            return;
        }

        if (IsPrefixOf(text, "status"))
        {
            SendToCharacter.WriteLine(context, WiznetStatusHeader);
            WriteStatus(context, actor);
            return;
        }

        if (IsPrefixOf(text, "show"))
        {
            SendToCharacter.WriteLine(context, WiznetShowHeader);
            WriteAvailable(context, actor);
            return;
        }

        int index = WiznetTable.Lookup(text);
        int trust = TrustResolver.Resolve(actor);

        if (index < 0 || trust < WiznetTable.Options[index].MinimumTrust)
        {
            SendToCharacter.WriteLine(context, WiznetNoSuchOptionLine);
            return;
        }

        WiznetOption option = WiznetTable.Options[index];

        if ((actor.Wiznet & option.Flag) != 0)
        {
            actor.Wiznet &= ~option.Flag;
            SendToCharacter.WriteLine(context, $"You will no longer see {option.Name} on wiznet.");
            return;
        }

        actor.Wiznet |= option.Flag;
        SendToCharacter.WriteLine(context, $"You will now see {option.Name} on wiznet.");
    }

    /// <summary>Runs <c>gecho</c>: a line to everyone in play.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to send.</param>
    public static void GlobalEcho(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, GlobalEchoLine);
            return;
        }

        WriteEverywhere(context, argument, "global> ", null);
    }

    /// <summary>Runs <c>echo</c>: a line to everyone in the speaker's room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to send.</param>
    public static void LocalEcho(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, LocalEchoLine);
            return;
        }

        WriteEverywhere(context, argument, "local> ", context.Character.InRoom);
    }

    /// <summary>Runs <c>zecho</c>: a line to everyone in the speaker's area.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to send.</param>
    public static void ZoneEcho(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, ZoneEchoLine);
            return;
        }

        Character actor = context.Character;

        if (actor.InRoom?.Area is not Area area)
        {
            return;
        }

        foreach (Character reader in context.World.Characters)
        {
            if (reader.IsNpc || reader.InRoom?.Area != area)
            {
                continue;
            }

            WriteEcho(context, reader, argument, "zone> ");
        }
    }

    /// <summary>Runs <c>wecho</c>: a framed line, three times, then the world is calmed.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to send.</param>
    public static void WarnEcho(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, WarnEchoLine);
            return;
        }

        char[] scratch = new char[WarnEchoFormat.Length + argument.Length + WarnEchoTrailer.Length];
        WarnEchoFormat.AsSpan().CopyTo(scratch);
        argument.CopyTo(scratch.AsSpan(WarnEchoFormat.Length));
        WarnEchoTrailer.AsSpan().CopyTo(scratch.AsSpan(WarnEchoFormat.Length + argument.Length));
        ReadOnlySpan<char> framed = scratch;

        for (int repeat = 0; repeat < WarnEchoRepeats; repeat++)
        {
            WriteEverywhere(context, framed, "global> ", null);
        }

        // The source then runs do_restore "all" and do_allpeace, in that order.
        StaffWorldCommands.Restore(context, "all");
        StaffPunishmentCommands.AllPeace(context, []);
    }

    /// <summary>Runs <c>pecho</c>: one line to one character, echoed back to the speaker.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, then the line to send.</param>
    public static void PersonalEcho(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> message);

        if (name.IsEmpty || message.IsEmpty)
        {
            SendToCharacter.WriteLine(context, PersonalEchoLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, PersonalEchoTargetLine);
            return;
        }

        WriteEcho(context, victim, message, "personal> ");
        WriteEcho(context, actor, message, "personal> ");
    }

    /// <summary>
    /// Sends a line to every player in play, or to the players of one room when a room is
    /// given.
    /// </summary>
    private static void WriteEverywhere(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        ReadOnlySpan<char> prefix,
        Room? room)
    {
        foreach (Character reader in context.World.Characters)
        {
            if (reader.IsNpc || (room is not null && !ReferenceEquals(reader.InRoom, room)))
            {
                continue;
            }

            WriteEcho(context, reader, argument, prefix);
        }
    }

    /// <summary>Sends one echo line to one reader, with the prefix the source gates on level.</summary>
    private static void WriteEcho(
        in CommandContext context,
        Character reader,
        ReadOnlySpan<char> argument,
        ReadOnlySpan<char> prefix)
    {
        CommandContext readerContext = context.For(reader);

        if (reader.Level >= context.Character.Level)
        {
            SendToCharacter.Write(readerContext, prefix);
        }

        SendToCharacter.Write(readerContext, argument);
        SendToCharacter.WriteBreak(readerContext);
    }

    /// <summary>Writes the bits that are set, in table order, the <c>wiznet status</c> body.</summary>
    private static void WriteStatus(in CommandContext context, Character actor)
    {
        List<string> words = [];

        if ((actor.Wiznet & WiznetFlags.On) == 0)
        {
            words.Add("off");
        }

        foreach (WiznetOption option in WiznetTable.Options)
        {
            if ((actor.Wiznet & option.Flag) != 0)
            {
                words.Add(option.Name);
            }
        }

        SendToCharacter.WriteLine(context, string.Join(' ', words));
    }

    /// <summary>Writes the options the reader's trust reaches, the <c>wiznet show</c> body.</summary>
    private static void WriteAvailable(in CommandContext context, Character actor)
    {
        int trust = TrustResolver.Resolve(actor);
        List<string> words = [];

        foreach (WiznetOption option in WiznetTable.Options)
        {
            if (option.MinimumTrust <= trust)
            {
                words.Add(option.Name);
            }
        }

        SendToCharacter.WriteLine(context, string.Join(' ', words));
    }

    /// <summary>Toggles one bit and reports which way it went.</summary>
    private static void Toggle(
        in CommandContext context,
        Character actor,
        WiznetFlags flag,
        string offLine,
        string onLine)
    {
        if ((actor.Wiznet & flag) != 0)
        {
            actor.Wiznet &= ~flag;
            SendToCharacter.WriteLine(context, offLine);
            return;
        }

        actor.Wiznet |= flag;
        SendToCharacter.WriteLine(context, onLine);
    }

    /// <summary>
    /// Whether the argument is a prefix of a keyword, the <c>str_prefix</c> test the source
    /// uses to accept <c>o</c> for <c>on</c>.
    /// </summary>
    private static bool IsPrefixOf(ReadOnlySpan<char> argument, ReadOnlySpan<char> keyword) =>
        keyword.StartsWith(argument, StringComparison.OrdinalIgnoreCase);
}
