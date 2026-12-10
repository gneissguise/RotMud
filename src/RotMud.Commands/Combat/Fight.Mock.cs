// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Combat;

/// <summary>
/// The <c>do_mock</c> port from <c>fight.c:4295</c>: a builder's swing that reports what it
/// would have done without touching anybody.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The verb is four refusals and one swing. <c>is_safe_mock</c> is the whole safety check: an
/// immortal may mock anybody, a safe room refuses, and a mobile victim is refused with a line
/// of its own, because the point is to measure a blow against a player. Nothing is applied, so
/// no fight starts and no position changes.
/// </para>
/// <para>
/// A player may mock themselves, which is why the target lookup matches the speaker's own
/// keywords before it searches the room, and why the message has a "to themselves" form.
/// </para>
/// </remarks>
public static class MockCommand
{
    /// <summary>Runs <c>mock</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Who to swing at.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Mock hit whom?");
            return;
        }

        Character? victim = KeywordResolver.IsName(name, actor.Name)
            ? actor
            : RoomSearch.FindCharacter(context, actor.InRoom, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (fight.IsSafeMock(actor, victim))
        {
            return;
        }

        if (victim.Fighting is not null)
        {
            SendToCharacter.WriteLine(context, "{gThis player is busy at the moment.{x");
            return;
        }

        if (actor.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "{gYou've already got your hands full!{x");
            return;
        }

        fight.OneHitMock(actor, victim, AttackTable.TypeUndefined, secondary: false);
    }
}

/// <summary>
/// The mock half of the combat pipeline: <c>one_hit_mock</c>, <c>damage_mock</c>, and
/// <c>is_safe_mock</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The source duplicates the whole of <c>one_hit</c> to change one call at the end, and it
/// duplicates the modifiers of <c>damage</c> to change one line. The port shares both: the
/// swing arithmetic lives in <see cref="CombatRound.ResolveSwing"/> and the modifiers in
/// <see cref="DamageCalculator"/>, so a mock cannot report a number the real blow would not
/// produce, which is the only thing the verb is for.
/// </para>
/// <para>
/// What the mock skips, exactly as the source does: no engagement, no invisibility strip, no
/// parry, dodge, or shield block, no weapon procs, no shield reflection, no hit point change.
/// What it keeps: the two compression steps, every modifier, the immunity roll, and the skill
/// training the swing earns, which is why a builder can train a weapon by mocking.
/// </para>
/// </remarks>
public sealed partial class Fight
{
    /// <summary>The multiply an implementor's mock damage is reported at, from <c>damage_mock</c>.</summary>
    private const int MockImmortalScale = 63;

    /// <summary>
    /// Whether a mock swing is forbidden, the <c>is_safe_mock</c> port from <c>fight.c:2022</c>.
    /// </summary>
    /// <param name="actor">Character swinging.</param>
    /// <param name="victim">Character being measured.</param>
    /// <returns><see langword="true"/> when the swing must not happen.</returns>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    /// <remarks>
    /// The silent checks come first: a character who is nowhere, and an immortal who may mock
    /// anybody. It is the only safety gate the verb asks, so a mock ignores clans, tiers, the
    /// level spread, and the safe-room rule among mobiles.
    /// </remarks>
    public bool IsSafeMock(Character actor, Character victim)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.InRoom is null || actor.InRoom is null)
        {
            return true;
        }

        if (!actor.IsNpc && actor.IsImmortal)
        {
            return false;
        }

        CommandContext context = ContextFor(actor);

        if ((victim.InRoom.Flags & RoomFlags.Safe) != 0)
        {
            SendToCharacter.WriteLine(context, "Not in this room.");
            return true;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "{RYou can only use this on a player.{x");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Rolls one swing and reports it, the <c>one_hit_mock</c> port from <c>fight.c:875</c>.
    /// </summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="damageType">Skill slot, or <c>TYPE_UNDEFINED</c> for an ordinary blow.</param>
    /// <param name="secondary">Whether the blow uses the secondary weapon.</param>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void OneHitMock(Character actor, Character victim, int damageType, bool secondary)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(victim);

        if (_round.ResolveSwing(actor, victim, damageType, secondary) is not CombatRound.Swing swing)
        {
            return;
        }

        DamageMock(actor, victim, swing.Landed ? swing.Damage : 0, swing.DamageType, swing.DamageClass);
    }

    /// <summary>
    /// Reports what a blow would have done, the <c>damage_mock</c> port from <c>fight.c:1446</c>.
    /// </summary>
    /// <param name="actor">Attacker, or null when nobody is named.</param>
    /// <param name="victim">Target, which is only read.</param>
    /// <param name="dam">Raw damage before the modifiers.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset, for the noun.</param>
    /// <param name="damageClass">Damage class, for the immunity roll.</param>
    /// <returns><see langword="true"/> when a report was written.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="victim"/> is null.</exception>
    /// <remarks>
    /// The two compression steps run before the safety gate here, which is the source's order,
    /// and a miss is reported as a blow that would have done nothing. An implementor of the top
    /// level sees the total multiplied by sixty three, which is the source's way of showing a
    /// number large enough to be worth reading to somebody who cannot be hurt.
    /// </remarks>
    public bool DamageMock(
        Character? actor,
        Character victim,
        int dam,
        int damageType,
        int damageClass)
    {
        ArgumentNullException.ThrowIfNull(victim);

        if (victim.Position == Positions.Dead)
        {
            return false;
        }

        if (dam > 35)
        {
            dam = ((dam - 35) / 2) + 35;
        }

        if (dam > 80)
        {
            dam = ((dam - 80) / 2) + 80;
        }

        if (actor is not null && IsSafeMock(actor, victim))
        {
            return false;
        }

        if (actor is null)
        {
            return false;
        }

        dam = DamageCalculator.Modify(dam, actor, victim);
        dam = DamageCalculator.ApplyImmunity(dam, victim, damageClass).Damage;

        Report(actor, victim, dam, damageType);
        return true;
    }

    /// <summary>Longest mock sentence the engine builds, in characters.</summary>
    private const int MockLineLength = 256;

    /// <summary>Writes the three lines a mock reports its number with.</summary>
    /// <param name="actor">Attacker.</param>
    /// <param name="victim">Target.</param>
    /// <param name="dam">Damage after the modifiers.</param>
    /// <param name="damageType">Skill slot or <c>TYPE_HIT</c> offset, for the noun.</param>
    private void Report(Character actor, Character victim, int dam, int damageType)
    {
        ReadOnlySpan<char> attack = AttackNoun(damageType);
        int amount = actor.Level == Levels.MaxLevel ? dam * MockImmortalScale : dam;
        CommandContext context = ContextFor(actor);

        // The sentence is built on the stack and handed to Act.Write, which expands the $ slots
        // per recipient, so a mock costs no allocation per line.
        Span<char> buffer = stackalloc char[MockLineLength];
        PhraseBuilder phrase = new(buffer);

        if (ReferenceEquals(actor, victim))
        {
            WriteLine(ref phrase, "{y$n's {gmock {B", attack, amount, "$mself");
            Act.Write(context, phrase.Text, ActTarget.ToRoom);
            phrase.Clear();
            WriteLine(ref phrase, "{yYour {gmock {B", attack, amount, "yourself");
            Act.Write(context, phrase.Text, ActTarget.ToChar);
            return;
        }

        WriteLine(ref phrase, "{y$n's {gmock {B", attack, amount, "$N");
        Act.Write(context, phrase.Text, ActTarget.ToNotVictim, victim);
        phrase.Clear();
        WriteLine(ref phrase, "{yYour {gmock {B", attack, amount, "$N");
        Act.Write(context, phrase.Text, ActTarget.ToChar, victim);
        phrase.Clear();
        WriteLine(ref phrase, "{y$n's {gmock {B", attack, amount, "you");
        Act.Write(context, phrase.Text, ActTarget.ToVictim, victim);
    }

    /// <summary>Builds one mock sentence around the attack noun and the amount.</summary>
    /// <param name="phrase">Stack builder reused for each recipient.</param>
    /// <param name="subject">The opening clause, which names the reader's point of view.</param>
    /// <param name="attack">Attack noun from the skill or attack table.</param>
    /// <param name="amount">Damage figure.</param>
    /// <param name="target">Who the blow is against, from the reader's point of view.</param>
    private static void WriteLine(
        ref PhraseBuilder phrase,
        ReadOnlySpan<char> subject,
        ReadOnlySpan<char> attack,
        int amount,
        ReadOnlySpan<char> target)
    {
        phrase.Append(subject);
        phrase.Append(attack);
        phrase.Append("{g would have done {R");
        phrase.Append(amount);
        phrase.Append(" hp{g damage to {y");
        phrase.Append(target);
        phrase.Append("{g.{x");
    }
}
