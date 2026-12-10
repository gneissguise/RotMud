// Ported from RoT 1.4 (rot14-src/src/ban.c and rot14-src/src/act_wiz.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using System.Globalization;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The four access verbs: <c>ban</c>, <c>permban</c>, <c>allow</c>, and <c>deny</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Three of them edit the ban list and one sets a player flag, but they share one refusal
/// ladder: the record's own level decides who may change it, and that level is the trust of
/// the staff member who set it rather than anything about the site.
/// </para>
/// <para>
/// The listing streams rather than paging. The source builds a buffer and hands it to
/// <c>page_to_char</c>; the port has no pager yet, and the browser terminal keeps its own
/// scrollback, which is the same deviation the help system records.
/// </para>
/// </remarks>
public static class BanCommands
{
    /// <summary><c>ban</c>: records a temporary ban.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Site, optional type, and wildcards.</param>
    public static void Ban(in CommandContext context, ReadOnlySpan<char> argument) =>
        BanSite(context, argument, permanent: false);

    /// <summary><c>permban</c>: records a ban that survives a restart.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Site, optional type, and wildcards.</param>
    public static void PermBan(in CommandContext context, ReadOnlySpan<char> argument) =>
        BanSite(context, argument, permanent: true);

    /// <summary><c>allow</c>: lifts the ban whose name matches.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the record to remove.</param>
    public static void Allow(in CommandContext context, ReadOnlySpan<char> argument)
    {
        if (context.Bans is not IBanControl bans)
        {
            SendToCharacter.WriteLine(context, NoBanControl);
            return;
        }

        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Remove which site from the ban list?");
            return;
        }

        BanEntry? existing = FindEntry(bans, name);

        if (existing is null)
        {
            SendToCharacter.WriteLine(context, "Site is not banned.");
            return;
        }

        if (existing.Level > TrustResolver.Resolve(context.Character))
        {
            SendToCharacter.WriteLine(context, "You are not powerful enough to lift that ban.");
            return;
        }

        bans.Remove(existing.Name);
        SendToCharacter.WriteLine(context, "Ban on " + existing.Name + " lifted.");
    }

    /// <summary><c>deny</c>: sets <c>PLR_DENY</c> on a player and ends their session.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Name of the player to deny.</param>
    public static void Deny(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "Deny whom?");
            return;
        }

        Character? victim = Comm.Comm.FindWorld(context, actor, name);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, "Not on NPC's.");
            return;
        }

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, "You failed.");
            return;
        }

        victim.Act = (ActFlags)((ulong)victim.Act | (ulong)PlayerFlags.Deny);
        SendToCharacter.WriteLine(context.For(victim), "You are denied access!");
        WiznetBroadcast.Send(
            context,
            "$N denies access to " + victim.Name,
            actor,
            WiznetFlags.Penalties,
            WiznetFlags.Secure,
            0);
        SendToCharacter.WriteLine(context, "OK.");

        context.Sink.SaveCharacter(victim);

        // do_quit refuses while a fight is running, so the source stops it first.
        victim.StopFighting();
        QuitCommand.Execute(context.For(victim), "");
    }

    private const string NoBanControl = "The ban list is not available here.";

    private static void BanSite(in CommandContext context, ReadOnlySpan<char> argument, bool permanent)
    {
        if (context.Bans is not IBanControl bans)
        {
            SendToCharacter.WriteLine(context, NoBanControl);
            return;
        }

        ReadOnlySpan<char> site = ArgumentReader.Word(argument, out ReadOnlySpan<char> rest);
        ReadOnlySpan<char> typeWord = ArgumentReader.Word(rest, out _);

        if (site.IsEmpty)
        {
            List(context, bans);
            return;
        }

        if (!TryResolveKind(typeWord, out BanFlags kind))
        {
            SendToCharacter.WriteLine(context, "Acceptable ban types are all, newbies, and permit.");
            return;
        }

        bool prefix = false;
        bool suffix = false;
        ReadOnlySpan<char> name = site;

        if (name.Length > 0 && name[0] == '*')
        {
            prefix = true;
            name = name[1..];
        }

        if (name.Length > 0 && name[^1] == '*')
        {
            suffix = true;
            name = name[..^1];
        }

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, "You have to ban SOMETHING.");
            return;
        }

        string text = name.ToString();
        BanEntry? existing = FindEntry(bans, name);

        if (existing is not null && existing.Level > TrustResolver.Resolve(context.Character))
        {
            SendToCharacter.WriteLine(context, "That ban was set by a higher power.");
            return;
        }

        BanFlags flags = kind;

        if (prefix)
        {
            flags |= BanFlags.Prefix;
        }

        if (suffix)
        {
            flags |= BanFlags.Suffix;
        }

        if (permanent)
        {
            flags |= BanFlags.Permanent;
        }

        bans.Add(new BanEntry(text, TrustResolver.Resolve(context.Character), flags));
        SendToCharacter.WriteLine(context, text + " has been banned.");
    }

    private static BanEntry? FindEntry(IBanControl bans, ReadOnlySpan<char> name)
    {
        foreach (BanEntry entry in bans.Entries)
        {
            if (name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase))
            {
                return entry;
            }
        }

        return null;
    }

    private static void List(in CommandContext context, IBanControl bans)
    {
        if (bans.Entries.Count == 0)
        {
            SendToCharacter.WriteLine(context, "No sites banned at this time.");
            return;
        }

        SendToCharacter.WriteLine(context, "Banned sites  level  type     status");

        foreach (BanEntry entry in bans.Entries)
        {
            SendToCharacter.WriteLine(
                context,
                string.Format(
                    CultureInfo.InvariantCulture,
                    "{0,-12}    {1,-3}  {2,-7}  {3}",
                    entry.Pattern,
                    entry.Level,
                    TypeName(entry.Flags),
                    entry.IsPermanent ? "perm" : "temp"));
        }
    }

    private static string TypeName(BanFlags flags) => flags switch
    {
        _ when (flags & BanFlags.Newbies) != 0 => "newbies",
        _ when (flags & BanFlags.Permit) != 0 => "permit",
        _ when (flags & BanFlags.All) != 0 => "all",
        _ => "",
    };

    private static bool TryResolveKind(ReadOnlySpan<char> word, out BanFlags kind)
    {
        // str_prefix(word, "all") semantics: the typed word must be a prefix of the name.
        if (word.IsEmpty || "all".AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            kind = BanFlags.All;
            return true;
        }

        if ("newbies".AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            kind = BanFlags.Newbies;
            return true;
        }

        if ("permit".AsSpan().StartsWith(word, StringComparison.OrdinalIgnoreCase))
        {
            kind = BanFlags.Permit;
            return true;
        }

        kind = BanFlags.None;
        return false;
    }
}
