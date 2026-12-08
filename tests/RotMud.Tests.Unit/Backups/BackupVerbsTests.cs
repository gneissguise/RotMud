using RotMud.Server.Backups;

namespace RotMud.Tests.Unit;

/// <summary>
/// The command line the backup verbs accept: the documented flags, the defaults an operator relies on,
/// and every malformed form that has to be refused before a file is touched.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class BackupVerbsTests
{
    [Fact]
    public void AnOrdinaryCommandLineIsLeftAlone()
    {
        string[] args = ["--urls", "http://localhost:5000"];
        BackupRequest request = BackupVerbs.Parse(args, out string[] hostArguments);

        Assert.False(request.Handled);
        Assert.Same(args, hostArguments);
    }

    [Fact]
    public void TheSwitchAndItsOptionsAreRemovedFromTheHostArguments()
    {
        BackupRequest request = BackupVerbs.Parse(
            ["--urls", "http://localhost:1", "--backup", "--out", "/tmp/now.db", "--keep", "3"],
            out string[] hostArguments);

        Assert.True(request.Handled);
        Assert.Equal(["--urls", "http://localhost:1"], hostArguments);
        Assert.Equal(BackupVerb.Backup, request.Command!.Verb);
        Assert.Equal("/tmp/now.db", request.Command.Destination);
        Assert.Equal(3, request.Command.Keep);
        Assert.Null(request.Command.Source);
    }

    [Fact]
    public void RestoreTakesItsPathAsARequiredValue()
    {
        BackupRequest request = BackupVerbs.Parse(["--restore", "/var/backups/rotmud-20261208.db"], out _);

        Assert.True(request.Handled);
        Assert.Equal(BackupVerb.Restore, request.Command!.Verb);
        Assert.Equal("/var/backups/rotmud-20261208.db", request.Command.Source);
        Assert.False(request.Command.Force);
    }

    [Fact]
    public void RestoreCanBeForcedPastTheOpenDatabaseCheck()
    {
        BackupRequest request = BackupVerbs.Parse(["--restore", "backup.db", "--force"], out _);

        Assert.True(request.Command!.Force);
    }

    [Fact]
    public void TheRetentionFlagsOverrideTheConfiguration()
    {
        BackupRequest request = BackupVerbs.Parse(
            ["--prune-backups", "--retain", "age", "--days", "7"],
            out _);

        Assert.Equal(BackupVerb.Prune, request.Command!.Verb);
        Assert.Equal(BackupRetention.Age, request.Command.Retention);
        Assert.Equal(7, request.Command.Days);
    }

    [Fact]
    public void TheListVerbTakesNoArguments()
    {
        BackupRequest request = BackupVerbs.Parse(["--backups"], out _);

        Assert.Equal(BackupVerb.List, request.Command!.Verb);
        Assert.Null(request.Error);
    }

    [Theory]
    [InlineData("--restore")]
    [InlineData("--restore", "one.db", "two.db")]
    [InlineData("--backup", "--out")]
    [InlineData("--backup", "--keep", "none")]
    [InlineData("--backup", "--keep", "0")]
    [InlineData("--backup", "--days", "-3")]
    [InlineData("--backup", "--retain", "forever")]
    [InlineData("--backup", "--force")]
    [InlineData("--backups", "--out", "x.db")]
    [InlineData("--backups", "extra.db")]
    [InlineData("--backup", "--nonsense")]
    public void AMalformedCommandLineIsRefusedWithUsage(params string[] arguments)
    {
        BackupRequest request = BackupVerbs.Parse(arguments, out _);

        Assert.NotNull(request.Error);
        Assert.Null(request.Command);
        Assert.True(request.Handled);
    }

    [Fact]
    public void RunningAUsageErrorPrintsItAndFails()
    {
        BackupRequest request = BackupVerbs.Parse(["--restore"], out _);
        StringWriter output = new();
        StringWriter error = new();

        int code = BackupVerbs.Run(request, "rotmud.db", new BackupOptions(), ".", output, error);

        Assert.Equal(1, code);
        Assert.Contains("--restore needs exactly one backup path", error.ToString(), StringComparison.Ordinal);
    }
}
