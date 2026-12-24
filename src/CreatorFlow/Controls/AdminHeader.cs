namespace CreatorFlow.Controls;

internal static class AdminHeader
{
    public static void Arrange(Control header, Label title, Label description, Control bottom)
    {
        void UpdateLayout()
        {
            int width = header.ClientSize.Width - 40;
            if (width <= 0) return;
            description.MaximumSize = new Size(width, 0);
            description.Top = title.Bottom + 4;
            bottom.MaximumSize = new Size(width, 0);
            bottom.Top = description.Bottom + 10;
            header.Height = bottom.Bottom + 16;
        }

        header.SizeChanged += (_, _) => UpdateLayout();
        title.SizeChanged += (_, _) => UpdateLayout();
        description.SizeChanged += (_, _) => UpdateLayout();
        bottom.SizeChanged += (_, _) => UpdateLayout();
        UpdateLayout();
    }
}
