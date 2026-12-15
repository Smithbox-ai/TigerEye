using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Forms = System.Windows.Forms;

namespace TigerEye;

internal enum TrayCommand { Status, Open, Short, Long, Pause, Resume, Exit }

/// <summary>Styles the existing commands. WinForms keeps ownership of input, accessibility and submenu navigation.</summary>
internal static class TrayMenu
{
    internal static void Apply(Forms.ContextMenuStrip menu)
    {
        var renderer = new Renderer();
        var font = new Font("Segoe UI", Math.Max(10f, SystemFonts.MenuFont?.SizeInPoints ?? 9f));
        menu.Disposed += (_, _) => font.Dispose();
        Configure(menu);

        void Configure(Forms.ToolStripDropDownMenu popup)
        {
            popup.Font = font;
            popup.Renderer = renderer;
            popup.ShowImageMargin = false;
            popup.ShowCheckMargin = false;
            popup.SizeChanged += (_, _) => RoundCorners(popup);
            popup.Opening += (_, _) => Layout(popup);
            popup.DpiChangedAfterParent += (_, _) => Layout(popup);
            foreach (Forms.ToolStripItem item in popup.Items)
                if (item is Forms.ToolStripMenuItem { HasDropDownItems: true } parent &&
                    parent.DropDown is Forms.ToolStripDropDownMenu child)
                    Configure(child);
            Layout(popup);
        }
    }

    // Measure again on opening, since both localized labels and monitor DPI can change between uses.
    private static void Layout(Forms.ToolStripDropDownMenu popup)
    {
        popup.SuspendLayout();
        try
        {
            popup.BackColor = Renderer.Background;
            popup.ForeColor = Renderer.Foreground;
            int inset = popup.LogicalToDeviceUnits(5);
            popup.Padding = new Forms.Padding(inset);
            int textWidth = 0, textHeight = 0;
            foreach (Forms.ToolStripItem item in popup.Items)
            {
                if (item is Forms.ToolStripSeparator) continue;
                var text = Forms.TextRenderer.MeasureText(item.Text, item.Font);
                textWidth = Math.Max(textWidth, text.Width);
                textHeight = Math.Max(textHeight, text.Height);
            }
            int width = Math.Max(popup.LogicalToDeviceUnits(172), textWidth + popup.LogicalToDeviceUnits(76));
            int height = Math.Max(popup.LogicalToDeviceUnits(36), textHeight + popup.LogicalToDeviceUnits(14));
            foreach (Forms.ToolStripItem item in popup.Items)
            {
                item.AutoSize = false;
                item.Margin = Forms.Padding.Empty;
                item.Size = new Size(width, item is Forms.ToolStripSeparator ? popup.LogicalToDeviceUnits(11) : height);
            }
            popup.MinimumSize = new Size(width + 2 * inset, 0);
        }
        finally { popup.ResumeLayout(true); }
        RoundCorners(popup);
    }

    private static void RoundCorners(Forms.ToolStripDropDownMenu popup)
    {
        if (popup.Width < 24 || popup.Height < 24 || Forms.SystemInformation.HighContrast)
        {
            popup.Region = null;
            return;
        }
        using var shape = Rounded(popup.ClientRectangle, popup.LogicalToDeviceUnits(9));
        popup.Region = new Region(shape);
    }

    private static GraphicsPath Rounded(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Export the real menu or submenu without showing it or invoking a command.</summary>
    internal static void RenderSample(Forms.ToolStripDropDownMenu menu, string path)
    {
        if (menu.Visible) throw new InvalidOperationException("Expected a hidden tray menu.");
        Layout(menu);
        menu.PerformLayout();
        using var bitmap = new Bitmap(menu.Width, menu.Height, PixelFormat.Format32bppArgb);
        menu.DrawToBitmap(bitmap, menu.ClientRectangle);
        bitmap.Save(path, ImageFormat.Png);
    }

    private sealed class Renderer : Forms.ToolStripRenderer
    {
        private static bool Contrast => Forms.SystemInformation.HighContrast;
        internal static Color Background => Contrast ? SystemColors.Menu : Color.FromArgb(25, 36, 50);
        internal static Color Foreground => Contrast ? SystemColors.MenuText : Color.FromArgb(244, 247, 250);
        private static Color Edge => Contrast ? SystemColors.MenuText : Color.FromArgb(65, 81, 101);
        private static bool Highlight(Forms.ToolStripItem item) => item.Enabled && (item.Selected || item.Pressed);

        private static Color Ink(Forms.ToolStripItem item)
        {
            if (item.Tag is TrayCommand.Status) return Contrast ? Foreground : Color.FromArgb(243, 199, 131);
            if (!item.Enabled) return Contrast ? SystemColors.GrayText : Color.FromArgb(141, 156, 173);
            return Contrast && Highlight(item) ? SystemColors.HighlightText : Foreground;
        }

        protected override void OnRenderToolStripBackground(Forms.ToolStripRenderEventArgs e) =>
            e.Graphics.Clear(Background);

        protected override void OnRenderToolStripBorder(Forms.ToolStripRenderEventArgs e)
        {
            var popup = e.ToolStrip;
            if (popup.Width < 2 || popup.Height < 2) return;
            using var pen = new Pen(Edge);
            var rect = new Rectangle(0, 0, popup.Width - 1, popup.Height - 1);
            if (Contrast) { e.Graphics.DrawRectangle(pen, rect); return; }
            using var edge = Rounded(rect, popup.LogicalToDeviceUnits(9));
            var state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.DrawPath(pen, edge);
            e.Graphics.Restore(state);
        }

        protected override void OnRenderMenuItemBackground(Forms.ToolStripItemRenderEventArgs e)
        {
            var item = e.Item;
            var popup = e.ToolStrip!;
            var g = e.Graphics;
            var state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (Highlight(item))
            {
                using var brush = new SolidBrush(Contrast ? SystemColors.Highlight : Color.FromArgb(46, 63, 83));
                var rect = new Rectangle(0, 0, item.Width, item.Height);
                if (Contrast) g.FillRectangle(brush, rect);
                else
                {
                    using var shape = Rounded(rect, popup.LogicalToDeviceUnits(5));
                    g.FillPath(brush, shape);
                }
            }
            float scale = popup.DeviceDpi / 96f;
            bool rtl = item.RightToLeft == Forms.RightToLeft.Yes;
            float cx = rtl ? item.Width - 21 * scale : 21 * scale;
            g.TranslateTransform(cx - 10 * scale, item.Height / 2f - 10 * scale);
            g.ScaleTransform(scale, scale);
            bool accent = Highlight(item) || item.Tag is TrayCommand.Open;
            var color = !item.Enabled || Contrast ? Ink(item) :
                accent ? Color.FromArgb(243, 199, 131) : Color.FromArgb(188, 211, 235);
            using var pen = new Pen(color, 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            DrawSymbol(g, pen, item.Tag);
            g.Restore(state);
        }

        protected override void OnRenderItemText(Forms.ToolStripItemTextRenderEventArgs e)
        {
            var popup = e.ToolStrip!;
            bool rtl = e.Item.RightToLeft == Forms.RightToLeft.Yes;
            int left = popup.LogicalToDeviceUnits(rtl ? 30 : 40);
            int width = Math.Max(1, e.Item.Width - popup.LogicalToDeviceUnits(70));
            e.TextRectangle = new Rectangle(left, 0, width, e.Item.Height);
            e.TextColor = Ink(e.Item);
            e.TextFormat |= Forms.TextFormatFlags.VerticalCenter | Forms.TextFormatFlags.SingleLine;
            // A disabled item keeps the clock out of keyboard navigation. The base renderer
            // forces GrayText on disabled entries, so draw the read-only status at full contrast.
            if (e.Item.Tag is TrayCommand.Status)
            {
                Forms.TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, e.TextColor,
                    e.TextFormat | Forms.TextFormatFlags.EndEllipsis);
                return;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(Forms.ToolStripSeparatorRenderEventArgs e)
        {
            int inset = e.ToolStrip!.LogicalToDeviceUnits(9);
            using var pen = new Pen(Edge);
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, inset, y, e.Item.Width - inset, y);
        }

        protected override void OnRenderArrow(Forms.ToolStripArrowRenderEventArgs e)
        {
            if (e.Item is not { } item) return;
            var state = e.Graphics.Save();
            float scale = e.Graphics.DpiX / 96f;
            bool rtl = e.Direction == Forms.ArrowDirection.Left;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TranslateTransform(rtl ? 16 * scale : item.Width - 16 * scale, item.Height / 2f);
            e.Graphics.ScaleTransform(rtl ? -scale : scale, scale);
            using var pen = new Pen(Ink(item), 1.5f) { LineJoin = LineJoin.Round };
            e.Graphics.DrawLines(pen, new Point[] { new(-2, -4), new(2, 0), new(-2, 4) });
            e.Graphics.Restore(state);
        }

        // Local 20-unit grid. Use the command identity, independent of order and translated labels.
        private static void DrawSymbol(Graphics g, Pen pen, object? tag)
        {
            if (tag is int minutes)
            {
                if (minutes == 15)
                {
                    // A quarter-hour sector and two different clock faces for the hour choices.
                    g.DrawArc(pen, 2, 2, 16, 16, 0, 270);
                    g.DrawLine(pen, 10, 2, 10, 10);
                    g.DrawLine(pen, 10, 10, 18, 10);
                    g.DrawArc(pen, 4, 4, 12, 12, -65, 40);
                    return;
                }
                g.DrawEllipse(pen, 2, 2, 16, 16);
                g.DrawLine(pen, 10, 10, 10, 4);
                g.DrawLine(pen, new Point(10, 10), minutes == 60 ? new Point(13, 7) : new Point(14, 10));
                return;
            }
            switch (tag)
            {
                case TrayCommand.Status:
                    g.DrawEllipse(pen, 2, 2, 16, 16);
                    g.DrawLines(pen, new Point[] { new(10, 5), new(10, 10), new(14, 12) });
                    break;
                case TrayCommand.Open:
                    g.DrawRectangle(pen, 2, 3, 16, 14);
                    g.DrawLine(pen, 2, 7, 18, 7);
                    g.DrawLine(pen, 7, 7, 7, 17);
                    break;
                case TrayCommand.Short:
                    g.DrawBezier(pen, 1, 10, 6, 2, 14, 2, 19, 10);
                    g.DrawBezier(pen, 1, 10, 6, 18, 14, 18, 19, 10);
                    g.DrawEllipse(pen, 7, 7, 6, 6);
                    break;
                case TrayCommand.Long:
                    g.DrawBezier(pen, 8, 2, 3, 10, 11, 17, 18, 12);
                    g.DrawBezier(pen, 8, 2, -3, 6, 4, 24, 16, 16);
                    g.DrawLine(pen, 16, 16, 18, 12);
                    g.DrawLine(pen, 15, 2, 15, 7);
                    g.DrawLine(pen, 12.5f, 4.5f, 17.5f, 4.5f);
                    break;
                case TrayCommand.Pause:
                    g.DrawEllipse(pen, 2, 2, 16, 16);
                    g.DrawLine(pen, 8, 7, 8, 13);
                    g.DrawLine(pen, 12, 7, 12, 13);
                    break;
                case TrayCommand.Resume:
                    g.DrawEllipse(pen, 2, 2, 16, 16);
                    g.DrawPolygon(pen, new Point[] { new(8, 6), new(14, 10), new(8, 14) });
                    break;
                case TrayCommand.Exit:
                    g.DrawArc(pen, 2.5f, 3, 15, 15, -52, 284);
                    g.DrawLine(pen, 10, 1.5f, 10, 10);
                    break;
            }
        }
    }
}
