using System.Drawing.Drawing2D;
using CreatorFlow.Controls;
using CreatorFlow.Theme;

namespace CreatorFlow.Forms.Projects;

public sealed class ArchiveProjectDialog : ProjectModalForm
{
    private const int CardTextWidth = 462;

    public ArchiveProjectDialog(string projectName)
        : base("Lưu trữ Project", "Project sẽ ngừng hoạt động, dữ liệu vẫn được giữ lại.", "Lưu trữ", MeasureBodyHeight(), false, true)
    {
        Confirm.Style = RoundButtonStyle.Primary;
        Confirm.Click += (_, _) => DialogResult = DialogResult.OK;

        string titleText = $"Lưu trữ Project “{projectName}”?";
        string subText = "Bạn sẽ cần chọn Project khác để tiếp tục làm việc.";

        Size titleSize = TextRenderer.MeasureText(titleText, UITheme.FontAuthFeatureTitle,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        Size subSize = TextRenderer.MeasureText(subText, UITheme.FontAuthFeatureSub,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        int gap = 6;
        int contentH = titleSize.Height + gap + subSize.Height;
        int cardH = Math.Max(96, contentH + 40);
        int top = (cardH - contentH) / 2;

        var root = new Panel
        {
            Dock = DockStyle.Top,
            Height = cardH,
            BackColor = UITheme.White,
        };

        var card = new RoundedPanel
        {
            Location = new Point(0, 0),
            Size = new Size(544, cardH),
            FillColor = UITheme.Neutral50,
            BorderColor = UITheme.Neutral200,
            BorderWidth = 1f,
            Radius = 8,
            BackColor = UITheme.White,
        };

        int iconSize = 28;
        var icon = new Panel
        {
            Location = new Point(20, top + Math.Max(0, (titleSize.Height - iconSize) / 2)),
            Size = new Size(iconSize, iconSize),
            BackColor = UITheme.Neutral50,
        };
        icon.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            UIIcons.Folder(e.Graphics, new Rectangle(0, 0, icon.Width - 1, icon.Height - 1), UITheme.Neutral700);
        };

        var title = new Label
        {
            Location = new Point(62, top),
            Size = new Size(CardTextWidth, titleSize.Height),
            Font = UITheme.FontAuthFeatureTitle,
            ForeColor = UITheme.AuthTextPrimary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            UseMnemonic = false,
            Text = titleText,
        };

        var sub = new Label
        {
            Location = new Point(62, top + titleSize.Height + gap),
            Size = new Size(CardTextWidth, subSize.Height),
            Font = UITheme.FontAuthFeatureSub,
            ForeColor = UITheme.AuthTextSecondary,
            BackColor = UITheme.Neutral50,
            AutoSize = false,
            UseMnemonic = false,
            Text = subText,
        };

        card.Controls.AddRange([icon, title, sub]);
        root.Controls.Add(card);
        Body.Controls.Add(root);

        // Header/footer có thể cao hơn ở DPI > 100%: nới ClientSize để body không bị cắt.
        Load += (_, _) =>
        {
            PerformLayout();
            int needed = Body.Padding.Top + root.Height + Body.Padding.Bottom;
            int delta = needed - Body.ClientSize.Height;
            if (delta > 0)
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + delta);
        };
    }

    private static int MeasureBodyHeight()
    {
        const string titleText = "Lưu trữ Project “Project”?";
        const string subText = "Bạn sẽ cần chọn Project khác để tiếp tục làm việc.";
        Size titleSize = TextRenderer.MeasureText(titleText, UITheme.FontAuthFeatureTitle,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        Size subSize = TextRenderer.MeasureText(subText, UITheme.FontAuthFeatureSub,
            new Size(CardTextWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        int cardH = Math.Max(96, titleSize.Height + 6 + subSize.Height + 40);
        return cardH + 36;
    }
}
