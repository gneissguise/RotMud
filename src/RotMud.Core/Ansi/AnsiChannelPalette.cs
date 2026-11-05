// Ported from RoT 1.4 (ROT1_4Src/src/comm.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Ansi;

/// <summary>
/// Channel tokens whose color is player-overridable, in the order used by
/// <c>colour_channel</c> (<c>ROT1_4Src/src/comm.c</c>).
/// </summary>
public enum AnsiChannel : byte
{
    /// <summary><c>{A</c>, auction.</summary>
    Auction = 0,

    /// <summary><c>{E</c>, clan gossip.</summary>
    ClanGossip = 1,

    /// <summary><c>{F</c>, clan talk.</summary>
    ClanTalk = 2,

    /// <summary><c>{H</c>, gossip.</summary>
    Gossip = 3,

    /// <summary><c>{J</c>, grats.</summary>
    Grats = 4,

    /// <summary><c>{K</c>, group tell.</summary>
    GroupTell = 5,

    /// <summary><c>{L</c>, immortal talk.</summary>
    ImmortalTalk = 6,

    /// <summary><c>{N</c>, music.</summary>
    Music = 7,

    /// <summary><c>{P</c>, question and answer.</summary>
    Question = 8,

    /// <summary><c>{Q</c>, quote.</summary>
    Quote = 9,

    /// <summary><c>{S</c>, say.</summary>
    Say = 10,

    /// <summary><c>{T</c>, shout and yell.</summary>
    Shout = 11,

    /// <summary><c>{U</c>, tell and reply.</summary>
    Tell = 12,

    /// <summary><c>{V</c>, wiznet.</summary>
    Wiznet = 13,

    /// <summary><c>{a</c>, mobile talk.</summary>
    MobileTalk = 14,

    /// <summary><c>{e</c>, room title.</summary>
    RoomTitle = 15,

    /// <summary><c>{f</c>, opponent condition.</summary>
    OpponentCondition = 16,

    /// <summary><c>{h</c>, fight actions.</summary>
    FightActions = 17,

    /// <summary><c>{i</c>, opponent fight actions.</summary>
    OpponentFightActions = 18,

    /// <summary><c>{j</c>, disarm.</summary>
    Disarm = 19,

    /// <summary><c>{k</c>, witness.</summary>
    Witness = 20,

    /// <summary><c>{l</c>, quest gossip.</summary>
    QuestGossip = 21,
}

/// <summary>
/// Per-character channel color overrides. A value of 0 means "use the default"
/// and 1 to 16 select a color, matching the <c>colour_channel</c> table.
/// </summary>
public sealed class AnsiChannelPalette
{
    /// <summary>
    /// Number of overridable channels, taken from the enum so a new channel cannot leave the
    /// fixed array one short at runtime.
    /// </summary>
    public static int Count { get; } = Enum.GetValues<AnsiChannel>().Length;

    private readonly byte[] _overrides = new byte[Count];

    /// <summary>Gets or sets one channel override.</summary>
    /// <param name="channel">Channel to read or write.</param>
    /// <returns>The stored selection, where 0 means "use the default".</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="channel"/> is not a defined channel.</exception>
    public byte this[AnsiChannel channel]
    {
        get
        {
            int index = (int)channel;
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            return _overrides[index];
        }

        set
        {
            int index = (int)channel;
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Count);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(value, (byte)16);
            _overrides[index] = value;
        }
    }
}
