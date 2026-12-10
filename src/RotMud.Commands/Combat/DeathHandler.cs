// Ported from RoT 1.4 (rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Money;
using RotMud.Commands.Progression;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Money;
using RotMud.Core.Progression;

namespace RotMud.Commands.Combat;

/// <summary>
/// The death tail of <c>damage</c>: the cry, the corpse, the loot, and <c>raw_kill</c>.
/// </summary>
internal sealed class DeathHandler
{
    private readonly Fight _fight;
    private readonly MudWorld _world;
    private readonly Random _random;

    internal DeathHandler(Fight fight, MudWorld world, Random random)
    {
        ArgumentNullException.ThrowIfNull(fight);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(random);

        _fight = fight;
        _world = world;
        _random = random;
    }

    /// <summary>
    /// Ends a life, the <c>raw_kill</c> port from <c>fight.c:2812</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    /// <remarks>
    /// A mobile leaves the world, which the reset counters see as one fewer live instance. A
    /// player is moved to their clan's death room with their vitals at one and their armour
    /// back to its starting value. Both drop what they carried first, which is the port's
    /// stand-in for a corpse.
    /// </remarks>
    public void RawKill(Character victim, Character? killer)
    {
        ArgumentNullException.ThrowIfNull(victim);

        DeathCry(victim);
        _fight.StopFighting(victim, true);
        Followers.Die(_fight.ContextFor(victim), victim);
        MakeCorpse(victim, killer);

        Room? deathRoom = victim.InRoom;

        if (victim.IsNpc)
        {
            // The prototype keeps the tally, so `mstat` can report how many of a kind have
            // died since the world loaded, which is what `pIndexData->killed` is for.
            if (victim.Prototype is MobileData prototype)
            {
                prototype.Killed++;
            }

            victim.LeaveRoom();
            _world.RemoveCharacter(victim);
            return;
        }

        victim.LeaveRoom();

        PlayerRace? race = RaceTable.At(victim.Race);
        victim.AffectedBy = race?.AffectedBy ?? AffectedBy.None;
        victim.ShieldedBy = race?.ShieldedBy ?? ShieldFlags.None;

        int[] armor = victim.ArmorClass;

        for (int index = 0; index < armor.Length; index++)
        {
            armor[index] = CombatMath.StartingArmor;
        }

        victim.Position = Positions.Resting;
        victim.Vitals.Hit = (short)Math.Max(1, (int)victim.Vitals.Hit);
        victim.Vitals.Mana = (short)Math.Max(1, (int)victim.Vitals.Mana);
        victim.Vitals.Move = (short)Math.Max(1, (int)victim.Vitals.Move);

        ClanData clan = ClanTable.At(victim.Clan);
        int hall = clan.Hall == ClanTable.AltarVnum && victim.Alignment < 0
            ? ClanTable.EvilAltarVnum
            : clan.Hall;

        Room? destination = _world.GetRoom(hall) ?? deathRoom;

        if (destination is not null)
        {
            victim.MoveToRoom(destination);
        }
    }


    /// <summary>
    /// The auto-loot, auto-gold, and auto-sacrifice tail of <c>damage</c>.
    /// </summary>
    /// <param name="actor">Killer, a player.</param>
    /// <param name="victim">Character that died, a mobile.</param>
    /// <remarks>
    /// These three flags save a player from typing the same three commands after every kill.
    /// The order matters: auto-loot takes everything, auto-gold takes only the coins and only
    /// when auto-loot is off, and auto-sacrifice burns the body unless auto-loot left treasure
    /// in it.
    /// </remarks>
    internal void AutoLoot(Character actor, Character victim)
    {
        if (!victim.IsNpc || actor.InRoom is not Room room)
        {
            return;
        }

        GameObject? corpse = ObjectSearch.FindInList(actor, room.Contents, "corpse");

        if (corpse is null)
        {
            return;
        }

        ulong flags = (ulong)actor.Act;
        bool autoLoot = (flags & (ulong)PlayerFlags.AutoLoot) != 0;
        bool autoGold = (flags & (ulong)PlayerFlags.AutoGold) != 0;
        bool autoSac = (flags & (ulong)PlayerFlags.AutoSac) != 0;

        if (autoLoot && corpse.Contains is not null)
        {
            GetCommand.Execute(_fight.ContextFor(actor), "all corpse");
        }

        if (autoGold && !autoLoot && corpse.Contains is not null)
        {
            GetCommand.Execute(_fight.ContextFor(actor), "all.gcash corpse");
        }

        if (!autoSac)
        {
            return;
        }

        if (autoLoot && corpse.Contains is not null)
        {
            return;
        }

        SacrificeCommand.Execute(_fight.ContextFor(actor), "corpse");
    }


    /// <summary>
    /// Turns a body into a corpse, the <c>make_corpse</c> port from <c>fight.c:2386</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that killed them, or null.</param>
    /// <remarks>
    /// <para>
    /// Everything the body carried moves into the corpse, with potions and scrolls given a
    /// decay timer, and a mobile's purse moves in whole while a player's is halved and only
    /// when the death was a clan kill. The corpse itself takes its name from the body, which
    /// is why an object needs per-instance text.
    /// </para>
    /// <para>
    /// A mobile with <c>ACT_NO_BODY</c> leaves no corpse. Its belongings drop where it fell,
    /// or vanish with it when it also carries <c>ACT_NB_DROP</c>.
    /// </para>
    /// <para>
    /// Stock marked <c>ITEM_INVENTORY</c> is destroyed rather than buried, and an object in the
    /// float slot never reaches the corpse: it falls to the floor, or evaporates when it also
    /// carries <c>ITEM_ROT_DEATH</c>.
    /// </para>
    /// </remarks>
    public void MakeCorpse(Character victim, Character? killer)
    {
        ArgumentNullException.ThrowIfNull(victim);

        Room? room = victim.InRoom;

        if (room is null)
        {
            return;
        }

        if (victim.IsNpc && (victim.Act & ActFlags.NoBody) != 0)
        {
            if ((victim.Act & ActFlags.NoBodyDrop) != 0)
            {
                MoveCarriedToRoom(victim, room);
            }

            return;
        }

        int vnum = victim.IsNpc ? ObjectVnums.CorpseNpc : ObjectVnums.CorpsePlayer;

        if (_world.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            // No corpse prototype in this world: the belongings simply fall where they fell.
            MoveCarriedToRoom(victim, room);
            return;
        }

        GameObject corpse = GameObject.FromPrototype(prototype);
        corpse.Timer = victim.IsNpc ? Roll.Range(_random, 3, 6) : Roll.Range(_random, 25, 40);
        corpse.Cost = 0;
        corpse.Level = victim.Level;

        string name = victim.IsNpc ? victim.ShortDescription : victim.Name;

        corpse.ShortDescription = Fill(corpse.ShortDescription, name);
        corpse.Description = Fill(corpse.Description, name);
        corpse.Keywords = Fill(corpse.Keywords, name);

        _world.AddGameObject(corpse);

        if (victim.IsNpc)
        {
            if (victim.Currency.Platinum > 0 || victim.Currency.Gold > 0 || victim.Currency.Silver > 0)
            {
                if (MoneyFactory.Create(_world, victim.Currency) is GameObject coins)
                {
                    _world.AddGameObject(coins);
                    corpse.AddContent(coins);
                }

                victim.Currency = Currency.Zero;
            }
        }
        else
        {
            victim.Act &= ~(ActFlags)PlayerFlags.CanLoot;
            corpse.Owner = victim.Name;

            if (ClanTable.IsClan(victim))
            {
                corpse.Killer = killer?.Name ?? "";

                Currency half = new(victim.Currency.Platinum / 2, victim.Currency.Gold / 2, victim.Currency.Silver / 2);

                if (half.Platinum > 0 || half.Gold > 0 || half.Silver > 0)
                {
                    if (MoneyFactory.Create(_world, half) is GameObject coins)
                    {
                        _world.AddGameObject(coins);
                        corpse.AddContent(coins);
                    }

                    victim.Currency -= half;
                }
            }
        }

        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;
            bool floating = item.WearLoc == WearSlots.Float;

            // The object leaves the body whatever happens to it next, so the slot it held is
            // cleared here rather than left on an object that now sits in a corpse.
            victim.SetWearLoc(item, WearSlots.None);

            if (item.ItemType == ItemTypes.Potion)
            {
                item.Timer = Roll.Range(_random, 500, 1000);
            }
            else if (item.ItemType == ItemTypes.Scroll)
            {
                item.Timer = Roll.Range(_random, 1000, 2500);
            }

            if ((item.ExtraFlags & ExtraFlags.RotDeath) != 0 && !floating)
            {
                item.Timer = Roll.Range(_random, 5, 10);
                item.ExtraFlags &= ~ExtraFlags.RotDeath;
            }

            item.ExtraFlags &= ~ExtraFlags.VisDeath;

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                // Stock the prototype hands out forever is not worth looting, so it is
                // destroyed rather than buried.
                item.Detach();
                _world.RemoveGameObject(item);
            }
            else if (floating)
            {
                Evaporate(victim, room, item);
            }
            else
            {
                corpse.AddContent(item);
            }

            item = next;
        }

        room.AddObject(corpse);
    }


    /// <summary>
    /// Handles a floating object at a death, the <c>WEAR_FLOAT</c> branch of <c>make_corpse</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <param name="room">Room the body fell in.</param>
    /// <param name="item">Floating object.</param>
    /// <remarks>
    /// A floating object never goes into the corpse, so it falls to the floor instead. One
    /// carrying <c>ITEM_ROT_DEATH</c> evaporates, and its contents are scattered first, which
    /// is the source's way of making a conjured weapon worthless to loot.
    /// </remarks>
    private void Evaporate(Character victim, Room room, GameObject item)
    {
        if ((item.ExtraFlags & ExtraFlags.RotDeath) == 0)
        {
            Act.Write(_fight.ContextFor(victim), "$p falls to the floor.", ActTarget.ToRoom, null, item);
            item.MoveToRoom(room);
            return;
        }

        CommandContext context = _fight.ContextFor(victim);

        if (item.Contains is not null)
        {
            Act.Write(
                context,
                "$p evaporates,scattering its contents.",
                ActTarget.ToRoom,
                null,
                item);

            GameObject? content = item.Contains;

            while (content is not null)
            {
                GameObject? nextContent = content.NextContent;
                content.MoveToRoom(room);
                content = nextContent;
            }
        }
        else
        {
            Act.Write(context, "$p evaporates.", ActTarget.ToRoom, null, item);
        }

        item.Detach();
        _world.RemoveGameObject(item);
    }


    /// <summary>
    /// The room's death cry, the <c>death_cry</c> port from <c>fight.c:2534</c>.
    /// </summary>
    /// <param name="victim">Character that died.</param>
    /// <remarks>
    /// <para>
    /// The line the room hears is picked from a table that depends on the body: a mobile with
    /// a body gets the full table, a player only past level nineteen, and everyone else hears
    /// the plain cry. The table often names a body part, which then lands on the floor as an
    /// object, and neighbouring rooms hear a muffled version. A part cut from a body that is
    /// not edible is reclassified as trash, which is why the item type is read and written on
    /// the instance rather than on the prototype.
    /// </para>
    /// </remarks>
    public void DeathCry(Character victim)
    {
        ArgumentNullException.ThrowIfNull(victim);

        CommandContext context = _fight.ContextFor(victim);

        ReadOnlySpan<char> message = "You hear $n's death cry.";
        int vnum = 0;

        bool rollTable = (victim.IsNpc && (victim.Act & ActFlags.NoBody) == 0)
            || (!victim.IsNpc && victim.Level > 19);

        if (rollTable)
        {
            (message, vnum) = BodyCry(victim, Roll.Bits(_random, 4));
        }

        Act.Write(context, message, ActTarget.ToRoom);

        if (vnum == 0 && (victim.Act & ActFlags.NoBody) == 0)
        {
            // A second roll decides whether a pool of blood appears under the body.
            int again = Roll.Bits(_random, 4);
            vnum = again % 2 == 1 ? ObjectVnums.Blood : 0;
        }

        if (vnum != 0)
        {
            DropBodyPart(victim, vnum);
        }

        ReadOnlySpan<char> cry = victim.IsNpc
            ? "You hear something's death cry."
            : "You hear someone's death cry.";

        if (victim.InRoom is not Room room)
        {
            return;
        }

        for (int door = 0; door < 6; door++)
        {
            if (room.Exits[door]?.ToRoom is not Room neighbour || ReferenceEquals(neighbour, room))
            {
                continue;
            }

            Act.WriteToRoom(context, neighbour, cry, ActTarget.ToRoom);
        }
    }

    private (string Message, int Vnum) BodyCry(Character victim, int roll) => roll switch
    {
        0 => ("$n hits the ground ... DEAD.", ObjectVnums.Blood),
        1 => ("$n splatters blood on your armor.", ObjectVnums.Blood),
        2 when HasPart(victim, PartFlags.Guts) => ("$n spills $s guts all over the floor.", ObjectVnums.Guts),
        3 when HasPart(victim, PartFlags.Head) => ("$n's severed head plops on the ground.", ObjectVnums.SeveredHead),
        4 when HasPart(victim, PartFlags.Heart) => ("$n's heart is torn from $s chest.", ObjectVnums.TornHeart),
        5 when HasPart(victim, PartFlags.Arms) => ("$n's arm is sliced from $s dead body.", ObjectVnums.SlicedArm),
        6 when HasPart(victim, PartFlags.Legs) => ("$n's leg is sliced from $s dead body.", ObjectVnums.SlicedLeg),
        7 when HasPart(victim, PartFlags.Brains) =>
            ("$n's head is shattered, and $s brains splash all over you.", ObjectVnums.Brains),
        8 or 9 => ("$n hits the ground ... DEAD.", ObjectVnums.Blood),
        10 when HasPart(victim, PartFlags.Head) => ("$n's severed head plops on the ground.", ObjectVnums.SeveredHead),
        11 when HasPart(victim, PartFlags.Heart) => ("$n's heart is torn from $s chest.", ObjectVnums.TornHeart),
        12 when HasPart(victim, PartFlags.Arms) => ("$n's arm is sliced from $s dead body.", ObjectVnums.SlicedArm),
        13 when HasPart(victim, PartFlags.Legs) => ("$n's leg is sliced from $s dead body.", ObjectVnums.SlicedLeg),
        14 when HasPart(victim, PartFlags.Brains) =>
            ("$n's head is shattered, and $s brains splash all over you.", ObjectVnums.Brains),
        _ => ("You hear $n's death cry.", 0),
    };

    private static bool HasPart(Character victim, PartFlags part) => (victim.Parts & part) != 0;

    private void DropBodyPart(Character victim, int vnum)
    {
        if (_world.GetObjectPrototype(vnum) is not ObjectData prototype || victim.InRoom is not Room room)
        {
            return;
        }

        GameObject part = GameObject.FromPrototype(prototype);
        string name = victim.IsNpc ? victim.ShortDescription : victim.Name;

        part.Timer = vnum == ObjectVnums.Blood
            ? Roll.Range(_random, 1, 4)
            : victim.IsNpc ? Roll.Range(_random, 4, 7) : Roll.Range(_random, 12, 18);

        part.ShortDescription = Fill(part.ShortDescription, name);
        part.Description = Fill(part.Description, name);
        part.Keywords = Fill(part.Keywords, name);
        part.Value[4] = victim.IsNpc ? 0 : 1;

        // A part cut from a poisonous body poisons whoever eats it, and one cut from something
        // that is not edible at all is only fit for the bin.
        if (part.ItemType == ItemTypes.Food)
        {
            if ((victim.Form & FormFlags.Poison) != 0)
            {
                part.Value[3] = 1;
            }
            else if ((victim.Form & FormFlags.Edible) == 0)
            {
                part.ItemType = ItemTypes.Trash;
            }
        }

        _world.AddGameObject(part);
        room.AddObject(part);
    }

    private void MoveCarriedToRoom(Character victim, Room room)
    {
        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (item.ItemType == ItemTypes.Potion)
            {
                item.Timer = Roll.Range(_random, 500, 1000);
            }
            else if (item.ItemType == ItemTypes.Scroll)
            {
                item.Timer = Roll.Range(_random, 1000, 2500);
            }

            if ((item.ExtraFlags & ExtraFlags.RotDeath) != 0)
            {
                item.Timer = Roll.Range(_random, 5, 10);
                item.ExtraFlags &= ~ExtraFlags.RotDeath;
            }

            item.ExtraFlags &= ~ExtraFlags.VisDeath;

            if ((item.ExtraFlags & ExtraFlags.Inventory) != 0)
            {
                item.Detach();
                _world.RemoveGameObject(item);
                item = next;
                continue;
            }

            item.MoveToRoom(room);
            item = next;
        }
    }

    private static string Fill(string template, string name)
    {
        int placeholder = template.IndexOf("%s", StringComparison.Ordinal);

        return placeholder < 0
            ? template
            : string.Concat(template[..placeholder], name, template[(placeholder + 2)..]);
    }

    private void DropCarried(Character victim)
    {
        Room? room = victim.InRoom;
        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (room is not null)
            {
                item.MoveToRoom(room);
            }
            else
            {
                item.Detach();
                _world.RemoveGameObject(item);
            }

            item = next;
        }
    }
}
