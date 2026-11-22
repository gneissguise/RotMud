using RotMud.Core.Domain;
using RotMud.Server.Net.Routing;

namespace RotMud.Server.Net;

/// <summary>
/// The pager: stages long text on the descriptor and hands it out one screen at a time.
/// This is <c>page_to_char</c> and <c>show_string</c> (<c>ROT1_4Src/src/comm.c:2980</c>).
/// </summary>
/// <remarks>
/// <para>
/// The state lives on the descriptor rather than the character, exactly as
/// <c>showstr_head</c> and <c>showstr_point</c> do, because it describes what one connection
/// has been shown. A page length of zero, which <c>scroll 0</c> sets, sends the whole text at
/// once and is the reason a browser terminal with scrollback never needs the pager at all.
/// </para>
/// <para>
/// Every consumed line is swallowed: <c>show_string</c> consumes the input before the
/// interpreter runs, so while a page is waiting nothing typed reaches the command table. That
/// precedence is the reason the check sits in <see cref="DescriptorRouter"/> ahead of the
/// executor rather than inside it.
/// </para>
/// <para>
/// The source splits a page between the two characters of a <c>\n\r</c> pair, dropping the
/// second into the next page. The port ends each page on the complete break instead, which
/// delivers the same bytes in the same order with a tidier frame boundary. ROT text always
/// writes breaks in pairs, so the two rules agree on every string the engine produces.
/// </para>
/// </remarks>
public sealed class Pager : IPager
{
    private readonly PromptWriter _writer;

    /// <summary>Creates the pager.</summary>
    /// <param name="writer">Output writer that colours and stages each page.</param>
    /// <exception cref="ArgumentNullException"><paramref name="writer"/> is null.</exception>
    public Pager(PromptWriter writer)
    {
        ArgumentNullException.ThrowIfNull(writer);

        _writer = writer;
    }

    /// <summary>Stages text and shows the first page.</summary>
    /// <param name="session">Connection receiving the text.</param>
    /// <param name="text">Text to page, with ROT brace tokens and one break per line.</param>
    /// <remarks>
    /// A second call replaces the first, because <c>page_to_char</c> overwrites
    /// <c>showstr_head</c> rather than queueing behind it.
    /// </remarks>
    public void Page(DescriptorData session, ReadOnlySpan<char> text)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (text.IsEmpty)
        {
            return;
        }

        session.ClearPage();

        int pageLines = session.Character?.Lines ?? 0;

        if (pageLines <= 0)
        {
            _writer.WriteText(session, text);
            session.PromptPending = true;
            return;
        }

        session.PageText = text.ToString();
        Show(session, pageLines);
    }

    /// <summary>Handles one line while a page is waiting.</summary>
    /// <param name="session">Connection that sent the line.</param>
    /// <param name="line">Raw line.</param>
    /// <returns><see langword="true"/> when the line belonged to the pager and was consumed.</returns>
    /// <remarks>
    /// An empty line asks for the next page and any word cancels the rest, which is what
    /// <c>one_argument</c> followed by the free in <c>show_string</c> amounts to.
    /// </remarks>
    public bool Step(DescriptorData session, ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!session.HasPendingPage)
        {
            return false;
        }

        if (!line.Trim().IsEmpty)
        {
            session.ClearPage();
            session.PromptPending = true;
            return true;
        }

        Show(session, session.Character?.Lines ?? 0);
        return true;
    }

    private void Show(DescriptorData session, int pageLines)
    {
        string text = session.PageText ?? "";
        int start = session.PageOffset;
        int end = start;
        int lines = 0;

        if (pageLines <= 0)
        {
            // scroll 0 arrived while a page was waiting, so the rest goes out at once.
            end = text.Length;
        }

        while (end < text.Length && pageLines > 0)
        {
            char current = text[end];
            end++;

            if (current != '\n' && current != '\r')
            {
                continue;
            }

            // A break written as a pair counts once, so "\n\r" is one line.
            if (end < text.Length && text[end] != current && (text[end] == '\n' || text[end] == '\r'))
            {
                end++;
            }

            if (++lines >= pageLines)
            {
                break;
            }
        }

        if (end > start)
        {
            _writer.WriteText(session, text.AsSpan(start, end - start));
        }

        session.PageOffset = end;
        session.PromptPending = true;

        if (text.AsSpan(end).IsWhiteSpace())
        {
            session.ClearPage();
        }
    }
}
