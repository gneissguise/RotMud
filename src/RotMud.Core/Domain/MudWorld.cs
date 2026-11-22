namespace RotMud.Core.Domain;

/// <summary>
/// The live world: vnum indexes, entity lists, and the cross-thread action
/// queue. This is the port's replacement for the <c>db.c</c> globals and the
/// three 1024-bucket hash tables of ROT 1.4.
/// </summary>
/// <remarks>
/// <para>
/// Only the pulse thread mutates the world. The single exception is
/// <see cref="EnqueueAction"/>, which is safe from any thread: network readers,
/// the REPL listener, and background loaders post delegates there and the pulse
/// step drains them before doing anything else.
/// </para>
/// <para>
/// Iteration order is insertion order, not hash order, so runs stay
/// reproducible. Duplicate vnums are recorded in <see cref="Diagnostics"/> and
/// the first definition wins, which keeps a malformed corpus from aborting the
/// boot the way <c>bug()</c> plus <c>exit()</c> does in C.
/// </para>
/// <para>
/// The type is split into partials by responsibility: <c>WorldRegistry</c> holds the content
/// lists, <c>WorldIndexes</c> the vnum lookups and live counts, <c>WorldState</c> the ambient
/// clock and flags, <c>WorldActions</c> the cross-thread queue, and <c>WorldDiagnostics</c> the
/// tolerated problems and the fault sink. Every call site sees one type.
/// </para>
/// </remarks>
public sealed partial class MudWorld
{
    /// <summary>
    /// Maximum number of queued actions drained by a single
    /// <see cref="DrainActions"/> call. The remainder stays queued for the next
    /// pulse, so a runaway producer cannot freeze the tick.
    /// </summary>
    public const int ActionDrainLimit = 4096;

    /// <summary>
    /// Finds a compiled MobProg by vnum, or null when no area was compiled or the program does
    /// not exist.
    /// </summary>
    /// <remarks>
    /// A delegate rather than a dictionary because the compiled programs live in
    /// <c>RotMud.Scripting</c>, which Core may not reference: the host installs its per-area
    /// program sets here and the command layer's triggers call one vnum at a time. The same
    /// delegate is what a runtime hands to <c>mob call</c>.
    /// </remarks>
    public Func<int, Action<ProgContext>?>? Programs { get; set; }
}
