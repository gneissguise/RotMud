using RotMud.Commands.Combat;
using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Progression;
using RotMud.Core.Domain;
using RotMud.Core.Progression;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_quit</c> port from <c>act_comm.c:2528</c>, plus the two ways the engine ends a
/// session without being asked: the <c>force_quit</c> a duplicate login inflicts on the copy it
/// displaced, and the <c>do_quit(ch, "")</c> the idle sweep runs.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The farewell costs twenty five rounds of lag, <c>WAIT_STATE(ch, 25 * PULSE_VIOLENCE)</c>,
/// which is inert here because the session ends on the next line: the port sets it anyway, so
/// the two paths match the source and a future change to the close order does not lose it. The
/// save happens through <see cref="ICommandSink.SaveCharacter"/>, which snapshots the character
/// on this thread and writes it in the background, so the farewell is not delayed by disk I/O.
/// </para>
/// </remarks>
public static class QuitCommand
{
    /// <summary>Experience a connected fighter loses when it is forced out.</summary>
    public const int FightingPenalty = 25;

    /// <summary>Experience a link-dead fighter loses when it is forced out.</summary>
    public const int LinkDeadFightingPenalty = 50;

    /// <summary>Experience an incapacitated connected player loses when it is forced out.</summary>
    public const int StunnedPenalty = 50;

    /// <summary>Experience an incapacitated link-dead player loses when it is forced out.</summary>
    public const int LinkDeadStunnedPenalty = 100;

    /// <summary>Runs <c>quit</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_quit</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        if (character.Position == Positions.Fighting)
        {
            SendToCharacter.WriteLine(context, "No way! You are fighting.");
            return;
        }

        if (character.Position < Positions.Stunned)
        {
            SendToCharacter.WriteLine(context, "You're not DEAD yet.");
            return;
        }

        Leave(context);
    }

    /// <summary>
    /// Ends a session without being asked, the <c>force_quit</c> port from <c>act_comm.c:2583</c>.
    /// </summary>
    /// <param name="context">Command context of the character being dismissed.</param>
    /// <remarks>
    /// <para>
    /// The source's body is <c>do_quit</c> with two additions and one removal: a fighter or an
    /// incapacitated player pays an experience penalty scaled by whether a descriptor is still
    /// attached, and the <c>do_quit</c> refusals are gone. Everything else, the three
    /// <c>Reality</c> lines and the room echo included, is the same farewell.
    /// </para>
    /// <para>
    /// A link-dead copy costs more than a live one because the source assumes the player is
    /// hiding behind a second connection. In this port any character still in the world has a
    /// session, so the larger figures are only reachable through a context that carries no
    /// connection directory.
    /// </para>
    /// </remarks>
    public static void Force(in CommandContext context)
    {
        Character character = context.Character;

        if (character.IsNpc || character.Level >= Levels.Immortal)
        {
            return;
        }

        bool connected = context.Connections?.HasSession(character) ?? true;

        if (character.Position == Positions.Fighting)
        {
            Penalize(
                context,
                character,
                connected ? FightingPenalty : LinkDeadFightingPenalty);

            new Fight(context.World, context.Sink, context.Generator)
                .StopFighting(character, true);
        }

        if (character.Position < Positions.Stunned)
        {
            Penalize(
                context,
                character,
                connected ? StunnedPenalty : LinkDeadStunnedPenalty);
        }

        Leave(context);
    }

    /// <summary>
    /// Dismisses the character's own alternate characters that are already in play, the
    /// <c>pcdata-&gt;dupes</c> sweep at the end of <c>nanny</c> (<c>comm.c:2164</c>).
    /// </summary>
    /// <param name="context">Command context of the character that just finished logging in.</param>
    /// <remarks>
    /// The lookup is <c>get_char_mortal</c>, which matches the name exactly and refuses a
    /// mobile or an immortal, so a listed name that belongs to nothing, or to a staff member
    /// who is not a dupe, is ignored.
    /// </remarks>
    public static void DismissDuplicates(in CommandContext context)
    {
        Character character = context.Character;

        if (character.Dupes.Count == 0)
        {
            return;
        }

        string[] names = [.. character.Dupes];

        foreach (string name in names)
        {
            if (WorldSearch.FindMortal(context, name) is not Character duplicate
                || ReferenceEquals(duplicate, character))
            {
                continue;
            }

            Force(new CommandContext(
                duplicate,
                context.World,
                context.Sink,
                context.Generator,
                context.Connections));
        }
    }

    /// <summary>The farewell both quit paths share: the three lines, the save, and the close.</summary>
    /// <param name="context">Command context of the departing character.</param>
    /// <remarks>
    /// A pet is destroyed before the save, because <c>extract_char</c> runs <c>nuke_pets</c>,
    /// so the record written here already describes a character who has no pet. That keeps a
    /// dismissed pet from coming back on the next login.
    /// </remarks>
    private static void Leave(in CommandContext context)
    {
        Character character = context.Character;

        SendToCharacter.WriteLine(context, "{rReality is attacking you!{x");
        SendToCharacter.WriteLine(context, "{cYou hit Reality hard!{x");
        SendToCharacter.WriteLine(context, "{BReality's truth does UNSPEAKABLE things to you!{x");
        SendToCharacter.WriteBreak(context);

        Comm.Comm.WaitState(character, 25 * PulseConstants.PulseViolence);

        Followers.NukePet(context, character);

        Act.Write(context, "$n has left the game.", ActTarget.ToRoom);

        WiznetLines.Rejoined(context.World, context.Sink, character);

        context.Sink.SaveCharacter(character);
        context.Sink.CloseSession(character);
    }

    /// <summary>
    /// Charges one of the <c>force_quit</c> penalties and announces a demotion through the
    /// shared level-up path.
    /// </summary>
    /// <param name="context">Command context of the penalized character.</param>
    /// <param name="character">Character losing experience.</param>
    /// <param name="amount">Experience to remove, as a positive figure.</param>
    private static void Penalize(in CommandContext context, Character character, long amount) =>
        LevelUps.Announce(context, character, Experience.Grant(character, -amount, context.Generator));
}
