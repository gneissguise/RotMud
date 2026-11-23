using RotMud.Server.Configuration;

namespace RotMud.Tests.Integration;

/// <summary>
/// The <c>.env</c> reader: what a line may look like, what wins when a variable is already set, and
/// what a bad line is allowed to say.
/// </summary>
/// <remarks>
/// The reader writes to the process environment, which is the point of it, so every case uses names
/// of its own and clears them in a scope that survives a failed assertion.
/// </remarks>
[Collection("Sqlite")]
[Trait("Suite", "Integration")]
[Trait("Speed", "Fast")]
public class DotEnvTests
{
    [Fact]
    public void APairIsReadIntoTheEnvironment()
    {
        using TempDirectory directory = new();
        using Variable alpha = new("alpha");

        directory.Write(".env", "ROTMUD_DOTENV_ALPHA=one\n");

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(1, result.Applied);
        Assert.Empty(result.Warnings);
        Assert.Equal("one", alpha.Value);
    }

    [Fact]
    public void CommentsBlanksExportAndQuotesAreAllUnderstood()
    {
        using TempDirectory directory = new();
        using Variable beta = new("beta");
        using Variable gamma = new("gamma");
        using Variable delta = new("delta");

        directory.Write(
            ".env",
            """
            # a comment, and the blank line follows

            export ROTMUD_DOTENV_BETA="two words"
            ROTMUD_DOTENV_GAMMA='three'
            ROTMUD_DOTENV_DELTA=four # not a comment, because only whole lines are
            """);

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(3, result.Applied);
        Assert.Empty(result.Warnings);
        Assert.Equal("two words", beta.Value);
        Assert.Equal("three", gamma.Value);

        // Only whole lines beginning with # are comments, so a trailing one is part of the value.
        // That is the shell's rule too, and guessing otherwise would eat a character of a password.
        Assert.Equal("four # not a comment, because only whole lines are", delta.Value);
    }

    [Fact]
    public void AnAbsentFileChangesNothing()
    {
        using TempDirectory directory = new();

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(0, result.Applied);
        Assert.Empty(result.Warnings);
    }

    [Fact]
    public void AMalformedLineIsReportedByNumberAndNeverByValue()
    {
        using TempDirectory directory = new();
        using Variable secret = new("secret");

        directory.Write(".env", "ROTMUD_DOTENV_SECRET=keepmequiet\nthis line has no pair\n=alsokeepmequiet\n");

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(1, result.Applied);
        Assert.Equal(2, result.Warnings.Count);
        Assert.Contains("line 2", result.Warnings[0], StringComparison.Ordinal);
        Assert.Contains("line 3", result.Warnings[1], StringComparison.Ordinal);

        foreach (string warning in result.Warnings)
        {
            Assert.DoesNotContain("keepmequiet", warning, StringComparison.Ordinal);
        }

        Assert.Equal("keepmequiet", secret.Value);
    }

    [Fact]
    public void AVariableTheEnvironmentAlreadyDefinesWins()
    {
        using TempDirectory directory = new();
        using Variable epsilon = new("epsilon", "real");

        directory.Write(".env", "ROTMUD_DOTENV_EPSILON=file\n");

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(0, result.Applied);
        Assert.Equal("real", epsilon.Value);
    }

    [Fact]
    public void AnEmptyValueIsStillAPair()
    {
        // .env.example commits ADMIN_PASS= with nothing after it, and a reader that skipped that line
        // would make the documented shape look malformed.
        using TempDirectory directory = new();
        using Variable zeta = new("zeta");

        directory.Write(".env", "ROTMUD_DOTENV_ZETA=\n");

        DotEnvResult result = DotEnv.Load(directory.Path);

        Assert.Equal(1, result.Applied);
        Assert.Empty(result.Warnings);
        Assert.Equal("", zeta.Value);
    }

    /// <summary>A scratch directory holding one <c>.env</c>, removed on dispose.</summary>
    private sealed class TempDirectory : IDisposable
    {
        public TempDirectory()
        {
            Path = Directory.CreateTempSubdirectory("rotmud-dotenv-").FullName;
        }

        public string Path { get; }

        public void Write(string name, string content) =>
            File.WriteAllText(System.IO.Path.Combine(Path, name), content);

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    /// <summary>One process variable with a unique name, cleared on dispose.</summary>
    private sealed class Variable : IDisposable
    {
        public Variable(string name, string? initial = null)
        {
            Name = $"ROTMUD_DOTENV_{name.ToUpperInvariant()}";

            Environment.SetEnvironmentVariable(Name, initial);
        }

        public string Name { get; }

        public string? Value => Environment.GetEnvironmentVariable(Name);

        public void Dispose() => Environment.SetEnvironmentVariable(Name, null);
    }
}
