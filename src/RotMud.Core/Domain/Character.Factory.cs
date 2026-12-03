using RotMud.Core.Dice;
using RotMud.Core.Money;

namespace RotMud.Core.Domain;

// Instancing a mobile from its prototype, plus the attack-type fallback.
public sealed partial class Character
{
    /// <summary>
    /// Instances a mobile from its prototype, following the new-format branch of
    /// <c>create_mobile</c> (<c>db.c:2033</c>). Hit and mana maxima are rolled
    /// from the prototype dice and current values start full; movement stays at
    /// the <c>new_char</c> default of 100 because mobiles carry no move dice.
    /// </summary>
    /// <param name="prototype">Mobile prototype to copy.</param>
    /// <param name="id">Unique runtime identifier for the new instance.</param>
    /// <param name="random">Generator used for the hit, mana, sex, and damage-type rolls.</param>
    /// <returns>A character that is not yet placed in a room.</returns>
    /// <exception cref="ArgumentNullException">
    /// The prototype or the generator is null. The generator is required on purpose: a caller
    /// that forgets one used to fall back to <c>Random.Shared</c> and turn a test into a lottery.
    /// </exception>
    public static Character FromPrototype(MobileData prototype, long id, Random random)
    {
        ArgumentNullException.ThrowIfNull(prototype);
        ArgumentNullException.ThrowIfNull(random);

        short maxHit = RollVital(prototype.Hit, random);
        short maxMana = RollVital(prototype.Mana, random);

        Vitals vitals = Vitals.CreateDefault();
        vitals.MaxHit = maxHit;
        vitals.Hit = maxHit;
        vitals.MaxMana = maxMana;
        vitals.Mana = maxMana;

        Character character = new(id, prototype.PlayerName)
        {
            Prototype = prototype,
            ShortDescription = prototype.ShortDescription,
            LongDescription = prototype.LongDescription,
            Description = prototype.Description,
            Level = prototype.Level,
            Sex = prototype.Sex == 3 ? Roll.Range(random, 1, 2) : prototype.Sex,
            Race = prototype.Race,
            Group = prototype.Group,
            Position = prototype.StartPosition,
            DefaultPosition = prototype.DefaultPosition,
            Act = prototype.Act,
            AffectedBy = prototype.AffectedBy,
            ShieldedBy = prototype.ShieldedBy,
            Alignment = prototype.Alignment,
            HitRoll = prototype.HitRoll,
            DamRoll = prototype.Damage.Bonus,
            Damage = prototype.Damage,
            DamageType = prototype.DamageType == 0 ? RollDamageType(random) : prototype.DamageType,
            ArmorClass = (int[])prototype.ArmorClass.Clone(),
            Offense = prototype.Offense,
            Immunity = prototype.Immunity,
            Resistance = prototype.Resistance,
            Vulnerability = prototype.Vulnerability,
            Form = prototype.Form,
            Parts = prototype.Parts,
            Size = prototype.Size,
            Material = prototype.Material,
            Currency = Currency.Zero,
        };

        character.Vitals = vitals;
        return character;
    }

    private static short RollVital(DiceRoll dice, Random random)
    {
        int rolled = dice.Roll(random);
        return (short)Math.Clamp(rolled, Vitals.MinValue, Vitals.MaxValue);
    }

    /// <summary>
    /// Picks the attack type used when a prototype declares none, from the
    /// <c>number_range(1,3)</c> switch in <c>create_mobile</c>: slash, pound, or
    /// pierce.
    /// </summary>
    private static int RollDamageType(Random random) => Roll.Range(random, 1, 3) switch
    {
        1 => 3,
        2 => 7,
        _ => 11,
    };
}
