using Microsoft.Extensions.DependencyInjection;
using RotMud.Server.Configuration;
using RotMud.Server.Hosting;
using RotMud.Server.Migrations;

// A migration verb takes the process over: the switch and everything after it are removed from the
// host's arguments so the configuration binder never sees them, and the run exits before Kestrel is
// built. Everything before the switch still reaches the host, so --urls and friends still apply.
MigrationRequest migration = MigrateVerbs.Parse(args, out string[] hostArguments);

WebApplicationBuilder builder = WebApplication.CreateBuilder(hostArguments);

// A .env beside the content root is the developer's way to hand the process a secret without
// putting it in a shell profile or the repository. It is read before anything binds, and it never
// overwrites a variable the environment already defines.
DotEnvResult dotEnv = DotEnv.Load(builder.Environment.ContentRootPath);

if (dotEnv.Applied > 0)
{
    builder.Configuration.AddEnvironmentVariables();
}

// .env spells the development password ADMIN_PASS. The options surface stays under RotMud, so the
// one name is joined to the other here rather than in the binder.
if (builder.Configuration["ADMIN_PASS"] is { Length: > 0 } adminPass
    && string.IsNullOrEmpty(builder.Configuration[$"{ServerOptions.SectionName}:AdminPassword"]))
{
    builder.Configuration[$"{ServerOptions.SectionName}:AdminPassword"] = adminPass;
}

// Registration lives in ServerComposition so a test can build the container with validation on.
ServerComposition.AddRotMudServer(builder.Services, builder.Configuration, builder.Environment);

WebApplication app = builder.Build();

foreach (string warning in dotEnv.Warnings)
{
    app.Logger.LogWarning("{Warning}", warning);
}

if (dotEnv.Applied > 0)
{
    app.Logger.LogInformation("Loaded {Count} variables from {File}.", dotEnv.Applied, DotEnv.FileName);
}

ServerOptions options = app.Services.GetRequiredService<ServerOptions>();

if (migration.Handled)
{
    string migrationRoot = ContentPaths.LocateRepositoryRoot(app.Environment.ContentRootPath);

    return MigrateVerbs.Run(
        migration,
        ContentPaths.Resolve(options.DatabasePath, migrationRoot),
        ContentPaths.Resolve(options.MigrationsDirectory, migrationRoot),
        Console.Out,
        Console.Error);
}

if (options.AllowAnyLogin && !app.Environment.IsDevelopment())
{
    app.Logger.LogWarning(
        "RotMud:AllowAnyLogin is enabled outside Development; every login is accepted with a transient character that is never saved.");
}

if (options.AdminPassword.Length > 0)
{
    if (app.Environment.IsDevelopment())
    {
        app.Logger.LogWarning(
            "The development admin account is enabled: `admin` opens a C# session as a transient Implementor that is never saved.");
    }
    else
    {
        app.Logger.LogWarning(
            "RotMud:AdminPassword is set outside Development, where the admin account is refused; the value is being ignored. Unset it unless this host is meant to be Development.");
    }
}

app.MapRotMud();
app.Run();

// The migration verbs return their own code above; a served run reaches here and ends at the stop
// signal, which is a clean exit.
return 0;

/// <summary>Exposed so the WebSocket integration probes can host the real pipeline.</summary>
public partial class Program;
