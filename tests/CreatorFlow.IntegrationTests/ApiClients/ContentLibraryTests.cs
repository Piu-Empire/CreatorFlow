using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Contracts.Board;
using CreatorFlow.Forms.Board;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Globalization;
using System.Windows.Forms;

namespace CreatorFlow.IntegrationTests.ApiClients;

[TestClass]
[DoNotParallelize]
[TestCategory("ContentLibrary")]
public sealed class ContentLibraryTests
{
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_PagesAfterFiltering_AndResetsOnSearch(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha") { Size = new System.Drawing.Size(1200, 800) };
            library.SetContents(Enumerable.Range(1, 21).Select(id => new ContentBoardCard
                { ContentId = id, Code = $"CNT-{id:000}", Title = $"Video {id}" }));
            long[] Ids() => Descendants(library).OfType<ContentLibraryRowControl>().Select(r => r.Content.ContentId).ToArray();
            var next = Descendants(library).OfType<Button>().Single(b => b.Name == "nextPage");
            var first = Ids();
            Assert.AreEqual(10, first.Length);
            next.PerformClick();
            var second = Ids();
            Assert.AreEqual(10, second.Length);
            next.PerformClick();
            var last = Ids();
            Assert.AreEqual(1, last.Length);
            Assert.AreEqual(21, first.Concat(second).Concat(last).Distinct().Count());
            Assert.IsFalse(next.Enabled);
            Descendants(library).OfType<TextBox>().Single(c => c.Name == "search").Text = $"CNT-{first[0]:000}";
            Assert.AreEqual(first[0], Ids().Single());
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_ShowsArchivedStatusPlatformAndAssignee_AndRaisesDetailRequest(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            var card = new ContentBoardCard
            {
                ContentId = 901,
                ProjectId = 81,
                Code = "CNT-901",
                Title = "Archived video",
                Status = ContentStatus.Archived,
                Platforms = ["TikTok", "YouTube"],
                Assignees = [new CardAssignee(7, "Creator One", AssignmentStatus.InProgress, 45, null)],
            };

            library.SetContents([card]);
            ContentLibraryRowControl row = Descendants(library).OfType<ContentLibraryRowControl>().Single();
            var labels = Descendants(row).OfType<Label>().Select(label => label.Text).ToArray();
            CollectionAssert.Contains(labels, "CNT-901");
            CollectionAssert.Contains(labels, "Archived video");
            CollectionAssert.Contains(labels, string.Join(" · ", card.Platforms));
            CollectionAssert.Contains(labels, "Creator One");
            Assert.AreEqual(ContentStatus.Archived, row.Content.Status);
            Assert.IsTrue(Descendants(row).OfType<Label>().Any(label => !string.IsNullOrWhiteSpace(label.AccessibleName) && label.AccessibleName != label.Text));

            long? requestedId = null;
            library.OpenContentRequested += id => requestedId = id;
            row.OpenButton.PerformClick();
            Assert.AreEqual(901L, requestedId);
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_SearchAndStatusFilter_ShowOnlyMatchingContent(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard { ContentId = 901, Code = "CNT-901", Title = "Archived video", Status = ContentStatus.Archived, Platforms = ["TikTok"] },
                new ContentBoardCard { ContentId = 900, Code = "CNT-900", Title = "New script", Status = ContentStatus.Script, Platforms = ["YouTube"] },
            ]);
            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");
            TextBox search = Descendants(library).OfType<TextBox>().Single(control => control.Name == "search");
            ComboBox status = Descendants(library).OfType<ComboBox>().Single(control => control.Name == "statusFilter");

            search.Text = "CNT-901";
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual("CNT-901", ((ContentLibraryRowControl)rows.Controls[0]).Content.Code);

            search.Clear();
            status.SelectedItem = FindItem(status, culture == "vi-VN" ? "Đã lưu trữ" : "Archived");
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual(ContentStatus.Archived, ((ContentLibraryRowControl)rows.Controls[0]).Content.Status);

            status.SelectedIndex = 0;
            ComboBox platform = Descendants(library).OfType<ComboBox>().Single(control => control.Name == "platformFilter");
            platform.SelectedItem = FindItem(platform, "TikTok");
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual("CNT-901", ((ContentLibraryRowControl)rows.Controls[0]).Content.Code);
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_SearchIsCaseInsensitive_AndNoMatchShowsEmptyState(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard { ContentId = 901, Code = "CNT-901", Title = "Weekly Video", Status = ContentStatus.Ready },
                new ContentBoardCard { ContentId = 902, Code = "CNT-902", Title = "Other draft", Status = ContentStatus.Script },
            ]);
            TextBox search = Descendants(library).OfType<TextBox>().Single(control => control.Name == "search");
            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");
            Label state = Descendants(library).OfType<Label>().Single(control => control.Name == "stateLabel");

            search.Text = "wEEKly vIDEO";
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual(901L, ((ContentLibraryRowControl)rows.Controls[0]).Content.ContentId);

            search.Text = "does-not-exist";
            Assert.AreEqual(0, rows.Controls.Count);
            Assert.IsTrue(state.Visible);
            Assert.AreEqual(culture == "vi-VN" ? "Không tìm thấy nội dung phù hợp." : "No matching content.", state.Text);
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_NoDeadlineFilter_ShowsOnlyContentWithoutDeadline(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard { ContentId = 901, Code = "CNT-901", Title = "Dated", Deadline = new DateTime(2026, 11, 10) },
                new ContentBoardCard { ContentId = 902, Code = "CNT-902", Title = "Unplanned", Deadline = null },
            ]);
            ComboBox deadline = Combo(library, "deadlineModeFilter");
            deadline.SelectedItem = FindItem(deadline, culture == "vi-VN" ? "Chưa có" : "None");

            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual(902L, ((ContentLibraryRowControl)rows.Controls[0]).Content.ContentId);
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_CombinesFiltersAndSortsDescending(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard { ContentId = 901, Code = "CNT-901", Title = "Bravo", Deadline = new DateTime(2026, 11, 10) },
                new ContentBoardCard { ContentId = 902, Code = "CNT-902", Title = "Alpha", Deadline = new DateTime(2026, 11, 11) },
                new ContentBoardCard { ContentId = 903, Code = "CNT-903", Title = "Charlie", Deadline = null },
            ]);
            TextBox search = Descendants(library).OfType<TextBox>().Single(control => control.Name == "search");
            ComboBox deadline = Combo(library, "deadlineModeFilter");
            ComboBox sort = Combo(library, "sortFilter");
            Button direction = Descendants(library).OfType<Button>().Single(button => button.Name == "sortDirection");

            search.Text = "a";
            deadline.SelectedItem = FindItem(deadline, culture == "vi-VN" ? "Có hạn hoàn thành" : "Has due date");
            sort.SelectedItem = FindItem(sort, culture == "vi-VN" ? "Tiêu đề" : "Title");
            direction.PerformClick();

            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");
            CollectionAssert.AreEqual(new long[] { 901, 902 }, rows.Controls.Cast<ContentLibraryRowControl>()
                .Select(row => row.Content.ContentId).ToArray());
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_CombinesLiveProjectFiltersAndDeadlineRange(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard
                {
                    ContentId = 901, Code = "CNT-901", Title = "Weekly education video", Status = ContentStatus.Ready,
                    Priority = Priority.High, Platforms = ["YouTube"], Tags = ["education"], Deadline = new DateTime(2026, 11, 10),
                    Assignees = [new CardAssignee(7, "Creator One", AssignmentStatus.InProgress, 45, null)],
                },
                new ContentBoardCard
                {
                    ContentId = 902, Code = "CNT-902", Title = "Weekly education draft", Status = ContentStatus.Ready,
                    Priority = Priority.High, Platforms = ["YouTube"], Tags = ["education"], Deadline = new DateTime(2026, 11, 10),
                    Assignees = [new CardAssignee(8, "Creator Two", AssignmentStatus.InProgress, 10, null)],
                },
                new ContentBoardCard
                {
                    ContentId = 903, Code = "CNT-903", Title = "Weekly education video", Status = ContentStatus.Script,
                    Priority = Priority.High, Platforms = ["TikTok"], Tags = ["education"], Deadline = new DateTime(2026, 11, 10),
                    Assignees = [new CardAssignee(7, "Creator One", AssignmentStatus.InProgress, 45, null)],
                },
            ]);

            ComboBox status = Combo(library, "statusFilter");
            ComboBox platform = Combo(library, "platformFilter");
            ComboBox creator = Combo(library, "creatorFilter");
            ComboBox priority = Combo(library, "priorityFilter");
            ComboBox deadlineMode = Combo(library, "deadlineModeFilter");
            ComboBox tag = Combo(library, "tagFilter");
            TextBox search = Descendants(library).OfType<TextBox>().Single(control => control.Name == "search");
            DateTimePicker from = Descendants(library).OfType<DateTimePicker>().Single(control => control.Name == "deadlineFromFilter");
            DateTimePicker to = Descendants(library).OfType<DateTimePicker>().Single(control => control.Name == "deadlineToFilter");

            search.Text = "weekly education video";
            status.SelectedItem = FindItem(status, culture == "vi-VN" ? "Sẵn sàng" : "Ready");
            platform.SelectedItem = FindItem(platform, "YouTube");
            creator.SelectedItem = FindItem(creator, "Creator One");
            priority.SelectedItem = FindItem(priority, culture == "vi-VN" ? "Cao" : "High");
            deadlineMode.SelectedItem = FindItem(deadlineMode, culture == "vi-VN" ? "Có hạn hoàn thành" : "Has due date");
            from.Checked = true;
            from.Value = new DateTime(2026, 11, 1);
            to.Checked = true;
            to.Value = new DateTime(2026, 11, 30);
            tag.SelectedItem = FindItem(tag, "education");

            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");
            Assert.AreEqual(1, rows.Controls.Count);
            Assert.AreEqual(901L, ((ContentLibraryRowControl)rows.Controls[0]).Content.ContentId);
            CollectionAssert.Contains(tag.Items.Cast<object>().Select(item => item.ToString()).ToArray(), "education");
        });
    }

    [TestMethod]
    [DataRow("vi-VN", true)]
    [DataRow("en-US", true)]
    [DataRow("vi-VN", false)]
    [DataRow("en-US", false)]
    public void Library_FirstDisplay_ShowsRowsWithoutFilterChange(string culture, bool loadBeforeShow)
    {
        RunSta(culture, () =>
        {
            using var form = new Form
            {
                ClientSize = new System.Drawing.Size(1080, 720),
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new System.Drawing.Point(-10000, -10000)
            };
            var library = new ContentLibraryControl("Project Alpha") { Dock = DockStyle.Fill };
            form.Controls.Add(library);
            if (!loadBeforeShow) form.Show();
            library.SetContents([
                new ContentBoardCard { ContentId = 1, Code = "CNT-001", Title = "Alpha" },
                new ContentBoardCard { ContentId = 2, Code = "CNT-002", Title = "Zulu" }
            ]);
            if (loadBeforeShow) form.Show();

            var rows = Descendants(library).OfType<TableLayoutPanel>().Single(c => c.Name == "rows");
            Assert.IsTrue(rows.Visible);
            Assert.AreEqual(2, rows.Controls.Count);
            Assert.IsTrue(rows.Width >= rows.Parent!.ClientSize.Width);
            foreach (Control row in rows.Controls)
            {
                Assert.IsTrue(row.Visible && row.Width > 0 && row.Height > 0);
                Assert.IsTrue(rows.ClientRectangle.Contains(row.Bounds));
                Assert.IsTrue(row.Bottom + rows.Top <= rows.Parent.ClientSize.Height);
            }
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_FilterToOneRowAndClear_KeepsCellsAndButtonCentered(string culture)
    {
        RunSta(culture, () =>
        {
            using var form = new Form
            {
                ClientSize = new System.Drawing.Size(1080, 640),
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new System.Drawing.Point(-10000, -10000)
            };
            var library = new ContentLibraryControl("Project Alpha") { Dock = DockStyle.Fill };
            form.Controls.Add(library);
            library.SetContents([
                new ContentBoardCard { ContentId = 1, Title = "Alpha", Status = ContentStatus.Script },
                new ContentBoardCard { ContentId = 2, Title = "Zulu", Status = ContentStatus.Ready }
            ]);
            form.Show();

            void AssertLayout(int count)
            {
                var rows = Descendants(library).OfType<ContentLibraryRowControl>().ToArray();
                Assert.AreEqual(count, rows.Length);
                foreach (var row in rows)
                {
                    Assert.IsTrue(row.OpenButton.Visible);
                    foreach (Control cell in row.Controls.Cast<Control>().Where(c => c.Visible))
                    {
                        Assert.IsTrue(cell.Height > 0 && cell.Top >= 0 && cell.Bottom <= row.ClientSize.Height, cell.Name);
                        Assert.IsTrue(Math.Abs(cell.Top + cell.Bottom - row.ClientSize.Height) <= 1, cell.Name);
                    }
                }
            }

            AssertLayout(2);
            ComboBox status = Combo(library, "statusFilter");
            status.SelectedItem = FindItem(status, culture == "vi-VN" ? "Kịch bản" : "Ready");
            AssertLayout(1);
            form.Width -= 160;
            AssertLayout(1);
            status.SelectedIndex = 0;
            AssertLayout(2);
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_ActionHeader_IsCenteredAboveDetailsButton(string culture)
    {
        RunSta(culture, () =>
        {
            using var form = new Form
            {
                ClientSize = new System.Drawing.Size(1280, 720),
                ShowInTaskbar = false,
                StartPosition = FormStartPosition.Manual,
                Location = new System.Drawing.Point(-10000, -10000)
            };
            var library = new ContentLibraryControl("Project Alpha") { Dock = DockStyle.Fill };
            form.Controls.Add(library);
            library.SetContents([new ContentBoardCard { ContentId = 1, Title = "Alpha" }]);
            form.Show();

            Control header = Descendants(library).Single(c => c.Name == "tableHeaderBar");
            Button button = Descendants(library).OfType<ContentLibraryRowControl>().Single().OpenButton;
            int left = header.PointToClient(button.PointToScreen(System.Drawing.Point.Empty)).X;
            Assert.IsTrue(left >= 0 && left + button.Width <= header.Width);

            // The header paints its own text. Measure the glyphs, not the hidden label.
            using var bitmap = new System.Drawing.Bitmap(header.Width, header.Height);
            header.DrawToBitmap(bitmap, header.ClientRectangle);
            var ink = Enumerable.Range(left, button.Width)
                .Where(x => Enumerable.Range(header.Height / 4, header.Height / 2)
                    .Any(y => bitmap.GetPixel(x, y).GetBrightness() < 0.65f))
                .ToArray();
            Assert.IsTrue(ink.Length > 0, "Missing action header");
            double offset = (ink.First() + ink.Last() + 1 - button.Width) / 2.0 - left;
            Assert.IsTrue(Math.Abs(offset) <= 3, $"Action header offset: {offset}px");
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_SortOptions_DisplayAllLabelsInSelectedLanguage(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            ComboBox sort = Combo(library, "sortFilter");
            string[] expected = culture == "vi-VN"
                ? ["Mới thêm", "Tiêu đề", "Nền tảng", "Trạng thái", "Người sáng tạo", "Ưu tiên", "Hạn hoàn thành", "Thẻ"]
                : ["Recently added", "Title", "Platforms", "Status", "Creator", "Priority", "Due date", "Tag"];

            CollectionAssert.AreEqual(expected, sort.Items.Cast<object>().Select(item => sort.GetItemText(item)).ToArray());
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_SortsByTitleInBothDirections(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            library.SetContents(
            [
                new ContentBoardCard { ContentId = 3, Code = "CNT-003", Title = "Charlie" },
                new ContentBoardCard { ContentId = 1, Code = "CNT-001", Title = "Alpha" },
                new ContentBoardCard { ContentId = 2, Code = "CNT-002", Title = "Bravo" },
            ]);
            ComboBox sort = Combo(library, "sortFilter");
            sort.SelectedItem = FindItem(sort, culture == "vi-VN" ? "Tiêu đề" : "Title");
            TableLayoutPanel rows = Descendants(library).OfType<TableLayoutPanel>().Single(control => control.Name == "rows");

            CollectionAssert.AreEqual(new[] { "Alpha", "Bravo", "Charlie" }, rows.Controls.Cast<ContentLibraryRowControl>().Select(row => row.Content.Title).ToArray());
            Descendants(library).OfType<Button>().Single(button => button.Name == "sortDirection").PerformClick();
            CollectionAssert.AreEqual(new[] { "Charlie", "Bravo", "Alpha" }, rows.Controls.Cast<ContentLibraryRowControl>().Select(row => row.Content.Title).ToArray());
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Library_LoadingAndFailureStatesAreVisibleAndDoNotShowFalseEmptyResult(string culture)
    {
        RunSta(culture, () =>
        {
            using var library = new ContentLibraryControl("Project Alpha");
            Label state = Descendants(library).OfType<Label>().Single(control => control.Name == "stateLabel");

            library.SetLoading();
            Assert.IsTrue(state.Visible);
            Assert.AreEqual(culture == "vi-VN" ? "Đang tải nội dung của dự án…" : "Loading project content…", state.Text);
            Assert.AreEqual(0, library.TotalContentCount);

            library.SetLoadError("API temporarily unavailable");
            Assert.IsTrue(state.Visible);
            Assert.AreEqual("API temporarily unavailable", state.Text);
            Assert.AreEqual(0, library.TotalContentCount);
        });
    }

    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control descendant in Descendants(child)) yield return descendant;
        }
    }

    private static ComboBox Combo(Control parent, string name) =>
        Descendants(parent).OfType<ComboBox>().Single(control => control.Name == name);

    private static object FindItem(ComboBox combo, string display) =>
        combo.Items.Cast<object>().Single(item => item.ToString() == display);

    private static void RunSta(string culture, Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                action();
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(15)), "Content library UI fixture did not finish.");
        if (failure is not null) throw new AssertFailedException(failure.ToString());
    }
}
