// Ported from RoT 1.4 (ROT1_4Src/src/act_obj.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Dice;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The two donation verbs: <c>do_donate</c> (<c>act_obj.c:433</c>) and <c>do_cdonate</c>
/// (<c>act_obj.c:529</c>).
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Both take one object at a time out of the actor's pack and drop it into a <c>ITEM_PIT</c>
/// somewhere in the world. The clan version looks for the clan's own pit first and falls back to
/// the public one, which is why a clanned character can still donate when their hall pit has not
/// been placed. The refusals are the same in both, so they share one implementation.
/// </para>
/// <para>
/// The pit's own decay rule is kept: a pit that cannot be picked up stamps a timer on what it
/// swallows, so a donation eventually rots instead of piling up for ever.
/// </para>
/// </remarks>
public static class DonationCommands
{
    /// <summary>Shortest timer a donation can carry, in pulses.</summary>
    public const int MinimumRot = 100;

    /// <summary>Longest timer a donation can carry, in pulses.</summary>
    public const int MaximumRot = 200;

    /// <summary>Shown by <c>donate</c> with no argument.</summary>
    public const string DonateWhatLine = "Donate what?";

    /// <summary>Shown by <c>cdonate</c> with no argument.</summary>
    public const string ClanDonateWhatLine = "Clan Donate what?";

    /// <summary>Refusal for the <c>all</c> form, which neither verb supports.</summary>
    public const string OneAtATimeLine = "One item at a time please.";

    /// <summary>Refusal when no pit exists in the world.</summary>
    public const string NoPitLine = "I can't seem to find the donation pit!";

    /// <summary>Refusal for an object the actor does not carry.</summary>
    public const string NotCarriedLine = "You do not have that item.";

    /// <summary>Refusal for an object flagged undroppable.</summary>
    public const string CannotLetGoLine = "You can't let go of it.";

    /// <summary>Refusal for a quest item.</summary>
    public const string QuestItemLine = "You can't donate a quest item.";

    /// <summary>Refusal for an object that would melt when dropped.</summary>
    public const string WouldMeltLine = "You have a feeling noone's going to want that.";

    /// <summary>Refusal for trash.</summary>
    public const string NotATrashCanLine = "The donation pit is not a trash can.";

    /// <summary>Refusal for a weight-reducing container.</summary>
    public const string BadIdeaLine = "You have a feeling that would be a bad idea.";

    /// <summary>Refusal when the pit is full.</summary>
    public const string PitFullLine = "The donation pit can't hold that.";

    /// <summary>Runs <c>donate</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried object.</param>
    public static void Donate(in CommandContext context, ReadOnlySpan<char> argument) =>
        Execute(context, argument, DonateWhatLine, ObjectVnums.Pit);

    /// <summary>Runs <c>cdonate</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Keyword of a carried object.</param>
    public static void ClanDonate(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character ch = context.Character;
        int clanPit = ClanTable.At(ch.Clan).Pit;

        if (clanPit > 0 && FindPit(context.World, clanPit) is not null)
        {
            Execute(context, argument, ClanDonateWhatLine, clanPit);
            return;
        }

        Execute(context, argument, ClanDonateWhatLine, ObjectVnums.Pit);
    }

    private static void Execute(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        string whatLine,
        int pitVnum)
    {
        Character ch = context.Character;

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, whatLine);
            return;
        }

        if (name.StartsWith("all", StringComparison.OrdinalIgnoreCase))
        {
            SendToCharacter.WriteLine(context, OneAtATimeLine);
            return;
        }

        if (FindPit(context.World, pitVnum) is not GameObject pit)
        {
            SendToCharacter.WriteLine(context, NoPitLine);
            return;
        }

        if (ObjectSearch.FindCarried(ch, name) is not GameObject item)
        {
            SendToCharacter.WriteLine(context, NotCarriedLine);
            return;
        }

        if (!ObjectSearch.CanDrop(ch, item))
        {
            SendToCharacter.WriteLine(context, CannotLetGoLine);
            return;
        }

        if ((item.ExtraFlags & ExtraFlags.Quest) != 0)
        {
            SendToCharacter.WriteLine(context, QuestItemLine);
            return;
        }

        if ((item.ExtraFlags & ExtraFlags.MeltDrop) != 0)
        {
            SendToCharacter.WriteLine(context, WouldMeltLine);
            return;
        }

        if (item.Prototype.ItemType == ItemTypes.Trash)
        {
            SendToCharacter.WriteLine(context, NotATrashCanLine);
            return;
        }

        if (item.Prototype.ItemType == ItemTypes.Container && item.Value[4] != 100)
        {
            SendToCharacter.WriteLine(context, BadIdeaLine);
            return;
        }

        if (item.TotalWeight + pit.TrueWeight > pit.Value[0] * 10
            || item.TotalWeight > pit.Value[3] * 10)
        {
            SendToCharacter.WriteLine(context, PitFullLine);
            return;
        }

        if (!pit.IsTakeable)
        {
            if (item.Timer != 0)
            {
                item.ExtraFlags |= ExtraFlags.HadTimer;
            }
            else
            {
                item.Timer = Roll.Range(context.Generator, MinimumRot, MaximumRot);
            }
        }

        item.MoveInto(pit);

        Act.Write(
            context,
            "$p glows {Mpurple{x, then disappears from $n's inventory.",
            ActTarget.ToRoom,
            obj: item,
            victimObject: pit);
        Act.Write(context, "$p glows {Mpurple{x, then disappears..", ActTarget.ToChar, obj: item);
    }

    private static GameObject? FindPit(MudWorld world, int vnum)
    {
        foreach (GameObject item in world.GameObjects)
        {
            if (item.Vnum == vnum && item.Prototype.ItemType == ItemTypes.Pit && item.InRoom is not null)
            {
                return item;
            }
        }

        return null;
    }
}
