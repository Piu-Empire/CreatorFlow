using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Tab Thành viên inline: mọi member active (Owner/Manager/Creator) đều xem được danh sách,
/// chỉ Owner có nút đổi vai trò và gỡ thành viên. Wrapper ProjectMembersDialog dùng lại chính panel này.
/// </summary>
internal sealed class ProjectMembersPanel : ProjectSettingsCardPanel, IProjectSettingsTabPanel
{
    private readonly ProjectApiFacade projects;
    private CancellationTokenSource loadTokens = new();
    private readonly CancellationTokenSource mutationTokens = new();
    private CancellationToken parentToken;
    private long projectId;
    private int loadVersion;
    private int ownerCount;
    private bool canEdit = true;
    private bool mutating;
    private bool loadedOnce;
    private bool cacheInvalidated;
    private long loadedProjectId;
    private ProjectRole loadedRole;

    public event Action<string>? MessageRequested;
    public event Action? ContentChanged;

    public ProjectMembersPanel(ProjectApiFacade projects) : base("ProjectMembers")
    {
        this.projects = projects;
    }

    public bool IsLoadedFor(long id, ProjectRole role) =>
        loadedOnce && !cacheInvalidated && loadedProjectId == id && loadedRole == role;

    public void InvalidateCache() => cacheInvalidated = true;

    public void ClearContent()
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = new CancellationTokenSource();
        loadVersion++;
        loadedOnce = false;
        cacheInvalidated = false;
        loadedProjectId = 0;
        projectId = 0;
        ownerCount = 0;
        HeaderCount = -1;
        ClearRows();
    }

    public async Task LoadAsync(ProjectRole role, long id, CancellationToken token)
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = CancellationTokenSource.CreateLinkedTokenSource(token);
        CancellationToken loadToken = loadTokens.Token;
        parentToken = token;
        projectId = id;
        canEdit = role == ProjectRole.Owner;
        loadedOnce = false;
        loadedProjectId = id;
        loadedRole = role;

        BeginRowsUpdate();
        try
        {
            HeaderCount = -1;
            ClearRows();
            AddNoticeBannerRow(canEdit ? "OnlyOwnersCanChangeRolesAndRemove" : "SettingsMembersReadOnlyHint");
            AddTextRow("LoadingMembers");
        }
        finally
        {
            EndRowsUpdate();
        }
        ContentChanged?.Invoke();

        try
        {
            ProjectMembersResponse response = await projects.GetMembersAsync(id, loadToken);
            if (IsDisposed || loadToken.IsCancellationRequested || id != projectId) return;

            ownerCount = response.Members.Count(member => member.Role == "OWNER");
            BeginRowsUpdate();
            try
            {
                HeaderCount = response.Members.Count;
                ClearRows();
                AddNoticeBannerRow(canEdit ? "OnlyOwnersCanChangeRolesAndRemove" : "SettingsMembersReadOnlyHint", bottomGap: 12);
                var countLabel = new Label
                {
                    AutoSize = true,
                    Text = string.Format(Ui.T("ProjectMembersDialog_Members"), response.Members.Count),
                    Font = UITheme.FontAuthLabel,
                    ForeColor = UITheme.Neutral600,
                    BackColor = UITheme.White,
                    UseMnemonic = false
                };
                AddRow(countLabel, 8);
                if (response.Members.Count == 0) AddTextRow("NoActiveMembers");
                foreach (ProjectMemberResponse member in response.Members) AddMemberRow(member);
            }
            finally
            {
                EndRowsUpdate();
            }

            loadedOnce = true;
            cacheInvalidated = false;
            loadedProjectId = id;
            loadedRole = role;
            ContentChanged?.Invoke();
        }
        catch (OperationCanceledException) when (loadToken.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (IsDisposed || loadToken.IsCancellationRequested || id != projectId) return;
            loadedOnce = false;
            BeginRowsUpdate();
            try
            {
                HeaderCount = -1;
                ClearRows();
                AddNoticeBannerRow(canEdit ? "OnlyOwnersCanChangeRolesAndRemove" : "SettingsMembersReadOnlyHint", bottomGap: 12);
                var kind = ProjectSettingsErrorClassifier.Classify(error);
                AddTextRowText(ProjectSettingsErrorClassifier.Message(error, permissionKey: "OnlyTheOwnerCanManageProjectMembers"), UITheme.Danger);
                if (ProjectSettingsErrorClassifier.IsRetryable(kind)) AddRetryButton();
            }
            finally
            {
                EndRowsUpdate();
            }
            ContentChanged?.Invoke();
        }
    }

    private Label AddTextRowText(string text, Color color)
    {
        var label = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthBody,
            ForeColor = color,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = text,
            Margin = new Padding(0, 0, 0, S(4))
        };
        // Giữ nhãn lỗi trong danh sách nhãn wrap của lớp cha thông qua TrackLabel.
        TrackLabel(label, text);
        AddRow(label, 10);
        return label;
    }

    private void AddRetryButton()
    {
        var retry = new SettingsActionButton
        {
            Kind = SettingsButtonKind.Secondary,
            Text = Ui.T("Reload"),
            Height = S(36),
            AutoSize = false,
            Width = S(112),
            UseMnemonic = false
        };
        retry.Click += async (_, _) =>
        {
            if (IsDisposed || projectId <= 0 || mutating) return;
            ProjectRole role = projects.Context.Current is { } current && current.ProjectId == projectId
                ? current.Role
                : loadedRole;
            await LoadAsync(role, projectId, parentToken);
        };
        AddRow(retry, 0);
    }

    // Dùng trực tiếp từ wrapper ProjectMembersDialog và test layout không cần gọi API.
    internal void AddMember(ProjectMemberResponse member) => AddMemberRow(member);

    private int RemoveButtonWidth => Math.Max(S(48),
        TextRenderer.MeasureText(Ui.T("Remove"), UITheme.FontAuthBodySemibold, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + S(20));

    private void AddMemberRow(ProjectMemberResponse member)
    {
        bool lastOwner = member.Role == "OWNER" && ownerCount <= 1;
        int rowH = S(84);
        var row = new BufferedMemberPanel
        {
            Height = rowH,
            MinimumSize = new Size(0, rowH),
            BackColor = UITheme.White,
            AccessibleName = $"{member.DisplayName}, {RoleLabel(member.Role)}"
        };
        var layout = new BufferedMemberTable
        {
            Dock = DockStyle.Fill,
            ColumnCount = 8,
            RowCount = 1,
            BackColor = UITheme.White,
            Padding = new Padding(S(4), S(8), canEdit ? S(4) : 0, S(8)),
            Margin = Padding.Empty
        };
        int removeWidth = RemoveButtonWidth;
        int actionGap = S(8);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(44))); // avatar
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // identity
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, actionGap)); // khoảng cách identity -> vai trò
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, canEdit ? S(158) : S(132)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, canEdit ? actionGap : 0));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, canEdit ? S(102) : 0));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, canEdit ? actionGap : 0));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, canEdit ? removeWidth : 0));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var avatar = new BufferedMemberPanel { Size = new Size(S(40), S(40)), Anchor = AnchorStyles.None, BackColor = UITheme.White, Margin = Padding.Empty };
        string initials = GetInitials(member.DisplayName);
        avatar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(UITheme.White);
            UITheme.DrawAvatar(e.Graphics, initials, new Rectangle(0, 0, avatar.Width - 1, avatar.Height - 1),
                UITheme.Black, UITheme.White, UITheme.FontAuthBodySemibold);
        };

        var identity = new BufferedMemberTable
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UITheme.White,
            Margin = new Padding(S(10), 0, S(8), 0),
            Padding = Padding.Empty
        };
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
        identity.Controls.Add(new Label
        {
            Text = member.DisplayName, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthFeatureTitle, ForeColor = UITheme.AuthTextPrimary, AutoEllipsis = true, UseMnemonic = false, Margin = Padding.Empty
        }, 0, 0);
        identity.Controls.Add(new Label
        {
            Text = member.Email, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthFeatureSub, ForeColor = UITheme.AuthTextSecondary, AutoEllipsis = true, UseMnemonic = false, Margin = Padding.Empty
        }, 0, 1);
        identity.Controls.Add(new Label
        {
            Text = string.Format(Ui.T("MemberSinceLabel"), member.JoinedAt.ToLocalTime().ToString(Ui.DatePattern)),
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthError, ForeColor = UITheme.Neutral400, AutoEllipsis = true, UseMnemonic = false, Margin = Padding.Empty
        }, 0, 2);

        layout.Controls.Add(avatar, 0, 0);
        layout.Controls.Add(identity, 1, 0);

        if (canEdit)
        {
            var role = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                IntegralHeight = false,
                MaxDropDownItems = 3,
                Enabled = !lastOwner && !mutating,
                AccessibleName = string.Format(Ui.T("ProjectMembersDialog_RoleOf"), member.DisplayName)
            };
            foreach (string code in new[] { "OWNER", "MANAGER", "CREATOR" })
                role.Items.Add(new Ui.Choice(code, RoleLabel(code)));
            role.SelectedItem = role.Items.Cast<Ui.Choice>().FirstOrDefault(item => item.Code == member.Role);
            RoundedSurfacePanel roleSurface = WrapRoleCombo(role, S(158), S(40));

            var change = new ProjectActionButton
            {
                Text = Ui.T("ChangeRole"),
                Size = new Size(S(102), S(40)),
                Width = S(102),
                Anchor = AnchorStyles.None,
                Style = RoundButtonStyle.Secondary,
                Font = UITheme.FontAuthBodySemibold,
                Enabled = !mutating,
                Margin = Padding.Empty,
                AccessibleName = string.Format(Ui.T("ProjectMembersDialog_ChangeRoleFor"), member.DisplayName)
            };
            var remove = new ProjectActionButton
            {
                Text = Ui.T("Remove"),
                Size = new Size(removeWidth, S(40)),
                Width = removeWidth,
                Anchor = AnchorStyles.None,
                Style = RoundButtonStyle.DangerGhost,
                Font = UITheme.FontAuthBodySemibold,
                Enabled = !lastOwner && !mutating,
                Margin = Padding.Empty,
                AccessibleName = string.Format(Ui.T("ProjectMembersDialog_RemoveFromProject"), member.DisplayName)
            };
            change.Click += async (_, _) => await ChangeRoleAsync(member, (role.SelectedItem as Ui.Choice)?.Code);
            remove.Click += async (_, _) => await RemoveMemberAsync(member);

            layout.Controls.Add(roleSurface, 3, 0);
            layout.Controls.Add(change, 5, 0);
            layout.Controls.Add(remove, 7, 0);
        }
        else
        {
            var badge = new RoleBadge(RoleLabel(member.Role))
            {
                Anchor = AnchorStyles.Right,
                Margin = new Padding(0, S(4), 0, S(4)),
            };
            layout.Controls.Add(badge, 3, 0);
        }

        row.Controls.Add(layout);
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral100);
            e.Graphics.DrawLine(pen, S(4), row.Height - 1, row.Width - S(4), row.Height - 1);
        };
        AddRow(row, 0);
        if (!IsBatching)
        {
            layout.PerformLayout();
            ApplyLayout();
        }
    }

    private static string RoleLabel(string role) => role switch
    {
        "OWNER" => Ui.T("Owner"),
        "MANAGER" => Ui.T("Manager"),
        "CREATOR" => Ui.T("Creator"),
        _ => role
    };

    private static string GetInitials(string displayName)
    {
        string[] parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "??";
        if (parts.Length > 1) return string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[^1][0]));
        return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
    }

    private RoundedSurfacePanel WrapRoleCombo(ComboBox combo, int width, int height)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        var surface = new RoundedSurfacePanel
        {
            Size = new Size(width, height),
            Anchor = AnchorStyles.None,
            Margin = Padding.Empty,
            Radius = S(8),
            FillColor = combo.Enabled ? UITheme.White : UITheme.Neutral100,
            BackColor = UITheme.White,
            BorderColor = combo.Enabled ? UITheme.Neutral300 : UITheme.Neutral200,
            BorderWidth = 1f
        };
        surface.AttachSprintStyleCombo(clipHost, combo);

        bool focused = false;
        bool hovered = false;
        Color currentBorder = surface.BorderColor;
        Color targetBorder = surface.BorderColor;

        void UpdateVisual(bool animate)
        {
            if (surface.IsDisposed) return;
            surface.FillColor = combo.Enabled ? UITheme.White : UITheme.Neutral100;
            Color next = !combo.Enabled ? UITheme.Neutral200
                : focused ? UITheme.Neutral900
                : hovered ? UITheme.Neutral400
                : UITheme.Neutral300;
            surface.BorderWidth = combo.Enabled && focused ? 1.5f : 1f;
            if (!animate || !surface.IsHandleCreated)
            {
                currentBorder = targetBorder = next;
                surface.BorderColor = next;
                surface.Invalidate();
                return;
            }
            if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                Helpers.UiTheme.AnimateColor(surface, currentBorder, next, c =>
                {
                    currentBorder = c;
                    surface.BorderColor = c;
                }, 120);
            }
            else surface.Invalidate();
        }

        surface.MouseEnter += (_, _) => { hovered = true; UpdateVisual(true); };
        surface.MouseLeave += (_, _) =>
        {
            if (!surface.IsDisposed && surface.IsHandleCreated &&
                !surface.ClientRectangle.Contains(surface.PointToClient(Cursor.Position)))
            {
                hovered = false;
                UpdateVisual(true);
            }
        };
        combo.GotFocus += (_, _) => { focused = true; UpdateVisual(true); };
        combo.LostFocus += (_, _) => { focused = false; UpdateVisual(true); };
        combo.EnabledChanged += (_, _) => UpdateVisual(false);
        return surface;
    }

    private async Task ChangeRoleAsync(ProjectMemberResponse member, string? role)
    {
        if (!canEdit || mutating) return;
        if (string.IsNullOrWhiteSpace(role) || string.Equals(role, member.Role, StringComparison.OrdinalIgnoreCase))
        {
            MessageRequested?.Invoke(Ui.T("NoChanges"));
            return;
        }
        await MutateAsync(async token => await projects.UpdateMemberRoleAsync(projectId, member.UserId, role, token),
            string.Format(Ui.T("ProjectMembersDialog_ChangedRoleForTo"), member.DisplayName, RoleLabel(role)));
    }

    private async Task RemoveMemberAsync(ProjectMemberResponse member)
    {
        if (!canEdit || mutating) return;
        if (MessageBox.Show(this, string.Format(Ui.T("ProjectMembersDialog_RemoveFromThisProjectThey"), member.DisplayName),
                Ui.T("RemoveMember"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        if (mutating) return;
        long targetProject = projectId;
        await MutateAsync(async token => await projects.RemoveMemberAsync(targetProject, member.UserId, token),
            string.Format(Ui.T("ProjectMembersDialog_RemovedFromProject"), member.DisplayName));
    }

    private async Task MutateAsync(Func<CancellationToken, Task<ProjectMemberMutationResponse>> operation, string successMessage)
    {
        if (!canEdit || mutating || IsDisposed || projectId <= 0) return;
        long targetProject = projectId;
        long generation = projects.Context.Generation;
        int version = loadVersion;
        mutating = true;
        Rows.Enabled = false;
        MessageRequested?.Invoke(Ui.T("SavingChanges"));
        try
        {
            await operation(mutationTokens.Token);
            if (IsDisposed || mutationTokens.IsCancellationRequested) return;
            if (targetProject != projectId || generation != projects.Context.Generation || version != loadVersion)
            {
                InvalidateCache();
                return;
            }

            await projects.RevalidateAsync(mutationTokens.Token);
            if (IsDisposed || mutationTokens.IsCancellationRequested) return;
            if (generation != projects.Context.Generation)
            {
                // Context.Changed đã được phát (đổi quyền/đổi tên) -> host tự làm mới cache và panel.
                InvalidateCache();
                return;
            }
            if (projects.Context.Current is not { } current || current.ProjectId != targetProject)
            {
                ClearContent();
                AddTextRowText(Ui.T("NoAccess"), UITheme.Danger);
                ApplyLayout();
                ContentChanged?.Invoke();
                return;
            }

            await LoadAsync(current.Role, targetProject, parentToken);
            MessageRequested?.Invoke(successMessage);
        }
        catch (OperationCanceledException) when (mutationTokens.IsCancellationRequested || IsDisposed) { }
        catch (Exception error) when (error is ApiException or ApiBusinessException)
        {
            if (IsDisposed || targetProject != projectId) return;
            // Không coi lỗi/cancel là chưa thực hiện mutation: đọc lại danh sách từ backend để đối soát.
            ProjectRole role = projects.Context.Current is { } ctx && ctx.ProjectId == targetProject ? ctx.Role : loadedRole;
            canEdit = role == ProjectRole.Owner;
            await LoadAsync(role, targetProject, parentToken);
            if (!IsDisposed)
                MessageRequested?.Invoke(ProjectSettingsErrorClassifier.Message(error, permissionKey: "OnlyTheOwnerCanManageProjectMembers"));
        }
        finally
        {
            mutating = false;
            if (!IsDisposed) Rows.Enabled = true;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            loadTokens.Cancel();
            loadTokens.Dispose();
            mutationTokens.Cancel();
            mutationTokens.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class RoleBadge : Control
    {
        public RoleBadge(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            Font = UITheme.FontAuthLabel;
            ForeColor = UITheme.Neutral600;
            BackColor = UITheme.White;
            TabStop = false;
            AccessibleName = text;
            Text = text;
            UpdateMetrics();
        }

        private int S(int px) => (int)Math.Round(px * DeviceDpi / 96f);

        private void UpdateMetrics()
        {
            int textW = TextRenderer.MeasureText(Text, Font, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            Size = new Size(Math.Max(S(40), textW + S(20)), S(24));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateMetrics();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            UpdateMetrics();
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            UpdateMetrics();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent?.BackColor ?? UITheme.White);

            var pill = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(pill, S(6));
            using var fill = new SolidBrush(UITheme.Neutral100);
            g.FillPath(fill, path);
            TextRenderer.DrawText(g, Text, Font, pill, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    private sealed class BufferedMemberPanel : Panel
    {
        public BufferedMemberPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }

    private sealed class BufferedMemberTable : TableLayoutPanel
    {
        public BufferedMemberTable()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }
}
