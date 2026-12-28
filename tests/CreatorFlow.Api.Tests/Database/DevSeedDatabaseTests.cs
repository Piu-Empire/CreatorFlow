using CreatorFlow.Api.Repositories.Demo;
using CreatorFlow.Api.Services.Demo;
using CreatorFlow.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace CreatorFlow.Api.Tests.Database;

[TestClass]
[TestCategory("DevSeedDatabase")]
public sealed class DevSeedDatabaseTests
{
    [TestMethod]
    public async Task FreshDevProject_HasExpectedCountsAndVerifiedAccounts()
    {
        string? connectionString = Environment.GetEnvironmentVariable("CREATORFLOW_TEST_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString) ||
            Environment.GetEnvironmentVariable("CREATORFLOW_TEST_DEV_SEED") != "true")
            Assert.Inconclusive("Requires a local, freshly seeded creatorflow_dev and explicit opt-in.");

        var settings = new NpgsqlConnectionStringBuilder(connectionString!) { SearchPath = "public" };
        Assert.IsTrue(DevSeedCommand.IsLocalTarget("Development", settings));
        var factory = new NpgsqlConnectionFactory(settings.ConnectionString);
        Assert.IsTrue(await new DevSeedRepository(factory).AlreadySeededAsync());

        await using var connection = await factory.OpenConnectionAsync();
        await using var command = new NpgsqlCommand("""
            SELECT (SELECT COUNT(*) FROM contents WHERE project_id=p.project_id),
                   (SELECT COUNT(*) FROM ideas WHERE project_id=p.project_id),
                   (SELECT COUNT(DISTINCT status) FROM contents WHERE project_id=p.project_id),
                   (SELECT COUNT(*) FROM project_members m JOIN users u ON u.user_id=m.user_id
                    WHERE m.project_id=p.project_id AND m.is_active AND NOT u.is_system_admin
                      AND u.account_status='ACTIVE' AND u.email_verified_at IS NOT NULL),
                   (SELECT COUNT(*) FROM reviews r JOIN contents c ON c.content_id=r.content_id
                    WHERE c.project_id=p.project_id AND c.status='REVIEW' AND r.status='PENDING'),
                   (SELECT COUNT(*) FROM project_platforms pp JOIN platforms pf USING (platform_id)
                    WHERE pp.project_id=p.project_id AND pf.is_active)
            FROM projects p JOIN audit_logs l ON l.entity_id=p.project_id AND l.entity_type='project'
            WHERE l.action='CREATORFLOW_DEV_SEED_V1'
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.IsTrue(await reader.ReadAsync());
        Assert.AreEqual(35L, reader.GetInt64(0));
        Assert.AreEqual(25L, reader.GetInt64(1));
        Assert.AreEqual(7L, reader.GetInt64(2));
        Assert.AreEqual(3L, reader.GetInt64(3));
        Assert.AreEqual(5L, reader.GetInt64(4));
        Assert.AreEqual(4L, reader.GetInt64(5));
        Assert.IsFalse(await reader.ReadAsync());
    }
}
