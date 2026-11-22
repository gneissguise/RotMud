using RotMud.Server.Configuration;

namespace RotMud.Server.Net;

/// <summary>
/// The origin decision the WebSocket upgrade makes before a session exists.
/// </summary>
/// <remarks>
/// A browser sends <c>Origin</c>, and it must match either the configured allowlist or, when the
/// allowlist is empty, the host the request arrived on. A non-browser client sends no header at
/// all, which is accepted so a probe or a CLI can connect. The comparison is ordinal and
/// case-insensitive, and it is exact: a trailing slash or a different port is a different origin.
/// </remarks>
public static class OriginPolicy
{
    /// <summary>Decides whether an origin header is acceptable.</summary>
    /// <param name="origin">Value of the <c>Origin</c> header, or null when absent.</param>
    /// <param name="scheme">Request scheme.</param>
    /// <param name="host">Request host and port.</param>
    /// <param name="allowed">Configured origins, empty for same-origin only.</param>
    /// <returns>Whether the upgrade may proceed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="allowed"/> is null.</exception>
    public static bool IsAllowed(
        string? origin,
        string scheme,
        string host,
        IReadOnlyList<string> allowed)
    {
        ArgumentNullException.ThrowIfNull(allowed);

        // Non-browser clients (probes, CLI tools) send no Origin header at all.
        if (string.IsNullOrEmpty(origin))
        {
            return true;
        }

        if (allowed.Count == 0)
        {
            return string.Equals(origin, $"{scheme}://{host}", StringComparison.OrdinalIgnoreCase);
        }

        foreach (string candidate in allowed)
        {
            if (string.Equals(origin, candidate, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Decides whether a request's origin is acceptable.</summary>
    /// <param name="request">Upgrade request.</param>
    /// <param name="options">Bound options carrying the allowlist.</param>
    /// <returns>Whether the upgrade may proceed.</returns>
    /// <exception cref="ArgumentNullException">A required argument is null.</exception>
    public static bool IsAllowed(HttpRequest request, ServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(options);

        return IsAllowed(
            request.Headers.Origin,
            request.Scheme,
            request.Host.ToString(),
            options.AllowedOrigins);
    }
}
