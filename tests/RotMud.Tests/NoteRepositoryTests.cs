using RotMud.Core.Domain.Notes;
using RotMud.Server.Persistence;

namespace RotMud.Tests;

/// <summary>
/// The board file format: the <c>save_notes</c> record and the parser that reads it
/// back.
/// </summary>
/// <remarks>
/// The store is a plain text file per board, so a round trip is the only thing that
/// keeps the writer and the reader honest. Every case works in a fresh directory
/// under the temp path so a failed run cannot leave notes behind for another one.
/// </remarks>
public class NoteRepositoryTests
{
    [Fact]
    public void Save_ThenLoad_KeepsEveryField()
    {
        using BoardDirectory directory = new();
        NoteBook book = new();

        book.Board(NoteKind.Note).Add(new NoteEntry(
            "Scribe",
            "Mon Oct 27 12:00:00 2026",
            1_700_000_000,
            "all immortal",
            "A subject",
            "line one\n\rline two\n\r"));

        NoteRepository.Save(book, directory.Path);

        NoteBook reloaded = new();
        int loaded = NoteRepository.Load(reloaded, directory.Path);

        Assert.Equal(1, loaded);

        NoteEntry note = reloaded.Board(NoteKind.Note).Notes[0];

        Assert.Equal("Scribe", note.Sender);
        Assert.Equal("Mon Oct 27 12:00:00 2026", note.Date);
        Assert.Equal(1_700_000_000, note.Stamp);
        Assert.Equal("all immortal", note.To);
        Assert.Equal("A subject", note.Subject);
        Assert.Equal("line one\n\rline two\n\r", note.Text);
    }

    [Fact]
    public void Save_WritesEachBoardToItsOwnFile()
    {
        using BoardDirectory directory = new();
        NoteBook book = new();

        book.Board(NoteKind.News).Add(new NoteEntry("Scribe", "d", 1, "all", "s", "t"));

        NoteRepository.Save(book, directory.Path);

        Assert.True(File.Exists(Path.Combine(directory.Path, "news.not")));
        Assert.False(File.Exists(Path.Combine(directory.Path, "notes.not")));
    }

    [Fact]
    public void Save_AnEmptyBoard_RemovesTheStaleFile()
    {
        using BoardDirectory directory = new();
        NoteBook book = new();

        book.Board(NoteKind.Note).Add(new NoteEntry("Scribe", "d", 1, "all", "s", "t"));
        NoteRepository.Save(book, directory.Path);

        book.Board(NoteKind.Note).RemoveAt(0);
        NoteRepository.Save(book, directory.Path);

        Assert.False(File.Exists(Path.Combine(directory.Path, "notes.not")));
    }

    [Fact]
    public void Load_AnEmptyDirectory_LoadsNothing()
    {
        using BoardDirectory directory = new();
        NoteBook book = new();

        Assert.Equal(0, NoteRepository.Load(book, directory.Path));
    }

    [Fact]
    public void Load_KeepsBoardsApart()
    {
        using BoardDirectory directory = new();
        NoteBook book = new();

        book.Board(NoteKind.Idea).Add(new NoteEntry("A", "d", 1, "all", "idea", "t"));
        book.Board(NoteKind.Changes).Add(new NoteEntry("B", "d", 2, "all", "change", "t"));

        NoteRepository.Save(book, directory.Path);

        NoteBook reloaded = new();
        NoteRepository.Load(reloaded, directory.Path);

        Assert.Equal("idea", reloaded.Board(NoteKind.Idea).Notes[0].Subject);
        Assert.Equal("change", reloaded.Board(NoteKind.Changes).Notes[0].Subject);
        Assert.Equal(0, reloaded.Board(NoteKind.News).Count);
    }

    [Fact]
    public void AppendReport_AddsALineWithoutTouchingTheBoards()
    {
        using BoardDirectory directory = new();

        NoteRepository.AppendReport(directory.Path, "bugs", "Actor", "a bug");
        NoteRepository.AppendReport(directory.Path, "bugs", "Actor", "another bug");

        string[] lines = File.ReadAllLines(Path.Combine(directory.Path, "bugs.txt"));

        Assert.Equal(2, lines.Length);
        Assert.Contains("[Actor] a bug", lines[0], StringComparison.Ordinal);
        Assert.Contains("[Actor] another bug", lines[1], StringComparison.Ordinal);
    }

    private sealed class BoardDirectory : IDisposable
    {
        public BoardDirectory()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "rotmud-boards-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
                // A leftover temp directory is not worth failing a test over.
            }
        }
    }
}
