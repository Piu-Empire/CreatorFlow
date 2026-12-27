using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CreatorFlow.Contracts.Admin;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Contracts.Metrics;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Controls;
using CreatorFlow.Controls.AiAssistant;
using CreatorFlow.Controls.MyTasks;
using CreatorFlow.Forms.Board;
using CreatorFlow.Forms.IdeaBank;
using CreatorFlow.Forms.Invitations;
using CreatorFlow.Forms.ProjectSettings;
using CreatorFlow.Forms.Projects;
using CreatorFlow.Models;
using CreatorFlow.Services.Backends;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.IntegrationTests.Shared;

[TestClass]
[DoNotParallelize]
public sealed class LocalizedScreenTests
{
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void MemberRemoval_FitsCaptionAndPreservesLastOwnerProtection(string culture) =>
        RunSta(culture, vi =>
        {
            using var dialog = new ProjectMembersDialog(null!, 1, "Demo");
            var add = typeof(ProjectMembersDialog).GetMethod("AddMember", BindingFlags.Instance | BindingFlags.NonPublic)!;
            add.Invoke(dialog, [new ProjectMemberResponse(1, "An", "an@example.com", "OWNER", DateTimeOffset.Now)]);
            add.Invoke(dialog, [new ProjectMemberResponse(2, "Chi", "chi@example.com", "CREATOR", DateTimeOffset.Now)]);
            typeof(ProjectMembersDialog).GetMethod("ApplyMonochromeEditorialLayout",
                BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(dialog, null);
            var removeButtons = Children(dialog).OfType<ProjectActionButton>()
                .Where(b => b.Text == (vi ? "Gỡ" : "Remove")).ToArray();
            Assert.AreEqual(2, removeButtons.Length);
            Assert.AreEqual(1, removeButtons.Count(b => b.Enabled));
            foreach (var button in removeButtons)
            {
                int textWidth = TextRenderer.MeasureText(button.Text, button.Font, Size.Empty,
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
                Assert.IsTrue(button.Width >= textWidth + 12);
                var row = (TableLayoutPanel)button.Parent!;
                Assert.AreEqual(button.Width, (int)row.ColumnStyles[row.GetColumn(button)].Width);
                Assert.IsTrue(row.GetControlFromPosition(3, 0)!.Right <= button.Left);
            }
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void SubscriptionPager_FitsAfterInitialLoadPageChangesAndResize(string culture) =>
        RunSta(culture, vi =>
        {
            using var form = new Form { ClientSize = new Size(1320, 840) };
            var plans = new AdminPlansControl(null!);
            form.Controls.Add(plans);
            Show(form);
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(AdminPlansControl);
            var previous = Children(plans).Single(c => c.Text == (vi ? "Trước" : "Previous"));
            var next = Children(plans).Single(c => c.Text == (vi ? "Tiếp" : "Next"));
            // Trang Admin mới gộp "x-y / tổng · Trang n/N" vào một nhãn tóm tắt nằm bên trái cụm nút phân trang.
            var label = (Label)type.GetField("_summaryLabel", flags)!.GetValue(plans)!;
            void CheckBounds()
            {
                Assert.IsTrue(label.Right <= previous.Left && previous.Right < next.Left, label.Text);
                Assert.IsTrue(label.Parent!.ClientRectangle.Contains(label.Bounds));
                Assert.IsTrue(next.Parent!.ClientRectangle.Contains(next.Bounds));
                Assert.IsTrue(previous.Parent!.ClientRectangle.Contains(previous.Bounds));
            }
            foreach (var (total, page) in new[] { (1, 0), (250000, 1234), (250000, 12499), (0, 0) })
            {
                type.GetField("_totalCount", flags)!.SetValue(plans, total);
                type.GetField("_page", flags)!.SetValue(plans, page);
                type.GetMethod("RenderPager", flags)!.Invoke(plans, null);
                CheckBounds();
                Assert.AreEqual(page > 0, previous.Enabled);
                Assert.AreEqual((page + 1) * 20 < total, next.Enabled);
                foreach (int width in new[] { 760, 1056, 1584, 1320 })
                {
                    form.ClientSize = new Size(width, 840);
                    CheckBounds();
                }
            }
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Profile_ScrollsToLastActionsAtNarrowAndWideSizes(string culture) =>
        RunSta(culture, vi =>
        {
            using var form = new Form();
            using var profile = new ProfileControl(null!);
            form.Controls.Add(profile);
            Show(form);
            foreach (int width in new[] { 1056, 1320, 1584 })
            {
                form.ClientSize = new Size(width, 540);
                profile.PerformLayout();
                Assert.IsTrue(profile.AutoScroll);
                foreach (string caption in vi ? new[] { "Lưu thay đổi", "Đăng xuất" } : new[] { "Save changes", "Sign out" })
                {
                    Control button = Children(profile).Single(c => c.Text == caption);
                    profile.ScrollControlIntoView(button);
                    var bounds = profile.RectangleToClient(button.RectangleToScreen(button.ClientRectangle));
                    Assert.IsTrue(profile.ClientRectangle.Contains(bounds), $"{width} {caption} {bounds}");
                }
            }
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void AdminLists_HeaderAndPagerLeaveGridVisible(string culture) =>
        RunSta(culture, vi =>
        {
            foreach (UserControl page in new UserControl[] { new AdminUserManagementControl(null!),
                         new AdminReportsControl(null!), new AdminPlansControl(null!) })
            {
                using var form = new Form { ClientSize = new Size(1320, 840) };
                form.Controls.Add(page);
                Show(form);
                page.GetType().GetMethod("RenderPager", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(page, null);
                Assert.IsTrue(Children(page).Any(c => c.Text.Contains(vi ? "Trang 1/1" : "Page 1/1")));
                var filter = Children(page).OfType<SegmentedControl>().Single();
                Assert.AreEqual(page is AdminReportsControl ? (vi ? "Chưa xử lý" : "Open") :
                    (vi ? "Đang hoạt động" : "Active"), filter.Items[1]);
                Assert.IsFalse(filter.Items.Any(s => s.Contains('_')));
                // Header mới gồm tiêu đề + mô tả + thanh công cụ, kế tiếp là các thẻ bảng; tất cả đặt tay theo tọa độ.
                foreach (int width in new[] { 1056, 1320, 1584 })
                {
                    form.ClientSize = new Size(width, 840);
                    page.PerformLayout();
                    var labels = page.Controls.OfType<Label>().OrderBy(c => c.Top).ToArray();
                    Assert.IsTrue(labels.Length >= 2, page.GetType().Name);
                    Assert.IsTrue(labels[0].Bottom <= labels[1].Top, page.GetType().Name);
                    var search = page.Controls.Cast<Control>().Single(c => c.GetType().Name == "AdminSearchField");
                    Assert.IsTrue(search.Top >= labels[1].Bottom, page.GetType().Name);
                    var cards = page.Controls.Cast<Control>().Where(c => c.GetType().Name == "AdminCardPanel")
                        .OrderBy(c => c.Top).ToArray();
                    Assert.IsTrue(cards.Length >= 1, page.GetType().Name);
                    foreach (var card in cards)
                    {
                        Assert.IsTrue(card.Top >= search.Bottom && card.Height > 0, page.GetType().Name);
                        Assert.IsTrue(card.Right <= page.ClientSize.Width, page.GetType().Name);
                    }
                    for (int i = 1; i < cards.Length; i++)
                        Assert.IsTrue(cards[i - 1].Bottom <= cards[i].Top, page.GetType().Name);
                }
            }
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void AdminStatistics_TranslatesCodesAndFitsCardText(string culture) =>
        RunSta(culture, vi =>
        {
            using var form = new Form { ClientSize = new Size(1320, 840) };
            var page = new AdminStatisticsControl(null!);
            form.Controls.Add(page);
            Show(form);
            var data = new AdminStatisticsResponse(new(4, 4, 0, 0, 1), new(2, 0),
                [new("SCRIPT", 1)], [], [new("IN_REVIEW", 1)], DateTimeOffset.Now);
            typeof(AdminStatisticsControl).GetMethod("Render", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, [data]);
            // Bảng và thẻ KPI mới tự vẽ bằng GDI+, nên đọc dữ liệu trực tiếp từ các hàng đã nạp.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var tables = ((System.Collections.IEnumerable)typeof(AdminStatisticsControl).GetField("_tables", flags)!.GetValue(page)!)
                .Cast<object>().ToArray();
            string[] values = tables.SelectMany(table =>
                    ((System.Collections.IEnumerable)table.GetType().GetField("_rows", flags)!.GetValue(table)!).Cast<object>())
                .Select(row => ((string[])row.GetType().GetProperty("Cells")!.GetValue(row)!)[0]).ToArray();
            CollectionAssert.Contains(values, vi ? "Kịch bản" : "Script");
            CollectionAssert.Contains(values, vi ? "Đang xem xét" : "Under review");

            var cards = ((System.Collections.IEnumerable)typeof(AdminStatisticsControl).GetField("_statCards", flags)!.GetValue(page)!)
                .Cast<Control>().ToArray();
            // Render chỉ nạp dữ liệu, bố cục thẻ KPI chỉ được tính khi trang đã có dữ liệu.
            typeof(AdminStatisticsControl).GetField("_hasData", flags)!.SetValue(page, true);
            typeof(AdminStatisticsControl).GetMethod("ArrangePage", flags)!.Invoke(page, null);
            var usersCard = cards[0];
            string subtitle = (string)usersCard.GetType().GetProperty("Subtitle")!.GetValue(usersCard)!;
            StringAssert.StartsWith(subtitle, vi ? "Hoạt động 4" : "Active 4");
            Assert.IsTrue(usersCard.Height >= (int)usersCard.GetType().GetMethod("PreferredHeightForWidth")!
                .Invoke(usersCard, [usersCard.Width])!);
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void MembersAndInvitations_UseLocalizedDatesAndRoles(string culture) =>
        RunSta(culture, vi =>
        {
            var date = new DateTime(2026, 12, 24, 10, 30, 0, DateTimeKind.Local);
            using var members = new ProjectMembersDialog(null!, 1, "Demo");
            typeof(ProjectMembersDialog).GetMethod("AddMember", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(members, [new ProjectMemberResponse(1, "An", "an@example.com", "OWNER", date)]);
            Assert.IsTrue(Children(members).Any(c => c.Text == (vi ? "Tham gia 24/12/2026" : "Joined 12/24/2026")));
            var owner = Children(members).OfType<ComboBox>().Single();
            Assert.AreEqual(vi ? "Chủ dự án" : "Owner", owner.SelectedItem!.ToString());
            Assert.IsFalse(owner.Enabled);
            using var invite = new InviteMemberDialog(null!, 1, "Demo");
            var roles = Children(invite).OfType<ComboBox>().Single();
            Assert.AreEqual(vi ? "Người sáng tạo" : "Creator", roles.SelectedItem!.ToString());
            Assert.AreEqual("Creator", roles.SelectedItem.GetType().GetProperty("Code")!.GetValue(roles.SelectedItem));
            var item = (ListViewItem)typeof(MyInvitationsDialog).GetMethod("ToItem", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [new MyInvitationResponse(1, 1, "Demo", "Manager", "Pending", "An", date, date, null)])!;
            Assert.AreEqual(vi ? "Quản lý" : "Manager", item.SubItems[1].Text);
            Assert.AreEqual(vi ? "24/12/2026 10:30" : "12/24/2026 10:30", item.SubItems[4].Text);
            Assert.AreEqual(vi ? "Hết hạn" : "Expires", Children(invite).OfType<ListView>().Single().Columns[3].Text);
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Subscription_StatusKeepsApiCode(string culture) =>
        RunSta(culture, vi =>
        {
            using var dialog = new SubscriptionStatusDialog(new(1, 1, "a@example.com", 2, "PRO", "Pro",
                "EXPIRED", DateTimeOffset.Now, null));
            var status = Children(dialog).OfType<ComboBox>().Single();
            Assert.AreEqual(vi ? "Hết hạn" : "Expired", status.SelectedItem!.ToString());
            Assert.AreEqual("EXPIRED", dialog.Status);
            status.SelectedIndex = 2;
            Assert.AreEqual("CANCELLED", dialog.Status);
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void AssignmentAndProjectDialogs_KeepTextAndButtonsVisible(string culture) =>
        RunSta(culture, vi =>
        {
            using var assign = new AssignContentDialog("CNT-001", "Alpha", [], [], null);
            Show(assign);
            Control title = assign.Controls["lblHeader"]!;
            Control subtitle = assign.Controls["lblSub"]!;
            Control note = assign.Controls["lblCreatorNote"]!;
            Assert.AreEqual("CNT-001 — Alpha", subtitle.Text);
            Assert.IsTrue(title.Bottom <= subtitle.Top && subtitle.Bottom <= assign.Controls["pnlDivider"]!.Top);
            Assert.IsTrue(note.Text.StartsWith(vi ? "Chọn một" : "Select one", StringComparison.Ordinal));
            Assert.IsTrue(note.Bottom <= assign.Controls["pnlCreators"]!.Top);

            using var restore = new RestoreProjectDialog("Demo");
            Show(restore);
            var body = Children(restore).OfType<Label>().Single(l => l.Text.Contains("Demo"));
            Assert.IsTrue(body.GetPreferredSize(new Size(body.Width, 0)).Height <= body.Height);
            Assert.IsTrue(body.Bottom <= body.Parent!.ClientSize.Height);

            using var delete = new DeleteProjectDialog("Demo");
            Show(delete);
            Control confirm = delete.Controls.Find("projectConfirm", true).Single();
            Assert.IsFalse(confirm.Enabled);
            Assert.IsTrue(confirm.Width >= TextRenderer.MeasureText(confirm.Text, confirm.Font).Width);

            using var plan = new PlanEditorDialog(null);
            Show(plan);
            var buttons = plan.Controls.OfType<Button>().OrderBy(b => b.Left).ToArray();
            Assert.AreEqual(2, buttons.Length);
            Assert.IsTrue(buttons[0].Right < buttons[1].Left);
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void ReportStatus_DisplaysTranslatedLabelsAndReturnsApiCodes(string culture) =>
        RunSta(culture, vi =>
        {
            using var dialog = new HandleReportDialog("demo@example.com");
            var choices = Children(dialog).OfType<ComboBox>().Single();
            string[] labels = vi ? ["Đang duyệt", "Đã xử lý", "Đã từ chối"] : ["In review", "Resolved", "Rejected"];
            string[] codes = ["IN_REVIEW", "RESOLVED", "REJECTED"];
            Assert.AreEqual(codes.Length, choices.Items.Count);
            for (int i = 0; i < codes.Length; i++)
            {
                choices.SelectedIndex = i;
                Assert.AreEqual(labels[i], choices.GetItemText(choices.SelectedItem));
                Assert.AreEqual(codes[i], dialog.SelectedStatus);
            }
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void IdeaTasksCalendarAndAssistant_UseSelectedLanguage(string culture) =>
        RunSta(culture, vi =>
        {
            using var idea = new IdeaEditDialog(["Demo"]);
            var status = Children(idea).OfType<ComboBox>().Single(c => c.Name == "cboStatus");
            Assert.AreEqual(vi ? "Nháp" : "Draft", status.GetItemText(status.SelectedItem));
            Assert.IsTrue(Children(idea).OfType<TextBox>().Any(t =>
                t.PlaceholderText.StartsWith(vi ? "VD:" : "e.g.", StringComparison.Ordinal)));

            using var tasks = new MyTasksControl();
            string deadline = vi ? "Hạn nộp" : "Due date";
            Assert.AreEqual(deadline, tasks.Controls.Find("lblDeadlineEdit", true).Single().Text);
            Assert.IsTrue(Children(tasks).OfType<ListView>().Single().Columns.Cast<ColumnHeader>()
                .Any(c => c.Text == deadline));

            using var calendar = new CalendarControl { CardProvider = () => [new ContentBoardCard { Deadline = DateTime.Today }] };
            calendar.RefreshData();
            Assert.IsTrue(Children(calendar).Any(c => c.Text == (vi ? "Bộ lọc" : "Filters")));
            Children(calendar).OfType<SegmentedControl>().Single().SelectedIndex = 2;
            Assert.AreEqual(DateTime.Today.ToString(vi ? "dd/MM/yyyy" : "MM/dd/yyyy"),
                calendar.Controls.Find("lblPage", true).Single().Text);

            using var ai = new AiAssistantControl(null!, () => ["TikTok"], null);
            Assert.IsTrue(Children(ai).Any(c => c.Text.StartsWith(vi ? "Nhập chủ đề" : "Enter a topic", StringComparison.Ordinal)));
            Assert.IsTrue(Children(ai).OfType<TextBox>().Any(t =>
                t.PlaceholderText.StartsWith(vi ? "Nhập các thẻ" : "Separate tags", StringComparison.Ordinal)));
        });

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Reports_WrapSummaryAndPreserveGroupKeys(string culture) =>
        RunSta(culture, vi =>
        {
            var backend = new Metrics();
            using var form = new Form { ClientSize = new Size(940, 720) };
            var reports = new ProjectReportsControl(backend, 1) { Dock = DockStyle.Fill };
            form.Controls.Add(reports);
            Show(form);
            Label summary = Children(reports).OfType<Label>().Single(l => l.Text.Contains("× 100"));
            Assert.IsTrue(summary.Right <= summary.Parent!.ClientSize.Width);
            Assert.IsTrue(summary.Bottom <= summary.Parent.ClientSize.Height);
            var groups = (ComboBox)reports.Controls.Find("dimensionFilter", true).Single();
            string[] labels = vi
                ? ["Theo nội dung", "Theo người sáng tạo", "Theo nền tảng"]
                : ["By content", "By creator", "By platform"];
            string[] keys = ["content", "creator", "platform"];
            for (int i = 0; i < keys.Length; i++)
            {
                Assert.AreEqual(labels[i], groups.GetItemText(groups.Items[i]));
                groups.SelectedIndex = i;
                Assert.AreEqual(keys[i], backend.Group);
            }
        });

    private sealed class Metrics : IMetricBackend
    {
        public string? Group { get; private set; }
        public MetricsSummaryResponse GetMetricsSummary(long projectId, string groupBy)
        {
            Group = groupBy;
            return new(projectId, groupBy, []);
        }
        public ContentMetricsResponse GetContentMetrics(long contentId) => throw new NotSupportedException();
        public PlatformMetricsResponse RecordMetric(long contentId, long platformId, long? views, long? likes,
            long? comments, long? shares) => throw new NotSupportedException();
    }

    private static IEnumerable<Control> Children(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (Control nested in Children(child)) yield return nested;
        }
    }

    private static void Show(Form form)
    {
        form.ShowInTaskbar = false;
        form.StartPosition = FormStartPosition.Manual;
        form.Location = new Point(-10000, -10000);
        form.Show();
    }

    private static void RunSta(string culture, Action<bool> test)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
                test(culture == "vi-VN");
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(30)));
        if (failure != null) throw new AssertFailedException(failure.ToString());
    }
}
