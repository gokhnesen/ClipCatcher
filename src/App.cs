using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Threading;

public class Options
{
    public int Duration = 0, Rate = 0, Quality = 0, Screen = 0;
    public bool SystemAudio = true, Mic = true;
    public int Encoder;
    public Keys Hotkey = Keys.F12;
    public Keys ScreenshotShortcut = Keys.F9;
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "ClipCatcher");
}
partial class App : DarkForm
{
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    public static Color bg = Color.FromArgb(20, 18, 31), mint = Color.FromArgb(124, 235, 206),
                        sub = Color.FromArgb(191, 184, 215), lilac = Color.FromArgb(197, 174, 255);
    static string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                          "ClipCatcher", "settings.xml");
    Options cfg = new Options();
    Replay engine, previousReplay;
    bool startHidden;
    NotifyIcon tray = new NotifyIcon();
    Picker duration, rate, quality, screen, encoder;
    VideoMode[] choices;
    int candidate;
    bool probing;
    Tile sys, mic, save, key;
    Label status, note, info;
    Panel bar;
    bool listening;
    Keys shortcut;
    ToolStripMenuItem traySave;
    bool exiting, pending, bound;
    double retryAt;
    string lastError;
    bool resumeCapture;
    double wakeReady;
    System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    T Add<T>(T c, string title, int x, int y, int w, int h)
        where T : Control
    {
        c.Text = title;
        c.SetBounds(x, y, w, h);
        c.ForeColor = Color.WhiteSmoke;
        c.BackColor = y >= 84 && y < 606 ? card : bg;
        Controls.Add(c);
        return c;
    }
    Label Txt(string text, int x, int y, int w, int size, Color color)
    {
        var c = Add(new Label(), text, x, y, w, size + 14);
        c.ForeColor = color;
        c.Font = new Font(size >= 20 ? "Segoe UI Semibold" : "Segoe UI", size, FontStyle.Regular, GraphicsUnit.Pixel);
        c.AutoEllipsis = true;
        c.UseMnemonic = false;
        return c;
    }
    Tile Btn(string title, int x, int y, int w, int h, Action action)
    {
        var b = Add(new Tile() { Fill = field, Ink = Color.WhiteSmoke }, title, x, y, w, h);
        b.Click += (s, e) => action();
        return b;
    }
    Picker Choice(string name, int x, int y, int w, int index, params string[] items)
    {
        Txt(name, x, y, w, 14, sub);
        var box = new Picker(items, index,
                             () =>
                             {
                                 Hint();
                                 ApplySettings();
                             }) { Fill = field, Ink = Color.WhiteSmoke };
        return Add(box, box.Text, x, y + 25, w, 39);
    }
    Tile Source(string label, int x, bool on)
    {
        Tile b = null;
        Action paint = () =>
        {
            b.Text = label;
            b.Switch = true;
            b.Invalidate();
        };
        b = Btn("", x, 357, 165, 39,
                () =>
                {
                    b.Chosen = !b.Chosen;
                    paint();
                    ApplySettings();
                });
        b.Chosen = on;
        paint();
        return b;
    }
    string KeyName()
    {
        return new KeysConverter().ConvertToString(shortcut);
    }
    void Hint()
    {
        info.Text = quality.SelectedIndex == 2
                        ? "12 Mbps   •   Yaklaşık " + (duration.SelectedIndex == 0 ? "46" : "91") + " MB"
                        : "H.264   •   " + (quality.SelectedIndex == 0 ? "20" : "10") + " MB altında MP4";
    }
    readonly System.Collections.Generic.Dictionary<Control, Rectangle> dashboardLayout =
        new System.Collections.Generic.Dictionary<Control, Rectangle>();
    Size dashboardSize = new Size(924, 726);

    void LayoutDashboard()
    {
        if (dashboardLayout.Count == 0 || WindowState == FormWindowState.Minimized) return;
        int extraWidth = ClientSize.Width - dashboardSize.Width;
        int extraHeight = ClientSize.Height - dashboardSize.Height;
        SuspendLayout();
        foreach (var entry in dashboardLayout)
        {
            var control = entry.Key;
            var rect = entry.Value;
            if (control == list || control == empty)
            {
                rect.Width += extraWidth;
                rect.Height += extraHeight;
            }
            else if (Array.IndexOf(remove, control) >= 0)
            {
                rect.X += extraWidth;
                int row = Array.IndexOf(remove, control);
                int rowHeight = (dashboardLayout[list].Height + extraHeight) / 4;
                rect.Y = dashboardLayout[list].Top + row * rowHeight + (rowHeight - rect.Height) / 2;
            }
            else if (rect.Y >= 610)
            {
                rect.Y += extraHeight;
                if (rect.X >= 640) rect.X += extraWidth;
                else if (control == pathBox || control == note) rect.Width += extraWidth;
            }
            else if (rect.X >= 425)
            {
                if (rect.Y >= 490) rect.Y += extraHeight;
                if (rect.X >= 675 || control == status) rect.X += extraWidth;
            }
            else if (extraHeight < 0 && rect.Y >= 145)
            {
                rect.Y += (int)(extraHeight * (rect.Y - 145) / 435.0);
            }
            control.Bounds = rect;
        }
        list.ItemHeight = Math.Max(1, list.Height / 4);
        ResumeLayout(false);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        float z = dashboardSize.Width / 924f;
        float width = ClientSize.Width / z, height = ClientSize.Height / z;
        e.Graphics.ScaleTransform(z, z);
        Tile.Box(e.Graphics, new Rectangle(24, 84, 382, (int)Math.Min(520, height - 206)), card, 30);
        Tile.Box(e.Graphics, new Rectangle(426, 84, (int)width - 450, (int)height - 206), card, 30);
        Brand.Camera(e.Graphics, 24, 15, 52);
        using (var pen = new Pen(Color.FromArgb(58, 51, 78)))
            e.Graphics.DrawLine(pen, 25, height - 49, width - 25, height - 49);
    }

    App()
    {
        try
        {
            string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                         "Klip", "ayarlar.xml");
            using (var f = File.OpenRead(File.Exists(settings) ? settings : legacy)) cfg =
                (Options) new XmlSerializer(typeof(Options)).Deserialize(f);
        }
        catch
        {
        }
        shortcut = cfg.Hotkey;
        screenshotShortcut = cfg.ScreenshotShortcut;
        DoubleBuffered = true;
        Text = "ClipCatcher";
        BackColor = bg;
        Font = new Font("Segoe UI", 15, FontStyle.Regular, GraphicsUnit.Pixel);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(924, 726);
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimumSize = new Size(940, 682);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Txt("ClipCatcher", 84, 21, 180, 28, Color.White);
        encoder = new Picker(VideoEncoder.Labels, cfg.Encoder,
                             () =>
                             {
                                 candidate = 0;
                                 ApplySettings();
                             }) { Fill = field, Ink = lilac };
        Add(encoder, encoder.Text, 263, 24, 232, 38);
        status = Txt("●   Beklemede", 633, 30, 263, 16, mint);
        status.TextAlign = ContentAlignment.TopRight;
        Txt("Anında klip", 44, 103, 182, 21, Color.White);
        key = Btn(KeyName(), 254, 102, 130, 34,
                  () =>
                  {
                      if (bound)
                      {
                          Unbind();
                          bound = false;
                      }
                      listening = true;
                      key.Text = "Tuşa bas…";
                  });
        key.Ink = lilac;
        key.Fill = Color.FromArgb(65, 51, 94);
        key.Font = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        var tip = new ToolTip();
        tip.SetToolTip(key, "Klip kısayolunu değiştirmek için tıkla");
        duration = Choice("Klip süresi", 46, 154, 165, cfg.Duration, "30 saniye", "60 saniye");
        rate = Choice("Kare hızı", 219, 154, 165, cfg.Rate, "30 FPS", "60 FPS");
        quality = Choice("Kalite", 46, 235, 183, cfg.Quality, "Discord • 20 MB", "Küçük • 10 MB", "Yüksek • 12 Mbps");
        string[] monitors = new string[Screen.AllScreens.Length];
        for (int i = 0; i < monitors.Length; i++)
            monitors[i] = "Ekran " + (i + 1);
        screen = Choice("Tam ekran", 237, 235, 147, cfg.Screen, monitors);
        choices = VideoEncoder.Candidates(encoder.SelectedIndex, screen.SelectedIndex);
        Txt("Ses kaynakları", 46, 330, 300, 14, sub);
        sys = Source("Sistem sesi", 46, cfg.SystemAudio);
        mic = Source("Mikrofon", 219, cfg.Mic);
        tip.SetToolTip(sys, "Varsayılan çıkıştaki oyun, Discord ve diğer sesler");
        info = Txt("", 45, 421, 339, 14, lilac);
        Hint();
        var line = Add(new Panel(), "", 46, 454, 338, 7);
        line.BackColor = field;
        bar = new Panel() { BackColor = mint, Dock = DockStyle.Left, Width = 0 };
        line.Controls.Add(bar);
        Txt("Ekran görüntüsü", 46, 481, 156, 14, sub);
        screenshotKey = Btn("F9", 209, 475, 175, 32, EditScreenshotShortcut);
        screenshotKey.LostFocus += (sender, args) => EndScreenshotEdit();
        Txt("Pencereyi kapatsan da kayıt devam eder.", 45, 510, 340, 14, sub);
        save = Btn("Klip kaydet", 46, 539, 338, 42, Save);
        save.Fill = lilac;
        save.Ink = bg;
        save.Font = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        save.Enabled = false;
        Txt("Kayıt klasörü", 24, 619, 240, 14, sub);
        pathBox = Add(new TextBox() { ReadOnly = true, BorderStyle = BorderStyle.None }, "", 26, 647, 607, 30);
        Btn("Değiştir", 646, 628, 112, 40, ChooseFolder);
        Btn("Klasörü aç", 768, 628, 132, 40,
            () =>
            {
                try
                {
                    Directory.CreateDirectory(cfg.Folder);
                    Open(cfg.Folder, false);
                }
                catch (Exception e)
                {
                    Tell(e.Message);
                }
            });
        note = Txt("", 24, 685, 695, 14, mint);
        var manage = Btn("Uygulamayı kaldır…", 728, 681, 168, 33, Uninstall);
        manage.Ink = sub;
        Gallery();
        Load += (s, e) =>
        {
            dashboardSize = ClientSize;
            foreach (Control control in Controls) dashboardLayout[control] = control.Bounds;
            SizeChanged += (sender, args) => LayoutDashboard();
        };
        Shown += (s, e) =>
        {
            RefreshClips();
            ActiveControl = pathBox;
            pathBox.Select(0, 0);
            Persist();
            BindShortcut();
            BindScreenshot();
            StartBuffer();
            if (startHidden)
                Hide();
        };

        var menu = new DarkMenu();
        menu.Items.Add("ClipCatcher’ı aç", null, (s, e) => Reveal());
        menu.Items.Add("Tüm klipler", null,
                       (s, e) =>
                       {
                           Reveal();
                           ShowLibrary();
                       });
        traySave = (ToolStripMenuItem)menu.Items.Add("Klip kaydet", null, (s, e) => Save());
        traySave.Enabled = false;
        screenshotMenu = (ToolStripMenuItem)menu.Items.Add("Ekran görüntüsü al", null, (s, e) => TakeScreenshot());
        key.LostFocus += (s, e) => CancelListening();
        menu.Items.Add("ClipCatcher’ı kaldır…", null, (s, e) => Uninstall());
        menu.Items.Add("Çıkış", null,
                       (s, e) =>
                       {
                           exiting = true;
                           Close();
                       });
        tray.Icon = Icon;
        tray.Text = "ClipCatcher • Beklemede";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (s, e) => Reveal();
        tray.Visible = true;
        timer.Interval = 500;
        timer.Tick += (s, e) => UpdateState();
        timer.Start();
        note.Text = "Klip hazırlanıyor…";
    }
    void Reveal()
    {
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        RefreshClips();
        UpdateState();
    }
    void ChooseFolder()
    {
        using (var d = new FolderBrowserDialog() { SelectedPath = cfg.Folder }) if (d.ShowDialog() == DialogResult.OK)
        {
            cfg.Folder = d.SelectedPath;
            RefreshClips();
            Persist();
            if (engine != null)
                engine.Folder = cfg.Folder;
        }
    }
    void Persist()
    {
        cfg.Duration = duration.SelectedIndex;
        cfg.Rate = rate.SelectedIndex;
        cfg.Screen = screen.SelectedIndex;
        cfg.Quality = quality.SelectedIndex;
        cfg.Encoder = encoder.SelectedIndex;
        cfg.Hotkey = shortcut;
        cfg.ScreenshotShortcut = screenshotShortcut;
        cfg.SystemAudio = sys.Chosen;
        cfg.Mic = mic.Chosen;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            using (var f = File.Create(settings)) new XmlSerializer(typeof(Options)).Serialize(f, cfg);
        }
        catch (Exception e)
        {
            Tell(e.Message);
        }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys k)
    {
        if (editingScreenshot && HandleScreenshotKey(k)) return true;
        if (!listening)
            return base.ProcessCmdKey(ref msg, k);
        Keys code = k & Keys.KeyCode;
        if (code == Keys.ShiftKey || code == Keys.ControlKey || code == Keys.Menu)
            return true;
        if (code != Keys.Escape)
        {
            if ((k & Keys.Modifiers) == 0 && (code < Keys.F1 || code > Keys.F24))
            {
                Tell("F tuşu veya Ctrl, Alt ya da Shift ile birlikte bir tuş seç.");
                return true;
            }
            Keys previous = shortcut;
            shortcut = k;
            if (!BindShortcut())
            {
                shortcut = previous;
                BindShortcut();
                Tell("Bu tuş kullanılıyor. Önceki kısayol korundu.");
            }
            else
            {
                Persist();
                Tell(KeyName() + " ile son anları kaydet.");
            }
        }
        CancelListening();
        return true;
    }
    void Tell(string text)
    {
        note.Text = text;
        if (!Visible && tray.Visible && IsHandleCreated)
            tray.ShowBalloonTip(2200, "ClipCatcher", text.Length > 200 ? text.Substring(0, 200) : text,
                                ToolTipIcon.Info);
    }
    void CancelListening()
    {
        if (!listening)
            return;
        listening = false;
        key.Text = KeyName();
        empty.Invalidate();
        if (!bound)
            BindShortcut();
    }
    bool BindShortcut()
    {
        uint mods = 0x4000u | ((shortcut & Keys.Control) != 0 ? 2u : 0u) | ((shortcut & Keys.Shift) != 0 ? 4u : 0u) |
                    ((shortcut & Keys.Alt) != 0 ? 1u : 0u);
        bound = Bind(mods);
        if (!bound)
            Tell("Kısayol kullanılamıyor. Başka bir tuş seç.");
        if (bound)
            tray.Text = "ClipCatcher • " + KeyName() + " • Arka planda";
        return bound;
    }
    void ApplySettings()
    {
        Persist();
        choices = VideoEncoder.Candidates(cfg.Encoder, cfg.Screen);
        candidate = 0;
        if ((engine != null && engine.Busy) || (previousReplay != null && previousReplay.Busy))
        {
            pending = true;
            return;
        }
        StopBuffer();
        StartBuffer();
    }
    void StartBuffer()
    {
        DisposeActiveReplay();
        pending = false;
        try
        {
            engine = new Replay(cfg.Duration == 0 ? 30 : 60, cfg.Rate == 0 ? 30 : 60, cfg.Quality, cfg.SystemAudio,
                                cfg.Mic, cfg.Folder, cfg.Screen, false, choices[candidate]);
            probing = true;
            encoder.Text = "Deneniyor • " + VideoEncoder.Name(choices[candidate]);
            if (bound)
                note.Text = KeyName() + " son " + (cfg.Duration == 0 ? 30 : 60) +
                            " saniyeyi kaydeder. Çıkmak için sistem tepsisini kullan.";
            UpdateState();
        }
        catch (Exception e)
        {
            Retry(e.Message);
        }
    }
    void StopBuffer()
    {
        if (previousReplay != null)
            previousReplay.Dispose();
        previousReplay = null;
        DisposeActiveReplay();
    }
    void DisposeActiveReplay()
    {
        if (engine != null)
        {
            engine.Dispose();
            engine = null;
        }
        save.Enabled = traySave.Enabled = false;
        bar.Width = 0;
    }
    void Retry(string error)
    {
        if (engine != null && engine.Seconds >= 1 && engine.VideoFailed &&
            (previousReplay == null || engine.Seconds >= previousReplay.Seconds))
        {
            if (previousReplay != null)
                previousReplay.Dispose();
            previousReplay = engine;
            previousReplay.Freeze();
            engine = null;
        }
        DisposeActiveReplay();
        save.Enabled = traySave.Enabled = previousReplay != null;
        retryAt = SoundRing.Now + 1;
        encoder.Text = VideoEncoder.Labels[cfg.Encoder];
        status.Text = previousReplay == null ? "●  Yeniden deneniyor" : "●  Bağlanıyor · Önceki klip hazır";
        tray.Text = "ClipCatcher • Yeniden deneniyor";
        note.Text = Replay.DisplayInterrupted(error) ? "Ekran bağlantısı yeniden kuruluyor…" : error;
        lastError = error;
    }
    void UpdateState()
    {
        if (SoundRing.Now < wakeReady) return;
        if (engine == null)
        {
            if (pending && (previousReplay == null || !previousReplay.Busy))
                StopBuffer();
            if (SoundRing.Now >= retryAt)
                StartBuffer();
            return;
        }
        if (pending && !engine.Busy && (previousReplay == null || !previousReplay.Busy))
        {
            StopBuffer();
            StartBuffer();
            return;
        }
        if (resumeCapture && !engine.Busy)
        {
            if (SoundRing.Now < retryAt) return;
            retryAt = SoundRing.Now + 2;
            try { if (engine.Reconnect()) resumeCapture = false; }
            catch (Exception) { note.Text = "Uyku sonrası ekran bağlantısı yeniden kuruluyor…"; }
            return;
        }
        string error = engine.Error;
        if (error != null && !engine.Busy)
        {
            if (engine.VideoFailed && candidate + 1 < choices.Length && engine.Seconds < 1 && !Replay.DisplayInterrupted(error))
            {
                candidate++;
                DisposeActiveReplay();
                retryAt = SoundRing.Now;
                return;
            }
            if (Replay.DisplayInterrupted(error) || engine.Seconds >= 1)
            {
                status.Text = "●  Ekrana yeniden bağlanıyor · " + (int)engine.Seconds + " sn";
                note.Text = "Ekran bağlantısı yeniden kuruluyor…";
                lastError = error;
                if (SoundRing.Now >= retryAt)
                {
                    retryAt = SoundRing.Now + 2;
                    try { engine.Reconnect(); }
                    catch (Exception) { note.Text = "Ekran bağlantısı yeniden kuruluyor…"; }
                }
                return;
            }
            candidate = 0;
            Retry(error);
            return;
        }
        if (probing && engine.Seconds >= 1)
        {
            probing = false;
            encoder.Text = (cfg.Encoder == 0 ? "Oto • " : "") + VideoEncoder.Name(choices[candidate]);
            if (choices[candidate] == VideoMode.Cpu)
                Tell("İşlemciyle kayıt açık. CPU yükünü azaltmak için 30 FPS kullanabilirsin.");
        }
        if (engine.Seconds >= 1 && lastError != null)
        {
            lastError = null;
            note.Text = KeyName() + " ile klip kaydedebilirsin. " + screenshotMenu.Text + ".";
            tray.Text = "ClipCatcher • " + KeyName() + " • Arka planda";
        }
        double sec = engine.Seconds;
        if (previousReplay != null && sec >= previousReplay.Seconds && !previousReplay.Busy)
        {
            previousReplay.Dispose();
            previousReplay = null;
        }
        int total = cfg.Duration == 0 ? 30 : 60;
        int count = Math.Min(total, (int)Math.Floor(sec));
        timer.Interval = sec >= total ? 1000 : 500;
        save.Enabled = traySave.Enabled =
            (sec >= 1 || previousReplay != null) && !engine.Busy && (previousReplay == null || !previousReplay.Busy);
        if (!Visible)
            return;
        status.Text = previousReplay != null ? "●  Önceki klip hazır · " + count + " / " + total + " sn"
                                             : "●  " + (sec >= total ? "Hazır" : "Geçmiş birikiyor") + "     " + count +
                                                   " / " + total + " sn";
        bar.Width = (int)(bar.Parent.Width * sec / total);
    }
    void Save()
    {
        SaveUntil(SoundRing.Now);
    }
    void SaveUntil(double cutoff)
    {
        Replay source = previousReplay ?? engine;
        if (source == null || source.Busy || (engine != null && engine.Busy))
            return;
        if (source.Seconds < 1)
        {
            Tell("Yakalama başlıyor. Bir saniye sonra tekrar bas.");
            return;
        }
        note.Text = "Klip kaydediliyor…";
        source.Folder = cfg.Folder;
        source.Save(
            (path, error) =>
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(() => Saved(path, error)));
            },
            cutoff);
    }
    protected override void WndProc(ref Message m)
    {
        if (restore != 0 && m.Msg == restore)
            Reveal();
        if (m.Msg == 0x0218 && (m.WParam.ToInt32() == 18 || m.WParam.ToInt32() == 7))
        {
            resumeCapture = engine != null;
            lastError = "Uyku sonrası ekran bağlantısı";
            wakeReady = SoundRing.Now + 1.5;
            retryAt = wakeReady;
        }
        if (m.Msg == 0x00ff)
            CheckF12(m.LParam);
        else if (m.Msg == 0x312 && m.WParam.ToInt32() == 1)
            Save();
        else if (m.Msg == 0x312 && m.WParam.ToInt32() == ScreenshotHotkey)
            TakeScreenshot();
        base.WndProc(ref m);
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && !exiting)
        {
            e.Cancel = true;
            CancelListening();
            EndScreenshotEdit();
            if (library != null)
                library.Close();
            generation++;
            Hide();
            return;
        }
        if ((importing || (previousReplay != null && previousReplay.Busy) || (engine != null && engine.Busy)) &&
            e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            exiting = false;
            Tell("Klip kaydediliyor, lütfen bekle.");
            return;
        }
        generation++;
        list.ClearImages();
        timer.Stop();
        if (!removing)
            Persist();
        if (bound)
            Unbind();
        UnregisterHotKey(Handle, ScreenshotHotkey);
        StopBuffer();
        tray.Visible = false;
        tray.Dispose();
        base.OnFormClosing(e);
    }
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")]
    static extern int RegisterWindowMessage(string name);
    static readonly int restore = RegisterWindowMessage("ClipCatcher_NV_1_Show_A4052B6C");
    static void BringBack()
    {
        PostMessage(new IntPtr(65535), restore, IntPtr.Zero, IntPtr.Zero);
    }
    [STAThread]
    static void Main(string[] args)
    {
        bool first;
        using (var single = new Mutex(true, @"Local\ClipCatcher_NV_1", out first))
        {
            if (!first)
            {
                BringBack();
                return;
            }
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            try
            {
                if (EncoderSetup.Ensure())
                    Application.Run(new App { startHidden = Array.IndexOf(args, "--startup") >= 0 });
            }
            catch (Exception error)
            {
                DarkForm.Prompt(null, "ClipCatcher", error.Message);
            }
        }
    }
}
