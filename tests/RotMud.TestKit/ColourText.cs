namespace RotMud.TestKit;

/// <summary>
/// The colour removed, so a case can assert on the words a player reads rather than on the codes
/// around them.
/// </summary>
/// <remarks>
/// <para>
/// The same sentence reaches a case in two forms. A command writes ROT brace tokens (<c>{B</c>,
/// <c>{x</c>, <c>{{</c>) into the sink, because that is what the source's strings hold; the WebSocket
/// transport converts those to ANSI SGR (<c>\x1b[1;34m</c>) before it sends, because the client is a
/// terminal. A case that asserts on the raw text therefore has to reproduce whichever form its capture
/// happens to be in, and a message that gained a colour becomes a failed assertion about a message that
/// did not change.
/// </para>
/// <para>
/// What must not be stripped is a message that is about codes, which is why this lives in the kit and
/// is used by choice: the ANSI parser's own cases and the terminal journeys assert on the codes
/// themselves.
/// </para>
/// </remarks>
public static class ColourText
{
    /// <summary>Removes every brace token and every ANSI SGR run, keeping the text.</summary>
    /// <param name="text">Text carrying either form, or neither.</param>
    /// <returns>The same text without the codes.</returns>
    public static string Plain(ReadOnlySpan<char> text)
    {
        Span<char> buffer = text.Length <= 1024 ? stackalloc char[text.Length] : new char[text.Length];
        int length = 0;

        for (int index = 0; index < text.Length; index++)
        {
            char current = text[index];

            // ANSI SGR: ESC [ ... letter. Written by the transport, never by a command.
            if (current == '\u001b' && index + 1 < text.Length && text[index + 1] == '[')
            {
                index += 2;

                while (index < text.Length && !char.IsAsciiLetter(text[index]))
                {
                    index++;
                }

                continue;
            }

            if (current != '{' || index + 1 == text.Length)
            {
                buffer[length++] = current;
                continue;
            }

            // The escaped brace is the one token that produces a character.
            if (text[index + 1] == '{')
            {
                buffer[length++] = '{';
            }

            index++;
        }

        return new string(buffer[..length]);
    }
}
