using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Keep native snap, resizing, keyboard and caption buttons. Apply before the first paint.
class DarkForm : Form
{
    Rectangle windowBounds;
    FormWindowState windowState;
    FormBorderStyle windowBorder;
    bool fullScreen;
    public bool AllowFullScreen { get; set; }
    public bool IsFullScreen { get { return fullScreen; } }
    public event EventHandler FullScreenChanged;

    public void ToggleFullScreen()
    {
        if (!AllowFullScreen) return;
        SuspendLayout();
        try
        {
            if (!fullScreen)
            {
                var screen = Screen.FromControl(this);
                windowState = WindowState;
                windowBounds = windowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                windowBorder = FormBorderStyle;
                fullScreen = true;
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                Bounds = screen.Bounds;
            }
            else
            {
                fullScreen = false;
                FormBorderStyle = windowBorder;
                Bounds = windowBounds;
                WindowState = windowState;
            }
        }
        finally { ResumeLayout(true); }
        if (FullScreenChanged != null) FullScreenChanged(this, EventArgs.Empty);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys key)
    {
        if (AllowFullScreen && (key == Keys.F11 || (fullScreen && key == Keys.Escape)))
        {
            ToggleFullScreen();
            return true;
        }
        return base.ProcessCmdKey(ref message, key);
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyCaption();
    }
    void ApplyCaption()
    {
        if (FormBorderStyle == FormBorderStyle.None || SystemInformation.HighContrast)
            return;
        int dark = 1, caption = ColorTranslator.ToWin32(App.bg),
            border = ColorTranslator.ToWin32(Color.FromArgb(64, 57, 85)),
            text = ColorTranslator.ToWin32(Color.FromArgb(232, 227, 249));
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
                cancel.Fill = Color.FromArgb(53, 49, 73);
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
                return Color.FromArgb(66, 58, 87);
            }
        }
        public override Color MenuItemSelected
        {
            get {
                return Color.FromArgb(63, 52, 88);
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
