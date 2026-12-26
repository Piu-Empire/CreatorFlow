namespace CreatorFlow.Contracts.Projects;

public sealed record ProjectPlatformItem(long PlatformId, string Code, string Name, bool Enabled);
public sealed record ProjectPlatformsResponse(long ProjectId, IReadOnlyList<ProjectPlatformItem> Platforms);
public sealed record UpdateProjectPlatformsRequest(IReadOnlyList<long>? PlatformIds);

public sealed record ProjectTagItem(long TagId, string Name);
public sealed record ProjectTagsResponse(long ProjectId, IReadOnlyList<ProjectTagItem> Tags);
public sealed record CreateProjectTagRequest(string? Name);
public sealed record RenameProjectTagRequest(string? Name);
