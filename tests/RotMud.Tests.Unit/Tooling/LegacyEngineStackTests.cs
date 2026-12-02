using System.Text.RegularExpressions;
using RotMud.Server.Configuration;

namespace RotMud.Tests.Unit.Tooling;

/// <summary>
/// The original ROT 1.4 engine runs from a container so a ported behavior can be compared with the
/// source that defines it. The compose file and the Dockerfile are configuration, so the faults
/// they can carry are configuration faults: a port published on every interface, a compiler mode
/// that rejects 1990s C, a shell or a crypt library the build assumes, and an empty data file the
/// boot cannot read.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Fast")]
public class LegacyEngineStackTests
{
    private static readonly string Root = ContentPaths.LocateRepositoryRoot(AppContext.BaseDirectory);

    private static readonly string Compose = Path.Combine(Root, "tools", "rot14-stack", "compose.yaml");

    private static readonly string Dockerfile = Path.Combine(Root, "tools", "rot14-stack", "Dockerfile");

    /// <summary>
    /// Every published port names its host address, and that address is loopback.
    /// </summary>
    /// <remarks>
    /// A compose port entry of <c>"4001:4001"</c> omits the address and binds <c>0.0.0.0</c>. The
    /// container is a comparison server for a developer's machine, not a public MUD, so the
    /// address is not optional here.
    /// </remarks>
    [Fact]
    public void EveryPublishedPortIsBoundToLoopback()
    {
        string[] published = PublishedPorts().ToArray();

        Assert.Equal(2, published.Length);

        foreach (string port in published)
        {
            Assert.StartsWith("127.0.0.1:", port, StringComparison.Ordinal);
        }

        Assert.Contains(published, port => port.EndsWith(":4001", StringComparison.Ordinal));
        Assert.Contains(published, port => port.EndsWith(":4080", StringComparison.Ordinal));
    }

    /// <summary>
    /// The old source is compiled in C17 mode rather than the compiler's default.
    /// </summary>
    /// <remarks>
    /// A C23 compiler reads <c>typedef unsigned char bool</c> in <c>merc.h</c> as a redefinition of
    /// a keyword and <c>int system();</c> as a conflicting prototype, and both become errors. The
    /// pass through <c>C_FLAGS</c> matters as well: the Makefile ignores a plain <c>CFLAGS</c>.
    /// </remarks>
    [Fact]
    public void TheOldSourceIsCompiledAsC17()
    {
        string dockerfile = File.ReadAllText(Dockerfile);

        Assert.Contains("C_FLAGS=\"", dockerfile, StringComparison.Ordinal);
        Assert.Contains("-std=gnu17", dockerfile, StringComparison.Ordinal);
    }

    /// <summary>
    /// The image installs the shell the startup script names and the crypt library the link needs.
    /// </summary>
    /// <remarks>
    /// <c>area/startup</c> begins with <c>#!/bin/csh</c>, and the Makefile links every object with
    /// <c>-lcrypt</c> for <c>crypt()</c> in the login flow. Debian's slim base has neither.
    /// </remarks>
    [Fact]
    public void TheImageInstallsTheShellAndCryptoTheSourceNeeds()
    {
        Match install = Regex.Match(File.ReadAllText(Dockerfile), @"apt-get install[^\n]*");

        Assert.True(install.Success, "The Dockerfile no longer installs packages in one apt-get line.");
        Assert.Contains("csh", install.Value, StringComparison.Ordinal);
        Assert.Contains("libcrypt-dev", install.Value, StringComparison.Ordinal);
    }

    /// <summary>
    /// The zero-byte checked-in wizlist is removed before the engine boots.
    /// </summary>
    /// <remarks>
    /// <c>load_wizlist()</c> does not test for an empty file: <c>fread_word()</c> reaches EOF,
    /// fills its buffer with the EOF value, and calls <c>bug()</c> then <c>exit(1)</c>. The
    /// tracked <c>area/wizlist.txt</c> is zero bytes, so a copy that keeps it never finishes the
    /// boot.
    /// </remarks>
    [Fact]
    public void TheEmptyCheckedInWizlistIsRemovedBeforeTheBoot()
    {
        string dockerfile = File.ReadAllText(Dockerfile);

        Assert.Contains("rm -f /opt/rot14/area/wizlist.txt", dockerfile, StringComparison.Ordinal);
    }

    /// <summary>
    /// The engine runs as an unprivileged user that owns the tree it writes to.
    /// </summary>
    /// <remarks>
    /// The engine writes player files, logs, the who file, and the area's note and bug files.
    /// Running it as root would make those files root-owned on a mounted volume and would give a
    /// 1990s C server unnecessary privilege.
    /// </remarks>
    [Fact]
    public void TheEngineRunsAsANonRootUser()
    {
        string dockerfile = File.ReadAllText(Dockerfile);

        Assert.Contains("USER rot", dockerfile, StringComparison.Ordinal);
        Assert.Contains("chown -R rot:rot /opt/rot14", dockerfile, StringComparison.Ordinal);
    }

    /// <summary>The published port mappings under every <c>ports:</c> key in the compose file.</summary>
    private static IEnumerable<string> PublishedPorts()
    {
        bool inPorts = false;

        foreach (string line in File.ReadLines(Compose))
        {
            string trimmed = line.Trim();

            if (trimmed == "ports:")
            {
                inPorts = true;
                continue;
            }

            if (!inPorts)
            {
                continue;
            }

            if (trimmed.StartsWith('#'))
            {
                continue;
            }

            if (!trimmed.StartsWith('-'))
            {
                inPorts = false;
                continue;
            }

            yield return trimmed[1..].Trim().Trim('"');
        }
    }
}
