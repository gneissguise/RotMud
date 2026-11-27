using System.Globalization;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.TestKit;

namespace RotMud.Tests.Integration.Commands;

/// <summary>
/// Every row of the command table is typed into a booted world and has to come back as an answer
/// rather than as an exception.
/// </summary>
/// <remarks>
/// <para>
/// The table is the game's whole surface: 308 rows, each one a name a player can type. Resolution is
/// covered elsewhere (source order, abbreviations, and the level and tier gates), and so is the
/// existence of a handler for every row, but nothing ran the rows. That is a different question: a
/// handler that dereferences a null is invisible to a case that only checks the delegate is there,
/// and a player finds it first.
/// </para>
/// <para>
/// The sweep runs against the shipped corpus rather than a built fixture, because nearly every verb
/// wants something real to work on: a shop to buy in, a board to post on, a quest to answer, a room
/// with an exit. Each row gets a fresh character in the first room the boot registered, so one row
/// cannot leave state that changes the next, and the generator is scripted so a percentage roll is a
/// fact rather than a lottery.
/// </para>
/// <para>
/// Four passes, because a row can fail differently at each: an immortal with no argument, which is
/// the "what does this do" probe; a mortal with no argument, which is the level and tier gate; a
/// resting immortal, which is the position gate; and an immortal with a documented argument, which is
/// the happy path. A row that answers with nothing in the first pass has to be listed in
/// <see cref="Silent"/> with a reason, which is what stops this becoming a case that passes because
/// it asserted nothing.
/// </para>
/// </remarks>
[Collection(TestCollections.Sqlite)]
[Trait("Suite", "Integration")]
[Trait("Speed", "Slow")]
public sealed class CommandSweepTests(CorpusWorld corpus) : IClassFixture<CorpusWorld>
{
    /// <summary>
    /// The bare name of every row, which is what a player types when they are probing the game.
    /// </summary>
    public static TheoryData<string> Rows
    {
        get
        {
            TheoryData<string> rows = [];

            foreach (CommandDef entry in CommandTable.Entries)
            {
                rows.Add(entry.Name);
            }

            return rows;
        }
    }

    /// <summary>The documented-argument pass, one case per entry in <see cref="Arguments"/>.</summary>
    public static TheoryData<string> ArgumentRows
    {
        get
        {
            TheoryData<string> rows = [];

            foreach (string name in Arguments.Keys)
            {
                rows.Add(name);
            }

            return rows;
        }
    }

    /// <summary>
    /// The rows that answer with no text at all when typed alone, and why.
    /// </summary>
    /// <remarks>
    /// Kept short on purpose. An entry here is a promise that silence is the source's behaviour, not
    /// that the row is unimplemented, so each reason names the C function that returns without
    /// writing anything.
    /// </remarks>
    private static readonly Dictionary<string, string> Silent = new(StringComparer.Ordinal)
    {
        ["mob"] = "do_mob returns when no statement word follows, and refuses a trust below MAX_LEVEL before that",
        ["sign"] = "do_sign returns when no verb follows the word, the source's own if (!*argument) return",
    };

    /// <summary>
    /// One documented argument per row that has a happy path worth reaching without world content.
    /// </summary>
    /// <remarks>
    /// Only self-contained arguments appear here: the actor's own name, the vnum of the room it stands
    /// in (<c>{room}</c>), or a word the handler knows by itself. A row that needs a shop, a board, or
    /// a specific mobile is covered by the class that owns it rather than here, so a corpus change
    /// cannot fail this case for a reason that is not about the row.
    /// </remarks>
    private static readonly Dictionary<string, string> Arguments = new(StringComparer.Ordinal)
    {
        ["affects"] = "",
        ["at"] = "{room} look",
        ["cast"] = "'armor'",
        ["commands"] = "",
        ["consider"] = "Sweeper",
        ["equipment"] = "",
        ["exits"] = "",
        ["find"] = "Sweeper",
        ["gecho"] = "hello",
        ["goto"] = "{room}",
        ["help"] = "colours",
        ["inventory"] = "",
        ["look"] = "self",
        ["mob"] = "echo hello",
        ["practice"] = "",
        ["recall"] = "",
        ["say"] = "hello",
        ["sayto"] = "Sweeper hello",
        ["score"] = "",
        ["set"] = "char Sweeper level 50",
        ["skills"] = "",
        ["stat"] = "char Sweeper",
        ["tell"] = "Sweeper hello",
        ["time"] = "",
        ["vnum"] = "room {room}",
        ["weather"] = "",
        ["where"] = "Sweeper",
        ["who"] = "",
        ["wiznet"] = "hello",
        ["zecho"] = "hello",
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public void EveryRowAnswersWithoutThrowing(string name)
    {
        string output = Run(name, Levels.Immortal);

        if (output.Length == 0)
        {
            Assert.True(
                Silent.ContainsKey(name),
                $"The row '{name}' answered with nothing and is not in the silent table.");
        }
        else
        {
            Assert.False(
                Silent.ContainsKey(name),
                $"The row '{name}' is listed as silent but answered '{FirstLine(output)}'.");
        }
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void EveryRowSurvivesAMortalTypingIt(string name) => Run(name, level: 1);

    [Theory]
    [MemberData(nameof(Rows))]
    public void EveryRowSurvivesARestingCharacterTypingIt(string name)
    {
        Character actor = corpus.CreatePlayer(Levels.Immortal, "Sweeper");
        actor.Position = Positions.Resting;

        try
        {
            TestCommandRunner.Run(corpus.World, actor, name, new ScriptedRandom(0));
        }
        finally
        {
            Leave(actor);
        }
    }

    [Theory]
    [MemberData(nameof(ArgumentRows))]
    public void EveryDocumentedArgumentIsAnswered(string name)
    {
        string argument = Arguments[name].Replace("{room}", RoomVnum(), StringComparison.Ordinal);
        string line = argument.Length == 0 ? name : name + " " + argument;
        // Two things differ from the bare passes. The mob row is reachable only at MAX_LEVEL, because
        // do_mob refuses anything below it. And the room needs a witness, because a statement like
        // mob echo writes to the room rather than to the speaker, so an empty room would report
        // silence for a handler that worked.
        string output = Run(line, Levels.MaxLevel, witness: true);

        Assert.False(output.Length == 0, $"'{line}' answered with nothing.");
    }

    private string Run(string line, int level, bool witness = false)
    {
        Character actor = corpus.CreatePlayer(level, "Sweeper");
        Character? watcher = witness ? corpus.CreatePlayer(level, "Witness") : null;

        try
        {
            return TestCommandRunner.Run(corpus.World, actor, line, new ScriptedRandom(0));
        }
        finally
        {
            if (watcher is not null)
            {
                Leave(watcher);
            }

            Leave(actor);
        }
    }

    private string RoomVnum() => corpus.FirstRoom().Vnum.ToString(CultureInfo.InvariantCulture);

    /// <summary>Takes the actor out of the room and the world, so a case leaves no trace.</summary>
    private void Leave(Character actor)
    {
        actor.LeaveRoom();
        corpus.World.RemoveCharacter(actor);
    }

    private static string FirstLine(string text)
    {
        int end = text.IndexOf('\n');
        string line = end < 0 ? text : text[..end];

        return line.Length > 60 ? line[..60] : line;
    }
}
