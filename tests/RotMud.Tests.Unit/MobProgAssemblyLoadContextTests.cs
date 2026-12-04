using System.Runtime.CompilerServices;
using RotMud.Core.Domain;
using RotMud.MobProg;
using RotMud.Scripting.MobProg;

namespace RotMud.Tests.Unit;

/// <summary>
/// Behavioral tests for <see cref="MobProgAssemblyLoadContext"/> and <see cref="MobProgAssembly"/>:
/// a compiled image loads into a context of its own, runs against the host's types, and is
/// collected once the area that owns it is reloaded.
/// </summary>
[Trait("Suite", "Unit")]
[Trait("Speed", "Slow")]
public class MobProgAssemblyLoadContextTests
{
    private static int _images;

    [Fact]
    public void AProgramLoadedIntoTheContextRunsAgainstTheHostsTypes()
    {
        using MobProgAssembly programs = Load(1001, "say hello");
        RecordingRuntime runtime = new();

        programs.Bind(1001)(Context(runtime));

        Assert.Equal(["say hello"], runtime.Commands);
    }

    [Fact]
    public void TheContextIsCollectible()
    {
        using MobProgAssembly programs = Load(1001, "say hello");

        Assert.True(programs.LoadContext.IsCollectible);
    }

    [Fact]
    public void AnUnloadedImageIsCollected()
    {
        WeakReference image = LoadRunAndUnload();

        for (int attempt = 0; attempt < 10 && image.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(image.IsAlive, "the image outlived its unload");
    }

    [Fact]
    public void ABoundDelegateKeepsItsImageAlive()
    {
        // The control for the probe below. A delegate holds its method's assembly, so an image with
        // a live binding cannot be collected. Without this the unload probe would pass whether or
        // not the unload did anything. The context object itself is no use as a probe: it is
        // ordinary garbage and is collected with or without an unload.
        (Action<ProgContext> program, WeakReference image) = LoadAndBind();

        for (int attempt = 0; attempt < 10 && !image.IsAlive; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.True(image.IsAlive, "the image of a still-bound program was collected");
        GC.KeepAlive(program);
    }

    [Fact]
    public void BindingAnUnloadedImageThrows()
    {
        MobProgAssembly programs = Load(1001, "say hello");
        programs.Unload();

        Assert.Throws<ObjectDisposedException>(() => programs.Bind(1001));
    }

    [Fact]
    public void UnloadingTwiceIsHarmless()
    {
        MobProgAssembly programs = Load(1001, "say hello");

        programs.Unload();
        programs.Unload();
        programs.Dispose();

        Assert.Throws<ObjectDisposedException>(() => programs.Bind(1001));
    }

    [Fact]
    public void TheSameProgramIsBoundOnce()
    {
        using MobProgAssembly programs = Load(1001, "say hello");

        Assert.Same(programs.Bind(1001), programs.Bind(1001));
    }

    [Fact]
    public void TwoImagesOfOneProgramDoNotShareState()
    {
        MobProgAssembly first = Load(1001, "say first");
        using MobProgAssembly second = Load(1001, "say second");

        first.Unload();

        RecordingRuntime runtime = new();
        second.Bind(1001)(Context(runtime));

        Assert.Equal(["say second"], runtime.Commands);
    }

    [Fact]
    public void BindingAProgramTheImageDoesNotHoldThrows()
    {
        using MobProgAssembly programs = Load(1001, "say hello");

        Assert.Throws<InvalidOperationException>(() => programs.Bind(2002));
    }

    /// <summary>Loads, runs, and unloads one image, and hands back the only thing worth observing.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference LoadRunAndUnload()
    {
        MobProgAssembly programs = Load(1001, "say hello");

        programs.Bind(1001)(Context(new RecordingRuntime()));
        programs.Unload();

        return new WeakReference(programs.Assembly);
    }

    /// <summary>Loads and binds an image, and keeps the binding rather than unloading it.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Action<ProgContext> Program, WeakReference Image) LoadAndBind()
    {
        MobProgAssembly programs = Load(1001, "say hello");
        Action<ProgContext> program = programs.Bind(1001);

        return (program, new WeakReference(programs.Assembly));
    }

    private static MobProgAssembly Load(int vnum, string source)
    {
        MobProgCompileResult result = MobProgCompiler.Compile(
            NextImageName(),
            [new MobProgSource(vnum, Parsed(source))]);

        Assert.True(result.Success, "the program did not compile: " + string.Join("; ", result.Errors));

        return MobProgAssembly.Load(NextImageName(), result.Image!);
    }

    private static MobProgProgram Parsed(string source)
    {
        MobProgParseResult parsed = MobProgParser.Parse(source);

        Assert.True(parsed.Success, "the program was rejected: " + string.Join("; ", parsed.Diagnostics));

        return parsed.Program!;
    }

    private static ProgContext Context(RecordingRuntime runtime) =>
        new() { Character = new Character(1, "guard"), Runtime = runtime };

    private static string NextImageName()
    {
        int next = Interlocked.Increment(ref _images);

        return MobProgCompiler.AssemblyNamePrefix + "Context" + next.ToString(
            System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A runtime that records what the program asks of it.</summary>
    private sealed class RecordingRuntime : IProgRuntime
    {
        public List<string> Commands { get; } = [];

        public bool Test(
            in ProgContext context,
            int check,
            int actor,
            string operand,
            int comparison,
            int value) => true;

        public void Command(in ProgContext context, string line) => Commands.Add(line);

        public void MobCommand(in ProgContext context, string line) => Commands.Add(line);
    }
}
