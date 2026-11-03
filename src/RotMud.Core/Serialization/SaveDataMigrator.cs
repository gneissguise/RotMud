using RotMud.Core.Domain;

namespace RotMud.Core.Serialization;

/// <summary>Why a stored character document cannot be loaded.</summary>
public enum SaveDataRefusal
{
    /// <summary>The document is loadable, either as it stands or after its steps.</summary>
    None = 0,

    /// <summary>The document carries a version this build has never heard of.</summary>
    NewerBuild = 1,

    /// <summary>The document names a version no build has ever written.</summary>
    UnknownOlder = 2,
}

/// <summary>
/// Decides whether a stored document can be loaded, stepping an older one forward
/// to the current shape first.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CharacterSaveData.Version"/> is written on every save and, until this type
/// existed, read by nothing: a row written by a newer build deserialised into whatever
/// happened to line up and was then treated as current. The contract here is that a version
/// above <see cref="CharacterSaveData.CurrentVersion"/> is refused, an older one is stepped
/// forward, and a document that names a version no build ever wrote is refused rather than
/// guessed at.
/// </para>
/// <para>
/// A document whose JSON has no <c>version</c> property reads as
/// <see cref="OldestVersion"/>, not as the property's initialiser: the source-generated reader
/// leaves an absent member at its default even though <c>new CharacterSaveData()</c> starts at
/// <see cref="CharacterSaveData.CurrentVersion"/>. That is the convenient outcome, because a body
/// written before the property existed is exactly a body of the oldest shape, so it walks the
/// same chain as an explicit zero rather than needing a case of its own.
/// </para>
/// <para>
/// Nothing here writes. A migrated document is the login's working copy; the row keeps its
/// old version until the character is next saved, which happens on <c>save</c>, <c>quit</c>,
/// autosave, and session end.
/// </para>
/// </remarks>
public static class SaveDataMigrator
{
    /// <summary>Lowest version any build has written, which is also what a body without one reads as.</summary>
    public const int OldestVersion = 0;

    /// <summary>
    /// One step per version, applied in order. The version key is the version the step
    /// produces, so the table reads as a chain rather than a list of edits.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Version 1 only stamps the version. Every field added since the contract was written
    /// travels with a default, so a version zero body needs nothing else; the step exists so
    /// the first real shape change has one obvious place to land, and version 2 is that change.
    /// </para>
    /// <para>
    /// Version 2 carries the race bonus groups, which <c>fread_char</c> re-grants on every
    /// load for the source's own benefit (<c>save.c:742</c>). Here it is a one-time repair
    /// instead: a body written before the column existed lacks the skills a race grants, and
    /// stepping the document once is enough because the grant is written back on the next save.
    /// </para>
    /// <para>
    /// Version 3 carries the four condition counters, the <c>Cnd</c> key. A body that predates it
    /// has no array at all, and an empty array would load as a starving character, so the step
    /// seeds the counters a new character starts at. The wimpy threshold and the saving throw
    /// landed in the same version and need no step, because zero is both the source's default and
    /// what an absent member reads as.
    /// </para>
    /// <para>
    /// Version 4 carries the instance half of a carried object. It needs no rewriting here,
    /// because every one of those keys reads as null and the restore path falls back to the
    /// prototype for each of them; the step exists so the chain has no gap, which is what
    /// <see cref="TryPrepare"/> requires of a version it cannot name.
    /// </para>
    /// <para>
    /// Version 5 carries the character's affect list. An older body has no such key and reads as
    /// an empty list, which is exactly the state it described: a version 4 row stored the flag
    /// vectors an affect sets but no affect, so nothing on that character ever expired, and the
    /// most the step can honestly do is leave it with none.
    /// </para>
    /// <para>
    /// Version 6 carries <c>Ityp</c>, the per-instance item type. A body without it restores the
    /// type from the object's prototype, which is what the source's conditional write means: the
    /// key only ever names a type that has diverged, and a body that predates it described no
    /// divergence that this step could reconstruct.
    /// </para>
    /// </remarks>
    private static readonly (int To, Func<CharacterSaveData, CharacterSaveData> Step)[] Steps =
    [
        (1, StampVersionOne),
        (2, GrantRaceSkills),
        (3, SeedConditionCounters),
        (4, StampVersionFour),
        (5, StampVersionFive),
        (6, StampVersionSix),
    ];

    /// <summary>Steps a document forward, or reports why it cannot be read.</summary>
    /// <param name="document">Document as it came out of the store.</param>
    /// <param name="prepared">Document to use, unchanged when no step was needed.</param>
    /// <param name="refusal">Why the document was refused, or <see cref="SaveDataRefusal.None"/>.</param>
    /// <returns>Whether <paramref name="prepared"/> may be applied to a character.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is null.</exception>
    public static bool TryPrepare(
        CharacterSaveData document,
        out CharacterSaveData prepared,
        out SaveDataRefusal refusal)
    {
        ArgumentNullException.ThrowIfNull(document);

        prepared = document;
        refusal = SaveDataRefusal.None;

        if (document.Version > CharacterSaveData.CurrentVersion)
        {
            refusal = SaveDataRefusal.NewerBuild;
            return false;
        }

        // Below zero is not an older shape, it is a value nothing has ever written. The walk
        // below would otherwise start at zero and happily stamp it as current.
        if (document.Version < OldestVersion)
        {
            refusal = SaveDataRefusal.UnknownOlder;
            return false;
        }

        for (int version = document.Version + 1; version <= CharacterSaveData.CurrentVersion; version++)
        {
            Func<CharacterSaveData, CharacterSaveData>? step = StepTo(version);

            if (step is null)
            {
                refusal = SaveDataRefusal.UnknownOlder;
                return false;
            }

            prepared = step(prepared);
        }

        return true;
    }

    private static Func<CharacterSaveData, CharacterSaveData>? StepTo(int version)
    {
        foreach ((int to, Func<CharacterSaveData, CharacterSaveData> step) in Steps)
        {
            if (to == version)
            {
                return step;
            }
        }

        return null;
    }

    private static CharacterSaveData StampVersionOne(CharacterSaveData document) =>
        document with { Version = 1 };

    /// <summary>
    /// Grants the race's bonus skills to a body that predates the column.
    /// </summary>
    /// <remarks>
    /// A skill already at or above one percent is left alone, which is the same guard
    /// <c>group_add</c> applies, so a character who has since trained sneak keeps the training.
    /// The learned array is grown to the current skill table first, because a document written
    /// before a skill row was added is shorter than the table.
    /// </remarks>
    private static CharacterSaveData GrantRaceSkills(CharacterSaveData document)
    {
        if (RaceTable.At(document.Race) is not { } race || race.Skills.Length == 0)
        {
            return document with { Version = 2 };
        }

        int[] learned = new int[Math.Max(document.Learned.Length, SkillTable.Count)];
        document.Learned.CopyTo(learned, 0);

        bool granted = false;

        foreach (string name in race.Skills)
        {
            int skill = SkillTable.Lookup(name);

            if (skill <= 0 || learned[skill] != 0)
            {
                continue;
            }

            learned[skill] = 1;
            granted = true;
        }

        return document with
        {
            Version = 2,
            Learned = granted ? learned : document.Learned,
        };
    }

    /// <summary>
    /// Seeds the condition counters on a body that predates the <c>Cnd</c> key.
    /// </summary>
    /// <param name="document">Document being stepped.</param>
    /// <returns>The document at version 3.</returns>
    /// <remarks>
    /// A body that carries a full array is left alone, because the counters are live state rather
    /// than a missing column: a character who logs in hungry should stay hungry. Only an absent or
    /// short array is replaced, and with the counters a brand new character starts at.
    /// </remarks>
    private static CharacterSaveData SeedConditionCounters(CharacterSaveData document) =>
        document with
        {
            Version = 3,
            Conditions = document.Conditions is { Length: Conditions.Count }
                ? document.Conditions
                : Conditions.CreateDefault(),
        };

    /// <summary>
    /// Stamps the version that introduced the instance half of the item document.
    /// </summary>
    /// <param name="document">Document being stepped.</param>
    /// <returns>The document at version 4.</returns>
    /// <remarks>
    /// Nothing is rewritten: an item body without the new keys restores every one of them from
    /// its prototype, which is exactly the state a body written before they existed described.
    /// </remarks>
    private static CharacterSaveData StampVersionFour(CharacterSaveData document) =>
        document with { Version = 4 };

    /// <summary>
    /// Stamps the version that introduced the character affect list.
    /// </summary>
    /// <param name="document">Document being stepped.</param>
    /// <returns>The document at version 5.</returns>
    /// <remarks>
    /// An absent <c>affects</c> key reads as an empty list, so nothing is rewritten. The step also
    /// leaves <see cref="CharacterSaveData.AffectedBy"/> and <see cref="CharacterSaveData.ShieldedBy"/>
    /// alone: a bit can be justified by worn equipment rather than by a character affect, and the
    /// login re-wears the restored objects, so clearing the vectors here would be a guess.
    /// </remarks>
    private static CharacterSaveData StampVersionFive(CharacterSaveData document) =>
        document with { Version = 5 };

    /// <summary>
    /// Stamps the version that introduced the per-instance item type.
    /// </summary>
    /// <param name="document">Document being stepped.</param>
    /// <returns>The document at version 6.</returns>
    /// <remarks>
    /// Nothing is rewritten. An absent <c>Ityp</c> reads as null per object and the restore path
    /// takes the prototype's type, which is the same object the source would have written no key
    /// for.
    /// </remarks>
    private static CharacterSaveData StampVersionSix(CharacterSaveData document) =>
        document with { Version = 6 };
}
