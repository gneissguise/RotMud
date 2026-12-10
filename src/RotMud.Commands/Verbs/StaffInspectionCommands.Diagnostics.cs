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
