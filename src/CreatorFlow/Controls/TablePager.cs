using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

internal sealed class TablePager : Panel
{
    private const int PageSize = 10;
    private readonly RoundedButton[] _buttons = new RoundedButton[5];
    private int _page;
    private int _pages = 1;

    public event Action? PageChanged;
    public string Summary { get; private set; } = string.Empty;

    public TablePager()
    {
        BackColor = UITheme.Neutral50;
        for (int i = 0; i < _buttons.Length; i++)
        {
            var button = new RoundedButton
            {
                Name = i == 0 ? "previousPage" : i == 4 ? "nextPage" : $"pageNumber{i}",
                Font = UITheme.FontAuthLabel, Padding = Padding.Empty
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
            button.Style = target == _page ? RoundButtonStyle.Primary : RoundButtonStyle.Secondary;
            button.Text = i == 0 ? Ui.T("Previous") : i == 4 ? Ui.T("Next") : (target + 1).ToString();
            int width = arrow ? unit * 2 : unit;
            button.SetBounds(x, 0, Math.Max(0, width - 4), Height);
            x += width;
        }
    }
}
