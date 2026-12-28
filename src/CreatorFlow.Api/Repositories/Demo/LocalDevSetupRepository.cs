#if DEBUG
using CreatorFlow.Api.Services.Demo;
using CreatorFlow.Data;
using Npgsql;

namespace CreatorFlow.Api.Repositories.Demo;

internal sealed class LocalDevSetupRepository(NpgsqlConnectionStringBuilder target) : IAsyncDisposable
{
    private NpgsqlConnection? session;
    private NpgsqlConnection Connection => session ?? throw new InvalidOperationException();

    public async ValueTask DisposeAsync()
    {
        if (session is not null) await session.DisposeAsync();
    }

    public async Task<bool> OpenAsync()
    {
        try
        {
            await ConnectAsync(target);
            return true;
        }
        catch (PostgresException error) when (error.SqlState == "3D000")
        {
            await ConnectAsync(new(target.ConnectionString) { Database = "postgres" });
            return false;
        }
    }

    private async Task ConnectAsync(NpgsqlConnectionStringBuilder settings)
    {
        session = await new NpgsqlConnectionFactory(settings.ConnectionString).OpenConnectionAsync();
        await using var check = new NpgsqlCommand("""
            SELECT current_database() = @name AND inet_server_addr() = inet '127.0.0.1'
                AND inet_server_port() = 5432 AND inet_client_addr() = inet '127.0.0.1'
                AND current_schema() = 'public'
            """, Connection);
        check.Parameters.AddWithValue("name", settings.Database!);
        if (await check.ExecuteScalarAsync() is not true ||
            !await FlagAsync("SELECT pg_try_advisory_lock(hashtext('creatorflow_dev_setup'))"))
            throw new InvalidOperationException();
    }

    private async Task<bool> FlagAsync(string sql)
    {
        await using var command = new NpgsqlCommand(sql, Connection);
        return await command.ExecuteScalarAsync() is true;
    }

    public async Task CreateAsync()
    {
        if (Connection.Database != "postgres") throw new InvalidOperationException();
        await using (var create = new NpgsqlCommand("CREATE DATABASE creatorflow_dev", Connection))
            await create.ExecuteNonQueryAsync();
        await Connection.DisposeAsync();
        await ConnectAsync(target);
    }

    public async Task<bool> IsEmptyAsync() => await FlagAsync("""
        SELECT NOT EXISTS (
            SELECT FROM pg_namespace WHERE nspname !~ '^pg_' AND nspname NOT IN ('public','information_schema')
            UNION ALL SELECT FROM pg_class WHERE relnamespace = 'public'::regnamespace
            UNION ALL SELECT FROM pg_type WHERE typnamespace = 'public'::regnamespace
            UNION ALL SELECT FROM pg_proc WHERE pronamespace = 'public'::regnamespace
        )
        """);

    public async Task ApplyAsync(string sql)
    {
        if (Connection.Database != DevSeedCommand.DatabaseName) throw new InvalidOperationException();
        await using var command = new NpgsqlCommand(sql, Connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<bool> HasProjectPlatformsAsync()
    {
        if (!await FlagAsync("""
            SELECT to_regclass('public.ux_notifications_dedupe_key') IS NOT NULL
                AND EXISTS (SELECT FROM pg_trigger WHERE tgrelid='public.users'::regclass
                            AND tgname='tr_users_auth_token_version' AND tgenabled IN ('O','A'))
                AND NOT EXISTS (
                    SELECT FROM (VALUES ('plans'), ('subscriptions'), ('reports'), ('project_invitations'),
                        ('tags'), ('content_tags'), ('content_attachments'), ('content_relations'),
                        ('content_metrics'), ('ai_requests')) AS required(name)
                    WHERE to_regclass('public.' || name) IS NULL)
            """)) throw new InvalidOperationException();
        if (!await FlagAsync("SELECT to_regclass('public.project_platforms') IS NOT NULL")) return false;
        return await FlagAsync("SELECT NOT EXISTS (SELECT project_id, platform_id FROM project_platforms WHERE FALSE)");
    }

    public async Task<bool> OnlyCatalogAsync()
    {
        // Only constant, reviewed table names can enter the query below.
        string[] tables = [
            "users", "plans", "subscriptions", "reports", "audit_logs", "projects", "project_members",
            "project_invitations", "ideas", "contents", "content_platforms", "tags", "content_tags",
            "content_attachments", "content_relations", "content_assignments", "content_status_history",
            "reviews", "notifications", "content_metrics", "ai_requests", "password_reset_requests",
            "email_verification_requests", "user_avatars", "idea_tags", "project_platforms"
        ];
        await using var check = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM platforms) = 4
                AND (SELECT count(*) FROM pg_class WHERE relnamespace='public'::regnamespace
                     AND relkind IN ('r','p','v','m','f')) = @expected
                AND NOT EXISTS (SELECT FROM pg_namespace WHERE nspname !~ '^pg_'
                                AND nspname NOT IN ('public','information_schema'))
            """, Connection);
        check.Parameters.AddWithValue("expected", tables.Length + 1);
        if (await check.ExecuteScalarAsync() is not true) return false;
        foreach (string table in tables)
            if (await FlagAsync($"SELECT EXISTS(SELECT FROM public.{table})")) return false;
        return true;
    }

    public async Task<string[]> GetHashesAsync(string[] emails)
    {
        await using var command = new NpgsqlCommand("""
            SELECT password_hash FROM users WHERE lower(email) = ANY(@emails)
                AND account_status = 'ACTIVE' AND email_verified_at IS NOT NULL AND NOT is_system_admin
            """, Connection);
        command.Parameters.AddWithValue("emails", emails);
        await using var reader = await command.ExecuteReaderAsync();
        var hashes = new List<string>();
        while (await reader.ReadAsync()) hashes.Add(reader.GetString(0));
        return hashes.ToArray();
    }
}
#endif
