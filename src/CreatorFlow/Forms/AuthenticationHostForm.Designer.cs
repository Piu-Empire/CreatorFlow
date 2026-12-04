using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

partial class AuthenticationHostForm
{
    private TableLayoutPanel hostColumns = null!;
    private AuthBrandingPanel hostBrandingPanel = null!;
    private Panel pageHost = null!;

    private void InitializeComponent()
    {
        hostColumns = new TableLayoutPanel();
        hostBrandingPanel = new AuthBrandingPanel();
        pageHost = new Panel();
        hostColumns.SuspendLayout();
        SuspendLayout();
        //
        // hostColumns (50 / 50 cố định ở Host)
        //
        hostColumns.ColumnCount = 2;
        hostColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        hostColumns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        hostColumns.Controls.Add(hostBrandingPanel, 0, 0);
        hostColumns.Controls.Add(pageHost, 1, 0);
        hostColumns.Dock = DockStyle.Fill;
        hostColumns.Margin = Padding.Empty;
        hostColumns.Name = "hostColumns";
        hostColumns.RowCount = 1;
        hostColumns.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        //
        // hostBrandingPanel (giữ cố định khi chuyển trang)
        //
        hostBrandingPanel.Name = "hostBrandingPanel";
        hostBrandingPanel.TabIndex = 0;
        //
        // pageHost (chỉ thay đổi nửa phải)
        //
        pageHost.BackColor = UITheme.Neutral50;
        pageHost.Dock = DockStyle.Fill;
        pageHost.Margin = Padding.Empty;
        pageHost.Name = "pageHost";
        pageHost.TabIndex = 1;
        //
        // AuthenticationHostForm
        //
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UITheme.Neutral50;
        ClientSize = new Size(1120, 700);
        Controls.Add(hostColumns);
        MinimumSize = new Size(480, 620);
        Name = "AuthenticationHostForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "CreatorFlow";
        WindowState = FormWindowState.Normal;
        hostColumns.ResumeLayout(false);
        ResumeLayout(false);
    }
}
