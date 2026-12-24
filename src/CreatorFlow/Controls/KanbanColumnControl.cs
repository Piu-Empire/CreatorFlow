using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Models.Enums;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// Một cột Kanban theo phong cách Monochrome Editorial:
/// - Header trắng 68px (chấm 7 sắc xám–đen khớp Summary + tên giai đoạn + badge số lượng + mô tả + nút + 28×28).
/// - Thân #F5F5F5 chứa danh sách thẻ cuộn dọc (khóa cuộn ngang, con lăn chuột không lan ra bảng ngang).
/// - Hỗ trợ trạng thái rỗng và trạng thái đang tải (3 thẻ skeleton #F5F5F5 bo 12px).
/// </summary>
public class KanbanColumnControl : UserControl
{
    public const int ColumnWidth = 340;
    private const int HeaderH = 68;
    private const int Radius = 12;
    private const int EmptyBodyH = 96;

    /// <summary>Chiều cao gọn của cột khi chưa có thẻ nào.</summary>
    public const int EmptyColumnHeight = HeaderH + EmptyBodyH + 12;

    private readonly ContentStatus _status;
    private readonly VerticalOnlyFlowPanel _cardsFlow;
    private int _cardCount;
    private bool _isLoading;
    private Rectangle _addButtonRect;
    private bool _addButtonHover;

    private bool _sourceAvailable = true;
    public bool SourceAvailable { get => _sourceAvailable; set { _sourceAvailable = value; Invalidate(); } }
    public ContentStatus Status => _status;
    public FlowLayoutPanel CardsFlow => _cardsFlow;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (_isLoading == value) return;
            _isLoading = value;
            _cardsFlow.Visible = !_isLoading && _cardCount > 0;
            Invalidate();
        }
    }

    /// <summary>Bấm nút "+" ở header cột. Không phát sinh nếu giai đoạn không cho tạo trực tiếp (VD Review).</summary>
    public event EventHandler? IdeaBankRequested;
    public event EventHandler<ContentStatus>? AddCardRequested;

    public KanbanColumnControl(ContentStatus status)
    {
        _status = status;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Width = ColumnWidth;
        BackColor = UITheme.Neutral50;
        Padding = new Padding(1, S(HeaderH), 1, S(12));

        _cardsFlow = new VerticalOnlyFlowPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = UITheme.ColumnBody,
            Padding = new Padding(12, 12, 12, 0),
        };
        _cardsFlow.SizeChanged += (_, _) => LayoutCards();
        Controls.Add(_cardsFlow);
        if (status == ContentStatus.Idea)
        {
            var ideas = new LinkLabel
            {
                Text = Ui.T("OpenIdeas"), LinkColor = UITheme.Neutral700, AutoSize = true,
                BackColor = UITheme.White, Font = UITheme.FontAuthLabel
            };
            ideas.Click += (_, _) => IdeaBankRequested?.Invoke(this, EventArgs.Empty);
            Controls.Add(ideas);
            void PositionLink() => ideas.Location = new Point(Width - S(52) - ideas.PreferredWidth, S(14));
            SizeChanged += (_, _) => PositionLink();
            ideas.TextChanged += (_, _) => PositionLink();
            Ui.Observe(ideas, () =>
            {
                ideas.Text = Ui.T("OpenIdeas");
                PositionLink();
            });
        }

        UpdateAddButtonRect();
    }

    private float ScaleFactor => DeviceDpi / 96f;
    private int S(int px) => (int)Math.Round(px * ScaleFactor);

    /// <summary>Cột Review không cho tạo trực tiếp — phải đi qua Submit for Review từ Editing.</summary>
    private bool CanAddDirectly => SourceAvailable && _status != ContentStatus.Review;

    private void UpdateAddButtonRect()
    {
        int btnSize = S(28);
        _addButtonRect = new Rectangle(Width - S(16) - btnSize, S(16), btnSize, btnSize);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int headerH = S(HeaderH);
        if (Padding.Top != headerH) Padding = new Padding(1, headerH, 1, S(12));
        UpdateAddButtonRect();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        Padding = new Padding(1, S(HeaderH), 1, S(12));
        UpdateAddButtonRect();
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hover = CanAddDirectly && _addButtonRect.Contains(e.Location);
        if (hover != _addButtonHover)
        {
            _addButtonHover = hover;
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_addButtonHover)
        {
            _addButtonHover = false;
            Cursor = Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button == MouseButtons.Left && CanAddDirectly && _addButtonRect.Contains(e.Location))
            AddCardRequested?.Invoke(this, _status);
    }

    public bool IsEmpty => _cardCount == 0;

    public void SetCardCount(int count)
    {
        _cardCount = count;
        _cardsFlow.Visible = !_isLoading && count > 0;
        Invalidate();
    }

    /// <summary>Xoá và dispose toàn bộ thẻ (tránh rò rỉ khi reload board).</summary>
    public void ClearCards()
    {
        var old = _cardsFlow.Controls.Cast<Control>().ToList();
        _cardsFlow.Controls.Clear();
        foreach (var c in old) c.Dispose();
    }

    /// <summary>Thẻ luôn rộng bằng vùng nội dung của cột (tự trừ thanh cuộn khi có).</summary>
    public void LayoutCards()
    {
        _cardsFlow.HorizontalScroll.Maximum = 0;
        _cardsFlow.HorizontalScroll.Enabled = false;
        _cardsFlow.HorizontalScroll.Visible = false;

        int w = _cardsFlow.ClientSize.Width - _cardsFlow.Padding.Horizontal;
        if (w <= 0) return;
        foreach (Control c in _cardsFlow.Controls)
        {
            if (c.Width != w) c.Width = w;
        }
    }

    private static Color GetStageShade(ContentStatus status) => UITheme.GetStageMonochromeShade(status);

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(UITheme.Neutral50);

        int r = S(Radius);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        using var outline = UITheme.CreateRoundedRectanglePath(bounds, r);

        // Thân cột (#F5F5F5)
        using (var bodyBrush = new SolidBrush(UITheme.ColumnBody))
            g.FillPath(bodyBrush, outline);

        // Header trắng (scale theo DPI để mô tả không bao giờ tràn qua đường kẻ dưới)
        int headerH = S(HeaderH);
        var state = g.Save();
        g.SetClip(outline);
        using (var headBrush = new SolidBrush(UITheme.White))
            g.FillRectangle(headBrush, 0, 0, Width, headerH);
        g.Restore(state);

        using (var divPen = new Pen(UITheme.Neutral200, 1f))
            g.DrawLine(divPen, 1, headerH - 1, Width - 2, headerH - 1);
        using (var borderPen = new Pen(UITheme.Neutral200, 1f))
            g.DrawPath(borderPen, outline);

        const TextFormatFlags flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        int padX = S(16);

        // Chấm tròn 8px mang sắc xám–đen của giai đoạn (khớp 100% với Summary)
        int dotSize = S(8);
        int titleY = S(14);
        int titleH = S(22);
        using (var dotBrush = new SolidBrush(GetStageShade(_status)))
            g.FillEllipse(dotBrush, padX, titleY + (titleH - dotSize) / 2, dotSize, dotSize);

        // Tên giai đoạn (10pt Semibold #0A0A0A) + badge số lượng
        int titleX = padX + dotSize + S(8);
        string title = UITheme.GetStageDisplayName(_status);
        Size titleSize = TextRenderer.MeasureText(g, title, UITheme.FontAuthBodySemibold, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        int maxTitleW = Math.Max(S(40), _addButtonRect.Left - titleX - S(40));
        int drawTitleW = Math.Min(titleSize.Width + S(2), maxTitleW);
        TextRenderer.DrawText(g, title, UITheme.FontAuthBodySemibold, new Rectangle(titleX, titleY, drawTitleW, titleH), UITheme.AuthTextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | flags);

        string countStr = SourceAvailable ? _cardCount.ToString() : "—";
        Size countSize = TextRenderer.MeasureText(g, countStr, UITheme.FontAuthLabel, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        int countH = S(20);
        var countRect = new Rectangle(titleX + drawTitleW + S(8), titleY + (titleH - countH) / 2, Math.Max(S(22), countSize.Width + S(12)), countH);
        using (var countBrush = new SolidBrush(UITheme.Neutral100))
        using (var countPath = UITheme.CreateRoundedRectanglePath(countRect, S(6)))
            g.FillPath(countBrush, countPath);
        TextRenderer.DrawText(g, countStr, UITheme.FontAuthLabel, countRect, UITheme.Neutral600,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | flags);

        // Mô tả giai đoạn (9pt #737373)
        int subW = Math.Max(S(60), _addButtonRect.Left - padX - S(8));
        TextRenderer.DrawText(g, UITheme.GetStageSubtitle(_status), UITheme.FontAuthError,
            new Rectangle(padX, S(40), subW, S(18)), UITheme.AuthTextSecondary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | flags);

        // Nút + (28×28, bo 6px, tự ẩn khi !CanAddDirectly như cột Review)
        if (CanAddDirectly)
        {
            if (_addButtonHover)
            {
                using var hb = new SolidBrush(UITheme.Neutral100);
                using var hp = UITheme.CreateRoundedRectanglePath(_addButtonRect, S(6));
                using var hpen = new Pen(UITheme.Neutral900, 1f);
                g.FillPath(hb, hp);
                g.DrawPath(hpen, hp);
            }
            int plusInset = S(6);
            var plusRect = new Rectangle(_addButtonRect.X + plusInset, _addButtonRect.Y + plusInset, Math.Max(8, _addButtonRect.Width - plusInset * 2), Math.Max(8, _addButtonRect.Height - plusInset * 2));
            UIIcons.Plus(g, plusRect, _addButtonHover ? UITheme.Black : UITheme.Neutral600, 1.8f);
        }

        // Trạng thái đang tải: 3 khối skeleton đơn sắc đồng bộ 100% với trang Tổng quan (Summary)
        if (_isLoading)
        {
            int skPad = S(12);
            int skW = Math.Max(S(80), Width - skPad * 2 - 2);
            int skH = S(96);
            int skY = headerH + skPad;
            for (int i = 0; i < 3; i++)
            {
                if (skY + skH > Height - skPad) break;
                var skRect = new Rectangle(skPad + 1, skY, skW, skH);
                using var skPath = UITheme.CreateRoundedRectanglePath(skRect, S(12));
                using var skBrush = new SolidBrush(UITheme.SkeletonFill);
                g.FillPath(skBrush, skPath);
                skY += skH + skPad;
            }
            return;
        }

        // Trạng thái rỗng: căn giữa dọc + ngang, 9pt #737373, giữ nguyên chữ hiện có
        if (_cardCount == 0)
        {
            var bodyRect = new Rectangle(1, headerH, Width - 2, Math.Max(S(EmptyBodyH), Height - headerH - S(12)));
            TextRenderer.DrawText(
                g,
                SourceAvailable ? Ui.T("NoContentAtThisStage") : Ui.T("NoDataSourceConnected"),
                UITheme.FontAuthError,
                bodyRect,
                UITheme.AuthTextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// FlowLayoutPanel chỉ cuộn dọc: con lăn chuột thường luôn bị giữ lại trong cột
    /// (kể cả khi đã chạm đầu/cuối) để không làm bảng trượt ngang ngoài ý muốn.
    /// </summary>
    private sealed class VerticalOnlyFlowPanel : FlowLayoutPanel
    {
        public VerticalOnlyFlowPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if ((ModifierKeys & Keys.Shift) == Keys.Shift)
            {
                base.OnMouseWheel(e);
                return;
            }

            base.OnMouseWheel(e);
            if (e is HandledMouseEventArgs handled)
            {
                handled.Handled = true;
            }
        }
    }
}
