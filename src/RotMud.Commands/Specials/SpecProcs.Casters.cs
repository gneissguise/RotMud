// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using SpellBook = RotMud.Commands.Spells.Spells;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;

namespace RotMud.Commands.Specials;

/// <summary>
/// The twenty five mobile special procedures of <c>special.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// A procedure is offered the mobile once per <c>PULSE_MOBILE</c>, after the charmed and
/// empty-area checks and before the scavenge and wander rolls, and answers whether the mobile
/// is done for the pulse. Returning true is what stops a dragon from wandering off mid-fight:
/// the breath itself does not touch the mobile's position.
/// </para>
/// <para>
/// The families are as the source wrote them. Six breed of dragon share one body
/// (<see cref="Dragon"/>) and five casters share one shape (pick a roll, pick a spell, mind the
/// level floor). The rest are one-off oddities: a mayor walking a hard-coded route, a dog
/// relieving itself, a troll and an ogre goading each other into a brawl.
/// </para>
/// </remarks>
public static partial class SpecProcs
{
    /// <summary>Runs <c>spec_cast_adept</c>: a healer who blesses a passer-by.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    /// <remarks>
    /// The tenth roll of the source's table casts <c>heal</c> and then falls out of the switch
    /// into <c>return FALSE</c>, so the heal lands but the mobile still gets its wander roll.
    /// That is the source's behaviour and it is kept.
    /// </remarks>
    private static bool CastAdept(in SpecContext context) => Adept(context, clanOnly: false);

    /// <summary>Runs <c>spec_cast_clan_adept</c>, the adept that heals its own clan only.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastClanAdept(in SpecContext context) => Adept(context, clanOnly: true);

    /// <summary>The shared body of the two adepts.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="clanOnly">Whether the patient must share the room's clan, and at half level.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool Adept(in SpecContext context, bool clanOnly)
    {
        Character actor = context.Mobile;

        if (!actor.IsAwake || actor.InRoom is not Room room)
        {
            return false;
        }

        int patientLimit = clanOnly ? 51 : 31;
        Character? victim = null;

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (!ReferenceEquals(other, actor)
                && Visibility.CanSee(actor, other, context.World)
                && Roll.Bits(context.Random, 1) == 0
                && !other.IsNpc
                && other.Level < patientLimit
                && (!clanOnly || other.Clan == room.Prototype.Clan))
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        int level = clanOnly ? actor.Level / 2 : actor.Level;

        switch (Roll.Bits(context.Random, 4))
        {
            case 0:
                Act.Write(context.Commands, "$n utters the word 'abrazak'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Armor, level, victim);
                return true;

            case 1:
                Act.Write(context.Commands, "$n utters the word 'fido'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Bless, level, victim);
                return true;

            case 2:
                Act.Write(context.Commands, "$n utters the words 'judicandus noselacri'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureBlindness, level, victim);
                return true;

            case 3:
                Act.Write(context.Commands, "$n utters the words 'judicandus dies'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureLight, level, victim);
                return true;

            case 4:
                Act.Write(context.Commands, "$n utters the words 'judicandus sausabru'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CurePoison, level, victim);
                return true;

            case 5:
                Act.Write(context.Commands, "$n utters the word 'candusima'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Refresh, level, victim);
                return true;

            case 6:
                Act.Write(context.Commands, "$n utters the words 'judicandus eugzagz'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.CureDisease, level, victim);
                return true;

            case 7:
                Act.Write(context.Commands, "$n utters the words 'judicandus eqtuyp'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Sanctuary, level, victim);
                return true;

            case 8:
                Act.Write(context.Commands, "$n utters the words 'qwerty'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Shield, level, victim);
                return true;

            case 9:
                Act.Write(context.Commands, "$n utters the words 'saspell'.", ActTarget.ToRoom);
                CastAt(context, SpellSlots.Heal, level, victim);
                return false;

            default:
                return false;
        }
    }

    /// <summary>
    /// The shared body of the four fighting casters: find whoever is fighting the mobile,
    /// choose a spell the mobile can actually cast, and cast it.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="table">The caster's spell table, as the source's inline switches.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool Caster(in SpecContext context, ReadOnlySpan<(int Level, int Spell)> table)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, actor) && Roll.Bits(context.Random, 2) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null)
        {
            return false;
        }

        int spell;
        int minimum;

        do
        {
            spell = PickSpell(context, table, out minimum);
        }
        while (actor.Level < minimum);

        if (IsStunned(actor))
        {
            return false;
        }

        context.Cast(spell, victim);
        return true;
    }

    /// <summary>
    /// Draws one row of a caster's table, the source's <c>switch (number_bits(4))</c>.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="table">The caster's table.</param>
    /// <param name="minimum">Level the mobile needs before it may cast the drawn spell.</param>
    /// <returns>The spell to cast.</returns>
    private static int PickSpell(in SpecContext context, ReadOnlySpan<(int Level, int Spell)> table, out int minimum)
    {
        (int Level, int Spell) row = table[Roll.Bits(context.Random, 4)];

        minimum = row.Level;
        return row.Spell;
    }

    /// <summary>Runs <c>spec_cast_cleric</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastCleric(in SpecContext context) => Caster(context, ClericTable);

    /// <summary>Runs <c>spec_cast_mage</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastMage(in SpecContext context) => Caster(context, MageTable);

    /// <summary>Runs <c>spec_cast_undead</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether a spell was cast.</returns>
    private static bool CastUndead(in SpecContext context) => Caster(context, UndeadTable);

    /// <summary>Runs <c>spec_cast_judge</c>: one spell, and it is <c>high explosive</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <returns>Whether the spell was cast.</returns>
    private static bool CastJudge(in SpecContext context)
    {
        Character actor = context.Mobile;

        if (actor.Position != Positions.Fighting)
        {
            return false;
        }

        Character? victim = null;

        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other.Fighting, actor) && Roll.Bits(context.Random, 2) == 0)
            {
                victim = other;
                break;
            }
        }

        if (victim is null || IsStunned(actor))
        {
            return false;
        }

        context.Cast(SpellSlots.HighExplosive, victim);
        return true;
    }

    /// <summary>Casts one spell routine through the shared spec state.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="spell">Skill slot.</param>
    /// <param name="level">Level to cast at.</param>
    /// <param name="victim">Target.</param>
    private static void CastAt(in SpecContext context, int spell, int level, Character victim)
    {
        if (SpellBook.Find(spell) is SpellRoutine routine)
        {
            routine(context.Spells, spell, level, context.Mobile, victim, null);
        }
    }

    /// <summary>The cleric's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] ClericTable =
    [
        (0, SpellSlots.Blindness),
        (3, SpellSlots.CauseSerious),
        (7, SpellSlots.Earthquake),
        (9, SpellSlots.CauseCritical),
        (10, SpellSlots.DispelEvil),
        (12, SpellSlots.Curse),
        (12, SpellSlots.ChangeSex),
        (13, SpellSlots.Flamestrike),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Harm),
        (15, SpellSlots.Plague),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
        (16, SpellSlots.DispelMagic),
    ];

    /// <summary>The mage's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] MageTable =
    [
        (0, SpellSlots.Blindness),
        (3, SpellSlots.ChillTouch),
        (7, SpellSlots.Weaken),
        (8, SpellSlots.Teleport),
        (11, SpellSlots.ColourSpray),
        (12, SpellSlots.ChangeSex),
        (13, SpellSlots.EnergyDrain),
        (15, SpellSlots.Fireball),
        (15, SpellSlots.Fireball),
        (15, SpellSlots.Fireball),
        (20, SpellSlots.Plague),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
        (20, SpellSlots.AcidBlast),
    ];

    /// <summary>The undead caster's <c>switch (number_bits(4))</c>, in the source's row order.</summary>
    private static readonly (int Level, int Spell)[] UndeadTable =
    [
        (0, SpellSlots.Curse),
        (3, SpellSlots.Weaken),
        (6, SpellSlots.ChillTouch),
        (9, SpellSlots.Blindness),
        (12, SpellSlots.Poison),
        (15, SpellSlots.EnergyDrain),
        (18, SpellSlots.Harm),
        (21, SpellSlots.Teleport),
        (20, SpellSlots.Plague),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
        (18, SpellSlots.Harm),
    ];
}
