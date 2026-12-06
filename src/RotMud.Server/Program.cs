using RotMud.Server.Headless;
using RotMud.Server.Hosting;

if (args.Length > 0 && string.Equals(args[0], "--headless", StringComparison.Ordinal))
{
    string root = args.Length > 1 ? args[1] : Directory.GetCurrentDirectory();

    try
    {
        return HeadlessRunner.Run(root, Console.Out);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine(exception);
        return 1;
    }
}

return ServerProgram.Run(
    args,
    createBuilder: WebApplication.CreateSlimBuilder);

/// <summary>Exposed so the WebSocket integration probes can host the real pipeline.</summary>
public partial class Program;
