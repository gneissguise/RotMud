namespace RotMud.Commands.Interp;

/// <summary>
/// One row of <c>cmd_table</c>, matching <c>struct cmd_type</c> in
/// <c>interp.h:56</c>.
/// </summary>
/// <param name="Name">Command word, matched by prefix and compared by first character.</param>
/// <param name="Handler">
/// Implementation, or null when the command is ported but not yet implemented.
/// </param>
/// <param name="Position">Minimum <c>POS_*</c> value required to run the command.</param>
/// <param name="Level">Minimum trusted level required to run the command.</param>
/// <param name="Tier">
/// 1 for everyone. Any other value also requires a class at or above
/// <see cref="RotMud.Core.Domain.Levels.TierClassMinimum"/> or a hero level.
/// </param>
/// <param name="Log">Logging policy.</param>
/// <param name="Show">Whether <c>commands</c> and <c>wizhelp</c> list the command.</param>
public readonly record struct CommandDef(
    string Name,
    CommandHandler? Handler,
    int Position,
    int Level,
    int Tier,
    CommandLog Log,
    bool Show);
