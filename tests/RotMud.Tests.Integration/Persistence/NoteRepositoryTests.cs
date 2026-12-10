using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using RotMud.Core.Domain.Notes;
using RotMud.Server.Persistence;

namespace RotMud.Tests.Integration;

/// <summary>
/// The note boards, which are rows in the <c>notes</c> table, and the one-time legacy import.
/// </summary>
/// <remarks>
/// The table replaces one text file per board, so a round trip is still the thing that keeps the
/// writer and the reader honest, and the legacy import is checked for the rule that matters: it
/// runs once, when the table is empty, and never again.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class NoteRepositoryTests
{
    private static readonly string[] ExpectedSubjects = ["first", "second"];

    [Fact]
    public void Save_ThenLoad_KeepsEveryField()
    {
        using TempDatabase database = new();
        NoteBook book = new();

        book.Board(NoteKind.Note).Add(new NoteEntry(
            "Scribe",
            "Mon Oct 27 12:00:00 2026",
            1_700_000_000,
            "all immortal",
            "A subject",
            "line one\n\rline two\n\r"));

        NoteRepository.Save(book, database.Database);

        NoteBook reloaded = new();
        int loaded = NoteRepository.Load(reloaded, database.Database);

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
    public void Save_KeepsBoardsApartAndInOrder()
    {
        using TempDatabase database = new();
        NoteBook book = new();

        book.Board(NoteKind.Note).Add(new NoteEntry("A", "d", 1, "all", "first", "t"));
        book.Board(NoteKind.Note).Add(new NoteEntry("B", "d", 2, "all", "second", "t"));
        book.Board(NoteKind.Idea).Add(new NoteEntry("C", "d", 3, "all", "idea", "t"));
        book.Board(NoteKind.Changes).Add(new NoteEntry("D", "d", 4, "all", "change", "t"));

        NoteRepository.Save(book, database.Database);

        NoteBook reloaded = new();
        NoteRepository.Load(reloaded, database.Database);

        Assert.Equal(
            ExpectedSubjects,
            reloaded.Board(NoteKind.Note).Notes.Select(note => note.Subject));
        Assert.Equal("idea", reloaded.Board(NoteKind.Idea).Notes[0].Subject);
        Assert.Equal("change", reloaded.Board(NoteKind.Changes).Notes[0].Subject);
        Assert.Equal(0, reloaded.Board(NoteKind.News).Count);
    }

    [Fact]
    public void Save_AnEmptyBoard_RemovesItsRowsAndLeavesTheOthers()
    {
        using TempDatabase database = new();
        NoteBook book = new();

        book.Board(NoteKind.Note).Add(new NoteEntry("A", "d", 1, "all", "note", "t"));
        book.Board(NoteKind.News).Add(new NoteEntry("B", "d", 2, "all", "news", "t"));
        NoteRepository.Save(book, database.Database);

        Assert.Equal(2, NoteRepository.Count(database.Database));

        book.Board(NoteKind.Note).RemoveAt(0);
        NoteRepository.Save(book, database.Database);

        NoteBook reloaded = new();
        NoteRepository.Load(reloaded, database.Database);

        Assert.Equal(0, reloaded.Board(NoteKind.Note).Count);
        Assert.Equal("news", reloaded.Board(NoteKind.News).Notes[0].Subject);
    }

    [Fact]
    public void Load_AnEmptyDatabase_LoadsNothing()
    {
        using TempDatabase database = new();
        NoteBook book = new();

        Assert.Equal(0, NoteRepository.Load(book, database.Database));
    }

    [Fact]
    public void AppendReport_AddsARowForEachCall()
    {
        using TempDatabase database = new();

        NoteRepository.AppendReport(database.Database, "bugs", "Actor", "a bug");
        NoteRepository.AppendReport(database.Database, "bugz", "Actor", "another bug");

        using SqliteConnection connection = database.Database.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT channel, author, text FROM reports ORDER BY id;";

        using SqliteDataReader reader = command.ExecuteReader();

        Assert.True(reader.Read());
        Assert.Equal("bugs", reader.GetString(0));
        Assert.Equal("Actor", reader.GetString(1));
        Assert.Equal("a bug", reader.GetString(2));

        Assert.True(reader.Read());
        Assert.Equal("bugz", reader.GetString(0));
        Assert.Equal("another bug", reader.GetString(2));
    }

    [Fact]
    public void LegacyFiles_AreImportedOnceAndNeverAgain()
    {
        using TempDatabase database = new();
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, NoteKinds.FileNameOf(NoteKind.Note));

        File.WriteAllText(
            path,
            "Sender  Scribe~\nDate    d~\nStamp   7\nTo      all~\nSubject Welcome~\nText\nHello~\n");

        NoteBook first = new();

        Assert.Equal(
            1,
            LegacyImport.Boards(first, database.Database, directory.Path, NullLogger.Instance));

        // The file changes, but the table is no longer empty, so the next boot ignores it.
        File.WriteAllText(
            path,
            "Sender  Scribe~\nDate    d~\nStamp   8\nTo      all~\nSubject Edited~\nText\nChanged~\n");

        NoteBook second = new();

        Assert.Equal(
            0,
            LegacyImport.Boards(second, database.Database, directory.Path, NullLogger.Instance));
        Assert.Equal(0, second.Board(NoteKind.Note).Count);

        NoteBook reloaded = new();
        NoteRepository.Load(reloaded, database.Database);

        NoteEntry note = reloaded.Board(NoteKind.Note).Notes[0];

        Assert.Equal("Welcome", note.Subject);
        Assert.Equal("Hello", note.Text);
    }
}
