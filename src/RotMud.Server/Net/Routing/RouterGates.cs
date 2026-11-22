namespace RotMud.Server.Net.Routing;

/// <summary>The pager as the routing chain sees it.</summary>
/// <remarks>
/// A stage takes the narrowest thing it needs, so a test can answer "did the page advance"
/// without a socket, a world, or a real pager.
/// </remarks>
public interface IPager
{
    /// <summary>Steps a waiting page.</summary>
    /// <param name="session">Session the line arrived on.</param>
    /// <param name="line">Canonical command text.</param>
    /// <returns>Whether the line was consumed by the pager.</returns>
    bool Step(DescriptorData session, ReadOnlySpan<char> line);
}

/// <summary>The masked credential exchange as the routing chain sees it.</summary>
public interface IPasswordGate
{
    /// <summary>Hands a line to an outstanding password prompt.</summary>
    /// <param name="session">Session the line arrived on.</param>
    /// <param name="line">Canonical command text.</param>
    /// <returns>Whether the line was consumed by a prompt.</returns>
    bool Handle(DescriptorData session, ReadOnlySpan<char> line);
}

/// <summary>The login state machine as the routing chain sees it.</summary>
public interface ILoginGate
{
    /// <summary>Hands a line to the login state machine.</summary>
    /// <param name="session">Session the line arrived on.</param>
    /// <param name="line">Canonical command text.</param>
    void Handle(DescriptorData session, ReadOnlySpan<char> line);
}
