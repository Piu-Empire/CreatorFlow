using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public class ProjectModalForm : Form
{
    protected Panel Body { get; } = new() { Dock = DockStyle.Fill, Padding = new(28, 22, 28, 22), AutoScroll = true, BackColor = UITheme.White };
    protected ProjectActionButton Confirm { get; } = new() { Name = "projectConfirm", Text = Ui.T("Confirm"), Width = 156, Height = 42 };
    private readonly ProjectActionButton cancel = new() { Name = "projectCancel", Text = Ui.T("Cancel2"), Style = RoundButtonStyle.Secondary, Width = 104, Height = 42, DialogResult = DialogResult.Cancel };

    public ProjectModalForm(string title, string description, string action, int bodyHeight = 200, bool closeOnConfirm = false, bool editorial = false)
    {
        Text = editorial
            ? (title.StartsWith("CreatorFlow", StringComparison.Ordinal) ? title : $"CreatorFlow - {title}")
            : (title.StartsWith("CreatorFlow", StringComparison.Ordinal) ? title : $"CreatorFlow — {title}");
        Name = GetType().Name;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = UITheme.FontAuthBody;
        BackColor = UITheme.White;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        ShowIcon = true;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;

        ClientSize = new Size(editorial ? 600 : 500, bodyHeight + 184);
        Confirm.Text = action;

        if (editorial)
        {
            Body.Padding = new Padding(28, 20, 28, 20);
            Body.AutoScroll = false;
        }

        var header = new Panel { Dock = DockStyle.Top, Height = 108, Padding = new(28, 22, 28, 16), BackColor = UITheme.White };
        var heading = new Label
        {
            Text = title,
            Font = UITheme.FontAuthTitle,
            ForeColor = UITheme.AuthTextPrimary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(editorial ? 26 : 25, editorial ? 24 : 18)
        };
        var explanation = new Label
        {
            Text = description,
            Font = UITheme.FontAuthBody,
            ForeColor = UITheme.AuthTextSecondary,
            AutoSize = true,
            UseMnemonic = false,
            Location = new Point(28, editorial ? 72 : 68)
        };
        header.Controls.AddRange([heading, explanation]);
        header.Layout += (_, _) =>
        {
            if (header.ClientSize.Width < 200) return;
            float scale = DeviceDpi / 96f;
            int padX = (int)Math.Round(28 * scale);
            int w = Math.Max(1, header.ClientSize.Width - padX * 2);
            heading.MaximumSize = new Size(w, 0);
            explanation.MaximumSize = new Size(w, 0);
            explanation.Top = heading.Bottom + (int)Math.Round((editorial ? 4 : 8) * scale);
            int targetH = Math.Max((int)Math.Round(104 * scale), explanation.Bottom + (int)Math.Round(16 * scale));
            if (header.Height != targetH) header.Height = targetH;
        };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 76,
            Padding = editorial ? new(28, 18, 28, 18) : new(28, 17, 28, 17),
            BackColor = editorial ? UITheme.White : UITheme.Neutral50
        };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = footer.BackColor,
            Margin = Padding.Empty
        };
        if (editorial)
        {
            cancel.Style = RoundButtonStyle.Secondary;
            cancel.Font = UITheme.FontAuthBodySemibold;
            cancel.Size = new Size(100, 40);
            cancel.Margin = new Padding(0, 0, 12, 0);
            Confirm.Font = UITheme.FontAuthBodySemibold;
            Confirm.Size = new Size(132, 40);
        }
        else
        {
            cancel.Margin = new Padding(0, 0, 10, 0);
        }
        Confirm.Margin = Padding.Empty;
        buttons.Controls.AddRange([cancel, Confirm]);
        footer.Controls.Add(buttons);
        footer.Paint += (_, e) =>
        {
            using var pen = new Pen(UITheme.Neutral200, 1f);
            if (editorial)
            {
                float scale = DeviceDpi / 96f;
                int padX = (int)Math.Round(28 * scale);
                e.Graphics.DrawLine(pen, padX, 0, footer.Width - padX, 0);
            }
            else
            {
                e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0);
            }
        };

        Controls.Add(Body);
        Controls.Add(footer);
        Controls.Add(header);

        AcceptButton = Confirm;
        CancelButton = cancel;
        if (closeOnConfirm) Confirm.Click += (_, _) => DialogResult = DialogResult.OK;
        Shown += (_, _) => Confirm.Focus();
    }

    public DialogResult ShowProjectDialog(Control owner)
    {
        // Lấy cửa sổ TopLevel (AuthenticationHostForm hoặc BoardForm) để căn chính giữa trung tâm
        Form? modalOwner = owner.TopLevelControl as Form ?? owner.FindForm();
        if (modalOwner?.Icon is not null) Icon = modalOwner.Icon;
        if (modalOwner is null)
        {
            StartPosition = FormStartPosition.CenterScreen;
            return ShowDialog(owner);
        }

        Rectangle hostBounds = modalOwner.Bounds;
        Rectangle screen = Screen.FromControl(modalOwner).WorkingArea;
        int w = Math.Min(Width, screen.Width - 32);
        int h = Math.Min(Height, screen.Height - 32);
        Size = new Size(w, h);
        int x = hostBounds.Left + (hostBounds.Width - w) / 2;
        int y = hostBounds.Top + (hostBounds.Height - h) / 2;
        Location = new Point(
            Math.Clamp(x, screen.Left + 16, Math.Max(screen.Left + 16, screen.Right - w - 16)),
            Math.Clamp(y, screen.Top + 16, Math.Max(screen.Top + 16, screen.Bottom - h - 16)));
        return ShowDialog(modalOwner);
    }

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Enter && ActiveControl is Button button)
        {
            button.PerformClick();
            return true;
        }
        return base.ProcessDialogKey(keyData);
    }
}
