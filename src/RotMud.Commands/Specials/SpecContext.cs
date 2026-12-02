// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using SpellBook = RotMud.Commands.Spells.Spells;
using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Core.Domain;

namespace RotMud.Commands.Specials;

/// <summary>One special procedure, the shape of <c>SPEC_FUN</c>.</summary>
/// <param name="context">Ambient state, whose mobile is the character running the procedure.</param>
/// <returns>Whether the mobile is done for this pulse.</returns>
public delegate bool SpecProc(in SpecContext context);

/// <summary>
/// Everything a special procedure needs: the world, the mobile, the output path, the generator,
/// and the fight engine.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source hands a procedure one argument, the mobile, and lets it reach everything else
/// through globals: <c>act</c>, <c>send_to_char</c>, <c>multi_hit</c>, <c>damage_old</c>, the
/// skill table, and the character list. The port gathers the ambient state once, in a struct
/// small enough to pass by <see langword="in"/>, exactly as <see cref="SpellContext"/> does for
/// the spells.
/// </para>
/// </remarks>
public readonly struct SpecContext
{
    /// <summary>Creates the ambient state for one procedure call.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="mobile">Character running the procedure.</param>
    /// <param name="sink">Text sink.</param>
    /// <param name="random">Gameplay generator.</param>
    /// <param name="fight">Fight engine, for the procedures that bite or swing.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public SpecContext(MudWorld world, Character mobile, ICommandSink sink, Random random, Fight fight)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(mobile);
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(fight);

        World = world;
        Mobile = mobile;
        Sink = sink;
        Random = random;
        Fight = fight;
    }

    /// <summary>Live world.</summary>
    public MudWorld World { get; }

    /// <summary>Character running the procedure.</summary>
    public Character Mobile { get; }

    /// <summary>Live world's text sink.</summary>
    public ICommandSink Sink { get; }

    /// <summary>Gameplay generator.</summary>
    public Random Random { get; }

    /// <summary>Fight engine for the procedures that swing at somebody.</summary>
    public Fight Fight { get; }

    /// <summary>Command context anchored on the mobile, so <c>act</c> and sends work.</summary>
    public CommandContext Commands => new(Mobile, World, Sink, Random);

    /// <summary>Spell state with the mobile as the caster, for the routines that cast.</summary>
    public SpellContext Spells => new(World, Sink, Random, Fight);

    /// <summary>
    /// Runs one spell routine at the mobile's own level, the source's
    /// <c>(*skill_table[sn].spell_fun)(sn, ch-&gt;level, ch, victim, TARGET_CHAR)</c>.
    /// </summary>
    /// <param name="spell">Skill slot to cast.</param>
    /// <param name="victim">Target, or null for the spells that take none.</param>
    public void Cast(int spell, Character? victim)
    {
        if (SpellBook.Find(spell) is SpellRoutine routine)
        {
            routine(Spells, spell, Mobile.Level, Mobile, victim, null);
        }
    }
}
