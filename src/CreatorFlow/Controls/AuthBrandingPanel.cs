using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Panel branding bên trái cố định cho cụm Auth & Chọn Project.
/// Nền đen than tối giản, 3 dòng thông tin ngăn cách bằng đường kẻ mảnh,
/// và thanh Segmented Tab 4 giai đoạn (Script / Production / Editing / Review) bấm chuyển đổi qua lại được.
/// </summary>
public sealed class AuthBrandingPanel : Panel
{
    private static readonly Color PanelBg = ColorTranslator.FromHtml("#0D0D10");
    private static readonly Color DividerColor = Color.FromArgb(30, 255, 255, 255);
    private static readonly Color TextSubtle = ColorTranslator.FromHtml("#A3A3A3");
    private static readonly Color TextDesc = ColorTranslator.FromHtml("#8A8A93");
    private static readonly Color TabBarBg = ColorTranslator.FromHtml("#141418");
    private static readonly Color TabBarBorder = ColorTranslator.FromHtml("#26262B");
    private static readonly Color TabActiveBg = ColorTranslator.FromHtml("#232329");
    private static readonly Color TabActiveBorder = ColorTranslator.FromHtml("#3A3A42");

    private sealed record StageContent(string Name, Color Dot, (string Title, string Sub)[] Items);

    // Đồng bộ tên tiếng Việt & thang chấm đơn sắc (trắng–xám tương phản trên nền tối #0D0D10) với Summary & Board
    private static readonly StageContent[] Stages =
    {
        new("Kịch bản", ColorTranslator.FromHtml("#737373"), new[]
        {
            ("Ngân hàng ý tưởng tập trung", "Lưu trữ, phân loại và chuyển đổi ý tưởng thành kịch bản nhanh chóng."),
            ("Trợ lý AI gợi ý kịch bản", "Xây dựng dàn ý, mở đầu thu hút và tối ưu nội dung ngay trong trình soạn thảo."),
            ("Liên kết nguồn & tài liệu", "Gắn tài liệu tham khảo và tái sử dụng nội dung gốc minh bạch.")
        }),
        new("Sản xuất", ColorTranslator.FromHtml("#A3A3A3"), new[]
        {
            ("Quy trình sản xuất trực quan", "Ý tưởng, kịch bản, sản xuất và xuất bản trên một bảng."),
            ("Phân công & lịch sản xuất", "Giao việc rõ ràng cho từng thành viên và theo dõi hạn chót sát sao."),
            ("Phối hợp đa nền tảng", "Chuẩn bị nội dung đồng bộ cho YouTube, TikTok, Facebook và Instagram.")
        }),
        new("Hậu kỳ", ColorTranslator.FromHtml("#D4D4D4"), new[]
        {
            ("Quản lý bản dựng & hậu kỳ", "Theo dõi tiến độ cắt dựng, chỉnh màu và hoàn thiện từng phiên bản."),
            ("Ghi chú chỉnh sửa chi tiết", "Lưu lại mọi yêu cầu sửa đổi rõ ràng, không thất lạc phản hồi."),
            ("Tái sử dụng nội dung thông minh", "Tạo clip ngắn phái sinh từ nội dung nguồn mà không thay đổi bản gốc.")
        }),
        new("Kiểm duyệt", ColorTranslator.FromHtml("#FFFFFF"), new[]
        {
            ("Kiểm duyệt & phân quyền rõ ràng", "Phản hồi trực tiếp, theo dõi phiên bản và lịch sử minh bạch."),
            ("Vòng lặp phản hồi chuẩn xác", "Từ chối kèm góp ý bắt buộc và gửi duyệt lại không ghi đè lịch sử cũ."),
            ("Sẵn sàng xuất bản & đo lường", "Chốt nội dung đạt chuẩn và theo dõi hiệu suất trên từng nền tảng.")
        })
    };

    private int _selectedStageIndex; // Mặc định 0 = Script
    private int _hoveredStageIndex = -1;
    private readonly Rectangle[] _tabRects = new Rectangle[4];
    private int? _verticalCenterY;

    public int? VerticalCenterY
    {
        get => _verticalCenterY;
        set
        {
            if (_verticalCenterY == value) return;
            _verticalCenterY = value;
            Invalidate();
        }
    }

    public AuthBrandingPanel()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = PanelBg;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hit = HitTestTab(e.Location);
        if (hit != _hoveredStageIndex)
        {
            _hoveredStageIndex = hit;
            Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoveredStageIndex != -1)
        {
            _hoveredStageIndex = -1;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int hit = HitTestTab(e.Location);
        if (hit >= 0 && hit != _selectedStageIndex)
        {
            _selectedStageIndex = hit;
            Invalidate();
        }
    }

    private int HitTestTab(Point pt)
    {
        for (int i = 0; i < _tabRects.Length; i++)
        {
            if (_tabRects[i].Contains(pt)) return i;
        }
        return -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(PanelBg);

        float scale = DeviceDpi / 96f;
        int S(int px) => (int)Math.Round(px * scale);

        int blockWidth = Math.Min(S(460), Math.Max(1, ClientSize.Width - S(64)));
        int left = Math.Max(S(32), (ClientSize.Width - blockWidth) / 2);

        TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;

        string line1 = Ui.Label("Từ ý tưởng đến");
        string line2 = Ui.Label("nội dung hoàn chỉnh.");
        string descText = Ui.T("BrandIntro");

        int logoSize = S(36);
        int lineH = TextRenderer.MeasureText(g, line1, UITheme.FontAuthHero, new Size(blockWidth, 0), flags).Height;
        int lineStep = lineH + S(2);
        Size descSize = TextRenderer.MeasureText(g, descText, UITheme.FontAuthBody, new Size(blockWidth, 0), flags);

        int rowH = S(78);
        int tabBarH = S(48);

        int totalHeight =
            logoSize + S(32) +
            lineStep * 2 + S(16) +
            descSize.Height + S(28) +
            rowH * 3 + S(28) +
            tabBarH;

        int centerY = _verticalCenterY ?? (ClientSize.Height / 2);
        int y = Math.Max(S(32), centerY - totalHeight / 2);

        // 1. Logo ô vuông trắng 36px bo 10px + "CreatorFlow"
        var logoRect = new Rectangle(left, y, logoSize, logoSize);
        using (GraphicsPath logoPath = UITheme.CreateRoundedRectanglePath(logoRect, S(10)))
        using (var whiteBrush = new SolidBrush(UITheme.White))
        {
            g.FillPath(whiteBrush, logoPath);
        }
        TextRenderer.DrawText(
            g, "C", UITheme.FontAuthLogoMark, logoRect, UITheme.Black,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            g, "CreatorFlow", UITheme.FontAuthBrandName,
            new Rectangle(left + logoSize + S(14), y, blockWidth - logoSize - S(14), logoSize),
            UITheme.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        y += logoSize + S(32);

        // 2. Tiêu đề 2 dòng trắng tinh + mô tả 2 dòng
        TextRenderer.DrawText(g, line1, UITheme.FontAuthHero, new Rectangle(left, y, blockWidth, lineH + S(4)), UITheme.White, flags);
        TextRenderer.DrawText(g, line2, UITheme.FontAuthHero, new Rectangle(left, y + lineStep, blockWidth, lineH + S(4)), UITheme.White, flags);
        y += lineStep * 2 + S(16);

        TextRenderer.DrawText(g, descText, UITheme.FontAuthBody, new Rectangle(left, y, blockWidth, descSize.Height + S(4)), TextSubtle, flags);
        y += descSize.Height + S(28);

        // 3. 3 dòng thông tin theo Stage đang chọn, ngăn cách bằng đường kẻ mảnh 1px
        StageContent activeStage = Stages[_selectedStageIndex];
        using (var divPen = new Pen(DividerColor, 1f))
        {
            g.DrawLine(divPen, left, y, left + blockWidth, y);

            for (int i = 0; i < activeStage.Items.Length; i++)
            {
                var (title, sub) = activeStage.Items[i];
                title = Ui.Label(title);
                sub = Ui.Label(sub);
                TextRenderer.DrawText(
                    g, title, UITheme.FontAuthFeatureTitle,
                    new Rectangle(left, y + S(16), blockWidth, S(22)),
                    UITheme.White, TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(
                    g, sub, UITheme.FontAuthFeatureSub,
                    new Rectangle(left, y + S(42), blockWidth, S(20)),
                    TextDesc, TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

                y += rowH;
                g.DrawLine(divPen, left, y, left + blockWidth, y);
            }
        }

        // 4. Thanh Segmented Tab 4 nút (Script / Production / Editing / Review)
        y += S(28);
        var barRect = new Rectangle(left, y, blockWidth, tabBarH);
        using (GraphicsPath barPath = UITheme.CreateRoundedRectanglePath(barRect, S(12)))
        using (var barBg = new SolidBrush(TabBarBg))
        using (var barPen = new Pen(TabBarBorder, 1f))
        {
            g.FillPath(barBg, barPath);
            g.DrawPath(barPen, barPath);
        }

        int innerPad = S(6);
        int tabGap = S(4);
        int tabW = (blockWidth - innerPad * 2 - tabGap * 3) / 4;
        int tabH = tabBarH - innerPad * 2;
        int dotSize = S(7);

        for (int i = 0; i < Stages.Length; i++)
        {
            int tx = left + innerPad + i * (tabW + tabGap);
            var tabRect = new Rectangle(tx, y + innerPad, tabW, tabH);
            _tabRects[i] = tabRect;

            bool isSelected = i == _selectedStageIndex;
            bool isHovered = i == _hoveredStageIndex;

            if (isSelected)
            {
                using GraphicsPath tPath = UITheme.CreateRoundedRectanglePath(tabRect, S(8));
                using var tBg = new SolidBrush(TabActiveBg);
                using var tPen = new Pen(TabActiveBorder, 1f);
                g.FillPath(tBg, tPath);
                g.DrawPath(tPen, tPath);
            }

            Font labelFont = isSelected ? UITheme.FontAuthLabel : UITheme.FontAuthFeatureSub;
            Color labelColor = isSelected ? UITheme.White : (isHovered ? UITheme.Neutral200 : TextSubtle);
            Size labelSize = TextRenderer.MeasureText(g, Ui.Label(Stages[i].Name), labelFont, Size.Empty, TextFormatFlags.NoPadding);

            int contentW = dotSize + S(7) + labelSize.Width;
            int startX = tabRect.Left + (tabRect.Width - contentW) / 2;
            int dotY = tabRect.Top + (tabRect.Height - dotSize) / 2;

            using (var dotBrush = new SolidBrush(Stages[i].Dot))
            {
                g.FillEllipse(dotBrush, startX, dotY, dotSize, dotSize);
            }

            TextRenderer.DrawText(
                g, Ui.Label(Stages[i].Name), labelFont,
                new Rectangle(startX + dotSize + S(7), tabRect.Top, labelSize.Width + S(4), tabRect.Height),
                labelColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }
}
