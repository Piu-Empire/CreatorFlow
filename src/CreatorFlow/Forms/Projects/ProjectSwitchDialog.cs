using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class ProjectSwitchDialog : ProjectModalForm
{
    public ProjectSwitchDialog(string targetName, bool opening, bool discardChanges = false)
        : base(
            opening ? "Mở Project" : "Chuyển Project",
            "Xác nhận không gian làm việc bạn muốn truy cập.",
            opening ? "Mở Project" : "Chuyển Project",
            bodyHeight: discardChanges ? 220 : 176)
    {
        Body.AutoScroll = false;
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = discardChanges ? 2 : 1,
            BackColor = UITheme.White,
            Margin = Padding.Empty
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var previewCard = new ProjectPreviewCard(targetName, opening)
        {
            Dock = DockStyle.Top,
            Height = 84,
            Margin = new Padding(0, 0, 0, discardChanges ? 12 : 0)
        };
        stack.Controls.Add(previewCard, 0, 0);

        if (discardChanges)
        {
            stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var warn = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Text = "Lưu ý: Thay đổi hồ sơ/nội dung chưa lưu sẽ bị bỏ khi chuyển thành công.",
                Font = UITheme.FontAuthError,
                ForeColor = UITheme.Danger,
                BackColor = UITheme.AuthBannerErrorBg,
                Padding = new Padding(12, 8, 12, 8)
            };
            stack.Controls.Add(warn, 0, 1);
        }

        Body.Controls.Add(stack);
        Confirm.Click += (_, _) => DialogResult = DialogResult.OK;
    }

    private sealed class ProjectPreviewCard : Panel
    {
        private readonly string _name;
        private readonly bool _opening;

        public ProjectPreviewCard(string name, bool opening)
        {
            _name = name;
            _opening = opening;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UITheme.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(UITheme.White);

            float scale = DeviceDpi / 96f;
            int S(int px) => (int)Math.Round(px * scale);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = UITheme.CreateRoundedRectanglePath(rect, S(10)))
            {
                using var bg = new SolidBrush(UITheme.Neutral50);
                g.FillPath(bg, path);
                using var pen = new Pen(UITheme.Neutral200, 1f);
                g.DrawPath(pen, path);
            }

            int avSize = S(44);
            var avRect = new Rectangle(S(16), (Height - avSize) / 2, avSize, avSize);
            using (GraphicsPath avPath = UITheme.CreateRoundedRectanglePath(avRect, S(10)))
            using (var avBrush = new SolidBrush(UITheme.Black))
            {
                g.FillPath(avBrush, avPath);
            }
            string initial = string.IsNullOrWhiteSpace(_name) ? "P" : _name.Trim()[0].ToString().ToUpperInvariant();
            TextRenderer.DrawText(g, initial, UITheme.FontH3, avRect, UITheme.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            int textX = avRect.Right + S(14);
            int textW = Math.Max(40, Width - textX - S(16));
            string sub = _opening
                ? "Bạn đang mở không gian làm việc này."
                : "Bạn đang chuyển sang không gian làm việc này.";

            int nameH = TextRenderer.MeasureText(g, _name, UITheme.FontH3, new Size(textW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int subH = TextRenderer.MeasureText(g, sub, UITheme.FontAuthError, new Size(textW, 0), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int top = (Height - (nameH + S(4) + subH)) / 2;

            TextRenderer.DrawText(g, _name, UITheme.FontH3, new Rectangle(textX, top, textW, nameH), UITheme.AuthTextPrimary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, sub, UITheme.FontAuthError, new Rectangle(textX, top + nameH + S(4), textW, subH), UITheme.AuthTextSecondary,
                TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }
}
