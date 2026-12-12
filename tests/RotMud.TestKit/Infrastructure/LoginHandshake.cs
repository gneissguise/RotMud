using RotMud.Server.Net;

namespace RotMud.TestKit.Infrastructure;

/// <summary>
/// What a client sees between the password and the world: the message of the day and the
/// greeting that follows the acknowledgement.
/// </summary>
/// <remarks>
/// The source prints the message of the day for every login and consumes one input line before the
/// greeting (<c>comm.c:2566-2588</c>), so a test that types a command straight after the password
/// loses it to the acknowledgement. The socket and browser journeys use the same strings.
/// </remarks>
public static class LoginHandshake
{
    /// <summary>The state frame the server sends when it is ready for the acknowledgement.</summary>
    public const string ReadMotdState = "\"state\":\"read-motd\"";

    /// <summary>The state frame the server sends once the session is in the world.</summary>
    public const string PlayingState = "\"state\":\"playing\"";

    /// <summary>The acknowledgement marker printed by the shipped message of the day.</summary>
    public const string MotdPagerPrompt = "[Hit Return to continue]";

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
    /// Waits for the message of the day state, acknowledges it, and waits for the playing state.
    /// </summary>
    /// <param name="sendLine">Sends the acknowledgement line.</param>
    /// <param name="readFrame">Reads one frame and reports whether it was binary and what it held.</param>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes once the session is in the world.</returns>
    public static async Task AcknowledgeMotdAsync(
        Func<string, CancellationToken, Task> sendLine,
        Func<CancellationToken, Task<(bool IsBinary, string Payload)>> readFrame,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sendLine);
        ArgumentNullException.ThrowIfNull(readFrame);

        while (true)
        {
            (bool isBinary, string payload) = await readFrame(cancellationToken).ConfigureAwait(false);

            if (isBinary && payload.Contains(ReadMotdState, StringComparison.Ordinal))
            {
                break;
            }
        }

        await sendLine("\n", cancellationToken).ConfigureAwait(false);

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
