using RotMud.Commands.Comm;
using RotMud.Commands.Interp;
using RotMud.Core.Domain;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>do_save</c> port from <c>act_comm.c</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// The C version calls <c>save_char_obj</c> and then tells the player that
/// automatic saving exists. The port keeps the same message and hands the write
/// to <see cref="ICommandSink.SaveCharacter"/>, which snapshots on this thread
/// and writes in the background, so the pulse loop never waits on disk.
/// </para>
/// <para>
/// The save costs four rounds of lag, <c>WAIT_STATE(ch, 4 * PULSE_VIOLENCE)</c>, which a player
/// feels because the character stays in the world while it is paid.
/// </para>
/// </remarks>
public static class SaveCommand
{
    /// <summary>Message shown after a save, matching <c>do_save</c>.</summary>
    public const string SavedMessage = "Saving. Remember that ROT has automatic saving.";

    /// <summary>Runs <c>save</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_save</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument)
    {
        Character character = context.Character;

        if (character.IsNpc)
        {
            return;
        }

        context.Sink.SaveCharacter(character);
        SendToCharacter.WriteLine(context, SavedMessage);
        Comm.Comm.WaitState(character, 4 * PulseConstants.PulseViolence);
    }
}
