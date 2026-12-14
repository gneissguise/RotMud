using RotMud.Core.Domain;
using RotMud.Core.Flags;
using RotMud.Core.Serialization;

namespace RotMud.Server.Net;

/// <summary>
/// The document a brand new player starts from.
/// </summary>
/// <remarks>
/// <para>
/// Stands in for the new-character branch of <c>nanny</c> plus <c>new_char</c>
/// (<c>recycle.c</c>) until the full creation sequence exists: level 1, standing,
/// prompt and compact mode on, colour on, and the three vitals at the
/// <see cref="Vitals.NewCharacterValue"/> default that <c>recycle.c</c> assigns.
/// </para>
/// <para>
/// The room is left at 0 so the login flow falls back to its configured start
/// room, which keeps a redeployed world from stranding a character in a vnum that
/// no longer exists.
/// </para>
/// </remarks>
internal static class NewPlayer
{
    /// <summary>Builds the starting document for a name.</summary>
    /// <param name="name">Player name, already capitalised.</param>
    /// <param name="now">Timestamp to record.</param>
    /// <returns>The initial document.</returns>
    public static CharacterSaveData Create(string name, DateTimeOffset now)
    {
        Character template = new(0, name)
        {
            Level = 1,
            Position = Positions.Standing,
            DefaultPosition = Positions.Standing,
            Comm = CommFlags.Compact | CommFlags.Prompt | CommFlags.Combine,
            Act = 0,
            Prompt = Character.DefaultPrompt,

            // new_char sets armor[i] = 100 for all four slots.
            ArmorClass = [100, 100, 100, 100],
        };

        return CharacterSaveData.FromCharacter(template, now);
    }
}
