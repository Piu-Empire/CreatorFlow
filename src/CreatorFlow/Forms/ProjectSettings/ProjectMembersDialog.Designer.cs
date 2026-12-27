#nullable disable
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

partial class ProjectMembersDialog
{
    private void InitializeComponent()
    {
        reload = new ProjectActionButton();
        close = new ProjectActionButton();
        SuspendLayout();
        //
        // reload
        //
        reload.AccessibleName = Ui.T("ReloadMembers");
        reload.Location = new Point(360, 432);
        reload.Name = "reload";
        reload.Size = new Size(100, 40);
        reload.Style = RoundButtonStyle.Secondary;
        reload.TabIndex = 1;
        reload.Text = Ui.T("Reload");
        //
        // close
        //
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(472, 432);
        close.Name = "close";
        close.Size = new Size(100, 40);
        close.Style = RoundButtonStyle.Primary;
        close.TabIndex = 0;
        close.Text = Ui.T("Close");
        //
        // ProjectMembersDialog
        //
        AutoScaleMode = AutoScaleMode.None;
        BackColor = UITheme.White;
        CancelButton = close;
        ClientSize = new Size(600, 500);
        Controls.Add(reload);
        Controls.Add(close);
        Font = UITheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "ProjectMembersDialog";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = Ui.T("CreatorFlowProjectMembers");
        ResumeLayout(false);
        PerformLayout();
    }

    private ProjectActionButton reload;
    private ProjectActionButton close;
}
