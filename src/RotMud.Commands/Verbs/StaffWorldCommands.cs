// Ported from RoT 1.4 (rot14-src/src/act_wiz.c, rot14-src/src/db.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;
using RotMud.Core.Serialization;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The world manipulation verbs: <c>load</c>, <c>purge</c>, <c>clone</c>, <c>restore</c>,
/// <c>vnum</c>, <c>pack</c>, and <c>wipe</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// These are the verbs that create, destroy, or heal rather than move. <c>load</c> brings a
/// prototype into the world, <c>clone</c> copies something that is already there, <c>purge</c>
/// destroys, <c>restore</c> heals, <c>pack</c> hands out the newbie kit, <c>vnum</c> looks a
/// prototype up, and <c>wipe</c> revokes a player's access and drops them.
/// </para>
/// <para>
/// Two source quirks are kept. <c>purge</c> has no world-wide form at all, only the room and
/// the named victim, so the "empty the world" reading of the row is not the command's shape.
/// And <c>load obj</c> accepts a level that <c>create_object</c> then ignores, because every
/// object the port loads is in the new format, where the prototype's level wins.
/// </para>
/// </remarks>
public static class StaffWorldCommands
{
    /// <summary>Refusal for a bare <c>purge</c> victim.</summary>
    public const string PurgeArentHereLine = "They aren't here.";

    /// <summary>Reply when a staff member tries to purge themselves.</summary>
    public const string PurgeSelfLine = "Ho ho ho.";

    /// <summary>Reply when the target outranks the speaker.</summary>
    public const string PurgeRankLine = "Maybe that wasn't a good idea...";

    /// <summary>What the target of a failed purge is told.</summary>
    public const string PurgeWarnedLine = " tried to purge you!";

    /// <summary>Refusal below <c>DEITY</c> for any player target at all.</summary>
    public const string PurgePlayerLine = "Not against PC's!";

    /// <summary>Reply after a room is purged.</summary>
    public const string OkLine = "Ok.";

    /// <summary>Refusal for an empty <c>clone</c>.</summary>
    public const string CloneWhatLine = "Clone what?";

    /// <summary>Reply when nothing matching the keyword is in the room.</summary>
    public const string CloneNotHereLine = "You don't see that here.";

    /// <summary>Reply when a clone is beyond the speaker's rank.</summary>
    public const string NotPowerfulLine = "Your powers are not great enough for such a task.";

    /// <summary>Reply when an exit object is named.</summary>
    public const string CloneExitLine = "You cannot clone an exit object.";

    /// <summary>Reply when a player is named as a clone source.</summary>
    public const string CloneMobileOnlyLine = "You can only clone mobiles.";

    /// <summary>Refusal for a bare <c>restore</c> target.</summary>
    public const string RestoreArentHereLine = "They aren't here.";

    /// <summary>Reply when a restore is refused by the target's own flag.</summary>
    public const string RestoreFailedLine = "You failed.";

    /// <summary>Reply after a room is restored.</summary>
    public const string RoomRestoredLine = "Room restored.";

    /// <summary>Reply after every player is restored.</summary>
    public const string AllRestoredLine = "All active players restored.";

    /// <summary>Refusal when the pack recipient is already big enough.</summary>
    public const string PackLevelLine = "They don't need one at thier level.";

    /// <summary>Refusal when the recipient already carries a pack.</summary>
    public const string PackHasOneLine = "They already have a survival pack.";

    /// <summary>Refusal for a bare <c>pack</c>.</summary>
    public const string PackWhomLine = "Send a survival pack to whom?";

    /// <summary>Reply after a pack is handed over.</summary>
    public const string PackDeliveredLine = "$p suddenly appears in your inventory.";

    /// <summary>Refusal for a bare <c>wipe</c>.</summary>
    public const string WipeWhomLine = "Wipe whom?";

    /// <summary>Reply when the target cannot be wiped.</summary>
    public const string WipeFailedLine = "You failed.";

    /// <summary>Reply after a wipe, which the source spells with a capital.</summary>
    public const string WipeOkLine = "OK.";

    /// <summary>Reply when <c>vnum</c> finds no mobile.</summary>
    public const string NoMobilesLine = "No mobiles by that name.";

    /// <summary>Reply when <c>vnum</c> finds no object.</summary>
    public const string NoObjectsLine = "No objects by that name.";

    /// <summary>Refusal for an empty mobile search.</summary>
    public const string FindWhomLine = "Find whom?";

    /// <summary>Refusal for an empty object search.</summary>
    public const string FindWhatLine = "Find what?";

    /// <summary>Refusal for an empty skill lookup.</summary>
    public const string LookupWhichLine = "Lookup which skill or spell?";

    /// <summary>Reply when a skill name matches nothing.</summary>
    public const string NoSuchSkillLine = "No such skill or spell.";

    /// <summary>Highest vnum the port scans, above every shipped prototype.</summary>
    private const int MaximumVnum = 65535;

    /// <summary>The five skill names <c>restore</c> strips, in the source's order.</summary>
    private static readonly int[] RestoredAffects =
    [
        SkillTable.Lookup("plague"),
        SkillTable.Lookup("poison"),
        SkillTable.Lookup("blindness"),
        SkillTable.Lookup("sleep"),
        SkillTable.Lookup("curse"),
    ];

    /// <summary>Runs <c>load</c>: bring a prototype into the world.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind, then its own arguments.</param>
    public static void Load(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (kind.IsEmpty)
        {
            WriteLoadSyntax(context);
            return;
        }

        if (EqualsWord(kind, "mob") || EqualsWord(kind, "char"))
        {
            LoadMobile(context, rest);
            return;
        }

        if (EqualsWord(kind, "obj"))
        {
            LoadObject(context, rest);
            return;
        }

        if (EqualsWord(kind, "voodoo") && actor.Level >= Levels.Creator)
        {
            LoadVoodoo(context, rest);
            return;
        }

        WriteLoadSyntax(context);
    }

    /// <summary>Runs <c>purge</c>: empty a room, or destroy one mobile.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional victim name.</param>
    public static void Purge(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            PurgeRoom(context);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, PurgeArentHereLine);
            return;
        }

        if (!victim.IsNpc)
        {
            int trust = TrustResolver.Resolve(actor);

            if (ReferenceEquals(actor, victim))
            {
                SendToCharacter.WriteLine(context, PurgeSelfLine);
                return;
            }

            if (trust <= TrustResolver.Resolve(victim))
            {
                SendToCharacter.WriteLine(context, PurgeRankLine);
                SendToCharacter.WriteLine(context, victim, actor.Name + PurgeWarnedLine);
                return;
            }

            if (trust <= Levels.Deity)
            {
                SendToCharacter.WriteLine(context, PurgePlayerLine);
                return;
            }

            Act.Write(context, "$n disintegrates $N.", ActTarget.ToNotVictim, victim);

            if (victim.Level > 1)
            {
                context.Sink.SaveCharacter(victim);
            }

            Extract(context, victim);
            context.Sink.CloseSession(victim);
            return;
        }

        Act.Write(context, "$n purges $N.", ActTarget.ToNotVictim, victim);
        Extract(context, victim);
    }

    /// <summary>Runs <c>clone</c>: copy a carried object, a room object, or a mobile.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind word, then what to copy.</param>
    public static void Clone(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (kind.IsEmpty)
        {
            SendToCharacter.WriteLine(context, CloneWhatLine);
            return;
        }

        GameObject? item = null;
        Character? mobile = null;

        if (IsPrefix(kind, "object"))
        {
            item = ObjectSearch.FindHere(actor, rest);
        }
        else if (IsPrefix(kind, "mobile") || IsPrefix(kind, "character"))
        {
            mobile = RoomSearch.FindCharacter(context, actor.InRoom, rest);
        }
        else
        {
            mobile = RoomSearch.FindCharacter(context, actor.InRoom, argument);
            item = ObjectSearch.FindHere(actor, argument);
        }

        if (item is null && mobile is null)
        {
            SendToCharacter.WriteLine(context, CloneNotHereLine);
            return;
        }

        if (item is not null)
        {
            CloneItem(context, item);
            return;
        }

        CloneMobile(context, mobile!);
    }

    /// <summary>Runs <c>restore</c>: heal one character, a room, or everybody.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Optional target, <c>room</c>, or <c>all</c>.</param>
    public static void Restore(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty || EqualsWord(name, "room"))
        {
            RestoreRoom(context);
            return;
        }

        if (TrustResolver.Resolve(actor) >= Levels.Supreme && EqualsWord(name, "all"))
        {
            foreach (Character player in context.World.Characters)
            {
                if (player.IsNpc)
                {
                    continue;
                }

                if (RefusesRestore(context, player))
                {
                    continue;
                }

                Fill(context, player, announce: player.InRoom is not null);
            }

            SendToCharacter.WriteLine(context, AllRestoredLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, RestoreArentHereLine);
            return;
        }

        if (RefusesRestore(context, victim))
        {
            SendToCharacter.WriteLine(context, RestoreFailedLine);
            return;
        }

        Fill(context, victim, announce: true);

        string described = victim.IsNpc ? victim.ShortDescription : victim.Name;

        WiznetBroadcast.Send(
            context,
            $"$N restored {described}",
            actor,
            WiznetFlags.Restore,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));

        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>Runs <c>vnum</c>: the builder lookup over prototypes, skills, and areas.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind word, then the keyword.</param>
    public static void Vnum(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (kind.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax:");
            SendToCharacter.WriteLine(context, "  vnum obj <name>");
            SendToCharacter.WriteLine(context, "  vnum mob <name>");
            SendToCharacter.WriteLine(context, "  vnum skill <skill or spell>");
            SendToCharacter.WriteLine(context, "  vnum areas");
            return;
        }

        if (EqualsWord(kind, "obj"))
        {
            FindObjects(context, rest);
            return;
        }

        if (EqualsWord(kind, "mob") || EqualsWord(kind, "char"))
        {
            FindMobiles(context, rest);
            return;
        }

        if (EqualsWord(kind, "skill") || EqualsWord(kind, "spell"))
        {
            LookupSkills(context, rest);
            return;
        }

        if (EqualsWord(kind, "areas") || EqualsWord(kind, "area"))
        {
            ListAreas(context);
            return;
        }

        // The source's fallback: search both prototype tables with the whole argument.
        FindMobiles(context, argument);
        FindObjects(context, argument);
    }

    /// <summary>Runs <c>pack</c>: hand a player the survival kit.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Pack(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, PackWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, PurgeArentHereLine);
            return;
        }

        if (victim.Level >= 10 && actor.Level < Levels.Demi)
        {
            SendToCharacter.WriteLine(context, PackLevelLine);
            return;
        }

        if (!NewbieEquipment.CanPack(victim))
        {
            SendToCharacter.WriteLine(context, PackHasOneLine);
            return;
        }

        if (NewbieEquipment.GiveSurvivalPack(context.World, victim) is not GameObject pack)
        {
            SendToCharacter.WriteLine(context, PackHasOneLine);
            return;
        }

        SendToCharacter.WriteLine(context, OkLine);
        Act.Write(context, PackDeliveredLine, ActTarget.ToVictim, victim, pack);
    }

    /// <summary>Runs <c>wipe</c>: revoke a player's access and drop their session.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Wipe(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, WipeWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, PurgeArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, StaffPunishmentCommands.NotOnNpcsLine);
            return;
        }

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, WipeFailedLine);
            return;
        }

        victim.Comm |= CommFlags.Wiped;

        WiznetBroadcast.Send(
            context,
            $"$N wipes access to {victim.Name}",
            actor,
            WiznetFlags.Penalties,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));

        SendToCharacter.WriteLine(context, WipeOkLine);
        context.Sink.SaveCharacter(victim);

        if (victim.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(victim, true);
        }

        StaffControlCommands.Disconnect(context, victim.Name);
    }

    /// <summary>Empties the room of mobiles and objects the staff flag leaves unprotected.</summary>
    /// <param name="context">Command context.</param>
    private static void PurgeRoom(in CommandContext context)
    {
        Character actor = context.Character;

        if (actor.InRoom is not Room room)
        {
            return;
        }

        List<Character> mobiles = [];
        List<GameObject> items = [];

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            if (person.IsNpc && (person.Act & ActFlags.NoPurge) == 0 && !ReferenceEquals(person, actor))
            {
                mobiles.Add(person);
            }
        }

        for (GameObject? entry = room.Contents; entry is not null; entry = entry.NextContent)
        {
            if ((entry.ExtraFlags & ExtraFlags.NoPurge) == 0)
            {
                items.Add(entry);
            }
        }

        foreach (Character mobile in mobiles)
        {
            Extract(context, mobile);
        }

        foreach (GameObject entry in items)
        {
            Destroy(context.World, entry);
        }

        Act.Write(context, "$n purges the room!", ActTarget.ToRoom);
        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>The <c>do_mload</c> half of <c>load</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum.</param>
    private static void LoadMobile(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (!TryParseNumber(word, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax: load mob <vnum>.");
            return;
        }

        if (context.World.GetMobilePrototype(vnum) is not MobileData prototype)
        {
            SendToCharacter.WriteLine(context, "No mob has that vnum.");
            return;
        }

        if (actor.InRoom is not Room room)
        {
            return;
        }

        Character mobile = Character.FromPrototype(prototype, context.World.NewCharacterId(), context.Generator);

        if (Visibility.RoomIsDark(room, context.World))
        {
            mobile.AffectedBy |= AffectedBy.Infrared;
        }

        context.World.AddCharacter(mobile);
        room.AddCharacter(mobile);

        Act.Write(context, "$n has created $N!", ActTarget.ToRoom, mobile);

        WiznetBroadcast.Send(
            context,
            $"$N loads {mobile.ShortDescription}.",
            actor,
            WiznetFlags.Load,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));

        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>The <c>do_oload</c> half of <c>load</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Vnum and an optional level.</param>
    private static void LoadObject(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> vnumWord = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> levelWord = ArgumentReader.Word(rest, out _);
        int trust = TrustResolver.Resolve(actor);
        int level = trust;

        if (!TryParseNumber(vnumWord, out int vnum))
        {
            SendToCharacter.WriteLine(context, "Syntax: load obj <vnum> <level>.");
            return;
        }

        if (!levelWord.IsEmpty)
        {
            if (!TryParseNumber(levelWord, out level))
            {
                SendToCharacter.WriteLine(context, "Syntax: oload <vnum> <level>.");
                return;
            }

            if (level < 0 || level > trust)
            {
                SendToCharacter.WriteLine(context, "Level must be be between 0 and your level.");
                return;
            }
        }

        if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype)
        {
            SendToCharacter.WriteLine(context, "No object has that vnum.");
            return;
        }

        if (prototype.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, "You cannot load an exit object.");
            return;
        }

        // create_object honours the level only for an old-format prototype, so a copied
        // record keeps its own level and an OLC-created one takes the one asked for.
        GameObject item = GameObject.Create(prototype, level);
        context.World.AddGameObject(item);

        if (item.IsTakeable)
        {
            actor.AddCarried(item);
        }
        else if (actor.InRoom is Room room)
        {
            item.MoveToRoom(room);
        }

        Act.Write(context, "$n has created $p!", ActTarget.ToRoom, item: item);

        WiznetBroadcast.Send(
            context,
            $"$N loads {item.ShortDescription}.",
            actor,
            WiznetFlags.Load,
            WiznetFlags.Secure,
            trust);

        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>The <c>do_vload</c> half of <c>load</c>, which names a doll after a player.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Player name or prefix.</param>
    private static void LoadVoodoo(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Syntax: load voodoo <player>");
            return;
        }

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.IsNpc
                || candidate.Level > actor.Level
                || !Visibility.CanSee(actor, candidate, context.World)
                || !candidate.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (context.World.GetObjectPrototype(ObjectVnums.Voodoo) is not ObjectData prototype)
            {
                SendToCharacter.WriteLine(context, "Cannot find the voodoo doll vnum.");
                return;
            }

            GameObject doll = GameObject.FromPrototype(prototype);

            // The prototype carries %s in all three strings, which the source fills with the
            // victim's name before the doll reaches anybody's hands.
            doll.ShortDescription = doll.ShortDescription.Replace("%s", candidate.Name, StringComparison.Ordinal);
            doll.Description = doll.Description.Replace("%s", candidate.Name, StringComparison.Ordinal);
            doll.Keywords = doll.Keywords.Replace("%s", candidate.Name, StringComparison.Ordinal);

            context.World.AddGameObject(doll);

            if (doll.IsTakeable)
            {
                actor.AddCarried(doll);
            }
            else if (actor.InRoom is Room room)
            {
                doll.MoveToRoom(room);
            }

            Act.Write(context, "$n has created $p!", ActTarget.ToRoom, item: doll);

            WiznetBroadcast.Send(
                context,
                $"$N loads {doll.ShortDescription}.",
                actor,
                WiznetFlags.Load,
                WiznetFlags.Secure,
                TrustResolver.Resolve(actor));

            SendToCharacter.WriteLine(context, OkLine);
            return;
        }

        SendToCharacter.WriteLine(context, "No one of that name is playing.");
    }

    /// <summary>The object half of <c>clone</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="source">Object being copied.</param>
    private static void CloneItem(in CommandContext context, GameObject source)
    {
        Character actor = context.Character;

        if (!MayClone(context, source))
        {
            SendToCharacter.WriteLine(context, NotPowerfulLine);
            return;
        }

        if (source.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, CloneExitLine);
            return;
        }

        GameObject clone = CopyObject(source);
        context.World.AddGameObject(clone);

        if (source.CarriedBy is not null)
        {
            actor.AddCarried(clone);
        }
        else if (actor.InRoom is Room room)
        {
            clone.MoveToRoom(room);
        }

        RecursiveClone(context, source, clone);

        Act.Write(context, "$n has created $p.", ActTarget.ToRoom, item: clone);
        Act.Write(context, "You clone $p.", ActTarget.ToChar, item: clone);

        WiznetBroadcast.Send(
            context,
            $"$N clones {clone.ShortDescription}.",
            actor,
            WiznetFlags.Load,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));
    }

    /// <summary>The mobile half of <c>clone</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="source">Mobile being copied.</param>
    private static void CloneMobile(in CommandContext context, Character source)
    {
        Character actor = context.Character;

        if (!source.IsNpc)
        {
            SendToCharacter.WriteLine(context, CloneMobileOnlyLine);
            return;
        }

        int trust = TrustResolver.Resolve(actor);

        if ((source.Level > 100 && trust < Levels.God)
            || (source.Level > 90 && trust < Levels.HighImmortal)
            || (source.Level > 85 && trust < Levels.Demi)
            || (source.Level > 0 && trust < Levels.Knight)
            || trust < Levels.Immortal)
        {
            SendToCharacter.WriteLine(context, NotPowerfulLine);
            return;
        }

        if (source.Prototype is not MobileData prototype || actor.InRoom is not Room room)
        {
            return;
        }

        Character clone = Character.FromPrototype(prototype, context.World.NewCharacterId(), context.Generator);

        // The save document already enumerates the whole character graph, so copying a live
        // mobile rides it rather than repeating forty assignments the way clone_mobile does.
        CharacterSaveData.FromCharacter(source, context.World.Clock.GetUtcNow()).ApplyTo(clone);

        foreach (Affect affect in source.Affects)
        {
            AffectEngine.Add(clone, affect.Clone());
        }

        // The source walks the parent's carried list and copies each piece the speaker may
        // clone, down through its contents, keeping the wear slot it was in.
        for (GameObject? item = source.Carrying; item is not null; item = item.NextContent)
        {
            if (!MayClone(context, item))
            {
                continue;
            }

            GameObject copy = CopyObject(item);
            context.World.AddGameObject(copy);
            RecursiveClone(context, item, copy);
            clone.AddCarried(copy);
            clone.SetWearLoc(copy, item.WearLoc);
        }

        clone.RebuildEquipment();
        context.World.AddCharacter(clone);
        room.AddCharacter(clone);

        Act.Write(context, "$n has created $N.", ActTarget.ToRoom, clone);
        Act.Write(context, "You clone $N.", ActTarget.ToChar, clone);

        WiznetBroadcast.Send(
            context,
            $"$N clones {clone.ShortDescription}.",
            actor,
            WiznetFlags.Load,
            WiznetFlags.Secure,
            trust);
    }

    /// <summary>The <c>obj_check</c> rank ladder a clone has to clear.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="item">Object being copied.</param>
    /// <returns>Whether the speaker outranks the object.</returns>
    private static bool MayClone(in CommandContext context, GameObject item)
    {
        int trust = TrustResolver.Resolve(context.Character);

        return trust >= Levels.God
            || (trust >= Levels.HighImmortal && item.Level <= 105)
            || (trust >= Levels.Demi && item.Level <= 100)
            || (trust >= Levels.Knight && item.Level <= 20)
            || (trust >= Levels.Immortal && item.Level == 5);
    }

    /// <summary>The <c>clone_object</c> port: a fresh prototype carrying the live instance's state.</summary>
    /// <param name="source">Object being copied.</param>
    /// <returns>The copy, not yet placed anywhere.</returns>
    private static GameObject CopyObject(GameObject source)
    {
        GameObject clone = GameObject.FromPrototype(source.Prototype);

        clone.Keywords = source.Keywords;
        clone.ShortDescription = source.ShortDescription;
        clone.Description = source.Description;
        clone.Weight = source.Weight;
        clone.ExtraFlags = source.ExtraFlags;
        clone.Level = source.Level;
        clone.Cost = source.Cost;
        clone.Timer = source.Timer;
        clone.WearFlags = source.WearFlags;
        clone.Clan = source.Clan;
        clone.Class = source.Class;
        clone.Enchanted = source.Enchanted;

        int valueCount = Math.Min(source.Value.Length, clone.Value.Length);
        source.Value.AsSpan()[..valueCount].CopyTo(clone.Value.AsSpan());

        foreach (Affect affect in source.Affects)
        {
            AffectEngine.AddToObject(clone, affect.Clone());
        }

        foreach (ExtraDescription extra in source.ExtraDescriptions)
        {
            clone.ExtraDescriptions.Add(extra with { });
        }

        return clone;
    }

    /// <summary>The <c>recursive_clone</c> port: copy a container down through its contents.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="source">Object being copied.</param>
    /// <param name="clone">Its copy.</param>
    private static void RecursiveClone(in CommandContext context, GameObject source, GameObject clone)
    {
        for (GameObject? entry = source.Contains; entry is not null; entry = entry.NextContent)
        {
            if (!MayClone(context, entry))
            {
                continue;
            }

            GameObject copy = CopyObject(entry);
            context.World.AddGameObject(copy);
            clone.AddContent(copy);
            RecursiveClone(context, entry, copy);
        }
    }

    /// <summary>The room branch of <c>restore</c>.</summary>
    /// <param name="context">Command context.</param>
    private static void RestoreRoom(in CommandContext context)
    {
        Character actor = context.Character;

        if (actor.InRoom is not Room room)
        {
            return;
        }

        List<Character> occupants = [];

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            occupants.Add(person);
        }

        foreach (Character occupant in occupants)
        {
            if (!RefusesRestore(context, occupant))
            {
                Fill(context, occupant, announce: true);
            }
        }

        WiznetBroadcast.Send(
            context,
            $"$N restored room {room.Vnum}.",
            actor,
            WiznetFlags.Restore,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));

        SendToCharacter.WriteLine(context, RoomRestoredLine);
    }

    /// <summary>Whether the target carries the flag that refuses a restore.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being restored.</param>
    /// <returns>Whether the restore is refused.</returns>
    private static bool RefusesRestore(in CommandContext context, Character victim)
    {
        if ((victim.Act & (ActFlags)(ulong)PlayerFlags.NoRestore) == 0)
        {
            return false;
        }

        Act.Write(
            context,
            "$n attempts to restore you, but fails.",
            ActTarget.ToVictim,
            victim);

        return true;
    }

    /// <summary>Strips the five curable affects and refills the pools.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being restored.</param>
    /// <param name="announce">Whether the room line is owed.</param>
    private static void Fill(in CommandContext context, Character victim, bool announce)
    {
        foreach (int skill in RestoredAffects)
        {
            AffectEngine.Strip(victim, skill);
        }

        ref Vitals vitals = ref victim.Vitals;
        vitals.Hit = vitals.MaxHit;
        vitals.Mana = vitals.MaxMana;
        vitals.Move = vitals.MaxMove;
        Fight.UpdatePosition(victim);

        if (announce)
        {
            Act.Write(context, "$n has restored you.", ActTarget.ToVictim, victim);
        }
    }

    /// <summary>Destroys a character and everything it carried, the <c>extract_char</c> port.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being removed.</param>
    private static void Extract(in CommandContext context, Character victim)
    {
        List<GameObject> carried = [];

        for (GameObject? item = victim.Carrying; item is not null; item = item.NextContent)
        {
            carried.Add(item);
        }

        foreach (GameObject item in carried)
        {
            victim.Unwear(item);
            Destroy(context.World, item);
        }

        victim.LeaveRoom();
        context.World.RemoveCharacter(victim);
    }

    /// <summary>Destroys an object and everything inside it, the <c>extract_obj</c> port.</summary>
    /// <param name="world">Live world.</param>
    /// <param name="item">Object being destroyed.</param>
    private static void Destroy(MudWorld world, GameObject item)
    {
        List<GameObject> contents = [];

        for (GameObject? entry = item.Contains; entry is not null; entry = entry.NextContent)
        {
            contents.Add(entry);
        }

        foreach (GameObject entry in contents)
        {
            Destroy(world, entry);
        }

        item.Detach();
        world.RemoveGameObject(item);
    }

    /// <summary>The <c>do_mfind</c> port: mobiles whose keywords match.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword list.</param>
    private static void FindMobiles(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, FindWhomLine);
            return;
        }

        bool found = false;

        for (int vnum = 0; vnum <= MaximumVnum; vnum++)
        {
            if (context.World.GetMobilePrototype(vnum) is not MobileData prototype
                || !KeywordResolver.IsName(argument, prototype.PlayerName))
            {
                continue;
            }

            found = true;
            SendToCharacter.WriteLine(
                context,
                "["
                + VerbText.PadNumber(prototype.Vnum, 5)
                + "] "
                + prototype.ShortDescription);
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, NoMobilesLine);
        }
    }

    /// <summary>The <c>do_ofind</c> port: objects whose keywords match.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword list.</param>
    private static void FindObjects(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, FindWhatLine);
            return;
        }

        bool found = false;

        for (int vnum = 0; vnum <= MaximumVnum; vnum++)
        {
            if (context.World.GetObjectPrototype(vnum) is not ObjectData prototype
                || !KeywordResolver.IsName(argument, prototype.Name))
            {
                continue;
            }

            found = true;
            SendToCharacter.WriteLine(
                context,
                "["
                + VerbText.PadNumber(prototype.Vnum, 5)
                + "] "
                + prototype.ShortDescription);
        }

        if (!found)
        {
            SendToCharacter.WriteLine(context, NoObjectsLine);
        }
    }

    /// <summary>The <c>do_slookup</c> port: one skill's row index, slot, and name.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Skill name, or <c>all</c>.</param>
    private static void LookupSkills(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> word = ArgumentReader.Word(argument, out _);

        if (word.IsEmpty)
        {
            SendToCharacter.WriteLine(context, LookupWhichLine);
            return;
        }

        if (EqualsWord(word, "all"))
        {
            for (int skill = 0; skill < SkillTable.Count; skill++)
            {
                WriteSkillRow(context, skill);
            }

            return;
        }

        int found = SkillTable.Lookup(word);

        if (found < 0)
        {
            SendToCharacter.WriteLine(context, NoSuchSkillLine);
            return;
        }

        WriteSkillRow(context, found);
    }

    /// <summary>Writes one <c>Sn: ... Slot: ...</c> line.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="skill">Skill row.</param>
    private static void WriteSkillRow(in CommandContext context, int skill) =>
        SendToCharacter.WriteLine(
            context,
            "Sn: "
            + VerbText.PadNumber(skill, 3)
            + "  Slot: "
            + VerbText.PadNumber(SkillTable.SlotOf(skill), 3)
            + "  Skill/spell: '"
            + SkillTable.NameOf(skill).ToString()
            + "'");

    /// <summary>The <c>vnum areas</c> port: names and vnum ranges in two columns.</summary>
    /// <param name="context">Command context.</param>
    private static void ListAreas(in CommandContext context)
    {
        IReadOnlyList<Area> areas = context.World.Areas;
        int half = (areas.Count + 1) / 2;

        for (int index = 0; index < half; index++)
        {
            Area left = areas[index];
            int rightIndex = index + half;
            string rightName = "";
            int rightMin = 0;
            int rightMax = 0;

            if (rightIndex < areas.Count)
            {
                Area right = areas[rightIndex];
                rightName = right.Header.Name;
                rightMin = right.Header.MinVnum;
                rightMax = right.Header.MaxVnum;
            }

            SendToCharacter.WriteLine(
                context,
                VerbText.Pad(left.Header.Name, 26)
                + " {R"
                + VerbText.PadNumber(left.Header.MinVnum, 5)
                + " "
                + VerbText.PadNumber(left.Header.MaxVnum, 5)
                + "{x  "
                + VerbText.Pad(rightName, 26)
                + " {R"
                + VerbText.PadNumber(rightMin, 5)
                + " "
                + VerbText.PadNumber(rightMax, 5)
                + "{x");
        }
    }

    private static void WriteLoadSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, "Syntax:");
        SendToCharacter.WriteLine(context, "  load mob <vnum>");
        SendToCharacter.WriteLine(context, "  load obj <vnum> <level>");

        if (context.Character.Level >= Levels.Creator)
        {
            SendToCharacter.WriteLine(context, "  load voodoo <player>");
        }
    }

    private static bool TryParseNumber(ReadOnlySpan<char> text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);

    private static bool EqualsWord(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Equals(candidate, StringComparison.OrdinalIgnoreCase);

    private static bool IsPrefix(ReadOnlySpan<char> word, ReadOnlySpan<char> candidate) =>
        word.Length <= candidate.Length
        && candidate[..word.Length].Equals(word, StringComparison.OrdinalIgnoreCase);
}
