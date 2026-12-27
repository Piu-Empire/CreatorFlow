using CreatorFlow.Forms.Board;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Repositories.InMemory;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using static CreatorFlow.Repositories.InMemory.InMemoryDataStore;

namespace CreatorFlow.Demo;

internal static class OfflineDemo
{
    private const long ProjectId = 1;

    internal static BoardForm CreateBoard()
    {
        var ideas = new InMemoryIdeaRepository();
        LoadDemo(ideas, DateTime.Today);
        CurrentSession.CurrentUserId = DemoProject.Owner;
        CurrentSession.CurrentUserName = UserNames[DemoProject.Owner];
        CurrentSession.CurrentProjectId = ProjectId;
        CurrentSession.CurrentProjectName = DemoProject.Name;
        CurrentSession.CurrentUserRole = Members[(ProjectId, DemoProject.Owner)];

        var content = new InMemoryContentRepository();
        var details = new InMemoryContentDetailsRepository();
        var history = new InMemoryContentStatusHistoryRepository();
        var members = new InMemoryProjectMemberRepository();
        var tasks = new InMemoryMyTaskRepository();
        var platforms = new InMemoryPlatformRepository();
        var uow = new InMemoryUnitOfWork();
        return new BoardForm(
            new WorkflowService(content, history, new InMemoryReviewRepository(), members, uow),
            new InMemoryBoardRepository(), new InMemoryReviewQueueRepository(),
            new InMemoryActivityRepository(), members,
            new ContentService(content, details, history, members, platforms, uow, tasks),
            new MyTaskService(tasks, members, uow),
            new ScriptService(new InMemoryContentScriptRepository(), details, platforms, members, tasks, uow,
                new NotConfiguredAiService()),
            new IdeaService(ideas, members, history, uow));
    }

    // Chỉ khởi tạo trong tiến trình --demo, trước khi tạo Form đầu tiên.
    private static void LoadDemo(InMemoryIdeaRepository ideas, DateTime today)
    {
        UserNames.Clear();
        Members.Clear();
        Contents.Clear();
        Assignments.Clear();
        Reviews.Clear();
        StatusHistory.Clear();
        ContentRelations.Clear();
        NextContentStatusHistoryId = NextReviewId = 1;
        foreach (var user in DemoProject.Members)
        {
            Members[(ProjectId, user.Key)] = Enum.Parse<ProjectRole>(user.Role);
            UserNames[user.Key] = user.Name;
        }

        foreach (var idea in DemoProject.Ideas())
            ideas.Create(ProjectId, new IdeaDraft { Title = idea.Title, Status = Enum.Parse<IdeaStatus>(idea.Status) }, idea.Author);

        foreach (var item in DemoProject.Contents(today))
        {
            var status = Enum.Parse<ContentStatus>(item.Status);
            var assignment = item.Published ? AssignmentStatus.Completed : AssignmentStatus.Assigned;
            int progress = item.Published ? 100 : 0;
            Contents.Add(new InMemoryContentRecord
            {
                Id = item.Key, ProjectId = ProjectId, Title = item.Title, Script = item.Script,
                ContentType = ContentService.DefaultContentType, Status = status,
                Priority = Enum.Parse<Priority>(item.Priority), Deadline = item.Deadline,
                PlannedPublishAt = item.Planned, Platforms = [item.Platform],
                PublishedPlatforms = item.Published ? [item.Platform] : [],
                CreatedByUserId = DemoProject.Creator, AssignedByUserId = DemoProject.Manager,
                AssigneeUserId = DemoProject.Creator, AssignmentStatus = assignment, ProgressPercent = progress
            });
            Assignments.Add(new InMemoryAssignmentRecord
            {
                Id = item.Key, ContentId = item.Key, AssigneeUserId = DemoProject.Creator,
                AssignedByUserId = DemoProject.Manager, Status = assignment, ProgressPercent = progress
            });

            ContentStatus? previous = null;
            for (int i = 0; i < item.History.Length; i++)
            {
                var stage = Enum.Parse<ContentStatus>(item.History[i]);
                StatusHistory.Add(new ContentStatusHistory
                {
                    Id = NextContentStatusHistoryId++, ContentId = item.Key,
                    FromStatus = previous, ToStatus = stage, ChangedAt = today.AddDays(i - 7),
                    ChangedBy = stage == ContentStatus.Ready ? DemoProject.Manager : DemoProject.Creator
                });
                previous = stage;
            }

            if (status == ContentStatus.Review || item.Approved)
                Reviews.Add(new Review
                {
                    Id = NextReviewId++, ContentId = item.Key, ReviewNo = 1,
                    SubmittedByUserId = DemoProject.Creator, SubmittedAt = today.AddDays(-3),
                    ReviewerUserId = item.Approved ? DemoProject.Manager : null,
                    Status = item.Approved ? ReviewStatus.Approved : ReviewStatus.Pending,
                    DecidedAt = item.Approved ? today.AddDays(-2) : null
                });
        }
    }
}
