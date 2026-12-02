namespace RotMud.Core.Flags;

/// <summary>
/// <c>OFF_*</c> and <c>ASSIST_*</c> bits of <c>mob_index_data.off_flags</c>. The
/// assist bits share this vector even though they are not attacks. Bits 22 to
/// 25 (<c>W</c> to <c>Z</c>) are unused. Values follow
/// <c>rot14-src/src/merc.h</c>.
/// </summary>
[Flags]
public enum OffenseFlags : ulong
{
    None = 0,
    AreaAttack = 1UL << 0,
    Backstab = 1UL << 1,
    Bash = 1UL << 2,
    Berserk = 1UL << 3,
    Disarm = 1UL << 4,
    Dodge = 1UL << 5,
    Fade = 1UL << 6,
    Fast = 1UL << 7,
    Kick = 1UL << 8,
    KickDirt = 1UL << 9,
    Parry = 1UL << 10,
    Rescue = 1UL << 11,
    Tail = 1UL << 12,
    Trip = 1UL << 13,
    Crush = 1UL << 14,
    AssistAll = 1UL << 15,
    AssistAlign = 1UL << 16,
    AssistRace = 1UL << 17,
    AssistPlayers = 1UL << 18,
    AssistGuard = 1UL << 19,
    AssistVnum = 1UL << 20,
    Feed = 1UL << 21,
}
