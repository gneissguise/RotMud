namespace RotMud.Server.Configuration;

/// <summary>
/// Resolves the repository-relative paths the host reads at boot.
/// </summary>
/// <remarks>
/// The content root is the server project directory in a checkout and the application directory in
/// a published image. The repository marker is <c>RotMud.slnx</c>, which a published image does not
/// ship, so the search falls back to the content root and every relative setting then resolves
/// against the image.
/// </remarks>
public static class ContentPaths
{
    /// <summary>Resolves a configured path against a root.</summary>
    /// <param name="path">Configured path, absolute or relative.</param>
    /// <param name="root">Root a relative path is joined to.</param>
    /// <returns>The path to use.</returns>
    public static string Resolve(string path, string root) =>
        Path.IsPathRooted(path) ? path : Path.Combine(root, path);

    /// <summary>Finds the repository root above a content root.</summary>
    /// <param name="contentRoot">Host content root.</param>
    /// <returns>The directory holding <c>RotMud.slnx</c>, or the content root when none is found.</returns>
    public static string LocateRepositoryRoot(string contentRoot)
    {
        foreach (string start in new[] { contentRoot, Directory.GetCurrentDirectory() })
        {
            DirectoryInfo? current = new(start);

            while (current is not null)
            {
                if (File.Exists(Path.Combine(current.FullName, "RotMud.slnx")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }
        }

        return contentRoot;
    }
}
