using System.Drawing.Drawing2D;
using System.Net.Mail;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Tab LờI mờI inline: chỉ Owner gọi API lịch sử lờI mờI và gửi mờI; non-owner thấy giải thích rõ lý do,
/// không gọi endpoint chỉ-Owner (tránh 403 làm lỗi phiên). Backend null hiển thị trạng thái dịch vụ không khả dụng.
/// </summary>
internal sealed class ProjectInvitationsPanel : ProjectSettingsCardPanel, IProjectSettingsTabPanel
{
    private enum MessageKind { Info, Success, Error }

    private readonly IInvitationBackend? service;
    private CancellationTokenSource loadTokens = new();
    private long projectId;
    private int loadVersion;
    private bool isOwner = true;
    private bool canInvite = true;
    private bool mutating;
    private bool loadedOnce;
    private bool cacheInvalidated;
    private long loadedProjectId;
    private ProjectRole loadedRole;

    private TextBox? txtEmail;
    private Panel? emailBorder;
    private ComboBox? cboRole;
    private ProjectActionButton? btnInvite;
    private Label? formMessage;
    private Label? listTitle;
    private Panel? listHost;
    private ListView? lvInvitations;
    private ImageList? rowHeightImages;
    private bool disposingState;
    private bool fittingListHeight;
    private int desiredListHeight = 200;

    public event Action<string>? MessageRequested;
    public event Action? ContentChanged;

    public ProjectInvitationsPanel(IInvitationBackend? service) : base("Invitations")
    {
        this.service = service;
        Body.Resize += (_, _) => FitListHeight();
    }

    protected override int MeasureRowsHeight(int rowsW)
    {
        int measured = base.MeasureRowsHeight(rowsW);
        if (listHost is { IsDisposed: false } && listHost.Height != desiredListHeight)
            measured += desiredListHeight - listHost.Height;
        return measured;
    }

    private void FitListHeight()
    {
        if (fittingListHeight || disposingState || IsDisposed || !Visible || listHost is null || listHost.IsDisposed ||
            Rows is null || Rows.IsDisposed || Body is null || Body.IsDisposed) return;
        if (Rows.Width <= S(4) || Body.ClientSize.Height <= S(40) || !Rows.Controls.Contains(listHost)) return;
        int fullHeight = Rows.GetPreferredSize(new Size(Rows.Width, 0)).Height;
        int others = fullHeight - listHost.Height - listHost.Margin.Vertical;
        int available = Body.ClientSize.Height - others;
        int desired = available >= desiredListHeight ? available : Math.Max(S(140), desiredListHeight);
        if (listHost.Height == desired) return;
        fittingListHeight = true;
        try
        {
            listHost.Height = desired;
        }
        finally
        {
            fittingListHeight = false;
        }
    }

    // Chỉ wrapper InviteMemberDialog dùng để dựng sẵn form khi chưa chạy LoadAsync (test layout / Designer).
    internal void EnsureOwnerFormForStandalone()
    {
        if (IsDisposed || lvInvitations is not null) return;
        isOwner = true;
        ClearRows();
        BuildOwnerForm();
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
        HeaderCount = -1;
        ClearRows();
    }

    public async Task LoadAsync(ProjectRole role, long id, CancellationToken token)
    {
        loadTokens.Cancel();
        loadTokens.Dispose();
        loadTokens = CancellationTokenSource.CreateLinkedTokenSource(token);
        CancellationToken loadToken = loadTokens.Token;
        projectId = id;
        isOwner = role == ProjectRole.Owner;
        canInvite = isOwner && service is not null;
        int version = ++loadVersion;
        loadedProjectId = id;
        loadedRole = role;

        BeginRowsUpdate();
        try
        {
            HeaderCount = -1;
            ClearRows();
            if (!isOwner)
            {
                // Non-owner không gọi GetInvitations: hiển thị rõ lý do tab chưa dùng được cho vai trò này.
                AddTextRow("SettingsInvitationsOwnerOnlyReason", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 0);
                loadedOnce = true;
                cacheInvalidated = false;
            }
            else
            {
                BuildOwnerForm();
                SetFormEnabled(false);
                ShowMessage(Ui.T("LoadingInvitations2"), MessageKind.Info);
                if (service is null)
                {
                    ShowUnavailable();
                    loadedOnce = true;
                    cacheInvalidated = false;
                }
            }
        }
        finally
        {
            EndRowsUpdate();
        }

        if (!isOwner || service is null)
        {
            ContentChanged?.Invoke();
            return;
        }

        try
        {
            var invitations = await Task.Run(() => service.GetInvitations(id));
            if (IsDisposed || loadToken.IsCancellationRequested || version != loadVersion || id != projectId || !isOwner) return;
            PopulateInvitations(invitations);
            ShowMessage(null, MessageKind.Info);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!IsCurrentLoad(version, id)) return;
            canInvite = false;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (InvalidOperationException)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.T("SettingsInvitationsLoadFailed"), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!IsCurrentLoad(version, id)) return;
            ShowMessage(Ui.T("CouldNotLoadInvitations") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (IsCurrentLoad(version, id))
            {
                SetFormEnabled(canInvite && service is not null);
                loadedOnce = true;
                cacheInvalidated = false;
                ApplyLayout();
                ContentChanged?.Invoke();
            }
        }
    }

    private bool IsCurrentLoad(int version, long id) =>
        !IsDisposed && version == loadVersion && id == projectId && isOwner;

    private void ShowUnavailable()
    {
        AddTextRow("SettingsInvitationsUnavailable", UITheme.Danger);
        if (lvInvitations is not null) lvInvitations.Items.Clear();
        UpdateListTitle();
        ShowMessage(Ui.T("SettingsInvitationsUnavailable"), MessageKind.Error);
        SetFormEnabled(false);
    }

    private void BuildOwnerForm()
    {
        AddTextRow("SettingsInvitationsIntro", UITheme.AuthTextSecondary, UITheme.FontAuthBody, 8);

        AddTextRow("InviteeEmail", UITheme.Neutral600, UITheme.FontAuthLabel, 4);
        txtEmail = new TextBox
        {
            BorderStyle = BorderStyle.None,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            MaxLength = 255,
            Enabled = canInvite && service is not null
        };
        emailBorder = new BufferedHostPanel { Height = S(40), MinimumSize = new Size(0, S(40)), BackColor = UITheme.White, Padding = new Padding(S(10), S(10), S(10), 0) };
        emailBorder.Controls.Add(txtEmail);
        UiTheme.StyleField(emailBorder, txtEmail);
        emailBorder.Height = S(40);
        AddRow(emailBorder, 10);

        AddTextRow("ProjectRole", UITheme.Neutral600, UITheme.FontAuthLabel, 4);
        cboRole = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            IntegralHeight = false,
            Size = new Size(S(220), S(40)),
            Enabled = canInvite && service is not null
        };
        cboRole.Items.Add(new Ui.Choice("Creator", RoleText("Creator")));
        cboRole.Items.Add(new Ui.Choice("Manager", RoleText("Manager")));
        cboRole.SelectedIndex = 0;
        btnInvite = new ProjectActionButton
        {
            Text = Ui.T("SendInvitation"),
            Size = new Size(S(148), S(40)),
            Style = RoundButtonStyle.Secondary,
            Font = UITheme.FontAuthBodySemibold,
            Enabled = canInvite && service is not null,
            Margin = Padding.Empty
        };
        btnInvite.Click += async (_, _) => await SendInvitationAsync();
        txtEmail.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendInvitationAsync();
            }
        };
        var actionRow = new Panel { Height = S(40), MinimumSize = new Size(0, S(40)), BackColor = UITheme.White };
        var roleSurface = new RoundedSurfacePanel
        {
            Size = new Size(S(240), S(40)),
            Location = new Point(0, 0),
            Radius = S(8),
            FillColor = UITheme.White,
            BackColor = UITheme.White,
            BorderColor = UITheme.Neutral300,
            BorderWidth = 1f
        };
        roleSurface.AttachSprintStyleCombo(new Panel { BackColor = UITheme.White }, cboRole);
        WireMonochromeComboHover(roleSurface, cboRole);
        btnInvite.Location = new Point(S(254), 0);
        actionRow.Controls.Add(roleSurface);
        actionRow.Controls.Add(btnInvite);
        AddRow(actionRow, 8);

        formMessage = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(S(760), 0),
            Font = UITheme.FontAuthError,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            UseMnemonic = false
        };
        TrackLabel(formMessage, string.Empty);
        formMessage.Text = string.Empty;
        AddRow(formMessage, 8);

        listTitle = new Label
        {
            AutoSize = true,
            Font = UITheme.FontAuthFeatureTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            Text = string.Format(Ui.T("InviteMemberDialog_SentInvitations"), 0)
        };
        AddRow(listTitle, 8);

        rowHeightImages?.Dispose();
        rowHeightImages = new ImageList { ImageSize = new Size(1, S(44)) };

        lvInvitations = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            GridLines = false,
            OwnerDraw = true,
            ShowItemToolTips = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            Font = UITheme.FontAuthBody,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            BorderStyle = BorderStyle.None,
            SmallImageList = rowHeightImages,
            UseCompatibleStateImageBehavior = false
        };
        lvInvitations.Columns.Add("Email", S(240));
        lvInvitations.Columns.Add(Ui.T("Role"), S(140));
        lvInvitations.Columns.Add(Ui.T("Status"), S(140));
        lvInvitations.Columns.Add(Ui.T("InviteExpiryHeading"), S(170));
        lvInvitations.DrawColumnHeader += DrawInvitationColumnHeader;
        lvInvitations.DrawItem += (_, _) => { };
        lvInvitations.DrawSubItem += DrawInvitationSubItem;
        lvInvitations.ClientSizeChanged += (_, _) => ResizeInvitationColumns();

        desiredListHeight = S(180);
        listHost = new BufferedHostPanel
        {
            Height = desiredListHeight,
            MinimumSize = new Size(0, S(140)),
            BackColor = UITheme.White,
            Padding = new Padding(1)
        };
        listHost.Controls.Add(lvInvitations);
        lvInvitations.Dock = DockStyle.Fill;
        listHost.Paint += (_, e) =>
        {
            if (listHost.Width <= 2 || listHost.Height <= 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.Clear(UITheme.White);
            using var path = UITheme.CreateRoundedRectanglePath(
                new Rectangle(0, 0, listHost.Width - 1, listHost.Height - 1), S(10));
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawPath(pen, path);
        };
        listHost.SizeChanged += (_, _) =>
        {
            if (listHost.Width <= 4 || listHost.Height <= 4 || lvInvitations.IsDisposed) return;
            // Không cắt Region trên chính listHost để giữ trọn đường cong anti-alias 4 góc của khung viền #E5E5E5;
            // chỉ cắt Region của lvInvitations bên trong (đã lùi Padding = 1px) để nền chữ nhật không đè mất 4 góc.
            SetRoundedRegion(lvInvitations, Math.Max(2, S(10) - 1));
            ResizeInvitationColumns();
        };
        OnContentWidth(innerW =>
        {
            if (listHost.IsDisposed) return;
            if (listHost.Width != innerW) listHost.Width = innerW;
            ResizeInvitationColumns();
        });

        AddRow(listHost, 0);
        SetFormEnabled(canInvite && service is not null && !mutating);
    }

    private void ResizeInvitationColumns()
    {
        if (lvInvitations is null || lvInvitations.IsDisposed || lvInvitations.Columns.Count < 4) return;
        int clientW = lvInvitations.ClientSize.Width;
        if (clientW <= 0 && listHost is { IsDisposed: false }) clientW = Math.Max(0, listHost.Width - 2);
        int usable = Math.Max(S(320), clientW);
        int roleW = Math.Max(S(110), (int)Math.Round(usable * 0.20));
        int statusW = Math.Max(S(110), (int)Math.Round(usable * 0.20));
        int expiresW = Math.Max(S(130), (int)Math.Round(usable * 0.22));
        int emailW = Math.Max(S(140), usable - roleW - statusW - expiresW);
        lvInvitations.Columns[0].Width = emailW;
        lvInvitations.Columns[1].Width = roleW;
        lvInvitations.Columns[2].Width = statusW;
        lvInvitations.Columns[3].Width = expiresW;
    }

    private void DrawInvitationColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var bg = new SolidBrush(UITheme.Neutral50))
            e.Graphics.FillRectangle(bg, e.Bounds);

        var textRect = new Rectangle(e.Bounds.X + S(14), e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - S(18)), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? string.Empty, UITheme.FontAuthLabel,
            textRect, UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var line = new Pen(UITheme.Neutral200, 1f);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void DrawInvitationSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        bool selected = e.Item?.Selected == true;
        Color rowColor = selected ? UITheme.Neutral100 : UITheme.White;
        using (var bg = new SolidBrush(rowColor))
            e.Graphics.FillRectangle(bg, e.Bounds);

        if (selected && e.ColumnIndex == 0)
        {
            using var bar = new SolidBrush(UITheme.Black);
            e.Graphics.FillRectangle(bar, new Rectangle(e.Bounds.X, e.Bounds.Y + S(6), S(3), Math.Max(2, e.Bounds.Height - S(12))));
        }

        string cellText = e.SubItem?.Text ?? string.Empty;
        if (e.ColumnIndex == 2 && cellText.Length > 0)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Size sz = TextRenderer.MeasureText(cellText, UITheme.FontAuthLabel, Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            int pillH = S(24);
            int pillW = Math.Min(Math.Max(S(44), sz.Width + S(18)), Math.Max(S(44), e.Bounds.Width - S(20)));
            var pillRect = new Rectangle(e.Bounds.X + S(14), e.Bounds.Y + (e.Bounds.Height - pillH) / 2, pillW, pillH);
            using (var pillPath = UITheme.CreateRoundedRectanglePath(pillRect, S(6)))
            using (var pillBg = new SolidBrush(UITheme.Neutral100))
                e.Graphics.FillPath(pillBg, pillPath);
            TextRenderer.DrawText(e.Graphics, cellText, UITheme.FontAuthLabel, pillRect, UITheme.Neutral700,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
        else
        {
            bool primary = e.ColumnIndex == 0;
            Font font = primary ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
            Color color = selected || primary ? UITheme.AuthTextPrimary : UITheme.Neutral600;
            var textRect = new Rectangle(e.Bounds.X + S(14), e.Bounds.Y,
                Math.Max(0, e.Bounds.Width - S(18)), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, cellText, font, textRect, color,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        using var divider = new Pen(UITheme.Neutral100, 1f);
        e.Graphics.DrawLine(divider, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private static void SetRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0) return;
        using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, control.Width, control.Height), radius);
        Region? old = control.Region;
        control.Region = new Region(path);
        old?.Dispose();
    }

    private static void WireMonochromeComboHover(RoundedSurfacePanel surface, ComboBox combo)
    {
        bool focused = false;
        bool hovered = false;
        Color currentBorder = UITheme.Neutral300;
        Color targetBorder = UITheme.Neutral300;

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
                UiTheme.AnimateColor(surface, currentBorder, next, c =>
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
        UpdateVisual(false);
    }

    private void PopulateInvitations(IReadOnlyList<InvitationResponse> invitations)
    {
        if (lvInvitations is null) return;
        lvInvitations.Items.Clear();
        foreach (var invitation in invitations) lvInvitations.Items.Add(ToItem(invitation));
        UpdateListTitle();
    }

    private async Task SendInvitationAsync()
    {
        ShowMessage(null, MessageKind.Info);
        if (!isOwner || mutating || service is null || IsDisposed || projectId <= 0 ||
            txtEmail is null || cboRole?.SelectedItem is not Ui.Choice selected) return;

        string email = txtEmail.Text.Trim();
        if (email.Length == 0 || !MailAddress.TryCreate(email, out MailAddress? parsed) ||
            !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            ShowMessage(Ui.T(email.Length == 0 ? "EnterAnInvitationEmail" : "InvalidEmailAddress"), MessageKind.Error);
            txtEmail.Focus();
            return;
        }

        mutating = true;
        int version = loadVersion;
        long targetProject = projectId;
        SetFormEnabled(false);
        ShowMessage(Ui.T("SavingChanges"), MessageKind.Info);
        try
        {
            InvitationResponse created = await Task.Run(() => service.Invite(targetProject, email, selected.Code));
            if (!IsCurrentLoad(version, targetProject)) return;
            lvInvitations?.Items.Insert(0, ToItem(created));
            UpdateListTitle();
            txtEmail.Clear();
            ShowMessage(string.Format(Ui.T("InviteMemberDialog_InvitationSentToStatus"), created.InvitedEmail,
                RoleText(created.Role), StatusText(created.Status)), MessageKind.Success);
            string successText = formMessage?.Text ?? string.Empty;
            if (successText.Length > 0) MessageRequested?.Invoke(successText);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            canInvite = false;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (InvalidOperationException)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.T("SettingsInvitationsLoadFailed"), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (!IsCurrentLoad(version, targetProject)) return;
            ShowMessage(Ui.T("CouldNotSendInvitation") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            mutating = false;
            if (IsCurrentLoad(version, targetProject)) SetFormEnabled(canInvite && service is not null);
        }
    }

    private void SetFormEnabled(bool enabled)
    {
        if (txtEmail is { IsDisposed: false }) txtEmail.Enabled = enabled && !mutating;
        if (cboRole is { IsDisposed: false }) cboRole.Enabled = enabled && !mutating;
        if (btnInvite is { IsDisposed: false }) btnInvite.Enabled = enabled && !mutating;
    }

    private void UpdateListTitle()
    {
        if (lvInvitations is not null)
        {
            int count = lvInvitations.Items.Count;
            HeaderCount = count;
            if (listTitle is { IsDisposed: false })
                listTitle.Text = string.Format(Ui.T("InviteMemberDialog_SentInvitations"), count);
            int headerH = S(34);
            int rowH = S(44);
            desiredListHeight = Math.Clamp(headerH + Math.Max(2, count) * rowH + S(6), S(140), S(360));
            if (listHost is { IsDisposed: false } && listHost.Height != desiredListHeight)
                listHost.Height = desiredListHeight;
        }
    }

    private void ShowMessage(string? text, MessageKind kind)
    {
        if (formMessage is null || formMessage.IsDisposed) return;
        formMessage.ForeColor = kind switch
        {
            MessageKind.Error => UITheme.Danger,
            MessageKind.Success => UITheme.AuthTextPrimary,
            _ => UITheme.Neutral600
        };
        formMessage.Text = text ?? string.Empty;
    }

    private static ListViewItem ToItem(InvitationResponse invitation)
    {
        var item = new ListViewItem(invitation.InvitedEmail);
        item.SubItems.Add(RoleText(invitation.Role));
        item.SubItems.Add(StatusText(invitation.Status));
        item.SubItems.Add(invitation.ExpiresAt.ToLocalTime().ToString(Ui.DatePattern + " HH:mm"));
        return item;
    }

    private static string RoleText(string role) => role switch
    {
        "Manager" => Ui.T("Manager"),
        "Creator" => Ui.T("Creator"),
        _ => role
    };

    private static string StatusText(string status) => status switch
    {
        "Pending" => Ui.T("Pending"),
        "Accepted" => Ui.T("Accepted"),
        "Rejected" => Ui.T("Declined"),
        "Expired" => Ui.T("Expired"),
        "Cancelled" => Ui.T("Cancelled"),
        _ => status
    };

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (disposingState) return;
            disposingState = true;
            try { loadTokens.Cancel(); } catch (ObjectDisposedException) { }
            loadTokens.Dispose();
            rowHeightImages?.Dispose();
            rowHeightImages = null;
        }
        base.Dispose(disposing);
    }

    private sealed class BufferedHostPanel : Panel
    {
        public BufferedHostPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }
    }
}
