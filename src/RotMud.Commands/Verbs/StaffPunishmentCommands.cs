// Ported from RoT 1.4 (rot14-src/src/act_wiz.c, rot14-src/src/fight.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.World;
using RotMud.Core.Affects;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The punishment ladder and the two peace verbs: <c>freeze</c>, <c>twit</c>, <c>pardon</c>,
/// <c>slay</c> with its refusal twin <c>sla</c>, <c>wizslap</c>, <c>immkiss</c>,
/// <c>recover</c>, <c>violate</c>, <c>corner</c>, <c>peace</c>, and <c>allpeace</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The ladder is not uniform, and the differences are the interesting part. <c>freeze</c> and
/// <c>pardon</c> refuse a mobile and compare trust; <c>twit</c> compares raw levels and turns on
/// the speaker when the target is at or above them; <c>wizslap</c> compares levels too;
/// <c>slay</c> compares the target's level against the speaker's trust and, below
/// <c>CREATOR</c>, kills the speaker with the GodSlayer instead of the target.
/// </para>
/// <para>
/// <c>allpeace</c> is the source's <c>do_at</c> dance: it runs <c>peace</c> in the room of every
/// player the speaker can see, without moving the speaker, which is the effect <c>at</c> has.
/// </para>
/// </remarks>
public static class StaffPunishmentCommands
{
    /// <summary>Reply when the named character is not in the world.</summary>
    public const string TheyArentHereLine = "They aren't here.";

    /// <summary>Reply when a player-only penalty is aimed at a mobile.</summary>
    public const string NotOnNpcsLine = "Not on NPC's.";

    /// <summary>Reply when the target outranks the speaker.</summary>
    public const string FailedLine = "You failed.";

    /// <summary>The same refusal with the bang the transfer ladder uses.</summary>
    public const string FailedBangLine = "You failed!";

    /// <summary>Refusal for a bare <c>freeze</c>.</summary>
    public const string FreezeWhomLine = "Freeze whom?";

    /// <summary>Refusal for a bare <c>twit</c>.</summary>
    public const string TwitUsageLine = "Syntax: twit <character>.";

    /// <summary>Refusal for a bare <c>pardon</c>.</summary>
    public const string PardonUsageLine = "Syntax: pardon <character>.";

    /// <summary>Refusal for a bare <c>slay</c>.</summary>
    public const string SlayWhomLine = "Slay whom?";

    /// <summary>Refusal for slaying the speaker.</summary>
    public const string SlaySelfLine = "Suicide is a mortal sin.";

    /// <summary>The full-spelling demand <c>sla</c> has carried since 2.63's twins.</summary>
    public const string SlaySpelledLine = "If you want to {RSLAY{x, spell it out.";

    /// <summary>Refusal for a bare <c>wizslap</c>.</summary>
    public const string WizSlapWhomLine = "WizSlap whom?";

    /// <summary>Refusal for a bare <c>immkiss</c>.</summary>
    public const string ImmKissWhomLine = "Who do you want to kiss?";

    /// <summary>Refusal when the kiss cannot reach across rooms.</summary>
    public const string ImmKissReachLine = "Your lips aren't that long!";

    /// <summary>Refusal for a bare <c>recover</c>.</summary>
    public const string RecoverWhomLine = "Recover whom?";

    /// <summary>Refusal when <c>recover</c> is aimed at a mobile that is not a pet.</summary>
    public const string RecoverNpcLine = "You can't recover NPC's.";

    /// <summary>Refusal when the target has no room.</summary>
    public const string LimboLine = "They are in limbo.";

    /// <summary>Refusal when the target is in a fight.</summary>
    public const string FightingLine = "They are fighting.";

    /// <summary>Refusal when the temple the source wants is not loaded.</summary>
    public const string MissingRecallLine = "The recall point seems to be missing.";

    /// <summary>Reply when the target is not stuck in the first place.</summary>
    public const string NoRecoveryNeededLine = "$N does not need recovering.";

    /// <summary>Refusal for a bare <c>violate</c>.</summary>
    public const string ViolateWhereLine = "Goto where?";

    /// <summary>Refusal when <c>violate</c> names a public room.</summary>
    public const string NotPrivateLine = "That room isn't private, use goto.";

    /// <summary>Refusal for a bare <c>corner</c>.</summary>
    public const string CornerWhomLine = "Corner whom?";

    /// <summary>Refusal when a location word does not resolve.</summary>
    public const string NoSuchLocationLine = "No such location.";

    /// <summary>Refusal when a transfer would enter a private room.</summary>
    public const string PrivateRoomLine = "That room is private right now.";

    /// <summary>The line the room sees when a transferred character leaves.</summary>
    public const string TransferLeaveLine = "$n disappears in a mushroom cloud.";

    /// <summary>The line the room sees when a transferred character arrives.</summary>
    public const string TransferArriveLine = "$n arrives from a puff of smoke.";

    /// <summary>The line the target reads when somebody else moved them.</summary>
    public const string TransferMovedLine = "$n has transferred you.";

    /// <summary>Reply after a transfer lands.</summary>
    public const string OkLine = "Ok.";

    /// <summary>Runs <c>freeze</c>: stop a player from acting at all.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Freeze(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindTarget(context, argument, FreezeWhomLine) is not Character victim)
        {
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (TrustResolver.Resolve(victim) >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, FailedLine);
            return;
        }

        ActFlags bit = (ActFlags)(ulong)PlayerFlags.Freeze;

        if ((victim.Act & bit) != 0)
        {
            victim.Act &= ~bit;
            SendToCharacter.WriteLine(context, victim, "You can play again.");
            SendToCharacter.WriteLine(context, "FREEZE removed.");
            Announce(context, $"$N thaws {victim.Name}.", WiznetFlags.Penalties);
        }
        else
        {
            victim.Act |= bit;
            SendToCharacter.WriteLine(context, victim, "You can't do ANYthing!");
            SendToCharacter.WriteLine(context, "FREEZE set.");
            Announce(context, $"$N puts {victim.Name} in the deep freeze.", WiznetFlags.Penalties);
        }

        context.Sink.SaveCharacter(victim);
    }

    /// <summary>Runs <c>twit</c>: mark a player as a twit, or be marked yourself.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <remarks>
    /// The backfire is the whole point of the verb, and it compares raw <c>level</c>s rather than
    /// trust, so a peer of equal level cannot be twitted.
    /// </remarks>
    public static void Twit(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, TwitUsageLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (victim.Level >= actor.Level && !ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, "Your command backfires!");
            SendToCharacter.WriteLine(context, "You are now considered a TWIT.");
            actor.Act |= (ActFlags)(ulong)PlayerFlags.Twit;
            return;
        }

        ActFlags bit = (ActFlags)(ulong)PlayerFlags.Twit;

        if ((victim.Act & bit) != 0)
        {
            SendToCharacter.WriteLine(context, "Someone beat you to it.");
            return;
        }

        victim.Act |= bit;
        SendToCharacter.WriteLine(context, "Twit flag set.");
        SendToCharacter.WriteLine(context, victim, "You are now considered a TWIT.");
    }

    /// <summary>Runs <c>pardon</c>: lift the twit flag.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Pardon(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, PardonUsageLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if ((victim.Act & (ActFlags)(ulong)PlayerFlags.Twit) == 0)
        {
            return;
        }

        victim.Act &= ~(ActFlags)(ulong)PlayerFlags.Twit;
        SendToCharacter.WriteLine(context, "Twit flag removed.");
        SendToCharacter.WriteLine(context, victim, "You are no longer a TWIT.");
    }

    /// <summary>Runs <c>sla</c>: the refusal twin that demands the full spelling.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void SlayShort(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        SendToCharacter.WriteLine(context, SlaySpelledLine);
    }

    /// <summary>Runs <c>slay</c>: kill a mobile or a weaker player outright.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <remarks>
    /// Below <c>CREATOR</c> the sword turns on the speaker: the target only watches while the
    /// speaker is cut apart and killed. That is the source's ladder, not a port mistake.
    /// </remarks>
    public static void Slay(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, SlayWhomLine);
            return;
        }

        if (FindInRoom(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (ReferenceEquals(victim, actor))
        {
            SendToCharacter.WriteLine(context, SlaySelfLine);
            return;
        }

        if (!victim.IsNpc && victim.Level >= TrustResolver.Resolve(actor))
        {
            SendToCharacter.WriteLine(context, "{hYou failed.{c");
            return;
        }

        Fight fight = new(context.World, context.Sink, context.Generator);

        if (victim.IsNpc || TrustResolver.Resolve(actor) >= Levels.Creator)
        {
            Act.Write(context, "{hYou slay $M in cold blood!{x", ActTarget.ToChar, victim);
            Act.Write(context, "{i$n slays you in cold blood!{x", ActTarget.ToVictim, victim);
            Act.Write(context, "{k$n slays $N in cold blood!{x", ActTarget.ToNotVictim, victim);
            fight.RawKill(victim, actor);
            return;
        }

        Act.Write(context, "{i$N wields a sword called '{z{RGodSlayer{i'!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{hYou wield a sword called '{z{RGodSlayer{h'!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$N wields a sword called '{z{RGodSlayer{k'!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "{i$N's slice takes off your left arm!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{hYour slice takes off $n's left arm!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$N's slice takes off $n's left arm!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "{i$N's slice takes off your right arm!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{hYour slice takes off $n's right arm!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$N's slice takes off $n's right arm!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "{i$N's slice cuts off both of your legs!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{hYour slice cuts off both of $n's legs!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$N's slice cuts off both of $n's legs!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "{i$N's slice beheads you!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{hYour slice beheads $n!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$N's slice beheads $n!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "{iYou are DEAD!!!{x", ActTarget.ToChar, victim);
        Act.Write(context, "{h$n is DEAD!!!{x", ActTarget.ToVictim, victim);
        Act.Write(context, "{k$n is DEAD!!!{x", ActTarget.ToNotVictim, victim);
        Act.Write(context, "A sword called '{z{RGodSlayer{x' vanishes.", ActTarget.ToVictim, victim);
        Act.Write(context, "A sword called '{z{RGodSlayer{x' vanishes.", ActTarget.ToNotVictim, victim);

        fight.RawKill(actor, victim);
    }

    /// <summary>Runs <c>wizslap</c>: punt a player to a random room and weaken them.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void WizSlap(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindTarget(context, argument, WizSlapWhomLine) is not Character victim)
        {
            return;
        }

        if (victim.IsNpc)
        {
            SendToCharacter.WriteLine(context, NotOnNpcsLine);
            return;
        }

        if (victim.Level >= actor.Level)
        {
            SendToCharacter.WriteLine(context, FailedLine);
            return;
        }

        if (RandomRooms.Draw(context.World, victim, context.Generator) is not Room destination)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        Act.Write(
            context,
            "$n slaps you, sending you reeling through time and space!",
            ActTarget.ToVictim,
            victim);
        Act.Write(
            context,
            "$n slaps $N, sending $M reeling through time and space!",
            ActTarget.ToNotVictim,
            victim);
        Act.Write(
            context,
            "You send $N reeling through time and space!",
            ActTarget.ToChar,
            victim);

        victim.LeaveRoom();
        destination.AddCharacter(victim);

        Act.Write(context.For(victim), "$n crashes to the ground!", ActTarget.ToRoom);

        AffectEngine.Add(victim, new Affect
        {
            Where = AffectWhere.Affects,
            Type = SkillTable.Lookup("weaken"),
            Level = SlapLevel,
            Duration = SlapDuration,
            Location = ApplyLocations.Strength,
            Modifier = -(SlapLevel / 5),
            BitVector = (ulong)AffectedBy.Weaken,
        });

        SendToCharacter.WriteLine(context, victim, "You feel your strength slip away.");
        LookCommand.Execute(context.For(victim), "auto");
    }

    /// <summary>Runs <c>immkiss</c>: cure everything and refill the pools.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void ImmKiss(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindTarget(context, argument, ImmKissWhomLine) is not Character victim)
        {
            return;
        }

        if (!ReferenceEquals(actor.InRoom, victim.InRoom))
        {
            SendToCharacter.WriteLine(context, ImmKissReachLine);
            return;
        }

        AffectEngine.Strip(victim, SkillTable.Lookup("plague"));
        AffectEngine.Strip(victim, SkillTable.Lookup("poison"));
        AffectEngine.Strip(victim, SkillTable.Lookup("blindness"));
        AffectEngine.Strip(victim, SkillTable.Lookup("sleep"));
        AffectEngine.Strip(victim, SkillTable.Lookup("curse"));

        ref Vitals vitals = ref victim.Vitals;
        vitals.Hit = vitals.MaxHit;
        vitals.Mana = vitals.MaxMana;
        vitals.Move = vitals.MaxMove;
        Fight.UpdatePosition(victim);

        Act.Write(
            context,
            "$n kisses you, and you feel a sudden rush of adrenaline.",
            ActTarget.ToVictim,
            victim);
        SendToCharacter.WriteLine(context, victim, "You feel MUCH better now!");
        SendToCharacter.WriteLine(context, "They feel MUCH better now!");

        string described = victim.IsNpc ? victim.ShortDescription : victim.Name;

        WiznetBroadcast.Send(
            context,
            $"$N immkissed {described}",
            actor,
            WiznetFlags.Restore,
            WiznetFlags.Secure,
            TrustResolver.Resolve(actor));
    }

    /// <summary>Runs <c>recover</c>: pull a stuck player back to their recall point.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    /// <remarks>
    /// The source ends with a recursive call for the victim's pet, passing an empty argument,
    /// which answers <c>Recover whom?</c> to a mobile that cannot read it and moves nobody. The
    /// port does not reproduce a call that cannot do anything.
    /// </remarks>
    public static void Recover(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (FindTarget(context, argument, RecoverWhomLine) is not Character victim)
        {
            return;
        }

        if (victim.IsNpc && (actor.Act & ActFlags.Pet) == 0)
        {
            SendToCharacter.WriteLine(context, RecoverNpcLine);
            return;
        }

        bool keyed = (actor.Act & (ActFlags)(ulong)PlayerFlags.Key) != 0;
        bool victimKeyed = (victim.Act & (ActFlags)(ulong)PlayerFlags.Key) != 0;

        if ((TrustResolver.Resolve(victim) > TrustResolver.Resolve(actor)
                && !keyed
                && victim.Level != Levels.MaxLevel)
            || (victimKeyed && actor.Level != Levels.MaxLevel))
        {
            SendToCharacter.WriteLine(context, FailedBangLine);
            return;
        }

        if (victim.InRoom is null)
        {
            SendToCharacter.WriteLine(context, LimboLine);
            return;
        }

        if (victim.Fighting is not null)
        {
            SendToCharacter.WriteLine(context, FightingLine);
            return;
        }

        if (RecallCommand.Destination(context, victim) is not Room destination)
        {
            SendToCharacter.WriteLine(context, MissingRecallLine);
            return;
        }

        if (ReferenceEquals(victim.InRoom, destination))
        {
            Act.Write(context, NoRecoveryNeededLine, ActTarget.ToChar, victim);
            return;
        }

        bool stuck = (victim.InRoom.Flags & RoomFlags.NoRecall) != 0
            || (victim.AffectedBy & AffectedBy.Curse) != 0;

        if (!stuck)
        {
            Act.Write(context, NoRecoveryNeededLine, ActTarget.ToChar, victim);
            return;
        }

        if (victim.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(victim, true);
        }

        Act.Write(context.For(victim), "$n disappears in a flash.", ActTarget.ToRoom);

        victim.LeaveRoom();
        destination.AddCharacter(victim);

        Act.Write(context.For(victim), "$n arrives from a flash of light.", ActTarget.ToRoom);

        if (!ReferenceEquals(actor, victim))
        {
            Act.Write(context, "$n has recovered you.", ActTarget.ToVictim, victim);
        }

        LookCommand.Execute(context.For(victim), "auto");
        Act.Write(context, "$N has been recovered.", ActTarget.ToChar, victim);
    }

    /// <summary>Runs <c>violate</c>: walk into a room that <c>goto</c> refuses.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Location word.</param>
    public static void Violate(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character actor = context.Character;

        if (argument.IsEmpty)
        {
            SendToCharacter.WriteLine(context, ViolateWhereLine);
            return;
        }

        if (ImmortalTravelCommands.FindLocation(context, argument) is not Room destination)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        if (!Visibility.RoomIsPrivate(actor, destination))
        {
            SendToCharacter.WriteLine(context, NotPrivateLine);
            return;
        }

        if (actor.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(actor, true);
        }

        AnnounceDeparture(context, actor);

        actor.LeaveRoom();
        destination.AddCharacter(actor);

        AnnounceArrival(context, actor);

        LookCommand.Execute(context, "auto");
    }

    /// <summary>Runs <c>corner</c>: send a player to the corner room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Target name.</param>
    public static void Corner(in CommandContext context, ReadOnlySpan<char> argument)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, CornerWhomLine);
            return;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return;
        }

        if (context.World.GetRoom(RoomVnums.Corner) is not Room corner)
        {
            SendToCharacter.WriteLine(context, NoSuchLocationLine);
            return;
        }

        Transfer(context, victim, corner);
    }

    /// <summary>Runs <c>peace</c>: stop every fight in the room.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    public static void Peace(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        if (actor.InRoom is Room room)
        {
            Pacify(context, room);
        }
    }

    /// <summary>Runs <c>allpeace</c>: the same, in every room the speaker can see a player in.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored.</param>
    /// <remarks>
    /// The source builds <c>&lt;name&gt; peace</c> and runs it through <c>do_at</c>, which walks
    /// the speaker to that character's room, runs the line, and walks back. Running the same body
    /// against each room is the same thing with fewer steps.
    /// </remarks>
    public static void AllPeace(in CommandContext context, ReadOnlySpan<char> argument)
    {
        _ = argument;

        Character actor = context.Character;

        foreach (Character other in context.World.Characters)
        {
            if (ReferenceEquals(other, actor)
                || other.InRoom is not Room room
                || actor.Level < other.GhostLevel
                || !Visibility.CanSee(actor, other, context.World))
            {
                continue;
            }

            Pacify(context, room);
        }
    }

    /// <summary>
    /// The <c>do_transfer</c> body: move a character to a room with its ladder and echoes.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="victim">Character being moved.</param>
    /// <param name="destination">Room they are sent to.</param>
    /// <remarks>
    /// Public because the <c>transfer</c> row of 2.68 is this body with a location argument
    /// instead of a fixed room, and one ladder is better than two.
    /// </remarks>
    public static void Transfer(in CommandContext context, Character victim, Room destination)
    {
        Character actor = context.Character;

        if (RefusesEntry(context, destination))
        {
            SendToCharacter.WriteLine(context, PrivateRoomLine);
            return;
        }

        // This ladder compares raw levels; the recover ladder above compares trust.
        if (victim.Level > actor.Level
            && (actor.Act & (ActFlags)(ulong)PlayerFlags.Key) == 0
            && victim.Level != Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, FailedBangLine);
            return;
        }

        if ((victim.Act & (ActFlags)(ulong)PlayerFlags.Key) != 0
            && actor.Level != Levels.MaxLevel)
        {
            SendToCharacter.WriteLine(context, FailedBangLine);
            return;
        }

        if (victim.InRoom is null)
        {
            SendToCharacter.WriteLine(context, LimboLine);
            return;
        }

        if (victim.Fighting is not null)
        {
            new Fight(context.World, context.Sink, context.Generator).StopFighting(victim, true);
        }

        Act.Write(context.For(victim), TransferLeaveLine, ActTarget.ToRoom);

        victim.LeaveRoom();
        destination.AddCharacter(victim);

        Act.Write(context.For(victim), TransferArriveLine, ActTarget.ToRoom);

        if (!ReferenceEquals(actor, victim))
        {
            Act.Write(context, TransferMovedLine, ActTarget.ToVictim, victim);
        }

        LookCommand.Execute(context.For(victim), "auto");
        SendToCharacter.WriteLine(context, OkLine);
    }

    /// <summary>The affect level a wizslap's weakness carries.</summary>
    private const int SlapLevel = 105;

    /// <summary>Rounds the slap's weakness lasts.</summary>
    private const int SlapDuration = 5;

    /// <summary>Stops every fight in a room and calms its mobiles.</summary>
    private static void Pacify(in CommandContext context, Room room)
    {
        Character actor = context.Character;
        Fight fight = new(context.World, context.Sink, context.Generator);

        for (Character? other = room.People; other is not null; other = other.NextInRoom)
        {
            if (other.Fighting is not null)
            {
                fight.StopFighting(other, true);

                if (!other.IsNpc)
                {
                    SendToCharacter.WriteLine(context, OkLine);
                }
            }

            if (other.IsNpc)
            {
                other.Act &= ~ActFlags.Aggressive;
            }
        }
    }

    /// <summary>Writes the departure mist to the occupants a ghost would still be seen by.</summary>
    private static void AnnounceDeparture(in CommandContext context, Character actor)
    {
        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, actor) || !Sees(context, actor, other))
            {
                continue;
            }

            Act.Write(context, ImmortalTravelCommands.DepartureLine, ActTarget.ToVictim, other);
        }
    }

    /// <summary>Writes the arrival mist the same way.</summary>
    private static void AnnounceArrival(in CommandContext context, Character actor)
    {
        for (Character? other = actor.InRoom?.People; other is not null; other = other.NextInRoom)
        {
            if (ReferenceEquals(other, actor) || !Sees(context, actor, other))
            {
                continue;
            }

            Act.Write(context, ImmortalTravelCommands.ArrivalLine, ActTarget.ToVictim, other);
        }
    }

    /// <summary>The source's two level gates, which are about who may perceive the traveller.</summary>
    private static bool Sees(in CommandContext context, Character traveller, Character other)
    {
        _ = context;

        return Visibility.Sees(traveller, other);
    }

    /// <summary>Whether the character owns the room, the <c>is_room_owner</c> test.</summary>
    internal static bool IsRoomOwner(Character actor, Room room) =>
        !string.IsNullOrEmpty(room.Prototype.Owner)
        && !actor.IsNpc
        && string.Equals(actor.Name, room.Prototype.Owner, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The private-room gate <c>do_transfer</c> applies to every destination before it looks
    /// for a victim, which the <c>transfer</c> row needs in the source's own order.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="destination">Room the victim would be sent to.</param>
    /// <returns><see langword="true"/> when the move is refused.</returns>
    public static bool RefusesEntry(in CommandContext context, Room destination)
    {
        Character actor = context.Character;

        return !IsRoomOwner(actor, destination)
            && Visibility.RoomIsPrivate(actor, destination)
            && actor.Level < Levels.MaxLevel;
    }

    /// <summary>Reads the first word and resolves it against the world.</summary>
    private static Character? FindTarget(
        in CommandContext context,
        ReadOnlySpan<char> argument,
        ReadOnlySpan<char> whomLine)
    {
        ReadOnlySpan<char> name = ArgumentReader.Word(argument, out _);

        if (name.IsEmpty)
        {
            SendToCharacter.WriteLine(context, whomLine);
            return null;
        }

        if (WorldSearch.FindCharacter(context, name) is not Character victim)
        {
            SendToCharacter.WriteLine(context, TheyArentHereLine);
            return null;
        }

        return victim;
    }

    /// <summary>Resolves the first word against the room, including the speaker herself.</summary>
    private static Character? FindInRoom(in CommandContext context, ReadOnlySpan<char> name)
    {
        Character actor = context.Character;

        // get_char_room returns the actor, which the room search skips, and slay needs that case
        // so its suicide refusal can fire.
        if (KeywordResolver.IsName(name, actor.Name))
        {
            return actor;
        }

        return RoomSearch.FindCharacter(context, actor.InRoom, name);
    }

    /// <summary>Broadcasts a penalty line to the staff who asked for it.</summary>
    private static void Announce(in CommandContext context, string format, WiznetFlags flag)
    {
        int trust = TrustResolver.Resolve(context.Character);

        if (trust >= Levels.MaxLevel)
        {
            return;
        }

        WiznetBroadcast.Send(
            context,
            format,
            context.Character,
            flag,
            WiznetFlags.Secure,
            trust);
    }
}
