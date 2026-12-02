// Ported from RoT 1.4 (rot14-src/src/comm.c, act_comm.c, fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// The <c>wiznet</c> lines the engine raises for itself: arrival, departure, a lost link, a
/// kill, and input spam.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Each method is one <c>wiznet</c> call reduced to its literal, its channel, and its trust
/// floor, so a call site in the login flow, the transport, the quit path, or the combat loop
/// stays one line and still reads against the source. <see cref="WiznetBroadcast"/> owns the
/// walk and the eligibility test; this type owns what the lines say.
/// </para>
/// <para>
/// The reconnect half of the source is deliberately absent: <c>$N groks the fullness of $S
/// link.</c> (<c>comm.c:2830</c>) belongs to <c>check_reconnect</c>, and this port removes a
/// body when its socket closes instead of holding it link-dead until the player returns.
/// </para>
/// </remarks>
public static class WiznetLines
{
    /// <summary>
    /// Arrival literal, <c>comm.c:2642</c> and <c>:2650</c>. The source says `has entered RoD.`,
    /// which names the upstream mud; the port uses the neutral `the realm` instead, as recorded
    /// in the 11.12 bug entry and the 2026-11-08 architectural decision.
    /// </summary>
    public const string EnteredWorldFormat = "$N has entered the realm.";

    /// <summary>Departure literal, <c>act_comm.c:2554</c> and <c>:2615</c>.</summary>
    public const string RejoinedFormat = "$N rejoins the real world.";

    /// <summary>Lost link literal, <c>comm.c:1360</c>.</summary>
    public const string NetDeathFormat = "Net death has claimed $N.";

    /// <summary>Spam literal, <c>comm.c:1546</c> and <c>:1558</c>.</summary>
    public const string SpamFormat = "Spam spam spam $N spam spam spam spam spam!";

    /// <summary>Tail of <c>%s@%s has connected.</c>, <c>comm.c:2115</c>.</summary>
    public const string ConnectedSuffix = " has connected.";

    /// <summary>Tail of <c>%s@%s new player.</c>, <c>comm.c:2442</c>.</summary>
    public const string NewPlayerSuffix = " new player.";

    /// <summary>Head of <c>Newbie alert!  $N sighted.</c>, <c>comm.c:2441</c>.</summary>
    public const string NewbiePrefix = "Newbie alert!  ";

    /// <summary>Tail of <c>Newbie alert!  $N sighted.</c>.</summary>
    public const string NewbieSuffix = " sighted.";

    /// <summary>Kill report literal, <c>fight.c:1355</c> and <c>:1788</c>.</summary>
    public const string ToastedFormat = "%s got toasted by %s at %s [room %d]";

    /// <summary>Announces that a character entered the world, <c>comm.c:2642</c> and <c>:2650</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="character">Character that arrived.</param>
    /// <remarks>
    /// The source sets <c>WIZ_LOGINS</c> and <c>WIZ_SITES</c> together and tests them with
    /// <c>IS_SET</c>, which is an overlap test, so a reader who asked for either one receives
    /// the line.
    /// </remarks>
    public static void EnteredWorld(MudWorld world, ICommandSink sink, Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        WiznetBroadcast.Send(
            world,
            sink,
            EnteredWorldFormat,
            character,
            WiznetFlags.Logins | WiznetFlags.Sites,
            WiznetFlags.None,
            TrustResolver.Resolve(character));
    }

    /// <summary>Announces that a character left the world, <c>act_comm.c:2554</c> and <c>:2615</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="character">Character that departed.</param>
    /// <remarks>
    /// <c>do_quit</c> and <c>force_quit</c> send the same line, so the farewell both share
    /// carries one call. The source sets the floor to the departing character's trust, which
    /// keeps a mortal departure away from a reader below it.
    /// </remarks>
    public static void Rejoined(MudWorld world, ICommandSink sink, Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        WiznetBroadcast.Send(
            world,
            sink,
            RejoinedFormat,
            character,
            WiznetFlags.Logins,
            WiznetFlags.None,
            TrustResolver.Resolve(character));
    }

    /// <summary>Reports a playing descriptor closing, <c>comm.c:1360</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="character">Character whose link was lost.</param>
    /// <remarks>
    /// The source also echoes <c>$n has lost $s link.</c> to the room. This port removes the
    /// body from the room in the same breath, so the echo is left to the link-dead model the
    /// sixth audit recorded rather than printed for a body that is already gone.
    /// </remarks>
    public static void NetDeath(MudWorld world, ICommandSink sink, Character character)
    {
        ArgumentNullException.ThrowIfNull(character);

        WiznetBroadcast.Send(
            world,
            sink,
            NetDeathFormat,
            character,
            WiznetFlags.Links,
            WiznetFlags.None,
            minimumTrust: 0);
    }

    /// <summary>Reports a player reaching the password prompt, <c>comm.c:2115</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="name">Name the session is authenticating as.</param>
    /// <param name="host">Connecting address.</param>
    /// <param name="trust">Trust figure of the character behind the name.</param>
    /// <remarks>
    /// The source builds <c>%s@%s has connected.</c> with <c>sprintf</c> and passes the
    /// document's trust as the floor, with no speaker, so nobody is excluded and the name is
    /// already in the text.
    /// </remarks>
    public static void Connected(
        MudWorld world,
        ICommandSink sink,
        string name,
        string host,
        int trust) =>
        WiznetBroadcast.Send(
            world,
            sink,
            string.Concat(name, "@", host, ConnectedSuffix),
            source: null,
            WiznetFlags.Sites,
            WiznetFlags.None,
            trust);

    /// <summary>Reports a finished character creation, <c>comm.c:2442</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="name">Name of the character just created.</param>
    /// <param name="host">Connecting address.</param>
    /// <param name="trust">Trust figure of the new character.</param>
    public static void NewPlayer(
        MudWorld world,
        ICommandSink sink,
        string name,
        string host,
        int trust) =>
        WiznetBroadcast.Send(
            world,
            sink,
            string.Concat(name, "@", host, NewPlayerSuffix),
            source: null,
            WiznetFlags.Sites,
            WiznetFlags.None,
            trust);

    /// <summary>Warns the staff that somebody is creating a character, <c>comm.c:2441</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="name">Name of the character being created.</param>
    /// <remarks>
    /// The source passes the half-built character as the speaker so <c>$N</c> expands. Creation
    /// here works on a document until the alignment prompt, so the name is spliced into the
    /// literal and there is no speaker to exclude: the character is not in the world yet.
    /// </remarks>
    public static void Newbie(MudWorld world, ICommandSink sink, string name) =>
        WiznetBroadcast.Send(
            world,
            sink,
            string.Concat(NewbiePrefix, name, NewbieSuffix),
            source: null,
            WiznetFlags.Newbie,
            WiznetFlags.None,
            minimumTrust: 0);

    /// <summary>Reports a kill, <c>fight.c:1355</c> and <c>:1788</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="victim">Character that died.</param>
    /// <param name="killer">Character that struck the last blow, when there was one.</param>
    /// <remarks>
    /// A mobile victim goes to <c>WIZ_MOBDEATHS</c> and a player to <c>WIZ_DEATHS</c>, both at
    /// floor zero and with no speaker. The room in the line is the killer's, which is the
    /// source's own choice, and the two names are mobile short descriptions where the character
    /// is a mobile.
    /// </remarks>
    public static void Toasted(
        MudWorld world,
        ICommandSink sink,
        Character victim,
        Character? killer)
    {
        ArgumentNullException.ThrowIfNull(victim);

        WiznetBroadcast.Send(
            world,
            sink,
            ToastedLine(victim, killer),
            source: null,
            victim.IsNpc ? WiznetFlags.MobDeaths : WiznetFlags.Deaths,
            WiznetFlags.None,
            minimumTrust: 0);
    }

    /// <summary>Reports a client repeating itself, <c>comm.c:1544</c> to <c>:1562</c>.</summary>
    /// <param name="world">World whose characters are the candidates.</param>
    /// <param name="sink">Text sink every reader is written through.</param>
    /// <param name="spammer">Character typing the same line over and over.</param>
    /// <param name="line">The line being repeated, after <c>!</c> substitution.</param>
    /// <remarks>
    /// The source logs the offending host, sends the complaint, then sends the offending line,
    /// so the staff can see what the client is stuck on. Both lines take the spammer's trust as
    /// the floor.
    /// </remarks>
    public static void Spam(
        MudWorld world,
        ICommandSink sink,
        Character spammer,
        ReadOnlySpan<char> line)
    {
        ArgumentNullException.ThrowIfNull(spammer);
        ArgumentNullException.ThrowIfNull(sink);

        int trust = TrustResolver.Resolve(spammer);

        sink.LogCommand(spammer, "input spamming!");

        WiznetBroadcast.Send(
            world, sink, SpamFormat, spammer, WiznetFlags.Spam, WiznetFlags.None, trust);

        WiznetBroadcast.Send(
            world, sink, line, spammer, WiznetFlags.Spam, WiznetFlags.None, trust);
    }

    /// <summary>Builds the kill report for one death.</summary>
    private static string ToastedLine(Character victim, Character? killer)
    {
        string victimName = victim.IsNpc ? victim.ShortDescription : victim.Name;

        if (killer is null)
        {
            return string.Concat(victimName, " got toasted.");
        }

        string killerName = killer.IsNpc ? killer.ShortDescription : killer.Name;

        return killer.InRoom is Room room
            ? $"{victimName} got toasted by {killerName} at {room.Name} [room {room.Vnum}]"
            : $"{victimName} got toasted by {killerName}.";
    }
}
