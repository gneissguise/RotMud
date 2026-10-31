// Ported from RoT 1.4 (ROT1_4Src/src/effects.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;
using RotMud.Core.Progression;

namespace RotMud.Commands.Combat;

/// <summary>
/// The five elemental effects of <c>effects.c</c>: what a cold, a fire, a shock, an acid, or a
/// poison does beyond the raw damage, both to a character and to what they are carrying.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each one has three shapes, chosen by the source through a <c>target</c> argument. Against a
/// character it rolls a saving throw for a side effect (a chill, a blinding, a daze, a poison),
/// moves a condition counter, and then offers every carried object to the object form. Against a
/// room it offers every object on the floor. Against an object it rolls a chance built from the
/// level, the damage, the object's own level, and its type, and destroys what it beats.
/// </para>
/// <para>
/// The object form is the same in all five but for the type table and the message, so the shape
/// is shared here and only the switch differs, with two exceptions: poison keeps what is blessed
/// where the others only discount it, and acid etches armour rather than destroying it. Acid has
/// no character half in the source, because eating through the gear is the whole of what it does
/// to a person.
/// </para>
/// </remarks>
public static class Effects
{
    /// <summary>
    /// The common opening of the object form: a burn-proof or unpurgeable object is spared, and
    /// so is one in five of everything else.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="item">Object being tested.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    /// <param name="chance">Chance of destruction, on the source's scale.</param>
    /// <returns>Whether the object survives untouched.</returns>
    private static bool Spared(in CommandContext context, GameObject item, int level, int damage, out int chance)
    {
        chance = 0;

        if ((item.ExtraFlags & (ExtraFlags.BurnProof | ExtraFlags.NoPurge)) != 0
            || Roll.Range(context.Generator, 0, 4) == 0)
        {
            return true;
        }

        chance = (level / 4) + (damage / 10);

        if (chance > 25)
        {
            chance = ((chance - 25) / 2) + 25;
        }

        if (chance > 50)
        {
            chance = ((chance - 50) / 2) + 50;
        }

        if ((item.ExtraFlags & ExtraFlags.Bless) != 0)
        {
            chance -= 5;
        }

        return false;
    }

    /// <summary>
    /// Announces a destroyed object to whoever can see it, the <c>act(..., TO_ALL)</c> the three
    /// object forms share.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="item">Object being destroyed.</param>
    /// <param name="line">Line to send, with the <c>$p</c> slot for the object.</param>
    private static void Announce(in CommandContext context, GameObject item, string line)
    {
        Character? actor = item.CarriedBy ?? item.InRoom?.People;

        if (actor is null)
        {
            return;
        }

        Act.Write(context.For(actor), line, ActTarget.ToChar, null, item);
        Act.Write(context.For(actor), line, ActTarget.ToRoom, null, item);
    }

    /// <summary>Removes a destroyed object from the world, the <c>extract_obj</c> tail.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="item">Object to remove.</param>
    private static void Destroy(in CommandContext context, GameObject item)
    {
        item.CarriedBy?.Unwear(item);
        item.Detach();
        context.World.RemoveGameObject(item);
    }

    /// <summary>Runs the character and room halves of <c>cold_effect</c>.</summary>
    /// <param name="context">Ambient state, whose character is the victim.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void ColdOnCharacter(in CommandContext context, int level, int damage)
    {
        Character victim = context.Character;

        if (!SpellSave.SavesSpell((level / 4) + (damage / 20), victim, DamageClass.Cold, context.Generator))
        {
            Act.Write(context, "$n turns blue and shivers.", ActTarget.ToRoom);
            Act.Write(context, "A chill sinks deep into your bones.", ActTarget.ToChar);

            AffectEngine.Join(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.ChillTouch,
                Level = level,
                Duration = 6,
                Location = ApplyLocations.Strength,
                Modifier = -1,
                BitVector = 0,
            });
        }

        // The source adds to the hunger counter here, which with a positive value tops it up
        // rather than emptying it. The port keeps the sign it uses.
        if (!victim.IsNpc)
        {
            Regeneration.GainCondition(victim, Conditions.Hunger, damage / 20);
        }

        ColdOnCarried(context, level, damage);
    }

    /// <summary>Runs <c>cold_effect</c> over every object on a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="room">Room being chilled.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void ColdOnRoom(in CommandContext context, Room room, int level, int damage)
    {
        foreach (GameObject item in Snapshot(room.Contents))
        {
            ColdOnObject(context, item, level, damage);
        }
    }

    private static void ColdOnCarried(in CommandContext context, int level, int damage)
    {
        foreach (GameObject item in Snapshot(context.Character.Carrying))
        {
            ColdOnObject(context, item, level, damage);
        }
    }

    private static void ColdOnObject(in CommandContext context, GameObject item, int level, int damage)
    {
        if (Spared(context, item, level, damage, out int chance))
        {
            return;
        }

        chance -= item.Level * 2;

        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Potion:
                chance += 25;
                break;

            case ItemTypes.DrinkContainer:
                chance += 5;
                break;

            default:
                return;
        }

        chance = Math.Clamp(chance, 5, 95);

        if (Roll.Percent(context.Generator) > chance)
        {
            return;
        }

        Announce(context, item, "$p freezes and shatters!");
        Destroy(context, item);
    }

    /// <summary>Runs the character and room halves of <c>fire_effect</c>.</summary>
    /// <param name="context">Ambient state, whose character is the victim.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void FireOnCharacter(in CommandContext context, int level, int damage)
    {
        Character victim = context.Character;

        if ((victim.AffectedBy & AffectedBy.Blind) == 0
            && !SpellSave.SavesSpell((level / 4) + (damage / 20), victim, DamageClass.Fire, context.Generator))
        {
            Act.Write(context, "$n is blinded by smoke!", ActTarget.ToRoom);
            Act.Write(context, "Your eyes tear up from smoke...you can't see a thing!", ActTarget.ToChar);

            AffectEngine.Add(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.FireBreath,
                Level = level,
                Duration = Roll.Range(context.Generator, 0, level / 10),
                Location = ApplyLocations.HitRoll,
                Modifier = -4,
                BitVector = (ulong)AffectedBy.Blind,
            });
        }

        // Fire adds to the thirst counter, the same way cold adds to hunger.
        if (!victim.IsNpc)
        {
            Regeneration.GainCondition(victim, Conditions.Thirst, damage / 20);
        }

        FireOnCarried(context, level, damage);
    }

    /// <summary>Runs <c>fire_effect</c> over every object on a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="room">Room being scorched.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void FireOnRoom(in CommandContext context, Room room, int level, int damage)
    {
        foreach (GameObject item in Snapshot(room.Contents))
        {
            FireOnObject(context, item, level, damage);
        }
    }

    private static void FireOnCarried(in CommandContext context, int level, int damage)
    {
        foreach (GameObject item in Snapshot(context.Character.Carrying))
        {
            FireOnObject(context, item, level, damage);
        }
    }

    private static void FireOnObject(in CommandContext context, GameObject item, int level, int damage)
    {
        if (Spared(context, item, level, damage, out int chance))
        {
            return;
        }

        chance -= item.Level * 2;

        string line;

        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Container:
            case ItemTypes.Pit:
                line = "$p ignites and burns!";
                break;

            case ItemTypes.Potion:
                chance += 25;
                line = "$p bubbles and boils!";
                break;

            case ItemTypes.Scroll:
                chance += 50;
                line = "$p crackles and burns!";
                break;

            case ItemTypes.Staff:
                chance += 10;
                line = "$p smokes and chars!";
                break;

            case ItemTypes.Wand:
                line = "$p sparks and sputters!";
                break;

            case ItemTypes.Food:
                line = "$p blackens and crisps!";
                break;

            case ItemTypes.Pill:
                line = "$p melts and drips!";
                break;

            default:
                return;
        }

        chance = Math.Clamp(chance, 5, 95);

        if (Roll.Percent(context.Generator) > chance)
        {
            return;
        }

        Announce(context, item, line);

        // A burning container spills what it held, and the spill catches too.
        if (item.Contains is not null)
        {
            foreach (GameObject content in Snapshot(item.Contains))
            {
                content.Detach();

                Room? floor = item.InRoom ?? item.CarriedBy?.InRoom;

                if (floor is null)
                {
                    Destroy(context, content);
                    continue;
                }

                content.MoveToRoom(floor);
                FireOnObject(context, content, level / 2, damage / 2);
            }
        }

        Destroy(context, item);
    }

    /// <summary>Runs the character and room halves of <c>shock_effect</c>.</summary>
    /// <param name="context">Ambient state, whose character is the victim.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void ShockOnCharacter(in CommandContext context, int level, int damage)
    {
        Character victim = context.Character;
        int threat = (level / 4) + (damage / 20);

        if (!SpellSave.SavesSpell(threat, victim, DamageClass.Lightning, context.Generator))
        {
            SendToCharacter.WriteLine(context, "Your muscles stop responding.");
            victim.Daze = Math.Max(victim.Daze, Math.Max(12, threat));
        }

        ShockOnCarried(context, level, damage);
    }

    /// <summary>Runs <c>shock_effect</c> over every object on a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="room">Room being shocked.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void ShockOnRoom(in CommandContext context, Room room, int level, int damage)
    {
        foreach (GameObject item in Snapshot(room.Contents))
        {
            ShockOnObject(context, item, level, damage);
        }
    }

    private static void ShockOnCarried(in CommandContext context, int level, int damage)
    {
        foreach (GameObject item in Snapshot(context.Character.Carrying))
        {
            ShockOnObject(context, item, level, damage);
        }
    }

    private static void ShockOnObject(in CommandContext context, GameObject item, int level, int damage)
    {
        if (Spared(context, item, level, damage, out int chance))
        {
            return;
        }

        chance -= item.Level * 2;

        string line;

        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Wand:
            case ItemTypes.Staff:
                chance += 10;
                line = "$p overloads and explodes!";
                break;

            case ItemTypes.Jewelry:
                chance -= 10;
                line = "$p is fused into a worthless lump.";
                break;

            default:
                return;
        }

        chance = Math.Clamp(chance, 5, 95);

        if (Roll.Percent(context.Generator) > chance)
        {
            return;
        }

        Announce(context, item, line);
        Destroy(context, item);
    }

    /// <summary>Runs <c>acid_effect</c> against everything a character carries.</summary>
    /// <param name="context">Ambient state, whose character is the victim.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    /// <remarks>
    /// Acid has no character half in the source. It skips the saving throw, the condition
    /// counter, and the affect that cold, fire, and shock all roll, and goes straight to the
    /// gear.
    /// </remarks>
    public static void AcidOnCharacter(in CommandContext context, int level, int damage)
    {
        foreach (GameObject item in Snapshot(context.Character.Carrying))
        {
            AcidOnObject(context, item, level, damage);
        }
    }

    /// <summary>Runs <c>acid_effect</c> over every object on a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="room">Room being eaten into.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void AcidOnRoom(in CommandContext context, Room room, int level, int damage)
    {
        foreach (GameObject item in Snapshot(room.Contents))
        {
            AcidOnObject(context, item, level, damage);
        }
    }

    private static void AcidOnObject(in CommandContext context, GameObject item, int level, int damage)
    {
        if (Spared(context, item, level, damage, out int chance))
        {
            return;
        }

        chance -= item.Level * 2;

        string line;

        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Container:
            case ItemTypes.Pit:
            case ItemTypes.CorpseNpc:
            case ItemTypes.CorpsePlayer:
                line = "$p fumes and dissolves.";
                break;

            case ItemTypes.Armor:
                line = "$p is pitted and etched.";
                break;

            case ItemTypes.Clothing:
                line = "$p is corroded into scrap.";
                break;

            case ItemTypes.Staff:
            case ItemTypes.Wand:
                chance -= 10;
                line = "$p corrodes and breaks.";
                break;

            case ItemTypes.Scroll:
                chance += 10;
                line = "$p is burned into waste.";
                break;

            default:
                return;
        }

        chance = Math.Clamp(chance, 5, 95);

        if (Roll.Percent(context.Generator) > chance)
        {
            return;
        }

        Announce(context, item, line);

        // Armour survives to be etched, which is cheaper for the wearer than the other types
        // are: the item is kept and its class is made one worse instead.
        if (item.Prototype.ItemType == ItemTypes.Armor)
        {
            Etch(item, level);
            return;
        }

        if (item.Contains is not null)
        {
            foreach (GameObject content in Snapshot(item.Contains))
            {
                content.Detach();

                Room? floor = item.InRoom ?? item.CarriedBy?.InRoom;

                if (floor is null)
                {
                    Destroy(context, content);
                    continue;
                }

                content.MoveToRoom(floor);
                AcidOnObject(context, content, level / 2, damage / 2);
            }
        }

        Destroy(context, item);
    }

    /// <summary>
    /// The <c>affect_enchant</c> and AC bump that acid leaves on armour, and the matching loss
    /// of one point in each of the wearer's four armour values.
    /// </summary>
    /// <param name="item">Armour being etched.</param>
    /// <param name="level">Level of the effect.</param>
    /// <remarks>
    /// The source rewrites the type of the class affect it finds to <c>-1</c> rather than
    /// adding a second one, so repeated etching deepens a single affect. The port's
    /// <see cref="Affect.Type"/> is init-only, so the entry is replaced instead.
    /// </remarks>
    private static void Etch(GameObject item, int level)
    {
        item.Enchanted = true;

        List<Affect> affects = item.Affects;
        int found = affects.FindIndex(affect => affect.Location == ApplyLocations.ArmorClass);

        if (found >= 0)
        {
            Affect existing = affects[found];

            affects[found] = new Affect
            {
                Where = existing.Where,
                Type = -1,
                Level = Math.Max(existing.Level, level),
                Duration = existing.Duration,
                Location = existing.Location,
                Modifier = existing.Modifier + 1,
                BitVector = existing.BitVector,
            };
        }
        else
        {
            affects.Insert(0, new Affect
            {
                Where = AffectWhere.Affects,
                Type = -1,
                Level = level,
                Duration = -1,
                Location = ApplyLocations.ArmorClass,
                Modifier = 1,
                BitVector = 0,
            });
        }

        if (item.CarriedBy is not { } wearer || item.WearLoc == WearSlots.None)
        {
            return;
        }

        for (int slot = 0; slot < wearer.ArmorClass.Length; slot++)
        {
            wearer.ArmorClass[slot] += 1;
        }
    }

    /// <summary>Runs the character and room halves of <c>poison_effect</c>.</summary>
    /// <param name="context">Ambient state, whose character is the victim.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void PoisonOnCharacter(in CommandContext context, int level, int damage)
    {
        Character victim = context.Character;

        if (!SpellSave.SavesSpell((level / 4) + (damage / 20), victim, DamageClass.Poison, context.Generator))
        {
            SendToCharacter.WriteLine(context, "You feel poison coursing through your veins.");
            Act.Write(context, "$n looks very ill.", ActTarget.ToRoom);

            AffectEngine.Join(victim, new Affect
            {
                Where = AffectWhere.Affects,
                Type = SpellSlots.Poison,
                Level = level,
                Duration = level / 2,
                Location = ApplyLocations.Strength,
                Modifier = -1,
                BitVector = (ulong)AffectedBy.Poison,
            });
        }

        foreach (GameObject item in Snapshot(victim.Carrying))
        {
            PoisonOnObject(context, item, level, damage);
        }
    }

    /// <summary>Runs <c>poison_effect</c> over every object on a room's floor.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="room">Room being soured.</param>
    /// <param name="level">Level of the effect.</param>
    /// <param name="damage">Damage of the effect.</param>
    public static void PoisonOnRoom(in CommandContext context, Room room, int level, int damage)
    {
        foreach (GameObject item in Snapshot(room.Contents))
        {
            PoisonOnObject(context, item, level, damage);
        }
    }

    private static void PoisonOnObject(in CommandContext context, GameObject item, int level, int damage)
    {
        // Poison keeps blessed objects instead of only discounting them, and it ignores the
        // no-purge flag that acid and the elements honour, so it cannot share Spared.
        if ((item.ExtraFlags & (ExtraFlags.BurnProof | ExtraFlags.Bless)) != 0
            || Roll.Range(context.Generator, 0, 4) == 0)
        {
            return;
        }

        int chance = (level / 4) + (damage / 10);

        if (chance > 25)
        {
            chance = ((chance - 25) / 2) + 25;
        }

        if (chance > 50)
        {
            chance = ((chance - 50) / 2) + 50;
        }

        chance -= item.Level * 2;

        switch (item.Prototype.ItemType)
        {
            case ItemTypes.Food:
                break;

            case ItemTypes.DrinkContainer:
                // An empty container has nothing left to poison.
                if (item.Value[0] == item.Value[1])
                {
                    return;
                }

                break;

            default:
                return;
        }

        chance = Math.Clamp(chance, 5, 95);

        if (Roll.Percent(context.Generator) > chance)
        {
            return;
        }

        item.Value[3] = 1;
    }

    /// <summary>
    /// Takes a copy of a linked object list, because the loop may destroy what it is walking.
    /// </summary>
    /// <param name="head">Head of the list.</param>
    /// <returns>The objects in list order.</returns>
    private static List<GameObject> Snapshot(GameObject? head)
    {
        List<GameObject> items = [];

        for (GameObject? item = head; item is not null; item = item.NextContent)
        {
            items.Add(item);
        }

        return items;
    }
}
