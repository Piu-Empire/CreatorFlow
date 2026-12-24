using System.Drawing.Drawing2D;
using CreatorFlow.Controls;
using CreatorFlow.Helpers;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class DeleteProjectDialog : ProjectModalForm
{
    private static string WarningText => Ui.T("TheProjectContentAssignmentsReviewsHistoryMetrics");
    private const int CardWidth = 544;
    private const int CardTextWidth = 468;
    private const int ProjectCardHeight = 52;
    private const int FieldHeight = 40;

    public DeleteProjectDialog(string projectName)
        : base(Ui.T("DeleteProjectPermanently"), Ui.T("ThisCannotBeUndone"), Ui.T("DeletePermanently"), MeasureBodyHeight(), false, true)
    {
        Confirm.Style = RoundButtonStyle.Danger;
        Confirm.Width = Math.Max(Confirm.Width, TextRenderer.MeasureText(Confirm.Text, Confirm.Font).Width + 24);
        Confirm.Enabled = false;

        int warningTextH = TextRenderer.MeasureText(WarningText, UITheme.FontAuthBody,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        int warningCardH = Math.Max(24, warningTextH) + 32;
        int labelH = TextRenderer.MeasureText("Ag", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int totalH = warningCardH + 12 + ProjectCardHeight + 18 + labelH + 6 + FieldHeight;

        var root = new Panel
        {
            Dock = DockStyle.Top,
            Height = totalH,
            BackColor = UITheme.White,
        };

        // 1. Thẻ cảnh báo
        var warningCard = new RoundedPanel
        {
            Location = new Point(0, 0),
            Size = new Size(CardWidth, warningCardH),
            FillColor = UITheme.AuthBannerErrorBg,
            BorderColor = UITheme.AuthBannerErrorBorder,
            BorderWidth = 1f,
            Radius = 8,
            BackColor = UITheme.White,
        };

        int iconSize = 24;
        int iconTop = 16 + Math.Max(0, (warningTextH - iconSize) / 2);
        var warningIcon = new Panel
        {
            Location = new Point(20, iconTop),
            Size = new Size(iconSize, iconSize),
            BackColor = UITheme.AuthBannerErrorBg,
        };
        warningIcon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            UIIcons.Warning(e.Graphics, new Rectangle(0, 0, warningIcon.Width - 1, warningIcon.Height - 1), UITheme.Danger);
        };

        var warningLabel = new Label
        {
            Location = new Point(56, 16),
            Size = new Size(CardTextWidth, warningTextH),
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.Danger,
            BackColor = UITheme.AuthBannerErrorBg,
            AutoSize = false,
            UseMnemonic = false,
            Text = WarningText,
        };
        warningCard.Controls.AddRange([warningIcon, warningLabel]);
        root.Controls.Add(warningCard);

        // 2. Tên Project cần xóa
        int projectCardTop = warningCardH + 12;
        var projectCard = new RoundedPanel
        {
            Location = new Point(0, projectCardTop),
            Size = new Size(CardWidth, ProjectCardHeight),
            FillColor = UITheme.Neutral50,
            BorderColor = UITheme.Neutral200,
            BorderWidth = 1f,
            Radius = 8,
            BackColor = UITheme.White,
        };
        var projectLabel = new Label
        {
            Location = new Point(18, 0),
            Size = new Size(CardWidth - 36, ProjectCardHeight),
            Font = UITheme.FontAuthBodySemibold,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false,
            Text = projectName,
        };
        projectCard.Controls.Add(projectLabel);
        root.Controls.Add(projectCard);

        // 3. Nhãn + ô nhập xác nhận
        int labelTop = projectCardTop + ProjectCardHeight + 18;
        var fieldLabel = new Label
        {
            Location = new Point(0, labelTop),
            Size = new Size(CardWidth, labelH),
            Font = UITheme.FontAuthLabel,
            ForeColor = UITheme.Neutral600,
            BackColor = UITheme.White,
            AutoSize = false,
            UseMnemonic = false,
            Text = Ui.T("TypeTheExactProjectNameToConfirm"),
        };
        root.Controls.Add(fieldLabel);

        var input = new TextBox
        {
            MaxLength = 0,
            AccessibleName = Ui.T("EnterTheExactProjectName"),
            BorderStyle = BorderStyle.None,
            BackColor = UITheme.White,
            ForeColor = UITheme.AuthTextPrimary,
            Font = UITheme.FontAuthBody,
        };
        var field = new RoundedFieldBox
        {
            Location = new Point(0, labelTop + labelH + 6),
            Size = new Size(CardWidth, FieldHeight),
        };
        int px = 12;
        int textH = input.PreferredHeight;
        input.SetBounds(px, (FieldHeight - textH) / 2, CardWidth - px * 2, textH);
        field.AttachChild(input);
        root.Controls.Add(field);

        Body.Controls.Add(root);

        input.TextChanged += (_, _) => Confirm.Enabled = string.Equals(input.Text, projectName, StringComparison.Ordinal);
        Confirm.Click += (_, _) => { if (Confirm.Enabled) DialogResult = DialogResult.OK; };
        // Đặt sau handler Shown của base để con trỏ vào ô xác nhận thay vì nút đang bị khóa.
        Shown += (_, _) => input.Focus();

        // Header/footer có thể cao hơn ở DPI > 100%: nới ClientSize để body không bị cắt.
        Load += (_, _) =>
        {
            PerformLayout();
            int needed = Body.Padding.Top + root.Height + Body.Padding.Bottom;
            int delta = needed - Body.ClientSize.Height;
            if (delta > 0)
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + delta);
        };
    }

    private static int MeasureWarningCardHeight()
    {
        int warningTextH = TextRenderer.MeasureText(WarningText, UITheme.FontAuthBody,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        return Math.Max(24, warningTextH) + 32;
    }

    private static int MeasureBodyHeight()
    {
        int labelH = TextRenderer.MeasureText("Ag", UITheme.FontAuthLabel, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
        int contentH = MeasureWarningCardHeight() + 12 + ProjectCardHeight + 18 + labelH + 6 + FieldHeight;
        return contentH + 36;
    }

    /// <summary>Khung bo 8px bọc TextBox: viền #D4D4D4 → hover #A3A3A3 → focus 1.5px #171717.</summary>
    private sealed class RoundedFieldBox : Panel
    {
        private Control? _child;
        private bool _focused;
        private bool _hovered;
        private Color _borderColor = UITheme.Neutral300;
        private Color _targetBorder = UITheme.Neutral300;

        public RoundedFieldBox()
        {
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
        }

        private Color ResolveBorderColor()
        {
            if (_child?.Enabled == false) return UITheme.Neutral200;
            if (_focused) return UITheme.Neutral900;
            if (_hovered) return UITheme.Neutral400;
            return UITheme.Neutral300;
        }

        private void UpdateBorder(bool animate)
        {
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
            float bw = _focused ? 1.5f : 1f;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UITheme.CreateRoundedRectanglePath(rect, 8);
            using (var bg = new SolidBrush(fill)) g.FillPath(bg, path);
            using (var pen = new Pen(_borderColor, bw)) g.DrawPath(pen, path);
        }
    }
}
