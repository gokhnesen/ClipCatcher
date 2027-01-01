using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.Threading;

public sealed class SavedTrim
{
    public string Path;
    public long Length, ModifiedUtc;
    public decimal Start, End;
}

public class Options
{
    public System.Collections.Generic.List<SavedTrim> SavedTrims = new System.Collections.Generic.List<SavedTrim>();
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
    public static Color bg = Theme.Canvas, mint = Theme.Ready,
                        sub = Theme.Secondary, lilac = Theme.Accent;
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
        c.BackColor = y >= 84 ? card : bg;
        dashboard.Controls.Add(c);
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
        box.AccessibleName = name;
        return Add(box, box.Text, x, y + 25, w, 36);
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
        b = Btn("", x, 504, 165, 36,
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
    readonly DashboardViewport viewport = new DashboardViewport { Dock = DockStyle.Fill, AutoScroll = true };
    readonly DashboardSurface dashboard = new DashboardSurface();
    float dashboardScale = 1;
    int Unit(int value)
    {
        return (int)Math.Round(value * dashboardScale);
    }

    void LayoutDashboard()
    {
        if (dashboardLayout.Count == 0 || WindowState == FormWindowState.Minimized)
            return;
        bool stacked = viewport.Width < Unit(860);
        int height = Unit(stacked ? 1280 : 726);
        int width = viewport.Width - (viewport.Height < height ? SystemInformation.VerticalScrollBarWidth : 0);
        int extraWidth = width - Unit(924);
        int galleryShift = stacked ? Unit(402) : 0;
        int galleryExtra = extraWidth + galleryShift;
        int galleryTop = stacked ? Unit(616) : Unit(84);
        int galleryOffset = galleryTop - Unit(84);
        int footerOffset = stacked ? Unit(544) : 0;
        int captureOffset = stacked ? Math.Max(0, (width - Unit(430)) / 2) : 0;

        dashboard.SuspendLayout();
        dashboard.Size = new Size(width, height);
        dashboard.CaptureBounds = new Rectangle(Unit(24), Unit(84),
            stacked ? width - Unit(48) : Unit(382), Unit(520));
        dashboard.GalleryBounds = new Rectangle(Unit(426) - galleryShift, galleryTop,
            Unit(474) + galleryExtra, Unit(520));
        dashboard.FooterBounds = new Rectangle(Unit(24), Unit(612) + footerOffset,
            width - Unit(48), Unit(stacked ? 118 : 108));

        foreach (var entry in dashboardLayout)
        {
            var control = entry.Key;
            var rect = entry.Value;
            if (rect.Y < Unit(84))
            {
                if (control == status)
                {
                    rect.X = stacked ? Unit(298) : rect.X;
                    rect.Width = width - rect.X - Unit(28);
                    rect.Height = Unit(48);
                    rect.Y = Unit(15);
                }
                else if (stacked)
                    rect.Width = Math.Min(rect.Width, Unit(214));
            }
            else if (rect.Y >= Unit(612))
            {
                rect.Y += footerOffset;
                if (rect.X >= Unit(640))
                {
                    rect.X += extraWidth;
                    if (stacked && rect.Y >= Unit(1200))
                        rect.Y += Unit(9);
                }
                else if (control == pathBox)
                    rect.Width = stacked ? width - Unit(84) : rect.Width + extraWidth;
                else if (control == note)
                    rect.Width += extraWidth;
                if (stacked && control == note)
                    rect.Y += Unit(9);
                if (stacked && control == pathBox)
                    rect.Y += Unit(9);
            }
            else if (rect.X >= Unit(425))
            {
                rect.X -= galleryShift;
                rect.Y += galleryOffset;
                if (control == list || control == empty)
                    rect.Width += galleryExtra;
                else if (control == count && galleryExtra < 0)
                    rect.Width = Math.Max(0, rect.Width + galleryExtra);
                else if (entry.Value.X >= Unit(675) && control != rename)
                    rect.X += galleryExtra;
            }
            else
                rect.X += captureOffset;
            control.Bounds = rect;
        }
        list.ItemHeight = list.Height / 4;
        dashboard.ResumeLayout(false);
        viewport.AutoScrollMinSize = new Size(0, height);
        viewport.PerformLayout();
        dashboard.Invalidate();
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
        if (cfg.SavedTrims == null) cfg.SavedTrims = new System.Collections.Generic.List<SavedTrim>();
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
        MinimumSize = new Size(510, 420);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        viewport.Controls.Add(dashboard);
        Controls.Add(viewport);
        Txt("ClipCatcher", 80, 15, 220, 28, Color.White).Height = 35;
        var trayHint = Txt("Tepside yakalama sürer.", 82, 51, 298, 13, sub);
        status = Txt("●   Beklemede", 419, 25, 477, 15, mint);
        status.TextAlign = ContentAlignment.MiddleRight;
        status.BackColor = bg;
        status.AccessibleName = "Yakalama durumu";
        Txt("Yakalama", 46, 106, 182, 23, Color.White);
        key = Btn(KeyName(), 244, 106, 140, 34,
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
        key.Fill = Theme.Selected;
        key.Font = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        var tip = new ToolTip();
        Disposed += (s, e) => tip.Dispose();
        key.AccessibleDescription = "Klip kısayolunu değiştirmek için Enter tuşuna bas.";
        tip.SetToolTip(key, "Klip kısayolunu değiştirmek için tıkla");
        tip.SetToolTip(trayHint, trayHint.Text);
        save = Btn("Klip kaydet", 46, 151, 338, 44, Save);
        save.Fill = lilac;
        save.Ink = bg;
        save.Font = new Font("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
        save.Enabled = false;
        Btn("Ekran görüntüsü al", 46, 203, 230, 36, TakeScreenshot);
        screenshotKey = Btn("F9", 284, 203, 100, 36, EditScreenshotShortcut);
        screenshotKey.AccessibleName = "Ekran görüntüsü kısayolunu değiştir";
        screenshotKey.LostFocus += (sender, args) => EndScreenshotEdit();
        duration = Choice("Klip süresi", 46, 253, 165, cfg.Duration, "30 saniye", "60 saniye");
        rate = Choice("Kare hızı", 219, 253, 165, cfg.Rate, "30 FPS", "60 FPS");
        quality = Choice("Kalite", 46, 328, 183, cfg.Quality, "Discord • 20 MB", "Küçük • 10 MB", "Yüksek • 12 Mbps");
        string[] monitors = new string[Screen.AllScreens.Length];
        for (int i = 0; i < monitors.Length; i++)
            monitors[i] = "Ekran " + (i + 1);
        screen = Choice("Ekran", 237, 328, 147, cfg.Screen, monitors);
        Txt("Kodlayıcı", 46, 404, 338, 14, sub);
        encoder = new Picker(VideoEncoder.Labels, cfg.Encoder,
                             () =>
                             {
                                 candidate = 0;
                                 ApplySettings();
                             }) { Fill = field, Ink = lilac };
        Add(encoder, encoder.Text, 46, 429, 338, 36);
        encoder.AccessibleName = "Kodlayıcı";
        choices = VideoEncoder.Candidates(encoder.SelectedIndex, screen.SelectedIndex);
        Txt("Ses kaynakları", 46, 477, 300, 14, sub);
        sys = Source("Sistem sesi", 46, cfg.SystemAudio);
        mic = Source("Mikrofon", 219, cfg.Mic);
        tip.SetToolTip(sys, "Varsayılan çıkıştaki oyun, Discord ve diğer sesler");
        info = Txt("", 46, 552, 338, 14, sub);
        Hint();
        var line = Add(new Panel(), "", 46, 143, 338, 4);
        line.BackColor = field;
        bar = new Panel() { BackColor = mint, Dock = DockStyle.Left, Width = 0 };
        line.Controls.Add(bar);
        Gallery();
        Txt("Kayıt klasörü", 42, 620, 240, 14, sub);
        pathBox = Add(new TextBox() { ReadOnly = true, BorderStyle = BorderStyle.None }, "", 42, 647, 580, 26);
        pathBox.BackColor = Theme.Recess;
        pathBox.AccessibleName = "Kayıt klasörünün yolu";
        Btn("Değiştir", 640, 629, 112, 38, ChooseFolder);
        Btn("Klasörü aç", 762, 629, 120, 38,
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
        note = Txt("", 42, 683, 653, 14, mint);
        var manage = Btn("Uygulamayı kaldır…", 706, 677, 176, 33, Uninstall);
        manage.Ink = sub;
        Load += (s, e) =>
        {
            dashboardScale = save.Width / 338f;
            dashboard.ScaleFactor = dashboardScale;
            foreach (Control control in dashboard.Controls) dashboardLayout[control] = control.Bounds;
            FitWorkingArea();
            viewport.SizeChanged += (sender, args) => LayoutDashboard();
            LayoutDashboard();
        };
        Shown += (s, e) =>
        {
            RefreshClips();
            key.Select();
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
            string temporary = settings + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var f = File.Create(temporary)) new XmlSerializer(typeof(Options)).Serialize(f, cfg);
                if (File.Exists(settings)) File.Replace(temporary, settings, null);
                else File.Move(temporary, settings);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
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
