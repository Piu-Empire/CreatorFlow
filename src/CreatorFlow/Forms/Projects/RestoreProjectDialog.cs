using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class RestoreProjectDialog : ProjectModalForm
{
    public RestoreProjectDialog(string projectName)
        : base(Ui.T("RestoreProject"), Ui.T("ReactivateAnArchivedProject"), Ui.T("Restore"), 112)
    {
        var message = new Label
        {
            Text = string.Format(Ui.T("RestoreProjectDialog_RestoreProjectMembersWillBe"), projectName),
            Dock = DockStyle.Fill,
            AutoSize = true,
            UseMnemonic = false,
            ForeColor = UITheme.Ink
        };
        Body.Controls.Add(message);
        Load += (_, _) =>
        {
            int width = Body.ClientSize.Width - Body.Padding.Horizontal;
            message.MaximumSize = new Size(width, 0);
            int required = message.GetPreferredSize(new Size(width, 0)).Height + Body.Padding.Vertical;
            if (required > Body.Height) Height += required - Body.Height;
        };
        Confirm.Click += (_, _) => DialogResult = DialogResult.OK;
    }
}
