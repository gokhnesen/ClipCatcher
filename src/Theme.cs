using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keep native snap, resizing, keyboard and caption buttons. Apply before the first paint.
class DarkForm : Form
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyCaption();
    }
    public void FitWorkingArea()
    {
        var area = Screen.FromControl(Owner ?? this).WorkingArea;
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
    }
    void ApplyCaption()
    {
        if (FormBorderStyle == FormBorderStyle.None || SystemInformation.HighContrast)
            return;
        int dark = 1, caption = ColorTranslator.ToWin32(App.bg),
            border = ColorTranslator.ToWin32(Theme.Border),
            text = ColorTranslator.ToWin32(Color.WhiteSmoke);
        if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
            DwmSetWindowAttribute(Handle, 19, ref dark, 4);
        DwmSetWindowAttribute(Handle, 34, ref border, 4);
        DwmSetWindowAttribute(Handle, 35, ref caption, 4);
        DwmSetWindowAttribute(Handle, 36, ref text, 4);
    }
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if ((m.Msg == 0x031A || m.Msg == 0x0320) && IsHandleCreated)
            ApplyCaption();
    }
    public static bool Prompt(Form owner, string title, string message, string action = null)
    {
        using (var win = new DarkForm { Text = title, Font = new Font("Segoe UI", 15, GraphicsUnit.Pixel),
                                        StartPosition = owner == null ? FormStartPosition.CenterScreen
                                                                      : FormStartPosition.CenterParent,
                                        ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.FixedDialog,
                                        MinimizeBox = false, MaximizeBox = false, BackColor = App.bg,
                                        ForeColor = Color.White })
        {
            int h =
                Math.Max(56, Math.Min(330, TextRenderer
                                                   .MeasureText(message, win.Font, new Size(413, 1000),
                                                                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix)
                                                   .Height +
                                               14));
            win.ClientSize = new Size(466, h + 100);
            var label = new Label { Text = message, UseMnemonic = false, AutoEllipsis = true,
                                    Bounds = new Rectangle(22, 20, 422, h) };
            var cancel = new Tile { Text = action == null ? "Tamam" : "Vazgeç", Fill = App.lilac, Ink = App.bg,
                                    Bounds = new Rectangle(action == null ? 319 : 172, h + 40, 124, 38),
                                    DialogResult = DialogResult.Cancel };
            win.Controls.AddRange(new Control[] { label, cancel });
            win.CancelButton = cancel;
            if (action != null)
            {
                cancel.Fill = Theme.Control;
                cancel.Ink = Color.White;
                win.Controls.Add(new Tile { Text = action, Fill = App.lilac, Ink = App.bg,
                                            Bounds = new Rectangle(306, h + 40, 137, 38),
                                            DialogResult = DialogResult.OK });
            }
            win.ActiveControl = cancel;
            return win.ShowDialog(owner) == DialogResult.OK;
        }
    }
}
sealed class DarkMenu : ContextMenuStrip
{
    sealed class Palette : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground
        {
            get {
                return App.bg;
            }
        }
        public override Color MenuBorder
        {
            get {
                return Theme.Border;
            }
        }
        public override Color MenuItemSelected
        {
            get {
                return Theme.Selected;
            }
        }
        public override Color MenuItemBorder
        {
            get {
                return MenuItemSelected;
            }
        }
    }
    public DarkMenu()
    {
        Renderer = new ToolStripProfessionalRenderer(new Palette());
        ShowImageMargin = false;
        BackColor = App.bg;
        ForeColor = Color.WhiteSmoke;
    }
}
sealed class GalleryScroll : VScrollBar
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string app, string id);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!SystemInformation.HighContrast)
            SetWindowTheme(Handle, "DarkMode_Explorer", null);
    }
}

static class Theme
{
    public static readonly Color Canvas = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(15, 19, 24);
    public static readonly Color Recess = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(18, 24, 30);
    public static readonly Color Surface = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(25, 32, 40);
    public static readonly Color Control = SystemInformation.HighContrast ? SystemColors.Control : Color.FromArgb(41, 51, 62);
    public static readonly Color Border = SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(57, 71, 83);
    public static readonly Color Secondary = SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(173, 186, 198);
    public static readonly Color Accent = SystemInformation.HighContrast ? SystemColors.Highlight : Color.FromArgb(255, 184, 96);
    public static readonly Color Selected = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(73, 52, 32);
    public static readonly Color Ready = SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(114, 223, 185);
    public static readonly Color EnabledSwitch = SystemInformation.HighContrast ? SystemColors.Window : Color.FromArgb(31, 62, 54);
    public static readonly Color Danger = SystemInformation.HighContrast ? SystemColors.WindowText : Color.FromArgb(255, 170, 176);

    public static void Panel(Graphics g, Rectangle bounds)
    {
        if (bounds.Width < 4 || bounds.Height < 4)
            return;
        Tile.Box(g, bounds, Border, 16);
        bounds.Inflate(-1, -1);
        Tile.Box(g, bounds, Surface, 14);
    }
}

sealed class DashboardViewport : Panel
{
    public DashboardViewport()
    {
        DoubleBuffered = true;
        BackColor = Theme.Canvas;
    }
}

sealed class DashboardSurface : Panel
{
    public Rectangle CaptureBounds, GalleryBounds, FooterBounds;
    public float ScaleFactor = 1;
    public DashboardSurface()
    {
        DoubleBuffered = true;
        BackColor = Theme.Canvas;
        TabStop = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Theme.Panel(e.Graphics, CaptureBounds);
        Theme.Panel(e.Graphics, GalleryBounds);
        Theme.Panel(e.Graphics, FooterBounds);
        Brand.Camera(e.Graphics, 24 * ScaleFactor, 15 * ScaleFactor, 47 * ScaleFactor);
        using (var rule = new Pen(Theme.Border))
            e.Graphics.DrawLine(rule, 24 * ScaleFactor, 73 * ScaleFactor, Width - 24 * ScaleFactor, 73 * ScaleFactor);
    }
}

sealed class ExportProgress : Control
{
    int percent = -1, offset;

    public ExportProgress()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.ProgressBar;
        AccessibleName = "Discord klibi hazırlama ilerlemesi";
    }

    public void UpdateProgress(int value)
    {
        if (percent >= 0 && percent == value) return;
        if (percent != value)
        {
            percent = value;
            AccessibilityNotifyClients(AccessibleEvents.ValueChange, -1);
        }
        if (percent < 0)
            offset += 12;
        Invalidate();
    }

    protected override AccessibleObject CreateAccessibilityInstance()
    {
        return new ExportProgressAccessibleObject(this);
    }

    sealed class ExportProgressAccessibleObject : ControlAccessibleObject
    {
        readonly ExportProgress progress;

        public ExportProgressAccessibleObject(ExportProgress owner) : base(owner)
        {
            progress = owner;
        }

        public override string Value
        {
            get { return progress.percent < 0 ? "Hazırlanıyor" : "%" + progress.percent; }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Tile.Box(e.Graphics, ClientRectangle, Theme.Border, Height);
        int segment = Math.Max(1, Width / 4);
        int position = percent < 0 ? offset % (Width + segment) - segment : 0;
        int end = percent < 0 ? Math.Min(Width, position + segment) : Width * percent / 100;
        int start = Math.Max(0, position);
        Tile.Box(e.Graphics, new Rectangle(start, 0, end - start, Height), Theme.Accent, Height);
    }
}
