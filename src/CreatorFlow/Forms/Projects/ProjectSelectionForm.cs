using CreatorFlow.ApiClients;
using CreatorFlow.Controls;
using CreatorFlow.Forms.Invitations;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class ProjectSelectionForm : Form
{
    private readonly AuthApiFacade auth;
    private readonly ProjectApiFacade projects;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TableLayoutPanel columns = new();
    private readonly AuthBrandingPanel brandingPanel = new();
    private readonly Panel formArea = new();
    private readonly TableLayoutPanel formColumn = new();
    private readonly ProjectPickerControl picker;
    private readonly LinkLabel? inboxLink;
    private readonly LinkLabel logoutLink;
    private bool busy;
    private bool released;

    public event EventHandler? ProjectReady;

    public ProjectSelectionForm(AuthApiFacade auth, ProjectApiFacade projects, InvitationInboxService? invitationInbox = null)
    {
        this.auth = auth;
        this.projects = projects;

        Text = Ui.T("CreatorFlowSelectProject");
        Name = nameof(ProjectSelectionForm);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1120, 700);
        MinimumSize = new Size(480, 620);
        BackColor = UITheme.Neutral50;
        Font = UITheme.FontAuthBody;

        // 1. Cột 50/50 (tự ẩn brandingPanel khi nhúng trong AuthenticationHostForm)
        columns.ColumnCount = 2;
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        columns.RowCount = 1;
        columns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        columns.Dock = DockStyle.Fill;
        columns.Margin = Padding.Empty;

        formArea.BackColor = UITheme.Neutral50;
        formArea.Dock = DockStyle.Fill;
        formArea.Margin = Padding.Empty;

        // 2. Card 420px, padding 40px, bo 12px, nền #FFFFFF, viền 1px #E5E5E5
        formColumn.AutoSize = true;
        formColumn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        formColumn.BackColor = UITheme.White;
        formColumn.ColumnCount = 1;
        formColumn.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        formColumn.Padding = new Padding(40);
        formColumn.RowCount = 5;
        for (int i = 0; i < 5; i++) formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // HEADER (đứng yên)
        var titleLabel = new Label
        {
            Text = Ui.T("SelectProject2"),
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(-3, 0, 0, 8),
            Padding = Padding.Empty
        };

        string? userEmail = auth.Session.CurrentUser?.Email;
        string subtitleText = !string.IsNullOrWhiteSpace(userEmail)
            ? string.Format(Ui.T("ProjectSelectionForm_SignedInAs"), userEmail)
            : Ui.T("ChooseAWorkspaceToContinue");

        var subtitleLabel = new Label
        {
            Text = subtitleText,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 0, 0, 32),
            Padding = Padding.Empty
        };

        // DANH SÁCH (vùng duy nhất cuộn)
        picker = new ProjectPickerControl(projects)
        {
            Margin = Padding.Empty
        };

        // FOOTER (đứng yên): 24px -> đường kẻ 1px -> 16px -> hàng căn giữa "Lời mời của tôi" · "Đăng xuất"
        var divider = new Panel
        {
            Height = 1,
            BackColor = UITheme.Neutral200,
            Dock = DockStyle.Top,
            Margin = new Padding(0, 24, 0, 16)
        };

        var footerRow = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            Margin = Padding.Empty
        };

        var footerFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty,
            WrapContents = false
        };

        if (invitationInbox is not null)
        {
            inboxLink = new LinkLabel
            {
                Text = Ui.T("MyInvitations"),
                AutoSize = true,
                Margin = Padding.Empty,
                TabIndex = 100
            };
            UiTheme.StyleAuthLink(inboxLink, bold: false);
            inboxLink.LinkClicked += async (_, _) =>
            {
                if (busy || IsDisposed || !auth.Session.IsAuthenticated) return;
                SetLocked(true);
                long authGeneration = auth.Session.Generation;
                try
                {
                    using var dialog = new MyInvitationsDialog(invitationInbox);
                    Form? hostOwner = TopLevelControl as Form ?? this;
                    if (hostOwner.Icon is not null) dialog.Icon = hostOwner.Icon;
                    dialog.ShowDialog(hostOwner);
                    if (!IsDisposed && auth.Session.IsAuthenticated && authGeneration == auth.Session.Generation)
                        await picker.ReloadAsync();
                }
                finally { if (!IsDisposed) SetLocked(false); }
            };

            var sep = new Label
            {
                Text = "·",
                Font = UITheme.FontAuthBody,
                ForeColor = UITheme.Neutral400,
                AutoSize = true,
                Margin = new Padding(8, 0, 8, 0)
            };

            footerFlow.Controls.Add(inboxLink);
            footerFlow.Controls.Add(sep);
        }

        logoutLink = new LinkLabel
        {
            Text = Ui.T("SignOut"),
            AutoSize = true,
            Margin = Padding.Empty,
            TabIndex = 101
        };
        UiTheme.StyleAuthLink(logoutLink, bold: false);
        logoutLink.LinkClicked += (_, _) =>
        {
            if (busy || IsDisposed) return;
            SetLocked(true);
            auth.Logout();
        };

        footerFlow.Controls.Add(logoutLink);
        footerRow.Controls.Add(footerFlow);
        footerRow.SizeChanged += (_, _) =>
        {
            footerFlow.Left = Math.Max(0, (footerRow.ClientSize.Width - footerFlow.Width) / 2);
        };

        formColumn.Controls.Add(titleLabel, 0, 0);
        formColumn.Controls.Add(subtitleLabel, 0, 1);
        formColumn.Controls.Add(picker, 0, 2);
        formColumn.Controls.Add(divider, 0, 3);
        formColumn.Controls.Add(footerRow, 0, 4);

        formArea.Controls.Add(formColumn);
        columns.Controls.Add(brandingPanel, 0, 0);
        columns.Controls.Add(formArea, 1, 0);
        Controls.Add(columns);

        UiTheme.StyleAuthCard(formColumn);
        AuthenticationLayout.ConfigureResponsiveLayout(columns, brandingPanel, formArea, formColumn);

        picker.ContentHeightChanged += (_, _) => formColumn.PerformLayout();
        picker.SelectRequested += async id => await SelectAsync(id, true);
        picker.ProjectCreated += async created => await SelectAsync(created.ProjectId, false);
        Shown += (_, _) => BeginInvoke(new Action(async () => { if (!IsDisposed) await picker.ReloadAsync(); }));
    }

    private void SetLocked(bool locked)
    {
        busy = locked;
        picker.SetLocked(locked);
        if (inboxLink is not null) inboxLink.Enabled = !locked;
        logoutLink.Enabled = !locked;
    }

    private async Task SelectAsync(long id, bool confirmSelection)
    {
        if (busy || !auth.Session.IsAuthenticated || IsDisposed) return;
        busy = true;
        picker.SetOpeningProject(id);
        if (inboxLink is not null) inboxLink.Enabled = false;
        logoutLink.Enabled = false;

        long authGeneration = auth.Session.Generation, generation = projects.Context.Generation;
        bool Valid() => !IsDisposed && !lifetime.IsCancellationRequested && auth.Session.IsAuthenticated &&
            authGeneration == auth.Session.Generation && generation == projects.Context.Generation;
        try
        {
            var access = await projects.AccessAsync(id, lifetime.Token);
            if (!Valid()) return;
            if (confirmSelection)
            {
                using var dialog = new ProjectSwitchDialog(access.Name, true);
                if (dialog.ShowProjectDialog(this) != DialogResult.OK || !Valid()) return;
                var latest = await projects.AccessAsync(id, lifetime.Token);
                if (!Valid()) return;
                if (latest.Name != access.Name) { picker.ShowSelectionError(Ui.T("ProjectNameChangedSelectItAgainTo")); return; }
                access = latest;
            }
            projects.Context.Apply(access);
            ProjectReady?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException) when (IsDisposed || lifetime.IsCancellationRequested || !auth.Session.IsAuthenticated) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (Valid())
            {
                using var dialog = new ProjectModalForm(Ui.T("CannotOpenProject"), Ui.Error(error), Ui.T("Close"), 64, true);
                dialog.ShowProjectDialog(this);
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                busy = false;
                picker.SetOpeningProject(null);
                if (inboxLink is not null) inboxLink.Enabled = true;
                logoutLink.Enabled = true;
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !released)
        {
            released = true;
            lifetime.Cancel();
            lifetime.Dispose();
        }
        base.Dispose(disposing);
    }
}
