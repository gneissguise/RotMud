using RotMud.Server.Hosting;

return ServerProgram.Run(
    args,
    createBuilder: WebApplication.CreateSlimBuilder);

/// <summary>Exposed so the WebSocket integration probes can host the real pipeline.</summary>
public partial class Program;
