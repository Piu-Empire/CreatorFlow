using System.Drawing.Drawing2D;
using System.Net.Mail;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Controls;
using CreatorFlow.Controls.ContentLibrary;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Services.Backends;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

/// <summary>
/// Dialog "Mời thành viên" (SCRUM-26): Owner nhập email + chọn vai trò (Manager / Creator) để gửi lời mời vào Project,
/// và xem các lời mời đã gửi kèm trạng thái. Giao diện tĩnh nằm trong InviteMemberDialog.Designer.cs.
/// Dialog chỉ kiểm tra nhanh email để báo lỗi ngay; QUYỀN (chỉ Owner), trùng thành viên, trùng lời mời do API quyết định
/// và thông báo lỗi của API được hiện nguyên văn dưới ô nhập. Gọi API chạy nền (Task.Run) để không treo giao diện.
/// </summary>
public partial class InviteMemberDialog : Form
{
    private enum MessageKind { Info, Success, Error }

    private readonly IInvitationBackend _service;
    private readonly long _projectId;
    private bool _canInvite = true;
    private RoundedFieldBox? _emailBox;
    private ImageList? _rowHeightImages;

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public InviteMemberDialog()
    {
        InitializeComponent();
        _service = null!;
    }

    public InviteMemberDialog(IInvitationBackend service, long projectId, string projectName)
    {
        InitializeComponent();
        _service = service;
        _projectId = projectId;

        string displayName = string.IsNullOrWhiteSpace(projectName) ? $"#{projectId}" : projectName;
        lblSub.Text = string.Format(Ui.T("InviteMemberDialog_InviteMembersToAndTrack"), displayName);
        cboRole.Items.Add(new Ui.Choice("Creator", RoleText("Creator")));
        cboRole.Items.Add(new Ui.Choice("Manager", RoleText("Manager")));
        cboRole.SelectedIndex = 0;

        AcceptButton = btnInvite;
        CancelButton = btnClose;
        ApplyMonochromeEditorialLayout();
        Shown += async (_, _) => await LoadInvitationsAsync();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    // ------------------------------------------------------------------ bố cục Monochrome Editorial

    private void ApplyMonochromeEditorialLayout()
    {
        if (IsDisposed) return;
        SuspendLayout();
        DoubleBuffered = true;
        Text = Ui.T("CreatorFlowInviteMember");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(544);
        int rowGap = S(16);
        int labelGap = S(6);
        int fieldH = S(40);

        // 1. Header: tiêu đề + dòng phụ + đường kẻ phân tách
        lblHeader.Font = UITheme.FontAuthTitle;
        lblHeader.ForeColor = UITheme.AuthTextPrimary;
        lblHeader.AutoSize = true;
        lblHeader.UseMnemonic = false;
        lblHeader.Text = Ui.T("InviteMember");
        lblHeader.Location = new Point(padX - S(2), padTop);
        Size hdrSz = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);

        lblSub.Font = UITheme.FontAuthBody;
        lblSub.ForeColor = UITheme.AuthTextSecondary;
        lblSub.UseMnemonic = false;
        lblSub.AutoSize = false;
        lblSub.AutoEllipsis = true;
        int subH = TextRenderer.MeasureText("Ag", UITheme.FontAuthBody, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        lblSub.SetBounds(padX, padTop + hdrSz.Height + S(4), innerW, subH);

        int y = lblSub.Bottom + S(16);
        pnlDivider.BackColor = UITheme.Neutral200;
        pnlDivider.SetBounds(padX, y, innerW, 1);
        y += 1 + rowGap;

        // 2. Nhãn trường
        lblEmail.Font = UITheme.FontAuthLabel;
        lblEmail.ForeColor = UITheme.Neutral600;
        lblEmail.AutoSize = true;
        lblEmail.UseMnemonic = false;
        lblRole.Font = UITheme.FontAuthLabel;
        lblRole.ForeColor = UITheme.Neutral600;
        lblRole.AutoSize = true;
        lblRole.UseMnemonic = false;
        int labelH = TextRenderer.MeasureText("Ag", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;

        // 3. Email người được mời
        lblEmail.Location = new Point(padX, y);
        y += labelH + labelGap;
        _emailBox = WrapTextBox(txtEmail, padX, y, innerW, fieldH);
        txtEmail.TextChanged += (_, _) => _emailBox?.SetError(false);
        y += fieldH + rowGap;

        // 4. Vai trò + nút gửi lời mời (cùng hàng, nút bên phải)
        lblRole.Location = new Point(padX, y);
        int fieldY = y + labelH + labelGap;
        WrapRoleCombo(cboRole, padX, fieldY, S(264), fieldH);
        int inviteW = S(132);
        btnInvite.Style = RoundButtonStyle.Primary;
        btnInvite.Font = UITheme.FontAuthBodySemibold;
        btnInvite.Size = new Size(inviteW, fieldH);
        btnInvite.Location = new Point(padX + innerW - inviteW, fieldY);
        y = fieldY + fieldH + S(10);

        // 5. Vùng thông báo cố định (2 dòng)
        _lblMessage.Font = UITheme.FontAuthError;
        _lblMessage.ForeColor = UITheme.Neutral600;
        _lblMessage.UseMnemonic = false;
        _lblMessage.AutoEllipsis = true;
        _lblMessage.AutoSize = false;
        _lblMessage.SetBounds(padX, y, innerW, S(34));
        y += S(34) + S(12);

        // 6. Đường kẻ + nhãn + danh sách lời mời
        pnlDivider2.BackColor = UITheme.Neutral200;
        pnlDivider2.SetBounds(padX, y, innerW, 1);
        y += 1 + rowGap;

        lblList.Font = UITheme.FontAuthLabel;
        lblList.ForeColor = UITheme.Neutral600;
        lblList.AutoSize = true;
        lblList.UseMnemonic = false;
        lblList.Location = new Point(padX, y);
        y += labelH + S(8);

        int listH = S(180);
        listHost.BackColor = UITheme.White;
        listHost.SetBounds(padX, y, innerW, listH);
        SetRoundedRegion(listHost, S(8));
        lvInvitations.Font = UITheme.FontAuthBody;
        lvInvitations.BackColor = UITheme.White;
        lvInvitations.ForeColor = UITheme.AuthTextPrimary;
        lvInvitations.BorderStyle = BorderStyle.None;
        lvInvitations.SetBounds(1, 1, innerW - 2, listH - 2);
        // Bo góc chính ListView theo khung để phần nền chữ nhật không che mất viền ở 4 góc.
        SetRoundedRegion(lvInvitations, Math.Max(1, S(8) - 1));

        int usableW = Math.Max(S(260), lvInvitations.Width - S(22));
        double ratio = usableW / 520.0;
        colEmail.Width = (int)Math.Round(154 * ratio);
        colRole.Width = (int)Math.Round(122 * ratio);
        colStatus.Width = (int)Math.Round(104 * ratio);
        colExpires.Width = Math.Max(S(80), usableW - colEmail.Width - colRole.Width - colStatus.Width);

        if (_rowHeightImages is null)
        {
            components ??= new System.ComponentModel.Container();
            _rowHeightImages = new ImageList { ImageSize = new Size(1, S(38)) };
            components.Add(_rowHeightImages);
            lvInvitations.SmallImageList = _rowHeightImages;
        }
        y += listH + rowGap;

        // 7. Footer: đường kẻ + nút Đóng
        pnlDivider3.BackColor = UITheme.Neutral200;
        pnlDivider3.SetBounds(padX, y, innerW, 1);
        y += 1 + S(16);

        btnClose.Style = RoundButtonStyle.Secondary;
        btnClose.Font = UITheme.FontAuthBodySemibold;
        btnClose.Size = new Size(S(100), fieldH);
        btnClose.Location = new Point(padX + innerW - btnClose.Width, y);
        y += fieldH + padTop;

        ClientSize = new Size(padX * 2 + innerW, y);
        ResumeLayout(true);
        PerformLayout();
        Invalidate(true);
    }

    private RoundedFieldBox WrapTextBox(TextBox tb, int x, int y, int w, int h)
    {
        var box = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = tb.TabIndex,
        };
        Controls.Remove(tb);
        tb.BorderStyle = BorderStyle.None;
        tb.BackColor = UITheme.White;
        tb.ForeColor = UITheme.AuthTextPrimary;
        tb.Font = UITheme.FontAuthBody;
        tb.TabIndex = 0;

        int px = S(12);
        int th = tb.PreferredHeight;
        tb.SetBounds(px, (h - th) / 2, Math.Max(40, w - px * 2), th);
        box.AttachChild(tb);
        Controls.Add(box);
        return box;
    }

    private void WrapRoleCombo(ComboBox combo, int x, int y, int w, int h)
    {
        var clipHost = new Panel { BackColor = UITheme.White };
        Controls.Remove(combo);
        int tabIndex = combo.TabIndex;
        combo.TabIndex = 0;

        var surface = new RoundedSurfacePanel
        {
            Bounds = new Rectangle(x, y, w, h),
            TabIndex = tabIndex,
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
        Controls.Add(surface);
    }

    // ------------------------------------------------------------------ tải danh sách

    private async Task LoadInvitationsAsync()
    {
        SetBusy(true);
        ShowMessage(Ui.T("LoadingInvitations2"), MessageKind.Info);
        try
        {
            var invitations = await Task.Run(() => _service.GetInvitations(_projectId));
            if (IsDisposed) return;

            lvInvitations.Items.Clear();
            foreach (var invitation in invitations)
                lvInvitations.Items.Add(ToItem(invitation));
            UpdateListTitle();
            ShowMessage(null, MessageKind.Info);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (IsDisposed) return;
            _canInvite = false; // không phải Owner / không thuộc Project / hết phiên: khoá việc gửi lời mời
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error); // vd mất mạng: vẫn cho thử gửi, API sẽ kiểm tra lại
        }
        catch (InvalidOperationException ex) // API trả 404 (vd API chưa có chức năng mời, Project không tồn tại)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Lỗi ngoài dự kiến: hiện thông báo thay vì làm sập ứng dụng (handler chạy async void).
            if (IsDisposed) return;
            ShowMessage(Ui.T("CouldNotLoadInvitations") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed) SetBusy(false);
        }
    }

    // ------------------------------------------------------------------ gửi lời mời

    private async void btnInvite_Click(object? sender, EventArgs e)
    {
        ShowMessage(null, MessageKind.Info);

        string email = txtEmail.Text.Trim();
        if (email.Length == 0)
        {
            _emailBox?.SetError(true);
            ShowMessage(Ui.T("EnterAnInvitationEmail"), MessageKind.Error);
            txtEmail.Focus();
            return;
        }
        if (!MailAddress.TryCreate(email, out MailAddress? parsed) || !string.Equals(parsed.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            _emailBox?.SetError(true);
            ShowMessage(Ui.T("InvalidEmailAddress"), MessageKind.Error);
            txtEmail.Focus();
            return;
        }

        string role = ((Ui.Choice)cboRole.SelectedItem!).Code;
        SetBusy(true);
        try
        {
            InvitationResponse created = await Task.Run(() => _service.Invite(_projectId, email, role));
            if (IsDisposed) return;

            lvInvitations.Items.Insert(0, ToItem(created));
            UpdateListTitle();
            txtEmail.Clear();
            ShowMessage(string.Format(Ui.T("InviteMemberDialog_InvitationSentToStatus"), created.InvitedEmail, RoleText(created.Role), StatusText(created.Status)), MessageKind.Success);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (IsDisposed) return;
            _canInvite = false;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error); // vd: đã là thành viên, đã có lời mời đang chờ, role không hợp lệ
            txtEmail.Focus();
        }
        catch (InvalidOperationException ex) // API trả 404 (vd API chưa có chức năng mời, Project không tồn tại)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.T("CouldNotSendInvitation") + Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed) SetBusy(false);
        }
    }

    // ------------------------------------------------------------------ hiển thị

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
        _ => role,
    };

    private static string StatusText(string status) => status switch
    {
        "Pending" => Ui.T("Pending"),
        "Accepted" => Ui.T("Accepted"),
        "Rejected" => Ui.T("Declined"),
        "Expired" => Ui.T("Expired"),
        "Cancelled" => Ui.T("Cancelled"),
        _ => status,
    };

    private void UpdateListTitle() => lblList.Text = string.Format(Ui.T("InviteMemberDialog_SentInvitations"), lvInvitations.Items.Count);

    private void SetBusy(bool busy)
    {
        txtEmail.Enabled = !busy && _canInvite;
        cboRole.Enabled = !busy && _canInvite;
        btnInvite.Enabled = !busy && _canInvite;
        UseWaitCursor = busy;
    }

    private void ShowMessage(string? message, MessageKind kind)
    {
        _lblMessage.ForeColor = kind switch
        {
            MessageKind.Error => UITheme.Danger,
            MessageKind.Success => UITheme.Success,
            _ => UITheme.Neutral600,
        };
        _lblMessage.Text = message ?? string.Empty;
    }

    // ------------------------------------------------------------------ vẽ danh sách + khung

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

    private void lvInvitations_DrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var background = new SolidBrush(UITheme.Neutral50))
            e.Graphics.FillRectangle(background, e.Bounds);

        var textRect = new Rectangle(e.Bounds.X + S(12), e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - S(16)), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? string.Empty, UITheme.FontAuthLabel,
            textRect, UITheme.Neutral600,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var line = new Pen(UITheme.Neutral200);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        if (e.ColumnIndex > 0)
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Top + S(8), e.Bounds.Left, e.Bounds.Bottom - S(8));
    }

    private void lvInvitations_DrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        // Nền + chữ từng ô được vẽ trong DrawSubItem để màu chọn phủ kín cả hàng.
    }

    private void lvInvitations_DrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        bool selected = e.Item?.Selected == true;
        Color rowColor = selected ? UITheme.Neutral100 : UITheme.White;
        using (var background = new SolidBrush(rowColor))
            e.Graphics.FillRectangle(background, e.Bounds);

        bool primary = e.ColumnIndex == 0;
        Font font = primary ? UITheme.FontAuthBodySemibold : UITheme.FontAuthBody;
        Color color = selected || primary ? UITheme.AuthTextPrimary : UITheme.Neutral600;
        var textRect = new Rectangle(e.Bounds.X + S(12), e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - S(16)), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.SubItem?.Text ?? string.Empty, font,
            textRect, color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        using var line = new Pen(UITheme.Neutral100);
        e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private static void SetRoundedRegion(Control control, int radius)
    {
        if (control.Width <= 0 || control.Height <= 0) return;
        using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, control.Width, control.Height), radius);
        Region? previous = control.Region;
        control.Region = new Region(path);
        previous?.Dispose();
    }

    /// <summary>Khung bo 8px bọc TextBox: viền #D4D4D4 → hover #A3A3A3 → focus 1.5px #171717, lỗi #DC2626.</summary>
    private sealed class RoundedFieldBox : Panel
    {
        private readonly Func<int, int> _s;
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private bool _hasError;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public RoundedFieldBox(Func<int, int> scale)
        {
            _s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            BackColor = UITheme.White;
            Cursor = Cursors.IBeam;
        }

        public void AttachChild(Control child)
        {
            _child = child;
            Controls.Add(child);
            child.GotFocus += (_, _) => { _focused = true; UpdateBorder(animate: true); };
            child.LostFocus += (_, _) => { _focused = false; UpdateBorder(animate: true); };
            child.MouseEnter += (_, _) => { _hovered = true; UpdateBorder(animate: true); };
            child.MouseLeave += (_, _) => { _hovered = false; UpdateBorder(animate: true); };
            child.EnabledChanged += (_, _) => { UpdateBorder(animate: false); Invalidate(); };
        }

        public void SetError(bool hasError)
        {
            if (_hasError == hasError) return;
            _hasError = hasError;
            if (hasError)
            {
                _targetBorder = UITheme.Danger;
                _borderColor = UITheme.Danger;
            }
            else
            {
                UpdateBorder(animate: false);
                return;
            }
            Invalidate();
        }

        private Color ResolveBorderColor()
        {
            if (_hasError) return UITheme.Danger;
            if (_child?.Enabled == false) return UITheme.Neutral200;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void UpdateBorder(bool animate)
        {
            if (_hasError) { Invalidate(); return; }
            Color next = ResolveBorderColor();
            if (!animate || !IsHandleCreated)
            {
                _targetBorder = next;
                _borderColor = next;
                Invalidate();
                return;
            }
            if (next.ToArgb() != _targetBorder.ToArgb())
            {
                _targetBorder = next;
                UiTheme.AnimateColor(this, _borderColor, next, c =>
                {
                    _borderColor = c;
                    Invalidate();
                }, 120);
            }
            else
            {
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hovered = true; UpdateBorder(animate: true); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hovered = false; UpdateBorder(animate: true); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _child?.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            bool enabled = Enabled && (_child?.Enabled ?? true);
            Color fill = enabled ? UITheme.White : UITheme.Neutral100;
            Color border = _hasError ? UITheme.Danger : _borderColor;
            float bw = _focused && !_hasError ? 1.5f : 1f;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(border, bw)) g.DrawPath(pen, path);
        }
    }
}
