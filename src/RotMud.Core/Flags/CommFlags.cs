namespace RotMud.Core.Flags;

/// <summary>
/// <c>COMM_*</c> bits of <c>char_data.comm</c>. Used for players and mobiles.
/// <see cref="NoAnnounce"/> is macro <c>ee</c>, bit 30, written as token
/// <c>e</c>. Values follow <c>ROT1_4Src/src/merc.h</c>.
/// </summary>
[Flags]
public enum CommFlags : ulong
{
    None = 0,
    Quiet = 1UL << 0,
    Deaf = 1UL << 1,
    NoWiz = 1UL << 2,
    NoOoc = 1UL << 3,
    NoGossip = 1UL << 4,
    NoAsk = 1UL << 5,
    NoMusic = 1UL << 6,
    NoClan = 1UL << 7,
    NoQuote = 1UL << 8,
    ShoutsOff = 1UL << 9,
    TrueTrust = 1UL << 10,
    Compact = 1UL << 11,
    Brief = 1UL << 12,
    Prompt = 1UL << 13,
    Combine = 1UL << 14,
    TelnetGa = 1UL << 15,
    ShowAffects = 1UL << 16,
    NoGrats = 1UL << 17,
    Wiped = 1UL << 18,
    NoEmote = 1UL << 19,
    NoShout = 1UL << 20,
    NoTell = 1UL << 21,
    NoChannels = 1UL << 22,
    NoCGossip = 1UL << 23,
    SnoopProof = 1UL << 24,
    Afk = 1UL << 25,
    Long = 1UL << 26,
    Store = 1UL << 27,
    NoQGossip = 1UL << 28,
    NoSocial = 1UL << 29,
    NoAnnounce = 1UL << 30,
}
