// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Core.Domain;

namespace RotMud.Scripting.MobProg;

/// <summary>One program an area carries that could not be compiled, and why.</summary>
/// <param name="Vnum">The program's vnum, as the area file names it.</param>
/// <param name="Message">What stopped it.</param>
public readonly record struct MobProgFailure(int Vnum, string Message)
{
    /// <summary>The failure as one line, for a log.</summary>
    public override string ToString() => $"program {Vnum}: {Message}";
}

/// <summary>
/// One area's compiled programs: what 5.8 invokes when a trigger fires, and what a reload throws
/// away.
/// </summary>
/// <remarks>
/// <para>
/// Each record is parsed, compiled, and loaded on its own. That costs a compilation per program
/// instead of one per area, and buys the rule the design document asks for: a program that cannot
/// be built is recorded in <see cref="Failures"/> and the rest of the area still runs, which a
/// single shared image could not promise, because one failing tree fails the whole emit.
/// </para>
/// <para>
/// Nothing is invoked until a trigger asks. The set holds the bound delegates, the invocation is a
/// dictionary lookup, and the area's worlds and characters arrive in the
/// <see cref="ProgContext"/> the caller passes.
/// </para>
/// <para>
/// Bind and dispose happen on whatever thread loads or reloads an area. <see cref="Invoke"/> runs
/// on the pulse thread. Nothing here locks, because nothing binds while the loop is running.
/// </para>
/// </remarks>
public sealed class MobProgSet : IDisposable
{
    private readonly List<MobProgAssembly> _images = [];
    private readonly Dictionary<int, Action<ProgContext>> _programs = [];
    private readonly List<MobProgFailure> _failures = [];
    private bool _disposed;

    private MobProgSet()
    {
    }

    /// <summary>How many programs the set can run.</summary>
    public int Count => _programs.Count;

    /// <summary>The programs that could not be built, in the order the area lists them.</summary>
    public IReadOnlyList<MobProgFailure> Failures => _failures;

    /// <summary>
    /// Compiles every record an area carries, keeping the ones that build.
    /// </summary>
    /// <param name="areaName">The area's name, which names the images for a diagnostic.</param>
    /// <param name="records">The <c>#MOBPROGS</c> records, as the loader read them.</param>
    public static MobProgSet Compile(string areaName, IReadOnlyList<MobProgData> records)
    {
        ArgumentNullException.ThrowIfNull(areaName);
        ArgumentNullException.ThrowIfNull(records);

        MobProgSet set = new();

        foreach (MobProgData record in records)
        {
            MobProgParseResult parsed = MobProgParser.Parse(record.Source);
            if (!parsed.Success)
            {
                set._failures.Add(new MobProgFailure(record.Vnum, Describe(parsed.Diagnostics)));
                continue;
            }

            string image = ImageName(areaName, record.Vnum);
            MobProgCompileResult compiled = MobProgCompiler.Compile(
                image,
                [new MobProgSource(record.Vnum, parsed.Program!)]);

            if (!compiled.Success)
            {
                set._failures.Add(new MobProgFailure(record.Vnum, Describe(compiled.Errors)));
                continue;
            }

            MobProgAssembly assembly = MobProgAssembly.Load(image, compiled.Image!);
            set._images.Add(assembly);
            set._programs[record.Vnum] = assembly.Bind(record.Vnum);
        }

        return set;
    }

    /// <summary>True when the set holds a program with this vnum.</summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    public bool Contains(int vnum) => _programs.ContainsKey(vnum);

    /// <summary>
    /// The delegate bound to one program, or null when the set holds none.
    /// </summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    /// <remarks>
    /// The runtime that runs a program needs this to answer <c>mob call</c>, which re-enters the
    /// engine by vnum. <see cref="Invoke"/> cannot serve that purpose, because the caller has no
    /// <see cref="ProgContext"/> of its own to hand a nested program.
    /// </remarks>
    public Action<ProgContext>? Find(int vnum) => _programs.GetValueOrDefault(vnum);

    /// <summary>
    /// Runs one program as the mobile the context describes.
    /// </summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    /// <param name="context">The invocation: the mobile, who it acts on, the room, the argument.</param>
    /// <returns>
    /// True when the program ran, false when the set holds no such program, which is what a
    /// binding to a program that failed to build looks like.
    /// </returns>
    public bool Invoke(int vnum, ProgContext context)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(context);

        if (!_programs.TryGetValue(vnum, out Action<ProgContext>? program))
        {
            return false;
        }

        program(context);
        return true;
    }

    /// <summary>Unloads every image the set holds. The set cannot run or compile after this.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _programs.Clear();

        foreach (MobProgAssembly image in _images)
        {
            image.Dispose();
        }

        _images.Clear();
    }

    /// <summary>An image name that carries the area and the program, and no character a name refuses.</summary>
    private static string ImageName(string areaName, int vnum)
    {
        StringBuilder name = new(MobProgCompiler.AssemblyNamePrefix);
        foreach (char character in areaName)
        {
            name.Append(char.IsAsciiLetterOrDigit(character) ? character : '_');
        }

        name.Append('.').Append(vnum.ToString(System.Globalization.CultureInfo.InvariantCulture));

        return name.ToString();
    }

    /// <summary>Folds several faults into the one line a failure carries.</summary>
    private static string Describe(IReadOnlyList<MobProgDiagnostic> diagnostics) =>
        string.Join("; ", diagnostics);

    private static string Describe(IReadOnlyList<MobProgCompileError> errors) => string.Join("; ", errors);
}
