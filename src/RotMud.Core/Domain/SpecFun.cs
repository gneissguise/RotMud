// Ported from RoT 1.4 (rot14-src/src/special.c).
// RoT 1.4 is copyright 1996-1997 Russ Walsh. See THIRD-PARTY-NOTICES.md.

namespace RotMud.Core.Domain;

/// <summary>
/// The mobile special procedures, the <c>spec_table</c> rows of <c>special.c:87</c>.
/// </summary>
/// <remarks>
/// <para>
/// Ported from RoT 1.4, copyright 1996-1997 Russ Walsh. See
/// <c>THIRD-PARTY-NOTICES.md</c>.
/// </para>
/// <para>
/// An <c>#SPECIALS</c> block binds a mobile vnum to one of these by name, and the routines
/// themselves live in the command layer because nearly every one of them acts, casts, or
/// fights. The enum is therefore the identity, not the behaviour: it is what a prototype
/// carries, what an area file names, and what the OLC editor will print back.
/// </para>
/// <para>
/// The order is the source table's order, because the lookup is a prefix match that answers
/// with the first row it reaches: <c>spec_breath_</c> resolves to <c>spec_breath_any</c>
/// before it can reach <c>spec_breath_acid</c>, exactly as in the C.
/// </para>
/// </remarks>
public enum SpecFun
{
    /// <summary>No special procedure, the source's null <c>spec_fun</c>.</summary>
    None = 0,

    /// <summary><c>spec_boaz</c>.</summary>
    Boaz,

    /// <summary><c>spec_breath_any</c>: a dragon that picks its breath.</summary>
    BreathAny,

    /// <summary><c>spec_breath_acid</c>.</summary>
    BreathAcid,

    /// <summary><c>spec_breath_fire</c>.</summary>
    BreathFire,

    /// <summary><c>spec_breath_frost</c>.</summary>
    BreathFrost,

    /// <summary><c>spec_breath_gas</c>.</summary>
    BreathGas,

    /// <summary><c>spec_breath_lightning</c>.</summary>
    BreathLightning,

    /// <summary><c>spec_cast_adept</c>: a healer that blesses passers-by.</summary>
    CastAdept,

    /// <summary><c>spec_cast_cleric</c>.</summary>
    CastCleric,

    /// <summary><c>spec_cast_judge</c>.</summary>
    CastJudge,

    /// <summary><c>spec_cast_mage</c>.</summary>
    CastMage,

    /// <summary><c>spec_cast_undead</c>.</summary>
    CastUndead,

    /// <summary><c>spec_cast_clan_adept</c>: the adept that heals its own clan only.</summary>
    CastClanAdept,

    /// <summary><c>spec_executioner</c>.</summary>
    Executioner,

    /// <summary><c>spec_fido</c>: eats the corpses on the floor.</summary>
    Fido,

    /// <summary><c>spec_guard</c>.</summary>
    Guard,

    /// <summary><c>spec_janitor</c>: picks up trash.</summary>
    Janitor,

    /// <summary><c>spec_mayor</c>: walks a fixed route and opens the city gate.</summary>
    Mayor,

    /// <summary><c>spec_poison</c>.</summary>
    Poison,

    /// <summary><c>spec_thief</c>.</summary>
    Thief,

    /// <summary><c>spec_nasty</c>.</summary>
    Nasty,

    /// <summary><c>spec_troll_member</c>.</summary>
    TrollMember,

    /// <summary><c>spec_ogre_member</c>.</summary>
    OgreMember,

    /// <summary><c>spec_patrolman</c>.</summary>
    Patrolman,

    /// <summary><c>spec_dog_pee</c>.</summary>
    DogPee,
}

/// <summary>
/// The names behind <see cref="SpecFun"/>, the <c>spec_lookup</c> and <c>spec_name</c> ports
/// from <c>special.c:120-146</c>.
/// </summary>
public static class SpecFuns
{
    /// <summary>
    /// The source table's names in its own order, indexed by <see cref="SpecFun"/>.
    /// </summary>
    private static readonly string[] Names =
    [
        "",
        "spec_boaz",
        "spec_breath_any",
        "spec_breath_acid",
        "spec_breath_fire",
        "spec_breath_frost",
        "spec_breath_gas",
        "spec_breath_lightning",
        "spec_cast_adept",
        "spec_cast_cleric",
        "spec_cast_judge",
        "spec_cast_mage",
        "spec_cast_undead",
        "spec_cast_clan_adept",
        "spec_executioner",
        "spec_fido",
        "spec_guard",
        "spec_janitor",
        "spec_mayor",
        "spec_poison",
        "spec_thief",
        "spec_nasty",
        "spec_troll_member",
        "spec_ogre_member",
        "spec_patrolman",
        "spec_dog_pee",
    ];

    /// <summary>Every named procedure, in table order.</summary>
    /// <returns>The names from <c>spec_boaz</c> to <c>spec_dog_pee</c>.</returns>
    public static ReadOnlySpan<string> All => Names.AsSpan(1);

    /// <summary>The name of one procedure, the <c>spec_name</c> port.</summary>
    /// <param name="function">Procedure.</param>
    /// <returns>The table name, or an empty span for <see cref="SpecFun.None"/>.</returns>
    public static ReadOnlySpan<char> NameOf(SpecFun function) =>
        (uint)function < (uint)Names.Length ? Names[(int)function] : default;

    /// <summary>
    /// Resolves a name or prefix, the <c>spec_lookup</c> port.
    /// </summary>
    /// <param name="word">Name the area file or a builder typed.</param>
    /// <param name="function">The procedure, or <see cref="SpecFun.None"/> when nothing matches.</param>
    /// <returns>Whether a row matched.</returns>
    /// <remarks>
    /// The first character must match and the row name must start with the whole word, which
    /// is <c>str_prefix</c> against each row in table order. A word that reaches several rows
    /// therefore answers with the first one, as the source does.
    /// </remarks>
    public static bool TryLookup(ReadOnlySpan<char> word, out SpecFun function)
    {
        function = SpecFun.None;

        if (word.IsEmpty)
        {
            return false;
        }

        for (int index = 1; index < Names.Length; index++)
        {
            ReadOnlySpan<char> candidate = Names[index];

            if (char.ToLowerInvariant(candidate[0]) == char.ToLowerInvariant(word[0])
                && candidate.StartsWith(word, StringComparison.OrdinalIgnoreCase))
            {
                function = (SpecFun)index;
                return true;
            }
        }

        return false;
    }
}
