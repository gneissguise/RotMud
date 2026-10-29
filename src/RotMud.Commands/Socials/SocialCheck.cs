using RotMud.Commands.Interp;
using RotMud.Commands.Lookup;
using RotMud.Commands.Verbs;
using RotMud.Core.Domain;
using RotMud.Core.Flags;

namespace RotMud.Commands.Socials;

/// <summary>
/// The <c>check_social</c> fallback: a word that is not a command is looked up in
/// the social table and, if it matches, played as a social.
/// </summary>
/// <remarks>
/// <para>
/// Ported from <c>check_social</c> in <c>interp.c</c>. The C interpreter calls it
/// after the command table misses, which is why <c>smile</c> works even though it
/// has no <c>cmd_table</c> row.
/// </para>
/// <para>
/// The message order matters: the room hears the emote before the actor sees
/// their own copy, and the target gets their own line last. An empty message is
/// the port's stand-in for the NULL the C loader stored for <c>$</c>.
/// </para>
/// <para>
/// Deferred: the C tail that makes a mobile occasionally answer a social
/// (9 in 16 mirror, 4 in 16 slap, 3 in 16 ignore). That needs a gameplay RNG
/// seam on the command context so tests stay deterministic.
/// </para>
/// </remarks>
public static class SocialCheck
{
    /// <summary>
    /// Tries to run the word as a social.
    /// </summary>
    /// <param name="context">Command context.</param>
    /// <param name="command">The word that failed command lookup.</param>
    /// <param name="argument">Everything after the command word.</param>
    /// <returns>
    /// <see langword="true"/> when the word named a social and the attempt was
    /// handled, including the refusals; <see langword="false"/> when no social
    /// matched and the caller should say <c>Huh?</c>.
    /// </returns>
    public static bool Check(in CommandContext context, ReadOnlySpan<char> command, ReadOnlySpan<char> argument)
    {
        SocialData? social = Find(context.World.Socials, command);

        if (social is null)
        {
            return false;
        }

        Character character = context.Character;

        if (!character.IsNpc && ((ulong)character.Comm & (ulong)CommFlags.NoEmote) != 0)
        {
            SendToCharacter.WriteLine(context, "You are anti-social!");
            return true;
        }

        switch (character.Position)
        {
            case Positions.Dead:
                SendToCharacter.WriteLine(context, "Lie still; you are DEAD.");
                return true;

            case Positions.Mortal:
            case Positions.Incap:
                SendToCharacter.WriteLine(context, "You are hurt far too bad for that.");
                return true;

            case Positions.Stunned:
                SendToCharacter.WriteLine(context, "You are too stunned to do that.");
                return true;

            case Positions.Sleeping when !social.Name.Equals("snore", StringComparison.OrdinalIgnoreCase):
                SendToCharacter.WriteLine(context, "In your dreams, or what?");
                return true;

            default:
                break;
        }

        ReadOnlySpan<char> target = ArgumentReader.Word(argument, out _);

        if (target.IsEmpty)
        {
            Act.Write(context, social.OthersNoArg, ActTarget.ToRoom);
            Act.Write(context, social.CharNoArg, ActTarget.ToChar);
            return true;
        }

        Character? victim = RoomSearch.FindCharacter(context, character.InRoom, target);

        if (victim is null)
        {
            SendToCharacter.WriteLine(context, "They aren't here.");
            return true;
        }

        if (ReferenceEquals(victim, character))
        {
            Act.Write(context, social.OthersAuto, ActTarget.ToRoom);
            Act.Write(context, social.CharAuto, ActTarget.ToChar);
            return true;
        }

        Act.Write(context, social.OthersFound, ActTarget.ToNotVictim, victim);
        Act.Write(context, social.CharFound, ActTarget.ToChar, victim);
        Act.Write(context, social.VictFound, ActTarget.ToVictim, victim);
        return true;
    }

    /// <summary>
    /// Finds a social by first character and prefix, the same matching rule the
    /// command table uses.
    /// </summary>
    /// <param name="socials">Social table in load order.</param>
    /// <param name="command">Word to match.</param>
    /// <returns>The first match, or <see langword="null"/>.</returns>
    public static SocialData? Find(IReadOnlyList<SocialData> socials, ReadOnlySpan<char> command)
    {
        if (command.IsEmpty)
        {
            return null;
        }

        char initial = char.ToLowerInvariant(command[0]);

        for (int index = 0; index < socials.Count; index++)
        {
            SocialData social = socials[index];

            if (social.Name.Length == 0 || char.ToLowerInvariant(social.Name[0]) != initial)
            {
                continue;
            }

            if (social.Name.AsSpan().StartsWith(command, StringComparison.OrdinalIgnoreCase))
            {
                return social;
            }
        }

        return null;
    }
}
