namespace RotMud.Server.Net;
/// <summary>What <see cref="CommandInput.Canonicalize"/> did with a raw line.</summary>
public enum CommandInputResult
{
    /// <summary>The line became a command.</summary>
    Accepted = 0,

    /// <summary>The line exceeded the length limit and was dropped.</summary>
    LineTooLong = 1,

    /// <summary>The line was accepted and the repeat counter hit the first warning.</summary>
    RepeatWarning = 2,

    /// <summary>The line was accepted and the repeat counter hit the harder warning.</summary>
    RepeatLid = 3,

    /// <summary>The line repeated too often and was replaced with <c>quit</c>.</summary>
    ForcedQuit = 4,
}

/// <summary>
/// Canonicalises one raw input line exactly as <c>read_from_buffer</c> does
/// (<c>rot14-src/src/comm.c:1475</c>).
/// </summary>
/// <remarks>
/// <para>
/// Rules kept from the C engine: <c>\n</c> and <c>\r</c> both end the line and
/// repeated terminators are skipped by the caller, only printable ASCII
/// survives, backspace deletes the previous character, a blank line becomes a
/// single space so an argument-less command still dispatches, a line longer than
/// 254 characters is rejected, and <c>!</c> repeats the previous command with the
/// spam counters at 25, 35, and 45.
/// </para>
/// <para>
/// The engine keeps the repeat counters per connection, so hold one instance per
/// socket. Canonicalisation writes into the caller's buffer, so the only
/// allocation on the steady path is the copy kept in <see cref="LastCommand"/>.
/// </para>
/// <para>
/// A <c>!</c> with no previous command becomes a blank command, matching the
/// blank-line rule rather than dispatching an empty line.
/// </para>
/// </remarks>
public sealed class CommandInput
{
    /// <summary>Longest accepted command, from <c>MAX_INPUT_LENGTH - 2</c>.</summary>
    public const int MaxInputLength = 254;

    /// <summary>Repeat count that triggers the first warning.</summary>
    public const int RepeatWarningCount = 25;

    /// <summary>Repeat count that triggers the harder warning.</summary>
    public const int RepeatLidCount = 35;

    /// <summary>Repeat count that replaces the command with <c>quit</c>.</summary>
    public const int RepeatQuitCount = 45;

    /// <summary>Command substituted once a client repeats itself too often.</summary>
    public const string ForcedQuitCommand = "quit";

    /// <summary>Last accepted command, used by <c>!</c> and the repeat counters.</summary>
    public string LastCommand { get; private set; } = "";

    /// <summary>Current run of identical commands.</summary>
    public int RepeatCount { get; private set; }

    /// <summary>Canonicalises one raw line.</summary>
    /// <param name="line">Raw text received from the socket, with or without a terminator.</param>
    /// <param name="buffer">Scratch buffer of at least <see cref="MaxInputLength"/> characters.</param>
    /// <param name="length">Number of characters written to <paramref name="buffer"/>.</param>
    /// <returns>What happened to the line.</returns>
    /// <exception cref="ArgumentException"><paramref name="buffer"/> is too small.</exception>
    public CommandInputResult Canonicalize(ReadOnlySpan<char> line, Span<char> buffer, out int length)
    {
        if (buffer.Length < MaxInputLength)
        {
            throw new ArgumentException(
                $"The scratch buffer must hold at least {MaxInputLength} characters.",
                nameof(buffer));
        }

        length = 0;
        int read = 0;

        for (; read < line.Length; read++)
        {
            char current = line[read];

            if (current is '\n' or '\r')
            {
                break;
            }

            if (length >= MaxInputLength)
            {
                return CommandInputResult.LineTooLong;
            }

            if (current == '\b')
            {
                if (length > 0)
                {
                    length--;
                }

                continue;
            }

            if (IsPrintableAscii(current))
            {
                buffer[length++] = current;
            }
        }

        if (length == 0)
        {
            buffer[length++] = ' ';
        }

        ReadOnlySpan<char> command = buffer[..length];

        if (length > 1 || command[0] == '!')
        {
            if (command[0] != '!' && !command.SequenceEqual(LastCommand))
            {
                RepeatCount = 0;
            }
            else
            {
                RepeatCount++;
            }
        }

        CommandInputResult result = RepeatCount switch
        {
            RepeatWarningCount => CommandInputResult.RepeatWarning,
            RepeatLidCount => CommandInputResult.RepeatLid,
            >= RepeatQuitCount => CommandInputResult.ForcedQuit,
            _ => CommandInputResult.Accepted,
        };

        if (result == CommandInputResult.ForcedQuit)
        {
            RepeatCount = 0;
            ForcedQuitCommand.AsSpan().CopyTo(buffer);
            length = ForcedQuitCommand.Length;
            LastCommand = ForcedQuitCommand;
            return result;
        }

        if (command[0] == '!')
        {
            LastCommand.AsSpan().CopyTo(buffer);
            length = LastCommand.Length;
            if (length == 0)
            {
                buffer[length++] = ' ';
            }

            return result;
        }

        LastCommand = new string(command);
        return result;
    }

    private static bool IsPrintableAscii(char value) => value is > (char)0x1F and < (char)0x7F;
}
