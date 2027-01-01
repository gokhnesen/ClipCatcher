using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Globalization;

// The number of controls and bitmaps stays bounded even in a large library.
sealed class ClipGrid : Control
{
    readonly VScrollBar scroll = new GalleryScroll { Dock = DockStyle.Right };
    readonly Dictionary<string, Bitmap> memory = new Dictionary<string, Bitmap>();
    readonly List<string> lru = new List<string>();
    readonly Font title = new Font("Segoe UI Semibold", 17, GraphicsUnit.Pixel);
    readonly Font small = new Font("Segoe UI", 14, GraphicsUnit.Pixel);
    readonly Font star = new Font("Segoe UI Symbol", 21, GraphicsUnit.Pixel);
    int columns = 1, cell = 340, row = 250, imageHeight = 160, selected = -1;
    bool loading;
    FileInfo[] files = new FileInfo[0];
    public Action Changed, Play, ToggleStar;
    public string EmptyMessage = "Henüz klip yok";
    public Func<FileInfo, bool> Favorite;
    public FileInfo Current
    {
        get {
            return selected >= 0 && selected < files.Length ? files[selected] : null;
        }
    }
    public ClipGrid()
    {
        DoubleBuffered = true;
        TabStop = true;
        BackColor = Theme.Recess;
        AccessibleName = "Klip kütüphanesi";
        SetStyle(ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        Controls.Add(scroll);
        scroll.ValueChanged += (s, e) => Invalidate();
    }
    int End
    {
        get {
            return Math.Max(0, scroll.Maximum - scroll.LargeChange + 1);
        }
    }
    void MoveScroll(int v)
    {
        scroll.Value = Math.Max(0, Math.Min(End, v));
    }
    void Fit()
    {
        int width = Math.Max(1, ClientSize.Width - scroll.Width - 14);
        columns = Math.Max(1, width / 300);
        cell = width / columns;
        imageHeight = Math.Max(32, Math.Min((cell - 16) * 9 / 16, Math.Max(94, Height - 90)));
        row = imageHeight + 90;
        scroll.LargeChange = Math.Max(1, Height);
        scroll.SmallChange = row / 3;
        scroll.Maximum = Math.Max(0, ((files.Length + columns - 1) / columns) * row - 1);
        scroll.Visible = End > 0;
        MoveScroll(scroll.Value);
    }
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (scroll != null)
            Fit();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        MoveScroll(scroll.Value - e.Delta * row / 240);
    }
    public void SetItems(FileInfo[] source, string prefer)
    {
        files = source;
        Fit();
        int found = Array.FindIndex(files, f => string.Equals(f.FullName, prefer, StringComparison.OrdinalIgnoreCase));
        selected = found >= 0 ? found : files.Length > 0 ? 0 : -1;
        if (found < 0)
            MoveScroll(0);
        SelectItem(selected, true);
    }
    void SelectItem(int i, bool reveal)
    {
        if (i >= 0 && i < files.Length)
        {
            selected = i;
            int y = selected / columns * row;
            if (reveal && y < scroll.Value)
                MoveScroll(y);
            if (reveal && y + row > scroll.Value + Height)
                MoveScroll(y + row - Height);
        }
        if (Changed != null)
            Changed();
        Invalidate();
    }
    protected override bool IsInputKey(Keys k)
    {
        return k == Keys.Up || k == Keys.Down || k == Keys.Right || k == Keys.Left || base.IsInputKey(k);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        int n = selected;
        switch (e.KeyCode)
        {
        case Keys.Right:
            n++;
            break;
        case Keys.Left:
            n--;
            break;
        case Keys.Up:
            n -= columns;
            break;
        case Keys.Down:
            n += columns;
            break;
        case Keys.Home:
            n = 0;
            break;
        case Keys.End:
            n = files.Length - 1;
            break;
        case Keys.Space:
            if (Current != null) ToggleStar();
            e.SuppressKeyPress = true;
            return;
        case Keys.Enter:
            if (Current != null)
                Play();
            return;
        default:
            base.OnKeyDown(e);
            return;
        }
        SelectItem(n, true);
        e.Handled = true;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (e.Button != MouseButtons.Left)
            return;
        int col = e.X / cell, i = (e.Y + scroll.Value) / row * columns + col;
        if (col >= columns || i >= files.Length || e.X % cell >= cell - 12 || (e.Y + scroll.Value) % row >= row - 12)
            return;
        SelectItem(i, false);
        if (e.X % cell > cell - 64 && (e.Y + scroll.Value) % row < 55)
        {
            if (e.Clicks == 1)
                ToggleStar();
        }
        else if (e.Clicks == 2)
            Play();
    }
    static string CacheKey(FileInfo f)
    {
        return f.FullName + "|" + f.LastWriteTimeUtc.Ticks + "|" + f.Length;
    }
    static Bitmap Decode(string path)
    {
        try
        {
            var args = Replay.Info(
                "-threads 1 -filter_threads 1 -protocol_whitelist file,pipe -i \"" + path +
                "\" -frames:v 1 -vf scale=480:270:force_original_aspect_ratio=decrease,pad=480:270:(ow-iw)/2:(oh-ih)/2 -threads 1 -f image2pipe -c:v mjpeg pipe:1");
            args.RedirectStandardOutput = true;
            using (var p = Process.Start(args)) using (var ms = new MemoryStream())
            {
                p.BeginErrorReadLine();
                var read = p.StandardOutput.BaseStream.CopyToAsync(ms);
                if (!p.WaitForExit(6500))
                {
                    p.Kill();
                    return null;
                }
                read.Wait();
                if (ms.Length == 0)
                    return null;
                ms.Position = 0;
                using (var img = Image.FromStream(ms)) return new Bitmap(img);
            }
        }
        catch
        {
            return null;
        }
    }
    async void Request(FileInfo f, string key)
    {
        loading = true;
        var bitmap = await Task.Run(() => Decode(f.FullName));
        if (IsDisposed || Disposing)
        {
            if (bitmap != null)
                bitmap.Dispose();
            return;
        }
        if (lru.Count >= Math.Max(24, (Height / row + 3) * columns))
        {
            var old = lru[0];
            lru.RemoveAt(0);
            if (memory[old] != null)
                memory[old].Dispose();
            memory.Remove(old);
        }
        memory[key] = bitmap;
        lru.Add(key);
        loading = false;
        Invalidate();
    }
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        if (files.Length == 0)
        {
            Brand.Camera(g, Width / 2f - 28, Height / 2f - 57, 56);
            TextRenderer.DrawText(g, EmptyMessage, title, new Rectangle(12, Height / 2 + 10, Width - 24, 44), App.sub,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            if (Focused && ShowFocusCues)
                using (var outline = new Pen(Theme.Accent))
                    g.DrawRectangle(outline, Rectangle.Inflate(ClientRectangle, -2, -2));
            return;
        }
        var flags = TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine;
        for (int i = scroll.Value / row * columns; i < files.Length; i++)
        {
            int x = i % columns * cell, y = i / columns * row - scroll.Value;
            if (y >= Height)
                break;
            var f = files[i];
            bool chosen = i == selected;
            int width = cell - 16, h = imageHeight;
            Tile.Box(g, new Rectangle(x, y, width, h + 76),
                     chosen ? Theme.Selected : Theme.Surface, 14);
            var rect = new Rectangle(x + 3, y + 3, width - 6, h - 3);
            using (var background = new SolidBrush(Theme.Recess))
                g.FillRectangle(background, rect);
            if (chosen)
                using (var indicator = new SolidBrush(Theme.Accent))
                    g.FillRectangle(indicator, x, y + h + 9, 3, 56);
            string key = CacheKey(f);
            Bitmap img;
            if (memory.TryGetValue(key, out img))
            {
                lru.Remove(key);
                lru.Add(key);
                if (img != null)
                {
                    int imageWidth = Math.Min(rect.Width, rect.Height * 16 / 9);
                    int shownHeight = Math.Min(rect.Height, imageWidth * 9 / 16);
                    g.DrawImage(img, rect.X + (rect.Width - imageWidth) / 2, rect.Y + (rect.Height - shownHeight) / 2,
                                imageWidth, shownHeight);
                }
                else
                    Brand.Camera(g, x + width / 2 - 28, y + h / 2 - 28, 56);
            }
            else
            {
                Brand.Camera(g, x + width / 2 - 28, y + h / 2 - 28, 56);
                if (!loading && FindForm() != null && FindForm().WindowState != FormWindowState.Minimized)
                    Request(f, key);
            }
            string name = Path.GetFileNameWithoutExtension(f.Name);
            TextRenderer.DrawText(g, name, title, new Rectangle(x + 12, y + h + 6, width - 24, 29),
                                  chosen ? App.lilac : Color.White, flags);
            TextRenderer.DrawText(g,
                                  f.LastWriteTime.ToString("dd MMM yyyy   HH:mm") + "     •     " +
                                      (f.Length / 1000000d).ToString("0.0") + " MB",
                                  small, new Rectangle(x + 12, y + h + 35, width - 24, 26), App.sub, flags);
            var button = new Rectangle(x + width - 46, y + 12, 34, 34);
            Tile.Box(g, button, App.bg, 26);
            if (chosen && Focused && ShowFocusCues)
                using (var outline = new Pen(Theme.Accent, 2))
                    g.DrawRectangle(outline, x + 1, y + 1, width - 2, h + 73);
            bool fav = Favorite(f);
            TextRenderer.DrawText(g, fav ? "★" : "☆", star, button, fav ? Color.Gold : Color.White,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var image in memory.Values)
                if (image != null)
                    image.Dispose();
            memory.Clear();
            title.Dispose();
            small.Dispose();
            star.Dispose();
        }
        base.Dispose(disposing);
    }
}

partial class App
{
    Form library;
    ClipGrid grid;
    TextBox search;
    Picker sort;
    Tile favOnly, rename, clearFilters;
    Label totalLabel, detail;
    Tile[] actions;
    HashSet<string> favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    static string StarFile
    {
        get {
            return Path.Combine(Path.GetDirectoryName(settings), "favorites.txt");
        }
    }
    void StoreStars()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(settings));
            File.WriteAllLines(StarFile, favorites);
        }
        catch (Exception ex)
        {
            Tell(ex.Message);
        }
    }
    void Star()
    {
        var f = grid.Current;
        if (f == null)
            return;
        if (!favorites.Add(f.FullName))
            favorites.Remove(f.FullName);
        StoreStars();
        if (favOnly.Chosen)
            Filter(null);
        else
            grid.Invalidate();
    }
    void Filter(string focus)
    {
        if (library == null || library.IsDisposed || grid == null || grid.IsDisposed)
            return;
        string q = search.Text.Trim();
        var culture = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
        var items =
            clips.Where(f => (!favOnly.Chosen || favorites.Contains(f.FullName)) &&
                             (q.Length == 0 ||
                              culture.IndexOf(f.Name + " " +
                                                  f.LastWriteTime.ToString("dd.MM.yyyy dd MMMM yyyy",
                                                                           CultureInfo.GetCultureInfo("tr-TR")),
                                              q, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0 ||
                              f.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
        if (sort.SelectedIndex == 1)
            items = items.OrderBy(f => f.LastWriteTimeUtc);
        if (sort.SelectedIndex == 2)
            items = items.OrderBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase);
        var result = items.ToArray();
        totalLabel.Text = result.Length + " / " + clips.Length + " klip";
        grid.EmptyMessage = clips.Length == 0 ? "Henüz klip yok" :
                            q.Length > 0 ? "Aramana uygun klip bulunamadı" : "Henüz favori klip yok";
        clearFilters.Visible = result.Length == 0 && clips.Length > 0;
        grid.SetItems(result, focus);
    }
    void LibrarySync()
    {
        if (library == null || library.IsDisposed || grid == null || grid.IsDisposed)
            return;
        Filter(grid.Current == null ? null : grid.Current.FullName);
    }
    void ShowLibrary()
    {
        if (library != null && !library.IsDisposed)
        {
            library.Activate();
            return;
        }
        try
        {
            if (File.Exists(StarFile))
                favorites = new HashSet<string>(File.ReadAllLines(StarFile), StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
        }
        var win = new DarkForm { Text = "ClipCatcher  •  Tüm klipler",
                                 Icon = Icon,
                                 BackColor = bg,
                                 ForeColor = Color.White,
                                 Font = Font,
                                 StartPosition = FormStartPosition.CenterScreen,
                                 MinimumSize = new Size(710, 460),
                                 ClientSize = new Size(1160, 740),
                                 KeyPreview = true };
        library = win;
        Action<Control, int, int, int, int> put = (c, x, y, w, h) =>
        {
            c.SetBounds(x, y, w, h);
            win.Controls.Add(c);
        };
        Func<string, int, int, int, Action, Tile> btn = (text, x, y, w, fn) =>
        {
            var b = new Tile { Text = text, BackColor = bg, Fill = field, Ink = Color.White };
            b.Click += (s, e) => fn();
            put(b, x, y, w, 38);
            return b;
        };
        var header = new Label { Text = "Kliplerim", Font = new Font("Segoe UI Semibold", 28, GraphicsUnit.Pixel) };
        put(header, 78, 19, 140, 42);
        win.Paint += (s, e) =>
        {
            Brand.Camera(e.Graphics, 24, 14, 40);
            using (var rule = new Pen(Theme.Border))
                e.Graphics.DrawLine(rule, 24, 122, win.ClientSize.Width - 24, 122);
        };
        win.Resize += (s, e) => win.Invalidate();
        totalLabel = new Label { ForeColor = lilac };
        put(totalLabel, 230, 28, 175, 28);
        var searchBox = new Panel { BackColor = field };
        put(searchBox, 24, 75, 328, 38);
        search = new TextBox { BackColor = field, ForeColor = Color.White, BorderStyle = BorderStyle.None,
                               AccessibleName = "Klip adı veya tarih ara" };
        searchBox.Controls.Add(search);
        search.SetBounds(11, 8, 306, 26);
        put(new Label { Text = "Klip adı veya tarih", ForeColor = sub }, 24, 55, 205, 19);
        searchBox.Paint += (s, e) =>
        {
            using (var pen = new Pen(search.Focused ? lilac : Theme.Border))
                e.Graphics.DrawRectangle(pen, 0, 0, searchBox.Width - 1, searchBox.Height - 1);
        };
        search.GotFocus += (s, e) => searchBox.Invalidate();
        search.LostFocus += (s, e) => searchBox.Invalidate();
        favOnly = btn("★   Favoriler", 364, 75, 140,
                      () =>
                      {
                          favOnly.Chosen = !favOnly.Chosen;
                          favOnly.Invalidate();
                          Filter(null);
                      });
        favOnly.Ink = Color.FromArgb(255, 213, 135);
        sort = new Picker(new[] { "En yeni önce", "En eski önce", "Ada göre" }, 0,
                          () => Filter(null)) { BackColor = bg, Fill = field, Ink = Color.White };
        put(sort, 516, 75, 170, 38);
        var import = btn("İçe aktar", 698, 75, 100, Import);
        var refresh = btn("Yenile", 810, 75, 92, RefreshClips);
        win.Resize += (s, e) =>
        {
            int inputWidth = Math.Min(328, win.ClientSize.Width - 610);
            searchBox.Width = inputWidth;
            search.Width = inputWidth - 22;
            favOnly.Left = searchBox.Right + 12;
            sort.Left = favOnly.Right + 12;
            import.Left = sort.Right + 8;
            refresh.Left = import.Right + 8;
        };
        var back = btn("Kapat", 1032, 19, 96, win.Close);
        back.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        clearFilters = btn("Filtreleri temizle", 416, 19, 151, () =>
        {
            favOnly.Chosen = false;
            favOnly.Invalidate();
            search.Clear();
            Filter(null);
            search.Focus();
        });
        grid = new ClipGrid();
        put(grid, 24, 136, 1120, 516);
        grid.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top | AnchorStyles.Bottom;
        grid.Favorite = f => favorites.Contains(f.FullName);
        grid.ToggleStar = Star;
        grid.Play = () =>
        {
            if (grid.Current != null)
                Open(grid.Current.FullName, false);
        };
        actions = new[] { btn("▶  Oynat", 24, 674, 115, grid.Play),
                          btn("Adı değiştir", 149, 674, 136, () => RenameClip(grid.Current)),
                          btn("Dosyayı göster", 295, 674, 145,
                              () =>
                              {
                                  if (grid.Current != null)
                                      Open(grid.Current.FullName, true);
                              }),
                          btn("Discord’a aktar", 450, 674, 154, () => SendClip(grid.Current)),
                          btn("", 1086, 674, 38, () => RemoveClip(grid.Current)) };
        actions[0].Fill = lilac;
        actions[0].Ink = bg;
        actions[4].TrashAction("Seçili klibi sil  •  Delete");
        foreach (var btnItem in actions)
            btnItem.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
        actions[4].Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        detail = new Label { AutoEllipsis = true, ForeColor = sub, UseMnemonic = false };
        put(detail, 630, 684, 438, 30);
        detail.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        grid.Changed = () =>
        {
            foreach (var b in actions)
                b.Enabled = grid.Current != null;
            detail.Text = grid.Current == null ? "" : grid.Current.Name;
        };
        search.TextChanged += (s, e) => Filter(null);
        win.KeyDown += (s, e) =>
        {
            if (e.KeyData == Keys.Escape)
                win.Close();
            else if (e.KeyData == (Keys.Control | Keys.F))
            {
                search.Focus();
                search.SelectAll();
            }
            else if (e.KeyData == Keys.F2)
                RenameClip(grid.Current);
            else if (e.KeyData == Keys.Delete && !search.Focused)
                RemoveClip(grid.Current);
            else if (e.KeyData == Keys.Enter && search.Focused)
            {
                grid.Focus();
                grid.Play();
            }
            else
                return;
            e.SuppressKeyPress = true;
        };
        win.FormClosed += (s, e) =>
        {
            library = null;
            grid = null;
        };
        back.TabIndex = actions[4].TabIndex + 1;
        sort.AccessibleName = "Klip sıralaması";
        win.Load += (s, e) => win.FitWorkingArea();
        win.Shown += (s, e) =>
        {
            RefreshClips();
            grid.Focus();
        };
        win.Show(this);
    }
    internal static string RenameFile(FileInfo file, string input, string directory)
    {
        string name = input.Trim();
        if (name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
            name = name.Substring(0, name.Length - 4).Trim();
        if (name.Length == 0 || name.EndsWith(".") || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])\s*(\.|$)",
                          RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new IOException("Geçerli bir dosya adı yaz.");
        var current = new FileInfo(file.FullName);
        if (!string.Equals(Path.GetFullPath(directory).TrimEnd('\\'), file.DirectoryName.TrimEnd('\\'),
                           StringComparison.OrdinalIgnoreCase) ||
            !current.Exists || current.LastWriteTimeUtc != file.LastWriteTimeUtc || current.Length != file.Length ||
            !file.Extension.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ||
            (current.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Dosya değişti. Galeriyi yenile.");
        string dest = Path.Combine(file.DirectoryName, name + file.Extension);
        if (dest == file.FullName)
            return dest;
        if (!string.Equals(dest, file.FullName, StringComparison.OrdinalIgnoreCase) && File.Exists(dest))
            throw new IOException("Bu ad kullanılıyor. Başka bir ad seç.");
        File.Move(file.FullName, dest);
        return dest;
    }
    Form DialogParent
    {
        get {
            return library != null && library.Visible ? library : this;
        }
    }
    void RenameClip(FileInfo f)
    {
        if (f == null)
            return;
        using (var win = new DarkForm { Text = "Klibin adını değiştir", BackColor = bg, ForeColor = Color.White,
                                        ClientSize = new Size(464, 188), Font = Font,
                                        FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
                                        MinimizeBox = false, StartPosition = FormStartPosition.CenterParent })
        {
            var label = new Label { Text = "Yeni ad  •  .mp4 uzantısı korunur", ForeColor = sub,
                                    Bounds = new Rectangle(20, 17, 420, 24) };
            var input =
                new TextBox { Text = Path.GetFileNameWithoutExtension(f.Name), BorderStyle = BorderStyle.None,
                              Bounds = new Rectangle(11, 8, 394, 22), BackColor = field, ForeColor = Color.White };
            var error =
                new Label { ForeColor = Color.LightPink, Bounds = new Rectangle(20, 82, 420, 39), AutoEllipsis = true };
            var ok = new Tile { Text = "Kaydet", Fill = lilac, Ink = bg, Bounds = new Rectangle(307, 131, 134, 38) };
            var cancel = new Tile { Text = "Vazgeç", Fill = field, Ink = Color.White,
                                    Bounds = new Rectangle(184, 131, 112, 38), DialogResult = DialogResult.Cancel };
            var line = new Panel { Bounds = new Rectangle(22, 43, 418, 36), BackColor = field };
            line.Controls.Add(input);
            line.Paint += (s, e) =>
            {
                using (var p = new Pen(input.Focused ? lilac : field, 2))
                    e.Graphics.DrawLine(p, 0, line.Height - 1, line.Width, line.Height - 1);
            };
            input.GotFocus += (s, e) => line.Invalidate();
            input.LostFocus += (s, e) => line.Invalidate();
            win.Controls.AddRange(new Control[] { label, line, error, ok, cancel });
            win.AcceptButton = ok;
            win.CancelButton = cancel;
            win.Load += (s, e) => win.FitWorkingArea();
        win.Shown += (s, e) =>
            {
                input.Focus();
                input.SelectAll();
            };
            ok.Click += (s, e) =>
            {
                try
                {
                    string dest = RenameFile(f, input.Text, cfg.Folder);
                    if (favorites.Remove(f.FullName))
                    {
                        favorites.Add(dest);
                        StoreStars();
                    }
                    if (library != null)
                        search.Clear();
                    LoadClips(page);
                    int i = Array.FindIndex(clips, c => c.FullName == dest);
                    if (i >= 0)
                    {
                        if (i / 4 != page)
                        {
                            page = i / 4;
                            DrawPage();
                        }
                        list.SelectedIndex = i % 4;
                    }
                    Filter(dest);
                    Tell("Yeni ad  •  " + Path.GetFileName(dest));
                    win.Close();
                }
                catch (Exception ex)
                {
                    error.Text = ex.Message;
                    input.Focus();
                }
            };
            win.ShowDialog(DialogParent);
        }
    }
}
