using CreatorFlow.Data;
using Npgsql;

namespace CreatorFlow.Api.Repositories.Projects;

public sealed class ProjectSettingsRepository(IDbConnectionFactory factory) : IProjectSettingsRepository
{
    public async Task<string?> GetRoleAsync(long projectId, long userId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT m.role::text
            FROM projects p JOIN project_members m ON m.project_id = p.project_id
            WHERE p.project_id = @project AND p.status = 'ACTIVE'
              AND m.user_id = @user AND m.is_active
            """, connection);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("user", userId);
        return await command.ExecuteScalarAsync(token) as string;
    }

    public async Task<IReadOnlyList<ProjectPlatformRecord>> ListPlatformsAsync(long projectId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT pf.platform_id, pf.code, pf.name,
                   EXISTS (SELECT 1 FROM project_platforms pp
                           WHERE pp.project_id = @project AND pp.platform_id = pf.platform_id)
            FROM platforms pf
            WHERE pf.is_active
            ORDER BY pf.platform_id
            """, connection);
        command.Parameters.AddWithValue("project", projectId);
        await using var reader = await command.ExecuteReaderAsync(token);
        var items = new List<ProjectPlatformRecord>();
        while (await reader.ReadAsync(token))
            items.Add(new ProjectPlatformRecord(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetBoolean(3)));
        return items;
    }

    public async Task<IReadOnlyList<long>> GetActivePlatformIdsAsync(long projectId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT pp.platform_id FROM project_platforms pp
            JOIN platforms pf ON pf.platform_id = pp.platform_id
            WHERE pp.project_id = @project AND pf.is_active
            """, connection);
        command.Parameters.AddWithValue("project", projectId);
        await using var reader = await command.ExecuteReaderAsync(token);
        var ids = new List<long>();
        while (await reader.ReadAsync(token)) ids.Add(reader.GetInt64(0));
        return ids;
    }

    public async Task ReplacePlatformsAsync(long projectId, IReadOnlyList<long> platformIds, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using (var clear = new NpgsqlCommand("DELETE FROM project_platforms WHERE project_id = @project", connection, transaction))
        {
            clear.Parameters.AddWithValue("project", projectId);
            await clear.ExecuteNonQueryAsync(token);
        }
        foreach (long platformId in platformIds)
        {
            await using var insert = new NpgsqlCommand(
                "INSERT INTO project_platforms (project_id, platform_id) VALUES (@project, @platform)", connection, transaction);
            insert.Parameters.AddWithValue("project", projectId);
            insert.Parameters.AddWithValue("platform", platformId);
            await insert.ExecuteNonQueryAsync(token);
        }
        await transaction.CommitAsync(token);
    }

    public async Task<IReadOnlyList<ProjectTagRecord>> ListTagsAsync(long projectId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand(
            "SELECT tag_id, name FROM tags WHERE project_id = @project ORDER BY LOWER(name), tag_id", connection);
        command.Parameters.AddWithValue("project", projectId);
        await using var reader = await command.ExecuteReaderAsync(token);
        var items = new List<ProjectTagRecord>();
        while (await reader.ReadAsync(token))
            items.Add(new ProjectTagRecord(reader.GetInt64(0), reader.GetString(1)));
        return items;
    }

    public async Task<ProjectTagRecord?> FindTagAsync(long projectId, long tagId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand(
            "SELECT tag_id, name FROM tags WHERE project_id = @project AND tag_id = @tag", connection);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("tag", tagId);
        await using var reader = await command.ExecuteReaderAsync(token);
        return await reader.ReadAsync(token) ? new ProjectTagRecord(reader.GetInt64(0), reader.GetString(1)) : null;
    }

    public async Task<ProjectTagRecord?> FindTagByNameAsync(long projectId, string name, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand(
            "SELECT tag_id, name FROM tags WHERE project_id = @project AND LOWER(name) = LOWER(@name)", connection);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("name", name);
        await using var reader = await command.ExecuteReaderAsync(token);
        return await reader.ReadAsync(token) ? new ProjectTagRecord(reader.GetInt64(0), reader.GetString(1)) : null;
    }

    public async Task<ProjectTagRecord> CreateTagAsync(long projectId, string name, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand(
            "INSERT INTO tags (project_id, name) VALUES (@project, @name) RETURNING tag_id, name", connection);
        command.Parameters.AddWithValue("project", projectId);
        command.Parameters.AddWithValue("name", name);
        await using var reader = await command.ExecuteReaderAsync(token);
        await reader.ReadAsync(token);
        return new ProjectTagRecord(reader.GetInt64(0), reader.GetString(1));
    }

    public async Task<ProjectTagRecord> RenameTagAsync(long tagId, string name, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand(
            "UPDATE tags SET name = @name WHERE tag_id = @tag RETURNING tag_id, name", connection);
        command.Parameters.AddWithValue("tag", tagId);
        command.Parameters.AddWithValue("name", name);
        await using var reader = await command.ExecuteReaderAsync(token);
        await reader.ReadAsync(token);
        return new ProjectTagRecord(reader.GetInt64(0), reader.GetString(1));
    }

    public async Task DeleteTagAsync(long tagId, CancellationToken token)
    {
        await using var connection = await factory.OpenConnectionAsync(token);
        await using var command = new NpgsqlCommand("DELETE FROM tags WHERE tag_id = @tag", connection);
        command.Parameters.AddWithValue("tag", tagId);
        await command.ExecuteNonQueryAsync(token);
    }
}
