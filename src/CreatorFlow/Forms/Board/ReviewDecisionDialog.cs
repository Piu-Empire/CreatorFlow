using System.Drawing.Drawing2D;
using CreatorFlow.Controls;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Board;

/// <summary>
/// Dialog dùng chung cho Approve/Reject 1 Review (mục 7 UX spec).
/// Reject bắt buộc phải nhập Feedback trước khi cho phép đóng dialog với kết quả Reject.
/// Caller đọc <see cref="Approved"/> và <see cref="Feedback"/> sau khi ShowDialog() trả về DialogResult.OK.
/// </summary>
public partial class ReviewDecisionDialog : Form
{
    private readonly string _contentSummaryText = string.Empty;
    private RoundedFieldBox? _feedbackBox;
    private ToolTip? _toolTip;

    public bool Approved { get; private set; }
    public string Feedback => txtFeedback.Text.Trim();

    /// <summary>Constructor không tham số CHỈ để Visual Studio Designer mở được form.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public ReviewDecisionDialog()
    {
        InitializeComponent();
    }

    public ReviewDecisionDialog(string contentCodeAndTitle, string reviewInfo)
    {
        InitializeComponent();
        _contentSummaryText = string.IsNullOrWhiteSpace(contentCodeAndTitle)
            ? Ui.T("WorkspaceUntitled")
            : contentCodeAndTitle.Trim();
        lblContentTitle.Text = _contentSummaryText;
        lblReviewInfo.Text = reviewInfo?.Trim() ?? string.Empty;
        ApplyMonochromeEditorialStyle();
        Shown += (_, _) => txtFeedback.Focus();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    private void ApplyMonochromeEditorialStyle()
    {
        SuspendLayout();
        DoubleBuffered = true;
        Text = "CreatorFlow — " + Ui.T("ReviewTitle");
        btnApprove.Text = Ui.T("Approve");
        btnReject.Text = Ui.T("Reject");
        btnCancel.Text = Ui.T("Close");
        lblFeedback.Text = Ui.T("ReviewReason");
        BackColor = UITheme.White;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ShowIcon = false;
        ShowInTaskbar = false;
        MaximizeBox = false;
        MinimizeBox = false;

        int padX = S(28);
        int padTop = S(24);
        int innerW = S(544);
        int rowGap = S(16);
        int labelGap = S(6);

        // 1. Header cố định chuẩn Monochrome Editorial (đo chiều cao động, không cắt dấu/chân chữ ở mọi mức DPI)
        var lblHeader = new Label
        {
            Text = Ui.T("ReviewTitle"),
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        int hdrH = TextRenderer.MeasureText(lblHeader.Text, lblHeader.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height + S(4);
        lblHeader.SetBounds(padX - S(2), padTop, innerW + S(2), hdrH);
        Controls.Add(lblHeader);

        string subText = Ui.T("WorkspaceCheckTheSubmissionAddFeedbackAndApprove");
        int subH = TextRenderer.MeasureText(subText, UITheme.FontAuthBody, new Size(innerW, 0),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(2);
        var lblSub = new Label
        {
            Text = subText,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.White,
            UseMnemonic = false,
            AutoSize = false,
        };
        lblSub.SetBounds(padX, lblHeader.Bottom + S(4), innerW, subH);
        Controls.Add(lblSub);

        int y = lblSub.Bottom + S(16);
        var topDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(topDivider);
        y += 1 + rowGap;

        // 2. Thẻ tóm tắt bản nộp (hiển thị trọn vẹn Mã — Tiêu đề 1–2 dòng + metadata lần duyệt)
        int cardPadX = S(16);
        int cardPadY = S(14);
        int cardTextW = Math.Max(S(120), innerW - cardPadX * 2);

        int singleTitleH = TextRenderer.MeasureText("Ág", UITheme.FontAuthBodySemibold, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
        int measuredTitleH = TextRenderer.MeasureText(lblContentTitle.Text, UITheme.FontAuthBodySemibold,
            new Size(cardTextW, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        int titleBoxH = Math.Clamp(measuredTitleH + S(2), singleTitleH + S(2), singleTitleH * 2 + S(6));

        bool hasMeta = !string.IsNullOrWhiteSpace(lblReviewInfo.Text);
        int metaH = hasMeta
            ? TextRenderer.MeasureText(lblReviewInfo.Text, UITheme.FontAuthError, new Size(cardTextW, 0),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + S(2)
            : 0;
        int metaGap = hasMeta ? S(6) : 0;
        int summaryCardH = cardPadY * 2 + titleBoxH + metaGap + metaH;

        var summaryCard = new RoundedPanel
        {
            Bounds = new Rectangle(padX, y, innerW, summaryCardH),
            FillColor = UITheme.Neutral50,
            BorderColor = UITheme.Neutral200,
            BorderWidth = 1f,
            Radius = S(8),
            BackColor = UITheme.White,
            TabStop = false,
        };

        Controls.Remove(lblContentTitle);
        lblContentTitle.Font = UITheme.FontAuthBodySemibold;
        lblContentTitle.ForeColor = UITheme.AuthTextPrimary;
        lblContentTitle.BackColor = UITheme.Neutral50;
        lblContentTitle.UseMnemonic = false;
        lblContentTitle.AutoSize = false;
        lblContentTitle.AutoEllipsis = true;
        lblContentTitle.SetBounds(cardPadX, cardPadY, cardTextW, titleBoxH);
        summaryCard.Controls.Add(lblContentTitle);

        Controls.Remove(lblReviewInfo);
        lblReviewInfo.Font = UITheme.FontAuthError;
        lblReviewInfo.ForeColor = UITheme.AuthTextSecondary;
        lblReviewInfo.BackColor = UITheme.Neutral50;
        lblReviewInfo.UseMnemonic = false;
        lblReviewInfo.AutoSize = false;
        lblReviewInfo.AutoEllipsis = true;
        lblReviewInfo.Visible = hasMeta;
        lblReviewInfo.SetBounds(cardPadX, cardPadY + titleBoxH + metaGap, cardTextW, metaH);
        summaryCard.Controls.Add(lblReviewInfo);

        Controls.Add(summaryCard);

        if (measuredTitleH > titleBoxH)
        {
            components ??= new System.ComponentModel.Container();
            _toolTip = new ToolTip();
            components.Add(_toolTip);
            _toolTip.SetToolTip(lblContentTitle, lblContentTitle.Text);
        }

        y += summaryCardH + rowGap;

        // 3. Nhãn & Ô nhập nhận xét phản hồi (bo 8px, chuyển sắc viền 120ms, ẩn thanh cuộn Win32 khi chưa tràn)
        lblFeedback.Text = Ui.T("ReviewReason");
        lblFeedback.Font = UITheme.FontAuthLabel;
        lblFeedback.ForeColor = UITheme.Neutral600;
        lblFeedback.BackColor = UITheme.White;
        lblFeedback.UseMnemonic = false;
        lblFeedback.AutoSize = true;
        lblFeedback.Location = new Point(padX, y);
        int labelH = TextRenderer.MeasureText("Ág", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Height;
        y += labelH + labelGap;

        int feedbackH = S(116);
        _feedbackBox = new RoundedFieldBox(S)
        {
            Bounds = new Rectangle(padX, y, innerW, feedbackH),
            TabIndex = txtFeedback.TabIndex,
        };

        Controls.Remove(txtFeedback);
        int fx = S(12);
        int fy = S(10);
        txtFeedback.BorderStyle = BorderStyle.None;
        txtFeedback.BackColor = UITheme.White;
        txtFeedback.ForeColor = UITheme.AuthTextPrimary;
        txtFeedback.Font = UITheme.FontAuthBody;
        txtFeedback.Multiline = true;
        txtFeedback.WordWrap = true;
        txtFeedback.AcceptsReturn = true;
        txtFeedback.ScrollBars = ScrollBars.None;
        txtFeedback.PlaceholderText = Ui.T("WorkspaceEnterFeedbackOrRequestChangesFromThe");
        txtFeedback.TabIndex = 0;
        txtFeedback.SetBounds(fx, fy, Math.Max(S(40), innerW - fx * 2), Math.Max(S(24), feedbackH - fy * 2));
        txtFeedback.TextChanged += (_, _) =>
        {
            if (!string.IsNullOrEmpty(lblError.Text)) lblError.Text = string.Empty;
            _feedbackBox?.SetError(false);
            SyncFeedbackScrollbar();
        };

        _feedbackBox.AttachChild(txtFeedback);
        Controls.Add(_feedbackBox);
        y += feedbackH + S(8);

        // 4. Dòng thông báo lỗi cố định chiều cao
        int errH = Math.Max(S(18), TextRenderer.MeasureText("Ág", UITheme.FontAuthError, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height);
        lblError.Font = UITheme.FontAuthError;
        lblError.ForeColor = UITheme.Danger;
        lblError.BackColor = UITheme.White;
        lblError.UseMnemonic = false;
        lblError.AutoSize = false;
        lblError.SetBounds(padX, y, innerW, errH);
        y += errH + S(12);

        // 5. Đường kẻ phân tách & Hàng nút chân form chuẩn (tối đa 1 nút đen Primary, 1 nút đỏ Reject, 1 nút Đóng Secondary)
        var bottomDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(padX, y, innerW, 1),
        };
        Controls.Add(bottomDivider);
        y += 1 + S(16);

        int btnH = S(40);
        int btnGap = S(12);
        int cancelW = S(96);
        int rejectW = S(116);
        int approveW = S(132);

        btnCancel.Text = Ui.T("Close");
        btnCancel.Font = UITheme.FontAuthBodySemibold;
        btnCancel.Style = RoundButtonStyle.Secondary;
        btnCancel.SetBounds(padX, y, cancelW, btnH);

        btnApprove.Text = Ui.T("Approve");
        btnApprove.Font = UITheme.FontAuthBodySemibold;
        btnApprove.Style = RoundButtonStyle.Primary;
        btnApprove.SetBounds(padX + innerW - approveW, y, approveW, btnH);

        btnReject.Text = Ui.T("Reject");
        btnReject.Font = UITheme.FontAuthBodySemibold;
        btnReject.Style = RoundButtonStyle.Danger;
        btnReject.SetBounds(btnApprove.Left - btnGap - rejectW, y, rejectW, btnH);

        // Giữ Enter xuống dòng tự nhiên khi đang gõ nhận xét nhiều dòng; ngoài ô nhập Enter kích hoạt Phê duyệt.
        AcceptButton = btnApprove;
        CancelButton = btnCancel;

        int totalH = y + btnH + padTop;
        ClientSize = new Size(padX * 2 + innerW, totalH);
        ResumeLayout(true);
    }

    private void SyncFeedbackScrollbar()
    {
        if (txtFeedback.IsDisposed || txtFeedback.Height <= 0) return;
        int lineH = Math.Max(1, txtFeedback.Font.Height);
        int visibleLines = Math.Max(1, txtFeedback.ClientSize.Height / lineH);
        int actualLines = txtFeedback.GetLineFromCharIndex(Math.Max(0, txtFeedback.TextLength)) + 1;
        ScrollBars desired = actualLines > visibleLines ? ScrollBars.Vertical : ScrollBars.None;
        if (txtFeedback.ScrollBars != desired)
        {
            txtFeedback.ScrollBars = desired;
        }
    }

    private void btnApprove_Click(object? sender, EventArgs e)
    {
        DialogResult confirm = MessageBox.Show(
            this,
            string.Format(Ui.T("WorkspaceApprove"), _contentSummaryText),
            Ui.T("WorkspaceConfirmApproval"),
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.OK) return;

        Approved = true;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void btnReject_Click(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(txtFeedback.Text))
        {
            lblError.Text = Ui.T("ReasonRequired");
            txtFeedback.Focus();
            return;
        }

        DialogResult confirm = MessageBox.Show(
            this,
            string.Format(Ui.T("WorkspaceRejectAndRequestChanges"), _contentSummaryText),
            Ui.T("WorkspaceConfirmRejection"),
            MessageBoxButtons.OKCancel,
            MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2);
        if (confirm != DialogResult.OK) return;

        Approved = false;
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>Khung bo 8px bọc TextBox: viền #D4D4D4 → hover #A3A3A3 → focus 1.5px #171717 (120ms), lỗi #DC2626.</summary>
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
            child.MouseLeave += (_, _) => CheckHoverLeave();
        }

        public void SetError(bool hasError)
        {
            if (_hasError == hasError) return;
            _hasError = hasError;
            if (hasError)
            {
                _targetBorder = UITheme.Danger;
                _borderColor = UITheme.Danger;
                Invalidate();
                return;
            }
            UpdateBorder(animate: false);
        }

        private void CheckHoverLeave()
        {
            if (IsDisposed) return;
            bool inside = IsHandleCreated && ClientRectangle.Contains(PointToClient(Cursor.Position));
            if (!inside && _hovered)
            {
                _hovered = false;
                UpdateBorder(animate: true);
            }
        }

        private Color ResolveBorderColor()
        {
            if (_hasError) return UITheme.Danger;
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
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); CheckHoverLeave(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); _child?.Focus(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UITheme.White);

            Color fill = Enabled ? UITheme.White : UITheme.Neutral100;
            Color border = _hasError ? UITheme.Danger : _borderColor;
            float bw = _focused && !_hasError ? 1.5f : 1f;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, _s(8));
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(border, bw)) g.DrawPath(pen, path);
        }
    }
}
