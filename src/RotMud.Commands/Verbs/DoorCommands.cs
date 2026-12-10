// Ported from RoT 1.4 (rot14-src/src/act_move.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The five door verbs from <c>act_move.c</c>: <c>do_open</c> (642), <c>do_close</c> (737),
/// <c>do_lock</c> (839), <c>do_unlock</c> (948), and <c>do_pick</c> (1065), with the
/// <c>find_door</c> (584) and <c>has_key</c> (824) helpers they share.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each verb tries an object first and a room exit second, and both halves have three cases.
/// An object is a portal (<c>ITEM_PORTAL</c>), which keeps its <c>EX_*</c> bits in
/// <c>value[1]</c> and its key vnum in <c>value[4]</c>, or a container or pit, which keeps its
/// <c>CONT_*</c> bits in <c>value[1]</c> and its key vnum in <c>value[2]</c>. An exit keeps its
/// bits in <see cref="Exit.Flags"/> and its key in <see cref="Exit.Key"/>, where a negative key
/// is ROT's way of saying the door has no lock at all.
/// </para>
/// <para>
/// A door has two sides, so opening, closing, locking, or unlocking one also moves the matching
/// exit in the room it leads to, but only when that exit points back. Opening and closing say so
/// on the far side; locking and unlocking only click, which is the source's own choice.
/// </para>
/// <para>
/// <c>pick</c> is the odd one out. It is the only verb here with a skill behind it, so it takes
/// the source's lag from <c>skill_table[gsn_pick_lock].beats</c>, refuses while a mobile five
/// levels above the picker stands in the room, and rolls the learned percentage before it looks
/// at anything. Its object and exit halves then differ from the others in one way worth naming:
/// an immortal skips the closed, no-lock, and pickproof refusals on a door, which is how a
/// builder opens what a player cannot.
/// </para>
/// <para>
/// None of the five touches a MobProg or a portal timer in the source, so the door verbs are
/// complete as they stand.
/// </para>
/// </remarks>
public static class DoorCommands
{
    /// <summary>Learning multiplier a lock or an already-open lock is worth, the source's two.</summary>
    private const int PickMultiplier = 2;

    /// <summary><c>gsn_pick_lock</c>.</summary>
    private static readonly int PickLock = SkillTable.Lookup("pick lock");

    /// <summary>Runs <c>open</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object or door to open.</param>
    public static void Open(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Open what?");
            return;
        }

        if (ObjectSearch.FindHere(actor, name) is GameObject item)
        {
            if (item.ItemType == ItemTypes.Portal)
            {
                ExitFlags bits = (ExitFlags)item.Value[1];

                if ((bits & ExitFlags.IsDoor) == 0)
                {
                    SendToCharacter.WriteLine(context, "You can't do that.");
                    return;
                }

                if ((bits & ExitFlags.Closed) == 0)
                {
                    SendToCharacter.WriteLine(context, "It's already open.");
                    return;
                }

                if ((bits & ExitFlags.Locked) != 0)
                {
                    SendToCharacter.WriteLine(context, "It's locked.");
                    return;
                }

                item.Value[1] = (int)(bits & ~ExitFlags.Closed);
                OpenObject(context, item);
                return;
            }

            if (item.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
            {
                SendToCharacter.WriteLine(context, "That's not a container.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closed) == 0)
            {
                SendToCharacter.WriteLine(context, "It's already open.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closeable) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't do that.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Locked) != 0)
            {
                SendToCharacter.WriteLine(context, "It's locked.");
                return;
            }

            item.Value[1] &= ~ContainerFlags.Closed;
            OpenObject(context, item);
            return;
        }

        int door = FindDoor(context, actor, name);

        if (door < 0 || actor.InRoom is not Room room || room.Exits[door] is not Exit exit)
        {
            return;
        }

        if ((exit.Flags & ExitFlags.Closed) == 0)
        {
            SendToCharacter.WriteLine(context, "It's already open.");
            return;
        }

        if ((exit.Flags & ExitFlags.Locked) != 0)
        {
            SendToCharacter.WriteLine(context, "It's locked.");
            return;
        }

        exit.Flags &= ~ExitFlags.Closed;
        Act.Write(context, "$n opens the $d.", ActTarget.ToRoom, text: exit.Prototype.Keywords);
        SendToCharacter.WriteLine(context, "Ok.");
        ReverseSide(context, actor, exit, door, ExitFlags.Closed, set: false, "The $d opens.");
    }

    /// <summary>Runs <c>close</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object or door to close.</param>
    public static void Close(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Close what?");
            return;
        }

        if (ObjectSearch.FindHere(actor, name) is GameObject item)
        {
            if (item.ItemType == ItemTypes.Portal)
            {
                ExitFlags bits = (ExitFlags)item.Value[1];

                if ((bits & ExitFlags.IsDoor) == 0 || (bits & ExitFlags.NoClose) != 0)
                {
                    SendToCharacter.WriteLine(context, "You can't do that.");
                    return;
                }

                if ((bits & ExitFlags.Closed) != 0)
                {
                    SendToCharacter.WriteLine(context, "It's already closed.");
                    return;
                }

                item.Value[1] = (int)(bits | ExitFlags.Closed);
                CloseObject(context, item);
                return;
            }

            if (item.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
            {
                SendToCharacter.WriteLine(context, "That's not a container.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closed) != 0)
            {
                SendToCharacter.WriteLine(context, "It's already closed.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closeable) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't do that.");
                return;
            }

            item.Value[1] |= ContainerFlags.Closed;
            CloseObject(context, item);
            return;
        }

        int door = FindDoor(context, actor, name);

        if (door < 0 || actor.InRoom is not Room room || room.Exits[door] is not Exit exit)
        {
            return;
        }

        if ((exit.Flags & ExitFlags.Closed) != 0)
        {
            SendToCharacter.WriteLine(context, "It's already closed.");
            return;
        }

        exit.Flags |= ExitFlags.Closed;
        Act.Write(context, "$n closes the $d.", ActTarget.ToRoom, text: exit.Prototype.Keywords);
        SendToCharacter.WriteLine(context, "Ok.");
        ReverseSide(context, actor, exit, door, ExitFlags.Closed, set: true, "The $d closes.");
    }

    /// <summary>Runs <c>lock</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object or door to lock.</param>
    public static void Lock(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Lock what?");
            return;
        }

        if (ObjectSearch.FindHere(actor, name) is GameObject item)
        {
            if (item.ItemType == ItemTypes.Portal)
            {
                ExitFlags bits = (ExitFlags)item.Value[1];

                if ((bits & ExitFlags.IsDoor) == 0 || (bits & ExitFlags.NoClose) != 0)
                {
                    SendToCharacter.WriteLine(context, "You can't do that.");
                    return;
                }

                if ((bits & ExitFlags.Closed) == 0)
                {
                    SendToCharacter.WriteLine(context, "It's not closed.");
                    return;
                }

                if (item.Value[4] < 0 || (bits & ExitFlags.NoLock) != 0)
                {
                    SendToCharacter.WriteLine(context, "It can't be locked.");
                    return;
                }

                if (!HasKey(actor, item.Value[4]))
                {
                    SendToCharacter.WriteLine(context, "You lack the key.");
                    return;
                }

                if ((bits & ExitFlags.Locked) != 0)
                {
                    SendToCharacter.WriteLine(context, "It's already locked.");
                    return;
                }

                item.Value[1] = (int)(bits | ExitFlags.Locked);
                LockObject(context, item, "lock");
                return;
            }

            if (item.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
            {
                SendToCharacter.WriteLine(context, "That's not a container.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closed) == 0)
            {
                SendToCharacter.WriteLine(context, "It's not closed.");
                return;
            }

            if (item.Value[2] < 0)
            {
                SendToCharacter.WriteLine(context, "It can't be locked.");
                return;
            }

            if (!HasKey(actor, item.Value[2]))
            {
                SendToCharacter.WriteLine(context, "You lack the key.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Locked) != 0)
            {
                SendToCharacter.WriteLine(context, "It's already locked.");
                return;
            }

            item.Value[1] |= ContainerFlags.Locked;
            LockObject(context, item, "lock");
            return;
        }

        int door = FindDoor(context, actor, name);

        if (door < 0 || actor.InRoom is not Room room || room.Exits[door] is not Exit exit)
        {
            return;
        }

        if ((exit.Flags & ExitFlags.Closed) == 0)
        {
            SendToCharacter.WriteLine(context, "It's not closed.");
            return;
        }

        if (exit.Key < 0)
        {
            SendToCharacter.WriteLine(context, "It can't be locked.");
            return;
        }

        if (!HasKey(actor, exit.Key))
        {
            SendToCharacter.WriteLine(context, "You lack the key.");
            return;
        }

        if ((exit.Flags & ExitFlags.Locked) != 0)
        {
            SendToCharacter.WriteLine(context, "It's already locked.");
            return;
        }

        exit.Flags |= ExitFlags.Locked;
        SendToCharacter.WriteLine(context, "*Click*");
        Act.Write(context, "$n locks the $d.", ActTarget.ToRoom, text: exit.Prototype.Keywords);
        ReverseSide(context, actor, exit, door, ExitFlags.Locked, set: true, message: null);
    }

    /// <summary>Runs <c>unlock</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object or door to unlock.</param>
    public static void Unlock(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Unlock what?");
            return;
        }

        if (ObjectSearch.FindHere(actor, name) is GameObject item)
        {
            if (item.ItemType == ItemTypes.Portal)
            {
                ExitFlags bits = (ExitFlags)item.Value[1];

                if ((bits & ExitFlags.IsDoor) == 0)
                {
                    SendToCharacter.WriteLine(context, "You can't do that.");
                    return;
                }

                if ((bits & ExitFlags.Closed) == 0)
                {
                    SendToCharacter.WriteLine(context, "It's not closed.");
                    return;
                }

                if (item.Value[4] < 0)
                {
                    SendToCharacter.WriteLine(context, "It can't be unlocked.");
                    return;
                }

                if (!HasKey(actor, item.Value[4]))
                {
                    SendToCharacter.WriteLine(context, "You lack the key.");
                    return;
                }

                if ((bits & ExitFlags.Locked) == 0)
                {
                    SendToCharacter.WriteLine(context, "It's already unlocked.");
                    return;
                }

                item.Value[1] = (int)(bits & ~ExitFlags.Locked);
                LockObject(context, item, "unlock");
                return;
            }

            if (item.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
            {
                SendToCharacter.WriteLine(context, "That's not a container.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Closed) == 0)
            {
                SendToCharacter.WriteLine(context, "It's not closed.");
                return;
            }

            if (item.Value[2] < 0)
            {
                SendToCharacter.WriteLine(context, "It can't be unlocked.");
                return;
            }

            if (!HasKey(actor, item.Value[2]))
            {
                SendToCharacter.WriteLine(context, "You lack the key.");
                return;
            }

            if ((item.Value[1] & ContainerFlags.Locked) == 0)
            {
                SendToCharacter.WriteLine(context, "It's already unlocked.");
                return;
            }

            item.Value[1] &= ~ContainerFlags.Locked;
            LockObject(context, item, "unlock");
            return;
        }

        int door = FindDoor(context, actor, name);

        if (door < 0 || actor.InRoom is not Room room || room.Exits[door] is not Exit exit)
        {
            return;
        }

        if ((exit.Flags & ExitFlags.Closed) == 0)
        {
            SendToCharacter.WriteLine(context, "It's not closed.");
            return;
        }

        if (exit.Key < 0)
        {
            SendToCharacter.WriteLine(context, "It can't be unlocked.");
            return;
        }

        if (!HasKey(actor, exit.Key))
        {
            SendToCharacter.WriteLine(context, "You lack the key.");
            return;
        }

        if ((exit.Flags & ExitFlags.Locked) == 0)
        {
            SendToCharacter.WriteLine(context, "It's already unlocked.");
            return;
        }

        exit.Flags &= ~ExitFlags.Locked;
        SendToCharacter.WriteLine(context, "*Click*");
        Act.Write(context, "$n unlocks the $d.", ActTarget.ToRoom, text: exit.Prototype.Keywords);
        ReverseSide(context, actor, exit, door, ExitFlags.Locked, set: false, message: null);
    }

    /// <summary>Runs <c>pick</c>, the <c>do_pick</c> port from <c>act_move.c:1065</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object or door whose lock is being picked.</param>
    public static void Pick(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Pick what?");
            return;
        }

        // The lag is charged before anything else, including a refusal, which is why a player who
        // picks at a wall still waits.
        actor.Wait = Math.Max(actor.Wait, SkillTable.BeatsOf(PickLock));

        for (Character? guard = actor.InRoom?.People; guard is not null; guard = guard.NextInRoom)
        {
            if (guard.IsNpc && guard.IsAwake && actor.Level + 5 < guard.Level)
            {
                Act.Write(context, "$N is standing too close to the lock.", ActTarget.ToChar, guard);
                return;
            }
        }

        if (!actor.IsNpc && Roll.Percent(context.Generator) > CombatMath.SkillPercent(actor, PickLock))
        {
            SendToCharacter.WriteLine(context, "You failed.");
            SkillImprove.Check(context, actor, PickLock, false, PickMultiplier);
            return;
        }

        if (ObjectSearch.FindHere(actor, name) is GameObject item)
        {
            if (item.ItemType == ItemTypes.Portal)
            {
                PickPortal(context, actor, item);
                return;
            }

            PickContainer(context, actor, item);
            return;
        }

        int door = FindDoor(context, actor, name);

        if (door < 0 || actor.InRoom is not Room room || room.Exits[door] is not Exit exit)
        {
            return;
        }

        bool immortal = Visibility.IsImmortal(actor);

        if ((exit.Flags & ExitFlags.Closed) == 0 && !immortal)
        {
            SendToCharacter.WriteLine(context, "It's not closed.");
            return;
        }

        if (exit.Key < 0 && !immortal)
        {
            SendToCharacter.WriteLine(context, "It can't be picked.");
            return;
        }

        if ((exit.Flags & ExitFlags.Locked) == 0)
        {
            SendToCharacter.WriteLine(context, "It's already unlocked.");
            return;
        }

        if ((exit.Flags & ExitFlags.PickProof) != 0 && !immortal)
        {
            SendToCharacter.WriteLine(context, "You failed.");
            return;
        }

        exit.Flags &= ~ExitFlags.Locked;
        SendToCharacter.WriteLine(context, "*Click*");
        Act.Write(context, "$n picks the $d.", ActTarget.ToRoom, text: exit.Prototype.Keywords);
        SkillImprove.Check(context, actor, PickLock, true, PickMultiplier);
        ReverseSide(context, actor, exit, door, ExitFlags.Locked, set: false, message: null);
    }

    /// <summary>The portal half of <c>pick</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character picking.</param>
    /// <param name="item">Portal whose lock is being picked.</param>
    /// <remarks>
    /// The source never asks whether the portal is already unlocked here, so picking an open
    /// portal's lock succeeds and says so. Kept, because a player who picks a door twice should
    /// get the same cheer either way.
    /// </remarks>
    private static void PickPortal(in CommandContext context, Character actor, GameObject item)
    {
        ExitFlags bits = (ExitFlags)item.Value[1];

        if ((bits & ExitFlags.IsDoor) == 0)
        {
            SendToCharacter.WriteLine(context, "You can't do that.");
            return;
        }

        if ((bits & ExitFlags.Closed) == 0)
        {
            SendToCharacter.WriteLine(context, "It's not closed.");
            return;
        }

        if (item.Value[4] < 0)
        {
            SendToCharacter.WriteLine(context, "It can't be unlocked.");
            return;
        }

        if ((bits & ExitFlags.PickProof) != 0)
        {
            SendToCharacter.WriteLine(context, "You failed.");
            return;
        }

        item.Value[1] = (int)(bits & ~ExitFlags.Locked);
        Act.Write(context, "You pick the lock on $p.", ActTarget.ToChar, item: item);
        Act.Write(context, "$n picks the lock on $p.", ActTarget.ToRoom, item: item);
        SkillImprove.Check(context, actor, PickLock, true, PickMultiplier);
    }

    /// <summary>The container and pit half of <c>pick</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character picking.</param>
    /// <param name="item">Object whose lock is being picked.</param>
    private static void PickContainer(in CommandContext context, Character actor, GameObject item)
    {
        if (item.ItemType is not (ItemTypes.Container or ItemTypes.Pit))
        {
            SendToCharacter.WriteLine(context, "That's not a container.");
            return;
        }

        if ((item.Value[1] & ContainerFlags.Closed) == 0)
        {
            SendToCharacter.WriteLine(context, "It's not closed.");
            return;
        }

        if (item.Value[2] < 0)
        {
            SendToCharacter.WriteLine(context, "It can't be unlocked.");
            return;
        }

        if ((item.Value[1] & ContainerFlags.Locked) == 0)
        {
            SendToCharacter.WriteLine(context, "It's already unlocked.");
            return;
        }

        if ((item.Value[1] & ContainerFlags.Pickproof) != 0)
        {
            SendToCharacter.WriteLine(context, "You failed.");
            return;
        }

        item.Value[1] &= ~ContainerFlags.Locked;
        Act.Write(context, "You pick the lock on $p.", ActTarget.ToChar, item: item);
        Act.Write(context, "$n picks the lock on $p.", ActTarget.ToRoom, item: item);
        SkillImprove.Check(context, actor, PickLock, true, PickMultiplier);
    }

    /// <summary>
    /// Resolves the argument to a room exit slot, the <c>find_door</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="argument">Direction or door keyword.</param>
    /// <returns>The exit slot from 0 to 11, or -1 after writing the refusal.</returns>
    /// <remarks>
    /// A direction word names its slot outright, with an evil-aligned character preferring the
    /// underground slot six places later when one exists. Anything else is a keyword search over
    /// the six standard slots, tried in dark first for an evil-aligned character, and each slot
    /// must be a door: a plain passage answers <c>You can't do that.</c>
    /// </remarks>
    private static int FindDoor(in CommandContext context, Character actor, ReadOnlySpan<char> argument)
    {
        if (actor.InRoom is not Room room)
        {
            return -1;
        }

        int slot = DirectionSlot(argument);

        if (slot >= 0)
        {
            int door = slot;

            if (actor.Alignment < 0 && room.Exits[door + 6] is not null)
            {
                door += 6;
            }

            if (room.Exits[door] is not Exit exit)
            {
                Act.Write(context, "I see no door $T here.", ActTarget.ToChar, text: argument);
                return -1;
            }

            if ((exit.Flags & ExitFlags.IsDoor) == 0)
            {
                SendToCharacter.WriteLine(context, "You can't do that.");
                return -1;
            }

            return door;
        }

        for (int door = 0; door <= 5; door++)
        {
            if (actor.Alignment < 0
                && room.Exits[door + 6] is Exit dark
                && (dark.Flags & ExitFlags.IsDoor) != 0
                && KeywordResolver.IsName(argument, dark.Prototype.Keywords))
            {
                return door + 6;
            }

            if (room.Exits[door] is Exit plain
                && (plain.Flags & ExitFlags.IsDoor) != 0
                && KeywordResolver.IsName(argument, plain.Prototype.Keywords))
            {
                return door;
            }
        }

        Act.Write(context, "I see no $T here.", ActTarget.ToChar, text: argument);
        return -1;
    }

    /// <summary>Maps a direction word to its exit slot, the head of <c>find_door</c>.</summary>
    /// <param name="word">Word the player typed.</param>
    /// <returns>The slot from 0 to 5, or -1 when the word is not a direction.</returns>
    private static int DirectionSlot(ReadOnlySpan<char> word)
    {
        if (word.Equals("n", StringComparison.OrdinalIgnoreCase)
            || word.Equals("north", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.North;
        }

        if (word.Equals("e", StringComparison.OrdinalIgnoreCase)
            || word.Equals("east", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.East;
        }

        if (word.Equals("s", StringComparison.OrdinalIgnoreCase)
            || word.Equals("south", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.South;
        }

        if (word.Equals("w", StringComparison.OrdinalIgnoreCase)
            || word.Equals("west", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.West;
        }

        if (word.Equals("u", StringComparison.OrdinalIgnoreCase)
            || word.Equals("up", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.Up;
        }

        if (word.Equals("d", StringComparison.OrdinalIgnoreCase)
            || word.Equals("down", StringComparison.OrdinalIgnoreCase))
        {
            return Directions.Down;
        }

        return -1;
    }

    /// <summary>Whether the character carries an object with a given vnum, the <c>has_key</c> port.</summary>
    /// <param name="actor">Character to search.</param>
    /// <param name="key">Key vnum.</param>
    /// <returns>Whether the key is in the character's inventory.</returns>
    private static bool HasKey(Character actor, int key)
    {
        for (GameObject? item = actor.Carrying; item is not null; item = item.NextContent)
        {
            if (item.Prototype.Vnum == key)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves the exit that faces back from the destination room, the block each of the four verbs
    /// ends with.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="actor">Character acting.</param>
    /// <param name="exit">Exit that was changed.</param>
    /// <param name="door">Slot of that exit.</param>
    /// <param name="bit">Bit to set or clear on the far side.</param>
    /// <param name="set">Whether to set the bit rather than clear it.</param>
    /// <param name="message">Line the far side reads, or null for the silent lock and unlock.</param>
    private static void ReverseSide(
        in CommandContext context,
        Character actor,
        Exit exit,
        int door,
        ExitFlags bit,
        bool set,
        string? message)
    {
        if (exit.ToRoom is not Room toRoom)
        {
            return;
        }

        int reverse = Directions.Reverse(door);

        if (reverse < 0 || toRoom.Exits[reverse] is not Exit back)
        {
            return;
        }

        if (!ReferenceEquals(back.ToRoom, actor.InRoom))
        {
            return;
        }

        back.Flags = set ? back.Flags | bit : back.Flags & ~bit;

        if (message is null)
        {
            return;
        }

        for (Character? occupant = toRoom.People; occupant is not null; occupant = occupant.NextInRoom)
        {
            Act.Write(context.For(occupant), message, ActTarget.ToChar, text: back.Prototype.Keywords);
        }
    }

    /// <summary>Writes the two <c>open</c> lines for an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object that was opened.</param>
    private static void OpenObject(in CommandContext context, GameObject item)
    {
        Act.Write(context, "You open $p.", ActTarget.ToChar, item: item);
        Act.Write(context, "$n opens $p.", ActTarget.ToRoom, item: item);
    }

    /// <summary>Writes the two <c>close</c> lines for an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object that was closed.</param>
    private static void CloseObject(in CommandContext context, GameObject item)
    {
        Act.Write(context, "You close $p.", ActTarget.ToChar, item: item);
        Act.Write(context, "$n closes $p.", ActTarget.ToRoom, item: item);
    }

    /// <summary>Writes the two lines for locking or unlocking an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object that was locked or unlocked.</param>
    /// <param name="verb">Either <c>lock</c> or <c>unlock</c>.</param>
    private static void LockObject(in CommandContext context, GameObject item, string verb)
    {
        Act.Write(context, $"You {verb} $p.", ActTarget.ToChar, item: item);
        Act.Write(context, $"$n {verb}s $p.", ActTarget.ToRoom, item: item);
    }
}
