// Ported from RoT 1.4 (rot14-src/src/mob_prog.c, program_flow).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Core.Domain;

namespace RotMud.MobProg;

/// <summary>One program an area carries that could not be parsed, and why.</summary>
/// <param name="Vnum">The program's vnum, as the area file names it.</param>
/// <param name="Message">What stopped it.</param>
public readonly record struct MobProgFailure(int Vnum, string Message)
{
    /// <summary>The failure as one line, for a log.</summary>
    public override string ToString() => $"program {Vnum}: {Message}";
}

/// <summary>
/// One area's runnable MobProgs.
/// </summary>
/// <remarks>
/// <para>
/// This is the AOT-safe half of the old scripting set: the source is parsed once and each
/// program becomes a delegate over the parsed tree, so nothing is compiled or loaded at runtime.
/// A parse failure is recorded and the rest of the area still runs, matching the old set's
/// per-record isolation.
/// </para>
/// <para>
/// Bind and dispose happen on whatever thread loads or reloads an area. <see cref="Invoke"/> runs
/// on the pulse thread. Nothing here locks, because nothing binds while the loop is running.
/// </para>
/// </remarks>
public sealed class MobProgSet : IDisposable
{
    private readonly Dictionary<int, Action<ProgContext>> _programs = [];
    private readonly List<MobProgFailure> _failures = [];
    private bool _disposed;

    private MobProgSet()
    {
    }

    /// <summary>How many programs the set can run.</summary>
    public int Count => _programs.Count;

    /// <summary>The programs that could not be parsed, in the order the area lists them.</summary>
    public IReadOnlyList<MobProgFailure> Failures => _failures;

    /// <summary>Parses every record an area carries, keeping the ones that build.</summary>
    /// <param name="areaName">The area's name, used in a failure message.</param>
    /// <param name="records">The <c>#MOBPROGS</c> records, as the loader read them.</param>
    /// <returns>The set, which the caller disposes when the area is dropped.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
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

            MobProgProgram program = parsed.Program!;
            set._programs[record.Vnum] = context => MobProgInterpreter.Run(program, context);
        }

        return set;
    }

    /// <summary>True when the set holds a program with this vnum.</summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    public bool Contains(int vnum) => _programs.ContainsKey(vnum);

    /// <summary>The delegate bound to one program, or null when the set holds none.</summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    public Action<ProgContext>? Find(int vnum) => _programs.GetValueOrDefault(vnum);

    /// <summary>Runs one program as the mobile the context describes.</summary>
    /// <param name="vnum">The program vnum a binding names.</param>
    /// <param name="context">The invocation: the mobile, who it acts on, the room, the argument.</param>
    /// <returns>True when the program ran, false when the set holds no such program.</returns>
    /// <exception cref="ObjectDisposedException">The set has been disposed.</exception>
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

    /// <summary>Drops every program. The set cannot run after this.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _programs.Clear();
    }

    private static string Describe(IReadOnlyList<MobProgDiagnostic> diagnostics) =>
        string.Join("; ", diagnostics);
}
