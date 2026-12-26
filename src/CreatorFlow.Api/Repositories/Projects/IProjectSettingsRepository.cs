namespace CreatorFlow.Api.Repositories.Projects;

public sealed record ProjectPlatformRecord(long PlatformId, string Code, string Name, bool Enabled);
public sealed record ProjectTagRecord(long TagId, string Name);

public interface IProjectSettingsRepository
{
    Task<string?> GetRoleAsync(long projectId, long userId, CancellationToken token);
    Task<IReadOnlyList<ProjectPlatformRecord>> ListPlatformsAsync(long projectId, CancellationToken token);
    Task<IReadOnlyList<long>> GetActivePlatformIdsAsync(long projectId, CancellationToken token);
    Task ReplacePlatformsAsync(long projectId, IReadOnlyList<long> platformIds, CancellationToken token);
    Task<IReadOnlyList<ProjectTagRecord>> ListTagsAsync(long projectId, CancellationToken token);
    Task<ProjectTagRecord?> FindTagAsync(long projectId, long tagId, CancellationToken token);
    Task<ProjectTagRecord?> FindTagByNameAsync(long projectId, string name, CancellationToken token);
    Task<ProjectTagRecord> CreateTagAsync(long projectId, string name, CancellationToken token);
    Task<ProjectTagRecord> RenameTagAsync(long tagId, string name, CancellationToken token);
    Task DeleteTagAsync(long tagId, CancellationToken token);
}
