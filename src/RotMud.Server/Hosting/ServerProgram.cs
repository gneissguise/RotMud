using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RotMud.Server.Backups;
using RotMud.Server.Configuration;
using RotMud.Server.Migrations;

namespace RotMud.Server.Hosting;

/// <summary>
/// The host program shared by the main server and any test or future JIT host.
/// </summary>
/// <remarks>
/// The main application passes <see cref="WebApplication.CreateSlimBuilder"/> and no extra
/// registrations, with no reflection-based startup. The optional callback and builder factory
/// exist so a test host or a future JIT entry point can reuse the same migration, dotenv, and
/// startup path without forking it.
/// </remarks>
public static class ServerProgram
{
    /// <summary>Runs the server until the host stops.</summary>
    /// <param name="args">Command line arguments.</param>
    /// <param name="configure">Extra service registrations, or null.</param>
    /// <param name="createBuilder">Builder factory, or null for the full web builder.</param>
    /// <returns>The process exit code.</returns>
    public static int Run(
        string[] args,
        Action<IServiceCollection, IConfiguration, IHostEnvironment>? configure = null,
        Func<string[], WebApplicationBuilder>? createBuilder = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        // A migration verb takes the process over: the switch and everything after it are removed
        // from the host's arguments so the configuration binder never sees them, and the run exits
        // before Kestrel is built. Everything before the switch still reaches the host, so
        // --urls and friends still apply.
        MigrationRequest migration = MigrateVerbs.Parse(args, out string[] hostArguments);

        // The backup verbs strip the same way, from what the migration parse left behind, so both
        // surfaces keep their host arguments and neither token ever reaches the configuration binder.
        BackupRequest backup = BackupVerbs.Parse(hostArguments, out hostArguments);

        if (migration.Handled && backup.Handled)
        {
            Console.Error.WriteLine("Run either a --migrate verb or a backup verb, not both.");
            return 2;
        }

        WebApplicationBuilder builder = (createBuilder ?? WebApplication.CreateBuilder)(hostArguments);

        // A .env beside the content root is the developer's way to hand the process a secret
        // without putting it in a shell profile or the repository. It is read before anything
        // binds, and it never overwrites a variable the environment already defines.
        DotEnvResult dotEnv = DotEnv.Load(builder.Environment.ContentRootPath);

        if (dotEnv.Applied > 0)
        {
            builder.Configuration.AddEnvironmentVariables();
        }


        // Registration lives in ServerComposition so a test can build the container with
        // validation on.
        ServerComposition.AddRotMudServer(builder.Services, builder.Configuration, builder.Environment);
        configure?.Invoke(builder.Services, builder.Configuration, builder.Environment);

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

        if (backup.Handled)
        {
            string backupRoot = ContentPaths.LocateRepositoryRoot(app.Environment.ContentRootPath);

            return BackupVerbs.Run(
                backup,
                ContentPaths.Resolve(options.DatabasePath, backupRoot),
                options.Backup,
                backupRoot,
                Console.Out,
                Console.Error);
        }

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

        if (!string.IsNullOrEmpty(options.DefaultPassword))
        {
            // The value is never logged: only the fact that the bootstrap credential is set.
            app.Logger.LogWarning(
                "RotMud:DefaultPassword is set, so a character with no stored hash is admitted with it and told to "
                + "set a password. Clear the setting once those accounts have an owner.");
        }


        app.MapRotMud();
        app.Run();

        // The migration verbs return their own code above; a served run reaches here and ends at
        // the stop signal, which is a clean exit.
        return 0;
    }
}
