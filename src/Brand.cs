using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Paint the camera mascot with GDI+ so empty galleries don't need an image decoder.
static class Brand
{
    static Color lilac = Color.FromArgb(192, 167, 255), pink = Color.FromArgb(255, 167, 194),
                 dark = Color.FromArgb(38, 31, 58), teal = Color.FromArgb(124, 235, 206);
    static void Dot(Graphics g, Color color, int x, int y, int w, int h)
    {
        using (var b = new SolidBrush(color)) g.FillEllipse(b, x, y, w, h);
    }
    static void Shape(Graphics g, Color color, params Point[] pts)
    {
        using (var b = new SolidBrush(color)) g.FillPolygon(b, pts);
    }
    static void Star(Graphics g, int x, int y, int r, Color color)
    {
        var pts = new Point[8];
        for (int i = 0; i < 8; i++)
        {
            var a = i * Math.PI / 4;
            double radius = i % 2 == 0 ? r : r * .35;
            pts[i] = new Point(x + (int)Math.Round(Math.Cos(a) * radius), y + (int)Math.Round(Math.Sin(a) * radius));
        }
        Shape(g, color, pts);
    }
    public static void Camera(Graphics g, float x, float y, float width)
    {
        var state = g.Save();
        g.TranslateTransform(x, y);
        g.ScaleTransform(width / 128f, width / 128f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < 2; i++)
        {
            var m = g.Save();
            if (i == 1)
            {
                g.TranslateTransform(128, 0);
                g.ScaleTransform(-1, 1);
            }
            Shape(g, lilac, new Point(14, 52), new Point(17, 8), new Point(57, 37));
            Shape(g, pink, new Point(24, 34), new Point(25, 21), new Point(44, 35));
            g.Restore(m);
        }
        Tile.Box(g, new Rectangle(4, 32, 120, 83), lilac, 42);
        Tile.Box(g, new Rectangle(10, 39, 108, 68), dark, 32);
        Dot(g, teal, 32, 41, 64, 64);
        Dot(g, dark, 37, 46, 54, 54);
        Shape(g, Color.White, new Point(57, 59), new Point(57, 87), new Point(80, 73));
        Dot(g, pink, 101, 49, 9, 9);
        g.Restore(state);
    }
    public static void Empty(Graphics g, Size size, string key)
    {
        var state = g.Save();
        g.ScaleTransform(size.Width / 426f, size.Height / 336f);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Dot(g, Color.FromArgb(48, 42, 71), 133, 34, 160, 160);
        Dot(g, Color.FromArgb(25, 22, 37), 155, 166, 116, 10);
        Star(g, 123, 84, 12, teal);
        Star(g, 295, 66, 15, pink);
        Star(g, 314, 147, 8, lilac);
        Star(g, 148, 144, 6, pink);
        Dot(g, lilac, 152, 52, 6, 6);
        Dot(g, teal, 294, 119, 5, 5);
        Camera(g, 154, 60, 118);
        using (var font = new Font("Segoe UI Semibold", 20, FontStyle.Regular, GraphicsUnit.Pixel)) using (
            var body = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            var center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            g.Restore(state);
            int h = size.Height, w = size.Width;
            TextRenderer.DrawText(g, "İlk klibini yakala", font, new Rectangle(0, h * 61 / 100, w, h / 9), Color.White,
                                  center);
            TextRenderer.DrawText(g, "Bir anı saklamak için " + key + " tuşuna bas.", body,
                                  new Rectangle(0, h * 73 / 100, w, h / 10), App.sub, center);
        }
    }
}
class Welcome : Control
{
    public Func<string> Shortcut;
    public Welcome()
    {
        DoubleBuffered = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Brand.Empty(e.Graphics, ClientSize, Shortcut());
    }
}
