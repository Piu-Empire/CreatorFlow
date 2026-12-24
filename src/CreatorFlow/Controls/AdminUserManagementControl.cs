using CreatorFlow.Contracts.Admin;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>Màn hình quản trị người dùng theo style guide: header card, grid pill, pager.</summary>
public class AdminUserManagementControl : UserControl
{
    private const int PageSize = 20;

    private readonly AuthApiFacade _auth;
    private readonly ToastNotification? _toast;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly RoundedPanel _headerCard = new();
    private readonly RoundedPanel _searchBox = new();
    private readonly TextBox _txtSearch = new();
    private static readonly string[] StatusCodes = ["ACTIVE", "LOCKED", "DISABLED"];
    private readonly SegmentedControl _segStatus = new();
    private readonly RoundedButton _btnRefresh = new();
    private readonly RoundedPanel _gridCard = new();
    private readonly DataGridView _grid = new();
    private readonly Panel _statePanel = new();
    private readonly Panel _stateBox = new();
    private readonly Label _stateTitle = new();
    private readonly Label _stateSub = new();
    private readonly Panel _stateBtnWrap = new();
    private readonly RoundedButton _stateButton = new();
    private readonly Panel _pager = new();
    private readonly Label _summaryLabel = new();
    private readonly RoundedButton _btnPrev = new();
    private readonly RoundedButton _btnNext = new();
    private readonly Label _pageLabel = new();
    private List<AdminUserSummaryResponse> _rows = new();
    private int _totalCount;
    private int _page;
    private int _hoverRow = -1;
    private bool _busy;
    private string _stateAction = string.Empty;

    public AdminUserManagementControl(AuthApiFacade auth, ToastNotification? toast = null)
    {
        _auth = auth;
        _toast = toast;
        BackColor = UITheme.Neutral50;
        Dock = DockStyle.Fill;
        Padding = new Padding(24, 20, 24, 20);
        BuildHeader();
        BuildGrid();
        BuildPager();
        Controls.Add(_gridCard);
        Controls.Add(_pager);
        Controls.Add(_headerCard);
    }

    // ---------- Header card (mục 26 style guide) ----------

    private void BuildHeader()
    {
        _headerCard.FillColor = UITheme.White;
        _headerCard.BorderColor = UITheme.Neutral200;
        _headerCard.Radius = 12;
        _headerCard.Dock = DockStyle.Top;
        _headerCard.Height = 168;
        _headerCard.Margin = new Padding(0, 0, 0, 12);

        var title = new Label
        {
            Text = Ui.T("UserManagement"),
            Font = UITheme.FontPageTitle,
            ForeColor = UITheme.Ink,
            AutoSize = true,
            Location = new Point(20, 12),
        };
        int titleWidth = TextRenderer.MeasureText(title.Text, title.Font).Width;
        var badge = new BadgeLabel(Ui.T("SystemAdmin"), UITheme.Neutral800, UITheme.White)
        {
            Location = new Point(20 + titleWidth + 12, 22),
        };
        var desc = new Label
        {
            Text = Ui.T("FindLockAndUnlockUserAccounts"),
            Font = UITheme.FontBody,
            ForeColor = UITheme.Neutral600,
            AutoSize = true,
            Location = new Point(20, title.Bottom + 4),
        };

        _searchBox.FillColor = UITheme.White;
        _searchBox.BorderColor = UITheme.Neutral300;
        _searchBox.Radius = 8;
        _searchBox.Size = new Size(250, 36);
        _txtSearch.PlaceholderText = Ui.T("SearchByEmailOrName");
        _txtSearch.Font = UITheme.FontBody;
        _txtSearch.BorderStyle = BorderStyle.None;
        _txtSearch.BackColor = UITheme.White;
        _txtSearch.Location = new Point(12, 8);
        _txtSearch.Width = 226;
        _txtSearch.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _page = 0; _ = LoadUsersAsync(); }
        };
        _searchBox.Controls.Add(_txtSearch);

        _segStatus.Items.Clear();
        _segStatus.Items.Add(Ui.T("All"));
        _segStatus.Items.AddRange(StatusCodes.Select(Ui.AdminStatus));
        _segStatus.Width = _segStatus.MeasureTotalWidth();
        _segStatus.SelectedIndexChanged += (_, _) => { _page = 0; _ = LoadUsersAsync(); };

        _btnRefresh.Text = Ui.T("Refresh");
        _btnRefresh.Style = RoundButtonStyle.Primary;
        _btnRefresh.Size = new Size(110, 36);
        _btnRefresh.Click += (_, _) => _ = LoadUsersAsync();

        var toolbar = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Location = new Point(20, desc.Bottom + 10),
            BackColor = UITheme.White,
        };
        _searchBox.Margin = new Padding(0, 0, 12, 0);
        _segStatus.Margin = new Padding(0, 0, 12, 0);
        toolbar.Controls.Add(_searchBox);
        toolbar.Controls.Add(_segStatus);
        toolbar.Controls.Add(_btnRefresh);

        _headerCard.Controls.Add(title);
        _headerCard.Controls.Add(badge);
        _headerCard.Controls.Add(desc);
        _headerCard.Controls.Add(toolbar);
        AdminHeader.Arrange(_headerCard, title, desc, toolbar);
    }

    // ---------- Grid card (mục 11) + states (mục 13) ----------

    private void BuildGrid()
    {
        _gridCard.FillColor = UITheme.White;
        _gridCard.BorderColor = UITheme.Neutral200;
        _gridCard.Radius = 12;
        _gridCard.Dock = DockStyle.Fill;
        _gridCard.Padding = new Padding(12);

        _grid.Dock = DockStyle.Fill;
        _grid.BackgroundColor = UITheme.White;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        _grid.GridColor = UITheme.Neutral200;
        _grid.RowHeadersVisible = false;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Font = UITheme.FontBody;
        _grid.RowTemplate.Height = 42;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = 36;
        _grid.ColumnHeadersDefaultCellStyle.Font = UITheme.FontLabelBold;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = UITheme.Ink;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#FAFAFA");
        _grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        _grid.AlternatingRowsDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#FAFAFA");
        _grid.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#F0F3FF");
        _grid.DefaultCellStyle.SelectionForeColor = UITheme.Ink;
        _grid.AutoGenerateColumns = false;
        foreach (DataGridViewColumn column in new DataGridViewColumn[]
        {
            new DataGridViewTextBoxColumn { Name = "Id", HeaderText = "ID", FillWeight = 10 },
            new DataGridViewTextBoxColumn { Name = "Name", HeaderText = Ui.T("DisplayNameHeading"), FillWeight = 22 },
            new DataGridViewTextBoxColumn { Name = "Email", HeaderText = "EMAIL", FillWeight = 28 },
            new DataGridViewTextBoxColumn { Name = "Role", HeaderText = Ui.T("RoleHeading"), FillWeight = 14 },
            new DataGridViewTextBoxColumn { Name = "Status", HeaderText = Ui.T("StatusHeading"), FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Created", HeaderText = Ui.T("JOINED"), FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "LastLogin", HeaderText = Ui.T("LASTSIGNIN"), FillWeight = 18 },
            new DataGridViewTextBoxColumn { Name = "Action", HeaderText = Ui.T("ActionsHeading"), FillWeight = 14 },
        })
        {
            // Khóa sắp xếp: _rows tra theo RowIndex nên thứ tự grid không được đổi.
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            _grid.Columns.Add(column);
        }

        _grid.CellPainting += Grid_CellPainting;
        _grid.CellClick += Grid_CellClick;
        _grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex != _hoverRow)
            {
                int previous = _hoverRow;
                _hoverRow = e.RowIndex;
                if (previous >= 0 && previous < _grid.Rows.Count) _grid.InvalidateRow(previous);
                if (_hoverRow >= 0 && _hoverRow < _grid.Rows.Count) _grid.InvalidateRow(_hoverRow);
            }
        };
        _grid.CellMouseLeave += (_, _) =>
        {
            if (_hoverRow >= 0)
            {
                int previous = _hoverRow;
                _hoverRow = -1;
                if (previous < _grid.Rows.Count) _grid.InvalidateRow(previous);
            }
        };
        _grid.RowPrePaint += (_, e) =>
        {
            if (e.RowIndex == _hoverRow && (e.State & DataGridViewElementStates.Selected) == 0)
            {
                using var brush = new SolidBrush(ColorTranslator.FromHtml("#F0F3FF"));
                e.Graphics.FillRectangle(brush, e.RowBounds);
                e.PaintCells(e.ClipBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.Background);
                e.Handled = true;
            }
        };

        _statePanel.Dock = DockStyle.Fill;
        _statePanel.BackColor = UITheme.White;
        _statePanel.Visible = false;
        _stateBox.Size = new Size(460, 180);
        _stateBox.BackColor = UITheme.White;
        _stateTitle.Font = UITheme.FontH3;
        _stateTitle.ForeColor = UITheme.Ink;
        _stateTitle.Dock = DockStyle.Top;
        _stateTitle.Height = 40;
        _stateTitle.TextAlign = ContentAlignment.MiddleCenter;
        _stateSub.Font = UITheme.FontBody;
        _stateSub.ForeColor = UITheme.Neutral600;
        _stateSub.Dock = DockStyle.Top;
        _stateSub.Height = 48;
        _stateSub.TextAlign = ContentAlignment.TopCenter;
        _stateBtnWrap.Dock = DockStyle.Top;
        _stateBtnWrap.Height = 52;
        _stateBtnWrap.BackColor = UITheme.White;
        _stateButton.Anchor = AnchorStyles.None;
        _stateButton.Style = RoundButtonStyle.Secondary;
        _stateButton.Size = new Size(130, 36);
        _stateButton.Click += (_, _) =>
        {
            if (_stateAction == "retry") _ = LoadUsersAsync();
            else if (_stateAction == "clear")
            {
                _txtSearch.Text = string.Empty;
                _segStatus.SelectedIndex = 0;
                _page = 0;
                _ = LoadUsersAsync();
            }
        };
        _stateBtnWrap.Controls.Add(_stateButton);
        _stateBox.Controls.Add(_stateBtnWrap);
        _stateBox.Controls.Add(_stateSub);
        _stateBox.Controls.Add(_stateTitle);
        _statePanel.Controls.Add(_stateBox);
        _statePanel.Resize += (_, _) => ArrangeState();

        _gridCard.Controls.Add(_grid);
        _gridCard.Controls.Add(_statePanel);
    }

    private void ArrangeState()
    {
        // Căn cả khối vào giữa panel: không đo chữ, không bao giờ văng ra ngoài.
        _stateBox.Location = new Point(
            Math.Max(0, (_statePanel.Width - _stateBox.Width) / 2),
            Math.Max(0, (_statePanel.Height - _stateBox.Height) / 2));
        _stateButton.Location = new Point(
            Math.Max(0, (_stateBtnWrap.Width - _stateButton.Width) / 2), 6);
    }

    private void ShowState(string mode, string title, string sub, string? buttonText, string action)
    {
        _stateAction = action;
        _stateTitle.Text = title;
        _stateSub.Text = sub;
        _stateButton.Visible = buttonText is not null;
        if (buttonText is not null) _stateButton.Text = buttonText;
        _statePanel.Visible = mode != "data";
        _grid.Visible = mode == "data" || mode == "loading";
        if (_statePanel.Visible) ArrangeState();
    }

    // ---------- Pager (mục 22) ----------

    private void BuildPager()
    {
        _pager.Height = 48;
        _pager.Dock = DockStyle.Bottom;
        _pager.Margin = new Padding(0, 12, 0, 0);
        _pager.BackColor = UITheme.Neutral50;

        _summaryLabel.Font = UITheme.FontBody;
        _summaryLabel.ForeColor = UITheme.Neutral600;
        _summaryLabel.AutoSize = true;
        _summaryLabel.Dock = DockStyle.Left;
        _summaryLabel.TextAlign = ContentAlignment.MiddleLeft;

        var pagerButtons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Right,
        };
        _btnPrev.Text = Ui.T("Previous");
        _btnPrev.Style = RoundButtonStyle.Secondary;
        _btnPrev.Size = new Size(90, 32);
        _btnPrev.Margin = new Padding(0, 6, 8, 0);
        _btnPrev.Click += (_, _) => { if (_page > 0) { _page--; _ = LoadUsersAsync(); } };
        _pageLabel.Font = UITheme.FontBodyBold;
        _pageLabel.ForeColor = UITheme.Ink;
        _pageLabel.AutoSize = true;
        _pageLabel.Margin = new Padding(0, 12, 8, 0);
        _btnNext.Text = Ui.T("Next");
        _btnNext.Style = RoundButtonStyle.Secondary;
        _btnNext.Size = new Size(90, 32);
        _btnNext.Margin = new Padding(0, 6, 0, 0);
        _btnNext.Click += (_, _) => { _page++; _ = LoadUsersAsync(); };
        pagerButtons.Controls.Add(_btnPrev);
        pagerButtons.Controls.Add(_pageLabel);
        pagerButtons.Controls.Add(_btnNext);

        _pager.Controls.Add(_summaryLabel);
        _pager.Controls.Add(pagerButtons);
    }

    private void RenderPager()
    {
        int totalPages = Math.Max(1, (_totalCount + PageSize - 1) / PageSize);
        int from = _totalCount == 0 ? 0 : _page * PageSize + 1;
        int to = Math.Min(_totalCount, (_page + 1) * PageSize);
        _summaryLabel.Text = string.Format(Ui.T("AdminUserManagementControl_AccountsOf"), from, to, _totalCount);
        _pageLabel.Text = $"{Ui.T("Page")} {_page + 1}/{totalPages}";
        _btnPrev.Enabled = _page > 0;
        _btnNext.Enabled = (_page + 1) * PageSize < _totalCount;
    }

    // ---------- Dữ liệu ----------

    /// <summary>Tải trang danh sách hiện tại từ API, trả về true khi thành công.</summary>
    public async Task<bool> LoadUsersAsync()
    {
        if (_busy) return false;
        _busy = true;
        SetLoading(true);
        ShowState("loading", Ui.T("Loading"), Ui.T("PleaseWait"), null, string.Empty);
        try
        {
            AdminUsersResult result = await _auth.GetAdminUsersAsync(
                string.IsNullOrWhiteSpace(_txtSearch.Text) ? null : _txtSearch.Text.Trim(),
                SelectedStatus(), PageSize, _page * PageSize, _lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return false;
            if (!result.Succeeded || result.Response is null)
            {
                ShowState("error", Ui.T("UnableToLoadData"), result.ErrorMessage ?? Ui.T("CheckYourConnectionAndTryAgain"), Ui.T("Retry"), "retry");
                return false;
            }

            _rows = [.. result.Response.Items];
            _totalCount = result.Response.TotalCount;
            if (_rows.Count == 0)
            {
                ShowState("empty", Ui.T("NoAccountsYet"), Ui.T("TryAnotherKeywordOrStatus"), Ui.T("ClearFilters2"), "clear");
                RenderPager();
                return true;
            }

            RenderRows();
            RenderPager();
            ShowState("data", string.Empty, string.Empty, null, string.Empty);
            return true;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { return false; }
        finally { if (!IsDisposed) { _busy = false; SetLoading(false); } }
    }

    private string? SelectedStatus() =>
        _segStatus.SelectedIndex <= 0 ? null : StatusCodes[_segStatus.SelectedIndex - 1];

    private void SetLoading(bool loading)
    {
        _txtSearch.Enabled = !loading;
        _segStatus.Enabled = !loading;
        _btnRefresh.Enabled = !loading;
        _btnPrev.Enabled = !loading && _page > 0;
        _btnNext.Enabled = !loading && (_page + 1) * PageSize < _totalCount;
        UseWaitCursor = loading;
    }

    private void RenderRows()
    {
        _grid.Rows.Clear();
        foreach (AdminUserSummaryResponse row in _rows)
        {
            _grid.Rows.Add(row.UserId, row.DisplayName, row.Email, string.Empty, string.Empty,
                row.CreatedAt.LocalDateTime.ToString(Ui.DatePattern + " HH:mm"),
                row.LastLoginAt is null ? "—" : row.LastLoginAt.Value.LocalDateTime.ToString(Ui.DatePattern + " HH:mm"),
                string.Empty);
        }
    }

    private string ActionText(AdminUserSummaryResponse row)
    {
        // Tài khoản của chính mình và DISABLED không thao tác ở màn hình này (xem AC2/AC3).
        if (row.UserId == _auth.Session.CurrentUser?.UserId || row.AccountStatus == "DISABLED") return "—";
        return row.AccountStatus == "LOCKED" ? Ui.T("Unlock") : Ui.T("Lock");
    }

    private bool IsActionable(AdminUserSummaryResponse row) => ActionText(row) != "—";

    // ---------- Vẽ pill (mục 9) ----------

    private void Grid_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count || e.Graphics is null) return;
        string? name = _grid.Columns[e.ColumnIndex].Name;
        if (name != "Status" && name != "Role" && name != "Action") return;
        AdminUserSummaryResponse row = _rows[e.RowIndex];

        if (name == "Action" && !IsActionable(row))
        {
            e.PaintBackground(e.ClipBounds, true);
            TextRenderer.DrawText(e.Graphics, "—", UITheme.FontBody, e.CellBounds, UITheme.Neutral400,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            e.Handled = true;
            return;
        }

        (string text, Color bg, Color fg, bool ghost) = name switch
        {
            "Status" => row.AccountStatus switch
            {
                "ACTIVE" => (Ui.T("Active2"), ColorTranslator.FromHtml("#D1FAE5"), ColorTranslator.FromHtml("#065F46"), false),
                "LOCKED" => (Ui.T("Locked2"), UITheme.DangerBg, UITheme.PriorityHighText, false),
                _ => (Ui.T("Disabled3"), UITheme.Neutral200, UITheme.Neutral600, false),
            },
            "Role" => row.IsSystemAdmin
                ? (Ui.T("AdminShortLabel"), UITheme.Black, UITheme.White, false)
                : (Ui.T("AccountUserLabel"), UITheme.Neutral100, UITheme.Neutral600, false),
            _ => (ActionText(row), UITheme.White, UITheme.Neutral800, true),
        };
        e.PaintBackground(e.ClipBounds, true);
        var rect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + 9, e.CellBounds.Width - 20, e.CellBounds.Height - 18);
        UITheme.DrawBadge(e.Graphics, text, bg, fg, rect, UITheme.FontMicro);
        if (ghost)
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            using var path = UITheme.CreateRoundedRectanglePath(rect, rect.Height / 2);
            e.Graphics.DrawPath(pen, path);
        }

        e.Handled = true;
    }

    private async void Grid_CellClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count || _busy) return;
        if (_grid.Columns[e.ColumnIndex].Name != "Action") return;
        AdminUserSummaryResponse row = _rows[e.RowIndex];
        if (row.UserId == _auth.Session.CurrentUser?.UserId)
        {
            ShowState("error", Ui.T("CannotLockYourOwnAccount"), Ui.T("YouCannotChangeYourOwnAccountHere"), Ui.T("Retry"), "retry");
            return;
        }

        if (!IsActionable(row))
        {
            ShowState("error", Ui.T("ActionUnavailable"), Ui.T("YouCannotChangeDisabledAccountsHere"), Ui.T("Retry"), "retry");
            return;
        }

        bool locking = row.AccountStatus != "LOCKED";
        string action = locking ? Ui.T("Lock2") : Ui.T("Unlock2");
        string prompt = row.IsSystemAdmin
            ? string.Format(Ui.T("AdminUserManagementControl_ThisIsAnAdministratorAccount"), row.Email, action)
            : string.Format(Ui.T("AdminUserManagementControl_AreYouSureYouWant"), action, row.Email);
        if (MessageBox.Show(this, prompt, Ui.T("Confirm"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        _busy = true;
        SetLoading(true);
        try
        {
            AdminStatusResult result = await _auth.UpdateUserStatusAsync(
                row.UserId, locking ? "LOCKED" : "ACTIVE", _lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return;
            if (!result.Succeeded)
            {
                ShowState("error", Ui.T("ActionFailed"), result.ErrorMessage ?? Ui.T("CheckYourConnectionAndTryAgain"), Ui.T("Retry"), "retry");
                return;
            }

            // Chỉ báo thành công khi tải lại cũng thành công, tránh grid cũ + tin vui giả.
            if (await LoadUsersAsync())
            {
                _toast?.ShowToast(this, Ui.T("Saved"));
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        finally { if (!IsDisposed) { _busy = false; SetLoading(false); } }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }
}
