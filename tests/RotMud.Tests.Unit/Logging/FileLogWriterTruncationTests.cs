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

        using FileStream stream = new(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
        stream.Write("first line\n"u8);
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
