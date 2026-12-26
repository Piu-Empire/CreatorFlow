#if DEBUG
using CreatorFlow.Helpers;
using CreatorFlow.Services;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms;

public partial class LoginForm
{
    private TableLayoutPanel? _devActions;

    internal void EnableLocalDev(AuthApiFacade auth)
    {
        var actions = new TableLayoutPanel
        {
            Name = "devLocal", ColumnCount = 3, RowCount = 2, AutoSize = true,
            Dock = DockStyle.Top, Margin = new Padding(0, 12, 0, 0)
        };
        var label = new Label
        {
            Font = UITheme.FontAuthLabel, ForeColor = UITheme.AuthTextSecondary,
            AutoSize = true, Margin = new Padding(0, 0, 0, 6)
        };
        void Caption() => label.Text = Ui.English ? "DEV LOCAL · Quick sign-in" : "DEV LOCAL · Đăng nhập nhanh";
        Caption();
        Ui.Observe(this, Caption);
        actions.Controls.Add(label, 0, 0);
        actions.SetColumnSpan(label, 3);
        string[] roles = ["Owner", "Manager", "Creator"];
        for (int i = 0; i < roles.Length; i++)
        {
            string role = roles[i];
            actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / roles.Length));
            var button = new Button
            {
                Name = "dev" + role, Text = role, Dock = DockStyle.Top,
                Height = LogicalToDeviceUnits(36), Margin = new Padding(2, 0, 2, 0)
            };
            UiTheme.StyleButton(button);
            button.Click += async (_, _) => await SubmitLoginAsync(token => auth.LoginLocalAsync(role, token));
            actions.Controls.Add(button, i, 1);
        }
        _devActions = actions;
        formColumn.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        formColumn.RowCount++;
        formColumn.Controls.Add(actions, 0, formColumn.RowCount - 1);
    }
}
#endif
