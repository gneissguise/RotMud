// Ported from RoT 1.4 (ROT1_4Src/src/alias.c and ROT1_4Src/src/merc.h).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// One entry of <c>pcdata-&gt;alias</c> with the text it stands for.
/// </summary>
/// <remarks>
/// The source keeps two parallel arrays, <c>alias[]</c> and <c>alias_sub[]</c>, in the order the
/// player defined them, and substitutes the first exact match. A pair keeps that order and that
/// pairing in one value.
/// </remarks>
/// <param name="Name">Word the player types, matched exactly against the first word of a line.</param>
/// <param name="Substitution">Text that replaces it, with the rest of the line appended.</param>
public readonly record struct CommandAlias(string Name, string Substitution);
