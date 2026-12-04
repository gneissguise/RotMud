using RotMud.Headless;

string root = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();

try
{
    return HeadlessRunner.Run(root, Console.Out);
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
