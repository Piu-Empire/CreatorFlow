#nullable disable
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.ProjectSettings;

partial class InviteMemberDialog
{
    private System.ComponentModel.IContainer components = null;

    private System.Windows.Forms.Label lblHeader;
    private System.Windows.Forms.Label lblSub;
    private System.Windows.Forms.Panel pnlDivider;
    private System.Windows.Forms.Label lblEmail;
    private System.Windows.Forms.TextBox txtEmail;
    private System.Windows.Forms.Label lblRole;
    private System.Windows.Forms.ComboBox cboRole;
    private CreatorFlow.Controls.ProjectActionButton btnInvite;
    private System.Windows.Forms.Label _lblMessage;
    private System.Windows.Forms.Panel pnlDivider2;
    private System.Windows.Forms.Label lblList;
    private System.Windows.Forms.Panel listHost;
    private System.Windows.Forms.ListView lvInvitations;
    private System.Windows.Forms.ColumnHeader colEmail;
    private System.Windows.Forms.ColumnHeader colRole;
    private System.Windows.Forms.ColumnHeader colStatus;
    private System.Windows.Forms.ColumnHeader colExpires;
    private System.Windows.Forms.Panel pnlDivider3;
    private CreatorFlow.Controls.ProjectActionButton btnClose;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.lblHeader = new System.Windows.Forms.Label();
        this.lblSub = new System.Windows.Forms.Label();
        this.pnlDivider = new System.Windows.Forms.Panel();
        this.lblEmail = new System.Windows.Forms.Label();
        this.txtEmail = new System.Windows.Forms.TextBox();
        this.lblRole = new System.Windows.Forms.Label();
        this.cboRole = new System.Windows.Forms.ComboBox();
        this.btnInvite = new CreatorFlow.Controls.ProjectActionButton();
        this._lblMessage = new System.Windows.Forms.Label();
        this.pnlDivider2 = new System.Windows.Forms.Panel();
        this.lblList = new System.Windows.Forms.Label();
        this.listHost = new System.Windows.Forms.Panel();
        this.lvInvitations = new System.Windows.Forms.ListView();
        this.colEmail = new System.Windows.Forms.ColumnHeader();
        this.colRole = new System.Windows.Forms.ColumnHeader();
        this.colStatus = new System.Windows.Forms.ColumnHeader();
        this.colExpires = new System.Windows.Forms.ColumnHeader();
        this.pnlDivider3 = new System.Windows.Forms.Panel();
        this.btnClose = new CreatorFlow.Controls.ProjectActionButton();
        this.listHost.SuspendLayout();
        this.SuspendLayout();
        //
        // lblHeader
        //
        this.lblHeader.AutoSize = true;
        this.lblHeader.Location = new System.Drawing.Point(28, 24);
        this.lblHeader.Name = "lblHeader";
        this.lblHeader.TabIndex = 0;
        this.lblHeader.Text = Ui.T("InviteMember");
        //
        // lblSub
        //
        this.lblSub.AutoEllipsis = true;
        this.lblSub.Location = new System.Drawing.Point(28, 72);
        this.lblSub.Name = "lblSub";
        this.lblSub.Size = new System.Drawing.Size(544, 22);
        this.lblSub.TabIndex = 1;
        this.lblSub.UseMnemonic = false;
        //
        // pnlDivider
        //
        this.pnlDivider.BackColor = UITheme.Neutral200;
        this.pnlDivider.Location = new System.Drawing.Point(28, 108);
        this.pnlDivider.Name = "pnlDivider";
        this.pnlDivider.Size = new System.Drawing.Size(544, 1);
        this.pnlDivider.TabIndex = 2;
        //
        // lblEmail
        //
        this.lblEmail.AutoSize = true;
        this.lblEmail.Location = new System.Drawing.Point(28, 125);
        this.lblEmail.Name = "lblEmail";
        this.lblEmail.TabIndex = 3;
        this.lblEmail.Text = Ui.T("InviteeEmail");
        //
        // txtEmail
        //
        this.txtEmail.BorderStyle = System.Windows.Forms.BorderStyle.None;
        this.txtEmail.Location = new System.Drawing.Point(40, 145);
        this.txtEmail.MaxLength = 255;
        this.txtEmail.Name = "txtEmail";
        this.txtEmail.Size = new System.Drawing.Size(520, 20);
        this.txtEmail.TabIndex = 0;
        //
        // lblRole
        //
        this.lblRole.AutoSize = true;
        this.lblRole.Location = new System.Drawing.Point(28, 185);
        this.lblRole.Name = "lblRole";
        this.lblRole.TabIndex = 5;
        this.lblRole.Text = Ui.T("ProjectRole");
        //
        // cboRole
        //
        this.cboRole.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cboRole.IntegralHeight = false;
        this.cboRole.Location = new System.Drawing.Point(28, 205);
        this.cboRole.Name = "cboRole";
        this.cboRole.Size = new System.Drawing.Size(264, 29);
        this.cboRole.TabIndex = 1;
        //
        // btnInvite
        //
        this.btnInvite.AccessibleName = Ui.T("SendInvitation");
        this.btnInvite.Location = new System.Drawing.Point(440, 205);
        this.btnInvite.Name = "btnInvite";
        this.btnInvite.Size = new System.Drawing.Size(132, 40);
        this.btnInvite.Style = RoundButtonStyle.Primary;
        this.btnInvite.TabIndex = 2;
        this.btnInvite.Text = Ui.T("SendInvitation");
        this.btnInvite.UseVisualStyleBackColor = false;
        this.btnInvite.Click += new System.EventHandler(this.btnInvite_Click);
        //
        // _lblMessage
        //
        this._lblMessage.AutoEllipsis = true;
        this._lblMessage.Location = new System.Drawing.Point(28, 259);
        this._lblMessage.Name = "_lblMessage";
        this._lblMessage.Size = new System.Drawing.Size(544, 34);
        this._lblMessage.TabIndex = 7;
        this._lblMessage.UseMnemonic = false;
        //
        // pnlDivider2
        //
        this.pnlDivider2.BackColor = UITheme.Neutral200;
        this.pnlDivider2.Location = new System.Drawing.Point(28, 305);
        this.pnlDivider2.Name = "pnlDivider2";
        this.pnlDivider2.Size = new System.Drawing.Size(544, 1);
        this.pnlDivider2.TabIndex = 8;
        //
        // lblList
        //
        this.lblList.AutoSize = true;
        this.lblList.Location = new System.Drawing.Point(28, 321);
        this.lblList.Name = "lblList";
        this.lblList.TabIndex = 9;
        this.lblList.Text = Ui.T("SentInvitations0");
        //
        // listHost
        //
        this.listHost.BackColor = UITheme.White;
        this.listHost.Controls.Add(this.lvInvitations);
        this.listHost.Location = new System.Drawing.Point(28, 347);
        this.listHost.Name = "listHost";
        this.listHost.Size = new System.Drawing.Size(544, 180);
        this.listHost.TabIndex = 10;
        this.listHost.Paint += new System.Windows.Forms.PaintEventHandler(this.ListHost_Paint);
        //
        // lvInvitations
        //
        this.lvInvitations.BackColor = UITheme.White;
        this.lvInvitations.BorderStyle = System.Windows.Forms.BorderStyle.None;
        this.lvInvitations.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] {
            this.colEmail, this.colRole, this.colStatus, this.colExpires});
        this.lvInvitations.FullRowSelect = true;
        this.lvInvitations.HeaderStyle = System.Windows.Forms.ColumnHeaderStyle.Nonclickable;
        this.lvInvitations.Location = new System.Drawing.Point(1, 1);
        this.lvInvitations.MultiSelect = false;
        this.lvInvitations.Name = "lvInvitations";
        this.lvInvitations.OwnerDraw = true;
        this.lvInvitations.ShowItemToolTips = true;
        this.lvInvitations.Size = new System.Drawing.Size(542, 178);
        this.lvInvitations.TabIndex = 3;
        this.lvInvitations.UseCompatibleStateImageBehavior = false;
        this.lvInvitations.View = System.Windows.Forms.View.Details;
        this.lvInvitations.DrawColumnHeader += new System.Windows.Forms.DrawListViewColumnHeaderEventHandler(this.lvInvitations_DrawColumnHeader);
        this.lvInvitations.DrawItem += new System.Windows.Forms.DrawListViewItemEventHandler(this.lvInvitations_DrawItem);
        this.lvInvitations.DrawSubItem += new System.Windows.Forms.DrawListViewSubItemEventHandler(this.lvInvitations_DrawSubItem);
        //
        // columns
        //
        this.colEmail.Text = "Email";
        this.colEmail.Width = 200;
        this.colRole.Text = Ui.T("Role");
        this.colRole.Width = 76;
        this.colStatus.Text = Ui.T("Status");
        this.colStatus.Width = 104;
        this.colExpires.Text = Ui.T("InviteExpiryHeading");
        this.colExpires.Width = 140;
        //
        // pnlDivider3
        //
        this.pnlDivider3.BackColor = UITheme.Neutral200;
        this.pnlDivider3.Location = new System.Drawing.Point(28, 543);
        this.pnlDivider3.Name = "pnlDivider3";
        this.pnlDivider3.Size = new System.Drawing.Size(544, 1);
        this.pnlDivider3.TabIndex = 11;
        //
        // btnClose
        //
        this.btnClose.AccessibleName = Ui.T("Close");
        this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
        this.btnClose.Location = new System.Drawing.Point(472, 560);
        this.btnClose.Name = "btnClose";
        this.btnClose.Size = new System.Drawing.Size(100, 40);
        this.btnClose.Style = RoundButtonStyle.Secondary;
        this.btnClose.TabIndex = 4;
        this.btnClose.Text = Ui.T("Close");
        this.btnClose.UseVisualStyleBackColor = false;
        //
        // InviteMemberDialog
        //
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
        this.BackColor = UITheme.White;
        this.CancelButton = this.btnClose;
        this.ClientSize = new System.Drawing.Size(600, 624);
        this.Controls.Add(this.lblHeader);
        this.Controls.Add(this.lblSub);
        this.Controls.Add(this.pnlDivider);
        this.Controls.Add(this.lblEmail);
        this.Controls.Add(this.txtEmail);
        this.Controls.Add(this.lblRole);
        this.Controls.Add(this.cboRole);
        this.Controls.Add(this.btnInvite);
        this.Controls.Add(this._lblMessage);
        this.Controls.Add(this.pnlDivider2);
        this.Controls.Add(this.lblList);
        this.Controls.Add(this.listHost);
        this.Controls.Add(this.pnlDivider3);
        this.Controls.Add(this.btnClose);
        this.Font = UITheme.FontBody;
        this.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.Name = "InviteMemberDialog";
        this.ShowInTaskbar = false;
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
        this.Text = Ui.T("CreatorFlowInviteMember");
        this.listHost.ResumeLayout(false);
        this.ResumeLayout(false);
        this.PerformLayout();
    }
}
