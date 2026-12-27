using System.Globalization;
using System.Resources;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Windows.Forms;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Auth;
using CreatorFlow.Contracts.Board;
using CreatorFlow.Contracts.ContentDetail;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Contracts.Users;
using CreatorFlow.Contracts.Tasks;
using CreatorFlow.Contracts.Metrics;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Controls.MyTasks;
using CreatorFlow.Forms.Board;
using CreatorFlow.Forms.Projects;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Repositories.InMemory;
using CreatorFlow.Repositories.Interfaces;
using CreatorFlow.Services;
using CreatorFlow.Services.AI;
using CreatorFlow.Services.Backends;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace CreatorFlow.IntegrationTests.ApiClients;

[TestClass]
[DoNotParallelize]
[TestCategory("ProjectShell")]
public sealed class ProjectShellTests
{
#if DEBUG
    [TestMethod]
    public void LocalDevSession_RejectsMissingCredentialsAndNormalClient()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiClient.CreateLocalDev(null, "AA=="));
        Assert.ThrowsExactly<InvalidOperationException>(() => ApiClient.CreateLocalDev(new string('A', 64), null));
        using var fixture = new UxFixture();
        var auth = new AuthApiFacade(fixture.Api, fixture.Session);
        Assert.ThrowsExactly<InvalidOperationException>(() => { _ = auth.LoginLocalAsync("Owner"); });
    }

    private static string LocalDevPin()
    {
        string? pin = Environment.GetEnvironmentVariable("CREATORFLOW_TEST_LOCAL_PIN");
        if (string.IsNullOrEmpty(pin)) Assert.Inconclusive("Run Start-CreatorFlowDev.ps1 -Verify.");
        return pin;
    }

    private static ApiClient LocalDevClient(string pin)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CreatorFlow", "creatorflow_dev.clixml");
        var encrypted = System.Xml.Linq.XDocument.Load(path).Descendants().Single(n => n.Name.LocalName == "SS").Value;
        byte[] data = System.Security.Cryptography.ProtectedData.Unprotect(Convert.FromHexString(encrypted), null,
            System.Security.Cryptography.DataProtectionScope.CurrentUser);
        try
        {
            string encoded = Convert.ToBase64String(System.Text.Encoding.Convert(System.Text.Encoding.Unicode, System.Text.Encoding.UTF8, data));
            return ApiClient.CreateLocalDev(pin, encoded);
        }
        finally { Array.Clear(data); }
    }

    [TestMethod, TestCategory("ApiLive")]
    public async Task LocalDevSession_AuthenticatesSeedRolesAndRejectsInvalidCredentials()
    {
        string pin = LocalDevPin();
        using var api = LocalDevClient(pin);
        var session = new UserSession();
        var auth = new AuthApiFacade(api, session);
        using var projects = new ProjectApiFacade(api, session);
        foreach (string role in new[] { "Manager", "Creator", "Owner" })
        {
            var login = await auth.LoginLocalAsync(role);
            Assert.IsTrue(login.Succeeded, role);
            Assert.AreEqual(role.ToLowerInvariant() + "@creatorflow.dev", session.CurrentUser!.Email);
            var project = (await projects.ListAsync(default)).Items.Single(p => p.Name == "CreatorFlow Demo Project");
            var access = await projects.AccessAsync(project.ProjectId, default);
            Assert.AreEqual(role.ToUpperInvariant(), access.CurrentUserRole);
            projects.Context.Apply(access);
            auth.Logout();
            Assert.IsFalse(session.IsAuthenticated);
            Assert.IsNull(projects.Context.Current);
        }
        using var wrongPassword = ApiClient.CreateLocalDev(pin, Convert.ToBase64String(Guid.NewGuid().ToByteArray()));
        var denied = await new AuthApiFacade(wrongPassword, session).LoginLocalAsync("Creator");
        Assert.IsFalse(denied.Succeeded);
        Assert.IsFalse(session.IsAuthenticated);
        using var wrongPin = ApiClient.CreateLocalDev(new string('0', 64), "YQ==");
        var rejected = await new AuthApiFacade(wrongPin, session).LoginLocalAsync("Owner");
        Assert.IsFalse(rejected.Succeeded);
        Assert.IsFalse(session.IsAuthenticated);
    }

    [TestMethod, TestCategory("ApiLive")]
    public async Task LocalDevSession_OwnerKeepsCalendarWhenOpeningDetail()
    {
        using var api = LocalDevClient(LocalDevPin());
        var session = new UserSession();
        var auth = new AuthApiFacade(api, session);
        using var projects = new ProjectApiFacade(api, session);
        Assert.IsTrue((await auth.LoginLocalAsync("Owner")).Succeeded, "Owner login failed");
        var project = (await projects.ListAsync(default)).Items.Single(p => p.Name == "CreatorFlow Demo Project");
        var access = await projects.AccessAsync(project.ProjectId, default);
        Assert.AreEqual("OWNER", access.CurrentUserRole);
        RunCalendarSta(async stage =>
        {
            BoardForm? shell = null;
            try
            {
                stage("Create board");
                CurrentSession.CurrentUserId = session.CurrentUser!.UserId;
                CurrentSession.CurrentUserName = session.CurrentUser.DisplayName;
                projects.Context.Apply(access);
                shell = new BoardForm(auth, projects, new ScriptService(api, session, new NotConfiguredAiService()),
                    new ApiMyTaskBackend(api, session), new ApiIdeaBackend(api, session), new ApiBoardBackend(api, session),
                    new ApiContentDetailBackend(api, session), new ApiAssignmentBackend(api, session),
                    new ApiReviewQueueBackend(api, session), new ApiNotificationBackend(api, session),
                    new ApiMetricBackend(api, session), new ProjectInvitationService(api, session), new InvitationInboxService(api, session));
                Field<System.Windows.Forms.Timer>(shell, "_projectTimer").Stop();
                _ = shell.Handle;
                await VerifyCalendarDetailAsync(shell, "CNT-002", stage);
            }
            catch (Exception error)
            {
                stage($"Calendar failed before cleanup: {error}");
                throw;
            }
            finally
            {
                try
                {
                    if (shell != null)
                    {
                        stage("Close board");
                        try { shell.Close(); }
                        finally
                        {
                            if (!shell.IsDisposed)
                            {
                                stage("Dispose board");
                                shell.Dispose();
                            }
                        }
                        Assert.IsTrue(shell.IsDisposed);
                    }
                }
                finally
                {
                    stage("Logout");
                    auth.Logout();
                    CurrentSession.CurrentUserId = 0;
                    CurrentSession.CurrentUserName = string.Empty;
                }
            }
        });
    }
#endif
    [TestMethod]
    [DataRow("vi-VN", 0, 0)]
    [DataRow("en-US", 0, 0)]
    [DataRow("vi-VN", 1, 0)]
    [DataRow("en-US", 1, 0)]
    [DataRow("vi-VN", 0, 1)]
    [DataRow("en-US", 0, 1)]
    [DataRow("vi-VN", 1, 1)]
    [DataRow("en-US", 1, 1)]
    public void Picker_ShowsOnlyGroupsWithProjects_AndOneEmptyHint(string culture, int activeCount, int archivedCount)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); using var picker = new ProjectPickerControl(fixture.Projects);
            var items = new List<ProjectListItem>();
            if (activeCount > 0) items.Add(new(81, "A", "OWNER", "ACTIVE"));
            if (archivedCount > 0) items.Add(new(82, "Archived B", "OWNER", "ARCHIVED"));
            fixture.ListResponse = () => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new ProjectListResponse(items.ToArray())) });
            picker.CreateControl(); Complete(picker.ReloadAsync());
            var activeLabel = Descendants(picker).OfType<Label>().FirstOrDefault(label => label.Text.StartsWith(vi ? "Dự án đang hoạt động" : "Active projects", StringComparison.Ordinal));
            var archivedLabel = Descendants(picker).OfType<Label>().FirstOrDefault(label => label.Text.StartsWith(vi ? "Dự án đã lưu trữ" : "Archived projects", StringComparison.Ordinal));
            Assert.AreEqual(activeCount > 0 || archivedCount > 0, activeLabel is { Visible: true });
            Assert.AreEqual(archivedCount > 0, archivedLabel is { Visible: true });
            Assert.AreEqual(activeCount + archivedCount, Descendants(picker).Count(c => c.Tag is long));
            var emptyPanel = Field<Panel>(picker, "emptyPanel");
            Assert.AreEqual(activeCount == 0 && archivedCount == 0, emptyPanel.Visible);
            CapturePicker(picker, $"picker-active{activeCount}-archived{archivedCount}");
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Picker_FirstLoadPendingAndFailure_HasNoEmptyCards_RetryShowsProjects(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); using var picker = new ProjectPickerControl(fixture.Projects);
            var pending = new TaskCompletionSource<HttpResponseMessage>(); fixture.ListResponse = () => pending.Task;
            picker.CreateControl(); var loading = picker.ReloadAsync();
            Assert.AreEqual(0, Descendants(picker).Count(c => c.Tag is long));
            CapturePicker(picker, "picker-loading");
            pending.SetResult(Error(404)); Complete(loading);
            Assert.AreEqual(0, Descendants(picker).Count(c => c.Tag is long));
            var errorBanner = Field<Label>(picker, "errorBanner");
            StringAssert.Contains(errorBanner.Text, vi ? "Không thể tải danh sách dự án." : "Could not load projects.");
            Assert.IsTrue(errorBanner.Visible);
            CapturePicker(picker, "picker-first-load-error");
            fixture.ListResponse = null; Complete(picker.ReloadAsync());
            Assert.IsTrue(Descendants(picker).OfType<Label>().Any(label => label.Text.StartsWith(vi ? "Dự án đang hoạt động" : "Active projects", StringComparison.Ordinal) && label.Visible));
            Assert.IsTrue(Descendants(picker).OfType<Label>().Any(label => label.Text.StartsWith(vi ? "Dự án đã lưu trữ" : "Archived projects", StringComparison.Ordinal) && label.Visible));
            Assert.IsFalse(errorBanner.Visible);
            CapturePicker(picker, "picker-retry-success");
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Picker_RefreshFailureKeepsPreviousRowsAndCurrent_WithStaleListNotice(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var picker = new ProjectPickerControl(fixture.Projects); picker.CreateControl(); Complete(picker.ReloadAsync());
            var oldRows = Descendants(picker).Where(c => c.Tag is long).ToArray();
            fixture.ListResponse = () => Task.FromResult(Error(503)); Complete(picker.ReloadAsync());
            CollectionAssert.AreEqual(oldRows, Descendants(picker).Where(c => c.Tag is long).ToArray());
            var errorBanner = Field<Label>(picker, "errorBanner");
            StringAssert.Contains(errorBanner.Text, vi ? "Danh sách hiển thị là lần tải trước." : "Showing previous results.");
            Assert.IsTrue(errorBanner.Visible);
            Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId); Assert.IsTrue(fixture.Session.IsAuthenticated);
            CapturePicker(picker, "picker-refresh-error");
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Picker_LateEmptyResponseCannotHideNewerSuccessfulList(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); using var picker = new ProjectPickerControl(fixture.Projects);
            var pending = new TaskCompletionSource<HttpResponseMessage>(); fixture.ListResponse = () => pending.Task;
            picker.CreateControl(); var oldLoading = picker.ReloadAsync();
            fixture.ListResponse = null; Complete(picker.ReloadAsync());
            pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ProjectListResponse([])) });
            Complete(oldLoading);
            Assert.AreEqual(3, Descendants(picker).Count(c => c.Tag is long));
            Assert.IsTrue(Descendants(picker).OfType<Label>().Any(label => label.Text.StartsWith(vi ? "Dự án đang hoạt động" : "Active projects", StringComparison.Ordinal) && label.Visible));
            Assert.IsFalse(Field<Label>(picker, "errorBanner").Visible);
        });
    }
    private static void CapturePicker(ProjectPickerControl picker, string name)
    {
        string? directory = Environment.GetEnvironmentVariable("CREATORFLOW_UI_TEST_EVIDENCE");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        picker.Size = new(960, 600); picker.PerformLayout();
        using var bitmap = new System.Drawing.Bitmap(picker.Width, picker.Height);
        picker.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, picker.Width, picker.Height));
        bitmap.Save(Path.Combine(directory, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
    }
    [TestMethod]
    public void Picker_ArchivedRowsCannotSelectCurrent_AndHasNoShellChrome()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); using var picker = new ProjectPickerControl(fixture.Projects);
            picker.CreateControl(); Complete(picker.ReloadAsync());
            var archived = Descendants(picker).Single(row => row.Tag is long id && id == 82);
            Assert.IsTrue((bool)archived.GetType().GetProperty("IsArchived")!.GetValue(archived)!);
            Assert.IsFalse(Descendants(picker).Any(control => control is SidebarControl or TopHeaderControl));
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Switcher_OnlyActiveRecentProjects_LimitsFive_AndRequestsSelection(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture();
            fixture.ListResponse = () => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ProjectListResponse(
                Enumerable.Range(1, 7).Select(id => new ProjectListItem(id, "Project " + id, "OWNER", "ACTIVE")).Append(new(82, "Archived B", "OWNER", "ARCHIVED")).ToArray())) });
            fixture.Projects.Context.Apply(new(7, "Project 7", "OWNER", "ACTIVE"));
            using var switcher = new ProjectSwitcherControl(fixture.Projects, new long[] { 7, 3, 82 });
            using var host = new ToolStripControlHost(switcher) { AutoSize = false, Size = new(320, 120) };
            switcher.ContentSizeChanged += (_, _) => host.Size = switcher.PopupContentSize;
            Complete(switcher.ReloadAsync()); switcher.PerformLayout();
            var buttons = Descendants(switcher).OfType<Button>().ToArray();
            Assert.AreEqual(7, buttons.Length); StringAssert.Contains(buttons[0].Text, "Project 7"); StringAssert.Contains(buttons[1].Text, "Project 3");
            Assert.IsFalse(buttons.Any(button => button.Text.Contains("Archived")));
            Assert.AreEqual(vi ? "Thêm dự án" : "Add project", buttons[5].Text);
            Assert.AreEqual(vi ? "Quản lý dự án" : "Manage projects", buttons[6].Text);
            Assert.IsTrue(host.Height > 120, "Host must grow to fit all five Projects and both actions");
            Assert.IsTrue(buttons[6].Parent!.Top + buttons[6].Bottom <= switcher.ClientSize.Height - switcher.Padding.Bottom, "Management action must fit in the hosted viewport");
            long? selected = null; switcher.SelectRequested += id => selected = id; buttons[1].PerformClick(); Assert.AreEqual(3L, selected);
        });
    }
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Shell_ProjectDropdownFitsAnchor_DuringLoadingAndAfterResponse(bool fail)
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            var pending = new TaskCompletionSource<HttpResponseMessage>();
            fixture.ListResponse = () => pending.Task;
            fixture.Shell.Show(); Application.DoEvents();
            var opening = InvokeTask(fixture.Shell, "ShowProjectMenuAsync");
            Application.DoEvents();
            var menu = Field<ToolStripDropDown>(fixture.Shell, "_projectMenu");
            var sidebar = Field<SidebarControl>(fixture.Shell, "_sidebarControl");
            void AssertFits()
            {
                Assert.IsTrue(menu.Width <= sidebar.ProjectMenuAnchorWidth, "Popup including its chrome must fit the selector width");
                Assert.AreEqual(sidebar.ProjectMenuScreenLocation.X, menu.Left, "Popup must align with the selector's left edge");
                var switcher = (ProjectSwitcherControl)((ToolStripControlHost)menu.Items[0]).Control;
                Assert.IsFalse(switcher.HorizontalScroll.Visible, "Narrow popup must not need horizontal scrolling");
                foreach (var label in Descendants(switcher).OfType<Label>())
                    Assert.IsTrue(label.Width + label.Margin.Horizontal <= switcher.ClientSize.Width - switcher.Padding.Horizontal, "Loading/error text must wrap within popup content");
            }
            AssertFits();
            pending.SetResult(fail ? Error(503) : new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new ProjectListResponse([new(81, "Project có tên rất dài để kiểm tra menu trong sidebar", "OWNER", "ACTIVE")])) });
            Complete(opening); Application.DoEvents(); AssertFits();
            fixture.Shell.Close();
        });
    }
    [TestMethod]
    [DataRow("vi-VN", "OWNER", true)]
    [DataRow("en-US", "OWNER", true)]
    [DataRow("vi-VN", "MANAGER", false)]
    [DataRow("en-US", "MANAGER", false)]
    [DataRow("vi-VN", "CREATOR", false)]
    [DataRow("en-US", "CREATOR", false)]
    public void Management_DangerZoneOnlyCurrentOwner_ArchivedRowsCannotSwitch(string culture, string role, bool owner)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); fixture.CurrentRole = role;
            fixture.Projects.Context.Apply(new(81, "A", role, "ACTIVE"));
            using var settings = new ProjectSettingsControl(fixture.Projects); Complete(settings.LoadProjectAsync());
            Assert.AreEqual(owner, Field<Button>(settings, "archive").Visible); Assert.AreEqual(owner, Field<Button>(settings, "delete").Visible);
            Assert.IsFalse(Descendants(settings).OfType<TextBox>().Any());
            var archived = Field<TableLayoutPanel>(settings, "archivedRows");
            Assert.IsFalse(Descendants(archived).OfType<ProjectListRowControl>().Single().SelectableProject);
            Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId);
            // Phương án A: cả 6 tab đều hiển thị và bật cho mọi role, không còn tab bị gắn nhãn Chưa khả dụng.
            Assert.AreEqual(0, Descendants(settings).OfType<Label>().Count(label => label.Text == (vi ? "Chưa khả dụng" : "Unavailable")));
            var members = Descendants(settings).OfType<Label>().Single(label => label.Text == (vi ? "Thành viên" : "Members"));
            var invitationsTab = Descendants(settings).OfType<Label>().Single(label => label.Text == (vi ? "Lời mời" : "Invitations"));
            Assert.IsTrue(members.Enabled && invitationsTab.Enabled);
        });
    }
    private static string Resx(string key) => new ResourceManager("CreatorFlow.Resources.Strings",
        typeof(ProjectSettingsControl).Assembly).GetString(key) ?? key;

    private static HttpResponseMessage BusinessError(HttpStatusCode status, string code) =>
        new(status) { Content = JsonContent.Create(new { code, title = "Fixture error" }) };

    private static void ClickLabel(Label tab) => tab.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(tab, [EventArgs.Empty]);

    private static void PumpUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
        for (int i = 0; i < 10; i++) Application.DoEvents();
    }

    private static Control VisiblePanelOf(ProjectSettingsControl settings, string typeName) =>
        Descendants(settings).First(c => c.GetType().Name == typeName && c.Visible);

    private static Label TabLabel(ProjectSettingsControl settings, string key) =>
        Descendants(settings).OfType<Label>().Single(l => l.Text == Resx(key));

    [TestMethod]
    [DataRow("vi-VN", "MANAGER")]
    [DataRow("vi-VN", "CREATOR")]
    [DataRow("en-US", "MANAGER")]
    [DataRow("en-US", "CREATOR")]
    public void SettingsTabs_NonOwner_CanViewAllTabs_WithoutOwnerControlsOrPopup(string culture, string role)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture { CurrentRole = role };
            fixture.Projects.Context.Apply(new(81, "A", role, "ACTIVE"));
            var fakeInvites = new FakeInvitationBackend();
            using var settings = new ProjectSettingsControl(fixture.Projects, true, fakeInvites) { Size = new System.Drawing.Size(1280, 800) };
            settings.CreateControl(); Complete(settings.LoadProjectAsync());

            foreach (string key in new[] { "ManageProjects", "Members", "Invitations", "RolesAndPermissions", "Platforms", "Tags" })
                Assert.IsTrue(TabLabel(settings, key).Enabled, key);

            ClickLabel(TabLabel(settings, "Members"));
            PumpUntil(() => Descendants(VisiblePanelOf(settings, "ProjectMembersPanel")).OfType<Label>().Any(l => l.Text == "Owner One"));
            var membersPanel = VisiblePanelOf(settings, "ProjectMembersPanel");
            Assert.IsTrue(Descendants(membersPanel).OfType<Label>().Any(l => l.Text == "Creator One"));
            Assert.IsFalse(Descendants(membersPanel).OfType<ComboBox>().Any(), "Non-owner must not see role edit ComboBoxes");
            Assert.IsFalse(Descendants(membersPanel).OfType<Button>().Any(b => b.Text == Resx("Remove") || b.Text == Resx("ChangeRole")));

            ClickLabel(TabLabel(settings, "RolesAndPermissions"));
            PumpUntil(() => Descendants(settings).OfType<Button>().Any(b => b.Visible && b.Text == Resx("ViewMembers")));
            Assert.IsFalse(Descendants(settings).OfType<Button>().Any(b => b.Visible && b.Text == Resx("ChangeRole")), "Owner-only ChangeRole must be hidden");
            Descendants(settings).OfType<Button>().Single(b => b.Visible && b.Text == Resx("ViewMembers")).PerformClick();
            PumpUntil(() => membersPanel.Visible);
            Assert.IsTrue(membersPanel.Visible, "View members button switches inline to Members tab");

            ClickLabel(TabLabel(settings, "Invitations"));
            PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsInvitationsOwnerOnlyReason")));
            Assert.AreEqual(0, fakeInvites.GetCalls, "Non-owner must never call Owner-only invitation history");
            Assert.IsFalse(Application.OpenForms.OfType<Form>().Any(f => f.GetType().Name is "ProjectMembersDialog" or "InviteMemberDialog"));
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void SettingsTabs_Owner_ChangeRoleAndViewMembers_NavigateInlineAndCacheAvoidsReload(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
            settings.CreateControl(); Complete(settings.LoadProjectAsync());

            ClickLabel(TabLabel(settings, "Members"));
            PumpUntil(() => Descendants(VisiblePanelOf(settings, "ProjectMembersPanel")).OfType<Label>().Any(l => l.Text == "Owner One"));
            int getsAfterFirst = fixture.MembersGetCount;
            Assert.IsTrue(getsAfterFirst >= 1);

            ClickLabel(TabLabel(settings, "RolesAndPermissions"));
            PumpUntil(() => Descendants(settings).OfType<Button>().Any(b => b.Visible && b.Text == Resx("ChangeRole")));
            var changeRole = Descendants(settings).OfType<Button>().Single(b => b.Visible && b.Text == Resx("ChangeRole"));
            changeRole.PerformClick();
            PumpUntil(() => Descendants(settings).OfType<Panel>().FirstOrDefault(p => p.GetType().Name == "ProjectMembersPanel") is { Visible: true });
            var membersPanel = Descendants(settings).OfType<Panel>().First(p => p.GetType().Name == "ProjectMembersPanel");
            Assert.IsTrue(membersPanel.Visible, "Change role button must switch inline to Members tab");
            Assert.IsTrue(TabLabel(settings, "Members").GetType().GetProperty("Selected")!.GetValue(TabLabel(settings, "Members")) is true);
            Assert.IsTrue(Descendants(membersPanel).OfType<ComboBox>().Any(), "Owner sees role edit controls");
            Assert.IsFalse(Application.OpenForms.OfType<Form>().Any(f => f.GetType().Name is "ProjectMembersDialog" or "InviteMemberDialog"), "Inline navigation must not open popup dialogs");

            ClickLabel(TabLabel(settings, "RolesAndPermissions"));
            PumpUntil(() => TabLabel(settings, "RolesAndPermissions").GetType().GetProperty("Selected")!.GetValue(TabLabel(settings, "RolesAndPermissions")) is true);
            ClickLabel(TabLabel(settings, "Members"));
            PumpUntil(() => membersPanel.Visible);
            Assert.AreEqual(getsAfterFirst, fixture.MembersGetCount, "Revisiting a loaded tab for same project+role should use cache");
        });
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void SettingsTabs_Invitations_HandleOwnerBackendAndUnavailableStates_AndBlockDoubleSubmit(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            // Owner + dịch vụ null: tab vẫn hiển thị và báo rõ lý do backend chưa khả dụng.
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                using var settings = new ProjectSettingsControl(fixture.Projects, false, null) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Invitations"));
                PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsInvitationsUnavailable")));
                Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsInvitationsUnavailable")));
                var lv = Descendants(settings).OfType<ListView>().Single(l => l.Visible);
                Assert.AreEqual(4, lv.Columns.Count);
                Assert.AreEqual(Resx("InviteExpiryHeading"), lv.Columns[3].Text);
                Assert.IsFalse(Descendants(settings).OfType<Button>().Single(b => b.Visible && b.Text == Resx("SendInvitation")).Enabled);
            }

            // Owner + dịch vụ sẵn sàng: load lịch sử và chặn gửi lặp khi request đang chạy.
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                var fake = new FakeInvitationBackend
                {
                    OnGet = _ => [ new InvitationResponse(1, 81, "old@example.test", "Creator", "Pending", "An",
                        DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(6), null) ]
                };
                var gate = new ManualResetEventSlim(false);
                fake.OnInvite = (pid, email, role) =>
                {
                    gate.Wait(TimeSpan.FromSeconds(3));
                    return new InvitationResponse(2, pid, email, role, "Pending", "An", DateTime.UtcNow, DateTime.UtcNow.AddDays(7), null);
                };
                using var settings = new ProjectSettingsControl(fixture.Projects, true, fake) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Invitations"));
                PumpUntil(() => Descendants(settings).OfType<ListView>().Any(lv => lv.Visible && lv.Items.Count == 1));
                var panel = VisiblePanelOf(settings, "ProjectInvitationsPanel");
                Descendants(panel).OfType<TextBox>().Single().Text = "new@example.com";
                var send = Descendants(panel).OfType<ProjectActionButton>().Single(b => b.Text == Resx("SendInvitation"));
                send.PerformClick();
                PumpUntil(() => Volatile.Read(ref fake.InviteCallsField) == 1);
                send.PerformClick(); // click lặp trong khi mutation thứ nhất đang chạy
                for (int i = 0; i < 20; i++) Application.DoEvents();
                Assert.AreEqual(1, Volatile.Read(ref fake.InviteCallsField), "Duplicate invitation submit must be blocked");
                gate.Set();
                PumpUntil(() => Descendants(panel).OfType<ListView>().Single().Items.Count == 2);
                Assert.AreEqual(1, Volatile.Read(ref fake.InviteCallsField));
                Assert.AreEqual(2, Descendants(panel).OfType<ListView>().Single().Items.Count);
            }
        });
    }

    [TestMethod]
    public void SettingsTabs_ProjectSwitch_CancelsAndDropsLateMemberResults()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            var pendingOld = new TaskCompletionSource<HttpResponseMessage>();
            fixture.MembersResponse = pid => pid == 81
                ? pendingOld.Task
                : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    { Content = JsonContent.Create(new ProjectMembersResponse([new(9, "Project83Member", "p83@example.test", "CREATOR", DateTimeOffset.UtcNow)])) });

            using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
            settings.CreateControl(); Complete(settings.LoadProjectAsync());
            ClickLabel(TabLabel(settings, "Members"));
            PumpUntil(() => fixture.MembersGetCount >= 1);

            fixture.Projects.Context.Apply(new(83, "C", "CREATOR", "ACTIVE"));
            pendingOld.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new ProjectMembersResponse([new(7, "OldProjectOnlyMember", "old@example.test", "OWNER", DateTimeOffset.UtcNow)])) });
            PumpUntil(() => !Field<bool>(settings, "busy"));
            for (int i = 0; i < 40; i++) Application.DoEvents();

            Assert.AreEqual(83L, fixture.Projects.Context.Current!.ProjectId);
            Assert.IsFalse(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == "OldProjectOnlyMember"),
                "Late response from old project must not be rendered");
        });
    }

    [TestMethod]
    public void SettingsTabs_RapidTabSwitching_KeepsSingleSelectedTabAndSingleVisiblePanel()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
            settings.CreateControl(); Complete(settings.LoadProjectAsync());
            string[] keys = ["RolesAndPermissions", "Members", "Platforms", "Invitations", "Tags", "ManageProjects"];
            for (int i = 0; i < 24; i++)
            {
                ClickLabel(TabLabel(settings, keys[i % keys.Length]));
            }
            PumpUntil(() => !Field<bool>(settings, "busy"));
            for (int i = 0; i < 60; i++) Application.DoEvents();

            var tabLabels = Descendants(settings).OfType<Label>().Where(l => new[] { Resx("ManageProjects"), Resx("Members"), Resx("Invitations"), Resx("RolesAndPermissions"), Resx("Platforms"), Resx("Tags") }.Contains(l.Text)).ToArray();
            int selected = tabLabels.Count(l => (bool)l.GetType().GetProperty("Selected", BindingFlags.Instance | BindingFlags.Public)!.GetValue(l)!);
            Assert.AreEqual(1, selected);
            Assert.IsTrue(TabLabel(settings, "ManageProjects").GetType().GetProperty("Selected")!.GetValue(TabLabel(settings, "ManageProjects")) is true);
        });
    }

    [TestMethod]
    public void SettingsTabs_ClassifyErrors_DistinguishSchemaDeploymentProjectAndPermission()
    {
        RunSta(() =>
        {
            // 1. Schema chưa sẵn sàng -> SettingsPlatformNotReady
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                fixture.PlatformsListResponse = () => Task.FromResult(BusinessError(HttpStatusCode.ServiceUnavailable, "schema_not_ready"));
                using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Platforms"));
                PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsPlatformNotReady")));
                Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsPlatformNotReady")));
            }
            // 2. 404 không có business code -> API chưa deploy
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                fixture.TagsListResponse = () => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Tags"));
                PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsApiNotDeployed")));
                Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsApiNotDeployed")));
            }
            // 3. 404 có code project_not_found -> project không tồn tại / mất quyền, không phải lỗi deploy
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                fixture.TagsListResponse = () => Task.FromResult(BusinessError(HttpStatusCode.NotFound, "project_not_found"));
                using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Tags"));
                PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsProjectNotFound")));
                Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("SettingsProjectNotFound")));
            }
            // 4. 403 forbidden -> phân quyền (NoAccess)
            using (var fixture = new UxFixture())
            {
                fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
                fixture.TagsListResponse = () => Task.FromResult(BusinessError(HttpStatusCode.Forbidden, "forbidden"));
                using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
                settings.CreateControl(); Complete(settings.LoadProjectAsync());
                ClickLabel(TabLabel(settings, "Tags"));
                PumpUntil(() => Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("NoAccess")));
                Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Visible && l.Text == Resx("NoAccess")));
            }
        });
    }

    private sealed class FakeInvitationBackend : IInvitationBackend
    {
        public int InviteCallsField;
        public int GetCallsField;
        public int GetCalls => Volatile.Read(ref GetCallsField);
        public Func<long, IReadOnlyList<InvitationResponse>>? OnGet;
        public Func<long, string, string, InvitationResponse>? OnInvite;

        public InvitationResponse Invite(long projectId, string email, string role)
        {
            Interlocked.Increment(ref InviteCallsField);
            return OnInvite?.Invoke(projectId, email, role) ?? new InvitationResponse(99, projectId, email, role, "Pending", "An", DateTime.UtcNow, DateTime.UtcNow.AddDays(7), null);
        }

        public IReadOnlyList<InvitationResponse> GetInvitations(long projectId)
        {
            Interlocked.Increment(ref GetCallsField);
            return OnGet?.Invoke(projectId) ?? [];
        }
    }

    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void SettingsTabs_RolesPlatformsAndTags_AreClickableAndShowLocalizedContent(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var settings = new ProjectSettingsControl(fixture.Projects) { Size = new System.Drawing.Size(1280, 800) };
            settings.CreateControl(); Complete(settings.LoadProjectAsync());
            var currentCard = Field<Panel>(settings, "currentCard");
            var activeCard = Field<Panel>(settings, "activeCard");
            var archivedCard = Field<Panel>(settings, "archivedCard");
            Assert.IsTrue(currentCard.Visible && activeCard.Visible && archivedCard.Visible);
            string rolesTitle = vi ? "Vai trò và quyền" : "Roles and permissions";
            string platformsTitle = vi ? "Nền tảng" : "Platforms";
            string tagsTitle = vi ? "Thẻ" : "Tags";
            var rolesTab = Descendants(settings).OfType<Label>().Single(l => l.Text == rolesTitle);
            var platformsTab = Descendants(settings).OfType<Label>().Single(l => l.Text == platformsTitle);
            var tagsTab = Descendants(settings).OfType<Label>().Single(l => l.Text == tagsTitle);
            Assert.IsTrue(rolesTab.Enabled && platformsTab.Enabled && tagsTab.Enabled);
            void Pump() { for (int i = 0; i < 25; i++) Application.DoEvents(); }
            void ClickTab(Label tab) => tab.GetType().GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(tab, [EventArgs.Empty]);

            ClickTab(rolesTab); Pump();
            Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l =>
                l.Text == (vi ? "Toàn quyền Manager, quản lý thành viên, đổi vai trò, cài đặt dự án, lưu trữ/xóa dự án"
                              : "All Manager permissions, manage members, change roles, project settings, archive/delete project")));
            var changeRole = Descendants(settings).OfType<Button>().Single(b => b.Text == (vi ? "Đổi vai trò" : "Change role"));
            Assert.IsTrue(changeRole.Width < 320, "Change role button must not stretch full width");
            Assert.IsTrue(changeRole.Height >= 32 && changeRole.Height <= 44, "Change role button height must follow button token");
            var roleCells = Descendants(settings).OfType<Label>().Where(l => l.Text == (vi ? "Chủ dự án" : "Owner") || l.Text == (vi ? "Quản lý" : "Manager")).ToArray();
            Assert.AreEqual(2, roleCells.Length);
            Assert.IsTrue(roleCells.All(l => l.Height >= 30), "Role matrix rows must be tall enough to show text without clipping");
            ClickTab(platformsTab); Pump();
            Assert.IsTrue(Descendants(settings).OfType<CheckBox>().Any(c => c.Text == "TikTok" && c.Checked));
            Assert.IsTrue(Descendants(settings).OfType<CheckBox>().Any(c => c.Text == "YouTube" && !c.Checked));
            ClickTab(tagsTab); Pump();
            Assert.IsTrue(Descendants(settings).OfType<Label>().Any(l => l.Text == "Marketing"));
            string[] allTitles =
            [
                vi ? "Quản lý dự án" : "Manage projects", vi ? "Thành viên" : "Members",
                vi ? "Lời mời" : "Invitations", rolesTitle, platformsTitle, tagsTitle
            ];
            var manageTab = Descendants(settings).OfType<Label>().Single(l => l.Text == (vi ? "Quản lý dự án" : "Manage projects"));
            foreach (var tab in new[] { rolesTab, platformsTab, tagsTab, rolesTab, platformsTab, tagsTab })
            {
                ClickTab(tab); Pump();
                int selected = tab.Parent!.Controls.OfType<Label>()
                    .Where(c => allTitles.Contains(c.Text))
                    .Count(c => (bool)c.GetType().GetProperty("Selected", BindingFlags.Instance | BindingFlags.Public)!.GetValue(c)!);
                Assert.AreEqual(1, selected, "Exactly one settings tab must stay selected");
                Assert.IsFalse(currentCard.Visible || activeCard.Visible || archivedCard.Visible, "Project cards must be hidden in settings tab");
                var panel = Descendants(settings).FirstOrDefault(c => c.GetType().Name == "ProjectSettingsTabContent" && c.Visible);
                Assert.IsNotNull(panel, "Active settings tab content must be visible");
                Assert.IsTrue(panel!.Width > 200 && panel.Height > 100, "Settings tab content must fill the body area");
            }
            ClickTab(manageTab); Pump();
            Assert.IsTrue(currentCard.Visible && activeCard.Visible && archivedCard.Visible, "Project cards must return on manage tab");
            Assert.IsFalse(Descendants(settings).Any(c => c.GetType().Name == "ProjectSettingsTabContent" && c.Visible));
        });
    }
    [TestMethod]
    public void Management_NoCurrentHasNoMutation_AndLateDetailCannotReplaceCurrentC()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); using var settings = new ProjectSettingsControl(fixture.Projects);
            Complete(settings.LoadProjectAsync()); Assert.IsFalse(Field<Button>(settings, "delete").Visible);
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            var pending = new TaskCompletionSource<bool>();
            var responses = new List<Task<HttpResponseMessage>>();
            async Task<HttpResponseMessage> DelayedDetail(long id)
            {
                if (id == 81) await pending.Task;
                return await UxFixture.Detail(id, id == 81 ? "OWNER" : "CREATOR");
            }
            fixture.DetailResponse = id => { var response = DelayedDetail(id); responses.Add(response); return response; };
            var loading = settings.LoadProjectAsync();
            fixture.Projects.Context.Apply(new(83, "C", "CREATOR", "ACTIVE"));
            pending.SetResult(true);
            Complete(loading); Complete(Task.WhenAll(responses.ToArray()));
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Field<bool>(settings, "busy") && DateTime.UtcNow < deadline) Application.DoEvents();
            Assert.IsFalse(Field<bool>(settings, "busy"), "The reload for Current C must finish before assertions");
            Assert.AreEqual(83L, fixture.Projects.Context.Current!.ProjectId);
            Assert.IsFalse(Field<Button>(settings, "delete").Visible);
        });
    }
    [TestMethod]
    public void Picker_QueuesOneActivation_AndDisposalBeforeDispatchCancelsNavigation()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); using var picker = new ProjectPickerControl(fixture.Projects);
            picker.CreateControl(); Complete(picker.ReloadAsync());
            var row = Descendants(picker).First(item => item.Tag is long id && id == 81);
            int requests = 0; picker.SelectRequested += _ => requests++;
            var onClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)!;
            onClick.Invoke(row, [EventArgs.Empty]); onClick.Invoke(row, [EventArgs.Empty]); Assert.AreEqual(0, requests);
            Application.DoEvents(); Assert.AreEqual(1, requests);
            onClick.Invoke(row, [EventArgs.Empty]); picker.Dispose(); Application.DoEvents(); Assert.AreEqual(1, requests);
        });
    }
    [TestMethod]
    [DataRow(401)]
    [DataRow(403)]
    [DataRow(404)]
    [DataRow(409)]
    public void Management_CurrentAccessErrorsSeparateAuthFromProjectValidity(int status)
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            fixture.DetailResponse = id => id == 81 ? Task.FromResult(Error(status)) : UxFixture.Detail(id, "OWNER");
            Complete(InvokeTask(fixture.Shell, "ShowProjectSettingsAsync"));
            Assert.IsNull(fixture.Projects.Context.Current); Assert.AreEqual(status != 401, fixture.Session.IsAuthenticated);
        });
    }
    [TestMethod]
    [DataRow("network")]
    [DataRow("timeout")]
    [DataRow("unavailable")]
    public void Management_TransportFailureKeepsCurrent_AndRetryOnlyReads(string failure)
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            fixture.ListResponse = failure switch
            {
                "network" => () => Task.FromException<HttpResponseMessage>(new HttpRequestException("Fixture offline")),
                "timeout" => () => Task.FromException<HttpResponseMessage>(new TaskCanceledException("Fixture timeout")),
                _ => () => Task.FromResult(Error(503))
            };
            using var settings = new ProjectSettingsControl(fixture.Projects); Complete(settings.LoadProjectAsync());
            Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId); Assert.IsTrue(fixture.Session.IsAuthenticated);
            Assert.IsFalse(Field<Button>(settings, "delete").Enabled);
            fixture.ListResponse = null; Complete(settings.LoadProjectAsync());
            Assert.IsTrue(Field<Button>(settings, "delete").Enabled); Assert.IsTrue(fixture.Methods.All(method => method == HttpMethod.Get));
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void UnknownMutationOutcome_ReconcilesReadOnly_NoDeleteOrArchiveResend(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var settings = new ProjectSettingsControl(fixture.Projects); Complete(settings.LoadProjectAsync());
            typeof(ProjectSettingsControl).GetField("uncertainTarget", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(settings, (long?)81);
            Complete(settings.LoadProjectAsync()); Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId);
            Assert.IsTrue(fixture.Methods.All(method => method == HttpMethod.Get));
            StringAssert.Contains(Field<Label>(settings, "message").Text, vi ? "Nếu cần thao tác mới, hãy xác nhận lại." : "Confirm again to continue.");
        });
    }
    [TestMethod]
    public void SuccessfulSwitchUpdatesSessionRecency_AndSelectingCurrentDoesNotReset()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); CompleteSelection(fixture.Shell, 81L, true);
            CompleteSelection(fixture.Shell, 83L, true);
            CollectionAssert.AreEqual(new long[] { 83, 81 }, Field<List<long>>(fixture.Shell, "_recentProjects"));
            long generation = fixture.Projects.Context.Generation;
            CompleteSelection(fixture.Shell, 83L, true); Assert.AreEqual(generation, fixture.Projects.Context.Generation);
        });
    }
    [TestMethod]
    public void SwitchConfirmation_CancelKeepsCurrentAndOldCards_ConfirmChangesCurrent()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            var cards = Field<List<ContentBoardCard>>(fixture.Shell, "_allCards"); cards.Add(new ContentBoardCard { ContentId = 101, ProjectId = 81, Title = "Old A" });
            var detail = Field<ContentDetailPanel>(fixture.Shell, "_contentDetailPanel");
            typeof(ContentDetailPanel).GetField("_isDirty", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(detail, true);
            long generation = fixture.Projects.Context.Generation;
            CompleteSelection(fixture.Shell, 83L, false);
            Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId); Assert.AreEqual(generation, fixture.Projects.Context.Generation); Assert.AreEqual(1, cards.Count);
            Assert.IsTrue(detail.HasUnsavedChanges);
            CompleteSelection(fixture.Shell, 83L, true);
            Assert.AreEqual(83L, fixture.Projects.Context.Current!.ProjectId); Assert.AreEqual(0, cards.Count);
            Assert.IsFalse(detail.HasUnsavedChanges);
        });
    }
    [TestMethod]
    public void Gate_OnlyOpensShellAfterConfirmedAccess_NoSidebarOrTopbarBeforeSelection()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); using var gate = new ProjectSelectionForm(new AuthApiFacade(fixture.Api, fixture.Session), fixture.Projects);
            gate.CreateControl(); int ready = 0; gate.ProjectReady += (_, _) => ready++;
            Assert.IsFalse(Descendants(gate).Any(control => control is SidebarControl or TopHeaderControl));
            using (var answer = AnswerSwitch(false)) Complete(InvokeTask(gate, "SelectAsync", 81L, true));
            Assert.AreEqual(0, ready); Assert.IsNull(fixture.Projects.Context.Current);
            using (var answer = AnswerSwitch(true)) Complete(InvokeTask(gate, "SelectAsync", 81L, true));
            Assert.AreEqual(1, ready); Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId);
        });
    }
    [TestMethod]
    public void Gate_SessionClearedWhileAccessPending_DoesNotPublishCurrentOrOpenShell()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            using var gate = new ProjectSelectionForm(new AuthApiFacade(fixture.Api, fixture.Session), fixture.Projects);
            var pending = new TaskCompletionSource<HttpResponseMessage>();
            fixture.AccessResponse = () => pending.Task;
            int ready = 0; gate.ProjectReady += (_, _) => ready++;
            var selection = InvokeTask(gate, "SelectAsync", 81L, false);
            fixture.Session.Clear();
            pending.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new ProjectAccessResponse(81, "A", "OWNER", "ACTIVE")) });
            Complete(selection);
            Assert.AreEqual(0, ready); Assert.IsNull(fixture.Projects.Context.Current);
            Assert.IsFalse(fixture.Session.IsAuthenticated);
        });
    }
    private static System.Windows.Forms.Timer AnswerSwitch(bool accept)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 30 };
        timer.Tick += (_, _) =>
        {
            var dialog = Application.OpenForms.OfType<ProjectSwitchDialog>().LastOrDefault();
            if (dialog is null) return;
            var button = Descendants(dialog).OfType<Button>().Single(item => item.Name == (accept ? "projectConfirm" : "projectCancel"));
            timer.Stop(); button.PerformClick();
        };
        timer.Start(); return timer;
    }
    private static void CompleteSelection(BoardForm shell, long id, bool accept)
    {
        using var answer = AnswerSwitch(accept); Complete(InvokeTask(shell, "SelectProjectAsync", id));
    }
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void IntegratedShell_RealProjectKeepsBoardAndDevelopNavigation_WithoutDemo(bool admin)
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(admin);
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            fixture.Shell.Show(); Application.DoEvents();
            Assert.IsTrue(Field<ModulePageHeaderControl>(fixture.Shell, "_modulePageHeader").Visible);
            Assert.IsTrue(Field<FlowLayoutPanel>(fixture.Shell, "_flowColumns").Visible);
            var columns = Descendants(fixture.Shell).OfType<KanbanColumnControl>().ToArray();
            Assert.AreEqual(7, columns.Length); Assert.IsTrue(columns.All(column => !column.SourceAvailable));
            Assert.AreEqual(0, Field<List<ContentBoardCard>>(fixture.Shell, "_allCards").Count);
            Assert.AreEqual(0, ((DemoReadTrap)Field<IBoardRepository>(fixture.Shell, "_boardRepository")).Reads);
            var sidebar = Field<SidebarControl>(fixture.Shell, "_sidebarControl");
            var items = ((System.Collections.IEnumerable)Field<object>(sidebar, "_items")).Cast<object>().ToArray();
            var titles = items.Select(item => (string)item.GetType().GetField("Title")!.GetValue(item)!).ToArray();
            foreach (string title in new[] { "Kho Content", "Backlog", "Calendar", "My Tasks", "Project Settings" })
                CollectionAssert.Contains(titles, title);
            CollectionAssert.DoesNotContain(titles, "Invitations");
            Assert.AreEqual(admin, titles.Contains("Quản trị người dùng"));
            if (admin)
            {
                sidebar.ScrollNavigation(-1200);
                foreach (var item in items.Where(item => ((string)item.GetType().GetField("Title")!.GetValue(item)!) == "Báo cáo vi phạm"))
                    Assert.IsTrue((bool)typeof(SidebarControl).GetMethod("IsNavigationVisible", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(sidebar, [item])!);
            }
            fixture.Shell.Close();
        });
    }

    [TestMethod]
    public void ContentLibrary_LoadsProjectContentAndOpensArchivedContentDetailThroughApi()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(contentBackends: true);
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));

            Complete(InvokeTask(fixture.Shell, "OpenContentLibraryAsync"));

            var library = Field<Control>(fixture.Shell, "_projectPage") as ContentLibraryControl;
            Assert.IsNotNull(library);
            Assert.AreEqual(1, library.TotalContentCount);
            CollectionAssert.Contains(fixture.Paths, "/api/projects/81/contents");
            var row = Descendants(library).OfType<ContentLibraryRowControl>().Single();
            Assert.AreEqual(ContentStatus.Archived, row.Content.Status);

            typeof(BoardForm).GetMethod("OpenContentLibraryDetail", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(fixture.Shell, [901L]);

            var detail = Field<ContentDetailPanel>(fixture.Shell, "_contentDetailPanel");
            var loadedContent = Field<ContentBoardCard?>(detail, "_current");
            Assert.IsNotNull(loadedContent);
            Assert.AreEqual(901L, loadedContent.ContentId);
            Assert.AreEqual("Archived video", loadedContent.Title);
            Assert.IsTrue(Field<bool>(detail, "_detailLoaded"));
            CollectionAssert.Contains(fixture.Paths, "/api/contents/901");
            CollectionAssert.Contains(fixture.Paths, "/api/contents/901/references");
        });
    }
    [TestMethod]
    public void IntegratedCalendar_OpensServerContentAndKeepsCalendarAfterClosingDetail()
    {
        RunCalendarSta(async stage =>
        {
            using var fixture = new UxFixture(contentBackends: true);
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            await VerifyCalendarDetailAsync(fixture.Shell, "CNT-902", stage);
            CollectionAssert.Contains(fixture.Paths, "/api/contents/902");
        });
    }

    private static void RunCalendarSta(Func<Action<string>, Task> verify)
    {
        var stages = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var closing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Exception? failure = null;
        bool completed = false;
        void Stage(string step)
        {
            stages.Enqueue(step);
            if (step == "Close board") closing.TrySetResult();
        }
        var thread = new Thread(() =>
        {
            try
            {
                using var dispatcher = new Control();
                _ = dispatcher.Handle;
                dispatcher.BeginInvoke(new Action(async () =>
                {
                    try { await verify(Stage); completed = true; }
                    catch (Exception error) { failure = error; }
                    finally { Application.ExitThread(); }
                }));
                Application.Run();
            }
            catch (Exception error) { failure ??= error; }
            finally { closing.TrySetResult(); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(closing.Task.Wait(TimeSpan.FromSeconds(50)), $"Calendar UI timeout: {string.Join(" -> ", stages)}");
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(10)), $"Calendar cleanup timeout: {string.Join(" -> ", stages)}");
        if (failure != null) throw new AssertFailedException($"{string.Join(" -> ", stages)}: {failure}");
        Assert.IsTrue(completed, "Calendar message loop exited before verification finished");
    }

    private static async Task VerifyCalendarDetailAsync(BoardForm shell, string code, Action<string> stage)
    {
        stage("Open calendar");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        typeof(BoardForm).GetMethod("OpenCalendar", flags)!.Invoke(shell, null);
        var calendar = Field<CalendarControl>(shell, "_calendar");
        var detail = Field<ContentDetailPanel>(shell, "_contentDetailPanel");
        var grid = Field<CalendarGridView>(calendar, "_grid");
        var search = Field<TextBox>(Field<Control>(calendar, "searchBox"), "box");
        async Task WaitForAsync(Func<bool> ready, string step)
        {
            stage(step);
            var timer = System.Diagnostics.Stopwatch.StartNew();
            while (!ready() && timer.Elapsed < TimeSpan.FromSeconds(12))
                await Task.Delay(15);
            Assert.IsTrue(ready(), $"{step} ({code}), current={Field<ContentBoardCard?>(detail, "_current")?.Code}, " +
                $"loading={Field<bool>(detail, "_isLoading")}, loaded={Field<bool>(detail, "_detailLoaded")}, " +
                $"calendarDisposed={calendar.IsDisposed}, unavailable={calendar.UnavailableReason}");
        }

        await WaitForAsync(() => calendar.CardProvider!()?.Any(c => c.Code == code) == true, "Load calendar cards");
        var card = calendar.CardProvider!()!.Single(c => c.Code == code);
        var date = card.Deadline?.Date ?? DateTime.Today.AddDays(-1);
        Field<Action<DateTime>>(grid, "MoreClicked")(date);
        search.Text = code;
        void AssertCalendar()
        {
            Assert.IsFalse(calendar.IsDisposed);
            Assert.AreSame(calendar, Field<CalendarControl>(shell, "_calendar"));
            Assert.AreEqual(CalendarView.Day, grid.View);
            Assert.AreEqual(date, grid.CursorDate.Date);
            Assert.AreEqual(code, search.Text);
        }

        AssertCalendar();
        Field<Action<long>>(grid, "ChipClicked")(card.ContentId);
        await WaitForAsync(() => Field<ContentBoardCard?>(detail, "_current")?.ContentId == card.ContentId &&
            !Field<bool>(detail, "_isLoading") && Field<bool>(detail, "_detailLoaded"), "Load details");
        Assert.AreEqual(card.ContentId, Field<ContentBoardCard?>(detail, "_current")?.ContentId);
        Assert.IsTrue(Field<bool>(detail, "_detailLoaded"));
        AssertCalendar();
        typeof(BoardForm).GetMethod("CloseDrawer", flags)!.Invoke(shell, null);
        await WaitForAsync(() => Field<ContentBoardCard?>(detail, "_current") is null, "Close details");
        AssertCalendar();
    }

    [TestMethod]
    public void IntegratedCalendar_IsUnavailableAndDisposedOnProjectSwitch()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); CompleteSelection(fixture.Shell, 81, true);
            typeof(BoardForm).GetMethod("OpenCalendar", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(fixture.Shell, null);
            var calendar = Field<CalendarControl>(fixture.Shell, "_calendar");
            Assert.IsNotNull(calendar.UnavailableReason);
            Assert.IsNull(calendar.CardProvider!());
            CompleteSelection(fixture.Shell, 83, true);
            Assert.IsTrue(calendar.IsDisposed); Assert.IsNull(Field<CalendarControl?>(fixture.Shell, "_calendar"));
        });
    }
    [TestMethod]
    public void MyTasksPage_UsesApiForCurrentProjectAndProgress_WithoutLocalContent()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); fixture.CurrentRole = "CREATOR";
            fixture.Projects.Context.Apply(new(81, "A", "CREATOR", "ACTIVE"));
            using var page = new MyTasksControl(new ApiMyTaskBackend(fixture.Api, fixture.Session)) { Dock = DockStyle.Fill };
            using var host = new Form { ClientSize = new System.Drawing.Size(1120, 700) };
            host.Controls.Add(page);
            host.Show(); Application.DoEvents();
            var list = Field<ListView>(page, "listViewTasks");
            Assert.AreEqual(1, list.Items.Count); StringAssert.Contains(list.Items[0].SubItems[1].Text, "Server task");
            CollectionAssert.Contains(fixture.Paths, "/api/projects/81/my-tasks");
            list.Items[0].Selected = true; list.Select(); Application.DoEvents();
            Field<NumericUpDown>(page, "nudProgress").Value = 60;
            Field<Button>(page, "btnSaveProgress").PerformClick(); Application.DoEvents();
            CollectionAssert.Contains(fixture.Paths, "/api/contents/101/progress");
            Assert.IsFalse(Field<Button>(page, "btnSaveDeadline").Enabled);
            host.Close();
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void MyTasksPage_ReadErrorAndRetry_DoNotClaimEmptyOrClearAuth(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            fixture.TaskResponse = () => Task.FromResult(Error(503));
            using var page = new MyTasksControl(new ApiMyTaskBackend(fixture.Api, fixture.Session)) { Dock = DockStyle.Fill };
            using var host = new Form { ClientSize = new System.Drawing.Size(1120, 700) };
            host.Controls.Add(page);
            host.Show(); Application.DoEvents();
            Assert.AreEqual(vi ? "Không tải được công việc" : "Could not load tasks", Field<string>(page, "_emptyTitle"));
            Assert.IsTrue(fixture.Session.IsAuthenticated); Assert.AreEqual(81L, fixture.Projects.Context.Current!.ProjectId);
            fixture.TaskResponse = null;
            Field<Button>(page, "btnRefresh").PerformClick(); Application.DoEvents();
            Assert.AreEqual(1, Field<ListView>(page, "listViewTasks").Items.Count);
            host.Close();
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void MyTasksPage_ContextChangeClearsOldProjectBeforeAnotherRequest(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            long generation = fixture.Projects.Context.Generation;
            using var page = new MyTasksControl(new ApiMyTaskBackend(fixture.Api, fixture.Session), () => generation == fixture.Projects.Context.Generation)
                { Dock = DockStyle.Fill };
            using var host = new Form { ClientSize = new System.Drawing.Size(1120, 700) };
            host.Controls.Add(page);
            host.Show(); Application.DoEvents(); int requests = fixture.Paths.Count;
            fixture.Projects.Context.Apply(new(83, "C", "CREATOR", "ACTIVE"));
            typeof(MyTasksControl).GetMethod("ReloadTasks", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(page, null);
            Assert.IsFalse(page.IsDisposed);
            Assert.AreEqual(vi ? "Dự án đã thay đổi" : "Project changed", Field<string>(page, "_emptyTitle"));
            Assert.AreEqual(requests, fixture.Paths.Count);
            host.Close();
        });
    }
    [TestMethod]
    [DataRow(401, false)]
    [DataRow(403, true)]
    public void MyTaskApi_UnauthorizedClearsAuth_ButForbiddenPreservesIt(int status, bool authenticated)
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(); fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            fixture.TaskResponse = () => Task.FromResult(Error(status));
            Assert.Throws<UnauthorizedWorkflowActionException>(() => new ApiMyTaskBackend(fixture.Api, fixture.Session).GetMyTasks(81));
            Assert.AreEqual(authenticated, fixture.Session.IsAuthenticated);
            Assert.AreEqual(authenticated, fixture.Projects.Context.Current is not null);
        });
    }
    [TestMethod]
    [DataRow("vi-VN")]
    [DataRow("en-US")]
    public void Gate_HasAccountInvitationEntryBeforeSelectingCurrentProject(string culture)
    {
        RunLocalizedSta(culture, vi =>
        {
            using var fixture = new UxFixture();
            using var gate = new ProjectSelectionForm(new AuthApiFacade(fixture.Api, fixture.Session), fixture.Projects, new InvitationInboxService(fixture.Api, fixture.Session));
            Assert.IsNull(fixture.Projects.Context.Current);
            Assert.IsTrue(Descendants(gate).Any(control => control is Button or LinkLabel && control.Text == (vi ? "Lời mời của tôi" : "My invitations")));
            Assert.IsFalse(Descendants(gate).Any(control => control is SidebarControl or TopHeaderControl));
        });
    }
    private static IEnumerable<Control> Descendants(Control parent)
    {
        foreach (Control child in parent.Controls)
        {
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    [TestMethod]
    public void ReviewMenu_ChangesWithProjectRoleAndLogout()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            var sidebar = Field<SidebarControl>(fixture.Shell, "_sidebarControl");
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            Assert.IsTrue(sidebar.ReviewActionsEnabled);
            var detail = Field<ContentDetailPanel>(fixture.Shell, "_contentDetailPanel");
            var roles = Field<Dictionary<long, ProjectRole?>>(detail, "_roleCache");
            roles[81] = ProjectRole.Owner;
            fixture.Projects.Context.Apply(new(83, "C", "CREATOR", "ACTIVE"));
            Assert.IsFalse(sidebar.ReviewActionsEnabled);
            Assert.AreEqual(0, roles.Count);
            fixture.Projects.Context.Apply(new(83, "C", "MANAGER", "ACTIVE"));
            Assert.IsTrue(sidebar.ReviewActionsEnabled);
            fixture.Session.Clear();
            Assert.IsFalse(sidebar.ReviewActionsEnabled);
            Assert.IsNull(CurrentSession.CurrentUserRole);
        });
    }

    [TestMethod]
    public void BackendRejection_RefreshesCurrentRoleWithoutRetryingWrite()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            _ = fixture.Shell.Handle;
            fixture.Projects.Context.Apply(new(81, "Project 81", "OWNER", "ACTIVE"));
            fixture.CurrentRole = "CREATOR";
            fixture.Session.NotifyAuthorizationRejected(fixture.Session.Generation);
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Field<bool>(fixture.Shell, "_authorizationRefreshQueued") && DateTime.UtcNow < deadline) Application.DoEvents();
            Assert.IsFalse(Field<bool>(fixture.Shell, "_authorizationRefreshQueued"));
            Assert.AreEqual(ProjectRole.Creator, fixture.Projects.Context.Current!.Role);
            Assert.IsFalse(Field<SidebarControl>(fixture.Shell, "_sidebarControl").ReviewActionsEnabled);
            Assert.IsTrue(fixture.Paths.Contains("/api/projects/81/access"));
            Assert.IsTrue(fixture.Methods.All(method => method == HttpMethod.Get));
        });
    }

    [TestMethod]
    public void Reports_OnLoad401_ClearsTokenImmediately_ThenReturnsToLoginWithoutDisposedException()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture(metricsBackend: true);
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var context = CreateApplicationContext(fixture);
            var failures = new List<Exception>();
            ThreadExceptionEventHandler handler = (_, e) => failures.Add(e.Exception);
            Application.ThreadException += handler;
            try
            {
                fixture.MetricResponse = () => Task.FromResult(Error(401));
                typeof(BoardForm).GetMethod("OpenProjectReports", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(fixture.Shell, null);

                Assert.IsFalse(fixture.Session.IsAuthenticated);
                Assert.IsNull(fixture.Session.AccessToken);
                Assert.IsFalse(fixture.Shell.IsDisposed, "Shell disposal must wait until the current UI handler finishes.");
                Application.DoEvents();
                Assert.AreEqual("CreatorFlow.Forms.AuthenticationHostForm", context.MainForm?.GetType().FullName);
                Assert.IsTrue(fixture.Shell.IsDisposed);
                Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
                Assert.AreEqual(1, Application.OpenForms.Cast<Form>().Count(form => form.GetType().FullName == "CreatorFlow.Forms.AuthenticationHostForm"));
            }
            finally
            {
                Application.ThreadException -= handler;
                context.ExitThread(); context.MainForm?.Dispose();
            }
        });
    }

    [TestMethod]
    public void Logout_RepeatedSessionClears_ReturnToOneLoginHost()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var context = CreateApplicationContext(fixture);
            try
            {
                fixture.Session.Clear();
                fixture.Session.Clear();
                Assert.IsNull(fixture.Session.AccessToken);
                Assert.IsFalse(fixture.Shell.IsDisposed);
                Application.DoEvents();
                Assert.AreEqual("CreatorFlow.Forms.AuthenticationHostForm", context.MainForm?.GetType().FullName);
                Assert.IsTrue(fixture.Shell.IsDisposed);
                Assert.AreEqual(1, Application.OpenForms.Cast<Form>().Count(form => form.GetType().FullName == "CreatorFlow.Forms.AuthenticationHostForm"));
            }
            finally { context.ExitThread(); context.MainForm?.Dispose(); }
        });
    }

    [TestMethod]
    public void QueuedSessionCleanup_DoesNotCloseOrClearAReplacementLogin()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var context = CreateApplicationContext(fixture);
            try
            {
                fixture.Session.Clear();
                Assert.IsTrue(fixture.Session.TrySetLogin(new LoginResponse("replacement", DateTimeOffset.UtcNow.AddMinutes(30),
                    new(43, "replacement@example.test", "Replacement", false)), fixture.Session.Generation));
                Application.DoEvents();
                Assert.AreSame(fixture.Shell, context.MainForm);
                Assert.IsFalse(fixture.Shell.IsDisposed);
                Assert.IsTrue(fixture.Session.IsAuthenticated);
                Assert.AreEqual(43L, fixture.Session.CurrentUser!.UserId);
            }
            finally { context.ExitThread(); context.MainForm?.Dispose(); }
        });
    }

    [TestMethod]
    public void Reports_401DuringLoadSummary_DoesNotWriteErrorToDisposedControl()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            using var page = new ProjectReportsControl(new ApiMetricBackend(fixture.Api, fixture.Session), 81);
            fixture.MetricResponse = () => Task.FromResult(Error(401));
            fixture.Session.Cleared += (_, _) => page.Dispose();
            page.LoadSummary("content");
            Assert.IsTrue(page.IsDisposed);
            Assert.IsNull(fixture.Session.AccessToken);
        });
    }

    [TestMethod]
    public void SessionClear_WithSettingsSubscribed_FinishesOnceAndReturnsToLogin()
    {
        RunSta(() =>
        {
            using var fixture = new UxFixture();
            fixture.Projects.Context.Apply(new(81, "A", "OWNER", "ACTIVE"));
            using var context = CreateApplicationContext(fixture);
            using var settings = new ProjectSettingsControl(fixture.Projects);
            settings.CreateControl();
            Complete(settings.LoadProjectAsync());
            int clears = 0;
            fixture.Session.Cleared += (_, _) => clears++;
            int requestsBeforeClear = fixture.Paths.Count;
            try
            {
                fixture.Session.Clear();
                Assert.AreEqual(1, clears, "Settings must not re-enter Session.Clear while loading without credentials.");
                Assert.AreEqual(requestsBeforeClear, fixture.Paths.Count);
                Assert.IsNull(fixture.Session.AccessToken);
                Application.DoEvents();
                Assert.AreEqual("CreatorFlow.Forms.AuthenticationHostForm", context.MainForm?.GetType().FullName);
                Assert.IsTrue(fixture.Shell.IsDisposed);
            }
            finally { context.ExitThread(); context.MainForm?.Dispose(); }
        });
    }

    private static ApplicationContext CreateApplicationContext(UxFixture fixture)
    {
        Type type = typeof(BoardForm).Assembly.GetType("CreatorFlow.AuthenticationApplicationContext", throwOnError: true)!;
        var context = (ApplicationContext)Activator.CreateInstance(type,
            new object?[] { new AuthApiFacade(fixture.Api, fixture.Session), new Func<BoardForm>(() => fixture.Shell), fixture.Projects, null })!;
        type.GetMethod("SwitchMainForm", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(context, new object[] { fixture.Shell });
        Field<System.Windows.Forms.Timer>(fixture.Shell, "_projectTimer").Stop();
        return context;
    }

    private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
    private static Task InvokeTask(object target, string name, params object[] args) => (Task)target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args)!;
    private static void Complete(Task task)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!task.IsCompleted && DateTime.UtcNow < deadline) Application.DoEvents();
        Assert.IsTrue(task.IsCompleted, "Fixture task did not finish"); task.GetAwaiter().GetResult();
    }
    private static void RunLocalizedSta(string culture, Action<bool> action) =>
        RunSta(() =>
        {
            var locale = CultureInfo.GetCultureInfo(culture);
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = locale;
            action(culture == "vi-VN");
        });

    private static void RunSta(Action action, int timeoutSeconds = 15)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            // Thread STA của test không có message loop thường trực: nếu để AutoInstall bật, DoEvents() đầu tiên
            // sẽ làm WinForms gỡ WindowsFormsSynchronizationContext và thay bằng SynchronizationContext trần,
            // khiến continuation sau await chạy trên ThreadPool và chạm control song song với thread STA.
            // Giữ context WinForms thủ công trên thread này để continuation luôn được post về đúng STA.
            bool previousAutoInstall = WindowsFormsSynchronizationContext.AutoInstall;
            SynchronizationContext? previousContext = SynchronizationContext.Current;
            int staThreadId = Environment.CurrentManagedThreadId;
            WindowsFormsSynchronizationContext.AutoInstall = false;
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            try
            {
                VerifyAwaitContinuationRunsOnSta(staThreadId);
                action();
            }
            catch (Exception error) { failure = error; }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
                WindowsFormsSynchronizationContext.AutoInstall = previousAutoInstall;
            }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(timeoutSeconds)), "UX fixture did not finish");
        if (failure is not null) throw new AssertFailedException(failure.ToString());
    }

    private static void VerifyAwaitContinuationRunsOnSta(int staThreadId)
    {
        int continuationThreadId = 0;
        async Task ProbeAsync()
        {
            await Task.Run(() => 0);
            continuationThreadId = Environment.CurrentManagedThreadId;
        }
        Complete(ProbeAsync());
        Assert.AreEqual(staThreadId, continuationThreadId, "await continuation must resume on the original STA thread");
    }
    private static HttpResponseMessage Error(int status) => new((HttpStatusCode)status)
        { Content = JsonContent.Create(new { code = "fixture_error", title = "Fixture error" }) };
    private sealed class UxFixture : IDisposable
    {
        private readonly HttpClient http;
        private readonly ApiClient api;
        public ApiClient Api => api;
        public UserSession Session { get; } = new();
        public ProjectApiFacade Projects { get; }
        public BoardForm Shell { get; }
        public List<string> Paths { get; } = [];
        public List<HttpMethod> Methods { get; } = [];
        public Func<Task<HttpResponseMessage>>? AccessResponse { get; set; }
        public Func<long, Task<HttpResponseMessage>>? DetailResponse { get; set; }
        public string CurrentRole { get; set; } = "OWNER";
        public int MembersGetCount;
        public Func<long, Task<HttpResponseMessage>>? MembersResponse { get; set; }
        public Func<Task<HttpResponseMessage>>? TagsListResponse { get; set; }
        public Func<Task<HttpResponseMessage>>? PlatformsListResponse { get; set; }
        public static ProjectMemberResponse[] DefaultMembers() =>
        [
            new(1, "Owner One", "owner@example.test", "OWNER", DateTimeOffset.UtcNow.AddDays(-30)),
            new(2, "Creator One", "creator@example.test", "CREATOR", DateTimeOffset.UtcNow.AddDays(-10))
        ];
        public static Task<HttpResponseMessage> Detail(long id, string role) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ProjectResponse(id, id == 81 ? "A" : id == 82 ? "Archived B" : "C", "Description", "Owner", role, id == 82 ? "ARCHIVED" : "ACTIVE", DateTimeOffset.UtcNow)) });
        public Func<Task<HttpResponseMessage>>? ListResponse { get; set; }
        public Func<Task<HttpResponseMessage>>? TaskResponse { get; set; }
        public Func<Task<HttpResponseMessage>>? MetricResponse { get; set; }
        public bool ContentBackends { get; }
        public UxFixture(bool systemAdmin = false, bool contentBackends = false, bool metricsBackend = false)
        {
            ContentBackends = contentBackends;
            http = new HttpClient(new UxHandler(this)) { BaseAddress = new("http://fixture.test/") }; api = new ApiClient(http);
            Session.TrySetLogin(new LoginResponse("fixture", DateTimeOffset.UtcNow.AddMinutes(30), new(42, "fixture@example.test", "Fixture", systemAdmin)), 0);
            CurrentSession.CurrentUserId = 42; CurrentSession.CurrentUserName = "Fixture";
            Projects = new ProjectApiFacade(api, Session);
            var content = new InMemoryContentRepository(); var history = new InMemoryContentStatusHistoryRepository();
            var reviews = new InMemoryReviewRepository(); var members = new InMemoryProjectMemberRepository();
            var tasks = new InMemoryMyTaskRepository(); var uow = new InMemoryUnitOfWork();
            Shell = new BoardForm(new WorkflowService(content, history, reviews, members, uow), new DemoReadTrap(),
                new InMemoryReviewQueueRepository(), new InMemoryActivityRepository(), members,
                new ContentService(content, new InMemoryContentDetailsRepository(), history, members, new InMemoryPlatformRepository(), uow, tasks),
                new MyTaskService(tasks, members, uow),
                new ScriptService(new InMemoryContentScriptRepository(), new InMemoryContentDetailsRepository(), new InMemoryPlatformRepository(), members, tasks, uow, new NotConfiguredAiService()),
                new IdeaService(new InMemoryIdeaRepository(withSeed: false), members, history, uow),
                auth: new AuthApiFacade(api, Session), metrics: metricsBackend ? new ApiMetricBackend(api, Session) : null,
                projects: Projects, taskBackend: new ApiMyTaskBackend(api, Session),
                boardBackend: contentBackends ? new ApiBoardBackend(api, Session) : null,
                detailBackend: contentBackends ? new ApiContentDetailBackend(api, Session) : null,
                assignmentBackend: contentBackends ? new ApiAssignmentBackend(api, Session) : null);
            Field<System.Windows.Forms.Timer>(Shell, "_projectTimer").Stop();
        }
        public void Dispose() { Field<System.Windows.Forms.Timer>(Shell, "_projectTimer").Dispose(); Shell.Dispose(); Projects.Dispose(); Session.Clear(); api.Dispose(); http.Dispose(); }
        private sealed class UxHandler(UxFixture fixture) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                string path = request.RequestUri!.AbsolutePath; fixture.Paths.Add(path); fixture.Methods.Add(request.Method);
                if (path == "/api/auth/capabilities") return Reply(new AuthCapabilitiesResponse(false, false));
                if (request.Method == HttpMethod.Get && path == "/api/users/me/avatar") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                if (request.Method == HttpMethod.Get && path == "/api/users/me") return Reply(new ProfileResponse(42, "fixture@example.test", "Fixture", "Active", fixture.Session.CurrentUser!.IsSystemAdmin, null));
                if (path.EndsWith("/my-role")) return Reply(new ProjectRoleResponse(fixture.CurrentRole == "OWNER" ? "Owner" : fixture.CurrentRole == "MANAGER" ? "Manager" : "Creator"));
                if (path.EndsWith("/metrics/summary")) return fixture.MetricResponse?.Invoke() ?? Reply(new MetricsSummaryResponse(81, "content", []));
                if (path.EndsWith("/my-tasks")) return fixture.TaskResponse?.Invoke() ?? Reply(new MyTasksResponse([TaskItem(long.Parse(path.Split('/')[3]))]));
                if (path == "/api/platforms") return Reply(new PlatformOptionsResponse(["TikTok", "YouTube"]));
                if (path.StartsWith("/api/projects/") && path.EndsWith("/platforms"))
                    return fixture.PlatformsListResponse?.Invoke() ?? Reply(new ProjectPlatformsResponse(long.Parse(path.Split('/')[3]),
                        [new(1, "TIKTOK", "TikTok", true), new(2, "YOUTUBE", "YouTube", false)]));
                if (path.StartsWith("/api/projects/") && path.EndsWith("/tags") && request.Method == HttpMethod.Get)
                    return fixture.TagsListResponse?.Invoke() ?? Reply(new ProjectTagsResponse(long.Parse(path.Split('/')[3]), [new(10, "Marketing")]));
                if (path.StartsWith("/api/projects/") && path.EndsWith("/members") && request.Method == HttpMethod.Get)
                {
                    fixture.MembersGetCount++;
                    return fixture.MembersResponse?.Invoke(long.Parse(path.Split('/')[3]))
                        ?? Reply(new ProjectMembersResponse(UxFixture.DefaultMembers()));
                }
                if (path.EndsWith("/assignable-members")) return Reply(new AssignableMembersResponse([new(7, "Creator One", "Creator")]));
                if (path == "/api/projects/81/board" && fixture.ContentBackends)
                    return Reply(new BoardResponse([new BoardCardResponse(902, 81, "CNT-902", "Calendar video", "Card description", "Ready", "Low",
                        DateOnly.FromDateTime(DateTime.Today), null, ["TikTok"], [], false, [])]));
                if (path == "/api/contents/902") return Reply(new ContentDetailResponse(902, 81, "CNT-902", "Calendar video", "Detail description", "Video", "Ready", "Low", null, null, 42, ["TikTok"], "Owner"));
                if (path == "/api/contents/902/references") return Reply(new ContentReferencesResponse(902, false, []));
                if (path == "/api/contents/902/script") return Reply(new ScriptResponse(902, 81, string.Empty, "v1", true, false, null));
                if (path == "/api/contents/902/activity") return Reply(new ActivityResponse(902, []));
                if (path == "/api/projects/81/contents" && fixture.ContentBackends)
                    return Reply(new BoardResponse([new BoardCardResponse(901, 81, "CNT-901", "Archived video", "Card description", "Archived", "Low", null, null, ["TikTok"], [], false,
                        [new BoardAssigneeResponse(901, 7, "Creator One", "InProgress", 45, null)])]));
                if (path == "/api/contents/901") return Reply(new ContentDetailResponse(901, 81, "CNT-901", "Archived video detail", "Detail description", "Video", "Archived", "Low", null, null, 42, ["TikTok"], "Owner"));
                if (path == "/api/contents/901/references") return Reply(new ContentReferencesResponse(901, false, []));
                if (path == "/api/contents/901/script") return Reply(new ScriptResponse(901, 81, string.Empty, "v1", true, false, null));
                if (path == "/api/contents/901/activity") return Reply(new ActivityResponse(901, []));
                if (path == "/api/contents/101/progress") return Reply(TaskItem(81, 60));
                if (path.EndsWith("/access")) return fixture.AccessResponse?.Invoke() ?? Reply(new ProjectAccessResponse(long.Parse(path.Split('/')[3]), "Project " + path.Split('/')[3], fixture.CurrentRole, "ACTIVE"));
                if (path == "/api/projects") return fixture.ListResponse?.Invoke() ?? Reply(new ProjectListResponse([new(81, "A", fixture.CurrentRole, "ACTIVE"), new(82, "Archived B", "OWNER", "ARCHIVED"), new(83, "C", "CREATOR", "ACTIVE")]));
                long id = long.Parse(path.Split('/')[3]);
                return fixture.DetailResponse?.Invoke(id) ?? Detail(id, id == 81 ? fixture.CurrentRole : id == 83 ? "CREATOR" : "OWNER");
            }
            private static MyTaskResponse TaskItem(long projectId, int progress = 20) => new(1, 101, projectId, 42, "CNT-101", "Server task", "Script", "InProgress", "High", null, progress, "Owner", ["TikTok"], 1, 0);
            private static Task<HttpResponseMessage> Reply<T>(T body) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) });
        }
    }
    [TestMethod]
    public void ServerProjectSwitch_ClearsOldCardsWithoutReadingDemoSource()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                using var http = new HttpClient(new AccessHandler()) { BaseAddress = new("http://fixture.test/") };
                using var api = new ApiClient(http); var session = new UserSession();
                session.TrySetLogin(new LoginResponse("fixture", DateTimeOffset.UtcNow.AddMinutes(30), new(42, "fixture@example.test", "Fixture", false)), 0);
            CurrentSession.CurrentUserId = 42; CurrentSession.CurrentUserName = "Fixture";
                using var projects = new ProjectApiFacade(api, session);
                var content = new InMemoryContentRepository(); var history = new InMemoryContentStatusHistoryRepository();
                var reviews = new InMemoryReviewRepository(); var members = new InMemoryProjectMemberRepository();
                var tasks = new InMemoryMyTaskRepository(); var uow = new InMemoryUnitOfWork();
                var workflow = new WorkflowService(content, history, reviews, members, uow);
                var contentService = new ContentService(content, new InMemoryContentDetailsRepository(), history, members, new InMemoryPlatformRepository(), uow, tasks);
                var source = new DemoReadTrap();
                using var shell = new BoardForm(workflow, source, new InMemoryReviewQueueRepository(), new InMemoryActivityRepository(), members,
                    contentService, new MyTaskService(tasks, members, uow),
                    new ScriptService(new InMemoryContentScriptRepository(), new InMemoryContentDetailsRepository(), new InMemoryPlatformRepository(), members, tasks, uow, new NotConfiguredAiService()),
                    new IdeaService(new InMemoryIdeaRepository(withSeed: false), members, history, uow),
                    auth: new AuthApiFacade(api, session), projects: projects);
                CompleteSelection(shell, 81L, true);
                var cards = (List<ContentBoardCard>)typeof(BoardForm).GetField("_allCards", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(shell)!;
                cards.Add(new ContentBoardCard { ContentId = 101, ProjectId = 81, Title = "Old A" });
                CompleteSelection(shell, 82L, true);
                Assert.AreEqual(82L, projects.Context.Current!.ProjectId); Assert.AreEqual("Project 82", CurrentSession.CurrentProjectName);
                Assert.AreEqual(0, cards.Count); Assert.AreEqual(0, source.Reads);
                session.Clear(); Assert.IsNull(projects.Context.Current); Assert.AreEqual(0L, CurrentSession.CurrentProjectId);
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(15)), "Shell fixture did not finish");
        if (failure is not null) throw new AssertFailedException(failure.ToString());
    }
    private sealed class DemoReadTrap : IBoardRepository
    {
        public int Reads { get; private set; }
        public List<ContentBoardCard> GetBoardCards(long projectId) { Reads++; throw new InvalidOperationException("Server Project must not read demo repository"); }
    }
    private sealed class AccessHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            long id = long.Parse(request.RequestUri!.AbsolutePath.Split('/')[3]);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new ProjectAccessResponse(id, $"Project {id}", "OWNER", "ACTIVE")) });
        }
    }
}
