using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

internal static class PublishConfirmation
{
    public static bool Show(IWin32Window owner, string title)
    {
        using var dialog = new Form
        {
            Text = Ui.T("ConfirmStageChange"), FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
            ShowInTaskbar = false, BackColor = UITheme.White, Font = UITheme.FontBody,
            AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi,
            ClientSize = new Size(420, 168)
        };
        var question = new Label
        {
            Text = Ui.T("PublishQuestion"), Font = UITheme.FontLabelBold,
            Bounds = new Rectangle(22, 20, 376, 28)
        };
        var content = new Label
        {
            Text = title, AutoEllipsis = true, UseMnemonic = false,
            ForeColor = UITheme.Neutral600, Bounds = new Rectangle(22, 52, 376, 44)
        };
        var cancel = new RoundedButton
        {
            Text = Ui.T("NotPostedYet"), DialogResult = DialogResult.Cancel,
            Style = RoundButtonStyle.Secondary, Bounds = new Rectangle(132, 108, 110, 38)
        };
        var confirm = new RoundedButton
        {
            Text = Ui.T("AlreadyPosted"), DialogResult = DialogResult.OK,
            Bounds = new Rectangle(254, 108, 144, 38)
        };
        dialog.Controls.AddRange([question, content, cancel, confirm]);
        dialog.CancelButton = cancel;
        dialog.ActiveControl = cancel;
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }
}
