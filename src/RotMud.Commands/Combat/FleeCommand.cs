// Ported from RoT 1.4 (ROT1_4Src/src/fight.c and ROT1_4Src/src/act_info.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_flee</c> command wrapper from <c>fight.c:4619</c>.
/// </summary>
/// <remarks>
/// The escape itself lives in <see cref="Fight.Flee"/>, because <c>damage</c> calls it when
/// a character's wimpy threshold trips and the behaviour has to be identical either way.
/// </remarks>
public static class FleeCommand
{
    /// <summary>Runs <c>flee</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_flee</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Fight fight = new(context.World, context.Sink, context.Generator);
        fight.Flee(context.Character);
    }
}
