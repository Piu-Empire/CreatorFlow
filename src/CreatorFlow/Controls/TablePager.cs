using System.Drawing.Drawing2D;
using System.Drawing.Text;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

internal sealed class TablePager : Panel
{
    private const int PageSize = 10;
    private readonly PagerButton[] _buttons = new PagerButton[5];
    private int _page;
    private int _pages = 1;

    public event Action? PageChanged;
    public string Summary { get; private set; } = string.Empty;

    public TablePager()
    {
        BackColor = UITheme.Neutral50;
        for (int i = 0; i < _buttons.Length; i++)
        {
            var button = new PagerButton
            {
                Name = i == 0 ? "previousPage" : i == 4 ? "nextPage" : $"pageNumber{i}",
            };
            button.Click += (_, _) =>
            {
                _page = (int)button.Tag!;
                PageChanged?.Invoke();
            };
            _buttons[i] = button;
            Controls.Add(button);
        }
    }

    public void Attach(Control footer, Func<int> height)
    {
        footer.Controls.Add(this);
        footer.Resize += (_, _) => Position();
        Position();

        void Position()
        {
            int h = height();
            int w = Math.Min(h * 7, Math.Max(0, footer.Width - h * 2));
            SetBounds(footer.Width - w - h / 3, footer.Height - h + h / 8, w, h * 3 / 4);
        }
    }

    public void Reset() => _page = 0;

    public List<T> Slice<T>(List<T> items, int focusIndex = -1)
    {
        _pages = Math.Max(1, (items.Count + PageSize - 1) / PageSize);
        _page = Math.Min(_pages - 1, focusIndex >= 0 ? focusIndex / PageSize : _page);
        int start = _page * PageSize;
        int end = Math.Min(items.Count, start + PageSize);
        Summary = string.Format(Ui.T("PageRange"), items.Count == 0 ? 0 : start + 1, end, items.Count);
        ArrangeButtons();
        return items.GetRange(start, end - start);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Controls.Count == 5) ArrangeButtons();
    }

    private void ArrangeButtons()
    {
        int count = Math.Min(_pages, Width < Height * 7 ? 1 : 3);
        int first = Math.Clamp(_page - count / 2, 0, _pages - count);
        int unit = Width / (count + 4);
        int x = 0;
        for (int i = 0; i < _buttons.Length; i++)
        {
            var button = _buttons[i];
            bool arrow = i is 0 or 4;
            button.Visible = arrow || i <= count;
            if (!arrow && i > count) continue;
            int target = i == 0 ? _page - 1 : i == 4 ? _page + 1 : first + i - 1;
            button.Tag = target;
            button.Enabled = target >= 0 && target < _pages;
            button.Active = target == _page;
            button.Text = i == 0 ? Ui.T("Previous") : i == 4 ? Ui.T("Next") : (target + 1).ToString();
            int width = arrow ? unit * 2 : unit;
            button.SetBounds(x, 0, Math.Max(0, width - 4), Height);
            x += width;
        }
    }

    /// <summary>Nút phân trang tự vẽ, tô kín nền footer trước khi vẽ bo góc để không lộ pixel dư ở 4 góc.</summary>
    private sealed class PagerButton : Button
    {
        private bool _hovered;
        private bool _pressed;
        private bool _active;

        public bool Active
        {
            get => _active;
            set
            {
                if (_active == value) return;
                _active = value;
                Invalidate();
            }
        }

        public PagerButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            BackColor = UITheme.Neutral50;
            Font = UITheme.FontAuthLabel;
            Padding = Padding.Empty;
            UseMnemonic = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            _pressed = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            base.OnMouseDown(mevent);
            if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            base.OnMouseUp(mevent);
            if (_pressed) { _pressed = false; Invalidate(); }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            _hovered = false;
            _pressed = false;
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            if (Width <= 2 || Height <= 2) return;
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            float scale = DeviceDpi / 96f;
            int radius = (int)Math.Round(8 * scale);

            Color fill;
            Color fore;
            Color border;
            if (!Enabled)
            {
                fill = UITheme.Neutral100;
                fore = UITheme.Neutral400;
                border = UITheme.Neutral200;
            }
            else if (_active)
            {
                fill = _pressed ? UITheme.Neutral800 : _hovered ? UITheme.Neutral900 : UITheme.Black;
                fore = UITheme.White;
                border = Color.Transparent;
            }
            else
            {
                fill = _pressed || _hovered ? UITheme.Neutral200 : UITheme.Neutral100;
                fore = UITheme.Neutral800;
                border = UITheme.Neutral200;
            }

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UITheme.CreateRoundedRectanglePath(rect, radius))
            {
                using (var fillBrush = new SolidBrush(fill)) g.FillPath(fillBrush, path);
                if (border.A > 0)
                {
                    using var borderPen = new Pen(border, 1f);
                    g.DrawPath(borderPen, path);
                }
            }

            if (Focused && ShowFocusCues)
            {
                int inset = Math.Max(2, (int)Math.Round(2 * scale));
                var focusRect = new Rectangle(inset, inset, Math.Max(1, Width - 1 - inset * 2), Math.Max(1, Height - 1 - inset * 2));
                using var focusPath = UITheme.CreateRoundedRectanglePath(focusRect, Math.Max(4, radius - inset));
                using var focusPen = new Pen(_active ? UITheme.White : UITheme.Neutral900, Math.Max(1.4f, 1.5f * scale));
                g.DrawPath(focusPen, focusPath);
            }

            TextRenderer.DrawText(g, Text, Font,
                new Rectangle(0, 0, Width, Height), fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }
}
