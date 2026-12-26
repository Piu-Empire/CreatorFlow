using System.Drawing.Drawing2D;
using CreatorFlow.Models;
using CreatorFlow.Models.Enums;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls
{
    /// <summary>
    /// Màn hình Lịch Content (khung do Designer dựng, logic + theme ở đây).
    /// Quy ước ranh giới: file này không sửa Controls trong .Designer.cs,
    /// chỉ đọc/ghi thuộc tính + gắn sự kiện; font/màu chữ ép UITheme tại ApplyTheme.
    /// </summary>
    public partial class CalendarControl : UserControl, IMessageFilter
    {
        private const int WmLeftButtonDown = 0x0201;
        private const int WmRightButtonDown = 0x0204;
        private const int WmMiddleButtonDown = 0x0207;
        private const int WmNcLeftButtonDown = 0x00A1;
        private const int WmNcRightButtonDown = 0x00A4;
        private const int WmNcMiddleButtonDown = 0x00A7;
        private const int WmKeyDown = 0x0100;
        private static string[] PlatformItems =>
            [Ui.T("All"), "TikTok", "YouTube", "Facebook", "Instagram"];

        private readonly (string Label, ContentStatus Status)[] StatusItems =
        [
            (Ui.T("All"), ContentStatus.Idea),
            (Ui.T("Idea"), ContentStatus.Idea),
            (Ui.T("Script"), ContentStatus.Script),
            (Ui.T("Production"), ContentStatus.Production),
            (Ui.T("Editing"), ContentStatus.Editing),
            (Ui.T("Review"), ContentStatus.Review),
            (Ui.T("Ready"), ContentStatus.Ready),
            (Ui.T("Published2"), ContentStatus.Published),
            (Ui.T("Archived"), ContentStatus.Archived),
        ];

        private readonly CalendarGridView _grid = new();
        private readonly SegmentedControl _segView = new();
        private CalendarView _view = CalendarView.Month;
        private DateTime _cursor = DateTime.Today;
        private string _stateAction = string.Empty;

        // Panel bộ lọc mở từ nút "Bộ lọc"; dựng 1 lần rồi host trong ToolStripDropDown.
        private readonly CalendarFilterPanel _filterPanel = new();
        private ToolStripDropDown? _filterMenu;
        private ToolStripControlHost? _filterHost;
        private bool _filterMessageFilterAdded;
        private Form? _trackedOwnerForm;

        /// <summary>Nguồn cards dùng chung với Board (BoardForm gán khi mở màn hình; null = chưa chọn project).</summary>
        public Func<List<ContentBoardCard>?>? CardProvider { get; set; }
        public string? UnavailableReason { get; set; }

        /// <summary>BoardForm đăng ký để mở Drawer chi tiết khi click chip.</summary>
        public event Action<long>? ContentOpened;

        public CalendarControl()
        {
            InitializeComponent();
            ApplyTheme();
            _grid.Dock = DockStyle.Fill;
            pnlGridHost.Controls.Add(_grid);
            _grid.ChipClicked += id => ContentOpened?.Invoke(id);
            _grid.MoreClicked += date =>
            {
                _cursor = date;
                if (_segView.SelectedIndex == 2) RefreshData();
                else _segView.SelectedIndex = 2;
            };
            _segView.Items.Clear();
            _segView.Items.AddRange([Ui.T("Month"), Ui.T("Week"), Ui.T("Day")]);
            _segView.Width = _segView.MeasureTotalWidth();
            _segView.SelectedIndexChanged += (_, _) =>
            {
                _view = (CalendarView)_segView.SelectedIndex;
                RefreshData();
            };
            pnlState.BringToFront();
            searchBox.PlaceholderText = Ui.T("WorkspaceSearchByTitleOrContentCode");
            searchBox.TextChanged += (_, _) => RefreshData();
            btnFilter.Click += (_, _) => ToggleFilterMenu();
            _filterPanel.SetPlatforms(PlatformItems);
            _filterPanel.SetStatuses(StatusItems);
            _filterPanel.FiltersChanged += (_, _) => RefreshData();
            btnToday.Click += (_, _) => { _cursor = DateTime.Today; RefreshData(); };
            btnPrev.Click += (_, _) => Shift(-1);
            btnNext.Click += (_, _) => Shift(1);
            btnState.Click += (_, _) =>
            {
                if (_stateAction == "clear")
                {
                    _filterPanel.Reset();
                    searchBox.Clear();
                }

                RefreshData();
            };
            pnlState.Resize += (_, _) => ArrangeState();
            VisibleChanged += (_, _) => { if (!Visible) CloseFilterMenu(); };
        }

        /// <summary>Font/màu chữ ép theo UITheme (Designer chỉ giữ khung + chữ + vị trí).</summary>
        private void ApplyTheme()
        {
            BackColor = UITheme.Neutral50;
            lblTitle.Font = UITheme.FontAuthTitle;
            lblTitle.ForeColor = UITheme.AuthTextPrimary;
            lblTitle.BackColor = UITheme.Neutral50;
            lblDesc.Font = UITheme.FontAuthBody;
            lblDesc.ForeColor = UITheme.AuthTextSecondary;
            lblDesc.BackColor = UITheme.Neutral50;
            _segView.Font = UITheme.FontAuthBody;
            lblSummary.Font = UITheme.FontAuthBody;
            lblSummary.ForeColor = UITheme.Neutral600;
            lblSummary.BackColor = UITheme.Neutral50;
            lblPage.Font = UITheme.FontAuthBodySemibold;
            lblPage.ForeColor = UITheme.AuthTextPrimary;
            lblPage.BackColor = UITheme.Neutral50;
            lblStateTitle.Font = UITheme.FontAuthBodySemibold;
            lblStateTitle.ForeColor = UITheme.AuthTextPrimary;
            lblStateTitle.BackColor = UITheme.White;
            lblStateSub.Font = UITheme.FontAuthBody;
            lblStateSub.ForeColor = UITheme.Neutral600;
            lblStateSub.BackColor = UITheme.White;
            pnlGridHost.BackColor = UITheme.White;
            pnlState.BackColor = UITheme.White;
            pnlPager.BackColor = UITheme.Neutral50;
            pnlCalendarCard.BackColor = UITheme.White;
        }

        /// <summary>Tải lại từ provider (BoardForm gọi khi mở màn hình và khi Drawer đóng).</summary>
        public void RefreshData() => RefreshData(preserveScroll: false);

        internal void RefreshData(bool preserveScroll)
        {
            if (UnavailableReason is { } unavailable)
            {
                ShowState("empty", Ui.T("DataUnavailable"), unavailable, null, string.Empty);
                return;
            }
            List<ContentBoardCard>? cards;
            try
            {
                cards = CardProvider?.Invoke();
            }
            catch
            {
                ShowState("error", Ui.T("UnableToLoadData"), Ui.T("CheckYourConnectionAndTryAgain"), Ui.T("Retry"), "retry");
                return;
            }

            if (cards is null)
            {
                ShowState("empty", Ui.T("NoProjectSelected2"), Ui.T("SelectAProjectToSeeTheSchedule"), null, string.Empty);
                return;
            }

            RebuildFilterOptions(cards);
            List<ContentBoardCard> filtered = Filter(cards);
            List<CalendarChip> chips = CalendarDateLogic.BuildChips(filtered, DateTime.Today);
            _grid.View = _view;
            _grid.CursorDate = _cursor;
            _grid.ChipsByDate = CalendarDateLogic.GroupByDate(chips);
            _grid.SetGroups(CalendarDateLogic.Unscheduled(filtered), CalendarDateLogic.DueSoon(filtered, DateTime.Today), preserveScroll);
            _grid.Invalidate();
            RenderPeriod();
            lblSummary.Text = string.Format(Ui.T("CalendarControl_CalendarEntriesUnscheduled"), chips.Count, _grid.Unscheduled.Count, _grid.DueSoon.Count);
            UpdateFilterBadge();
            ShowState(null, string.Empty, string.Empty, null, string.Empty);
            if (chips.Count == 0 && _grid.Unscheduled.Count == 0)
                ShowState("empty", Ui.T("NoContentYet"), Ui.T("ChangeFiltersOrAddContentWithA"), Ui.T("ClearFilters2"), "clear");
        }

        private void ShowState(string? mode, string title, string sub, string? buttonText, string action)
        {
            _stateAction = action;
            lblStateTitle.Text = title;
            lblStateSub.Text = sub;
            btnState.Visible = buttonText is not null;
            if (buttonText is not null) btnState.Text = buttonText;
            pnlState.Visible = mode is not null;
            pnlGridHost.Visible = mode is null;
            if (pnlState.Visible) ArrangeState();
        }

        private void ArrangeState()
        {
            if (pnlState.Width <= 0 || pnlState.Height <= 0) return;

            int padX = S(24);
            int innerW = Math.Max(S(80), pnlState.ClientSize.Width - padX * 2);
            int titleH = Math.Max(S(20), MeasureLine(lblStateTitle.Text, lblStateTitle.Font));
            int subH = lblStateSub.Visible && lblStateSub.Text.Length > 0
                ? Math.Max(S(18), MeasureWrapped(lblStateSub.Text, lblStateSub.Font, innerW))
                : 0;
            int btnH = btnState.Visible ? S(40) : 0;
            int gap1 = subH > 0 ? S(8) : 0;
            int gap2 = btnH > 0 ? S(16) : 0;
            int totalH = titleH + gap1 + subH + gap2 + btnH;
            int top = Math.Max(S(12), (pnlState.ClientSize.Height - totalH) / 2);

            lblStateTitle.SetBounds(padX, top, innerW, titleH);
            int y = top + titleH + gap1;
            if (subH > 0)
            {
                lblStateSub.SetBounds(padX, y, innerW, subH);
                y += subH + gap2;
            }
            else
            {
                lblStateSub.SetBounds(padX, y, innerW, 0);
                y += gap2;
            }

            if (btnH > 0)
            {
                int btnW = Math.Max(S(120), btnState.PreferredWidth);
                btnState.SetBounds(padX + (innerW - btnW) / 2, y, btnW, btnH);
            }
        }

        private List<ContentBoardCard> Filter(List<ContentBoardCard> cards) =>
            CalendarDateLogic.ApplyFilters(
                cards,
                _filterPanel.Platform,
                _filterPanel.Status,
                _filterPanel.CreatorId,
                _filterPanel.ProjectId,
                searchBox.QueryText);

        /// <summary>Cập nhật nhãn nút "Bộ lọc" kèm số tiêu chí đang bật (gồm cả từ khóa tìm kiếm).</summary>
        private void UpdateFilterBadge()
        {
            int active = _filterPanel.ActiveCount + (searchBox.QueryText.Length > 0 ? 1 : 0);
            string text = active > 0 ? string.Format(Ui.T("CalendarControl_Filters"), active) : Ui.T("Filters");
            if (btnFilter.Text != text)
            {
                btnFilter.Text = text;
                RequestLayout();
            }
        }

        /// <summary>Mở/đóng panel "Bộ lọc" ngay dưới nút.</summary>
        private void ToggleFilterMenu()
        {
            if (_filterMenu is { Visible: true })
            {
                CloseFilterMenu();
                return;
            }

            EnsureFilterMenu();
            _filterHost!.Size = _filterPanel.Size;
            _filterMenu!.MinimumSize = new Size(
                _filterPanel.Width + _filterMenu.Padding.Horizontal,
                _filterPanel.Height + _filterMenu.Padding.Vertical);
            _filterMenu.Show(btnFilter, new Point(0, btnFilter.Height + S(4)));
        }

        private void CloseFilterMenu()
        {
            _filterPanel.CloseDropdowns();
            if (_filterMenu is { Visible: true } open) open.Close();
            DetachFilterMenuWatchers();
        }

        private void AttachFilterMenuWatchers()
        {
            if (!_filterMessageFilterAdded)
            {
                Application.AddMessageFilter(this);
                _filterMessageFilterAdded = true;
            }
            Form? form = FindForm();
            if (form is not null && !ReferenceEquals(_trackedOwnerForm, form))
            {
                DetachOwnerFormWatcher();
                _trackedOwnerForm = form;
                _trackedOwnerForm.Deactivate += OnOwnerFormDeactivated;
                _trackedOwnerForm.LocationChanged += OnOwnerFormMovedOrResized;
                _trackedOwnerForm.SizeChanged += OnOwnerFormMovedOrResized;
            }
        }

        private void DetachOwnerFormWatcher()
        {
            if (_trackedOwnerForm is null) return;
            _trackedOwnerForm.Deactivate -= OnOwnerFormDeactivated;
            _trackedOwnerForm.LocationChanged -= OnOwnerFormMovedOrResized;
            _trackedOwnerForm.SizeChanged -= OnOwnerFormMovedOrResized;
            _trackedOwnerForm = null;
        }

        private void DetachFilterMenuWatchers()
        {
            if (_filterMessageFilterAdded)
            {
                Application.RemoveMessageFilter(this);
                _filterMessageFilterAdded = false;
            }
            DetachOwnerFormWatcher();
        }

        private void OnOwnerFormDeactivated(object? sender, EventArgs e)
        {
            if (IsDisposed || _filterMenu is not { Visible: true }) return;
            BeginInvoke(new Action(() =>
            {
                if (IsDisposed || _filterMenu is not { Visible: true }) return;
                if (_filterPanel.HasOpenDropdown) return;
                if (Form.ActiveForm is null) CloseFilterMenu();
            }));
        }

        private void OnOwnerFormMovedOrResized(object? sender, EventArgs e) => CloseFilterMenu();

        public bool PreFilterMessage(ref Message m)
        {
            if (_filterMenu is not { Visible: true } menu) return false;

            if (m.Msg == WmKeyDown && (Keys)(m.WParam.ToInt64() & 0xFFFF) == Keys.Escape)
            {
                // Nếu đang mở bộ lọc con thì nhường Esc đóng bộ lọc con trước, giữ nguyên bộ lọc cha.
                if (_filterPanel.HasOpenDropdown) return false;
                CloseFilterMenu();
                return true;
            }

            if (m.Msg is WmLeftButtonDown or WmRightButtonDown or WmMiddleButtonDown or
                WmNcLeftButtonDown or WmNcRightButtonDown or WmNcMiddleButtonDown)
            {
                Point screenPoint = Cursor.Position;
                if (menu.Bounds.Contains(screenPoint)) return false;
                if (_filterPanel.ContainsDropdownScreenPoint(screenPoint)) return false;
                // Nếu một bộ lọc con đang mở mà người dùng click ra ngoài nó, chỉ đóng bộ lọc con và vẫn giữ bộ lọc cha.
                if (_filterPanel.HasOpenDropdown) return false;
                if (btnFilter.IsHandleCreated &&
                    btnFilter.RectangleToScreen(btnFilter.ClientRectangle).Contains(screenPoint))
                {
                    // Để sự kiện Click của btnFilter tự gọi ToggleFilterMenu() đóng lại, tránh đóng rồi mở lại ngay.
                    return false;
                }
                CloseFilterMenu();
            }

            return false;
        }

        private void EnsureFilterMenu()
        {
            if (_filterMenu is not null) return;
            _filterHost = new ToolStripControlHost(_filterPanel)
            {
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                AutoSize = false,
                Size = _filterPanel.Size,
            };
            int pad = Math.Max(2, S(4));
            var menu = new ToolStripDropDown
            {
                Padding = new Padding(pad),
                BackColor = UITheme.White,
                AutoClose = false,
                DropShadowEnabled = false,
                Renderer = new BorderlessPopupRenderer(),
            };
            menu.Opened += (_, _) => AttachFilterMenuWatchers();
            menu.Closed += (_, _) => DetachFilterMenuWatchers();
            _filterPanel.SizeChanged += (_, _) =>
            {
                if (_filterHost is null || menu.IsDisposed) return;
                _filterHost.Size = _filterPanel.Size;
                menu.MinimumSize = new Size(
                    _filterPanel.Width + menu.Padding.Horizontal,
                    _filterPanel.Height + menu.Padding.Vertical);
            };
            menu.SizeChanged += (_, _) =>
            {
                int radius = Math.Max(4, S(8));
                using var path = UITheme.CreateRoundedRectanglePath(new Rectangle(0, 0, menu.Width, menu.Height), radius);
                var old = menu.Region;
                menu.Region = new Region(path);
                old?.Dispose();
            };
            menu.Paint += (_, e) =>
            {
                if (menu.Width <= 4 || menu.Height <= 4) return;
                float radius = Math.Max(4, S(8));
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using var path = CreateRoundedPathF(
                    new RectangleF(0.5f, 0.5f, menu.Width - 1f, menu.Height - 1f),
                    Math.Max(1f, radius - 0.5f));
                using var pen = new Pen(UITheme.Neutral200, 1.5f);
                e.Graphics.DrawPath(pen, path);
            };
            menu.Items.Add(_filterHost);
            _filterMenu = menu;
            Disposed += (_, _) =>
            {
                DetachFilterMenuWatchers();
                menu.Dispose();
            };
        }

        private static GraphicsPath CreateRoundedPathF(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0.5f || bounds.Height <= 0.5f) return path;
            float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.Left, bounds.Top, d, d, 180f, 90f);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270f, 90f);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private sealed class BorderlessPopupRenderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                using var brush = new SolidBrush(UITheme.White);
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                // Bỏ viền vuông #808080 mặc định của ToolStripDropDown để không đè lên góc bo của Region.
            }
        }

        /// <summary>Dựng option Creator/Project từ chính cards (nguồn chưa lọc), giữ lựa chọn hiện tại nếu còn.</summary>
        private void RebuildFilterOptions(List<ContentBoardCard> cards)
        {
            List<(long Id, string Name)> creators = cards.SelectMany(c => c.Assignees)
                .GroupBy(a => a.UserId)
                .Select(g => (Id: g.Key, Name: g.First().Name))
                .OrderBy(x => x.Name)
                .ToList();
            _filterPanel.SetCreators(creators);

            List<(long Id, string Name)> projects = cards.Select(c => c.ProjectId)
                .Distinct()
                .OrderBy(id => id)
                .Select(id => (Id: id, Name: ProjectDisplayName(id)))
                .ToList();
            _filterPanel.SetProjects(projects);
        }

        private static string ProjectDisplayName(long projectId) =>
            projectId == CurrentSession.CurrentProjectId && !string.IsNullOrWhiteSpace(CurrentSession.CurrentProjectName)
                ? CurrentSession.CurrentProjectName
                : $"Project {projectId}";

        private void Shift(int step)
        {
            _cursor = _view switch
            {
                CalendarView.Month => _cursor.AddMonths(step),
                CalendarView.Week => _cursor.AddDays(7 * step),
                _ => _cursor.AddDays(step),
            };
            RefreshData();
        }

        private void RenderPeriod()
        {
            lblPage.Text = _view switch
            {
                CalendarView.Month => string.Format(Ui.T("CalendarControl_Month"), _cursor.Month, _cursor.Year),
                CalendarView.Week => string.Format(Ui.T("CalendarControl_WeekMMMDMMMD"), CalendarDateLogic.StartOfWeek(_cursor), CalendarDateLogic.StartOfWeek(_cursor).AddDays(6)),
                _ => _cursor.ToString(Ui.DatePattern),
            };
            RequestLayout();
        }
    }
}
