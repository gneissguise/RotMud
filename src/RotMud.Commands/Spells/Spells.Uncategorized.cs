// Ported from RoT 1.4 (rot14-src/src/magic.c and rot14-src/src/magic2.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;
using Talk = RotMud.Commands.Comm.Comm;

namespace RotMud.Commands.Spells;

/// <summary>
/// The rows that fit no other family: three ordinary spells, the two gun spells, and the six that
/// make a pet or bind a spell into an object.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// What these have in common is that none of them is a plain blast: each one either reaches for
/// something the caster does not control, or leaves something behind. <c>gate</c> and
/// <c>call lightning</c> reach across the world, <c>empower</c> binds another spell into an
/// object, and <c>resurrect</c>, <c>conjure</c>, and <c>animate</c> each build a pet from
/// something else: a corpse, a demon stone, a body part.
/// </para>
/// <para>
/// The three pet spells differ in the details and not in the shape. All three check for an
/// existing pet, spawn a mobile from a fixed vnum, mark it with the caster's name, hand it over
/// as a follower, and set its level, hit points, and armour from the cast. The source writes that
/// dance out three times; the port keeps one <see cref="MakePet"/> and lets each caller adjust
/// the three or four numbers it owns.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary><c>MOB_VNUM_CORPSE</c>: the mobile a resurrected corpse becomes.</summary>
    private const int MobCorpse = 3174;

    /// <summary><c>MOB_VNUM_ANIMATE</c>: the mobile a body part becomes.</summary>
    private const int MobAnimate = 3175;

    /// <summary>
    /// How much of a description the source keeps when it rebuilds one for a pet. It is the
    /// length of <c>"lies here.\n\r"</c>, so the arithmetic below removes that and nothing else
    /// from a description that ends with it.
    /// </summary>
    private const int DescriptionTail = 12;

    private static readonly int GsnInvis = SkillTable.Lookup("invis");

    private static readonly int GsnMassInvis = SkillTable.Lookup("mass invis");

    private static readonly int GsnSneak = SkillTable.Lookup("sneak");

    /// <summary>Runs <c>spell_call_lightning</c> from <c>magic.c:1088</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused: the spell strikes whoever is near the caster.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Two conditions before the strike: it needs open sky, and it needs weather. Everybody else
    /// in the caster's room who is on the other side of the player-monster line takes the damage,
    /// and everybody elsewhere in the same area who is awake and outdoors sees the flash.
    /// </remarks>
    public static void CallLightning(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        if (caster.InRoom is not Room room)
        {
            return;
        }

        if ((room.Flags & RoomFlags.Indoors) != 0)
        {
            SendToCharacter.WriteLine(messages, "You must be out of doors.");
            return;
        }

        if (context.World.Weather.Sky < Sky.Raining)
        {
            SendToCharacter.WriteLine(messages, "You need bad weather.");
            return;
        }

        int damage = new DiceRoll(level / 2, 8).Roll(context.Random);

        Act.Write(messages, "$G's {Ylightning{x strikes your foes!", ActTarget.ToChar);
        Act.Write(messages, "$n calls $G's {Ylightning{x to strike $s foes!", ActTarget.ToRoom);

        foreach (Character other in context.World.Characters)
        {
            if (other.InRoom is null)
            {
                continue;
            }

            if (ReferenceEquals(other.InRoom, room))
            {
                // The source strikes the other side of the player-monster line only, so a
                // caster's allies and the monsters fighting beside them are spared.
                if (!ReferenceEquals(other, caster) && (caster.IsNpc ? !other.IsNpc : other.IsNpc))
                {
                    int dealt = SpellSave.SavesSpell(level, other, DamageClass.Lightning, context.Random)
                        ? damage / 2
                        : damage;

                    DealDamage(context, caster, other, dealt, skill, DamageClass.Lightning);
                }

                continue;
            }

            if (ReferenceEquals(other.InRoom.Area, room.Area)
                && (other.InRoom.Flags & RoomFlags.Indoors) == 0
                && other.IsAwake)
            {
                SendToCharacter.WriteLine(context.For(other), "{z{YLightning{x flashes in the sky.");
            }
        }
    }

    /// <summary>Runs <c>spell_faerie_fog</c> from <c>magic.c:3073</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused: the fog fills the room.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The one way to see an invisible character without dispelling anything they cast: the fog
    /// strips invisibility, mass invisibility, and sneak from everybody in the room who fails to
    /// save, along with the two flag-based forms of the same thing. Staff are skipped by their
    /// invisibility level rather than by trust, which is how a wizened immortal stays hidden.
    /// </remarks>
    public static void FaerieFog(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        Act.Write(messages, "$n conjures a cloud of purple smoke.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(messages, "You conjure a cloud of purple smoke.");

        if (caster.InRoom is not Room room)
        {
            return;
        }

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.InvisLevel > 0)
            {
                continue;
            }

            if (ReferenceEquals(other, caster)
                || SpellSave.SavesSpell(level, other, DamageClass.Other, context.Random))
            {
                continue;
            }

            AffectEngine.Strip(other, GsnInvis);
            AffectEngine.Strip(other, GsnMassInvis);
            AffectEngine.Strip(other, GsnSneak);

            other.AffectedBy &= ~AffectedBy.Hide;
            other.ShieldedBy &= ~ShieldFlags.Invisible;
            other.AffectedBy &= ~AffectedBy.Sneak;

            Act.Write(context.For(other), "$n is revealed!", ActTarget.ToRoom);
            SendToCharacter.WriteLine(context.For(other), "You are revealed!");
        }
    }

    /// <summary>Runs <c>spell_general_purpose</c> from <c>magic.c:5180</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// One of two spells from <c>mega1.are</c> that fire a flat 25 to 100 points at the target
    /// with no regard for the cast level or the caster's hit points.
    /// </remarks>
    public static void GeneralPurpose(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int damage = Roll.Range(context.Random, 25, 100);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Pierce, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Pierce);
    }

    /// <summary>Runs <c>spell_high_explosive</c> from <c>magic.c:5199</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>The second gun spell, and the same routine with a 30 to 120 roll.</remarks>
    public static void HighExplosive(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = target;

        if (victim is null)
        {
            return;
        }

        int damage = Roll.Range(context.Random, 30, 120);

        if (SpellSave.SavesSpell(level, victim, DamageClass.Pierce, context.Random))
        {
            damage /= 2;
        }

        DealDamage(context, caster, victim, damage, skill, DamageClass.Pierce);
    }

    /// <summary>Runs <c>spell_transport</c> from <c>magic.c:4804</c>.</summary>
    /// <param name="context">Unused.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Unused.</param>
    /// <param name="caster">Unused.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The routine is a bare <c>return</c> in the source and stays one here, because
    /// <c>do_cast</c> carries the whole <c>TAR_OBJ_TRAN</c> hand-off in its target switch and
    /// never calls the routine at all: <c>CastCommand.Transport</c> resolves the object and the
    /// recipient, runs every carry check, and moves the piece itself. The row still resolves so
    /// the slot stays listed, priced, and dispatched, which is what keeps the spell table whole.
    /// </remarks>
    public static void Transport(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = context;
        _ = skill;
        _ = level;
        _ = caster;
        _ = victim;
        _ = target;
    }

    /// <summary>Runs <c>spell_gate</c> from <c>magic.c:3209</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the target comes from <see cref="SpellContext.Argument"/>.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The same refusal ladder as <c>portal</c> without the warp stone, and then a difference of
    /// one word: the caster walks through the gate rather than raising one. A pet standing in the
    /// same room goes along, and nothing else does.
    /// </remarks>
    public static void Gate(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        CommandContext messages = context.For(caster);

        Character? found = victim ?? Talk.FindWorld(messages, caster, context.Argument);

        if (found is null
            || ReferenceEquals(found, caster)
            || found.InRoom is not Room destination
            || caster.InRoom is not Room origin
            || !Visibility.CanSeeRoom(caster, destination)
            || (destination.Flags & (RoomFlags.Safe | RoomFlags.Private | RoomFlags.Solitary | RoomFlags.NoRecall)) != 0
            || (origin.Flags & RoomFlags.NoRecall) != 0
            || found.Level >= level + PortalLevelMargin
            || ClanRefusal(caster, found)
            || (!found.IsNpc && found.Level >= Levels.Hero)
            || (found.IsNpc && (found.Immunity & ImmunityFlags.Summon) != 0)
            || (found.IsNpc && SpellSave.SavesSpell(level, found, DamageClass.Other, context.Random)))
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        bool gatePet = caster.Pet is Character pet && ReferenceEquals(caster.InRoom, pet.InRoom);

        SendToCharacter.WriteLine(messages, "You step through a gate and vanish.");
        Travel(context, caster, destination, "$n steps through a gate and vanishes.", "$n has arrived through a gate.");

        if (!gatePet)
        {
            return;
        }

        Character companion = caster.Pet!;

        SendToCharacter.WriteLine(context.For(companion), "You step through a gate and vanish.");
        Travel(
            context,
            companion,
            destination,
            "$n steps through a gate and vanishes.",
            "$n has arrived through a gate.");
    }

    /// <summary>Runs <c>spell_floating_disc</c> from <c>magic.c:3101</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// A portable container that can be picked up only because the caster wears it in the float
    /// slot, where <c>remove</c> still works. The capacity and the per-item limit are ten and five
    /// pounds a level, and the timer is twice the level less a random half-level.
    /// </remarks>
    public static void FloatingDisc(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        if (caster.GetEquipment(WearSlots.Float) is GameObject floating
            && (floating.ExtraFlags & ExtraFlags.NoRemove) != 0)
        {
            Act.Write(messages, "You can't remove $p.", ActTarget.ToChar, null, floating);
            return;
        }

        if (context.World.GetObjectPrototype(ObjectVnums.Disc) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        GameObject disc = GameObject.FromPrototype(prototype);
        disc.Value[0] = caster.Level * 10;
        disc.Value[3] = caster.Level * 5;
        disc.Timer = (caster.Level * 2) - Roll.Range(context.Random, 0, level / 2);

        Act.Write(messages, "$n has created a floating black disc.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(messages, "You create a floating disc.");

        context.World.AddGameObject(disc);
        caster.AddCarried(disc);
        caster.Wear(disc, WearSlots.Float);
    }

    /// <summary>Runs <c>spell_empower</c> from <c>magic2.c:219</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the spell to bind comes from <see cref="SpellContext.Argument"/>.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// <para>
    /// Binds a spell the caster knows into a potion or a scroll, which is the only way to carry a
    /// spell that is not on the carrier's list. The item type follows the bound spell's target:
    /// anything aimed at the caster or their group becomes a potion, everything else a scroll.
    /// </para>
    /// <para>
    /// Two mana charges are paid, one for the empower and one for the spell being bound, and each
    /// is worked out on the source's ladder, which charges the same 50 for a spell the caster is
    /// only two levels away from learning and otherwise <c>100 / (2 + level - required)</c> with
    /// the spell's minimum as a floor. That ladder divides by the same expression it tests, which
    /// is why the equality case has to be handled first.
    /// </para>
    /// </remarks>
    public static void Empower(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        int bound = SkillTable.FindSpell(context.Argument, caster);

        // FindSpell already prefers a spell the caster can use, so the level and learned tests
        // repeat the source's own double check rather than adding one.
        if (bound < 0
            || (!caster.IsNpc
                && (caster.Level < SkillTable.LevelOf(bound, caster.Class) || !caster.KnowsSkill(bound))))
        {
            SendToCharacter.WriteLine(messages, "What spell do you wish to bind?");
            return;
        }

        if (bound == SpellSlots.Empower)
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        int mana = EmpowerMana(caster, SpellSlots.Empower);
        int boundMana = EmpowerMana(caster, bound);

        if (caster.Vitals.Mana - mana - boundMana < 0)
        {
            SendToCharacter.WriteLine(messages, "You do not have enough mana.");
            return;
        }

        caster.Vitals.Mana = (short)(caster.Vitals.Mana - boundMana);

        int boundTarget = SkillTable.TargetOf(bound);
        bool defensive = boundTarget == SpellTargets.CharDefensive || boundTarget == SpellTargets.CharSelf;
        int vnum = defensive ? ObjectVnums.Potion : ObjectVnums.Scroll;

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        string spellName = new(SkillTable.NameOf(bound));

        GameObject item = GameObject.FromPrototype(prototype);
        item.Value[0] = caster.Level;
        item.Value[1] = bound;
        item.Level = caster.Level - 5;
        item.ShortDescription += spellName;

        string kind = defensive ? "potion" : "scroll";

        Act.Write(messages, $"$n has created a {kind} of {spellName}!", ActTarget.ToRoom);
        SendToCharacter.WriteLine(messages, $"You create a {kind} of {spellName}!");

        context.World.AddGameObject(item);
        caster.AddCarried(item);
    }

    /// <summary>Runs <c>spell_resurrect</c> from <c>magic2.c:299</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Turns a corpse into a zombie that follows the caster and carries what the corpse was
    /// carrying nowhere, because the contents are spilled on the floor before the body is
    /// removed. The new pet is half the caster's level and half the corpse's, and everything the
    /// source builds for it is derived from that one number.
    /// </remarks>
    public static void Resurrect(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;
        _ = target;

        CommandContext messages = context.For(caster);

        if (ObjectSearch.FindHere(caster, "corpse") is not GameObject corpse)
        {
            SendToCharacter.WriteLine(messages, "There's no corpse here.");
            return;
        }

        if (caster.Pet is not null)
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        if (MakePet(context, caster, MobCorpse, "{GThe mark of %s is on it's forehead.{x.") is not Character pet)
        {
            return;
        }

        pet.Act |= ActFlags.Pet;
        pet.ShortDescription = ReplaceAll(corpse.ShortDescription, "corpse", "zombie");
        pet.LongDescription = Shortened(ReplaceAll(corpse.Description, "corpse", "zombie")) + " standing here.\n\r";

        pet.Level = Math.Max(1, Math.Min(109, (caster.Level / 2) + (corpse.Level / 2)));
        pet.Vitals.MaxHit = (short)(pet.Level * 15);
        pet.Vitals.Hit = pet.Vitals.MaxHit;
        pet.ArmorClass[0] = pet.Level / 6;
        pet.ArmorClass[1] = pet.Level / 6;
        pet.ArmorClass[2] = pet.Level / 6;
        pet.ArmorClass[3] = pet.Level / 8;

        Spill(context, corpse, caster);

        Extract(context.World, caster, corpse);

        SendToCharacter.WriteLine(messages, $"{pet.ShortDescription} stands up and starts following you.");
        Act.Write(messages, $"{pet.ShortDescription} stands up and starts following $n.", ActTarget.ToRoom);
    }

    /// <summary>Runs <c>spell_conjure</c> from <c>magic2.c:366</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The most expensive pet in the game: it needs a demon stone held in the caster's hand, and
    /// every casting spends one of the charges in it. A stone with nothing left flares and is
    /// destroyed instead of calling anything up, which is a refusal the caster pays for.
    /// </remarks>
    public static void Conjure(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;
        _ = target;

        // A mobile has nothing to bargain with and no pet slot, so the source says nothing.
        if (caster.IsNpc)
        {
            return;
        }

        CommandContext messages = context.For(caster);

        GameObject? stone = caster.GetEquipment(WearSlots.Hold);
        bool holdsStone = stone is not null && stone.ItemType == ItemTypes.DemonStone;

        if (!caster.IsImmortal && !holdsStone)
        {
            SendToCharacter.WriteLine(messages, "You lack the proper component for this spell.");
            return;
        }

        if (caster.Pet is not null)
        {
            SendToCharacter.WriteLine(messages, "You failed.");
            return;
        }

        if (holdsStone && stone!.Value[0] < 1)
        {
            Act.Write(messages, "You draw upon the power of $p.", ActTarget.ToChar, null, stone);
            Act.Write(messages, "$n draws upon the power of $p.", ActTarget.ToRoom, null, stone);
            Act.Write(messages, "It flares brightly and explodes into dust.", ActTarget.ToChar, null, stone);
            Act.Write(messages, "It flares brightly and explodes into dust.", ActTarget.ToRoom, null, stone);

            Extract(context.World, caster, stone);
            return;
        }

        if (MakePet(context, caster, MobVnums.Demon, "{GThe mark of %s is on it's forehead.{x.") is not Character pet)
        {
            return;
        }

        pet.Act |= ActFlags.Pet;

        if (holdsStone)
        {
            stone!.Value[0] = Math.Max(0, stone.Value[0] - 1);

            Act.Write(messages, "You draw upon the power of $p.", ActTarget.ToChar, null, stone);
            Act.Write(messages, "$n draws upon the power of $p.", ActTarget.ToRoom, null, stone);
            Act.Write(messages, "It flares brightly and $N appears.", ActTarget.ToChar, pet, stone);
            Act.Write(messages, "It flares brightly and $N appears.", ActTarget.ToRoom, pet, stone);
        }
        else
        {
            Act.Write(messages, "$N suddenly appears in the room.", ActTarget.ToChar, pet);
            Act.Write(messages, "$N suddenly appears in the room.", ActTarget.ToRoom, pet);
        }

        pet.Level = caster.Level;
        pet.Vitals.MaxHit = (short)(pet.Level * 30);
        pet.Vitals.Hit = pet.Vitals.MaxHit;
        pet.ArmorClass[0] = pet.Level / 2;
        pet.ArmorClass[1] = pet.Level / 2;
        pet.ArmorClass[2] = pet.Level / 2;
        pet.ArmorClass[3] = pet.Level / 3;
    }

    /// <summary>Runs <c>spell_animate</c> from <c>magic2.c:443</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Unused.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">The body part being animated.</param>
    /// <remarks>
    /// The only pet spell that takes its name and description from an object rather than from a
    /// prototype, and the only one that does not set the pet bit, so an animated hand is charmed
    /// company rather than a pet that survives its master.
    /// </remarks>
    public static void Animate(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = victim;

        if (target is null)
        {
            return;
        }

        CommandContext messages = context.For(caster);

        int vnum = target.Vnum;

        if (vnum > ObjectVnums.Brains || vnum < ObjectVnums.SeveredHead)
        {
            SendToCharacter.WriteLine(messages, "That's not a body part!");
            return;
        }

        if (MakePet(context, caster, MobAnimate, "{GIt's branded with the mark of %s.{x.") is not Character pet)
        {
            return;
        }

        pet.Name = target.Keywords;
        pet.ShortDescription = target.ShortDescription;
        pet.LongDescription = Shortened(target.Description) + " floating here.\n\r";

        Extract(context.World, caster, target);

        SendToCharacter.WriteLine(messages, $"{pet.ShortDescription} floats up and starts following you.");
        Act.Write(messages, $"{pet.ShortDescription} floats up and starts following $n.", ActTarget.ToRoom);
    }

    /// <summary>
    /// Spawns a pet from a mobile prototype and wires it to the caster, the <c>create_mobile</c>
    /// opening that all three pet spells share.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character the pet belongs to.</param>
    /// <param name="vnum">Mobile prototype to spawn.</param>
    /// <param name="mark">Sentence appended to the prototype's description, with <c>%s</c> for the caster's name.</param>
    /// <returns>The pet, already in the caster's room and following, or null when the prototype is missing.</returns>
    /// <remarks>
    /// The source calls <c>create_mobile</c>, sets the charm bit and the three communication
    /// bits, brands the description, and puts it in the room. Level, hit points, and armour are
    /// left to the callers, because the three spells disagree about all of them.
    /// </remarks>
    private static Character? MakePet(in SpellContext context, Character caster, int vnum, string mark)
    {
        if (context.World.GetMobilePrototype(vnum) is not MobileData prototype || caster.InRoom is not Room room)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return null;
        }

        Character pet = Character.FromPrototype(prototype, context.World.NewCharacterId(), context.Random);

        pet.AffectedBy |= AffectedBy.Charm;
        pet.Comm = CommFlags.NoTell | CommFlags.NoShout | CommFlags.NoChannels;
        pet.Description += mark.Replace("%s", caster.Name, StringComparison.Ordinal);

        context.World.AddCharacter(pet);
        room.AddCharacter(pet);

        Followers.Add(context.For(pet), pet, caster);
        pet.Leader = caster;
        caster.Pet = pet;
        pet.Alignment = caster.Alignment;

        return pet;
    }

    /// <summary>
    /// Moves a container's contents to the floor of the room its holder is in, the
    /// <c>obj_from_obj</c> and <c>obj_to_room</c> pair at the end of <c>spell_resurrect</c>.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="container">Object being emptied.</param>
    /// <param name="caster">Character whose room receives the contents.</param>
    private static void Spill(in SpellContext context, GameObject container, Character caster)
    {
        if (caster.InRoom is not Room floor)
        {
            return;
        }

        List<GameObject> contents = [];

        for (GameObject? item = container.Contains; item is not null; item = item.NextContent)
        {
            contents.Add(item);
        }

        foreach (GameObject item in contents)
        {
            item.Detach();
            floor.AddObject(item);
        }
    }

    /// <summary>
    /// The mana ladder <c>spell_empower</c> uses for both the empower and the bound spell.
    /// </summary>
    /// <param name="caster">Caster, whose level and class pick the table column.</param>
    /// <param name="slot">Skill slot being costed.</param>
    /// <returns>The mana the source charges for it.</returns>
    private static int EmpowerMana(Character caster, int slot)
    {
        int required = SkillTable.LevelOf(slot, caster.Class);

        // The source tests this equality before dividing, because the divisor is the same
        // expression and would be zero.
        if (caster.Level + 2 == required)
        {
            return 50;
        }

        return Math.Max(SkillTable.MinimumManaOf(slot), 100 / (2 + caster.Level - required));
    }

    /// <summary>Case-insensitive replace of every occurrence, the <c>str_replace</c> port.</summary>
    /// <param name="text">Text to search.</param>
    /// <param name="from">What to replace.</param>
    /// <param name="to">What to replace it with.</param>
    /// <returns>The rewritten text.</returns>
    private static string ReplaceAll(string text, string from, string to) =>
        text.Replace(from, to, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Drops the trailing sentence a description ends with, which the source does by taking the
    /// last twelve characters off before appending a new one.
    /// </summary>
    /// <param name="text">Description text.</param>
    /// <returns>The description with its last twelve characters removed.</returns>
    private static string Shortened(string text) =>
        text.Length > DescriptionTail ? text[..^DescriptionTail] : "";
}
