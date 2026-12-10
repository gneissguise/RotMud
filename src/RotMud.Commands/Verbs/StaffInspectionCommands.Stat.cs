// Ported from RoT 1.4 (rot14-src/src/act_wiz.c and rot14-src/src/db.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Text;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Combat;
using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The staff inspection verbs: <c>stat</c> with its three dumps, the two world
/// searches <c>mwhere</c> and <c>owhere</c>, the <c>memory</c> report, the
/// <c>dump</c> file, and the <c>string</c> field editor.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// <c>stat</c> is a dispatcher with a fallback: a bare word is tried as an object, then a
/// character, then a room, which is why <c>stat fountain</c> finds the fountain and
/// <c>stat 3001</c> finds the room. Each of the three dumps prints one field per line so a
/// builder can read it on a narrow terminal.
/// </para>
/// <para>
/// <c>dump</c> writes a file in the source and says nothing on screen. The port keeps that
/// shape but routes the write through the queued report channel, because the pulse loop may
/// not touch the disk; the file lands as <c>mem.txt</c> beside the bug and typo reports.
/// </para>
/// </remarks>
public static partial class StaffInspectionCommands
{
    /// <summary>Runs <c>stat</c>: the three dumps and the bare-word fallback.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind word, then a name.</param>
    public static void Stat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);

        if (kind.IsEmpty)
        {
            SendToCharacter.WriteLine(context, StatSyntaxLine);
            SendToCharacter.WriteLine(context, StatUsagePlainLine);
            SendToCharacter.WriteLine(context, StatUsageObjectLine);
            SendToCharacter.WriteLine(context, StatUsageMobileLine);
            SendToCharacter.WriteLine(context, StatUsageRoomLine);
            return;
        }

        if (kind.Equals("room", StringComparison.OrdinalIgnoreCase))
        {
            RoomStat(context, rest);
            return;
        }

        if (kind.Equals("obj", StringComparison.OrdinalIgnoreCase))
        {
            ObjectStat(context, rest);
            return;
        }

        if (kind.Equals("char", StringComparison.OrdinalIgnoreCase)
            || kind.Equals("mob", StringComparison.OrdinalIgnoreCase))
        {
            MobileStat(context, rest);
            return;
        }

        if (WorldSearch.FindObject(context, argument) is not null)
        {
            ObjectStat(context, argument);
            return;
        }

        if (WorldSearch.FindCharacter(context, argument) is not null)
        {
            MobileStat(context, argument);
            return;
        }

        if (ImmortalTravelCommands.FindLocation(context, argument) is not null)
        {
            RoomStat(context, argument);
            return;
        }

        SendToCharacter.WriteLine(context, StatNothingLine);
    }

    /// <summary>Runs <c>rstat</c>: the room dump.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Room number or a name to resolve.</param>
    public static void RoomStat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        Room? room = name.IsEmpty
            ? actor.InRoom
            : ImmortalTravelCommands.FindLocation(context, name);

        if (room is null)
        {
            SendToCharacter.WriteLine(context, StatNoLocationLine);
            return;
        }

        if (!ReferenceEquals(room, actor.InRoom)
            && Visibility.RoomIsPrivate(actor, room)
            && TrustResolver.Resolve(actor) < Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, StatPrivateRoomLine);
            return;
        }

        RoomData data = room.Prototype;

        SendToCharacter.WriteLine(context, $"Name: '{room.Name}'");
        SendToCharacter.WriteLine(context, $"Area: '{room.Area?.Name ?? "(none)"}'");
        SendToCharacter.WriteLine(
            context,
            $"Vnum: {room.Vnum}  Sector: {data.SectorType}  Light: {room.Light}"
            + $"  Healing: {data.HealRate}  Mana: {data.ManaRate}");
        SendToCharacter.WriteLine(context, $"Room flags: {FlagNames.Room(room.Flags)}.");
        SendToCharacter.WriteLine(context, "Description:");
        SendToCharacter.Write(context, data.Description);

        if (data.ExtraDescriptions.Count > 0)
        {
            SendToCharacter.WriteLine(context, ExtraKeywordsLine("Extra description keywords:", data.ExtraDescriptions));
        }

        StringBuilder occupants = new();
        occupants.Append("Characters:");

        for (Character? person = room.People; person is not null; person = person.NextInRoom)
        {
            if (Visibility.CanSee(actor, person, context.World))
            {
                occupants.Append(' ').Append(ArgumentReader.Word(person.Name, out _));
            }
        }

        occupants.Append('.');
        SendToCharacter.WriteLine(context, occupants.ToString());

        StringBuilder contents = new();
        contents.Append("Objects:   ");

        for (GameObject? item = room.Contents; item is not null; item = item.NextContent)
        {
            contents.Append(' ').Append(ArgumentReader.Word(item.Keywords, out _));
        }

        contents.Append('.');
        SendToCharacter.WriteLine(context, contents.ToString());

        for (int direction = 0; direction < room.Exits.Length; direction++)
        {
            if (room.Exits[direction] is not Exit exit)
            {
                continue;
            }

            int destination = exit.ToRoom?.Vnum ?? -1;
            string description = exit.Prototype.Description;

            SendToCharacter.WriteLine(
                context,
                $"Door: {direction}.  To: {destination}.  Key: {exit.Key}."
                + $"  Exit flags: {(int)exit.Flags}.");

            SendToCharacter.WriteLine(
                context,
                $"Keyword: '{exit.Prototype.Keywords}'.  Description: "
                + (description.Length > 0 ? description : "(none)."));
        }
    }

    /// <summary>Runs <c>ostat</c>: the object dump.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object keywords.</param>
    public static void ObjectStat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, StatObjectWhatLine);
            return;
        }

        if (WorldSearch.FindObject(context, argument) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, StatNoObjectLine);
            return;
        }

        ObjectData prototype = item.Prototype;

        SendToCharacter.WriteLine(context, $"Name(s): {item.Keywords}");
        SendToCharacter.WriteLine(
            context,
            $"Vnum: {item.Vnum}  Format: {(prototype.NewFormat ? "new" : "old")}"
            + $"  Type: {ObjectNames.ItemType(prototype.ItemType)}  Resets: {ResetCount(context.World, item.Vnum)}");
        SendToCharacter.WriteLine(context, $"Short description: {item.ShortDescription}");
        SendToCharacter.WriteLine(context, $"Long description: {item.Description}");
        SendToCharacter.WriteLine(context, $"Wear bits: {FlagNames.Wear(item.WearFlags)}");
        SendToCharacter.WriteLine(context, $"Extra bits: {FlagNames.Extra(item.ExtraFlags)}");

        int trueWeight = item.TrueWeight;
        SendToCharacter.WriteLine(
            context,
            $"Number: 1/{item.TotalNumber}  Weight: {item.Weight}/{item.TotalWeight}/{trueWeight}"
            + " (10th pounds)");

        SendToCharacter.WriteLine(
            context,
            $"Level: {item.Level}  Cost: {item.Cost}  Condition: {prototype.Condition}  Timer: {item.Timer}");

        SendToCharacter.Write(context, "In room: ");
        SendToCharacter.Write(context, VerbText.Number(item.InRoom?.Vnum ?? 0));
        SendToCharacter.Write(context, "  In object: ");
        SendToCharacter.Write(context, item.InObject?.ShortDescription ?? "(none)");
        SendToCharacter.Write(context, "  Carried by: ");
        SendToCharacter.Write(
            context,
            item.CarriedBy is not Character carrier
                ? "(none)"
                : Visibility.CanSee(actor, carrier, context.World) ? carrier.Name : "someone");

        SendToCharacter.WriteLine(context, $"  Wear_loc: {item.WearLoc}");
        SendToCharacter.WriteLine(
            context,
            $"Values: {item.Value[0]} {item.Value[1]} {item.Value[2]} {item.Value[3]} {item.Value[4]}");

        WriteObjectExtras(context, item, prototype);
        WriteObjectOwnership(context, prototype);
        WriteObjectAffects(context, item, prototype);
    }

    /// <summary>Runs <c>mstat</c>: the character dump.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Character keywords.</param>
    public static void MobileStat(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, StatMobileWhatLine);
            return;
        }

        Character? victim = WorldSearch.FindCharacter(context, argument);

        if (victim is null || (victim.Level > actor.Level && victim.Level == Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        MobileData? prototype = victim.Prototype;
        string socket = victim.IsNpc ? "<mobile>" : SessionHost(context, victim);

        SendToCharacter.WriteLine(context, $"Name: {victim.Name}");
        SendToCharacter.WriteLine(context, $"Socket: {socket}");
        SendToCharacter.WriteLine(
            context,
            $"Vnum: {VnumOf(victim)}"
            + $"  Format: {(victim.IsNpc ? prototype is null ? "unknown" : prototype.NewFormat ? "new" : "old" : "pc")}"
            + $"  Race: {RaceTable.At(victim.Race)?.Name ?? "unknown"}"
            + $"  Group: {(victim.IsNpc ? victim.Group : 0)}"
            + $"  Sex: {SexName(victim.Sex)}"
            + $"  Room: {victim.InRoom?.Vnum ?? 0}");

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(
                context,
                $"Count: {context.World.CountMobiles(VnumOf(victim))}"
                + $"  Killed: {prototype?.Killed ?? 0}");
        }

        SendToCharacter.WriteLine(
            context,
            $"Str: {victim.PermStats[Stats.Strength]}({victim.GetCurrentStat(Stats.Strength)})"
            + $"  Int: {victim.PermStats[Stats.Intelligence]}({victim.GetCurrentStat(Stats.Intelligence)})"
            + $"  Wis: {victim.PermStats[Stats.Wisdom]}({victim.GetCurrentStat(Stats.Wisdom)})"
            + $"  Dex: {victim.PermStats[Stats.Dexterity]}({victim.GetCurrentStat(Stats.Dexterity)})"
            + $"  Con: {victim.PermStats[Stats.Constitution]}({victim.GetCurrentStat(Stats.Constitution)})");

        ref Vitals vitals = ref victim.Vitals;

        SendToCharacter.WriteLine(
            context,
            $"Hp: {vitals.Hit}/{vitals.MaxHit}  Mana: {vitals.Mana}/{vitals.MaxMana}"
            + $"  Move: {vitals.Move}/{vitals.MaxMove}  Practices: {(actor.IsNpc ? 0 : victim.Practice)}");

        SendToCharacter.WriteLine(
            context,
            $"Lv: {victim.Level}"
            + $"  Class: {(victim.IsNpc ? "mobile" : ClassTable.NameOf(victim.Class).ToString())}"
            + $"  Align: {victim.Alignment}  Exp: {victim.Experience}");

        SendToCharacter.WriteLine(
            context,
            $"Platinum: {victim.Currency.Platinum}  Gold: {victim.Currency.Gold}"
            + $"  Silver: {victim.Currency.Silver}");

        SendToCharacter.WriteLine(
            context,
            $"Armor: pierce: {CombatMath.ArmorRating(victim, CombatMath.ArmorPierce)}"
            + $"  bash: {CombatMath.ArmorRating(victim, CombatMath.ArmorBash)}"
            + $"  slash: {CombatMath.ArmorRating(victim, CombatMath.ArmorSlash)}"
            + $"  magic: {CombatMath.ArmorRating(victim, CombatMath.ArmorExotic)}");

        SendToCharacter.WriteLine(
            context,
            $"Hit: {CombatMath.HitRoll(victim)}  Dam: {CombatMath.DamRoll(victim)}"
            + $"  Saves: {victim.SavingThrow}"
            + $"  Size: {SizeName(victim.Size)}  Position: {PositionName(victim.Position)}"
            + $"  Wimpy: {victim.Wimpy}");

        if (victim.IsNpc && prototype is { NewFormat: true })
        {
            SendToCharacter.WriteLine(
                context,
                $"Damage: {victim.Damage.Count}d{victim.Damage.Sides}"
                + $"  Message:  {AttackTable.NounOf(victim.DamageType).ToString()}");
        }

        SendToCharacter.WriteLine(
            context,
            $"Fighting: {victim.Fighting?.Name ?? "(none)"}");

        if (!victim.IsNpc)
        {
            SendToCharacter.WriteLine(
                context,
                $"Thirst: {victim.Conditions[Conditions.Thirst]}"
                + $"  Hunger: {victim.Conditions[Conditions.Hunger]}"
                + $"  Full: {victim.Conditions[Conditions.Full]}"
                + $"  Drunk: {victim.Conditions[Conditions.Drunk]}"
                + $"  Quest: {victim.QuestPoints}");
        }

        SendToCharacter.WriteLine(
            context,
            $"Carry number: {victim.CarryNumber}  Carry weight: {victim.CarryWeight / 10}");

        if (!victim.IsNpc)
        {
            long now = context.World.NowSeconds;

            SendToCharacter.WriteLine(
                context,
                $"Age: {PlayerClock.Age(victim, now)}"
                + $"  Played: {PlayerClock.HoursPlayed(victim, now)}"
                + $"  Last Level: {victim.LastLevel}"
                + $"  Timer: {victim.Timer}");
        }

        SendToCharacter.WriteLine(context, $"Act: {FlagNames.Act((ulong)victim.Act)}");

        if (victim.Comm != CommFlags.None)
        {
            SendToCharacter.WriteLine(context, $"Comm: {FlagNames.Comm(victim.Comm)}");
        }

        if (victim.IsNpc && victim.Offense != OffenseFlags.None)
        {
            SendToCharacter.WriteLine(context, $"Offense: {FlagNames.Offense(victim.Offense)}");
        }

        if (victim.Immunity != ImmunityFlags.None)
        {
            SendToCharacter.WriteLine(context, $"Immune: {FlagNames.Immunity(victim.Immunity)}");
        }

        if (victim.Resistance != ResistanceFlags.None)
        {
            SendToCharacter.WriteLine(context, $"Resist: {FlagNames.Resistance(victim.Resistance)}");
        }

        if (victim.Vulnerability != VulnerabilityFlags.None)
        {
            SendToCharacter.WriteLine(
                context,
                $"Vulnerable: {FlagNames.Vulnerability(victim.Vulnerability)}");
        }

        SendToCharacter.WriteLine(context, $"Form: {FlagNames.Form(victim.Form)}");
        SendToCharacter.WriteLine(context, $"Parts: {FlagNames.Parts(victim.Parts)}");

        if (victim.AffectedBy != AffectedBy.None)
        {
            SendToCharacter.WriteLine(context, $"Affected by {FlagNames.Affected(victim.AffectedBy)}");
        }

        if (victim.ShieldedBy != ShieldFlags.None)
        {
            SendToCharacter.WriteLine(context, $"Shielded by {FlagNames.Shield(victim.ShieldedBy)}");
        }

        SendToCharacter.WriteLine(
            context,
            $"Master: {victim.Master?.Name ?? "(none)"}"
            + $"  Leader: {victim.Leader?.Name ?? "(none)"}"
            + $"  Pet: {victim.Pet?.Name ?? "(none)"}");

        SendToCharacter.WriteLine(
            context,
            $"Short description: {victim.ShortDescription}");
        SendToCharacter.WriteLine(
            context,
            $"Long  description: {(victim.LongDescription.Length > 0 ? victim.LongDescription : "(none)")}");

        foreach (Affect affect in victim.Affects)
        {
            SendToCharacter.WriteLine(
                context,
                $"Spell: '{SkillTable.NameOf(affect.Type).ToString()}' modifies"
                + $" {ApplyLocations.NameOf(affect.Location).ToString()} by {affect.Modifier}"
                + $" for {affect.Duration} hours with bits"
                + $" {(affect.Where == AffectWhere.Shields ? FlagNames.Shield((ShieldFlags)affect.BitVector) : FlagNames.Affected((AffectedBy)affect.BitVector))}"
                + $", level {affect.Level}.");
        }
    }

    private static void WriteSpellList(in CommandContext context, string header, int[] values)
    {
        SendToCharacter.Write(context, header);

        for (int slot = 1; slot <= 4; slot++)
        {
            if (IsSkillIndex(values[slot]))
            {
                SendToCharacter.Write(context, $" '{SkillTable.NameOf(values[slot]).ToString()}'");
            }
        }

        SendToCharacter.WriteLine(context, ".");
    }

    private static void WriteObjectOwnership(in CommandContext context, ObjectData prototype)
    {
        if (prototype.Clan > 0)
        {
            SendToCharacter.WriteLine(
                context,
                $"This object is owned by the [{{M{ClanTable.NameOf(prototype.Clan)}}}{{x] clan.");
        }

        if (prototype.Class > 0)
        {
            SendToCharacter.WriteLine(
                context,
                $"This object may only be used by a {ClassTable.NameOf(prototype.Class).ToString()}.");
        }
    }

    private static void WriteObjectAffects(in CommandContext context, GameObject item, ObjectData prototype)
    {
        if (item.Affects.Count > 0 || prototype.ExtraDescriptions.Count > 0)
        {
            SendToCharacter.WriteLine(
                context,
                ExtraKeywordsLine("Extra description keywords:", prototype.ExtraDescriptions));
        }

        foreach (Affect affect in item.Affects)
        {
            WriteObjectAffect(context, affect, withDuration: true);
        }

        if (item.Enchanted)
        {
            return;
        }

        foreach (AffectData affect in prototype.Affects)
        {
            WriteObjectPrototypeAffect(context, affect);
        }
    }

    private static void WriteObjectAffect(in CommandContext context, Affect affect, bool withDuration)
    {
        string duration = withDuration && affect.Duration > -1
            ? $", {affect.Duration} hours."
            : ".";

        SendToCharacter.WriteLine(
            context,
            $"Affects {ApplyLocations.NameOf(affect.Location).ToString()} by {affect.Modifier},"
            + $" level {affect.Level}{duration}");

        WriteAffectBit(context, affect.Where, affect.BitVector);
    }

    private static void WriteObjectPrototypeAffect(in CommandContext context, AffectData affect)
    {
        SendToCharacter.WriteLine(
            context,
            $"Affects {ApplyLocations.NameOf(affect.Location).ToString()} by {affect.Modifier},"
            + $" level {affect.Level}.");

        WriteAffectBit(context, affect.Where, affect.BitVector);
    }

    private static void WriteAffectBit(in CommandContext context, AffectWhere where, ulong bitVector)
    {
        if (bitVector == 0)
        {
            return;
        }

        string line = where switch
        {
            AffectWhere.Affects => $"Adds {FlagNames.Affected((AffectedBy)bitVector)} affect.",
            AffectWhere.Weapon => $"Adds {FlagNames.Weapon((WeaponFlags)bitVector)} weapon flags.",
            AffectWhere.Object => $"Adds {FlagNames.Extra((ExtraFlags)bitVector)} object flag.",
            AffectWhere.Immune => $"Adds immunity to {FlagNames.Immunity((ImmunityFlags)bitVector)}.",
            AffectWhere.Resist => $"Adds resistance to {FlagNames.Resistance((ResistanceFlags)bitVector)}.",
            AffectWhere.Vulnerable =>
                $"Adds vulnerability to {FlagNames.Vulnerability((VulnerabilityFlags)bitVector)}.",
            AffectWhere.Shields => $"Adds {FlagNames.Shield((ShieldFlags)bitVector)} shield.",
            _ => $"Unknown bit {(int)where}: {bitVector}",
        };

        SendToCharacter.WriteLine(context, line);
    }

    // ---- shared helpers ----

    private static string WeaponTypeName(int weaponType) => weaponType switch
    {
        WeaponTypes.Exotic => "exotic",
        WeaponTypes.Sword => "sword",
        WeaponTypes.Dagger => "dagger",
        WeaponTypes.Spear => "spear/staff",
        WeaponTypes.Mace => "mace/club",
        WeaponTypes.Axe => "axe",
        WeaponTypes.Flail => "flail",
        WeaponTypes.Whip => "whip",
        WeaponTypes.Polearm => "polearm",
        _ => "unknown",
    };

    private static string SexName(int sex) => sex switch
    {
        1 => "male",
        2 => "female",
        _ => "neutral",
    };

    private static string SizeName(int size) => size switch
    {
        Sizes.Tiny => "tiny",
        Sizes.Small => "small",
        Sizes.Medium => "medium",
        Sizes.Large => "large",
        Sizes.Huge => "huge",
        Sizes.Giant => "giant",
        _ => "unknown",
    };

    private static string PositionName(int position) => position switch
    {
        Positions.Dead => "dead",
        Positions.Mortal => "mortal",
        Positions.Incap => "incap",
        Positions.Stunned => "stunned",
        Positions.Sleeping => "sleeping",
        Positions.Resting => "resting",
        Positions.Sitting => "sitting",
        Positions.Fighting => "fighting",
        Positions.Standing => "standing",
        _ => "unknown",
    };
}
