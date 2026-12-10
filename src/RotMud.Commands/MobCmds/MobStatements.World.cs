// Ported from RoT 1.4 (rot14-src/src/mob_cmds.c, the do_mp* statement bodies).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Spells;
using RotMud.Commands.Verbs;
using RotMud.Core.Combat;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.MobCmds;

/// <summary>
/// The <c>mob_interpret</c> statements: everything a MobProg may do that an ordinary command may
/// not, plus the two staff inspectors.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each body keeps the source's refusal order and its silence: most of these answer nothing at
/// all when the argument is wrong, because a MobProg author is expected to have checked first.
/// The malformed cases the C logs as a bug stay silent here, since the port has no bug file on
/// the pulse thread and a builder never sees the line either way.
/// </para>
/// <para>
/// <c>mob call</c> is the one statement that needs more than the command context: it re-enters
/// the program engine, which lives in <c>RotMud.Scripting</c> behind the runtime the host built.
/// It is therefore the only statement that takes the runtime, and a builder who types
/// <c>mob call</c> from the command line reaches the source's invalid-program branch and does
/// nothing.
/// </para>
/// </remarks>
public static partial class MobStatements
{
    /// <summary>Destroys a carried, worn, or listed object, the <c>do_mpjunk</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, or <c>all</c>.</param>
    public static void Junk(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            return;
        }

        if (!ObjectSearch.IsAll(word, out ReadOnlySpan<char> keyword))
        {
            if (ObjectSearch.FindWorn(character, word) is GameObject worn)
            {
                character.Unwear(worn);
                Destroy(context, worn);
                return;
            }

            if (ObjectSearch.FindCarried(character, word) is not GameObject carried)
            {
                return;
            }

            Destroy(context, carried);
            return;
        }

        GameObject? item = character.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (keyword.IsEmpty || KeywordResolver.IsName(keyword, item.Keywords))
            {
                if (item.WearLoc != WearSlots.None)
                {
                    character.Unwear(item);
                }

                Destroy(context, item);
            }

            item = next;
        }
    }

    /// <summary>Loads a mobile prototype into the room, the <c>do_mpmload</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile vnum.</param>
    public static void LoadMobile(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (character.InRoom is not Room room || word.IsEmpty || !MobProgRuntime.IsNumber(word))
        {
            return;
        }

        if (context.World.GetMobilePrototype((int)MobProgRuntime.ParseNumber(word)) is not MobileData prototype)
        {
            return;
        }

        Character mobile = Character.FromPrototype(prototype, context.World.NewCharacterId(), context.Generator);

        context.World.AddCharacter(mobile);
        room.AddCharacter(mobile);
    }

    /// <summary>Loads an object prototype, the <c>do_mpoload</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum, an optional level, and an optional <c>R</c> or <c>W</c>.</param>
    public static void LoadObject(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> vnumWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> levelWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> flagWord);
        ReadOnlySpan<char> flag = ArgumentReader.Word(flagWord, out _);

        if (vnumWord.IsEmpty || !MobProgRuntime.IsNumber(vnumWord))
        {
            return;
        }

        int level;

        if (levelWord.IsEmpty)
        {
            level = TrustResolver.Resolve(character);
        }
        else
        {
            if (!MobProgRuntime.IsNumber(levelWord))
            {
                return;
            }

            level = (int)MobProgRuntime.ParseNumber(levelWord);

            if (level < 0 || level > TrustResolver.Resolve(character))
            {
                return;
            }
        }

        bool toRoom = !flag.IsEmpty && (flag[0] is 'R' or 'r');
        bool forceWear = !flag.IsEmpty && (flag[0] is 'W' or 'w');

        if (context.World.GetObjectPrototype((int)MobProgRuntime.ParseNumber(vnumWord)) is not ObjectData prototype)
        {
            return;
        }

        GameObject item = GameObject.Create(prototype, level);
        context.World.AddGameObject(item);

        if ((forceWear || !toRoom) && item.IsTakeable)
        {
            character.AddCarried(item);

            if (forceWear)
            {
                WearCommand.Wear(context, item);
            }

            return;
        }

        if (character.InRoom is Room room)
        {
            item.MoveToRoom(room);
        }
    }

    /// <summary>Destroys mobiles and objects in the room, the <c>do_mppurge</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional target name.</param>
    public static void Purge(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (character.InRoom is not Room room)
        {
            return;
        }

        if (word.IsEmpty)
        {
            Character? occupant = room.People;

            while (occupant is not null)
            {
                Character? next = occupant.NextInRoom;

                if (occupant.IsNpc
                    && !ReferenceEquals(occupant, character)
                    && (occupant.Act & ActFlags.NoPurge) == 0)
                {
                    Remove(context, occupant);
                }

                occupant = next;
            }

            GameObject? item = room.Contents;

            while (item is not null)
            {
                GameObject? next = item.NextContent;

                if ((item.ExtraFlags & ExtraFlags.NoPurge) == 0)
                {
                    Destroy(context, item);
                }

                item = next;
            }

            return;
        }

        if (Target(context, word) is Character victim)
        {
            if (!victim.IsNpc)
            {
                return;
            }

            Remove(context, victim);
            return;
        }

        if (ObjectSearch.FindHere(character, word) is GameObject found)
        {
            Destroy(context, found);
        }
    }

    /// <summary>Moves the mobile to a location, the <c>do_mpgoto</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room vnum or name.</param>
    public static void Goto(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            return;
        }

        if (Location(context, word) is not Room destination)
        {
            return;
        }

        if (character.Fighting is not null)
        {
            Fight(context).StopFighting(character, true);
        }

        character.LeaveRoom();
        destination.AddCharacter(character);
    }

    /// <summary>Runs a command in another room, the <c>do_mpat</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room vnum or name, then the command.</param>
    public static void At(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        if (Location(context, word) is not Room destination)
        {
            return;
        }

        Room? original = character.InRoom;
        GameObject? furniture = character.On;

        character.LeaveRoom();
        destination.AddCharacter(character);

        new Interpreter().Execute(context, rest);

        // "at 3001 quit" is the case the source checks for: the character may be gone.
        if (InWorld(context.World, character))
        {
            character.LeaveRoom();

            if (original is not null)
            {
                original.AddCharacter(character);
            }

            character.On = furniture;
        }
    }

    /// <summary>Moves people anywhere in the world, the <c>do_mptransfer</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, or <c>all</c>, then an optional location.</param>
    public static void Transfer(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> where = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty)
        {
            return;
        }

        if (name.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            Character? occupant = character.InRoom?.People;

            while (occupant is not null)
            {
                Character? next = occupant.NextInRoom;

                if (!occupant.IsNpc)
                {
                    TransferOne(context, occupant, where);
                }

                occupant = next;
            }

            return;
        }

        Room? destination;

        if (where.IsEmpty)
        {
            destination = character.InRoom;
        }
        else
        {
            destination = Location(context, where);

            if (destination is null || Visibility.RoomIsPrivate(character, destination))
            {
                return;
            }
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim
            || victim.InRoom is null
            || destination is null)
        {
            return;
        }

        Arrive(context, victim, destination);
    }

    /// <summary>Moves everyone in one character's group, the <c>do_mpgtransfer</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Group member name, then an optional location.</param>
    public static void GroupTransfer(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> where = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty)
        {
            return;
        }

        if (Target(context, name) is not Character who)
        {
            return;
        }

        Character? occupant = character.InRoom?.People;

        while (occupant is not null)
        {
            Character? next = occupant.NextInRoom;

            if (CombatMath.IsSameGroup(who, occupant))
            {
                TransferOne(context, occupant, where);
            }

            occupant = next;
        }
    }

    /// <summary>Moves one object to a room, the <c>do_mpotransfer</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, then the location.</param>
    public static void ObjectTransfer(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> where = ArgumentReader.Word(rest, out _);

        if (name.IsEmpty)
        {
            return;
        }

        if (Location(context, where) is not Room destination)
        {
            return;
        }

        if (ObjectSearch.FindHere(character, name) is not GameObject item)
        {
            return;
        }

        if (item.CarriedBy is Character holder)
        {
            holder.Unwear(item);
            holder.RemoveCarried(item);
        }

        item.MoveToRoom(destination);
    }

    /// <summary>Strips an object or everything from a victim, the <c>do_mpremove</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name, then an object vnum or <c>all</c>.</param>
    public static void Remove(
        in CommandContext context,
        ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (Target(context, name) is not Character victim)
        {
            return;
        }

        ReadOnlySpan<char> word = ArgumentReader.Word(rest, out _);

        if (word.IsEmpty)
        {
            return;
        }

        bool all = word.Equals("all", StringComparison.OrdinalIgnoreCase);

        if (!all && !MobProgRuntime.IsNumber(word))
        {
            return;
        }

        int vnum = all ? 0 : (int)MobProgRuntime.ParseNumber(word);

        GameObject? item = victim.Carrying;

        while (item is not null)
        {
            GameObject? next = item.NextContent;

            if (all || item.Vnum == vnum)
            {
                victim.Unwear(item);
                victim.RemoveCarried(item);
                Destroy(context, item);
            }

            item = next;
        }
    }

    /// <summary>Moves one character and shows them the room, the tail of <c>do_mptransfer</c>.</summary>
    private static void TransferOne(
        in CommandContext context,
        Character victim,
        ReadOnlySpan<char> where)
    {
        Character character = context.Character;
        Room? destination;

        if (where.IsEmpty)
        {
            destination = character.InRoom;
        }
        else
        {
            destination = Location(context, where);

            if (destination is null || Visibility.RoomIsPrivate(character, destination))
            {
                return;
            }
        }

        if (victim.InRoom is null || destination is null)
        {
            return;
        }

        Arrive(context, victim, destination);
    }

    /// <summary>Stops a fight, moves a character, and shows them the room.</summary>
    private static void Arrive(in CommandContext context, Character victim, Room destination)
    {
        if (victim.Fighting is not null)
        {
            Fight(context).StopFighting(victim, true);
        }

        victim.LeaveRoom();
        destination.AddCharacter(victim);

        LookCommand.Execute(context.For(victim), "auto");
    }

    /// <summary>Extracts a character, the <c>extract_char</c> the purge statement makes.</summary>
    private static void Remove(in CommandContext context, Character victim)
    {
        if (victim.Fighting is not null)
        {
            Fight(context).StopFighting(victim, true);
        }

        victim.LeaveRoom();
        context.World.RemoveCharacter(victim);
    }

    /// <summary>Extracts an object, the <c>extract_obj</c> the statements share.</summary>
    private static void Destroy(in CommandContext context, GameObject item)
    {
        if (item.CarriedBy is Character holder)
        {
            holder.RemoveCarried(item);
        }
        else
        {
            item.InRoom?.RemoveObject(item);
        }

        context.World.RemoveGameObject(item);
    }
}
