using System.Buffers.Text;
using RotMud.Commands.Lookup;
using RotMud.Commands.Olc;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.IO.Ansi;

namespace RotMud.Server.Net;

/// <summary>
/// Builds game output and prompts, then hands them to the per-connection
/// <see cref="OutboundBuffer"/>.
/// </summary>
/// <remarks>
/// <para>
/// This is the port of <c>send_to_char</c>, <c>write_to_buffer</c>, and
/// <c>bust_a_prompt</c> (<c>ROT1_4Src/src/comm.c</c>) for a WebSocket transport.
/// Text is transformed in a single pass with <see cref="AnsiParser"/> and encoded
/// directly to UTF-8, so no intermediate strings are produced.
/// </para>
/// <para>
/// Two ROT behaviours are preserved exactly. First, the leading newline from
/// <c>write_to_buffer</c>: when the outbound buffer is empty and no command was
/// just dispatched, output is prefixed with a line break so it never lands on the
/// prompt line. Second, the prompt has no trailing newline, which is what keeps
/// the browser cursor on the active line.
/// </para>
/// <para>
/// Output accumulates in <see cref="DescriptorData.Staging"/> during a pulse and
/// is committed by <see cref="Flush"/>. That mirrors <c>d-&gt;outbuf</c>: the
/// prompt is appended to whatever the pulse produced, then everything is written
/// once.
/// </para>
/// </remarks>
public sealed class PromptWriter
{
    /// <summary>
    /// Default prompt when the player has not configured one.
    /// </summary>
    /// <remarks>
    /// <c>bust_a_prompt</c> builds the default with
    /// <c>sprintf(buf, "&lt;%dhp %dm %dmv&gt; %s", hit, mana, move, prefix)</c>, so the
    /// rendered text is <c>&lt;100hp 100m 100mv&gt; </c>. In prompt-template syntax the
    /// three fields are <c>%h</c>, <c>%m</c>, and <c>%v</c>, and the trailing
    /// <c>%s</c> is the prefix, which is appended after expansion like a custom
    /// prompt's <c>ch-&gt;prefix</c>.
    /// </remarks>
    public const string DefaultPrompt = "<%hhp %mm %vmv> ";

    /// <summary>Replaces the whole prompt while <c>COMM_AFK</c> is set.</summary>
    public const string AfkPrompt = "<AFK> ";

    /// <summary>The word <c>bust_a_prompt</c> prints for an empty exit list and for a mobile's <c>%X</c>.</summary>
    private const string NoneText = "none";

    private static readonly char[] DirectionLetters = ['N', 'E', 'S', 'W', 'U', 'D'];

    private readonly MudWorld? _world;

    /// <summary>Creates a prompt builder.</summary>
    /// <param name="world">
    /// World supplying the outdoor light phase <c>%r</c> reads, or null when the caller has none.
    /// </param>
    /// <remarks>
    /// The host injects the running world, so the prompt and <c>look</c> agree about dusk. A unit
    /// test that leaves it out keeps every other token identical and only loses the sun phase for
    /// an outdoor room.
    /// </remarks>
    public PromptWriter(MudWorld? world = null) => _world = world;

    /// <summary>Appends one line of game text, terminated with a line break.</summary>
    /// <param name="session">Connection receiving the text.</param>
    /// <param name="text">Text to send, which may contain brace tokens and <c>\n\r</c> breaks.</param>
    /// <remarks>
    /// A break is appended only when the text does not already end with one, so
    /// callers can pass ROT strings that carry their own terminators. Login
    /// prompts that must leave the cursor on the active line use
    /// <see cref="WriteText"/> instead.
    /// </remarks>
    public void WriteLine(DescriptorData session, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(session);

        WriteText(session, text);

        if (!EndsWithLineBreak(session.Staging))
        {
            AppendCrLf(session.Staging);
        }
    }

    /// <summary>Appends text verbatim, with the ROT leading break and no trailing terminator.</summary>
    /// <param name="session">Connection receiving the text.</param>
    /// <param name="text">Text to send.</param>
    public void WriteText(DescriptorData session, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.Staging.WrittenCount == 0 && !session.CommandSinceLastOutput)
        {
            AppendCrLf(session.Staging);
        }

        WriteNormalized(text, session.Staging, ColorStateFor(session));
    }

    /// <summary>Appends a caller-built control frame as a binary message.</summary>
    /// <param name="session">Connection receiving the frame.</param>
    /// <param name="build">Callback that writes the JSON into the staging buffer.</param>
    public void WriteControl(DescriptorData session, Action<PooledBufferWriter> build)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(build);

        // The frame is built in a buffer of its own rather than in the session's staging buffer,
        // which still holds this pulse's game text. Committing that text here would send it as one
        // frame and the prompt as a second, either side of the control message.
        using PooledBufferWriter frame = new();
        build(frame);
        session.Output.TryCommitBinary(frame.WrittenSpan);
    }

    /// <summary>Appends the prompt, commits the pulse's output, and enforces the backlog cap.</summary>
    /// <param name="session">Connection to flush.</param>
    /// <remarks>
    /// Mirrors the tail of <c>process_output</c>: nothing is produced when the
    /// pulse also produced nothing and no command was dispatched, so an idle
    /// connection sends no frames at all. A masked session gets no prompt, because the
    /// credential prompt is the line the player is answering and a game prompt would land on
    /// top of it.
    /// </remarks>
    public void Flush(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.Output.OverBudget)
        {
            session.RequestClose(WebSocketCloseCode.SlowConsumer);
            return;
        }

        bool waiting = session.Staging.WrittenCount > 0
            || session.CommandSinceLastOutput
            || session.PromptPending;

        if (!waiting)
        {
            return;
        }

        if (session.State == ConnectionState.Playing && !session.IsMasking)
        {
            AppendPrompt(session);
        }

        CommitText(session);

        session.CommandSinceLastOutput = false;
        session.PromptPending = false;
    }

    /// <summary>Commits staged text without appending a prompt.</summary>
    /// <param name="session">Connection to commit.</param>
    /// <remarks>
    /// Used when a connection is closing, for example after <c>quit</c>, so the
    /// farewell is delivered without a trailing prompt the client would never get
    /// to use.
    /// </remarks>
    public void Commit(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.Staging.WrittenCount == 0)
        {
            return;
        }

        CommitText(session);
        session.CommandSinceLastOutput = false;
        session.PromptPending = false;
    }

    /// <summary>Resolves the colour state for a recipient.</summary>
    /// <param name="session">Connection whose character supplies the flags.</param>
    /// <returns>
    /// <see cref="AnsiColorState.Plain"/> for an NPC or a player without
    /// <c>PLR_COLOUR</c>, otherwise the player's stored colour selection.
    /// </returns>
    public static AnsiColorState ColorStateFor(DescriptorData session)
    {
        ArgumentNullException.ThrowIfNull(session);

        Character? character = session.Character;

        if (character is null)
        {
            return AnsiColorState.Default;
        }

        if (character.IsNpc)
        {
            return AnsiColorState.Plain;
        }

        bool colour = ((ulong)character.Act & (ulong)PlayerFlags.Colour) != 0;
        byte foreground = character.Color <= 16 ? character.Color : (byte)0;

        return new AnsiColorState(colour, foreground, character.ChannelColours);
    }

    private static void CommitText(DescriptorData session)
    {
        int written = session.Staging.WrittenCount;

        if (written == 0)
        {
            return;
        }

        session.Output.TryCommitText(session.Staging.WrittenSpan);
        session.Staging.Reset();
    }

    private void AppendPrompt(DescriptorData session)
    {
        Character? character = session.Character;

        if (character is null)
        {
            return;
        }

        AnsiColorState state = ColorStateFor(session);

        AppendBattleBlock(character, session.Staging, state);

        if ((character.Comm & CommFlags.Compact) == 0)
        {
            AppendCrLf(session.Staging);
        }

        if ((character.Comm & CommFlags.Prompt) == 0)
        {
            return;
        }

        if (character.Prompt.Length == 0)
        {
            ExpandPrompt(DefaultPrompt, character, session.Olc, session.Staging, state);
        }
        else
        {
            if ((character.Comm & CommFlags.Afk) != 0)
            {
                ExpandPrompt(AfkPrompt, character, session.Olc, session.Staging, state);
                return;
            }

            ExpandPrompt(character.Prompt, character, session.Olc, session.Staging, state);
        }

        if (character.Prefix.Length > 0)
        {
            AnsiParser.Write(character.Prefix, session.Staging, state);
        }
    }

    private static void AppendBattleBlock(Character character, PooledBufferWriter staging, in AnsiColorState state)
    {
        Character? victim = character.Fighting;

        if (!CanSee(character, victim))
        {
            return;
        }

        AppendCharacterName(victim!, staging, state);
        AnsiParser.Write("{x: ", staging, state);
        WriteNormalized(Meter(victim!), staging, state);
        AnsiParser.Write("{x", staging, state);
        AppendCrLf(staging);

        if (victim!.Vitals.Stun > 0)
        {
            AnsiParser.Write("{f", staging, state);
            AppendCharacterName(victim, staging, state);
            AnsiParser.Write(" is stunned.{x", staging, state);
            AppendCrLf(staging);
        }

        AnsiParser.Write("You: ", staging, state);
        WriteNormalized(Meter(character), staging, state);
        AppendCrLf(staging);
    }

    private static void AppendCharacterName(Character character, PooledBufferWriter staging, in AnsiColorState state)
    {
        ReadOnlySpan<char> name = character.IsNpc ? character.ShortDescription : character.Name;

        if (name.IsEmpty)
        {
            return;
        }

        if (char.IsAsciiLetterLower(name[0]))
        {
            AppendAscii(staging, char.ToUpperInvariant(name[0]));
            WriteNormalized(name[1..], staging, state);
            return;
        }

        WriteNormalized(name, staging, state);
    }

    private static ReadOnlySpan<char> Meter(Character character)
    {
        int maximum = character.Vitals.MaxHit;
        int percent = maximum > 0 ? character.Vitals.Hit * 100 / maximum : -1;

        return percent switch
        {
            >= 100 => "[{C**********{x]",
            >= 90 => "[{M********* {x]",
            >= 80 => "[{Y********  {x]",
            >= 70 => "[{G*******   {x]",
            >= 60 => "[{B******    {x]",
            >= 50 => "[{m*****     {x]",
            >= 40 => "[{y****      {x]",
            >= 30 => "[{g***       {x]",
            >= 20 => "[{b**        {x]",
            >= 10 => "[{R*         {x]",
            _ => "[{x          {x]",
        };
    }

    /// <summary>
    /// Approximates <c>can_see</c> from <c>ROT1_4Src/src/handler.c</c>. Phase 4
    /// replaces this with the full visibility rules once light and infravision
    /// exist.
    /// </summary>
    private static bool CanSee(Character viewer, Character? target)
    {
        if (target is null)
        {
            return false;
        }

        if ((viewer.AffectedBy & AffectedBy.Blind) != 0)
        {
            return false;
        }

        if (!ReferenceEquals(viewer.InRoom, target.InRoom) || viewer.InRoom is null)
        {
            return false;
        }

        if ((viewer.InRoom.Flags & RoomFlags.Dark) != 0 && viewer.Level < Levels.Immortal)
        {
            return false;
        }

        return true;
    }

    private void ExpandPrompt(
        ReadOnlySpan<char> template,
        Character character,
        OlcSession editor,
        PooledBufferWriter staging,
        in AnsiColorState state)
    {
        while (!template.IsEmpty)
        {
            int marker = template.IndexOf('%');

            if (marker < 0)
            {
                AnsiParser.Write(template, staging, state);
                return;
            }

            if (marker > 0)
            {
                AnsiParser.Write(template[..marker], staging, state);
            }

            template = template[(marker + 1)..];

            if (template.IsEmpty)
            {
                AnsiParser.Write("%", staging, state);
                return;
            }

            char token = template[0];
            template = template[1..];

            if (!TryExpandToken(token, character, editor, staging, state))
            {
                AppendAscii(staging, '%');
                AppendAscii(staging, token);
            }
        }
    }

    private bool TryExpandToken(
        char token,
        Character character,
        OlcSession editor,
        PooledBufferWriter staging,
        in AnsiColorState state)
    {
        ref Vitals vitals = ref character.Vitals;

        switch (token)
        {
            case 'h':
                AppendNumber(staging, vitals.Hit);
                return true;

            case 'H':
                AppendNumber(staging, vitals.MaxHit);
                return true;

            case 'm':
                AppendNumber(staging, vitals.Mana);
                return true;

            case 'M':
                AppendNumber(staging, vitals.MaxMana);
                return true;

            case 'v':
                AppendNumber(staging, vitals.Move);
                return true;

            case 'V':
                AppendNumber(staging, vitals.MaxMove);
                return true;

            case 'x':
                AppendNumber(staging, character.Experience);
                return true;

            case 'X':
                if (character.IsNpc)
                {
                    AnsiParser.Write(NoneText, staging, state);
                }
                else
                {
                    AppendNumber(
                        staging,
                        (character.Level + 1) * Experience.Cost(character) - character.Experience);
                }

                return true;

            case 'p':
                AppendNumber(staging, character.Currency.Platinum);
                return true;

            case 'g':
                AppendNumber(staging, character.Currency.Gold);
                return true;

            case 's':
                AppendNumber(staging, character.Currency.Silver);
                return true;

            case 'a':
                if (character.Level > 9)
                {
                    AppendNumber(staging, character.Alignment);
                }
                else
                {
                    AnsiParser.Write(AlignmentWord(character.Alignment), staging, state);
                }

                return true;

            case 'c':
                AppendCrLf(staging);
                return true;

            case 'e':
                AppendExits(character, staging, state);
                return true;

            case 'r':
                AppendRoomName(character, staging, state);
                return true;

            case 'z':
                if (Visibility.IsImmortal(character) && character.InRoom?.Area is Area area)
                {
                    AnsiParser.Write(area.Name, staging, state);
                }
                else
                {
                    AppendAscii(staging, ' ');
                }

                return true;

            case 'o':
                AppendRoomVnum(character, staging);
                return true;

            case 'O':
                // olc_ed_name reads a static buffer the C resets to buf[0] = '\0' and fills
                // only for an editor; its default branch writes a single space. A mortal keeps
                // the space %o left behind, because str_replace_c reuses that buffer when the
                // branch that would overwrite it does not run.
                if (Visibility.IsImmortal(character) && editor.IsEditing)
                {
                    AnsiParser.Write(editor.EditorName, staging, state);
                }
                else
                {
                    AppendAscii(staging, ' ');
                }

                return true;

            case 'R':
                if (Visibility.IsImmortal(character) && editor.TryGetEditorVnum(character, out int record))
                {
                    AppendNumber(staging, record);
                }
                else
                {
                    AppendAscii(staging, ' ');
                }

                return true;

            default:
                return false;
        }
    }

    private static ReadOnlySpan<char> AlignmentWord(int alignment) => alignment switch
    {
        >= 350 => "good",
        <= -350 => "evil",
        _ => "neutral",
    };

    private static void AppendExits(Character character, PooledBufferWriter staging, in AnsiColorState state)
    {
        if (character.InRoom is not Room room)
        {
            AnsiParser.Write(NoneText, staging, state);
            return;
        }

        bool blind = (character.AffectedBy & AffectedBy.Blind) != 0;
        bool wroteAny = false;

        for (int door = 0; door < ExitScan.DirectionCount; door++)
        {
            int outlet = ExitScan.OutletOf(character, room, door);

            if (!ExitScan.IsVisibleExit(character, room, outlet, infraRed: true)
                && (blind || ExitScan.FindGate(room, door) is null))
            {
                continue;
            }

            if (wroteAny)
            {
                AppendAscii(staging, ' ');
            }

            AppendAscii(staging, DirectionLetters[door]);
            wroteAny = true;
        }

        if (!wroteAny)
        {
            AnsiParser.Write(NoneText, staging, state);
        }
    }

    private void AppendRoomName(Character character, PooledBufferWriter staging, in AnsiColorState state)
    {
        if (character.InRoom is not Room room)
        {
            AppendAscii(staging, ' ');
            return;
        }

        bool holyLight = !character.IsNpc
            && ((ulong)character.Act & (ulong)PlayerFlags.HolyLight) != 0;
        bool blind = (character.AffectedBy & AffectedBy.Blind) != 0;

        if (holyLight || (!blind && !Visibility.RoomIsDark(room, _world)))
        {
            AnsiParser.Write(room.Name, staging, state);
            return;
        }

        AnsiParser.Write("darkness", staging, state);
    }

    private static void AppendRoomVnum(Character character, PooledBufferWriter staging)
    {
        if (Visibility.IsImmortal(character) && character.InRoom is Room room)
        {
            AppendNumber(staging, room.Vnum);
            return;
        }

        AppendAscii(staging, ' ');
    }

    private static void WriteNormalized(ReadOnlySpan<char> text, PooledBufferWriter staging, in AnsiColorState state)
    {
        while (!text.IsEmpty)
        {
            int breakAt = text.IndexOfAny('\n', '\r');

            if (breakAt < 0)
            {
                AnsiParser.Write(text, staging, state);
                return;
            }

            if (breakAt > 0)
            {
                AnsiParser.Write(text[..breakAt], staging, state);
            }

            char terminator = text[breakAt];
            AppendCrLf(staging);
            text = text[(breakAt + 1)..];

            if (!text.IsEmpty && text[0] != terminator && (text[0] == '\n' || text[0] == '\r'))
            {
                text = text[1..];
            }
        }
    }

    private static void AppendCrLf(PooledBufferWriter staging)
    {
        Span<byte> span = staging.GetSpan(2);
        span[0] = (byte)'\r';
        span[1] = (byte)'\n';
        staging.Advance(2);
    }

    private static bool EndsWithLineBreak(PooledBufferWriter staging)
    {
        int written = staging.WrittenCount;

        return written > 0 && staging.WrittenSpan[written - 1] == (byte)'\n';
    }

    private static void AppendAscii(PooledBufferWriter staging, char value)
    {
        Span<byte> span = staging.GetSpan(1);
        span[0] = (byte)value;
        staging.Advance(1);
    }

    private static void AppendNumber(PooledBufferWriter staging, long value)
    {
        Span<byte> span = staging.GetSpan(20);

        if (Utf8Formatter.TryFormat(value, span, out int written))
        {
            staging.Advance(written);
        }
    }
}
