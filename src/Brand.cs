using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class Brand
{
    public static void Camera(Graphics g, float x, float y, float size)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(size / 64f, size / 64f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Tile.Box(g, new Rectangle(2, 2, 60, 60), Theme.Selected, 18);
        using (var bracket = new Pen(Theme.Accent, 3) { LineJoin = LineJoin.Round, StartCap = LineCap.Round,
                                                       EndCap = LineCap.Round })
        using (var play = new SolidBrush(Theme.Accent))
        {
            g.DrawLines(bracket, new[] { new Point(13, 25), new Point(13, 14), new Point(24, 14) });
            g.DrawLines(bracket, new[] { new Point(40, 50), new Point(51, 50), new Point(51, 39) });
            g.FillPolygon(play, new[] { new Point(26, 21), new Point(43, 32), new Point(26, 43) });
            g.FillEllipse(play, 46, 13, 6, 6);
        }
        g.Restore(state);
    }

    public static void Empty(Graphics g, Size size, string key)
    {
        var bounds = new Rectangle(0, 0, size.Width - 1, size.Height - 1);
        Tile.Box(g, bounds, Theme.Recess, 16);
        int center = size.Width / 2, y = size.Height / 2 - 85;
        using (var lines = new Pen(Theme.Border))
        {
            g.DrawLine(lines, center - 74, y + 34, center - 49, y + 34);
            g.DrawLine(lines, center + 49, y + 34, center + 74, y + 34);
        }
        Camera(g, center - 34, y, 68);
        using (var title = new Font("Segoe UI Semibold", 22, GraphicsUnit.Pixel))
        using (var body = new Font("Segoe UI", 15, GraphicsUnit.Pixel))
        {
            const TextFormatFlags centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                             TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, "İlk klibini yakala", title,
                                  new Rectangle(12, y + 82, size.Width - 24, 32), Color.White, centered);
            TextRenderer.DrawText(g, "Son anları kaydetmek için " + key + " tuşuna bas.", body,
                                  new Rectangle(20, y + 119, size.Width - 40, 48), Theme.Secondary,
                                  centered | TextFormatFlags.WordBreak);
        }
    }
}

sealed class Welcome : Control
{
    public Func<string> Shortcut;
    public Welcome()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.Selectable, false);
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
        AccessibleName = "Henüz klip yok";
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Brand.Empty(e.Graphics, ClientSize, Shortcut());
    }
}
