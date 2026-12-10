// Ported from RoT 1.4 (rot14-src/src/magic.c, rot14-src/src/magic2.c, rot14-src/src/act_enter.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Magic;
using Talk = RotMud.Commands.Comm.Comm;

namespace RotMud.Commands.Spells;

/// <summary>
/// The travel spells: <c>pass door</c>, <c>word of recall</c>, <c>teleport</c>, <c>summon</c>,
/// <c>portal</c>, <c>nexus</c>, and <c>locate object</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These are the spells that move a character rather than change them, and they are the first in
/// the port that need to find somebody anywhere in the world instead of in the room, so they read
/// the name the player typed from <see cref="SpellContext.Argument"/> rather than a resolved
/// victim.
/// </para>
/// <para>
/// The three rows of the same idea that were left to the last milestone, <c>transport</c>,
/// <c>conjure</c>, and <c>floating disc</c>, live in <c>Spells.Uncategorized.cs</c>.
/// </para>
/// </remarks>
public static partial class Spells
{
    /// <summary>How far a portal's destination may sit above the caster's own level.</summary>
    private const int PortalLevelMargin = 3;

    /// <summary>Runs <c>spell_pass_door</c> from <c>magic.c:4141</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The affect itself is all this needs: movement already lets a character through a closed
    /// door when it is set, and still stops at a door flagged no-pass.
    /// </remarks>
    public static void PassDoor(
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

        if ((victim.AffectedBy & AffectedBy.PassDoor) != 0)
        {
            if (ReferenceEquals(victim, caster))
            {
                SendToCharacter.WriteLine(context.For(caster), "You are already out of phase.");
            }
            else
            {
                Act.Write(context.For(caster), "$N is already shifted out of phase.", ActTarget.ToChar, victim);
            }

            return;
        }

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = skill,
            Level = level,
            Duration = Roll.Fuzzy(context.Random, level / 4),
            Location = ApplyLocations.None,
            Modifier = 0,
            BitVector = (ulong)AffectedBy.PassDoor,
        });

        Act.Write(context.For(victim), "$n turns translucent.", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context.For(victim), "You turn translucent.");
    }

    /// <summary>Runs <c>spell_word_of_recall</c> from <c>magic.c:4889</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The destination is chosen from the caster's alignment, not the victim's, and the movement
    /// cost is paid by the caster. Both are the source's own behaviour.
    /// </remarks>
    public static void WordOfRecall(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = level;
        _ = target;

        if (victim is null || victim.IsNpc)
        {
            return;
        }

        Room? location = context.World.GetRoom(
            caster.Alignment < 0 ? RoomVnums.TempleEvil : RoomVnums.Temple);

        if (location is null)
        {
            SendToCharacter.WriteLine(context.For(victim), "You are completely lost.");
            return;
        }

        if (victim.InRoom is null
            || (victim.InRoom.Flags & RoomFlags.NoRecall) != 0
            || (victim.AffectedBy & AffectedBy.Curse) != 0)
        {
            SendToCharacter.WriteLine(context.For(victim), "Spell failed.");
            return;
        }

        if (victim.Fighting is not null)
        {
            context.Fight.StopFighting(victim, true);
        }

        caster.Vitals.Move = (short)(caster.Vitals.Move / 2);
        Travel(context, victim, location, "$n disappears.", "$n appears in the room.");
    }

    /// <summary>Runs <c>spell_teleport</c> from <c>magic.c:4809</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Target.</param>
    /// <param name="target">Unused.</param>
    public static void Teleport(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        if (victim is null)
        {
            return;
        }

        bool other = !ReferenceEquals(victim, caster);

        if (victim.InRoom is null
            || (victim.InRoom.Flags & RoomFlags.NoRecall) != 0
            || (other && (victim.Immunity & ImmunityFlags.Summon) != 0)
            || (!caster.IsNpc && victim.Fighting is not null)
            || (other && SpellSave.SavesSpell(level - 5, victim, DamageClass.Other, context.Random)))
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        if (RandomRooms.Draw(context.World, victim, context.Random) is not Room room)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        if (other)
        {
            SendToCharacter.WriteLine(context.For(victim), "You have been teleported!");
        }

        Travel(context, victim, room, "$n vanishes!", "$n slowly fades into existence.");
    }

    /// <summary>Runs <c>spell_summon</c> from <c>magic.c:4764</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the target comes from <see cref="SpellContext.Argument"/>.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// The longest refusal list of any spell: a safe, private, solitary, or no-recall room at
    /// either end, an aggressive or shopkeeping monster, a player who has refused summons, a
    /// victim already fighting, and a clan that may not be dragged into another's war.
    /// </remarks>
    public static void Summon(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        Character? found = victim ?? Talk.FindWorld(context.For(caster), caster, context.Argument);

        if (found is null
            || ReferenceEquals(found, caster)
            || found.InRoom is null
            || caster.InRoom is null
            || (caster.InRoom.Flags & RoomFlags.Safe) != 0
            || (found.InRoom.Flags & (RoomFlags.Safe | RoomFlags.Private | RoomFlags.Solitary | RoomFlags.NoRecall)) != 0
            || (found.IsNpc && (found.Act & ActFlags.Aggressive) != 0)
            || found.Level >= level + PortalLevelMargin
            || ClanRefusal(caster, found)
            || (!found.IsNpc && found.Level >= Levels.Immortal)
            || found.Fighting is not null
            || (found.IsNpc && (found.Immunity & ImmunityFlags.Summon) != 0)
            || (found.IsNpc && found.Prototype is MobileData shop && context.World.GetShop(shop.Vnum) is not null)
            || (!found.IsNpc && (found.Act & (ActFlags)PlayerFlags.NoSummon) != 0)
            || (found.IsNpc && SpellSave.SavesSpell(level, found, DamageClass.Other, context.Random)))
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        Act.Write(context.For(found), "$n disappears suddenly.", ActTarget.ToRoom);
        Travel(context, found, caster.InRoom, null, "$n arrives suddenly.");
        Act.Write(context.For(caster), "$n has summoned you!", ActTarget.ToVictim, found);
    }

    /// <summary>Runs <c>spell_portal</c> from <c>magic2.c:97</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the target comes from <see cref="SpellContext.Argument"/>.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// A one-way gate into the target's room, raised for <c>2 + level / 25</c> ticks and paid for
    /// with a warp stone held in the caster's hand. An immortal needs no stone, and a stone that
    /// is held is consumed whether the gate needs it or not.
    /// </remarks>
    public static void Portal(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        Character? found = victim ?? Talk.FindWorld(context.For(caster), caster, context.Argument);

        if (found is null
            || ReferenceEquals(found, caster)
            || found.InRoom is null
            || caster.InRoom is null
            || !Visibility.CanSeeRoom(caster, found.InRoom)
            || (found.InRoom.Flags & (RoomFlags.Safe | RoomFlags.Private | RoomFlags.Solitary | RoomFlags.NoRecall)) != 0
            || (caster.InRoom.Flags & RoomFlags.NoRecall) != 0
            || found.Level >= level + PortalLevelMargin
            || (!found.IsNpc && found.Level >= Levels.Hero)
            || (found.IsNpc && (found.Immunity & ImmunityFlags.Summon) != 0)
            || (found.IsNpc && SpellSave.SavesSpell(level, found, DamageClass.None, context.Random))
            || ClanRefusal(caster, found))
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        if (!ConsumeWarpStone(context, caster, ItemTypes.WarpStone))
        {
            return;
        }

        RaisePortal(context, caster, caster.InRoom, found.InRoom.Vnum, 2 + (level / 25));
    }

    /// <summary>Runs <c>spell_nexus</c> from <c>magic2.c:147</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused; the target comes from <see cref="SpellContext.Argument"/>.</param>
    /// <param name="target">Unused.</param>
    /// <remarks>
    /// Two gates rather than one, pointing at each other, so the pair is a way home as well as a
    /// way there. Both rooms are held to the same refusals, and a target in the caster's own room
    /// gets the first gate only.
    /// </remarks>
    public static void Nexus(
        in SpellContext context,
        int skill,
        int level,
        Character caster,
        Character? victim,
        GameObject? target)
    {
        _ = skill;
        _ = target;

        Character? found = victim ?? Talk.FindWorld(context.For(caster), caster, context.Argument);

        if (found is null
            || ReferenceEquals(found, caster)
            || found.InRoom is null
            || caster.InRoom is null
            || !Visibility.CanSeeRoom(caster, found.InRoom)
            || !Visibility.CanSeeRoom(caster, caster.InRoom)
            || (found.InRoom.Flags & (RoomFlags.Safe | RoomFlags.Private | RoomFlags.Solitary | RoomFlags.NoRecall)) != 0
            || (caster.InRoom.Flags & (RoomFlags.Safe | RoomFlags.NoRecall)) != 0
            || found.Level >= level + PortalLevelMargin
            || (!found.IsNpc && found.Level >= Levels.Hero)
            || (found.IsNpc && (found.Immunity & ImmunityFlags.Summon) != 0)
            || (found.IsNpc && SpellSave.SavesSpell(level, found, DamageClass.None, context.Random))
            || ClanRefusal(caster, found))
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        if (!ConsumeWarpStone(context, caster, ItemTypes.WarpStone))
        {
            return;
        }

        Room from = caster.InRoom;
        Room to = found.InRoom;
        int ticks = 1 + (level / 10);

        RaisePortal(context, caster, from, to.Vnum, ticks);

        if (ReferenceEquals(to, from))
        {
            return;
        }

        RaisePortal(context, caster, to, from.Vnum, ticks, announceTo: to.People);
    }

    /// <summary>Runs <c>spell_locate_object</c> from <c>magic.c:3987</c>.</summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="skill">Skill slot.</param>
    /// <param name="level">Cast level.</param>
    /// <param name="caster">Character casting; never null.</param>
    /// <param name="victim">Unused.</param>
    /// <param name="target">Unused; the keyword comes from <see cref="SpellContext.Argument"/>.</param>
    /// <remarks>
    /// Every object in the world is offered two percentage rolls, so a low-level casting reports
    /// less than a high one. What it reports is the outermost container an object sits in, which
    /// is why a sword in a bag in a shop announces the shopkeeper rather than the bag.
    /// </remarks>
    public static void LocateObject(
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

        ReadOnlySpan<char> name = context.Argument.AsSpan();
        int maximum = caster.IsImmortal ? 200 : 2 * level;
        int number = 0;
        bool found = false;

        foreach (GameObject item in context.World.GameObjects)
        {
            if (!Visibility.CanSeeObject(caster, item)
                || !KeywordResolver.IsName(name, item.Prototype.Name)
                || (item.ExtraFlags & ExtraFlags.NoLocate) != 0
                || Roll.Percent(context.Random) > 2 * level
                || caster.Level < item.Level)
            {
                continue;
            }

            found = true;
            number++;

            GameObject outer = item;

            while (outer.InObject is not null)
            {
                outer = outer.InObject;
            }

            if (outer.CarriedBy is Character carrier && Visibility.CanSee(caster, carrier, context.World))
            {
                SendToCharacter.WriteLine(context.For(caster), $"one is carried by {SendToCharacter.Pers(carrier)}");
            }
            else if (caster.IsImmortal && outer.InRoom is not null)
            {
                SendToCharacter.WriteLine(
                    context.For(caster),
                    $"one is in {outer.InRoom.Name} [Room {outer.InRoom.Vnum}]");
            }
            else
            {
                SendToCharacter.WriteLine(
                    context.For(caster),
                    $"one is in {(outer.InRoom is null ? "somewhere" : outer.InRoom.Name)}");
            }

            if (number >= maximum)
            {
                break;
            }
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context.For(caster), "Nothing like that in heaven or earth.");
        }
    }

    /// <summary>
    /// The clan half of every travel refusal: one clan may not reach into another's war, and an
    /// independent clan is nobody's ally.
    /// </summary>
    /// <param name="caster">Character casting.</param>
    /// <param name="victim">Character the spell is aimed at.</param>
    /// <returns>Whether the spell must be refused.</returns>
    private static bool ClanRefusal(Character caster, Character victim)
    {
        if (!ClanTable.IsClan(caster) || !ClanTable.IsClan(victim))
        {
            return false;
        }

        bool hostile = !ClanTable.IsSameClan(caster, victim)
            && ClanTable.IsPlayerKill(caster)
            && ClanTable.IsPlayerKill(victim);

        return hostile || ClanTable.At(victim.Clan).Independent;
    }

    /// <summary>
    /// Moves a character and its arrival and departure lines, the shape all four moves share.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="character">Character moving.</param>
    /// <param name="destination">Room being entered.</param>
    /// <param name="departure">Line for the room being left, or null to skip it.</param>
    /// <param name="arrival">Line for the room being entered.</param>
    private static void Travel(
        in SpellContext context,
        Character character,
        Room destination,
        string? departure,
        string arrival)
    {
        CommandContext messages = context.For(character);

        if (departure is not null)
        {
            Act.Write(messages, departure, ActTarget.ToRoom);
        }

        character.LeaveRoom();
        destination.AddCharacter(character);
        Act.Write(messages, arrival, ActTarget.ToRoom);

        LookCommand.Execute(context.For(character), "auto");
    }

    /// <summary>
    /// Takes the component a gate needs, the <c>WEAR_HOLD</c> block both gate spells share.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting.</param>
    /// <param name="itemType">Item type the spell demands.</param>
    /// <returns>Whether the spell may continue.</returns>
    private static bool ConsumeWarpStone(in SpellContext context, Character caster, int itemType)
    {
        GameObject? stone = caster.GetEquipment(WearSlots.Hold);

        if (!caster.IsImmortal && (stone is null || stone.ItemType != itemType))
        {
            SendToCharacter.WriteLine(context.For(caster), "You lack the proper component for this spell.");
            return false;
        }

        if (stone is null || stone.ItemType != itemType)
        {
            return true;
        }

        Act.Write(context.For(caster), "You draw upon the power of $p.", ActTarget.ToChar, null, stone);
        Act.Write(context.For(caster), "It flares brightly and vanishes!", ActTarget.ToChar, null, stone);
        Extract(context.World, caster, stone);
        return true;
    }

    /// <summary>
    /// Raises one gate in a room, the object half of <c>spell_portal</c> and <c>spell_nexus</c>.
    /// </summary>
    /// <param name="context">Ambient state.</param>
    /// <param name="caster">Character casting.</param>
    /// <param name="room">Room the gate appears in.</param>
    /// <param name="destination">Vnum the gate leads to.</param>
    /// <param name="ticks">How long the gate lasts.</param>
    /// <param name="announceTo">Character whose point of view the room lines use.</param>
    private static void RaisePortal(
        in SpellContext context,
        Character caster,
        Room room,
        int destination,
        int ticks,
        Character? announceTo = null)
    {
        if (context.World.GetObjectPrototype(ObjectVnums.Portal) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context.For(caster), "You failed.");
            return;
        }

        GameObject portal = GameObject.FromPrototype(prototype);
        portal.Timer = ticks;
        portal.Value[3] = destination;
        context.World.AddGameObject(portal);
        room.AddObject(portal);

        Character viewer = announceTo ?? caster;

        Act.Write(context.For(viewer), "$p rises up from the ground.", ActTarget.ToRoom, null, portal);
        Act.Write(context.For(viewer), "$p rises up before you.", ActTarget.ToChar, null, portal);
    }
}
