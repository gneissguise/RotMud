// Ported from RoT 1.4 (rot14-src/src/act_comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

using RotMud.Commands.Interp;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Comm;

/// <summary>
/// One public channel: the bit that silences it, its two toggle lines, and the sentence it
/// speaks to the speaker and to everyone else.
/// </summary>
/// <param name="OffFlag">The <c>COMM_NO*</c> bit a listener sets to stop hearing it.</param>
/// <param name="OnLine">What the speaker is told when they switch it back on.</param>
/// <param name="OffLine">What the speaker is told when they switch it off.</param>
/// <param name="SelfFormat">Format for the speaker, using <c>$t</c> for the message.</param>
/// <param name="OtherFormat">Format for every other listener, using <c>$n</c> and <c>$t</c>.</param>
/// <param name="Screened">Whether the profanity screen applies.</param>
/// <param name="QuestOnly">
/// Whether the channel is limited to characters on a quest and to immortals, the
/// <c>on_quest</c> test <c>do_qgossip</c> runs on both the speaker and every listener.
/// </param>
public sealed record Channel(
    CommFlags OffFlag,
    string OnLine,
    string OffLine,
    string SelfFormat,
    string OtherFormat,
    bool Screened = true,
    bool QuestOnly = false);

/// <summary>
/// The public channels of <c>act_comm.c</c>: <c>gossip</c>, <c>grats</c>, <c>quote</c>,
/// <c>ask</c>, <c>answer</c>, <c>music</c>, and <c>qgossip</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// Every one of them is the same body with a different table row, which is why the source's
/// six near-identical copies collapse to one runner here. A message with no text toggles the
/// listener bit and still costs the channel's lag; a message with text clears the bit first so
/// that speaking a channel turns it back on.
/// </para>
/// <para>
/// <c>ask</c> and <c>answer</c> share <c>COMM_NOASK</c>, as the source does, so silencing one
/// silences the other.
/// </para>
/// </remarks>
public static class ChannelCommands
{
    /// <summary>The line an off-quest character gets instead of the quest channel.</summary>
    public const string QuestRefusal = "You are not on a quest!";

    /// <summary><c>gossip</c>, the general chatter channel.</summary>
    public static readonly Channel Gossip = new(
        CommFlags.NoGossip,
        "Gossip channel is now ON.",
        "Gossip channel is now OFF.",
        "You {bgo{Bs{Ws{Bi{bp '{m$t{x'",
        "{W({bgo{Bs{Ws{Bi{bp{W) {B$n '{m$t{x'");

    /// <summary><c>grats</c>, the congratulations channel.</summary>
    public static readonly Channel Grats = new(
        CommFlags.NoGrats,
        "Grats channel is now ON.",
        "Grats channel is now OFF.",
        "You grats '{J$t{x'",
        "$n grats '{J$t{x'");

    /// <summary><c>quote</c>, the quotation channel.</summary>
    public static readonly Channel Quote = new(
        CommFlags.NoQuote,
        "Quote channel is now ON.",
        "Quote channel is now OFF.",
        "You quote '{Q$t{x'",
        "$n quotes '{Q$t{x'");

    /// <summary><c>ask</c>, the question half of the question and answer channel.</summary>
    public static readonly Channel Ask = new(
        CommFlags.NoAsk,
        "Q/A channel is now ON.",
        "Q/A channel is now OFF.",
        "You ask '{P$t{x'",
        "$n asks '{P$t{x'");

    /// <summary><c>answer</c>, the answer half, which shares <c>ask</c>'s bit.</summary>
    public static readonly Channel Answer = new(
        CommFlags.NoAsk,
        "Q/A channel is now ON.",
        "Q/A channel is now OFF.",
        "You answer '{P$t{x'",
        "$n answers '{P$t{x'");

    /// <summary><c>music</c>, the music channel.</summary>
    public static readonly Channel Music = new(
        CommFlags.NoMusic,
        "Music channel is now ON.",
        "Music channel is now OFF.",
        "You MUSIC: '{N$t{x'",
        "$n MUSIC: '{N$t{x'");

    /// <summary>
    /// <c>qgossip</c>, the quest channel, which only questers and immortals hear.
    /// </summary>
    public static readonly Channel Quest = new(
        CommFlags.NoQGossip,
        "Quest gossip channel is now ON.",
        "Quest gossip channel is now OFF.",
        "You qgossip '{l$t{x'",
        "$n qgossips '{l$t{x'",
        QuestOnly: true);

    /// <summary>Runs <c>gossip</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void GossipChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Gossip, argument);

    /// <summary>Runs <c>grats</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void GratsChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Grats, argument);

    /// <summary>Runs <c>quote</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void QuoteChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Quote, argument);

    /// <summary>Runs <c>ask</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void AskChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Ask, argument);

    /// <summary>Runs <c>answer</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void AnswerChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Answer, argument);

    /// <summary>Runs <c>music</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void MusicChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Music, argument);

    /// <summary>Runs <c>qgossip</c>, and the <c>-</c> row that repeats it.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    public static void QuestChannel(in CommandContext context, ReadOnlySpan<char> argument) =>
        Run(context, Quest, argument);

    /// <summary>The shared body of every public channel.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="channel">Channel being spoken.</param>
    /// <param name="argument">Message, or empty to toggle.</param>
    /// <exception cref="ArgumentNullException"><paramref name="channel"/> is null.</exception>
    public static void Run(in CommandContext context, Channel channel, ReadOnlySpan<char> argument)
    {
        ArgumentNullException.ThrowIfNull(channel);

        Character actor = context.Character;
        ReadOnlySpan<char> text = argument.Trim();

        // do_qgossip refuses before the toggle, so an off-quest character cannot even
        // silence or unsilence the channel.
        if (channel.QuestOnly && !actor.IsImmortal && !actor.OnQuest)
        {
            SendToCharacter.WriteLine(context, QuestRefusal);
            return;
        }

        if (text.IsEmpty)
        {
            if ((actor.Comm & channel.OffFlag) != 0)
            {
                SendToCharacter.WriteLine(context, channel.OnLine);
                actor.Comm &= ~channel.OffFlag;
            }
            else
            {
                SendToCharacter.WriteLine(context, channel.OffLine);
                actor.Comm |= channel.OffFlag;
            }

            Comm.WaitState(actor, Comm.ChannelWait(actor.Level));
            return;
        }

        if (Comm.RefuseQuiet(context, actor)
            || Comm.RefuseRevoked(context, actor))
        {
            return;
        }

        if (channel.Screened && !actor.IsImmortal && Comm.IsProfane(text))
        {
            SendToCharacter.WriteLine(context, ClanCommands.ProfanityRefusal);
            return;
        }

        if (Comm.RefuseCorner(context, actor))
        {
            return;
        }

        actor.Comm &= ~channel.OffFlag;

        Act.Write(context, channel.SelfFormat, ActTarget.ToChar, text: text);

        foreach (Character other in context.World.Characters)
        {
            if (other.IsNpc
                || ReferenceEquals(other, actor)
                || (other.Comm & (channel.OffFlag | CommFlags.Quiet)) != 0
                || (channel.QuestOnly && !other.IsImmortal && !other.OnQuest)
                || other.IsForgotten(actor.Name))
            {
                continue;
            }

            Act.Write(context, channel.OtherFormat, ActTarget.ToVictim, other, text: text);
        }

        Comm.WaitState(actor, Comm.ChannelWait(actor.Level));
    }
}
