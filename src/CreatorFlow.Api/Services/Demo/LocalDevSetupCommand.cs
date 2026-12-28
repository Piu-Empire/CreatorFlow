#if DEBUG
using System.Text;
using CreatorFlow.Api.Repositories.Demo;
using CreatorFlow.Api.Services.Auth;
using CreatorFlow.Data;
using CreatorFlow.Demo;
using Npgsql;

namespace CreatorFlow.Api.Services.Demo;

internal static class LocalDevSetupCommand
{
    private static readonly string[] Scripts = [
        "01_schema.sql", "04_password_reset_requests.sql", "05_auth_email_avatar.sql",
        "06_auth_token_version.sql", "07_idea_bank.sql", "08_platform_catalog_and_sprint.sql",
        "09_notifications.sql", "10_script_snapshot.sql", "11_project_platforms.sql"
    ];

    private static string ReadValue() =>
        Encoding.UTF8.GetString(Convert.FromBase64String(Console.ReadLine() ?? throw new EndOfStreamException()));

    internal static NpgsqlConnectionStringBuilder ReadTarget()
    {
        if (!Console.IsInputRedirected || !Console.IsOutputRedirected) throw new InvalidOperationException();
        return new()
        {
            Host = "127.0.0.1", Port = 5432, Database = DevSeedCommand.DatabaseName, SearchPath = "public",
            Username = ReadValue(), Password = ReadValue(), Timeout = 5, Pooling = false
        };
    }

    internal static string Decide(bool seeded, bool hasPlatforms, bool catalogOnly) =>
        seeded ? (hasPlatforms ? "READY" : "LEGACY") :
        hasPlatforms && catalogOnly ? "SEED" : "UNSAFE";

    internal static bool Confirmed(string state, string? reply) =>
        (state is "CREATE" or "SCHEMA" or "SEED") && reply == "CONFIRM " + state;

    private static async Task<string> InspectAsync(LocalDevSetupRepository db, DevSeedRepository seed)
    {
        if (await db.IsEmptyAsync()) return "SCHEMA";
        bool seeded = await seed.AlreadySeededAsync();
        bool platforms = await db.HasProjectPlatformsAsync();
        return Decide(seeded, platforms, !seeded && platforms && await db.OnlyCatalogAsync());
    }

    public static async Task<int> RunAsync()
    {
        string stage = "FILES";
        try
        {
            var directory = Path.GetFullPath(Path.Combine("..", "..", "database"));
            var scripts = Scripts.Select(name => File.ReadAllText(Path.Combine(directory, name))).ToArray();
            stage = "CONNECT";
            var target = ReadTarget();
            await using var db = new LocalDevSetupRepository(target);
            var seed = new DevSeedRepository(new NpgsqlConnectionFactory(target.ConnectionString));
            bool exists = await db.OpenAsync();
            stage = "UNSAFE";
            string state = exists ? await InspectAsync(db, seed) : "CREATE";
            if (state == "UNSAFE") throw new InvalidOperationException();
            Console.WriteLine(state);
            bool initialize = state is "CREATE" or "SCHEMA" or "SEED";
            if (initialize && !Confirmed(state, Console.ReadLine())) return 1;

            stage = "PASSWORD";
            string password = ReadValue();
            if (PasswordPolicy.Validate(password) is not null) throw new InvalidOperationException();
            if (initialize)
            {
                if (!exists)
                {
                    stage = "CREATE";
                    await db.CreateAsync();
                }
                stage = "UNSAFE";
                if (await InspectAsync(db, seed) != (exists ? state : "SCHEMA"))
                    throw new InvalidOperationException();
                if (state != "SEED")
                {
                    for (int i = 0; i < scripts.Length; i++)
                    {
                        stage = Scripts[i];
                        await db.ApplyAsync(scripts[i]);
                    }
                    stage = "UNSAFE";
                    if (await InspectAsync(db, seed) != "SEED") throw new InvalidOperationException();
                }
                stage = "SEED";
                if (!await new DevSeedService(seed).SeedAsync(() => password, DateTime.UtcNow.Date))
                    throw new InvalidOperationException();
            }

            stage = "PASSWORD";
            var emails = DemoProject.Members.Select(member => member.Email).ToArray();
            var hashes = await db.GetHashesAsync(emails);
            if (hashes.Length != emails.Length || !hashes.All(hash => AuthRules.VerifyPassword(password, hash)))
                throw new InvalidOperationException();
            Console.WriteLine("OK");
            return 0;
        }
        catch (Exception)
        {
            // Only emit fixed stage names. Provider errors can contain credentials or SQL values.
            Console.WriteLine("ERROR " + stage);
            return 1;
        }
    }
}
#endif
