using System.Drawing.Drawing2D;
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Board;

/// <summary>
/// Dialog dùng chung cho Approve/Reject 1 Review (mục 7 UX spec).
/// Reject bắt buộc phải nhập Feedback trước khi cho phép đóng dialog với kết quả Reject.
/// Caller đọc <see cref="Approved"/> và <see cref="Feedback"/> sau khi ShowDialog() trả về DialogResult.OK.
/// </summary>
public partial class ReviewDecisionDialog : Form
{
    private Panel? _feedbackFrame;
    private bool _feedbackFocused;

    public bool Approved { get; private set; }
    public string Feedback => txtFeedback.Text.Trim();

    public ReviewDecisionDialog(string contentCodeAndTitle, string reviewInfo)
    {
        InitializeComponent();
        lblContentTitle.Text = contentCodeAndTitle;
        lblReviewInfo.Text = reviewInfo;
        ApplyMonochromeEditorialStyle();
    }

    private void ApplyMonochromeEditorialStyle()
    {
        DoubleBuffered = true;
        Text = "CreatorFlow — " + Ui.T("ReviewTitle");
        btnApprove.Text = Ui.T("Approve");
        btnReject.Text = Ui.T("Reject");
        btnCancel.Text = Ui.T("Close");
        lblFeedback.Text = Ui.T("ReviewReason");
        BackColor = UITheme.White;
        ClientSize = new Size(580, 356);
        StartPosition = FormStartPosition.CenterParent;

        int pad = 28;
        int innerW = ClientSize.Width - pad * 2;

        // Header: tiêu đề đồng bộ UITheme.FontAuthTitle + info + đường kẻ mảnh
        lblContentTitle.Font = UITheme.FontAuthTitle;
        lblContentTitle.ForeColor = UITheme.AuthTextPrimary;
        lblContentTitle.UseMnemonic = false;
        lblContentTitle.AutoEllipsis = true;
        int titleHeight = Math.Clamp(TextRenderer.MeasureText(lblContentTitle.Text, lblContentTitle.Font,
            new Size(innerW, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 6,
            38, lblContentTitle.Font.Height * 3 + 6);
        int extra = titleHeight - 38;
        ClientSize = new Size(ClientSize.Width, ClientSize.Height + extra);
        lblContentTitle.SetBounds(pad - 2, 20, innerW + 2, titleHeight);
        lblContentTitle.Click += (_, _) => MessageBox.Show(this, lblContentTitle.Text, Text);

        lblReviewInfo.Font = UITheme.FontAuthBody;
        lblReviewInfo.ForeColor = UITheme.AuthTextSecondary;
        lblReviewInfo.UseMnemonic = false;
        lblReviewInfo.AutoEllipsis = true;
        lblReviewInfo.SetBounds(pad, 62 + extra, innerW, 22);

        var topDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(pad, 92 + extra, innerW, 1)
        };
        Controls.Add(topDivider);

        lblFeedback.Font = UITheme.FontAuthLabel;
        lblFeedback.ForeColor = UITheme.Neutral600;
        lblFeedback.UseMnemonic = false;
        lblFeedback.SetBounds(pad, 108 + extra, innerW, 20);

        // Khung bo 8px tự vẽ viền focus #171717 bọc txtFeedback
        _feedbackFrame = new Panel
        {
            BackColor = UITheme.White,
            Bounds = new Rectangle(pad, 134 + extra, innerW, 114),
            Padding = new Padding(12, 10, 12, 10)
        };
        _feedbackFrame.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color border = _feedbackFocused ? UITheme.Neutral900 : UITheme.Neutral300;
            float bw = _feedbackFocused ? 1.5f : 1f;
            using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, _feedbackFrame.Width - 1, _feedbackFrame.Height - 1), 8);
            using var fill = new SolidBrush(UITheme.White);
            using var pen = new Pen(border, bw);
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        };
        _feedbackFrame.Click += (_, _) => txtFeedback.Focus();

        Controls.Remove(txtFeedback);
        txtFeedback.BorderStyle = BorderStyle.None;
        txtFeedback.BackColor = UITheme.White;
        txtFeedback.ForeColor = UITheme.AuthTextPrimary;
        txtFeedback.Font = UITheme.FontAuthBody;
        txtFeedback.Dock = DockStyle.Fill;
        txtFeedback.GotFocus += (_, _) => { _feedbackFocused = true; _feedbackFrame.Invalidate(); };
        txtFeedback.LostFocus += (_, _) => { _feedbackFocused = false; _feedbackFrame.Invalidate(); };
        txtFeedback.TextChanged += (_, _) => { if (!string.IsNullOrEmpty(lblError.Text)) lblError.Text = string.Empty; };
        _feedbackFrame.Controls.Add(txtFeedback);
        Controls.Add(_feedbackFrame);

        lblError.Font = UITheme.FontAuthError;
        lblError.ForeColor = UITheme.Danger;
        lblError.UseMnemonic = false;
        lblError.SetBounds(pad, 254 + extra, innerW, 20);

        var bottomDivider = new Panel
        {
            BackColor = UITheme.Neutral200,
            Bounds = new Rectangle(pad, 282 + extra, innerW, 1)
        };
        Controls.Add(bottomDivider);

        // Hàng nút chân form cao 40px, thẳng mép trái/phải
        int btnY = 298 + extra;
        int btnH = 40;
        btnApprove.Font = UITheme.FontAuthBodySemibold;
        btnApprove.Style = RoundButtonStyle.Primary;
        btnApprove.SetBounds(pad, btnY, 210, btnH);

        btnReject.Font = UITheme.FontAuthBodySemibold;
        btnReject.Style = RoundButtonStyle.Danger;
        btnReject.SetBounds(pad + 222, btnY, 178, btnH);

        btnCancel.Font = UITheme.FontAuthBodySemibold;
        btnCancel.Style = RoundButtonStyle.Secondary;
        btnCancel.SetBounds(ClientSize.Width - pad - 110, btnY, 110, btnH);
    }

    private void btnApprove_Click(object? sender, EventArgs e)
    {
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

        Approved = false;
        DialogResult = DialogResult.OK;
        Close();
    }
}
