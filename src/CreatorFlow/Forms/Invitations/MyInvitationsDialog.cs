using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Contracts.Invitations;
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Services.Exceptions;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Invitations;

/// <summary>
/// Dialog "Lời mời của tôi": người dùng xem các lời mời tham gia Project gửi tới email tài khoản của mình,
/// chọn một lời mời đang chờ rồi Chấp nhận hoặc Từ chối. Giao diện tĩnh nằm trong MyInvitationsDialog.Designer.cs.
/// </summary>
public partial class MyInvitationsDialog : Form
{
    private enum MessageKind { Info, Success, Error }

    private const string PendingStatus = "Pending";

    private readonly InvitationInboxService _service;
    private bool _busy;

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public MyInvitationsDialog()
    {
        InitializeComponent();
        ConfigureModernChrome();
        _service = null!;
    }

    public MyInvitationsDialog(InvitationInboxService service)
    {
        InitializeComponent();
        ConfigureModernChrome();
        _service = service;

        CancelButton = btnClose;
        lvInvitations.SelectedIndexChanged += (_, _) => UpdateButtons();
        Shown += async (_, _) => await LoadInvitationsAsync();
        UpdateButtons();
    }

    private void ConfigureModernChrome()
    {
        UiTheme.StyleAuthBanner(_lblMessage);

        pnlHeader.Layout += (_, _) =>
        {
            if (pnlHeader.ClientSize.Width < 200) return;
            float scale = DeviceDpi / 96f;
            int padX = (int)Math.Round(28 * scale);
            int w = Math.Max(1, pnlHeader.ClientSize.Width - padX * 2);
            lblHeader.MaximumSize = new Size(w, 0);
            lblSub.MaximumSize = new Size(w, 0);
            lblSub.Top = lblHeader.Bottom + (int)Math.Round(8 * scale);
            int targetH = Math.Max((int)Math.Round(104 * scale), lblSub.Bottom + (int)Math.Round(16 * scale));
            if (pnlHeader.Height != targetH) pnlHeader.Height = targetH;
        };
        pnlHeader.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
        };
        pnlFooter.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawLine(pen, 0, 0, pnlFooter.Width, 0);
        };
        pnlListFrame.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawRectangle(pen, 0, 0, pnlListFrame.Width - 1, pnlListFrame.Height - 1);
        };
        pnlEmptyState.Paint += PaintEmptyState;

        void ResizeColumns()
        {
            int w = Math.Max(400, lvInvitations.ClientSize.Width - 4);
            colProject.Width = (int)(w * 0.18);
            colRole.Width = (int)(w * 0.20);
            colInvitedBy.Width = (int)(w * 0.20);
            colStatus.Width = (int)(w * 0.18);
            colExpires.Width = Math.Max(140, w - colProject.Width - colRole.Width - colInvitedBy.Width - colStatus.Width);
        }
        lvInvitations.SizeChanged += (_, _) => ResizeColumns();
        Shown += (_, _) => ResizeColumns();
    }

    private void PaintEmptyState(object? sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.Neutral50);

        float scale = DeviceDpi / 96f;
        int S(int px) => (int)Math.Round(px * scale);

        int circleSize = S(52);
        int cx = pnlEmptyState.Width / 2;
        int totalH = circleSize + S(16) + S(22) + S(6) + S(20);
        int top = Math.Max(S(20), (pnlEmptyState.Height - totalH) / 2);

        // Vòng tròn trắng viền mảnh chứa icon phong bì GDI+
        var circleRect = new Rectangle(cx - circleSize / 2, top, circleSize, circleSize);
        using (var fill = new SolidBrush(UITheme.White))
        using (var border = new Pen(UITheme.Neutral200, 1f))
        {
            g.FillEllipse(fill, circleRect);
            g.DrawEllipse(border, circleRect);
        }

        // Vẽ icon phong bì sắc nét
        float envW = 22f * scale;
        float envH = 15f * scale;
        float ex = cx - envW / 2f;
        float ey = top + (circleSize - envH) / 2f;
        using (var pen = new Pen(UITheme.AuthTextSecondary, 1.6f * scale) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            g.DrawRectangle(pen, ex, ey, envW, envH);
            g.DrawLines(pen, new[]
            {
                new PointF(ex + 1f, ey + 1f),
                new PointF(cx, ey + envH * 0.56f),
                new PointF(ex + envW - 1f, ey + 1f)
            });
        }

        int titleTop = top + circleSize + S(16);
        string titleText = _busy && lvInvitations.Items.Count == 0 ? Ui.T("LoadingInvitations") : Ui.T("NoInvitationsYet");
        string subText = _busy && lvInvitations.Items.Count == 0
            ? Ui.T("PleaseWait")
            : Ui.T("ProjectInvitationsWillAppearHere");

        TextRenderer.DrawText(
            g, titleText, UITheme.FontAuthBodySemibold,
            new Rectangle(S(24), titleTop, pnlEmptyState.Width - S(48), S(22)),
            UITheme.AuthTextPrimary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            g, subText, UITheme.FontAuthError,
            new Rectangle(S(24), titleTop + S(26), pnlEmptyState.Width - S(48), S(22)),
            UITheme.AuthTextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }

    // ------------------------------------------------------------------ tải danh sách

    private async Task LoadInvitationsAsync()
    {
        SetBusy(true);
        ShowMessage(null, MessageKind.Info);
        try
        {
            var invitations = await Task.Run(() => _service.GetMine());
            if (IsDisposed) return;

            lvInvitations.Items.Clear();
            foreach (var invitation in invitations)
                lvInvitations.Items.Add(ToItem(invitation));
            UpdateListTitle();
            SelectFirstPending();

            bool empty = invitations.Count == 0;
            pnlEmptyState.Visible = empty;
            lvInvitations.Visible = !empty;
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (InvalidOperationException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                SetBusy(false);
                pnlEmptyState.Invalidate();
            }
        }
    }

    // ------------------------------------------------------------------ chấp nhận / từ chối

    private async void btnAccept_Click(object? sender, EventArgs e) => await DecideAsync(accept: true);

    private async void btnReject_Click(object? sender, EventArgs e) => await DecideAsync(accept: false);

    private async Task DecideAsync(bool accept)
    {
        if (SelectedInvitation is not { Status: PendingStatus } selected) return;

        ShowMessage(null, MessageKind.Info);
        SetBusy(true);
        try
        {
            MyInvitationResponse updated = await Task.Run(() =>
                accept ? _service.Accept(selected.InvitationId) : _service.Reject(selected.InvitationId));
            if (IsDisposed) return;

            ReplaceItem(updated);
            ShowMessage(accept
                ? string.Format(Ui.T("MyInvitationsDialog_AcceptedInvitationTo"), updated.ProjectName)
                : string.Format(Ui.T("MyInvitationsDialog_DeclinedInvitationTo"), updated.ProjectName), MessageKind.Success);
        }
        catch (UnauthorizedWorkflowActionException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        catch (ContentValidationException ex)
        {
            if (IsDisposed) return;
            string message = Ui.Error(ex);
            await LoadInvitationsAsync();
            if (!IsDisposed) ShowMessage(message, MessageKind.Error);
        }
        catch (InvalidOperationException ex)
        {
            if (IsDisposed) return;
            ShowMessage(Ui.Error(ex), MessageKind.Error);
        }
        finally
        {
            if (!IsDisposed)
            {
                SetBusy(false);
                pnlEmptyState.Invalidate();
            }
        }
    }

    // ------------------------------------------------------------------ hiển thị

    private MyInvitationResponse? SelectedInvitation =>
        lvInvitations.SelectedItems.Count == 1 ? lvInvitations.SelectedItems[0].Tag as MyInvitationResponse : null;

    private static ListViewItem ToItem(MyInvitationResponse invitation)
    {
        var item = new ListViewItem(invitation.ProjectName) { Tag = invitation };
        item.SubItems.Add(RoleText(invitation.Role));
        item.SubItems.Add(invitation.InvitedByName);
        item.SubItems.Add(StatusText(invitation.Status));
        item.SubItems.Add(invitation.ExpiresAt.ToLocalTime().ToString(Ui.DatePattern + " HH:mm"));
        return item;
    }

    private void ReplaceItem(MyInvitationResponse updated)
    {
        for (int i = 0; i < lvInvitations.Items.Count; i++)
        {
            if (lvInvitations.Items[i].Tag is MyInvitationResponse current && current.InvitationId == updated.InvitationId)
            {
                lvInvitations.Items[i] = ToItem(updated);
                lvInvitations.Items[i].Selected = true;
                break;
            }
        }
        UpdateListTitle();
        UpdateButtons();
    }

    private void SelectFirstPending()
    {
        foreach (ListViewItem item in lvInvitations.Items)
        {
            if (item.Tag is MyInvitationResponse { Status: PendingStatus })
            {
                item.Selected = true;
                item.EnsureVisible();
                return;
            }
        }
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

    private void UpdateListTitle()
    {
        int pending = lvInvitations.Items.Cast<ListViewItem>()
            .Count(i => i.Tag is MyInvitationResponse { Status: PendingStatus });
        lblList.Text = string.Format(Ui.T("MyInvitationsDialog_InvitationsPending"), lvInvitations.Items.Count, pending);
    }

    private void UpdateButtons()
    {
        bool canDecide = !_busy && SelectedInvitation is { Status: PendingStatus };
        btnAccept.Enabled = canDecide;
        btnReject.Enabled = canDecide;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UseWaitCursor = busy;
        UpdateButtons();
    }

    private void ShowMessage(string? message, MessageKind kind)
    {
        AuthBannerKind bannerKind = kind switch
        {
            MessageKind.Error => AuthBannerKind.Error,
            MessageKind.Success => AuthBannerKind.Success,
            _ => AuthBannerKind.Info
        };
        UiTheme.ShowBanner(_lblMessage, message, bannerKind);
    }
}
