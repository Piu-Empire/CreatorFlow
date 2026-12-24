using System.Drawing.Drawing2D;
using System.Net;
using CreatorFlow.ApiClients;
using CreatorFlow.Contracts.Projects;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

/// <summary>Owner view for the active members of one Project and their project-scoped roles.</summary>
public sealed partial class ProjectMembersDialog : Form
{
    private readonly ProjectApiFacade projects;
    private readonly long projectId;
    private readonly CancellationTokenSource lifetime = new();
    private readonly ToolTip toolTip = new();
    private int ownerCount;
    private int sequence;
    private bool released;
    private int membersScrollOffset;

    public ProjectMembersDialog(ProjectApiFacade projects, long projectId, string projectName)
    {
        this.projects = projects;
        this.projectId = projectId;
        InitializeComponent();
        Font = UITheme.FontBody;
        BackColor = UITheme.White;

        string displayName = string.IsNullOrWhiteSpace(projectName) ? $"#{projectId}" : projectName;
        projectLabel.Text = string.Format(Ui.T("ProjectMembersDialog_ManageMemberRolesIn"), displayName);

        membersScrollBar.ScrollRequested += ScrollMembers;
        WireMemberScroll(listHost);
        ApplyMonochromeEditorialLayout();
        AccessibleName = Text;

        reload.Click += async (_, _) => await LoadMembersAsync();
        close.Click += (_, _) => Close();
        Shown += async (_, _) => await LoadMembersAsync();
        FormClosed += (_, _) => lifetime.Cancel();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);
    private int RemoveButtonWidth => Math.Max(S(48),
        TextRenderer.MeasureText(Ui.T("Remove"), UITheme.FontAuthBodySemibold, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + S(20));

    // ------------------------------------------------------------------ bố cục Monochrome Editorial

    private void ApplyMonochromeEditorialLayout()
    {
        if (IsDisposed) return;
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowProjectMembers");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(548) + RemoveButtonWidth;
        int rowGap = S(16);
        int rowH = S(80);

        // 1. Header: tiêu đề + dòng phụ + đường kẻ phân tách
        headingLabel.Font = UITheme.FontAuthTitle;
        headingLabel.ForeColor = UITheme.AuthTextPrimary;
        headingLabel.AutoSize = true;
        headingLabel.UseMnemonic = false;
        headingLabel.Text = Ui.T("ProjectMembers");
        headingLabel.Location = new Point(padX - S(2), padTop);
        Size hdrSz = TextRenderer.MeasureText(headingLabel.Text, headingLabel.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        projectLabel.Font = UITheme.FontAuthBody;
        projectLabel.ForeColor = UITheme.AuthTextSecondary;
        projectLabel.UseMnemonic = false;
        projectLabel.AutoSize = false;
        projectLabel.AutoEllipsis = true;
        int subH = TextRenderer.MeasureText("Ag", UITheme.FontAuthBody, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        projectLabel.SetBounds(padX, padTop + hdrSz.Height + S(4), innerW, subH);

        int y = projectLabel.Bottom + S(16);
        headerDivider.BackColor = UITheme.Neutral200;
        headerDivider.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        // 2. Ghi chú quyền Owner: khung trung tính, icon shield vector
        int noticeH = S(44);
        noticePanel.BackColor = UITheme.White;
        noticePanel.SetBounds(padX, y, innerW, noticeH);
        SetRoundedRegion(noticePanel, S(8));
        noticeText.BackColor = UITheme.Neutral50;
        noticeText.Font = UITheme.FontAuthError;
        noticeText.ForeColor = UITheme.Neutral600;
        noticeText.TextAlign = ContentAlignment.MiddleLeft;
        noticeText.UseMnemonic = false;
        noticeText.SetBounds(S(44), 1, innerW - S(44) - S(15), noticeH - 2);
        y += noticeH + rowGap;

        // 3. Nhãn nhóm + danh sách thành viên
        listLabel.Font = UITheme.FontAuthLabel;
        listLabel.ForeColor = UITheme.Neutral600;
        listLabel.AutoSize = true;
        listLabel.UseMnemonic = false;
        listLabel.Text = string.Format(Ui.T("ProjectMembersDialog_Members"), members.RowCount);
        int labelH = TextRenderer.MeasureText("Ag", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        listLabel.Location = new Point(padX, y);
        y += labelH + S(8);

        int rowCount = members.RowCount;
        int visibleRows = Math.Clamp(rowCount, 2, 4);
        int listH = visibleRows * rowH;
        listHost.BackColor = UITheme.White;
        listHost.SetBounds(padX, y, innerW, listH);
        SetRoundedRegion(listHost, S(8));
        listViewport.BackColor = UITheme.White;
        listViewport.SetBounds(1, 1, innerW - 2, listH - 2);
        SetRoundedRegion(listViewport, Math.Max(1, S(8) - 1));

        int viewW = listViewport.Width;
        int viewH = listViewport.Height;
        int contentW = Math.Max(1, viewW - S(14));
        int contentH = Math.Max(1, rowCount * rowH);
        int maxScroll = Math.Max(0, contentH - viewH);
        membersScrollOffset = Math.Clamp(membersScrollOffset, 0, maxScroll);
        members.SetBounds(0, -membersScrollOffset, contentW, contentH);
        membersScrollBar.SetBounds(viewW - S(13), S(4), S(12), Math.Max(0, viewH - S(8)));
        membersScrollBar.UpdateMetrics(contentH, viewH, membersScrollOffset);
        membersScrollBar.BringToFront();
        y += listH + rowGap;

        // 4. Vùng thông báo cố định + footer
        message.Font = UITheme.FontAuthError;
        message.ForeColor = UITheme.Neutral600;
        message.UseMnemonic = false;
        message.AutoEllipsis = true;
        message.AutoSize = false;
        message.TextAlign = ContentAlignment.MiddleLeft;
        message.SetBounds(padX, y, innerW, S(18));
        y += S(18) + S(12);

        footerDivider.BackColor = UITheme.Neutral200;
        footerDivider.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        int btnH = S(40);
        int btnW = S(100);
        reload.Style = RoundButtonStyle.Secondary;
        reload.Font = UITheme.FontAuthBodySemibold;
        reload.Size = new Size(btnW, btnH);
        close.Style = RoundButtonStyle.Primary;
        close.Font = UITheme.FontAuthBodySemibold;
        close.Size = new Size(btnW, btnH);
        close.Location = new Point(padX + innerW - close.Width, y);
        reload.Location = new Point(close.Left - S(12) - reload.Width, y);
        y += btnH + padTop;

        ClientSize = new Size(padX * 2 + innerW, y);
        ResumeLayout(true);
        PerformLayout();
        Invalidate(true);
    }

    // ------------------------------------------------------------------ tải danh sách

    private bool IsCurrent(int version, long generation) => !IsDisposed && !lifetime.IsCancellationRequested &&
        version == sequence && generation == projects.Context.Generation && projects.Context.Current?.ProjectId == projectId;

    private async Task LoadMembersAsync()
    {
        int version = ++sequence;
        long generation = projects.Context.Generation;
        SetBusy(true);
        SetMessage(Ui.T("LoadingMembers"));
        try
        {
            ProjectMembersResponse response = await projects.GetMembersAsync(projectId, lifetime.Token);
            if (!IsCurrent(version, generation)) return;
            ownerCount = response.Members.Count(member => member.Role == "OWNER");
            ClearMembers();
            foreach (ProjectMemberResponse member in response.Members) AddMember(member);
            ApplyMonochromeEditorialLayout();
            SetMessage(response.Members.Count == 0 ? Ui.T("NoActiveMembers") : null);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || IsDisposed) { }
        catch (ApiBusinessException error)
        {
            if (IsCurrent(version, generation))
            {
                SetMessage(error.StatusCode == HttpStatusCode.Forbidden
                    ? Ui.T("OnlyTheOwnerCanManageProjectMembers")
                    : Ui.Error(error), UITheme.Danger);
                ClearMembers();
                ApplyMonochromeEditorialLayout();
            }
        }
        catch (ApiException error)
        {
            if (IsCurrent(version, generation)) SetMessage(Ui.Error(error), UITheme.Danger);
        }
        finally
        {
            if (IsCurrent(version, generation)) SetBusy(false);
        }
    }

    private static string RoleLabel(string role) => role switch
    {
        "OWNER" => Ui.T("Owner"),
        "MANAGER" => Ui.T("Manager"),
        "CREATOR" => Ui.T("Creator"),
        _ => role
    };

    private void AddMember(ProjectMemberResponse member)
    {
        bool lastOwner = member.Role == "OWNER" && ownerCount <= 1;
        int rowH = S(80);
        var row = new Panel
        {
            Dock = DockStyle.Top,
            Height = rowH,
            BackColor = UITheme.White,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AccessibleName = $"{member.DisplayName}, {RoleLabel(member.Role)}",
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = UITheme.White,
            Padding = new Padding(S(12), S(8), S(12), S(8)),
            Margin = Padding.Empty,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(40)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(164)));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(102)));
        int removeWidth = RemoveButtonWidth;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, removeWidth));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var avatar = new Panel
        {
            Size = new Size(S(40), S(40)),
            Anchor = AnchorStyles.None,
            BackColor = UITheme.White,
            Margin = Padding.Empty,
            AccessibleName = string.Format(Ui.T("ProjectMembersDialog_AvatarFor"), member.DisplayName),
        };
        string initials = GetInitials(member.DisplayName);
        avatar.Paint += (_, e) =>
        {
            e.Graphics.Clear(UITheme.White);
            UITheme.DrawAvatar(e.Graphics, initials, new Rectangle(0, 0, avatar.Width - 1, avatar.Height - 1),
                UITheme.Black, UITheme.White, UITheme.FontAuthBodySemibold);
        };

        var identity = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UITheme.White,
            Margin = new Padding(S(12), 0, S(10), 0),
            Padding = Padding.Empty,
        };
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(24)));
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
        identity.RowStyles.Add(new RowStyle(SizeType.Absolute, S(20)));
        identity.Controls.Add(new Label
        {
            Text = member.DisplayName,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthFeatureTitle,
            ForeColor = UITheme.AuthTextPrimary,
            AutoEllipsis = true,
            UseMnemonic = false,
            Margin = Padding.Empty,
        }, 0, 0);
        identity.Controls.Add(new Label
        {
            Text = member.Email,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthFeatureSub,
            ForeColor = UITheme.AuthTextSecondary,
            AutoEllipsis = true,
            UseMnemonic = false,
            Margin = Padding.Empty,
        }, 0, 1);
        identity.Controls.Add(new Label
        {
            Text = string.Format(Ui.T("MemberSinceLabel"), member.JoinedAt.ToLocalTime().ToString(Ui.DatePattern)),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral400,
            AutoEllipsis = true,
            UseMnemonic = false,
            Margin = Padding.Empty,
        }, 0, 2);

        var role = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            IntegralHeight = false,
            MaxDropDownItems = 3,
            AccessibleName = string.Format(Ui.T("ProjectMembersDialog_RoleOf"), member.DisplayName),
        };
        foreach (string code in new[] { "OWNER", "MANAGER", "CREATOR" })
            role.Items.Add(new Ui.Choice(code, RoleLabel(code)));
        role.SelectedItem = role.Items.Cast<Ui.Choice>().FirstOrDefault(item => item.Code == member.Role);
        role.Enabled = !lastOwner;
        RoundedSurfacePanel roleSurface = WrapRoleCombo(role, S(158), S(40));

        var change = new ProjectActionButton
        {
            Text = Ui.T("ChangeRole"),
            Size = new Size(S(96), S(40)),
            Anchor = AnchorStyles.None,
            Style = RoundButtonStyle.Primary,
            Font = UITheme.FontAuthBodySemibold,
            Margin = Padding.Empty,
            AccessibleName = string.Format(Ui.T("ProjectMembersDialog_ChangeRoleFor"), member.DisplayName),
        };
        var remove = new ProjectActionButton
        {
            Text = Ui.T("Remove"),
            Size = new Size(removeWidth, S(40)),
            Anchor = AnchorStyles.None,
            Style = RoundButtonStyle.DangerGhost,
            Font = UITheme.FontAuthBodySemibold,
            Enabled = !lastOwner,
            Margin = Padding.Empty,
            AccessibleName = string.Format(Ui.T("ProjectMembersDialog_RemoveFromProject"), member.DisplayName),
        };

        // Keep the action visible and clickable even before a selection changes. The click handler
        // explains that there is nothing to save when the selected role is still the current role.
        change.Click += async (_, _) => await ChangeRoleAsync(member, (role.SelectedItem as Ui.Choice)?.Code);
        remove.Click += async (_, _) => await RemoveMemberAsync(member);
        if (lastOwner)
        {
            toolTip.SetToolTip(roleSurface, Ui.T("CannotChangeTheLastOwnerSRole"));
            toolTip.SetToolTip(remove, Ui.T("CannotRemoveTheLastOwner"));
        }

        layout.Controls.Add(avatar, 0, 0);
        layout.Controls.Add(identity, 1, 0);
        layout.Controls.Add(roleSurface, 2, 0);
        layout.Controls.Add(change, 3, 0);
        layout.Controls.Add(remove, 4, 0);
        row.Controls.Add(layout);
        row.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral100);
            e.Graphics.DrawLine(pen, S(12), row.Height - 1, row.Width - S(12), row.Height - 1);
        };

        int rowIndex = members.RowCount;
        members.RowStyles.Add(new RowStyle(SizeType.Absolute, rowH));
        members.RowCount = rowIndex + 1;
        members.Controls.Add(row, 0, rowIndex);
    }

    private void ClearMembers()
    {
        foreach (Control child in members.Controls.Cast<Control>().ToArray())
        {
            members.Controls.Remove(child);
            child.Dispose();
        }
        members.RowStyles.Clear();
        members.RowCount = 0;
        members.Height = 1;
        membersScrollOffset = 0;
    }

    // ------------------------------------------------------------------ cuộn danh sách riêng

    private void WireMemberScroll(Control control)
    {
        control.MouseWheel += MembersMouseWheel;
        control.MouseEnter += (_, _) => UpdateMembersScrollHover();
        control.MouseMove += (_, _) => UpdateMembersScrollHover();
        control.MouseLeave += (_, _) => UpdateMembersScrollHover();
        control.Enter += (_, _) => EnsureMemberVisible(control);
        control.ControlAdded += (_, e) => { if (e.Control is { } child) WireMemberScroll(child); };
        foreach (Control child in control.Controls) WireMemberScroll(child);
    }

    private void MembersMouseWheel(object? sender, MouseEventArgs e)
    {
        if (IsDisposed || e.Delta == 0) return;
        int lines = SystemInformation.MouseWheelScrollLines;
        if (lines <= 0) lines = 3;
        int step = Math.Max(S(48), S(18) * lines);
        ScrollMembers(membersScrollOffset - (int)Math.Round(e.Delta / 120.0 * step));
        UpdateMembersScrollHover();
    }

    private void UpdateMembersScrollHover()
    {
        if (IsDisposed || membersScrollBar is null || !listHost.IsHandleCreated) return;
        bool inside = listHost.ClientRectangle.Contains(listHost.PointToClient(Cursor.Position));
        membersScrollBar.SetHostHovered(inside);
    }

    private void ScrollMembers(int value)
    {
        if (IsDisposed || listViewport is null || members is null) return;
        int viewH = listViewport.Height;
        int contentH = Math.Max(1, members.RowCount * S(80));
        int max = Math.Max(0, contentH - viewH);
        int next = Math.Clamp(value, 0, max);
        if (next != membersScrollOffset)
        {
            membersScrollOffset = next;
            if (members.Top != -next) members.Top = -next;
        }
        membersScrollBar.UpdateMetrics(contentH, viewH, membersScrollOffset);
    }

    private void EnsureMemberVisible(Control control)
    {
        if (IsDisposed || listViewport.Height <= 0) return;
        int y = 0;
        Control? current = control;
        // ComboBox nằm trong clipHost ẩn (-2000,-2000) của RoundedSurfacePanel; neo theo surface hiển thị.
        if (current is ComboBox && current.Parent?.Parent is RoundedSurfacePanel surface)
            current = surface;
        while (current is not null && current != members)
        {
            y += current.Top;
            current = current.Parent;
        }
        if (current != members) return;
        int bottom = y + control.Height;
        int pad = S(4);
        if (y - membersScrollOffset < 0) ScrollMembers(y - pad);
        else if (bottom - membersScrollOffset > listViewport.Height) ScrollMembers(bottom - listViewport.Height + pad);
    }

    private RoundedSurfacePanel WrapRoleCombo(ComboBox combo, int width, int height)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        int tabIndex = combo.TabIndex;
        combo.TabIndex = 0;

        var surface = new RoundedSurfacePanel
        {
            Size = new Size(width, height),
            TabIndex = tabIndex,
            Anchor = AnchorStyles.None,
            Margin = Padding.Empty,
            Radius = S(8),
        };
        surface.AttachSprintStyleCombo(clipHost, combo);
        surface.FillColor = UITheme.White;
        surface.BackColor = UITheme.White;
        surface.Radius = S(8);
        surface.BorderColor = UITheme.Neutral300;
        surface.BorderWidth = 1f;

        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

        Color ResolveBorderColor()
        {
            if (!combo.Enabled) return UITheme.Neutral200;
            if (focused && ShowFocusCues) return UITheme.Neutral900;
            if (hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        void UpdateVisual(bool animate)
        {
            Color fill = combo.Enabled ? UITheme.White : UITheme.Neutral100;
            if (surface.FillColor != fill) surface.FillColor = fill;

            Color next = ResolveBorderColor();
            if (!animate || !surface.IsHandleCreated)
            {
                targetBorder = next;
                currentBorder = next;
                surface.BorderColor = next;
                surface.BorderWidth = combo.Enabled && focused && ShowFocusCues ? 1.5f : 1f;
                surface.Invalidate();
                return;
            }

            surface.BorderWidth = combo.Enabled && focused && ShowFocusCues ? 1.5f : 1f;
            if (next.ToArgb() != targetBorder.ToArgb())
            {
                targetBorder = next;
                UiTheme.AnimateColor(surface, currentBorder, next, c =>
                {
                    currentBorder = c;
                    surface.BorderColor = c;
                }, 120);
            }
            else
            {
                surface.Invalidate();
            }
        }

        void CheckHoverLeave()
        {
            if (surface.IsDisposed) return;
            bool inside = surface.IsHandleCreated && surface.ClientRectangle.Contains(surface.PointToClient(Cursor.Position));
            if (!inside && hovered)
            {
                hovered = false;
                UpdateVisual(animate: true);
            }
        }

        surface.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        surface.MouseLeave += (_, _) => CheckHoverLeave();
        combo.MouseEnter += (_, _) => { if (!hovered) { hovered = true; UpdateVisual(animate: true); } };
        combo.MouseLeave += (_, _) => CheckHoverLeave();
        combo.GotFocus += (_, _) => { focused = true; UpdateVisual(animate: true); };
        combo.LostFocus += (_, _) => { focused = false; UpdateVisual(animate: true); };
        combo.EnabledChanged += (_, _) =>
        {
            surface.Cursor = combo.Enabled ? Cursors.Hand : Cursors.Default;
            UpdateVisual(animate: false);
        };

        surface.Cursor = combo.Enabled ? Cursors.Hand : Cursors.Default;
        UpdateVisual(animate: false);
        return surface;
    }

    // ------------------------------------------------------------------ thay đổi vai trò / gỡ

    private async Task ChangeRoleAsync(ProjectMemberResponse member, string? role)
    {
        if (string.IsNullOrWhiteSpace(role) || string.Equals(role, member.Role, StringComparison.OrdinalIgnoreCase))
        {
            string noChanges = Ui.T("NoChanges");
            SetMessage(noChanges, Color.FromArgb(180, 83, 9));
            MessageBox.Show(this, noChanges, Ui.T("ChangeRole"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        await MutateAsync(async token => await projects.UpdateMemberRoleAsync(projectId, member.UserId, role, token),
            string.Format(Ui.T("ProjectMembersDialog_ChangedRoleForTo"), member.DisplayName, RoleLabel(role)));
    }

    private async Task RemoveMemberAsync(ProjectMemberResponse member)
    {
        if (MessageBox.Show(this, string.Format(Ui.T("ProjectMembersDialog_RemoveFromThisProjectThey"), member.DisplayName),
                Ui.T("RemoveMember"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        await MutateAsync(async token => await projects.RemoveMemberAsync(projectId, member.UserId, token),
            string.Format(Ui.T("ProjectMembersDialog_RemovedFromProject"), member.DisplayName));
    }

    private async Task MutateAsync(Func<CancellationToken, Task<ProjectMemberMutationResponse>> operation, string successMessage)
    {
        if (lifetime.IsCancellationRequested || projects.Context.Current?.ProjectId != projectId) return;
        int version = ++sequence;
        long generation = projects.Context.Generation;
        bool sent = false;
        SetBusy(true);
        SetMessage(Ui.T("SavingChanges"));
        try
        {
            sent = true;
            await operation(lifetime.Token);
            if (!IsCurrent(version, generation)) return;

            await projects.RevalidateAsync(lifetime.Token);
            if (IsDisposed || lifetime.IsCancellationRequested) return;
            if (projects.Context.Current is not { Role: ProjectRole.Owner } current || current.ProjectId != projectId)
            {
                Close();
                return;
            }

            await LoadMembersAsync();
            if (!IsDisposed) SetMessage(successMessage, UITheme.Success);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested || IsDisposed) { }
        catch (ApiBusinessException error)
        {
            if (IsDisposed) return;
            if (sent && ((int)error.StatusCode >= 500 || error.StatusCode == HttpStatusCode.Conflict))
            {
                await LoadMembersAsync();
                if (!IsDisposed) SetMessage(Ui.Error(error), UITheme.Danger);
            }
            else SetMessage(Ui.Error(error), UITheme.Danger);
        }
        catch (ApiException error)
        {
            if (IsDisposed) return;
            SetMessage(Ui.T("CheckStatus"), Color.FromArgb(180, 83, 9));
            if (sent) await LoadMembersAsync();
            if (!IsDisposed) SetMessage(Ui.Error(error) + Ui.T("ListRefreshed"), UITheme.Danger);
        }
        finally
        {
            if (!IsDisposed && !lifetime.IsCancellationRequested) SetBusy(false);
        }
    }

    private void SetBusy(bool busy)
    {
        reload.Enabled = !busy;
        close.Enabled = !busy;
        members.Enabled = !busy;
        UseWaitCursor = busy;
    }

    private void SetMessage(string? text, Color? color = null)
    {
        message.Text = text ?? string.Empty;
        message.Visible = !string.IsNullOrWhiteSpace(text);
        message.ForeColor = color ?? UITheme.Neutral600;
    }

    private void NoticePanel_Paint(object? sender, PaintEventArgs e)
    {
        if (noticePanel.Width <= 2 || noticePanel.Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(UITheme.White);

        var rect = new Rectangle(0, 0, noticePanel.Width - 1, noticePanel.Height - 1);
        using (var path = UITheme.CreateRoundedRectanglePath(rect, S(8)))
        using (var fill = new SolidBrush(UITheme.Neutral50))
        using (var pen = new Pen(UITheme.Neutral200, 1f))
        {
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }

        int iconSize = S(18);
        UIIcons.Shield(g, new Rectangle(S(16), (noticePanel.Height - iconSize) / 2, iconSize, iconSize),
            UITheme.Neutral700);
    }

    private void ListHost_Paint(object? sender, PaintEventArgs e)
    {
        if (listHost.Width <= 2 || listHost.Height <= 2) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(UITheme.White);
        using var path = UITheme.CreateRoundedRectanglePath(
            new Rectangle(0, 0, listHost.Width - 1, listHost.Height - 1), S(8));
        using var pen = new Pen(UITheme.Neutral200, 1f);
        g.DrawPath(pen, path);
    }

    private static void SetRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0) return;
        using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, control.Width, control.Height), radius);
        Region? previous = control.Region;
        control.Region = new Region(path);
        previous?.Dispose();
    }

    private static string GetInitials(string displayName)
    {
        string[] parts = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "??";
        if (parts.Length > 1) return string.Concat(char.ToUpperInvariant(parts[0][0]), char.ToUpperInvariant(parts[^1][0]));
        return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !released)
        {
            released = true;
            lifetime.Cancel();
            lifetime.Dispose();
            toolTip.Dispose();
        }
        base.Dispose(disposing);
    }
}
