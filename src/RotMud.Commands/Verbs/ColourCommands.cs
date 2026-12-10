// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// Rot 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Ansi;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_colour</c> port from <c>act_comm.c:3245</c>: the on and off switch, the palette
/// listing, the default foreground, and the twenty-two per-channel overrides.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Three rows share this handler, exactly as they share <c>do_colour</c> in the source:
/// <c>colour</c>, <c>color</c>, and <c>ansi</c>. The last one is the spelling the source's own
/// syntax line advertises, and it is the only one that can be typed while asleep.
/// </para>
/// <para>
/// A bare <c>colour</c> toggles <c>PLR_COLOUR</c>. The off message is written without brace
/// tokens because the source sends it through <c>send_to_char_bw</c>, which does not parse them,
/// so a player turning colour off must not see a colour code in the confirmation.
/// </para>
/// <para>
/// A channel takes a number from 0 to 17. Both 0 and 17 mean "the channel's own colour": the
/// source stores 17 and resolves it through <c>colour_channel</c> to the same reset it gives 0,
/// so the port normalises 17 to 0 rather than keeping a second spelling of "default".
/// </para>
/// </remarks>
public static class ColourCommands
{
    /// <summary>The <c>colour {{list|#|&lt;channel&gt; #}</c> syntax line.</summary>
    public const string SyntaxLine = "Syntax: color {list|#|<channel> #}";

    /// <summary>Refusal for a selection past the palette.</summary>
    public const string OutOfRangeLine = "Color number must be 0-17";

    /// <summary>The message for turning colour on, which is itself coloured.</summary>
    public const string ColourOnLine = "{bC{ro{yl{co{mu{gr{x is now {rON{x, Way Cool!";

    /// <summary>The message for turning colour off, sent unparsed.</summary>
    public const string ColourOffLine = "Colour is now OFF, <sigh>";

    /// <summary>Confirmation of a stored selection.</summary>
    public const string OkLine = "{xOK";

    /// <summary>Highest selection the verb accepts.</summary>
    public const int MaximumSelection = 17;

    // The channel words of do_colour, in the order their branches appear in the source, paired
    // with the palette slot each one writes.
    private static readonly (string Word, AnsiChannel Channel, string Confirmation)[] Channels =
    [
        ("ooc", AnsiChannel.Auction, "ooc channel set."),
        ("cgossip", AnsiChannel.ClanGossip, "clan gossip channel set."),
        ("clan", AnsiChannel.ClanTalk, "clan talk channel set."),
        ("gossip", AnsiChannel.Gossip, "gossip channel set."),
        ("grats", AnsiChannel.Grats, "grats channel set."),
        ("gtell", AnsiChannel.GroupTell, "group tell channel set."),
        ("immtalk", AnsiChannel.ImmortalTalk, "immortal talk channel set."),
        ("music", AnsiChannel.Music, "music channel set."),
        ("ask", AnsiChannel.Question, "question/answer channel set."),
        ("quote", AnsiChannel.Quote, "quote channel set."),
        ("say", AnsiChannel.Say, "say channel set."),
        ("shout", AnsiChannel.Shout, "shout/yell channel set."),
        ("tell", AnsiChannel.Tell, "tell/reply channel set."),
        ("wiznet", AnsiChannel.Wiznet, "wiznet channel set."),
        ("mobsay", AnsiChannel.MobileTalk, "mobile talk channel set."),
        ("room", AnsiChannel.RoomTitle, "room name display set."),
        ("condition", AnsiChannel.OpponentCondition, "character condition display set."),
        ("fight", AnsiChannel.FightActions, "your fight actions set."),
        ("opponent", AnsiChannel.OpponentFightActions, "opponents fight actions set."),
        ("disarm", AnsiChannel.Disarm, "disarm display set."),
        ("witness", AnsiChannel.Witness, "witness fight actions set."),
        ("qgossip", AnsiChannel.QuestGossip, "quest gossip channel set."),
    ];

    // The palette listing, in the source's own layout: colours first, then the channel words.
    private static readonly string[] ListingLines =
    [
        "",
        "Colors:",
        "     0 - Reset           9 - Bright Red",
        "     1 - Red            10 - Bright Green",
        "     2 - Green          11 - Yellow",
        "     3 - Brown          12 - Bright Blue",
        "     4 - Blue           13 - Bright Magenta",
        "     5 - Magenta        14 - Bright Cyan",
        "     6 - Cyan           15 - Bright White",
        "     7 - White          16 - Black",
        "     8 - Grey           17 - None",
        "Channels:",
        "     ooc        cgossip    clan",
        "     gossip     grats      gtell",
        "     immtalk    music      ask",
        "     quote      say        shout",
        "     tell       wiznet     mobsay",
        "     room       condition  fight",
        "     opponent   witness    disarm",
        "     qgossip",
        "For a more detailed list, see HELP COLORS",
        "For a list of current settings, see HELP SETTINGS"
    ];

    /// <summary>Runs <c>colour</c>, <c>color</c>, or <c>ansi</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Nothing, <c>list</c>, a number, or a channel and a number.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            Toggle(context, actor);
            return;
        }

        if (word.StartsWith("list", StringComparison.OrdinalIgnoreCase))
        {
            foreach (string line in ListingLines)
            {
                SendToCharacter.WriteLine(context, line);
            }

            return;
        }

        if (TrySelection(word, out byte selection))
        {
            actor.Color = selection == MaximumSelection ? (byte)0 : selection;

            SendToCharacter.WriteLine(context, OkLine);
            return;
        }

        if (rest.IsEmpty || !IsNumber(rest))
        {
            SendToCharacter.WriteLine(context, SyntaxLine);
            return;
        }

        int value = ParseNumber(rest);

        if (value >= MaximumSelection + 1)
        {
            SendToCharacter.WriteLine(context, OutOfRangeLine);
            return;
        }

        foreach ((string channelWord, AnsiChannel channel, string confirmation) in Channels)
        {
            if (!word.StartsWith(channelWord, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            actor.ChannelColours[channel] = (byte)value;
            SendToCharacter.WriteLine(context, confirmation);
            return;
        }

        SendToCharacter.WriteLine(context, SyntaxLine);
    }

    private static void Toggle(in CommandContext context, Character actor)
    {
        if ((actor.Act & (ActFlags)PlayerFlags.Colour) == 0)
        {
            actor.Act |= (ActFlags)PlayerFlags.Colour;
            SendToCharacter.WriteLine(context, ColourOnLine);
            return;
        }

        // The source turns colour off first and then writes through send_to_char_bw, so this
        // message reaches the player as plain text with the tokens intact.
        actor.Act &= ~(ActFlags)PlayerFlags.Colour;
        SendToCharacter.WriteLine(context, ColourOffLine);
    }

    private static bool TrySelection(ReadOnlySpan<char> word, out byte selection)
    {
        selection = 0;

        if (!IsNumber(word))
        {
            return false;
        }

        int value = ParseNumber(word);

        if (value > MaximumSelection)
        {
            return false;
        }

        selection = (byte)value;
        return true;
    }

    private static bool IsNumber(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return false;
        }

        foreach (char character in text)
        {
            if (!char.IsAsciiDigit(character))
            {
                return false;
            }
        }

        return true;
    }

    private static int ParseNumber(ReadOnlySpan<char> text)
    {
        int value = 0;

        foreach (char character in text)
        {
            if (value > 1000)
            {
                return value;
            }

            value = (value * 10) + (character - '0');
        }

        return value;
    }
}
