namespace RotMud.Core.Domain;

/// <summary>
/// RESET_DATA: one reset command. <see cref="Command"/> is the file letter
/// (<c>M</c>, <c>O</c>, <c>P</c>, <c>G</c>, <c>E</c>, <c>D</c>, or <c>R</c>).
/// The <c>if_flag</c> column is read and discarded by the loader.
/// </summary>
public sealed record ResetData(char Command, int Arg1, int Arg2, int Arg3, int Arg4);
