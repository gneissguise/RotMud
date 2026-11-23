namespace RotMud.Tests.Unit;

/// <summary>The collections that own a resource shared by more than one class.</summary>
public static class TestCollections
{
    /// <summary>Reads the shipped corpus, the licence file, and the generated manual.</summary>
    public const string LicenceScan = "LicenceScan";
}

/// <summary>
/// Serializes the scans that read the licence-bearing corpus and the generated manual.
/// </summary>
/// <remarks>
/// The files are read-only, so the scan is safe to repeat. It is serialized because it walks the
/// same repository tree as the documentation and layout scans, and a future case that compares
/// the shipped help against the manual must not race a test that enumerates the same files.
/// </remarks>
[CollectionDefinition(TestCollections.LicenceScan, DisableParallelization = true)]
public sealed class LicenceScanCollection
{
}
