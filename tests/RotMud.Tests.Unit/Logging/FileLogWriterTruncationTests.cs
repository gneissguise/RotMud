using RotMud.Server.Logging;
using RotMud.TestKit;

namespace RotMud.Tests.Unit;

/// <summary>
/// The append writer recovers when logrotate's <c>copytruncate</c> zeroes the file under it.
/// </summary>
/// <remarks>
/// The handle keeps its offset after an external truncation, so a plain append would write past the
/// new end and leave a NUL hole. The guard is pinned here because the rotation that triggers it runs
/// once a day and a live check cannot wait for it.
/// </remarks>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class FileLogWriterTruncationTests
{
    [Fact]
    public void AWriterReturnsToTheStartAfterTheFileIsTruncated()
    {
        using TempDirectory directory = new();
        string path = Path.Combine(directory.Path, "rotmud.log");

        // A file that already holds a line, which is the state the live log is in when the first
        // rotation reaches it. An append-mode stream would refuse the reset on this file.
        File.WriteAllText(path, "first line\n");

        using FileStream stream = FileLogWriter.OpenLogFile(path);
        stream.Write("second line\n"u8);
        stream.Flush();
        Assert.True(stream.Position > 0);

        using (FileStream truncation = new(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            truncation.SetLength(0);
        }

        FileLogWriter.ResetIfTruncated(stream);
        Assert.Equal(0, stream.Position);

        stream.Write("second line\n"u8);
        stream.Flush();

        Assert.Equal("second line\n", File.ReadAllText(path));
    }
}
