// Ported from RoT 1.4 (ROT1_4Src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Reflection;
using System.Runtime.Loader;
using RotMud.Core.Domain;

namespace RotMud.Scripting.MobProg;

/// <summary>
/// The collectible context a compiled MobProg image is loaded into, so an area reload can drop the
/// previous build instead of accumulating one assembly per edit.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Load"/> resolves nothing. Every assembly the generated code names, which is
/// <c>RotMud.Core</c>, this assembly, and the core library, is already loaded in the default
/// context, and the runtime falls back to it when this method answers null. That fallback is the
/// whole point: a second copy of <c>ProgContext</c> loaded from this context would be a different
/// type from the one the host passes in, and the generated method could not be called at all.
/// </para>
/// <para>
/// Only the generated image itself lives here, which is the part worth unloading.
/// </para>
/// </remarks>
public sealed class MobProgAssemblyLoadContext(string name) : AssemblyLoadContext(name, isCollectible: true)
{
    /// <summary>
    /// Answers null for every reference, which hands resolution to the default context. The
    /// generated image is the only assembly that must come from here.
    /// </summary>
    /// <param name="assemblyName">The reference the generated code names.</param>
    protected override Assembly? Load(AssemblyName assemblyName) => null;
}

/// <summary>
/// One loaded MobProg image and the delegates bound out of it. Unload it when the area it belongs
/// to is reloaded.
/// </summary>
/// <remarks>
/// <para>
/// The bound delegates are cached, because a trigger fires far more often than an area reloads and
/// reflection on every fire would be wasted. Unloading clears them before the context goes, which
/// is not optional: a delegate keeps its method's assembly alive, so a context that still has one
/// bound can never be collected.
/// </para>
/// <para>
/// Load and bind happen on the thread that loads an area. Invocation happens on the pulse thread.
/// The cache is not locked, because nothing binds while the loop is running.
/// </para>
/// </remarks>
public sealed class MobProgAssembly : IDisposable
{
    private readonly MobProgAssemblyLoadContext _context;
    private readonly Assembly _assembly;
    private readonly Dictionary<int, Action<ProgContext>> _programs = [];
    private bool _unloaded;

    private MobProgAssembly(MobProgAssemblyLoadContext context, Assembly assembly)
    {
        _context = context;
        _assembly = assembly;
    }

    /// <summary>The context the image lives in, which is what a test observes to prove collection.</summary>
    public AssemblyLoadContext LoadContext => _context;

    /// <summary>
    /// The loaded image. Nothing inside the port needs it, but it is the object whose collection
    /// proves an unload worked: a context object alone is ordinary garbage.
    /// </summary>
    public Assembly Assembly => _assembly;

    /// <summary>Loads an emitted image into a fresh collectible context.</summary>
    /// <param name="name">The context name, for a diagnostic. It does not have to match the image.</param>
    /// <param name="image">The bytes <see cref="MobProgCompiler"/> emitted.</param>
    public static MobProgAssembly Load(string name, byte[] image)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(image);

        MobProgAssemblyLoadContext context = new(name);
        using MemoryStream stream = new(image, writable: false);

        return new MobProgAssembly(context, context.LoadFromStream(stream));
    }

    /// <summary>
    /// Binds one program's entry point, or hands back the one already bound.
    /// </summary>
    /// <param name="vnum">The program's vnum.</param>
    /// <exception cref="ObjectDisposedException">The image has been unloaded.</exception>
    /// <exception cref="InvalidOperationException">The image holds no such program.</exception>
    public Action<ProgContext> Bind(int vnum)
    {
        ObjectDisposedException.ThrowIf(_unloaded, this);

        if (!_programs.TryGetValue(vnum, out Action<ProgContext>? program))
        {
            program = MobProgCompiler.Bind(_assembly, vnum);
            _programs.Add(vnum, program);
        }

        return program;
    }

    /// <summary>
    /// Drops every bound delegate and unloads the context. Collection is not immediate: the runtime
    /// finishes it once the last reference to the image is gone, which is why the caller must also
    /// stop holding this object.
    /// </summary>
    public void Unload()
    {
        if (_unloaded)
        {
            return;
        }

        _programs.Clear();
        _unloaded = true;
        _context.Unload();
    }

    /// <summary>Unloads, so a <c>using</c> block cannot leak an image.</summary>
    public void Dispose() => Unload();
}
