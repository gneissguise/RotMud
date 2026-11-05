namespace RotMud.Core.Domain;

/// <summary>
/// Which of the two carry limits a prospective pickup would break, the answer
/// <see cref="Character.CheckCarry(GameObject)"/> gives.
/// </summary>
/// <remarks>
/// The source asks the two questions in a fixed order, <c>can_carry_n</c> then
/// <c>can_carry_w</c>, and answers a different line for each, so a refusal has to
/// say which limit failed rather than merely that the pickup is not allowed.
/// </remarks>
public enum CarryLimit
{
    /// <summary>Both limits are satisfied.</summary>
    None = 0,

    /// <summary>The inventory slot count, <c>can_carry_n</c>.</summary>
    Count = 1,

    /// <summary>The carried weight, <c>can_carry_w</c>.</summary>
    Weight = 2,
}
