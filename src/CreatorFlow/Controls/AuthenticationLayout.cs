using CreatorFlow.Theme;

namespace CreatorFlow.Controls;

internal static class AuthenticationLayout
{
    public static void ConfigureResponsiveLayout(
        TableLayoutPanel columns,
        Panel branding,
        Panel formArea,
        Control formCard)
    {
        Form? owner = columns.FindForm();
        bool? previousWideLayout = null;

        formArea.BackColor = UITheme.Neutral50;
        formArea.AutoScroll = false;
        formArea.HorizontalScroll.Maximum = 0;
        formArea.HorizontalScroll.Enabled = false;
        formArea.HorizontalScroll.Visible = false;
        formArea.Padding = Padding.Empty;

        void PositionFormCard()
        {
            if (formArea.ClientSize.Width <= 0 || formArea.ClientSize.Height <= 0) return;
            float scale = columns.DeviceDpi / 96f;
            int padTopOverflow = (int)Math.Round(32 * scale);
            int padSide = (int)Math.Round(24 * scale);
            int fixedWidth = (int)Math.Round(420 * scale);

            int viewportW = Math.Max(1, formArea.ClientSize.Width);
            int viewportH = Math.Max(1, formArea.ClientSize.Height);

            int targetWidth = Math.Min(fixedWidth, Math.Max(260, viewportW - padSide * 2));
            if (formCard.MinimumSize.Width != targetWidth || formCard.MaximumSize.Width != targetWidth)
            {
                formCard.MinimumSize = new Size(targetWidth, 0);
                formCard.MaximumSize = new Size(targetWidth, 0);
                formCard.Width = targetWidth;
            }

            int cardHeight = formCard.PreferredSize.Height;
            if (cardHeight <= 0) cardHeight = formCard.Height;

            bool needVerticalScroll = cardHeight + padTopOverflow * 2 > viewportH;
            if (formArea.AutoScroll != needVerticalScroll)
            {
                formArea.AutoScroll = needVerticalScroll;
                if (!needVerticalScroll) formArea.AutoScrollPosition = Point.Empty;
            }

            formArea.HorizontalScroll.Maximum = 0;
            formArea.HorizontalScroll.Enabled = false;
            formArea.HorizontalScroll.Visible = false;

            int effectiveViewportW = Math.Max(1, formArea.ClientSize.Width);
            int left = Math.Max(padSide, (effectiveViewportW - targetWidth) / 2);
            int top = needVerticalScroll
                ? padTopOverflow
                : (viewportH - cardHeight) / 2;

            formCard.Location = new Point(left, top);
            formArea.AutoScrollMargin = needVerticalScroll ? new Size(0, padTopOverflow) : Size.Empty;

            if (branding.Visible && branding is AuthBrandingPanel brandPanel)
            {
                brandPanel.VerticalCenterY = top + cardHeight / 2;
            }
        }

        void UpdateLayout()
        {
            // Nếu Form đang được nhúng trong AuthenticationHostForm (đã có panel đen cố định bên trái),
            // ẩn branding cục bộ để chỉ render nửa phải.
            bool hostedInShell = owner is not null && !owner.TopLevel && owner.Parent is not null;

            float scale = columns.DeviceDpi / 96f;
            bool wide = !hostedInShell && columns.ClientSize.Width >= (int)Math.Round(900 * scale);
            if (previousWideLayout != wide)
            {
                previousWideLayout = wide;
                columns.SuspendLayout();
                branding.Visible = wide;
                columns.ColumnStyles[0].SizeType = wide ? SizeType.Percent : SizeType.Absolute;
                columns.ColumnStyles[0].Width = wide ? 50f : 0f;
                columns.ColumnStyles[1].SizeType = SizeType.Percent;
                columns.ColumnStyles[1].Width = wide ? 50f : 100f;
                columns.ResumeLayout(true);
            }

            PositionFormCard();
        }

        if (owner is not null)
        {
            owner.Resize += (_, _) => UpdateLayout();
            owner.Shown += (_, _) => UpdateLayout();
            owner.ParentChanged += (_, _) => UpdateLayout();
        }

        columns.SizeChanged += (_, _) => UpdateLayout();
        formArea.SizeChanged += (_, _) => PositionFormCard();
        formCard.SizeChanged += (_, _) => PositionFormCard();
        UpdateLayout();
    }
}
