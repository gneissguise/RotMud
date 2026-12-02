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
public static class StaffInspectionCommands
{
    /// <summary>Header for a bare <c>stat</c>.</summary>
    public const string StatSyntaxLine = "Syntax:";

    /// <summary>First usage line.</summary>
    public const string StatUsagePlainLine = "  stat <name>";

    /// <summary>Second usage line.</summary>
    public const string StatUsageObjectLine = "  stat obj <name>";

    /// <summary>Third usage line.</summary>
    public const string StatUsageMobileLine = "  stat mob <name>";

    /// <summary>Fourth usage line.</summary>
    public const string StatUsageRoomLine = "  stat room <number>";

    /// <summary>Reply when the bare-word fallback finds nothing.</summary>
    public const string StatNothingLine = "Nothing by that name found anywhere.";

    /// <summary>Reply when a room search finds nothing.</summary>
    public const string StatNoLocationLine = "No such location.";

    /// <summary>Reply when a room refuses visitors.</summary>
    public const string StatPrivateRoomLine = "That room is private right now.";

    /// <summary>Refusal for a bare <c>stat obj</c>.</summary>
    public const string StatObjectWhatLine = "Stat what?";

    /// <summary>Reply when an object is nowhere.</summary>
    public const string StatNoObjectLine = "Nothing like that in hell, earth, or heaven.";

    /// <summary>Refusal for a bare <c>stat mob</c>.</summary>
    public const string StatMobileWhatLine = "Stat whom?";

    /// <summary>Refusal for <c>mwhere</c>.</summary>
    public const string MWhereWhatLine = "Find what?";

    /// <summary>Refusal for <c>owhere</c>.</summary>
    public const string OWhereWhatLine = "Find what?";

    /// <summary>Reply when no object matches <c>owhere</c>.</summary>
    public const string OWhereNothingLine = "Nothing like that in heaven or earth.";

    /// <summary>Refusal for a bare <c>string</c>, first line.</summary>
    public const string StringSyntaxLine = "Syntax:";

    /// <summary>Character form of <c>string</c>.</summary>
    public const string StringCharacterUsageLine = "  string char <name> <field> <string>";

    /// <summary>Character fields.</summary>
    public const string StringCharacterFieldsLine = "    fields: name short long title who spec";

    /// <summary>Object form of <c>string</c>.</summary>
    public const string StringObjectUsageLine = "  string obj  <name> <field> <string>";

    /// <summary>Object fields.</summary>
    public const string StringObjectFieldsLine = "    fields: name short long extended";

    /// <summary>Refusal when a field is aimed at the wrong kind of target.</summary>
    public const string StringNotOnPlayersLine = "Not on PC's.";

    /// <summary>Refusal when a mobile field is aimed at a player.</summary>
    public const string StringNotOnMobilesLine = "Not on NPC's.";

    /// <summary>Refusal when the target is at or above the editor's level.</summary>
    public const string StringRefusedLine = "That will not be done.";

    /// <summary>Refusal for a first-tier mortal's <c>who</c> field.</summary>
    public const string StringFirstTierLine = "Not on 1st tier mortals.";

    /// <summary>Reply when a spec function name matches nothing.</summary>
    public const string StringNoSpecLine = "No such spec fun.";

    /// <summary>Refusal when an exit object is edited.</summary>
    public const string StringExitObjectLine = "You cannot modify exit objects.";

    /// <summary>Extra description usage.</summary>
    public const string StringExtraDescriptionUsageLine = "Syntax: oset <object> ed <keyword> <string>";

    /// <summary>Length the <c>who</c> field pads to, the source's ten-column card.</summary>
    public const int WhoFieldLength = 10;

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
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        Room? room = name.IsEmpty
            ? ch.InRoom
            : ImmortalTravelCommands.FindLocation(context, name);

        if (room is null)
        {
            SendToCharacter.WriteLine(context, StatNoLocationLine);
            return;
        }

        if (!ReferenceEquals(room, ch.InRoom)
            && Visibility.RoomIsPrivate(ch, room)
            && TrustResolver.Resolve(ch) < Levels.MaxLevel)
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
            if (Visibility.CanSee(ch, person, context.World))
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
        Character ch = context.Character;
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
                : Visibility.CanSee(ch, carrier, context.World) ? carrier.Name : "someone");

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
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, StatMobileWhatLine);
            return;
        }

        Character? victim = WorldSearch.FindCharacter(context, argument);

        if (victim is null || (victim.Level > ch.Level && victim.Level == Levels.MaxLevel))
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
            + $"  Move: {vitals.Move}/{vitals.MaxMove}  Practices: {(ch.IsNpc ? 0 : victim.Practice)}");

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

    /// <summary>Runs <c>memory</c>: the loaded-table counts.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Unused.</param>
    public static void Memory(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        MudWorld world = context.World;

        SendToCharacter.WriteLine(context, $"Affects {VerbText.PadNumber(CountAffects(world), 5)}");
        SendToCharacter.WriteLine(context, $"Areas   {VerbText.PadNumber(world.Areas.Count, 5)}");
        SendToCharacter.WriteLine(context, $"ExDes   {VerbText.PadNumber(CountExtraDescriptions(world), 5)}");
        SendToCharacter.WriteLine(context, $"Exits   {VerbText.PadNumber(CountExits(world), 5)}");
        SendToCharacter.WriteLine(context, $"Helps   {VerbText.PadNumber(world.Helps.Count, 5)}");
        SendToCharacter.WriteLine(context, $"Socials {VerbText.PadNumber(world.Socials.Count, 5)}");
        SendToCharacter.WriteLine(
            context,
            $"Mobs    {VerbText.PadNumber(world.MobilePrototypeCount, 5)}({CountNewFormatMobiles(world)} new format)");
        SendToCharacter.WriteLine(context, $"(in use){VerbText.PadNumber(world.Characters.Count, 5)}");
        SendToCharacter.WriteLine(
            context,
            $"Objs    {VerbText.PadNumber(world.ObjectPrototypeCount, 5)}({CountNewFormatObjects(world)} new format)");
        SendToCharacter.WriteLine(context, $"Resets  {VerbText.PadNumber(CountResets(world), 5)}");
        SendToCharacter.WriteLine(context, $"Rooms   {VerbText.PadNumber(world.Rooms.Count, 5)}");
        SendToCharacter.WriteLine(context, $"Shops   {VerbText.PadNumber(world.ShopCount, 5)}");
        SendToCharacter.WriteLine(
            context,
            $"Heap    {VerbText.PadNumber((int)(GC.GetTotalMemory(false) / 1024), 5)} KiB managed.");
    }

    /// <summary>Runs <c>dump</c>: queues the same report to a file and says nothing.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Unused.</param>
    public static void Dump(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        MudWorld world = context.World;
        StringBuilder report = new();

        report.Append("MobProt\t").Append(world.MobilePrototypeCount).Append('\n');
        report.Append("ObjProt\t").Append(world.ObjectPrototypeCount).Append('\n');
        report.Append("Rooms\t").Append(world.Rooms.Count).Append('\n');
        report.Append("Areas\t").Append(world.Areas.Count).Append('\n');
        report.Append("Resets\t").Append(CountResets(world)).Append('\n');
        report.Append("Exits\t").Append(CountExits(world)).Append('\n');
        report.Append("ExDes\t").Append(CountExtraDescriptions(world)).Append('\n');
        report.Append("Helps\t").Append(world.Helps.Count).Append('\n');
        report.Append("Socials\t").Append(world.Socials.Count).Append('\n');
        report.Append("Shops\t").Append(world.ShopCount).Append('\n');
        report.Append("Chars\t").Append(world.Characters.Count).Append('\n');
        report.Append("Objs\t").Append(world.GameObjects.Count).Append('\n');
        report.Append("Affects\t").Append(CountAffects(world)).Append('\n');
        report.Append("Heap\t").Append(GC.GetTotalMemory(false)).Append('\n');

        context.Sink.LogReport("mem", context.Character, report.ToString());
    }

    /// <summary>Runs <c>mwhere</c>: where a character is, or who is where.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name to look for, or empty for the player list.</param>
    public static void MWhere(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, string.Empty);

            List<string> lines = [];
            int count = 0;

            foreach (Character candidate in context.World.Characters)
            {
                // A switched body is in the descriptor list, so it is listed here as its
                // puppeteer; an ordinary mobile has no connection and never appears.
                if ((candidate.IsNpc && candidate.Original is null)
                    || candidate.InRoom is not Room room
                    || !Visibility.CanSee(ch, candidate, context.World))
                {
                    continue;
                }

                if (candidate.Level > Levels.MaxLevel - 1 && ch.Level <= Levels.MaxLevel - 1)
                {
                    continue;
                }

                count++;

                lines.Add(candidate.Original is Character staff
                    ? $"{VerbText.PadNumber(count, 3)}) {staff.Name} (in the body of {candidate.ShortDescription})"
                        + $" is in {room.Name} [{room.Vnum}]"
                    : $"{VerbText.PadNumber(count, 3)}) {candidate.Name} is in {room.Name} [{room.Vnum}]");
            }

            WriteLines(context, lines);
            return;
        }

        List<string> matches = [];
        int found = 0;

        foreach (Character candidate in context.World.Characters)
        {
            if (candidate.InRoom is not Room room)
            {
                continue;
            }

            if (!KeywordResolver.IsName(name, candidate.Name))
            {
                continue;
            }

            if (candidate.Level > Levels.MaxLevel - 1 && ch.Level <= Levels.MaxLevel - 1)
            {
                continue;
            }

            found++;

            string label = candidate.IsNpc ? candidate.ShortDescription : candidate.Name;

            matches.Add(
                $"{VerbText.PadNumber(found, 3)}) [{VerbText.PadNumber(VnumOf(candidate), 5)}]"
                + $" {VerbText.Pad(label, 28)} [{VerbText.PadNumber(room.Vnum, 5)}] {room.Name}");
        }

        if (found == 0)
        {
            Act.Write(context, "You didn't find any $T.", ActTarget.ToChar, text: name);
            return;
        }

        WriteLines(context, matches);
    }

    /// <summary>Runs <c>owhere</c>: where an object is.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Object keywords.</param>
    public static void OWhere(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, OWhereWhatLine);
            return;
        }

        const int MaximumFound = 200;
        List<string> lines = [];
        int number = 0;

        // do_owhere numbers from object_list (act_wiz.c:2372), which the source head-links
        // (db.c:2459), so the newest object comes first. Milestone 11.18 in ROADMAP.md.
        for (int index = context.World.GameObjects.Count - 1; index >= 0; index--)
        {
            GameObject item = context.World.GameObjects[index];

            if (!Visibility.CanSeeObject(ch, item)
                || !KeywordResolver.IsName(name, item.Keywords)
                || ch.Level < item.Level
                || (item.CarriedBy is Character holder && !Visibility.CanSee(ch, holder, context.World)))
            {
                continue;
            }

            number++;

            GameObject outermost = item;
            while (outermost.InObject is GameObject parent)
            {
                outermost = parent;
            }

            string line;

            if (outermost.CarriedBy is Character carrier
                && Visibility.CanSee(ch, carrier, context.World)
                && carrier.InRoom is Room carriedRoom)
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is carried by"
                    + $" {SendToCharacter.Pers(carrier)} [Room {carriedRoom.Vnum}]";
            }
            else if (outermost.InRoom is Room floor)
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is in"
                    + $" {floor.Name} [Room {floor.Vnum}]";
            }
            else
            {
                line = $"{VerbText.PadNumber(number, 3)}) {item.ShortDescription} is somewhere";
            }

            lines.Add(line);

            if (number >= MaximumFound)
            {
                break;
            }
        }

        if (number == 0)
        {
            SendToCharacter.WriteLine(context, OWhereNothingLine);
            return;
        }

        WriteLines(context, lines);
    }

    /// <summary>Runs <c>string</c>: rewrite one field of a character or an object.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Kind, name, field, then the replacement text.</param>
    public static void String(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        ReadOnlySpan<char> kind = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> name = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> field = ArgumentReader.Word(rest, out rest);
        ReadOnlySpan<char> text = rest;

        if (kind.IsEmpty || name.IsEmpty || field.IsEmpty)
        {
            WriteStringSyntax(context);
            return;
        }

        if (IsPrefix(kind, "character")
            || IsPrefix(kind, "mobile"))
        {
            StringCharacter(context, name, field, text);
            return;
        }

        if (IsPrefix(kind, "object"))
        {
            StringObject(context, ch, name, field, rest);
            return;
        }

        WriteStringSyntax(context);
    }

    /// <summary>Reply shared by the two world searches when the target is not found.</summary>
    private const string TheyArentHereLine = "They aren't here.";

    // ---- character fields ----

    private static void StringCharacter(
        in CommandContext context,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> text)
    {
        Character ch = context.Character;

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        // A mobile that has been re-stringified belongs to no area any more.
        victim.Zone = null;

        if (victim.Level >= ch.Level && !ReferenceEquals(victim, ch))
        {
            SendToCharacter.WriteLine(context, StringRefusedLine);
            return;
        }

        if (IsPrefix(field, "who"))
        {
            WriteWhoField(context, ch, victim, text);
            return;
        }

        if (text.IsEmpty)
        {
            WriteStringSyntax(context);
            return;
        }

        if (IsPrefix(field, "name"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnPlayersLine);
                return;
            }

            victim.Name = text.ToString();
            return;
        }

        if (IsPrefix(field, "short"))
        {
            victim.ShortDescription = text.ToString();
            return;
        }

        if (IsPrefix(field, "long"))
        {
            victim.LongDescription = string.Concat(text, "\n\r");
            return;
        }

        if (IsPrefix(field, "title"))
        {
            if (victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnMobilesLine);
                return;
            }

            victim.Title = text.Length == 0 ? "" : string.Concat(" ", text);
            victim.Act |= (ActFlags)PlayerFlags.SetTitle;
            return;
        }

        if (IsPrefix(field, "spec"))
        {
            if (!victim.IsNpc)
            {
                SendToCharacter.WriteLine(context, StringNotOnPlayersLine);
                return;
            }

            if (victim.Prototype is not MobileData prototype || !SpecFuns.TryLookup(text, out SpecFun function))
            {
                SendToCharacter.WriteLine(context, StringNoSpecLine);
                return;
            }

            // The source returns silently on success, so the builder sees nothing.
            prototype.SpecFun = function;
            return;
        }

        WriteStringSyntax(context);
    }

    /// <summary>
    /// Writes the <c>who</c> description, the card the <c>who</c> listing shows.
    /// </summary>
    /// <remarks>
    /// The source builds a ten-column card out of the argument, copies colour tokens through
    /// pair by pair, stops counting at ten visible characters, pads to ten, and appends a
    /// reset. That is what makes a <c>who</c> entry line up whatever colour the writer used.
    /// </remarks>
    private static void WriteWhoField(
        in CommandContext context,
        Character ch,
        Character victim,
        ReadOnlySpan<char> text)
    {
        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, StringNotOnMobilesLine);
            return;
        }

        if (ch.Level < Levels.MaxLevel - 1
            && victim.Level < Levels.Hero
            && victim.Class < Levels.TierClassMinimum)
        {
            SendToCharacter.WriteLine(context, StringFirstTierLine);
            return;
        }

        StringBuilder card = new();
        int counted = 0;

        for (int index = 0; index < text.Length && counted < WhoFieldLength; index++)
        {
            if (text[index] != '{')
            {
                card.Append(text[index]);
                counted++;
                continue;
            }

            if (index + 1 >= text.Length)
            {
                card.Append(text[index]);
                counted++;
                continue;
            }

            // A doubled brace is a literal brace; anything else is a colour token and is
            // carried through without counting toward the visible width.
            card.Append('{').Append(text[index + 1]);
            index++;

            if (text[index] == '{')
            {
                counted++;
            }
        }

        card.Append("{0");

        while (counted < WhoFieldLength)
        {
            card.Append(' ');
            counted++;
        }

        victim.WhoDescription = card.ToString();
    }

    // ---- object fields ----

    private static void StringObject(
        in CommandContext context,
        Character ch,
        ReadOnlySpan<char> name,
        ReadOnlySpan<char> field,
        ReadOnlySpan<char> text)
    {
        if (WorldSearch.FindObject(context, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, StatNoObjectLine);
            return;
        }

        if (item.ItemType == ItemTypes.Exit)
        {
            SendToCharacter.WriteLine(context, StringExitObjectLine);
            return;
        }

        if (IsPrefix(field, "name"))
        {
            item.Keywords = text.ToString();
            return;
        }

        if (IsPrefix(field, "short"))
        {
            item.ShortDescription = text.ToString();
            return;
        }

        if (IsPrefix(field, "long"))
        {
            item.Description = text.ToString();
            return;
        }

        if (IsPrefix(field, "ed")
            || IsPrefix(field, "extended"))
        {
            ReadOnlySpan<char> keyword = ArgumentReader.Word(text, out ReadOnlySpan<char> description);

            if (description.IsEmpty)
            {
                SendToCharacter.WriteLine(context, StringExtraDescriptionUsageLine);
                return;
            }

            // Extra descriptions hang off the prototype in this port, so the edit is made on
            // the shared list and the instance reads it from there.
            item.Prototype.ExtraDescriptions.Insert(
                0,
                new ExtraDescription
                {
                    Keywords = keyword.ToString(),
                    Description = string.Concat(description, "\n\r"),
                });

            return;
        }

        _ = ch;
        WriteStringSyntax(context);
    }

    // ---- object dump helpers ----

    private static void WriteObjectExtras(in CommandContext context, GameObject item, ObjectData prototype)
    {
        switch (prototype.ItemType)
        {
            case ItemTypes.Scroll:
            case ItemTypes.Potion:
            case ItemTypes.Pill:
                WriteSpellList(context, $"Level {item.Value[0]} spells of:", item.Value);
                return;

            case ItemTypes.Wand:
            case ItemTypes.Staff:
                SendToCharacter.Write(
                    context,
                    $"Has {item.Value[1]}({item.Value[2]}) charges of level {item.Value[0]}");

                if (IsSkillIndex(item.Value[3]))
                {
                    SendToCharacter.Write(context, $" '{SkillTable.NameOf(item.Value[3]).ToString()}'");
                }

                SendToCharacter.WriteLine(context, ".");
                return;

            case ItemTypes.DrinkContainer:
                SendToCharacter.WriteLine(
                    context,
                    $"It holds {Liquids.ColourOf(item.Value[2])}-colored {Liquids.NameOf(item.Value[2])}.");
                return;

            case ItemTypes.Weapon:
                SendToCharacter.WriteLine(context, $"Weapon type is {WeaponTypeName(item.Value[0])}");
                SendToCharacter.WriteLine(
                    context,
                    prototype.NewFormat
                        ? $"Damage is {item.Value[1]}d{item.Value[2]}"
                            + $" (average {(1 + item.Value[2]) * item.Value[1] / 2})"
                        : $"Damage is {item.Value[1]} to {item.Value[2]}"
                            + $" (average {(item.Value[1] + item.Value[2]) / 2})");
                SendToCharacter.WriteLine(
                    context,
                    $"Damage noun is {AttackTable.NounOf(item.Value[3]).ToString()}.");

                if (item.Value[4] != 0)
                {
                    SendToCharacter.WriteLine(
                        context,
                        $"Weapons flags: {FlagNames.Weapon((WeaponFlags)item.Value[4])}");
                }

                return;

            case ItemTypes.Armor:
                SendToCharacter.WriteLine(
                    context,
                    $"Armor class is {item.Value[0]} pierce, {item.Value[1]} bash,"
                    + $" {item.Value[2]} slash, and {item.Value[3]} vs. magic");
                return;

            case ItemTypes.Container:
            case ItemTypes.Pit:
                SendToCharacter.WriteLine(
                    context,
                    $"Capacity: {item.Value[0]}#  Maximum weight: {item.Value[3]}#"
                    + $"  flags: {FlagNames.Container(item.Value[1])}");

                if (item.Value[4] != 100)
                {
                    SendToCharacter.WriteLine(context, $"Weight multiplier: {item.Value[4]}%");
                }

                return;

            default:
                return;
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

    private static void WriteStringSyntax(in CommandContext context)
    {
        SendToCharacter.WriteLine(context, StringSyntaxLine);
        SendToCharacter.WriteLine(context, StringCharacterUsageLine);
        SendToCharacter.WriteLine(context, StringCharacterFieldsLine);
        SendToCharacter.WriteLine(context, StringObjectUsageLine);
        SendToCharacter.WriteLine(context, StringObjectFieldsLine);
    }

    private static void WriteLines(in CommandContext context, List<string> lines)
    {
        foreach (string line in lines)
        {
            SendToCharacter.WriteLine(context, line);
        }
    }

    private static string ExtraKeywordsLine(string header, List<ExtraDescription> descriptions)
    {
        StringBuilder builder = new();
        builder.Append(header).Append(" '");

        for (int index = 0; index < descriptions.Count; index++)
        {
            if (index > 0)
            {
                builder.Append(' ');
            }

            builder.Append(descriptions[index].Keywords);
        }

        builder.Append("'.");
        return builder.ToString();
    }

    private static bool IsPrefix(ReadOnlySpan<char> word, ReadOnlySpan<char> keyword) =>
        keyword.StartsWith(word, StringComparison.OrdinalIgnoreCase);

    private static bool IsSkillIndex(int value) => value >= 0 && value < SkillTable.Count;

    /// <summary>The vnum of a mobile instance, or zero for a player.</summary>
    private static int VnumOf(Character character) =>
        character.IsNpc ? character.Prototype?.Vnum ?? 0 : 0;

    /// <summary>The remote address behind a character, or <c>(none)</c> without a session.</summary>
    private static string SessionHost(in CommandContext context, Character character)
    {
        if (context.Connections is not IConnectionDirectory connections)
        {
            return "(none)";
        }

        foreach (SessionInfo session in connections.Snapshot())
        {
            if (ReferenceEquals(session.Character, character))
            {
                return session.Host;
            }
        }

        return "(none)";
    }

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

    private static int CountAffects(MudWorld world)
    {
        int count = 0;

        foreach (Character character in world.Characters)
        {
            count += character.Affects.Count;
        }

        foreach (GameObject item in world.GameObjects)
        {
            count += item.Affects.Count;
        }

        return count;
    }

    private static int CountExits(MudWorld world)
    {
        int count = 0;

        foreach (Room room in world.Rooms)
        {
            foreach (Exit? exit in room.Exits)
            {
                if (exit is not null)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static int CountExtraDescriptions(MudWorld world)
    {
        int count = 0;

        foreach (Room room in world.Rooms)
        {
            count += room.Prototype.ExtraDescriptions.Count;
        }

        return count;
    }

    private static int CountResets(MudWorld world)
    {
        int count = 0;

        foreach (Room room in world.Rooms)
        {
            count += room.Prototype.Resets.Count;
        }

        return count;
    }

    private static int CountNewFormatMobiles(MudWorld world)
    {
        int count = 0;

        foreach (MobileData mobile in Mobiles(world))
        {
            if (mobile.NewFormat)
            {
                count++;
            }
        }

        return count;
    }

    private static int CountNewFormatObjects(MudWorld world)
    {
        int count = 0;

        foreach (ObjectData prototype in Objects(world))
        {
            if (prototype.NewFormat)
            {
                count++;
            }
        }

        return count;
    }

    private static int ResetCount(MudWorld world, int vnum)
    {
        int count = 0;

        foreach (Room room in world.Rooms)
        {
            foreach (ResetData reset in room.Prototype.Resets)
            {
                if (reset.Command is 'O' or 'P' or 'G' or 'E' && reset.Arg1 == vnum)
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static IEnumerable<MobileData> Mobiles(MudWorld world)
    {
        foreach (Area area in world.Areas)
        {
            foreach (MobileData mobile in area.Mobiles)
            {
                yield return mobile;
            }
        }
    }

    private static IEnumerable<ObjectData> Objects(MudWorld world)
    {
        foreach (Area area in world.Areas)
        {
            foreach (ObjectData prototype in area.Objects)
            {
                yield return prototype;
            }
        }
    }
}
