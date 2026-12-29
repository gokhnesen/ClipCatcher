using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Collections.Specialized;
using Microsoft.VisualBasic.FileIO;

class Tile : Button
{
    public Color Fill, Ink;
    public bool Chosen, Arrow, Switch;
    bool hover, trash;
    public void TrashAction(string hint)
    {
        trash = true;
        AccessibleName = hint;
        var help = new ToolTip { InitialDelay = 350, ReshowDelay = 100 };
        help.SetToolTip(this, hint);
        Disposed += (s, e) => help.Dispose();
    }
    static void DrawBin(Graphics g, Rectangle area, Color color)
    {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(area.Left + area.Width / 2f, area.Top + area.Height / 2f);
        float scale = Math.Min(area.Width, area.Height) / 36f;
        g.ScaleTransform(scale, scale);
        using (var p = new Pen(color, 1.55f) { StartCap = LineCap.Round, EndCap = LineCap.Round,
                                               LineJoin = LineJoin.Round })
        {
            g.DrawLine(p, -8, -5, 8, -5);
            g.DrawLines(p, new[] { new Point(-3, -5), new Point(-2, -8), new Point(2, -8), new Point(3, -5) });
            using (var path = new GraphicsPath())
            {
                path.AddLine(-6, -5, -5, 6);
                path.AddBezier(-5, 6, -5, 8, -4, 8, -3, 8);
                path.AddLine(-3, 8, 3, 8);
                path.AddBezier(3, 8, 4, 8, 5, 8, 5, 6);
                path.AddLine(5, 6, 6, -5);
                g.DrawPath(p, path);
            }
            g.DrawLine(p, -2, -1, -2, 4);
            g.DrawLine(p, 2, -1, 2, 4);
        }
        g.Restore(state);
    }
    public Tile()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        hover = true;
        Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hover = false;
        Invalidate();
    }
    public static void Box(Graphics g, Rectangle rect, Color fill, int r)
    {
        using (var p = new GraphicsPath()) using (var b = new SolidBrush(fill))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            p.AddArc(rect.Left, rect.Top, r, r, 180, 90);
            p.AddArc(rect.Right - r, rect.Top, r, r, 270, 90);
            p.AddArc(rect.Right - r, rect.Bottom - r, r, r, 0, 90);
            p.AddArc(rect.Left, rect.Bottom - r, r, r, 90, 90);
            p.CloseFigure();
            g.FillPath(b, p);
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if (trash)
        {
            bool hot = Enabled && (hover || (Focused && ShowFocusCues));
            if (hot)
                Box(g, ClientRectangle, Color.FromArgb(88, 49, 72), 20);
            DrawBin(g, ClientRectangle,
                    hot       ? Color.FromArgb(255, 174, 194)
                    : Enabled ? Color.FromArgb(181, 173, 203)
                              : Color.FromArgb(92, 86, 111));
            return;
        }
        Color f = Chosen ? Color.FromArgb(36, 65, 67) : Fill;
        if (hover && Enabled)
            f = ControlPaint.Light(f, .14f);
        Box(g, ClientRectangle, Enabled ? f : Color.FromArgb(48, 44, 65), 21);
        var bounds = ClientRectangle;
        if (Arrow || Switch)
            bounds.Inflate(-10, 0);
        if (Arrow)
        {
            int x = Width - 18, y = Height / 2;
            using (var p = new Pen(App.lilac, 1.7f))
                g.DrawLines(p, new[] { new Point(x - 4, y - 2), new Point(x, y + 2), new Point(x + 4, y - 2) });
        }
        if (Switch)
        {
            int x = Width - 43, y = Height / 2 - 9;
            Box(g, new Rectangle(x, y, 32, 18), Chosen ? App.mint : Color.FromArgb(112, 105, 134), 18);
            using (var b = new SolidBrush(Chosen ? App.bg : Color.White))
                g.FillEllipse(b, x + (Chosen ? 16 : 3), y + 3, 12, 12);
        }
        TextRenderer.DrawText(g, Text, Font, bounds,
                              Enabled ? (Chosen ? App.mint : Ink) : Color.FromArgb(160, 152, 184),
                              TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix |
                                  ((Arrow || Switch) ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
    }
}
class Picker : Tile
{
    public int SelectedIndex;
    public Picker(string[] items, int chosen, Action changed)
    {
        Arrow = true;
        SelectedIndex = Math.Max(0, Math.Min(chosen, items.Length - 1));
        Text = items[SelectedIndex];
        var menu = new ContextMenuStrip() { ShowImageMargin = false, Font = new Font("Segoe UI", 10) };
        for (int i = 0; i < items.Length; i++)
        {
            int k = i;
            menu.Items.Add(items[k], null,
                           (s, e) =>
                           {
                               SelectedIndex = k;
                               Text = items[k];
                               changed();
                           });
        }
        Click += (s, e) =>
        {
            menu.MinimumSize = new Size(Width, 0);
            menu.Show(this, 0, Height);
        };
        Disposed += (s, e) => menu.Dispose();
    }
}
class Toast : Form
{
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    protected override CreateParams CreateParams
    {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000080 | 0x20;
            return p;
        }
    }
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint flags);
    public Toast(string title, string detail)
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(33, 30, 48);
        ClientSize = new Size(345, 83);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Right - Width - 22, area.Bottom - Height - 22);
        Controls.Add(new Panel { BackColor = App.mint, Dock = DockStyle.Left, Width = 5 });
        Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 12, FontStyle.Bold), ForeColor = App.mint,
                                 Bounds = new Rectangle(21, 12, 312, 29) });
        Controls.Add(new Label { Text = detail, Font = new Font("Segoe UI", 10), ForeColor = Color.White,
                                 AutoEllipsis = true, Bounds = new Rectangle(21, 43, 312, 30) });
        var t = new System.Windows.Forms.Timer { Interval = 3200 };
        t.Tick += (s, e) =>
        {
            t.Dispose();
            Close();
        };
        Shown += (s, e) =>
        {
            SetWindowDisplayAffinity(Handle, 17);
            t.Start();
        };
    }
}
class Film : ListBox
{
    public static Color RowColor(bool active)
    {
        return active ? Color.FromArgb(68, 55, 99) : Color.FromArgb(45, 41, 64);
    }
    public Bitmap[] frames = new Bitmap[4];
    public Film()
    {
        DoubleBuffered = true;
        DrawMode = DrawMode.OwnerDrawFixed;
        IntegralHeight = false;
        BorderStyle = BorderStyle.None;
        ItemHeight = 84;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count || e.Index >= 4)
            return;
        var f = (FileInfo)Items[e.Index];
        var g = e.Graphics;
        var rect = e.Bounds;
        using (var brush = new SolidBrush(BackColor)) g.FillRectangle(brush, rect);
        rect.Inflate(0, -3);
        bool active = (e.State & DrawItemState.Selected) != 0;
        Tile.Box(g, rect, RowColor(active), 16);
        int h = rect.Height - 16, w = h * 16 / 9, x = w + 23;
        var r = new Rectangle(8, rect.Y + 8, w, h);
        if (frames[e.Index] != null)
            g.DrawImage(frames[e.Index], r);
        else
            g.FillRectangle(Brushes.Black, r);
        var title = System.Text.RegularExpressions.Regex.IsMatch(f.Name, @"^(Klip|Clip)-\d{8}-\d{6}-\d{3}\.mp4$")
                        ? f.LastWriteTime.ToString("dd MMM yyyy   •   HH:mm:ss")
                        : Path.GetFileNameWithoutExtension(f.Name);
        TextRenderer.DrawText(g, title, Font, new Rectangle(x, rect.Y + 12, rect.Width - x - 56, h / 2),
                              active ? App.mint : Color.White,
                              TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, "MP4     " + (f.Length / 1000000.0).ToString("0.00") + " MB", Font,
                              new Rectangle(x, rect.Y + 12 + h / 2, rect.Width - x - 56, h / 2), App.sub,
                              TextFormatFlags.VerticalCenter);
    }
    public void ClearImages()
    {
        for (int i = 0; i < 4; i++)
        {
            if (frames[i] != null)
                frames[i].Dispose();
            frames[i] = null;
        }
    }
}
partial class App
{
    static Color card = Color.FromArgb(33, 30, 48), field = Color.FromArgb(53, 49, 73);
    Film list;
    readonly Tile[] remove = new Tile[4];
    Tile play, share, locate, prev, next;
    Label count, pageText;
    Welcome empty;
    TextBox pathBox;
    int page;
    volatile int generation;
    FileInfo[] clips = new FileInfo[0];
    FileInfo Current
    {
        get {
            return list.SelectedItem as FileInfo;
        }
    }
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr h, int cmd);
    bool importing;
    async void Import()
    {
        if (importing)
            return;
        using (var d = new OpenFileDialog { Title = "Galeriye MP4 ekle", Filter = "MP4 video|*.mp4" })
        {
            if (d.ShowDialog() != DialogResult.OK)
                return;
            string src = d.FileName, dir = cfg.Folder;
            if (!string.Equals(Path.GetExtension(src), ".mp4", StringComparison.OrdinalIgnoreCase))
                return;
            importing = true;
            try
            {
                string dest = Path.Combine(dir, Path.GetFileName(src));
                if (!string.Equals(src, dest, StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(dest))
                    {
                        Tell("Bu adla bir klip zaten var. Mevcut dosya korundu.");
                        return;
                    }
                    Tell("Klip kopyalanıyor…");
                    await System.Threading.Tasks.Task.Run(() =>
                                                          {
                                                              Directory.CreateDirectory(dir);
                                                              string temp = Path.Combine(dir, Guid.NewGuid() + ".part");
                                                              try
                                                              {
                                                                  File.Copy(src, temp);
                                                                  File.Move(temp, dest);
                                                              }
                                                              finally
                                                              {
                                                                  if (File.Exists(temp))
                                                                      File.Delete(temp);
                                                              }
                                                          });
                }
                if (IsDisposed)
                    return;
                RefreshClips();
                int idx =
                    Array.FindIndex(clips, f => string.Equals(f.FullName, dest, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0)
                {
                    if (page != idx / 4)
                    {
                        page = idx / 4;
                        DrawPage();
                    }
                    list.SelectedIndex = idx % 4;
                }
                Tell("Galeriye eklendi   •   " + Path.GetFileName(dest));
            }
            catch (Exception e)
            {
                if (!IsDisposed)
                    Tell(e.Message);
            }
            finally
            {
                importing = false;
            }
        }
    }
    void Share()
    {
        SendClip(Current);
    }
    void SendClip(FileInfo f)
    {
        if (f == null)
            return;
        try
        {
            if (!File.Exists(f.FullName))
            {
                RefreshClips();
                return;
            }
            if (f.Length >= 20000000 && MessageBox.Show("Bu klip 20 MB veya daha büyük. Yine de panoya kopyalansın mı?",
                                                        "Discord", MessageBoxButtons.YesNo) != DialogResult.Yes)
                return;
            Clipboard.SetFileDropList(new StringCollection { f.FullName });
            Tell("Dosya kopyalandı. Discord’da sohbeti seçip Ctrl+V ile ekle.");
            foreach (var p in Process.GetProcessesByName("Discord"))
                using (p)
                {
                    var h = p.MainWindowHandle;
                    if (h == IntPtr.Zero)
                        continue;
                    ShowWindowAsync(h, 9);
                    if (SetForegroundWindow(h))
                        return;
                }
            if (Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("discord") != null)
                Process.Start("discord://-/channels/@me");
        }
        catch (Exception e)
        {
            Tell(e.Message);
        }
    }
    void Open(string path, bool select)
    {
        try
        {
            if (select)
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
            else
                Process.Start(path);
        }
        catch (Exception e)
        {
            Tell(e.Message);
        }
    }
    internal static void RecycleClip(FileInfo target, string directory)
    {
        string folder = Path.GetFullPath(directory).TrimEnd(Path.DirectorySeparatorChar);
        if (!string.Equals(target.DirectoryName.TrimEnd(Path.DirectorySeparatorChar), folder,
                           StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(target.Extension, ".mp4", StringComparison.OrdinalIgnoreCase))
            throw new IOException("Seçilen dosya kayıt klasörüne ait değil.");
        if (target.FullName.StartsWith(@"\\") ||
            new DriveInfo(Path.GetPathRoot(target.FullName)).DriveType != DriveType.Fixed)
            throw new IOException("Bu konumda Geri Dönüşüm Kutusu kullanılamıyor. Dosyayı göster seçeneğini kullan.");
        var current = new FileInfo(target.FullName);
        if (!current.Exists || current.Length != target.Length || current.LastWriteTimeUtc != target.LastWriteTimeUtc ||
            (current.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Dosya değişti veya taşındı. Galeriyi yenile.");
        FileSystem.DeleteFile(current.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin,
                              UICancelOption.ThrowException);
    }
    bool ConfirmRemoval(FileInfo file)
    {
        using (var win = new Form { Text = "ClipCatcher", Icon = Icon, FormBorderStyle = FormBorderStyle.FixedDialog,
                                    MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                                    StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(456, 218),
                                    BackColor = bg, ForeColor = Color.White, Font = Font }) using (var tips =
                                                                                                       new ToolTip())
        {
            var title =
                new Label { Text = "Klip silinsin mi?", Font = new Font("Segoe UI Semibold", 21, GraphicsUnit.Pixel),
                            Bounds = new Rectangle(23, 18, 402, 34) };
            var name = new Label { Text = file.Name, UseMnemonic = false, AutoEllipsis = true, ForeColor = lilac,
                                   Bounds = new Rectangle(24, 63, 405, 25) };
            var path = new Label { Text = file.LastWriteTime.ToString("dd MMM yyyy   HH:mm") + "    •    " +
                                          (file.Length / 1000000d).ToString("0.00") + " MB",
                                   UseMnemonic = false, AutoEllipsis = true, ForeColor = sub,
                                   Bounds = new Rectangle(24, 89, 405, 24) };
            var text = new Label { Text = "Klip Geri Dönüşüm Kutusu’na taşınacak.", ForeColor = sub,
                                   Bounds = new Rectangle(24, 120, 409, 26) };
            var cancel = new Tile { Text = "Vazgeç", Fill = field, Ink = Color.White,
                                    Bounds = new Rectangle(175, 161, 112, 38), DialogResult = DialogResult.Cancel };
            var confirm = new Tile { Text = "Klibi sil", Fill = Color.FromArgb(255, 173, 193), Ink = bg,
                                     Bounds = new Rectangle(297, 161, 135, 38), DialogResult = DialogResult.OK };
            tips.SetToolTip(name, file.Name);
            tips.SetToolTip(path, file.FullName);
            win.Controls.AddRange(new Control[] { title, name, path, text, cancel, confirm });
            win.CancelButton = cancel;
            win.ActiveControl = cancel;
            return win.ShowDialog(DialogParent) == DialogResult.OK;
        }
    }
    void RemoveClip(FileInfo target)
    {
        if (target == null)
            return;
        string directory = cfg.Folder;
        int keep = page;
        if (!ConfirmRemoval(target))
            return;
        try
        {
            RecycleClip(target, directory);
            if (favorites.Remove(target.FullName))
                StoreStars();
            LoadClips(keep);
            Tell("Geri Dönüşüm Kutusu’na taşındı  •  " + target.Name);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            Tell(e.Message);
        }
    }
    void RefreshClips()
    {
        LoadClips(0);
    }
    void LoadClips(int requestedPage)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(cfg.Folder))
                cfg.Folder = new Options().Folder;
            pathBox.Text = cfg.Folder;
            pathBox.SelectionStart = 0;
            var dir = Directory.CreateDirectory(cfg.Folder);
            clips = dir.GetFiles("*.mp4")
                        .Where(f => f.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(f => f.LastWriteTimeUtc)
                        .ToArray();
        }
        catch (Exception e)
        {
            clips = new FileInfo[0];
            Tell(e.Message);
        }
        page = Math.Max(0, Math.Min(requestedPage, (clips.Length - 1) / 4));
        DrawPage();
        LibrarySync();
    }
    void DrawPage()
    {
        int gen = ++generation;
        list.BeginUpdate();
        list.Items.Clear();
        list.ClearImages();
        var files = clips.Skip(page * 4).Take(4).ToArray();
        foreach (var f in files)
            list.Items.Add(f);
        if (files.Length > 0)
            list.SelectedIndex = 0;
        list.EndUpdate();
        for (int i = 0; i < remove.Length; i++)
        {
            var button = remove[i];
            button.Visible = i < files.Length;
            button.Tag = i < files.Length ? files[i] : null;
            button.AccessibleName = i < files.Length ? "Sil • " + files[i].Name : "Sil";
        }
        list.Invalidate();
        count.Text = clips.Length + " video";
        prev.Enabled = page > 0;
        next.Enabled = (page + 1) * 4 < clips.Length;
        pageText.Text = (page + 1) + " / " + Math.Max(1, (clips.Length + 3) / 4);
        list.Visible = files.Length > 0;
        empty.Visible = files.Length == 0;
        rename.Enabled = files.Length > 0;
        play.Enabled = share.Enabled = locate.Enabled = !empty.Visible && files.Length > 0;
        if (!Visible || files.Length == 0)
            return;
        ThreadPool.QueueUserWorkItem(delegate {
            for (int i = 0; i < files.Length && gen == generation; i++)
            {
                int idx = i;
                try
                {
                    var si = Replay.Info("-threads 1 -protocol_whitelist file,pipe -i \"" + files[i].FullName +
                                         "\" -frames:v 1 -vf scale=224:126 -f image2pipe -c:v mjpeg pipe:1");
                    si.RedirectStandardOutput = true;
                    using (var p = Process.Start(si)) using (var ms = new MemoryStream())
                    {
                        p.BeginErrorReadLine();
                        p.StandardOutput.BaseStream.CopyTo(ms);
                        p.WaitForExit();
                        if (ms.Length == 0 || gen != generation)
                            continue;
                        ms.Position = 0;
                        using (var raw = Image.FromStream(ms))
                        {
                            var bmp = new Bitmap(raw);
                            BeginInvoke(new Action(() =>
                                                   {
                                                       if (gen == generation)
                                                       {
                                                           list.frames[idx] = bmp;
                                                           list.Invalidate();
                                                       }
                                                       else
                                                           bmp.Dispose();
                                                   }));
                        }
                    }
                }
                catch
                {
                }
            }
        });
    }
    void Gallery()
    {
        Txt("Kliplerim", 447, 103, 113, 21, Color.White);
        count = Txt("", 562, 110, 108, 14, sub);
        Btn("İçe aktar", 679, 101, 89, 34, Import);
        var expand = Btn("Tüm klipler", 776, 101, 100, 34, ShowLibrary);
        expand.Ink = lilac;
        try
        {
            if (File.Exists(StarFile))
                favorites = new System.Collections.Generic.HashSet<string>(File.ReadAllLines(StarFile),
                                                                           StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
        }
        list = Add(new Film(), "", 450, 149, 426, 336);
        list.BackColor = card;
        for (int i = 0; i < remove.Length; i++)
        {
            int row = i;
            var b = Btn("", 829, 173 + 84 * i, 36, 36, () => RemoveClip(remove[row].Tag as FileInfo));
            b.TrashAction("Klibi sil");
            b.BackColor = Film.RowColor(false);
            b.BringToFront();
            b.Visible = false;
            remove[i] = b;
        }
        list.SelectedIndexChanged += (s, e) =>
        {
            for (int i = 0; i < remove.Length; i++)
                remove[i].BackColor = Film.RowColor(i == list.SelectedIndex);
            list.Invalidate();
        };
        list.KeyDown += (s, e) =>
        {
            if (e.KeyData == Keys.F2)
            {
                e.SuppressKeyPress = true;
                RenameClip(Current);
            }
            if (e.KeyData == Keys.Delete && Current != null)
            {
                e.SuppressKeyPress = true;
                RemoveClip(Current);
            }
        };
        empty = Add(new Welcome() { Shortcut = KeyName }, "", 450, 149, 426, 336);
        empty.BringToFront();
        list.DoubleClick += (s, e) =>
        {
            if (Current != null && list.IndexFromPoint(list.PointToClient(Cursor.Position)) >= 0)
                Open(Current.FullName, false);
        };
        Point anchor = Point.Empty;
        list.MouseDown += (s, e) => anchor = list.IndexFromPoint(e.Location) >= 0 ? e.Location : Point.Empty;
        list.MouseMove += (s, e) =>
        {
            if (e.Button != MouseButtons.Left || anchor.IsEmpty || Current == null ||
                Math.Abs(e.X - anchor.X) + Math.Abs(e.Y - anchor.Y) < 10)
                return;
            anchor = Point.Empty;
            list.DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { Current.FullName }), DragDropEffects.Copy);
        };
        prev = Btn("‹", 751, 494, 36, 30,
                   () =>
                   {
                       page--;
                       DrawPage();
                   });
        next = Btn("›", 840, 494, 36, 30,
                   () =>
                   {
                       page++;
                       DrawPage();
                   });
        pageText = Txt("", 787, 499, 53, 13, sub);
        pageText.TextAlign = ContentAlignment.TopCenter;
        rename = Btn("Adı değiştir", 450, 494, 124, 30, () => RenameClip(Current));
        Btn("Yenile", 582, 494, 88, 30, RefreshClips);
        play = Btn("Oynat", 450, 539, 87, 42,
                   () =>
                   {
                       if (Current != null)
                           Open(Current.FullName, false);
                   });
        locate = Btn("Dosyayı göster", 545, 539, 137, 42,
                     () =>
                     {
                         if (Current != null)
                             Open(Current.FullName, true);
                     });
        share = Btn("Discord’a aktar", 690, 539, 186, 42, Share);
        share.Fill = Color.FromArgb(96, 89, 211);
    }
    void Saved(string file, string error)
    {
        if (error != null)
        {
            Tell(error);
            if (Visible)
                new Toast("Klip kaydedilemedi", error).Show();
            return;
        }
        note.Text = "Kaydedildi   •   " + Path.GetFileName(file);
        new Toast("✓   Klip kaydedildi", Path.GetFileName(file)).Show();
        if (Visible)
            RefreshClips();
    }
}
