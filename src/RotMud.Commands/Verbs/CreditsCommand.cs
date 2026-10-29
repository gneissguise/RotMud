using RotMud.Commands.Interp;

namespace RotMud.Commands.Verbs;

/// <summary>
/// The <c>credits</c> command, which <c>do_credits</c> defines as a lookup of the
/// <c>diku</c> help entry (<c>ROT1_4Src/src/act_info.c:2975</c>).
/// </summary>
/// <remarks>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// <para>
/// This command is a licence obligation, not a nicety: the DikuMud licence
/// requires a <c>credits</c> command that reports the original authors' names,
/// addresses, and a statement that they created DikuMud, and the RoT licence
/// adds RoT and ROM to the credit display. Do not stub it out, and do not edit
/// the help text it prints.
/// </para>
/// </remarks>
public static class CreditsCommand
{
    /// <summary>Runs <c>credits</c>.</summary>
    /// <param name="context">Command context.</param>
    /// <param name="argument">Ignored, matching <c>do_credits</c>.</param>
    public static void Execute(in CommandContext context, ReadOnlySpan<char> argument) =>
        HelpCommand.Execute(context, "diku");
}
