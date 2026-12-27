using CreatorFlow.Controls;
using CreatorFlow.Demo;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.IntegrationTests.Shared;

[TestClass]
public sealed class OfflineDemoTests
{
    [TestMethod]
    public void DemoCoversBothScrollableGroupsAndPublishingWithOrWithoutSchedule()
    {
        var today = new DateTime(2026, 12, 31);
        var cards = DemoProject.Contents(today).Select(item => new ContentBoardCard
        {
            ContentId = item.Key, Status = Enum.Parse<ContentStatus>(item.Status),
            Priority = Enum.Parse<Priority>(item.Priority), Deadline = item.Deadline,
            PlannedPublishAt = item.Planned, Title = item.Title
        }).ToList();
        var unscheduled = CalendarDateLogic.Unscheduled(cards);
        var soon = CalendarDateLogic.DueSoon(cards, today);
        Assert.IsTrue(unscheduled.Count > 3 && soon.Count > 3);
        Assert.IsTrue(unscheduled.Intersect(soon).Any());
        Assert.IsTrue(unscheduled.All(c => c.Status != ContentStatus.Published && c.PlannedPublishAt is null));
        Assert.IsTrue(soon.SequenceEqual(soon.OrderBy(c => c.Deadline).ThenBy(c => c.ContentId)));
        CollectionAssert.AreEqual(new[] { today, today.AddDays(1), today.AddDays(2) },
            soon.Select(c => c.Deadline!.Value).Distinct().ToArray());
        Assert.IsTrue(cards.Any(c => c.Status == ContentStatus.Ready && c.PlannedPublishAt is not null));
        Assert.IsTrue(unscheduled.Any(c => c.Status == ContentStatus.Ready && c.Deadline > today));
        Assert.IsTrue(cards.Any(c => c.Status == ContentStatus.Published && c.PlannedPublishAt is null));
        Assert.IsTrue(cards.Any(c => c.Status == ContentStatus.Published && c.PlannedPublishAt is not null));
        Assert.IsTrue(DemoProject.Ideas().All(i => Enum.TryParse<IdeaStatus>(i.Status, out _)));
    }
}
