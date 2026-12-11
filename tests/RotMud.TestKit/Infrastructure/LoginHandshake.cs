using RotMud.Server.Net;

namespace RotMud.TestKit.Infrastructure;

/// <summary>
/// What a client sees between the password and the world: the message of the day, its pager, and the
/// greeting that follows the acknowledgement.
/// </summary>
/// <remarks>
/// The source prints the message of the day for every login and consumes one input line before the
/// greeting (<c>comm.c:2566-2588</c>), and the pager takes a line per screen, so a test that types a
/// command straight after the password loses it to the pager. The strings live here so a socket test
/// and a browser journey read the same ones.
/// </remarks>
public static class LoginHandshake
{
    /// <summary>The state frame the server sends once the session is in the world.</summary>
    public const string PlayingState = "\"state\":\"playing\"";

    /// <summary>The pager marker a message of the day longer than one screen leaves on the last line.</summary>
    public const string MotdPagerPrompt = "[Hit Return to continue]";

    /// <summary>Most screens a message of the day can span.</summary>
    public const int MaxMotdPages = 8;

    /// <summary>
    /// Blank lines sent at once before the world is read: one finishes the page a paged message of
    /// the day is showing, and one acknowledges the message. A line that is left over is an empty
    /// command in play, which the interpreter ignores.
    /// </summary>
    public const int MotdAcknowledgeLines = 3;

    /// <summary>The greeting sent after the acknowledgement, from the server's own constant.</summary>
    public const string WelcomeLine = LoginFlow.WelcomeLine;

    /// <summary>One prompt of the login walk and the line that answers it.</summary>
    /// <param name="Prompt">Text the server asks with.</param>
    /// <param name="Answer">Line that answers it.</param>
    public readonly record struct Step(string Prompt, string Answer);

    /// <summary>
    /// The creation walk a name the store has never seen is taken through, after the name
    /// confirmation.
    /// </summary>
    /// <param name="password">Password to set.</param>
    /// <returns>The prompts and answers, in order, after the name.</returns>
    /// <remarks>
    /// The new-password prompt echoes the name with the server's own capitalisation, which is not
    /// the spelling the client typed, so only the part that does not change is matched.
    /// </remarks>
    public static IReadOnlyList<Step> DirectCreation(string password) =>
    [
        new("Did I get that right", "yes"),
        new("Give me a password for", password),
        new("Please retype password", password),
        .. Profile(),
    ];

    /// <summary>Whether a control frame announces that the session is in the world.</summary>
    /// <param name="isBinary">Whether the frame was a binary control frame.</param>
    /// <param name="payload">Frame text.</param>
    /// <returns>True for the playing state frame.</returns>
    public static bool IsPlaying(bool isBinary, string payload) =>
        isBinary && payload.Contains(PlayingState, StringComparison.Ordinal);

    /// <summary>
    /// Reads and acknowledges the message of the day until the server announces the playing state.
    /// </summary>
    /// <param name="sendLine">Sends one line, which the pager or the acknowledgement consumes.</param>
    /// <param name="readFrame">Reads one frame and reports whether it was binary and what it held.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    /// <remarks>
    /// The lines are sent before anything is read because a page advance that has no text left
    /// prints nothing, so a client that waits for a reply to each line waits forever. A blank line is
    /// what the pager and the acknowledgement both take, and a spare one is an empty command, which
    /// the interpreter ignores.
    /// </remarks>
    public static async Task AcknowledgeMotdAsync(
        Func<string, CancellationToken, Task> sendLine,
        Func<CancellationToken, Task<(bool IsBinary, string Payload)>> readFrame,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sendLine);
        ArgumentNullException.ThrowIfNull(readFrame);

        for (int line = 0; line < MotdAcknowledgeLines; line++)
        {
            await sendLine("\n", cancellationToken).ConfigureAwait(false);
        }

        while (true)
        {
            (bool isBinary, string payload) = await readFrame(cancellationToken).ConfigureAwait(false);

            if (IsPlaying(isBinary, payload))
            {
                return;
            }
        }
    }

    private static IReadOnlyList<Step> Profile() =>
    [
        new("What is your race", "human"),
        new("What is your sex", "m"),
        new("What is your class", "warrior"),
        new("Which alignment", "n"),
        new("Customize (Y/N)?", "n"),
        new("Your choice?", "sword"),
    ];
}
