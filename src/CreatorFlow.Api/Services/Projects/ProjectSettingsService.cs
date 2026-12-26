using CreatorFlow.Api.Authentication;
using CreatorFlow.Api.Repositories.Projects;
using CreatorFlow.Contracts.Projects;
using Npgsql;

namespace CreatorFlow.Api.Services.Projects;

/// <summary>Owner/Manager chỉnh cấu hình Nền tảng và Thẻ của Project; mọi thành viên được đọc.</summary>
public sealed class ProjectSettingsService(IProjectSettingsRepository repository, CurrentAuthenticatedUser current)
{
    private sealed class Rejected(string code, string message, int status, string? field = null) : Exception(message)
    {
        public string Code { get; } = code;
        public int Status { get; } = status;
        public string? Field { get; } = field;
    }

    private long UserId() => current.User is { UserId: > 0 } user ? user.UserId :
        throw new Rejected("unauthorized", "Vui lòng đăng nhập lại.", 401);

    private static string Name(string? value)
    {
        string name = value?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 80)
            throw new Rejected("validation", "Tên thẻ phải từ 1 đến 80 ký tự.", 400, "Name");
        return name;
    }

    private async Task<string> MemberRoleAsync(long projectId, long userId, CancellationToken token)
    {
        if (projectId <= 0) throw new Rejected("validation", "Project không hợp lệ.", 400);
        return await repository.GetRoleAsync(projectId, userId, token) ??
            throw new Rejected("project_not_found", "Project không tồn tại hoặc bạn không có quyền truy cập.", 404);
    }

    private static void CanManage(string role)
    {
        if (role is not ("OWNER" or "MANAGER"))
            throw new Rejected("forbidden", "Chỉ Owner hoặc Manager được thay đổi cấu hình Project.", 403);
    }

    private static async Task<ProjectResult<T>> Execute<T>(Func<Task<T>> action)
    {
        try { return new(await action()); }
        catch (Rejected error) { return new(default, error.Code, error.Message, error.Status, error.Field); }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        { return new(default, "tag_exists", "Thẻ này đã tồn tại trong Project.", 409, "Name"); }
        catch (PostgresException error) when (error.SqlState is PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.UndefinedColumn)
        { return new(default, "schema_not_ready", "Bảng cấu hình nền tảng chưa sẵn sàng. Vui lòng áp dụng migration trước.", 503, null); }
    }

    public Task<ProjectResult<ProjectPlatformsResponse>> GetPlatformsAsync(long projectId, CancellationToken token) =>
        Execute(async () =>
        {
            await MemberRoleAsync(projectId, UserId(), token);
            var items = await repository.ListPlatformsAsync(projectId, token);
            return new ProjectPlatformsResponse(projectId,
                items.Select(p => new ProjectPlatformItem(p.PlatformId, p.Code, p.Name, p.Enabled)).ToArray());
        });

    public Task<ProjectResult<ProjectPlatformsResponse>> UpdatePlatformsAsync(long projectId,
        UpdateProjectPlatformsRequest? request, CancellationToken token) =>
        Execute(async () =>
        {
            CanManage(await MemberRoleAsync(projectId, UserId(), token));
            IReadOnlyList<long>? selected = request?.PlatformIds;
            if (selected is null) throw new Rejected("validation", "Danh sách nền tảng không hợp lệ.", 400, "PlatformIds");
            long[] uniqueIds = selected.Distinct().ToArray();
            var catalog = await repository.ListPlatformsAsync(projectId, token);
            var validIds = catalog.Select(p => p.PlatformId).ToHashSet();
            if (uniqueIds.Any(id => !validIds.Contains(id)))
                throw new Rejected("validation", "Nền tảng được chọn không hợp lệ.", 400, "PlatformIds");
            await repository.ReplacePlatformsAsync(projectId, uniqueIds, token);
            return new ProjectPlatformsResponse(projectId,
                catalog.Select(p => new ProjectPlatformItem(p.PlatformId, p.Code, p.Name, uniqueIds.Contains(p.PlatformId))).ToArray());
        });

    public Task<ProjectResult<ProjectTagsResponse>> GetTagsAsync(long projectId, CancellationToken token) =>
        Execute(async () =>
        {
            await MemberRoleAsync(projectId, UserId(), token);
            var tags = await repository.ListTagsAsync(projectId, token);
            return new ProjectTagsResponse(projectId, tags.Select(t => new ProjectTagItem(t.TagId, t.Name)).ToArray());
        });

    public Task<ProjectResult<ProjectTagItem>> CreateTagAsync(long projectId, CreateProjectTagRequest? request, CancellationToken token) =>
        Execute(async () =>
        {
            CanManage(await MemberRoleAsync(projectId, UserId(), token));
            string name = Name(request?.Name);
            if (await repository.FindTagByNameAsync(projectId, name, token) is not null)
                throw new Rejected("tag_exists", "Thẻ này đã tồn tại trong Project.", 409, "Name");
            var created = await repository.CreateTagAsync(projectId, name, token);
            return new ProjectTagItem(created.TagId, created.Name);
        });

    public Task<ProjectResult<ProjectTagItem>> RenameTagAsync(long projectId, long tagId,
        RenameProjectTagRequest? request, CancellationToken token) =>
        Execute(async () =>
        {
            CanManage(await MemberRoleAsync(projectId, UserId(), token));
            if (tagId <= 0) throw new Rejected("validation", "Thẻ không hợp lệ.", 400);
            if (await repository.FindTagAsync(projectId, tagId, token) is null)
                throw new Rejected("not_found", "Không tìm thấy thẻ trong Project.", 404);
            string name = Name(request?.Name);
            var duplicate = await repository.FindTagByNameAsync(projectId, name, token);
            if (duplicate is not null && duplicate.TagId != tagId)
                throw new Rejected("tag_exists", "Thẻ này đã tồn tại trong Project.", 409, "Name");
            var renamed = await repository.RenameTagAsync(tagId, name, token);
            return new ProjectTagItem(renamed.TagId, renamed.Name);
        });

    public Task<ProjectResult<ProjectMutationResponse>> DeleteTagAsync(long projectId, long tagId, CancellationToken token) =>
        Execute(async () =>
        {
            CanManage(await MemberRoleAsync(projectId, UserId(), token));
            if (tagId <= 0) throw new Rejected("validation", "Thẻ không hợp lệ.", 400);
            if (await repository.FindTagAsync(projectId, tagId, token) is null)
                throw new Rejected("not_found", "Không tìm thấy thẻ trong Project.", 404);
            await repository.DeleteTagAsync(tagId, token);
            return new ProjectMutationResponse(projectId, true);
        });
}
