using System.Net.WebSockets;
using System.Text;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Server.Net;

namespace RotMud.Tests.Unit;

/// <summary>
/// The pager behind <c>help</c> and the other long listings: <c>page_to_char</c> and
/// <c>show_string</c> from <c>rot14-src/src/comm.c</c>.
/// </summary>
/// <remarks>
/// The interesting cases are all about consumption. A waiting page swallows the next line,
/// an empty line asks for more, and any word throws the rest away, so nothing typed while a
/// page is open may reach the command table.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class PagerTests
{
    [Fact]
    public void Page_SendsTheFirstPageOnly()
    {
        Fixture f = new(lines: 3);

        f.Page("one\r\ntwo\r\nthree\r\nfour\r\nfive\r\n");

        Assert.Equal("\r\none\r\ntwo\r\nthree\r\n", f.Take());
        Assert.True(f.Session.HasPendingPage);
    }

    [Fact]
    public void Step_OnAnEmptyLine_SendsTheNextPage()
    {
        Fixture f = new(lines: 3);
        f.Page("one\r\ntwo\r\nthree\r\nfour\r\nfive\r\n");
        f.Take();

        Assert.True(f.Pager.Step(f.Session, ""));
        Assert.Equal("\r\nfour\r\nfive\r\n", f.Take());
        Assert.False(f.Session.HasPendingPage);
    }

    [Fact]
    public void Page_WhenTheTextFits_SendsEverythingAndKeepsNoState()
    {
        Fixture f = new(lines: 22);

        f.Page("one\r\ntwo\r\n");

        Assert.Equal("\r\none\r\ntwo\r\n", f.Take());
        Assert.False(f.Session.HasPendingPage);
    }

    [Fact]
    public void Page_WithNoPageLength_SendsTheWholeText()
    {
        Fixture f = new(lines: 0);
        StringBuilder builder = new();

        for (int index = 0; index < 60; index++)
        {
            builder.Append("line").Append(index).Append("\r\n");
        }

        string text = builder.ToString();

        f.Page(text);

        Assert.Equal("\r\n" + text, f.Take());
        Assert.False(f.Session.HasPendingPage);
    }

    [Fact]
    public void Step_OnAnyWord_DropsTheRestOfTheListing()
    {
        Fixture f = new(lines: 3);
        f.Page("one\r\ntwo\r\nthree\r\nfour\r\nfive\r\n");
        f.Take();

        Assert.True(f.Pager.Step(f.Session, "look"));
        Assert.False(f.Session.HasPendingPage);
        Assert.Equal("", f.Take());
    }

    [Fact]
    public void Step_WithoutAPage_DoesNotConsumeTheLine()
    {
        Fixture f = new(lines: 3);

        Assert.False(f.Pager.Step(f.Session, "look"));
    }

    [Fact]
    public void Page_ReplacesAPageThatIsStillWaiting()
    {
        Fixture f = new(lines: 2);
        f.Page("one\r\ntwo\r\nthree\r\n");
        f.Take();

        f.Page("alpha\r\nbeta\r\ngamma\r\n");

        Assert.Equal("\r\nalpha\r\nbeta\r\n", f.Take());
    }

    [Fact]
    public void Page_CountsABreakPairAsOneLine()
    {
        Fixture f = new(lines: 2);

        // Three \n\r pairs: the second page starts at the third line, not half way
        // through a pair.
        f.Page("one\r\ntwo\r\nthree\r\n");

        string first = f.Take();

        Assert.True(f.Pager.Step(f.Session, ""));
        string second = f.Take();

        Assert.Equal("\r\none\r\ntwo\r\n", first);
        Assert.Equal("\r\nthree\r\n", second);
        Assert.False(f.Session.HasPendingPage);
    }

    [Fact]
    public void Flush_WhileMasking_AppendsNoGamePrompt()
    {
        Fixture f = new(lines: 3);
        f.Session.TrySetMasking(true);
        f.Writer.WriteText(f.Session, "Old password: ");
        f.Session.PromptPending = true;

        f.Writer.Flush(f.Session);

        string text = f.Take();

        Assert.Contains("Old password: ", text, StringComparison.Ordinal);
        Assert.DoesNotContain("hp", text, StringComparison.Ordinal);
    }

    private sealed class Fixture
    {
        private readonly Pager _pager;

        public Fixture(int lines)
        {
            Session = new DescriptorData(1, new ConnectionChannel(), new OutboundBuffer(), "test");
            Session.TrySetState(ConnectionState.Playing);

            Character character = new(1, "Tester")
            {
                Level = 1,
                Lines = lines,
                Comm = CommFlags.Prompt | CommFlags.Compact
            };
            Session.Character = character;

            _pager = new Pager(Writer);
        }

        public DescriptorData Session { get; }

        public PromptWriter Writer { get; } = new();

        public Pager Pager => _pager;

        public void Page(string text) => _pager.Page(Session, text);

        public string Take()
        {
            Writer.Commit(Session);

            StringBuilder builder = new();

            while (Session.Output.TryRead(out OutboundChunk chunk))
            {
                if (chunk.MessageType == WebSocketMessageType.Text)
                {
                    builder.Append(Encoding.UTF8.GetString(chunk.Memory.Span));
                }

                Session.Output.Release(chunk);
            }

            return builder.ToString();
        }
    }
}
