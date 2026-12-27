using CreatorFlow.Api.Authentication;
using CreatorFlow.Api.Models.Auth;
using CreatorFlow.Api.Repositories.Projects;
using CreatorFlow.Api.Services.Projects;
using CreatorFlow.Contracts.Projects;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.Api.Tests.Projects;

[TestClass]
[TestCategory("ProjectSettingsUnit")]
public sealed class ProjectSettingsServiceTests
{
    [TestMethod]
    public async Task AnonymousAndNonMember_AreRejected()
    {
        var repo = new FakeRepo { Role = "OWNER" };
        Assert.AreEqual(401, (await Create(null, repo).GetPlatformsAsync(1, default)).Status);
        Assert.AreEqual(404, (await Create(7, new FakeRepo { Role = null }).GetTagsAsync(1, default)).Status);
    }

    [TestMethod]
    public async Task Creator_CanReadButCannotWrite()
    {
        var repo = new FakeRepo { Role = "CREATOR" };
        var service = Create(7, repo);
        Assert.AreEqual(200, (await service.GetPlatformsAsync(1, default)).Status);
        Assert.AreEqual(200, (await service.GetTagsAsync(1, default)).Status);
        Assert.AreEqual(403, (await service.UpdatePlatformsAsync(1, new UpdateProjectPlatformsRequest([1]), default)).Status);
        Assert.AreEqual(403, (await service.CreateTagAsync(1, new CreateProjectTagRequest("New"), default)).Status);
        Assert.AreEqual(403, (await service.RenameTagAsync(1, 10, new RenameProjectTagRequest("New"), default)).Status);
        Assert.AreEqual(403, (await service.DeleteTagAsync(1, 10, default)).Status);
    }

    [TestMethod]
    public async Task Manager_UpdatesPlatformsWithValidation()
    {
        var repo = new FakeRepo { Role = "MANAGER" };
        var service = Create(7, repo);
        Assert.AreEqual(400, (await service.UpdatePlatformsAsync(1, null, default)).Status);
        Assert.AreEqual(400, (await service.UpdatePlatformsAsync(1, new UpdateProjectPlatformsRequest([999]), default)).Status);

        var result = await service.UpdatePlatformsAsync(1, new UpdateProjectPlatformsRequest([2, 2]), default);
        Assert.AreEqual(200, result.Status);
        CollectionAssert.AreEqual(new long[] { 2 }, repo.SelectedPlatforms);
        Assert.IsFalse(result.Value!.Platforms.Single(p => p.PlatformId == 1).Enabled);
        Assert.IsTrue(result.Value.Platforms.Single(p => p.PlatformId == 2).Enabled);
    }

    [TestMethod]
    public async Task TagCrud_ValidatesNameAndDuplicates()
    {
        var repo = new FakeRepo { Role = "OWNER" };
        var service = Create(7, repo);
        Assert.AreEqual(400, (await service.CreateTagAsync(1, new CreateProjectTagRequest(" "), default)).Status);
        Assert.AreEqual(400, (await service.CreateTagAsync(1, new CreateProjectTagRequest(new string('a', 81)), default)).Status);

        var created = await service.CreateTagAsync(1, new CreateProjectTagRequest(" Marketing "), default);
        Assert.AreEqual(200, created.Status);
        Assert.AreEqual("Marketing", created.Value!.Name);
        Assert.AreEqual(409, (await service.CreateTagAsync(1, new CreateProjectTagRequest("marketing"), default)).Status);

        var renamed = await service.RenameTagAsync(1, created.Value.TagId, new RenameProjectTagRequest("Short-form"), default);
        Assert.AreEqual("Short-form", renamed.Value!.Name);
        Assert.AreEqual(404, (await service.RenameTagAsync(1, 999, new RenameProjectTagRequest("Other"), default)).Status);
        Assert.AreEqual(404, (await service.DeleteTagAsync(1, 999, default)).Status);
        Assert.AreEqual(200, (await service.DeleteTagAsync(1, created.Value.TagId, default)).Status);
    }

    private static ProjectSettingsService Create(long? userId, FakeRepo repo)
    {
        var current = new CurrentAuthenticatedUser();
        if (userId is { } id)
            current.User = new User { UserId = id, Email = "owner@example.test", DisplayName = "Owner", PasswordHash = "x" };
        return new ProjectSettingsService(repo, current);
    }

    private sealed class FakeRepo : IProjectSettingsRepository
    {
        public string? Role { get; set; }
        public long[] SelectedPlatforms { get; private set; } = [];
        private readonly Dictionary<long, ProjectTagRecord> tags = [];

        public Task<string?> GetRoleAsync(long projectId, long userId, CancellationToken token) => Task.FromResult(Role);

        public Task<IReadOnlyList<ProjectPlatformRecord>> ListPlatformsAsync(long projectId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<ProjectPlatformRecord>>([
                new(1, "TIKTOK", "TikTok", SelectedPlatforms.Contains(1)),
                new(2, "YOUTUBE", "YouTube", SelectedPlatforms.Contains(2))
            ]);

        public Task<IReadOnlyList<long>> GetActivePlatformIdsAsync(long projectId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<long>>(SelectedPlatforms);

        public Task ReplacePlatformsAsync(long projectId, IReadOnlyList<long> platformIds, CancellationToken token)
        {
            SelectedPlatforms = platformIds.ToArray();
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ProjectTagRecord>> ListTagsAsync(long projectId, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<ProjectTagRecord>>(tags.Values.ToArray());

        public Task<ProjectTagRecord?> FindTagAsync(long projectId, long tagId, CancellationToken token) =>
            Task.FromResult(tags.GetValueOrDefault(tagId));

        public Task<ProjectTagRecord?> FindTagByNameAsync(long projectId, string name, CancellationToken token) =>
            Task.FromResult(tags.Values.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)));

        public Task<ProjectTagRecord> CreateTagAsync(long projectId, string name, CancellationToken token)
        {
            var record = new ProjectTagRecord(tags.Count == 0 ? 10 : tags.Keys.Max() + 1, name);
            tags[record.TagId] = record;
            return Task.FromResult(record);
        }

        public Task<ProjectTagRecord> RenameTagAsync(long tagId, string name, CancellationToken token)
        {
            var record = new ProjectTagRecord(tagId, name);
            tags[tagId] = record;
            return Task.FromResult(record);
        }

        public Task DeleteTagAsync(long tagId, CancellationToken token)
        {
            tags.Remove(tagId);
            return Task.CompletedTask;
        }
    }
}