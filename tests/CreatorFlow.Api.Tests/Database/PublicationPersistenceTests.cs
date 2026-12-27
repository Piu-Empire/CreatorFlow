using CreatorFlow.Api.Authentication;
using CreatorFlow.Api.Models.Auth;
using CreatorFlow.Api.Models.Workflow;
using CreatorFlow.Api.Repositories.Notifications;
using CreatorFlow.Api.Repositories.Workflow;
using CreatorFlow.Api.Services.Notifications;
using CreatorFlow.Api.Tests.Notifications;
using CreatorFlow.Api.Tests.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Fixture = CreatorFlow.Api.Tests.Database.ContentReferenceRepositoryIntegrationTests.Fixture;

namespace CreatorFlow.Api.Tests.Database;

[TestClass]
[TestCategory("PublicationDatabase")]
public sealed class PublicationPersistenceTests
{
    private sealed class ReminderClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [TestMethod]
    public async Task DeadlineReminders_UseVietnamMidnightForCutoffOverdueAndDeduplication()
    {
        await using var db = await Fixture.CreateAsync();
        await db.ScalarAsync<long>("""
            UPDATE contents SET status='READY', deadline=@due WHERE content_id=@id RETURNING content_id;
            """, ("due", new DateTime(2026, 12, 29, 0, 0, 0, DateTimeKind.Utc)), ("id", db.ContentId));
        await db.ScalarAsync<long>("""
            INSERT INTO content_assignments(content_id,assignee_id,assigned_by)
            VALUES(@id,@actor,@actor) RETURNING assignment_id;
            """, ("id", db.ContentId), ("actor", db.UserId));

        var clock = new ReminderClock { Now = new DateTimeOffset(2026, 12, 26, 16, 59, 59, TimeSpan.Zero) };
        var current = new CurrentAuthenticatedUser
        {
            User = new User { UserId = db.UserId, Email = "test@example.test", DisplayName = "Test", PasswordHash = "unused" }
        };
        var service = new NotificationService(new NotificationRepository(db.Factory), new MemberRolesFake(),
            new NotificationUserRepository(), new TestEmailSender(), current, clock, NullLogger<NotificationService>.Instance);
        async Task Check(int count)
        {
            var result = await service.GetMineAsync(unreadOnly: false);
            Assert.IsTrue(result.Succeeded);
            Assert.AreEqual(count, result.Value!.Items.Count);
        }

        await Check(0);
        clock.Now = clock.Now.AddSeconds(1);
        await Check(1);
        clock.Now = clock.Now.AddHours(7);
        await Check(1);
        clock.Now = new DateTimeOffset(2026, 12, 29, 16, 59, 59, TimeSpan.Zero);
        await Check(2);
        clock.Now = clock.Now.AddSeconds(1);
        await Check(3);
        await Check(3);
        var keys = await db.ScalarAsync<string>("""
            SELECT string_agg(dedupe_key, ',' ORDER BY notification_id)
            FROM notifications WHERE content_id=@id
            """, ("id", db.ContentId));
        var suffix = $":{db.ContentId}:{db.UserId}:";
        Assert.AreEqual($"DEADLINE_NEAR{suffix}2026-12-27,DEADLINE_NEAR{suffix}2026-12-29,OVERDUE{suffix}2026-12-30", keys);
    }

    [TestMethod]
    public async Task PublishEarly_RecordsDateOnce_AndStopsDeadlineReminders()
    {
        await using var db = await Fixture.CreateAsync();
        var today = DateTime.UtcNow.Date;
        await db.ScalarAsync<long>("""
            UPDATE contents SET status='READY', deadline=@due, planned_publish_at=NULL
            WHERE content_id=@id RETURNING content_id;
            """, ("due", today.AddDays(2)), ("id", db.ContentId));
        await db.ScalarAsync<long>("""
            INSERT INTO content_assignments(content_id,assignee_id,assigned_by)
            VALUES(@id,@actor,@actor) RETURNING assignment_id;
            """, ("id", db.ContentId), ("actor", db.UserId));

        var workflow = new WorkflowRepository(db.Factory);
        var notifications = new NotificationRepository(db.Factory);
        var until = DateOnly.FromDateTime(today.AddDays(2));
        Assert.AreEqual(1, (await notifications.GetDueAssignmentsForUserAsync(db.UserId, until)).Count);
        Task<WorkflowContent?> Publish(long actor) => workflow.ChangeStatusAsync(db.ContentId,
            WorkflowContentStatus.Ready, WorkflowContentStatus.Published, actor, null, publishDate: today);

        try
        {
            await Publish(-1);
            Assert.Fail("Expected the history insert to reject an unknown actor.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation) { }
        var rolledBack = (await workflow.GetContentAsync(db.ContentId))!;
        Assert.AreEqual(WorkflowContentStatus.Ready, rolledBack.Status);
        Assert.IsNull(rolledBack.PlannedPublishAt);

        var attempts = await Task.WhenAll(Publish(db.UserId), Publish(db.UserId));
        Assert.AreEqual(1, attempts.Count(item => item is not null));
        Assert.AreEqual(today, (await workflow.GetContentAsync(db.ContentId))!.PlannedPublishAt);
        Assert.AreEqual(today.AddDays(2), await db.ScalarAsync<DateTime>(
            "SELECT deadline FROM contents WHERE content_id=@id", ("id", db.ContentId)));
        Assert.AreEqual(1L, await db.ScalarAsync<long>(
            "SELECT COUNT(*) FROM content_status_history WHERE content_id=@id AND to_status='PUBLISHED'", ("id", db.ContentId)));
        Assert.AreEqual(0, (await notifications.GetDueAssignmentsForUserAsync(db.UserId, until)).Count);
    }

    [TestMethod]
    public async Task ScheduleChangedDuringConfirmation_DoesNotPublishOrOverwrite()
    {
        await using var db = await Fixture.CreateAsync();
        var scheduled = DateTime.UtcNow.Date.AddDays(5);
        await db.ScalarAsync<long>("""
            UPDATE contents SET status='READY', planned_publish_at=@scheduled
            WHERE content_id=@id RETURNING content_id;
            """, ("scheduled", scheduled), ("id", db.ContentId));
        var workflow = new WorkflowRepository(db.Factory);
        var result = await workflow.ChangeStatusAsync(db.ContentId, WorkflowContentStatus.Ready,
            WorkflowContentStatus.Published, db.UserId, null, publishDate: DateTime.UtcNow.Date);
        Assert.IsNull(result);
        var current = (await workflow.GetContentAsync(db.ContentId))!;
        Assert.AreEqual(WorkflowContentStatus.Ready, current.Status);
        Assert.AreEqual(scheduled, current.PlannedPublishAt);
    }
}
