namespace RotMud.Server.Net;

/// <summary>What the browser told the server in <c>client.hello</c> and <c>client.resize</c>.</summary>
/// <param name="Protocol">Declared protocol version, or 0 before <c>client.hello</c>.</param>
/// <param name="Name">Client name, or null before <c>client.hello</c>.</param>
/// <param name="Columns">Reported terminal columns.</param>
/// <param name="Rows">Reported terminal rows.</param>
public sealed record ClientInfo(int Protocol, string? Name, int Columns, int Rows)
{
    /// <summary>Default assumptions before the client reports anything.</summary>
    public static ClientInfo Unknown { get; } = new(0, null, 80, 24);
}
