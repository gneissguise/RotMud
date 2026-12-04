using RotMud.Scripting.Client;
using RotMud.Scripting.Sidecar;

int port = 4041;
string token = "";
string corpus = "";
int startRoom = 3001;
string character = "Sidecar";
bool interactive = false;

for (int index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case "--port" when index + 1 < args.Length:
            port = int.Parse(args[++index], System.Globalization.CultureInfo.InvariantCulture);
            break;
        case "--token" when index + 1 < args.Length:
            token = args[++index];
            break;
        case "--corpus" when index + 1 < args.Length:
            corpus = args[++index];
            break;
        case "--start-room" when index + 1 < args.Length:
            startRoom = int.Parse(args[++index], System.Globalization.CultureInfo.InvariantCulture);
            break;
        case "--character" when index + 1 < args.Length:
            character = args[++index];
            break;
        case "--interactive":
            interactive = true;
            break;
        default:
            Console.Error.WriteLine($"Unknown argument: {args[index]}");
            return 2;
    }
}

if (!interactive && string.IsNullOrWhiteSpace(token))
{
    Console.Error.WriteLine("A sidecar token is required for TCP mode. Pass --token or set it in the supervisor's configuration.");
    return 2;
}

if (string.IsNullOrWhiteSpace(corpus))
{
    string root = FindRepositoryRoot(Directory.GetCurrentDirectory());
    corpus = Path.Combine(root, "rot14-src", "area");
}

ScriptingSidecarOptions options = new()
{
    Port = port,
    Token = token,
};

SidecarWorld world = SidecarWorld.Load(corpus, startRoom, character);

if (interactive)
{
    return SidecarConsole.Run(world);
}

await using SidecarServer server = new(world, options);

server.Start();
Console.WriteLine($"RotMud scripting sidecar listening on 127.0.0.1:{server.Port}.");

using CancellationTokenSource stopping = new();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopping.Cancel();
};

try
{
    await Task.Delay(Timeout.Infinite, stopping.Token);
}
catch (OperationCanceledException)
{
    // Ctrl+C is the normal shutdown path.
}

return 0;

static string FindRepositoryRoot(string start)
{
    string full = Path.GetFullPath(start);
    DirectoryInfo? current = new(File.Exists(full) ? Path.GetDirectoryName(full)! : full);

    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "RotMud.slnx")))
        {
            return current.FullName;
        }

        current = current.Parent;
    }

    return Directory.GetCurrentDirectory();
}
