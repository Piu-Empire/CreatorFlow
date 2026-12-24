using CreatorFlow.Api.Models.Workflow;
using CreatorFlow.Api.Repositories.ContentDetail;
using CreatorFlow.Api.Repositories.Workflow;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;
using Fixture = CreatorFlow.Api.Tests.Database.ContentReferenceRepositoryIntegrationTests.Fixture;

namespace CreatorFlow.Api.Tests.Database;

[TestClass]
[TestCategory("ScriptSnapshotDatabase")]
public sealed class ScriptSnapshotPersistenceTests
{
    [TestMethod]
    [DataRow("Bản gốc A")]
    [DataRow("")]
    public async Task ConcurrentTransitions_CaptureOnce_AndKeepOriginalAfterEditing(string original)
    {
        await using var db = await Fixture.CreateAsync();
        await db.ScalarAsync<long>("""
            UPDATE contents SET status='SCRIPT', script=NULLIF(@script, '')
            WHERE content_id=@id RETURNING content_id;
            """, ("script", original), ("id", db.ContentId));
        var workflow = new WorkflowRepository(db.Factory);
        var details = new ContentDetailRepository(db.Factory);
        Assert.IsNull((await details.GetScriptAsync(db.ContentId))!.OriginalText);

        Task<WorkflowContent?> Move() => workflow.ChangeStatusAsync(db.ContentId,
            WorkflowContentStatus.Script, WorkflowContentStatus.Production, db.UserId, null);
        var attempts = await Task.WhenAll(Move(), Move());
        Assert.AreEqual(1, attempts.Count(item => item is not null));
        var current = (await details.GetScriptAsync(db.ContentId))!;
        Assert.IsTrue(await details.TryUpdateScriptAsync(db.ContentId, current.Script, "B"));
        var edited = (await details.GetScriptAsync(db.ContentId))!;
        Assert.AreEqual(original, edited.OriginalText);
        Assert.IsNotNull(edited.CapturedAt);
        Assert.AreEqual("B", edited.Script);
        Assert.AreEqual(1L, await db.ScalarAsync<long>("""
            SELECT COUNT(*) FROM content_status_history
            WHERE content_id=@id AND script_snapshot IS NOT NULL;
            """, ("id", db.ContentId)));
    }

    [TestMethod]
    public async Task HistoryForeignKeyFailure_RollsBackTransitionAndSnapshot()
    {
        await using var db = await Fixture.CreateAsync();
        await db.ScalarAsync<long>("UPDATE contents SET status='SCRIPT' WHERE content_id=@id RETURNING content_id;",
            ("id", db.ContentId));
        var workflow = new WorkflowRepository(db.Factory);
        try
        {
            await workflow.ChangeStatusAsync(db.ContentId, WorkflowContentStatus.Script,
                WorkflowContentStatus.Production, -1, null);
            Assert.Fail("Expected a foreign key violation for the missing actor.");
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation) { }

        var record = (await new ContentDetailRepository(db.Factory).GetScriptAsync(db.ContentId))!;
        Assert.AreEqual("Script", record.Status);
        Assert.IsNull(record.OriginalText);
    }
}
