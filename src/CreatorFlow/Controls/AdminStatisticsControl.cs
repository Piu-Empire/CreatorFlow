using CreatorFlow.Contracts.Admin;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

/// <summary>
/// SCRUM-23: thống kê cơ bản toàn hệ thống cho System Admin.
/// Toàn bộ con số do API tổng hợp bằng SQL; màn hình chỉ hiển thị.
/// </summary>
public sealed class AdminStatisticsControl : UserControl
{
    private readonly AuthApiFacade _auth;
    private readonly CancellationTokenSource _lifetime = new();

    private readonly RoundedPanel _headerCard = new();
    private readonly RoundedButton _btnRefresh = new();
    private readonly Label _statusLabel = new();
    private readonly Label _usersValue = ValueLabel();
    private readonly Label _usersSub = SubLabel();
    private readonly Label _projectsValue = ValueLabel();
    private readonly Label _projectsSub = SubLabel();
    private readonly Label _contentsValue = ValueLabel();
    private readonly Label _contentsSub = SubLabel();
    private readonly Label _subscriptionsValue = ValueLabel();
    private readonly Label _subscriptionsSub = SubLabel();
    private readonly Label _reportsValue = ValueLabel();
    private readonly Label _reportsSub = SubLabel();
    private readonly DataGridView _contentsGrid = NewGrid();
    private readonly DataGridView _plansGrid = NewGrid();
    private readonly DataGridView _reportsGrid = NewGrid();
    private bool _busy;

    public AdminStatisticsControl(AuthApiFacade auth)
    {
        _auth = auth;
        BackColor = UITheme.Neutral50;
        Dock = DockStyle.Fill;
        Padding = new Padding(24, 20, 24, 20);

        BuildHeader();
        BuildTables();

        Controls.Add(BuildTablesHost());
        Controls.Add(BuildCardsHost());
        Controls.Add(_headerCard);
    }

    private void BuildHeader()
    {
        _headerCard.FillColor = UITheme.White;
        _headerCard.BorderColor = UITheme.Neutral200;
        _headerCard.Radius = 12;
        _headerCard.Dock = DockStyle.Top;
        _headerCard.Height = 116;
        _headerCard.Margin = new Padding(0, 0, 0, 12);

        var title = new Label
        {
            Text = Ui.T("SystemStatistics"),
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
            Text = Ui.T("TotalsFromTheSystemDatabase"),
            Font = UITheme.FontBody,
            ForeColor = UITheme.Neutral600,
            AutoSize = true,
            Location = new Point(20, title.Bottom + 4),
        };

        _btnRefresh.Text = Ui.T("Reload");
        _btnRefresh.Style = RoundButtonStyle.Primary;
        _btnRefresh.Size = new Size(110, 36);
        _btnRefresh.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        _btnRefresh.Click += (_, _) => _ = LoadAsync();

        _statusLabel.Font = UITheme.FontLabel;
        _statusLabel.ForeColor = UITheme.Neutral600;
        _statusLabel.AutoSize = true;
        _statusLabel.Location = new Point(20, desc.Bottom + 10);

        _headerCard.Controls.Add(title);
        _headerCard.Controls.Add(badge);
        _headerCard.Controls.Add(desc);
        _headerCard.Controls.Add(_statusLabel);
        _headerCard.Controls.Add(_btnRefresh);
        AdminHeader.Arrange(_headerCard, title, desc, _statusLabel);
        _headerCard.Resize += (_, _) =>
            _btnRefresh.Location = new Point(_headerCard.Width - _btnRefresh.Width - 20, 24);
    }

    private void BuildCards()
    {
        // Không cần dựng ở đây; host dựng trong BuildCardsHost để giữ thứ tự Dock.
    }

    private Control BuildCardsHost()
    {
        var host = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 110,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = UITheme.Neutral50,
            Margin = new Padding(0, 0, 0, 12),
            Padding = Padding.Empty,
        };
        for (int i = 0; i < 5; i++)
        {
            host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        }

        host.Controls.Add(Card(Ui.T("Users"), _usersValue, _usersSub), 0, 0);
        host.Controls.Add(Card(Ui.T("Project"), _projectsValue, _projectsSub), 1, 0);
        host.Controls.Add(Card(Ui.T("Content"), _contentsValue, _contentsSub), 2, 0);
        host.Controls.Add(Card(Ui.T("Subscriptions"), _subscriptionsValue, _subscriptionsSub), 3, 0);
        host.Controls.Add(Card(Ui.T("AbuseReports"), _reportsValue, _reportsSub), 4, 0);
        void FitCards()
        {
            int width = Math.Max(80, host.ClientSize.Width / 5 - 38);
            int lines = new[] { _usersSub, _projectsSub, _contentsSub, _subscriptionsSub, _reportsSub }
                .Max(label => TextRenderer.MeasureText(label.Text, label.Font, new Size(width, int.MaxValue),
                    TextFormatFlags.WordBreak).Height);
            host.Height = 20 + UITheme.FontLabel.Height + _usersValue.Height + Math.Max(lines, UITheme.FontLabel.Height * 2) + 12;
        }
        host.SizeChanged += (_, _) => FitCards();
        foreach (Label label in new[] { _usersSub, _projectsSub, _contentsSub, _subscriptionsSub, _reportsSub })
            label.TextChanged += (_, _) => FitCards();
        return host;
    }

    private static Control Card(string title, Label value, Label sub)
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            FillColor = UITheme.White,
            BorderColor = UITheme.Neutral200,
            Radius = 12,
            Margin = new Padding(0, 0, 10, 0),
            Padding = new Padding(14, 10, 14, 10),
        };
        card.Controls.Add(sub);
        card.Controls.Add(value);
        card.Controls.Add(new Label
        {
            Text = title,
            Font = UITheme.FontLabel,
            ForeColor = UITheme.Neutral600,
            AutoSize = true,
            Dock = DockStyle.Top,
            Height = 22,
        });
        value.Dock = DockStyle.Top;
        value.Height = value.Font.Height + 6;
        sub.Dock = DockStyle.Fill;
        return card;
    }

    private void BuildTables()
    {
        AddColumns(_contentsGrid, ("Key", Ui.T("StatusHeading"), 60), ("Count", Ui.T("CONTENTCOUNT"), 40));
        AddColumns(_plansGrid, ("Plan", Ui.T("PLAN"), 47), ("Total", Ui.T("TotalHeading"), 22), ("Active", Ui.T("AdminActiveHeading"), 31));
        AddColumns(_reportsGrid, ("Key", Ui.T("StatusHeading"), 60), ("Count", Ui.T("ReportsHeading"), 40));
    }

    private Control BuildTablesHost()
    {
        var host = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = UITheme.Neutral50,
            Padding = Padding.Empty,
        };
        for (int i = 0; i < 3; i++)
        {
            host.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
        }

        host.Controls.Add(TableCard(Ui.T("ContentByStatus"), _contentsGrid), 0, 0);
        host.Controls.Add(TableCard(Ui.T("CurrentPlans"), _plansGrid), 1, 0);
        host.Controls.Add(TableCard(Ui.T("ReportsByStatus"), _reportsGrid), 2, 0);
        return host;
    }

    private static Control TableCard(string title, DataGridView grid)
    {
        var card = new RoundedPanel
        {
            Dock = DockStyle.Fill,
            FillColor = UITheme.White,
            BorderColor = UITheme.Neutral200,
            Radius = 12,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(0, 0, 10, 0),
        };
        card.Controls.Add(grid);
        card.Controls.Add(new Label
        {
            Text = title,
            Font = UITheme.FontH3,
            ForeColor = UITheme.Ink,
            AutoSize = true,
            Dock = DockStyle.Top,
            Height = 34,
        });
        return card;
    }

    private static void AddColumns(DataGridView grid, params (string Name, string Header, int Weight)[] columns)
    {
        foreach ((string name, string header, int weight) in columns)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                Name = name,
                HeaderText = header,
                FillWeight = weight,
                SortMode = DataGridViewColumnSortMode.NotSortable,
            });
        }
    }

    private static Label ValueLabel() => new()
    {
        Font = UITheme.FontPageTitle,
        ForeColor = UITheme.Ink,
        AutoSize = false,
        TextAlign = ContentAlignment.MiddleLeft,
    };

    private static Label SubLabel() => new()
    {
        Font = UITheme.FontLabel,
        ForeColor = UITheme.Neutral600,
        AutoSize = false,
        TextAlign = ContentAlignment.TopLeft,
    };

    private static DataGridView NewGrid() => new()
    {
        Dock = DockStyle.Fill,
        BackgroundColor = UITheme.White,
        BorderStyle = BorderStyle.None,
        CellBorderStyle = DataGridViewCellBorderStyle.Single,
        GridColor = UITheme.Neutral200,
        RowHeadersVisible = false,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        ReadOnly = true,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        Font = UITheme.FontBody,
        RowTemplate = { Height = 34 },
        EnableHeadersVisualStyles = false,
        ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        ColumnHeadersHeight = 32,
        AutoGenerateColumns = false,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            Font = UITheme.FontLabelBold,
            ForeColor = UITheme.Ink,
            BackColor = UITheme.Neutral50,
            Alignment = DataGridViewContentAlignment.MiddleLeft,
        },
        DefaultCellStyle = new DataGridViewCellStyle
        {
            SelectionBackColor = UITheme.Neutral100,
            SelectionForeColor = UITheme.Ink,
        },
    };

    /// <summary>Tải lại toàn bộ số liệu; gọi khi mở màn hoặc bấm "Tải lại".</summary>
    public async Task<bool> LoadAsync()
    {
        if (_busy) return false;
        _busy = true;
        _btnRefresh.Enabled = false;
        _statusLabel.ForeColor = UITheme.Neutral600;
        _statusLabel.Text = Ui.T("LoadingMetrics");
        UseWaitCursor = true;
        try
        {
            AdminStatisticsResult result = await _auth.GetAdminStatisticsAsync(_lifetime.Token);
            if (IsDisposed || _lifetime.IsCancellationRequested) return false;
            if (!result.Succeeded || result.Response is null)
            {
                _statusLabel.ForeColor = UITheme.Danger;
                _statusLabel.Text = result.ErrorMessage ?? Ui.T("CouldNotLoadSystemStatistics");
                return false;
            }

            Render(result.Response);
            _statusLabel.ForeColor = UITheme.Neutral600;
            _statusLabel.Text = string.Format(Ui.T("AdminStatisticsControl_UpdatedAtG"), result.Response.GeneratedAt.LocalDateTime);
            return true;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { return false; }
        finally
        {
            if (!IsDisposed)
            {
                _busy = false;
                _btnRefresh.Enabled = true;
                UseWaitCursor = false;
            }
        }
    }

    private void Render(AdminStatisticsResponse data)
    {
        _usersValue.Text = data.Users.Total.ToString("N0");
        _usersSub.Text = string.Format(Ui.T("AdminUserCounts"), data.Users.Active, data.Users.Locked,
            data.Users.Disabled, data.Users.SystemAdmins);

        _projectsValue.Text = data.Projects.Total.ToString("N0");
        _projectsSub.Text = string.Format(Ui.T("AdminStatisticsControl_ProjectsWithPublicationsInThe"), data.Projects.ActiveLast30Days);

        int contents = data.ContentsByStatus.Sum(row => row.Count);
        _contentsValue.Text = contents.ToString("N0");
        _contentsSub.Text = data.ContentsByStatus.Count == 0
            ? Ui.T("NoContentYet")
            : string.Join(" · ", data.ContentsByStatus.Select(row => $"{Ui.AdminStatus(row.Key)} {row.Count}"));

        _subscriptionsValue.Text = data.SubscriptionsByPlan.Sum(row => row.Active).ToString("N0");
        _subscriptionsSub.Text = data.SubscriptionsByPlan.Count == 0
            ? Ui.T("NoPlansYet")
            : string.Join(" · ", data.SubscriptionsByPlan.Where(row => row.Total > 0)
                .Select(row => $"{row.Code} {row.Active}/{row.Total}"));

        int reports = data.ReportsByStatus.Sum(row => row.Count);
        _reportsValue.Text = reports.ToString("N0");
        _reportsSub.Text = data.ReportsByStatus.Count == 0
            ? Ui.T("NoReports")
            : string.Join(" · ", data.ReportsByStatus.Select(row => $"{Ui.AdminStatus(row.Key)} {row.Count}"));

        RenderRows(_contentsGrid, data.ContentsByStatus.Select(row => new[] { Ui.AdminStatus(row.Key), row.Count.ToString("N0") }));
        RenderRows(_plansGrid, data.SubscriptionsByPlan.Select(row =>
            new[] { $"{row.Code} — {row.Name}", row.Total.ToString("N0"), row.Active.ToString("N0") }));
        RenderRows(_reportsGrid, data.ReportsByStatus.Select(row => new[] { Ui.AdminStatus(row.Key), row.Count.ToString("N0") }));
    }

    private static void RenderRows(DataGridView grid, IEnumerable<string[]> rows)
    {
        grid.Rows.Clear();
        foreach (string[] values in rows)
        {
            grid.Rows.Add(values);
        }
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
