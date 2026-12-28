using CreatorFlow.Api.Services.Demo;
using CreatorFlow.Data;
using CreatorFlow.Demo;
using Npgsql;

namespace CreatorFlow.Api.Repositories.Demo;

internal interface IDevSeedRepository
{
    Task<bool> AlreadySeededAsync();
    Task<bool> InsertAsync(IReadOnlyDictionary<int, string> hashes, DateTime today);
}

internal sealed class DevSeedRepository(IDbConnectionFactory factory) : IDevSeedRepository
{
    private const string Marker = "CREATORFLOW_DEV_SEED_V1";

    public async Task<bool> AlreadySeededAsync()
    {
        await using var connection = await factory.OpenConnectionAsync();
        return await InspectAsync(connection);
    }

    private static async Task<bool> InspectAsync(NpgsqlConnection connection)
    {
        if (!await Scalar<bool>(connection, """
            SELECT current_database() = @db AND
                (inet_server_addr() <<= inet '127.0.0.0/8' OR inet_server_addr() = inet '::1')
            """, ("db", DevSeedCommand.DatabaseName)))
            throw new DevSeedException("Đích PostgreSQL không phải database dev local.");

        // PostgreSQL kiểm tra tên bảng và cột ngay cả khi không trả dòng dữ liệu.
        await Execute(connection, """
            SELECT u.email_verified_at, u.token_version, p.project_name, m.role, i.note,
                   c.sprint, cp.publication_status, a.progress_percent, r.review_no,
                   h.script_snapshot, n.dedupe_key, t.tag_id, l.entity_id,
                   pr.user_id, ev.user_id, av.user_id
            FROM users u, projects p, project_members m, ideas i, contents c, content_platforms cp,
                 content_assignments a, reviews r, content_status_history h, notifications n,
                 idea_tags t, audit_logs l, password_reset_requests pr,
                 email_verification_requests ev, user_avatars av
            WHERE FALSE
            """);
        foreach (string platform in DemoProject.Platforms)
            if (!await Scalar<bool>(connection, """
                SELECT EXISTS(SELECT 1 FROM platforms WHERE code=@code AND name=@name AND is_active)
                """, ("code", platform.ToUpperInvariant()), ("name", platform)))
                throw new DevSeedException($"Thiếu nền tảng {platform}. Kiểm tra script 08.");

        long markers = await Scalar<long>(connection,
            "SELECT COUNT(*) FROM audit_logs WHERE action=@marker", ("marker", Marker));
        if (markers == 1)
        {
            foreach (var member in DemoProject.Members)
            {
                bool valid = await Scalar<bool>(connection, """
                    SELECT EXISTS (
                        SELECT 1 FROM audit_logs l
                        JOIN projects p ON p.project_id=l.entity_id AND p.owner_id=l.actor_user_id
                        JOIN project_members m ON m.project_id=p.project_id AND m.is_active
                        JOIN users u ON u.user_id=m.user_id
                        WHERE l.action=@marker AND l.entity_type='project'
                          AND lower(u.email)=@email AND m.role::text=@role
                          AND (m.role <> 'OWNER' OR p.owner_id=u.user_id))
                    """, ("marker", Marker), ("email", member.Email), ("role", member.Role.ToUpperInvariant()));
                if (!valid) throw new DevSeedException("Membership demo không còn khớp. Không ghi đè dữ liệu.");
            }
            return true;
        }
        if (markers != 0 || await Scalar<bool>(connection, """
            SELECT EXISTS(SELECT 1 FROM users) OR EXISTS(SELECT 1 FROM projects)
            """))
            throw new DevSeedException("Database đã có tài khoản hoặc Project chưa nhận diện. Không seed chồng dữ liệu.");
        return false;
    }

    public async Task<bool> InsertAsync(IReadOnlyDictionary<int, string> hashes, DateTime today)
    {
        await using var connection = await factory.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await Execute(connection, "SELECT pg_advisory_xact_lock(hashtext(@marker))", ("marker", Marker));
        if (await InspectAsync(connection)) return false;

        var users = new Dictionary<int, long>();
        foreach (var member in DemoProject.Members)
            users[member.Key] = await Scalar<long>(connection, """
                INSERT INTO users(email, display_name, password_hash, email_verified_at, account_status, is_system_admin)
                VALUES (@email, @name, @hash, CURRENT_TIMESTAMP, 'ACTIVE', FALSE) RETURNING user_id
                """, ("email", member.Email), ("name", member.Name), ("hash", hashes[member.Key]));

        long owner = users[DemoProject.Owner];
        long project = await Scalar<long>(connection, """
            INSERT INTO projects(project_name, owner_id) VALUES (@name, @owner) RETURNING project_id
            """, ("name", DemoProject.Name), ("owner", owner));
        // Migration 11 only backfills projects that existed when it ran.
        if (await Scalar<bool>(connection, "SELECT to_regclass('public.project_platforms') IS NOT NULL"))
            await Execute(connection, """
                INSERT INTO project_platforms(project_id, platform_id)
                SELECT @project, platform_id FROM platforms WHERE is_active
                """, ("project", project));
        foreach (var member in DemoProject.Members)
            await Execute(connection, """
                INSERT INTO project_members(project_id, user_id, role) VALUES (@project, @member, @role::project_role)
                """, ("project", project), ("member", users[member.Key]), ("role", member.Role.ToUpperInvariant()));

        foreach (var idea in DemoProject.Ideas())
            await Execute(connection, """
                INSERT INTO ideas(project_id, title, status, created_by) VALUES (@project, @title, @status::idea_status, @author)
                """, ("project", project), ("title", idea.Title), ("status", idea.Status.ToUpperInvariant()), ("author", users[idea.Author]));

        foreach (var item in DemoProject.Contents(today))
            await InsertContentAsync(connection, item, project, users[DemoProject.Creator], users[DemoProject.Manager], today);

        await Execute(connection, """
            INSERT INTO audit_logs(actor_user_id, action, entity_type, entity_id)
            VALUES (@owner, @marker, 'project', @project)
            """, ("owner", owner), ("marker", Marker), ("project", project));
        await transaction.CommitAsync();
        return true;
    }

    private static async Task InsertContentAsync(NpgsqlConnection connection, DemoProject.Item item,
        long project, long creator, long manager, DateTime today)
    {
        long id = await Scalar<long>(connection, """
            INSERT INTO contents(project_id, title, script, content_type, priority, status, deadline,
                                 planned_publish_at, created_by, created_at)
            VALUES (@project, @title, @script, 'Short video', @priority::content_priority, @status::content_status,
                    @due::timestamptz, @planned::timestamptz, @creator, @created) RETURNING content_id
            """, ("project", project), ("title", item.Title), ("script", item.Script),
            ("priority", item.Priority.ToUpperInvariant()), ("status", item.Status.ToUpperInvariant()),
            ("due", item.Deadline), ("planned", item.Planned), ("creator", creator), ("created", today.AddDays(-7)));

        await Execute(connection, """
            INSERT INTO content_platforms(content_id, platform_id, publication_status, planned_publish_at, published_at)
            VALUES (@id, (SELECT platform_id FROM platforms WHERE name=@name AND is_active),
                    @state::publication_status, @planned::timestamptz, @published::timestamptz)
            """, ("id", id), ("name", item.Platform), ("state", item.Published ? "PUBLISHED" : item.Approved ? "READY" : "PLANNED"),
            ("planned", item.Planned), ("published", item.Published ? today.AddDays(-1) : (DateTime?)null));
        await Execute(connection, """
            INSERT INTO content_assignments(content_id, assignee_id, assigned_by, status, progress_percent, assigned_at, completed_at)
            VALUES (@id, @creator, @manager, @status::assignment_status, @progress, @start, @end::timestamptz)
            """, ("id", id), ("creator", creator), ("manager", manager),
            ("status", item.Published ? "COMPLETED" : "ASSIGNED"), ("progress", item.Published ? 100 : 0),
            ("start", today.AddDays(-7)), ("end", item.Published ? today.AddDays(-1) : (DateTime?)null));

        string? previous = null;
        for (int i = 0; i < item.History.Length; i++)
        {
            string stage = item.History[i].ToUpperInvariant();
            await Execute(connection, """
                INSERT INTO content_status_history(content_id, from_status, to_status, changed_by, changed_at, script_snapshot)
                VALUES (@id, @previous::content_status, @stage::content_status, @actor, @at, @snapshot::text)
                """, ("id", id), ("previous", previous), ("stage", stage), ("actor", stage == "READY" ? manager : creator),
                ("at", today.AddDays(i - 7)), ("snapshot", stage == "PRODUCTION" ? item.Script : null));
            previous = stage;
        }
        if (item.Status == "Review" || item.Approved)
            await Execute(connection, """
                INSERT INTO reviews(content_id, review_no, submitted_by, submitted_at, reviewer_id, status, reviewed_at)
                VALUES (@id, 1, @creator, @submitted, @reviewer::bigint, @state::review_status, @reviewed::timestamptz)
                """, ("id", id), ("creator", creator), ("submitted", today.AddDays(-3)),
                ("reviewer", item.Approved ? manager : (long?)null), ("state", item.Approved ? "APPROVED" : "PENDING"),
                ("reviewed", item.Approved ? today.AddDays(-2) : (DateTime?)null));
    }

    private static NpgsqlCommand Command(NpgsqlConnection connection, string sql, (string Name, object? Value)[] args)
    {
        var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    private static async Task<T> Scalar<T>(NpgsqlConnection connection, string sql, params (string, object?)[] args)
    {
        await using var command = Command(connection, sql, args);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    private static async Task Execute(NpgsqlConnection connection, string sql, params (string, object?)[] args)
    {
        await using var command = Command(connection, sql, args);
        await command.ExecuteNonQueryAsync();
    }
}
