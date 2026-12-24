namespace CreatorFlow.Forms;

internal partial class AuthenticationHostForm : Form
{
    private Form? currentPage;
    private bool? _previousWide;

    internal Form? CurrentPage => currentPage;

    public AuthenticationHostForm()
    {
        DoubleBuffered = true;
        InitializeComponent();
        Resize += (_, _) => UpdateHostResponsive();
        Shown += (_, _) => UpdateHostResponsive();
        UpdateHostResponsive();
    }

    private void UpdateHostResponsive()
    {
        if (WindowState == FormWindowState.Minimized || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;
        float scale = DeviceDpi / 96f;
        bool wide = ClientSize.Width >= (int)Math.Round(900 * scale);
        if (_previousWide == wide) return;
        _previousWide = wide;

        hostColumns.SuspendLayout();
        hostBrandingPanel.Visible = wide;
        hostColumns.ColumnStyles[0].SizeType = wide ? SizeType.Percent : SizeType.Absolute;
        hostColumns.ColumnStyles[0].Width = wide ? 50f : 0f;
        hostColumns.ColumnStyles[1].SizeType = SizeType.Percent;
        hostColumns.ColumnStyles[1].Width = wide ? 50f : 100f;
        hostColumns.ResumeLayout(true);
    }

    public void ShowPage(Form page)
    {
        if (ReferenceEquals(currentPage, page)) return;

        pageHost.SuspendLayout();
        try
        {
            Form? previousPage = currentPage;
            currentPage = null;

            page.TopLevel = false;
            page.FormBorderStyle = FormBorderStyle.None;
            page.ShowInTaskbar = false;
            page.Dock = DockStyle.Fill;

            currentPage = page;
            Text = page.Text;
            page.TextChanged += (_, _) =>
            {
                if (ReferenceEquals(currentPage, page)) Text = page.Text;
            };
            pageHost.Controls.Add(page);
            page.Show();

            if (previousPage is not null)
            {
                pageHost.Controls.Remove(previousPage);
                previousPage.Close();
                previousPage.Dispose();
            }
        }
        finally
        {
            pageHost.ResumeLayout(true);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel || currentPage is null) return;

        Form page = currentPage;
        currentPage = null;
        pageHost.Controls.Remove(page);
        page.Close();
        page.Dispose();
    }
}
