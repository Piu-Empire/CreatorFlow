#nullable disable
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

partial class InviteMemberDialog
{
    private CreatorFlow.Controls.ProjectActionButton btnClose;

    private void InitializeComponent()
    {
        btnClose = new ProjectActionButton();
        SuspendLayout();
        //
        // btnClose
        //
        btnClose.AccessibleName = Ui.T("Close");
        btnClose.DialogResult = DialogResult.Cancel;
        btnClose.Location = new Point(472, 560);
        btnClose.Name = "btnClose";
        btnClose.Size = new Size(100, 40);
        btnClose.Style = RoundButtonStyle.Secondary;
        btnClose.TabIndex = 0;
        btnClose.Text = Ui.T("Close");
        btnClose.UseVisualStyleBackColor = false;
        //
        // InviteMemberDialog
        //
        AutoScaleMode = AutoScaleMode.None;
        BackColor = UITheme.White;
        CancelButton = btnClose;
        ClientSize = new Size(680, 640);
        Controls.Add(btnClose);
        Font = UITheme.FontBody;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        Name = "InviteMemberDialog";
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = Ui.T("CreatorFlowInviteMember");
        ResumeLayout(false);
        PerformLayout();
    }
}
