// Ported from RoT 1.4 (ROT1_4Src/src/mob_cmds.c, the do_mp* statement bodies).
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
/// <c>mob call</c> is the one statement that needs more than the command context: it re-enters the
/// program engine, which lives in <c>RotMud.Scripting</c> behind the runtime the host built. The
/// handler therefore receives the runtime that is running, and a builder who types <c>mob call</c>
/// from the command line reaches the source's invalid-program branch and does nothing.
/// </para>
/// </remarks>
public static class MobStatements
{
    /// <summary>
    /// Prints the argument into every room adjacent to the mobile, the <c>do_mpasound</c> port.
    /// </summary>
    /// <param name="context">Command context, addressed at the mobile.</param>
    /// <param name="argument">Line to echo.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    /// <remarks>
    /// The source clears <c>MOBtrigger</c> around the echo so the line cannot start another
    /// program in the room that hears it. That guard is <see cref="MobTriggerGuard"/>, which the
    /// act trigger reads.
    /// </remarks>
    public static void Asound(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        if (argument.IsEmpty || context.Character.InRoom is not Room room)
        {
            return;
        }

        for (int door = 0; door < 6; door++)
        {
            if (room.Exits[door]?.ToRoom is not Room destination
                || ReferenceEquals(destination, room))
            {
                continue;
            }

            bool previous = MobTriggerGuard.Disable();

            try
            {
                Act.WriteToRoom(context, destination, argument, ActTarget.ToRoom);
            }
            finally
            {
                MobTriggerGuard.Restore(previous);
            }
        }
    }

    /// <summary>Prints the argument to every player in the world, the <c>do_mpgecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void GlobalEcho(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        if (argument.IsEmpty)
        {
            return;
        }

        foreach (Character player in context.World.Characters)
        {
            if (!player.IsNpc)
            {
                Echo(context, player, argument);
            }
        }
    }

    /// <summary>Prints the argument to every player in the mobile's area, the <c>do_mpzecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void AreaEcho(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        if (argument.IsEmpty || context.Character.InRoom?.Area is not Area area)
        {
            return;
        }

        foreach (Character player in context.World.Characters)
        {
            if (!player.IsNpc && ReferenceEquals(player.InRoom?.Area, area))
            {
                Echo(context, player, argument);
            }
        }
    }

    /// <summary>Starts a fight with a player in the room, the <c>do_mpkill</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Kill(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;

        if (argument.IsEmpty)
        {
            return;
        }

        if (Target(context, argument) is not Character victim)
        {
            return;
        }

        if (ReferenceEquals(victim, character)
            || victim.IsNpc
            || character.Position == Positions.Fighting)
        {
            return;
        }

        if ((character.AffectedBy & AffectedBy.Charm) != 0
            && ReferenceEquals(character.Master, victim))
        {
            return;
        }

        Fight(context).MultiHit(character, victim, AttackTable.TypeUndefined);
    }

    /// <summary>Helps whoever a room character is fighting, the <c>do_mpassist</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the character to help.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Assist(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;

        if (argument.IsEmpty)
        {
            return;
        }

        if (Target(context, argument) is not Character victim)
        {
            return;
        }

        if (ReferenceEquals(victim, character)
            || character.Fighting is not null
            || victim.Fighting is not Character opponent)
        {
            return;
        }

        Fight(context).MultiHit(character, opponent, AttackTable.TypeUndefined);
    }

    /// <summary>Destroys a carried, worn, or listed object, the <c>do_mpjunk</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object name, or <c>all</c>.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Junk(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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

    /// <summary>Prints the argument to the room, the <c>do_mpecho</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Line to print.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Echo(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        if (!argument.IsEmpty)
        {
            Act.Write(context, argument, ActTarget.ToRoom);
        }
    }

    /// <summary>Prints the argument to the room except one character, the <c>do_mpechoaround</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name and the line.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void EchoAround(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return;
        }

        if (Target(context, word) is not Character victim)
        {
            return;
        }

        Act.Write(context, rest, ActTarget.ToNotVictim, victim);
    }

    /// <summary>Prints the argument to one character, the <c>do_mpechoat</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name and the line.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void EchoAt(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        if (Target(context, word) is not Character victim)
        {
            return;
        }

        Act.Write(context, rest, ActTarget.ToVictim, victim);
    }

    /// <summary>Loads a mobile prototype into the room, the <c>do_mpmload</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile vnum.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void LoadMobile(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void LoadObject(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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

        GameObject item = GameObject.FromPrototype(prototype);
        item.Level = level;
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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Purge(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Goto(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void At(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Transfer(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void GroupTransfer(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void ObjectTransfer(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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

    /// <summary>Forces one character or the room, the <c>do_mpforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target, or <c>all</c>, then the command.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Force(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (name.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        int trust = TrustResolver.Resolve(character);

        if (name.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            foreach (Character candidate in context.World.Characters)
            {
                if (ReferenceEquals(candidate.InRoom, character.InRoom)
                    && TrustResolver.Resolve(candidate) < trust
                    && Visibility.CanSee(character, candidate, context.World))
                {
                    new Interpreter().Execute(context.For(candidate), rest);
                }
            }

            return;
        }

        if (Target(context, name) is not Character victim || ReferenceEquals(victim, character))
        {
            return;
        }

        new Interpreter().Execute(context.For(victim), rest);
    }

    /// <summary>Forces a whole group, the <c>do_mpgforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Group member name, then the command.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void GroupForce(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (name.IsEmpty || rest.IsEmpty)
        {
            return;
        }

        if (Target(context, name) is not Character victim || ReferenceEquals(victim, character))
        {
            return;
        }

        Character? occupant = victim.InRoom?.People;

        while (occupant is not null)
        {
            Character? next = occupant.NextInRoom;

            if (CombatMath.IsSameGroup(victim, occupant))
            {
                new Interpreter().Execute(context.For(occupant), rest);
            }

            occupant = next;
        }
    }

    /// <summary>Forces every mobile of a vnum, the <c>do_mpvforce</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile vnum, then the command.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void VnumForce(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty || rest.IsEmpty || !MobProgRuntime.IsNumber(word))
        {
            return;
        }

        int vnum = (int)MobProgRuntime.ParseNumber(word);

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.IsNpc
                && candidate.Prototype?.Vnum == vnum
                && !ReferenceEquals(candidate, character)
                && candidate.Fighting is null)
            {
                new Interpreter().Execute(context.For(candidate), rest);
            }
        }
    }

    /// <summary>Casts a spell with no mana cost, the <c>do_mpcast</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Spell name, then an optional target.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    /// <remarks>
    /// The source calls the routine directly and checks almost nothing beyond the target kind, so
    /// a program is expected to have done its own checks. A spell row the port has no routine for
    /// does nothing, which is the same shape as the source's <c>spell_null</c>.
    /// </remarks>
    public static void Cast(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;
        ReadOnlySpan<char> spellWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> targetWord = ArgumentReader.Word(rest, out _);

        if (spellWord.IsEmpty)
        {
            return;
        }

        int skill = SkillTable.Lookup(spellWord);

        if (skill < 0)
        {
            return;
        }

        Character? victim = targetWord.IsEmpty ? null : Target(context, targetWord);
        GameObject? item = targetWord.IsEmpty ? null : ObjectSearch.FindHere(character, targetWord);

        Character? castOn;
        GameObject? castItem = null;

        switch (SkillTable.TargetOf(skill))
        {
            case SpellTargets.Ignore:
                castOn = null;
                break;

            case SpellTargets.CharOffensive:
                if (victim is null || ReferenceEquals(victim, character))
                {
                    return;
                }

                castOn = victim;
                break;

            case SpellTargets.CharDefensive:
                castOn = victim ?? character;
                break;

            case SpellTargets.CharSelf:
                castOn = character;
                break;

            case SpellTargets.ObjectOrCharDefensive:
            case SpellTargets.ObjectOrCharOffensive:
            case SpellTargets.ObjectInventory:
                if (item is null)
                {
                    return;
                }

                castOn = null;
                castItem = item;
                break;

            default:
                return;
        }

        if (RotMud.Commands.Spells.Spells.Find(skill) is not SpellRoutine routine)
        {
            return;
        }

        SpellContext spell = new(context.World, context.Sink, context.Generator, Fight(context));

        routine(in spell, skill, character.Level, character, castOn, castItem);
    }

    /// <summary>Causes unconditional damage, the <c>do_mpdamage</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target or <c>all</c>, the two bounds, and an optional <c>kill</c>.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Damage(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        Character character = context.Character;
        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> min = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> max = ArgumentReader.Word(rest2, out ReadOnlySpan<char> rest3);
        ReadOnlySpan<char> kill = ArgumentReader.Word(rest3, out _);

        if (target.IsEmpty)
        {
            return;
        }

        bool everyone = target.Equals("all", StringComparison.OrdinalIgnoreCase);
        Character? victim = everyone ? null : Target(context, target);

        if (!everyone && victim is null)
        {
            return;
        }

        if (!MobProgRuntime.IsNumber(min) || !MobProgRuntime.IsNumber(max))
        {
            return;
        }

        int low = (int)MobProgRuntime.ParseNumber(min);
        int high = (int)MobProgRuntime.ParseNumber(max);
        bool fatal = !kill.IsEmpty;
        Fight fight = Fight(context);

        if (!everyone)
        {
            Strike(fight, context, victim!, low, high, fatal);
            return;
        }

        Character? occupant = character.InRoom?.People;

        while (occupant is not null)
        {
            Character? next = occupant.NextInRoom;

            if (!ReferenceEquals(occupant, character))
            {
                Strike(fight, context, occupant, low, high, fatal);
            }

            occupant = next;
        }
    }

    /// <summary>Remembers a target for <c>$q</c>, the <c>do_mpremember</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Character name.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Remember(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (!word.IsEmpty)
        {
            context.Character.ProgTarget = WorldSearch.FindCharacter(context, word);
        }
    }

    /// <summary>Forgets the remembered target, the <c>do_mpforget</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Forget(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = argument;
        _ = runtime;

        context.Character.ProgTarget = null;
    }

    /// <summary>Arms the delay trigger, the <c>do_mpdelay</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Pulse count.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Delay(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (MobProgRuntime.IsNumber(word))
        {
            context.Character.ProgDelay = (int)MobProgRuntime.ParseNumber(word);
        }
    }

    /// <summary>Disarms the delay trigger, the <c>do_mpcancel</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Cancel(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = argument;
        _ = runtime;

        context.Character.ProgDelay = -1;
    }

    /// <summary>Calls another program, the <c>do_mpcall</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Program vnum, then a victim and two objects.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Call(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        Character character = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (word.IsEmpty)
        {
            return;
        }

        ReadOnlySpan<char> victimWord = ArgumentReader.Word(rest, out ReadOnlySpan<char> rest2);
        ReadOnlySpan<char> firstWord = ArgumentReader.Word(rest2, out ReadOnlySpan<char> rest3);
        ReadOnlySpan<char> secondWord = ArgumentReader.Word(rest3, out _);

        Character? victim = null;
        GameObject? first = null;
        GameObject? second = null;

        if (!victimWord.IsEmpty)
        {
            victim = Target(context, victimWord);
        }

        if (!firstWord.IsEmpty)
        {
            first = ObjectSearch.FindHere(character, firstWord);
        }

        if (!secondWord.IsEmpty)
        {
            second = ObjectSearch.FindHere(character, secondWord);
        }

        ProgContext invocation = new()
        {
            Character = character,
            Victim = victim,
            Room = character.InRoom,
            Runtime = runtime,
        };

        runtime?.Call(invocation, (int)MobProgRuntime.ParseNumber(word), victim, first, second);
    }

    /// <summary>Makes the mobile walk away, the <c>do_mpflee</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    /// <remarks>
    /// The source refuses when the mobile is <em>already</em> fighting, which reads backwards and
    /// is what the file does: <c>if (ch-&gt;fighting != NULL) return;</c>. It is kept, because a
    /// program that wants a mobile to disengage would notice a change here.
    /// </remarks>
    public static void Flee(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = argument;
        _ = runtime;

        Character character = context.Character;

        if (character.Fighting is not null || character.InRoom is not Room origin)
        {
            return;
        }

        for (int attempt = 0; attempt < 6; attempt++)
        {
            int door = context.Generator.Next(8);

            if (door > 5)
            {
                // number_door() is number_mm() & 7, which reaches six and seven where no exit
                // exists; the port treats those as a door that is not there rather than reading
                // past the array.
                continue;
            }

            if (origin.Exits[door] is not Exit exit
                || exit.ToRoom is not Room destination
                || (exit.Flags & ExitFlags.Closed) != 0
                || (character.IsNpc && (destination.Flags & RoomFlags.NoMob) != 0))
            {
                continue;
            }

            MovementCommands.Move(context, door, quiet: false);

            if (!ReferenceEquals(character.InRoom, origin))
            {
                return;
            }
        }
    }

    /// <summary>Strips an object or everything from a victim, the <c>do_mpremove</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Victim name, then an object vnum or <c>all</c>.</param>
    /// <param name="runtime">The runtime running the program, or null.</param>
    public static void Remove(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        MobProgRuntime? runtime)
    {
        _ = runtime;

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

    /// <summary>
    /// Lists a mobile's MobProg triggers, the <c>do_mpstat</c> port.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Mobile name.</param>
    public static void Stat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Mpstat whom?");
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, "No such creature.");
            return;
        }

        if (!victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "That is not a mobile.");
            return;
        }

        MobileData? prototype = victim.Prototype;

        SendToCharacter.WriteLine(
            context,
            $"Mobile #{prototype?.Vnum ?? 0,-6} [{victim.ShortDescription}]");

        SendToCharacter.WriteLine(
            context,
            $"Delay   {victim.ProgDelay,-6} [{victim.ProgTarget?.Name ?? "No target"}]");

        if (prototype is null || prototype.MobProgs.Count == 0)
        {
            SendToCharacter.WriteLine(context, "[No programs set]");
            return;
        }

        int index = 0;

        foreach (MobProgBinding binding in prototype.MobProgs)
        {
            string trigger = MobProgTriggers.NameOf(binding.Trigger).ToString().ToUpperInvariant();

            SendToCharacter.WriteLine(
                context,
                $"[{++index,2}] Trigger [{trigger,-8}] Program [{binding.Vnum,4}] Phrase [{binding.Phrase}]");
        }
    }

    /// <summary>Prints a program's source, the <c>do_mpdump</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Program vnum.</param>
    public static void Dump(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (FindProgram(context.World, (int)MobProgRuntime.ParseNumber(word)) is not MobProgData program)
        {
            SendToCharacter.WriteLine(context, "No such MOBprogram.");
            return;
        }

        SendToCharacter.Write(context, program.Source);

        if (!program.Source.EndsWith('\n'))
        {
            SendToCharacter.WriteLine(context, "");
        }
    }

    /// <summary>Finds a program by vnum anywhere in the world, the <c>get_mprog_index</c> port.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="vnum">Program vnum.</param>
    /// <returns>The record, or null.</returns>
    public static MobProgData? FindProgram(MudWorld world, int vnum)
    {
        ArgumentNullException.ThrowIfNull(world);

        foreach (Area area in world.Areas)
        {
            foreach (MobProgData program in area.MobProgs)
            {
                if (program.Vnum == vnum)
                {
                    return program;
                }
            }
        }

        return null;
    }

    /// <summary>One damage roll against one victim, the shared half of <c>do_mpdamage</c>.</summary>
    private static void Strike(
        Fight fight,
        in CommandContext context,
        Character victim,
        int low,
        int high,
        bool fatal)
    {
        int damage = Roll.Range(context.Generator, low, high);

        if (!fatal)
        {
            damage = Math.Min(victim.Vitals.Hit, damage);
        }

        fight.Damage(victim, victim, damage, AttackTable.TypeUndefined, DamageClass.None, false);
    }

    /// <summary>Writes an echo to one character, with the staff prefix the source uses.</summary>
    private static void Echo(in CommandContext context, Character recipient, ReadOnlySpan<char> line)
    {
        if (recipient.IsImmortal)
        {
            SendToCharacter.Write(context, recipient, "Mob echo> ");
        }

        SendToCharacter.WriteLine(context, recipient, line);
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

    /// <summary>The <c>get_char_room</c> the statements use, which needs no count prefix.</summary>
    private static Character? Target(in CommandContext context, ReadOnlySpan<char> name) =>
        name.IsEmpty ? null : RoomSearch.FindCharacter(context, context.Character.InRoom, name);

    /// <summary>The <c>find_location</c> the statements share.</summary>
    private static Room? Location(in CommandContext context, ReadOnlySpan<char> word) =>
        word.IsEmpty ? null : ImmortalTravelCommands.FindLocation(context, word);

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

    /// <summary>Whether a character is still in the world, the <c>char_list</c> walk in <c>mpat</c>.</summary>
    private static bool InWorld(MudWorld world, Character character)
    {
        foreach (Character candidate in world.Characters)
        {
            if (ReferenceEquals(candidate, character))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A fight engine over this context's world, sink, and generator.</summary>
    private static Fight Fight(in CommandContext context) =>
        new(context.World, context.Sink, context.Generator);
}
