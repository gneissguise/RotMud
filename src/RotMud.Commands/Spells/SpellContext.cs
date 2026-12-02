// Ported from RoT 1.4 (rot14-src/src/magic.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Spells;

/// <summary>
/// Everything a spell routine needs: the world, the output path, the generator, and the
/// fight engine for the spells that hurt.
/// </summary>
/// <remarks>
/// The source passes <c>(sn, level, ch, vo, target)</c> to a function pointer and lets it
/// call <c>send_to_char</c>, <c>act</c>, <c>damage_old</c>, and <c>affect_to_char</c> from
/// wherever it stands. The port gathers the ambient state once, in a struct small enough to
/// pass by <see langword="in"/>.
/// </remarks>
public readonly struct SpellContext
{
    /// <summary>Creates the ambient state for one cast.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <param name="fight">Fight engine, used by the spells that deal damage.</param>
    /// <param name="argument">Everything the player typed after the spell's name.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public SpellContext(MudWorld world, ICommandSink sink, Random random, Fight fight, string argument = "")
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(fight);

        World = world;
        Sink = sink;
        Random = random;
        Fight = fight;
        Argument = argument ?? "";
    }

    /// <summary>Live world.</summary>
    public MudWorld World { get; }

    /// <summary>Text sink.</summary>
    public ICommandSink Sink { get; }

    /// <summary>Gameplay generator.</summary>
    public Random Random { get; }

    /// <summary>Fight engine for the spells that deal damage.</summary>
    public Fight Fight { get; }

    /// <summary>
    /// Everything the player typed after the spell's name, the source's <c>target_name</c>.
    /// </summary>
    /// <remarks>
    /// A spell whose target kind is <c>TAR_IGNORE</c> never receives a resolved victim, so the
    /// name of what it should look for arrives here instead: <c>summon</c> and <c>portal</c>
    /// read a character name, and <c>locate object</c> reads an object keyword.
    /// </remarks>
    public string Argument { get; }

    /// <summary>Builds a command context for one character, so <c>act</c> and sends work.</summary>
    /// <param name="character">Character the messages are anchored on.</param>
    /// <returns>A context with the same world, sink, and generator.</returns>
    public CommandContext For(Character character) => new(character, World, Sink, Random);
}
