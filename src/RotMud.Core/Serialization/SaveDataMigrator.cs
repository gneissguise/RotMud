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
/// <see cref="OldestVersion"/>, because <see cref="CharacterSaveData.Version"/> has no initialiser
/// and only <see cref="CharacterSaveData.FromCharacter"/> stamps the current one. That is the
/// convenient outcome, because a body written before the property existed is exactly a body of the
/// oldest shape, so it walks the same chain as an explicit zero rather than needing a case of its
/// own.
/// </para>
/// <para>
/// Nothing here writes. A migrated document is the login's working copy; the row keeps its
/// old version until the character is next saved, which happens on <c>save</c>, <c>quit</c>,
/// autosave, and session end.
/// </para>
/// </remarks>
public static class SaveDataMigrator
{
    /// <summary>Lowest version a body can read as, which is what a document without the property gets.</summary>
    public const int OldestVersion = 0;

    /// <summary>
    /// One step per version, applied in order. The version key is the version the step
    /// produces, so the table reads as a chain rather than a list of edits.
    /// </summary>
    /// <remarks>
    /// The engine has not shipped, so the chain that accumulated while it was being written was
    /// collapsed: version 1 is the whole body this build writes, and the only older shape left is a
    /// document that predates the property and reads as zero. That step stamps it. The next shape
    /// change takes version 2, in this same table.
    /// </remarks>
    private static readonly (int To, Func<CharacterSaveData, CharacterSaveData> Step)[] Steps =
    [
        (1, StampVersionOne),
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
}
