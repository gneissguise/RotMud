// Ported from RoT 1.4 (rot14-src/src/update.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Progression;

/// <summary>
/// The message half of <c>gain_exp</c> from <c>update.c:211</c>: the raise line and the gain
/// line, plus the save that follows a level.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Experience.Grant"/> cannot print, so it returns what happened and the caller
/// announces it. Every caller of the grant must pass the result here, which is the one thing
/// this class exists to make short enough to remember.
/// </para>
/// <para>
/// The raise line has no newline of its own, so the gain line follows it on the same line,
/// exactly as the source's two <c>send_to_char</c> calls do. The figures on the right of each
/// slash are the totals after that level, which is why the maxima are wound back by the whole
/// batch first and then replayed one level at a time: a character who crosses two thresholds at
/// once sees two correct lines rather than two copies of the final total.
/// </para>
/// <para>
/// The wiznet line to the immortals lands with each level, which is where <c>gain_exp</c> sends
/// it: the source increments the level, announces it on <c>WIZ_LEVELS</c>, and only then runs
/// <c>advance_level</c>. The clan armour rebuild that <c>advance_level_quiet</c> ends with is
/// <c>LevelUp.RefreshClanArmor</c>, in the domain, because it walks worn equipment rather than
/// print anything.
/// </para>
/// </remarks>
public static class LevelUps
{
    /// <summary>The line that opens every level, including its two trailing spaces.</summary>
    public const string Raised = "You raise a level!!  ";

    /// <summary>
    /// Announces every level in a grant and queues the save that follows them.
    /// </summary>
    /// <param name="context">Command context, for the sink and the save hook.</param>
    /// <param name="actor">Character who gained the levels.</param>
    /// <param name="grant">What <see cref="Experience.Grant"/> returned.</param>
    /// <remarks>
    /// A grant that gained nothing is silent and saves nothing, which is the common case: a
    /// skill improvement or a kill reward that does not cross a threshold.
    /// </remarks>
    public static void Announce(in CommandContext context, Character actor, in ExperienceGrant grant)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!grant.LeveledUp)
        {
            return;
        }

        ref Vitals vitals = ref actor.Vitals;
        int maxHit = vitals.MaxHit;
        int maxMana = vitals.MaxMana;
        int maxMove = vitals.MaxMove;
        int practice = actor.Practice;

        // Wind the totals back to what they were before this batch of levels.
        foreach (LevelGain gain in grant.Gained)
        {
            maxHit -= gain.HitPoints;
            maxMana -= gain.Mana;
            maxMove -= gain.Movement;
            practice -= gain.Practice;
        }

        foreach (LevelGain gain in grant.Gained)
        {
            maxHit += gain.HitPoints;
            maxMana += gain.Mana;
            maxMove += gain.Movement;
            practice += gain.Practice;

            SendToCharacter.Write(context, actor, Raised);
            SendToCharacter.WriteLine(context, actor, GainLine(gain, maxHit, maxMana, maxMove, practice));
        }

        // The levels are the last ones this batch reached, so the first of them is the final
        // level less everything the batch added.
        int first = actor.Level - grant.Gained.Count + 1;

        for (int step = 0; step < grant.Gained.Count; step++)
        {
            WiznetBroadcast.Send(
                context,
                "$N has attained level " + VerbText.Number(first + step) + "!",
                actor,
                WiznetFlags.Levels,
                WiznetFlags.None,
                0);
        }

        context.Sink.SaveCharacter(actor);
    }

    /// <summary>Builds one <c>Your gain is:</c> line, the <c>advance_level</c> format.</summary>
    /// <param name="gain">The level's four figures.</param>
    /// <param name="maxHit">Maximum hit points after the level.</param>
    /// <param name="maxMana">Maximum mana after the level.</param>
    /// <param name="maxMove">Maximum movement points after the level.</param>
    /// <param name="practice">Practices the character now holds.</param>
    /// <returns>The line, without a terminator.</returns>
    public static string GainLine(LevelGain gain, int maxHit, int maxMana, int maxMove, int practice) =>
        "Your gain is: " + VerbText.Number(gain.HitPoints) + "/" + VerbText.Number(maxHit)
        + " hp, " + VerbText.Number(gain.Mana) + "/" + VerbText.Number(maxMana)
        + " m, " + VerbText.Number(gain.Movement) + "/" + VerbText.Number(maxMove)
        + " mv " + VerbText.Number(gain.Practice) + "/" + VerbText.Number(practice) + " prac.";
}
