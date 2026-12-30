using System;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using MediaElement = System.Windows.Controls.MediaElement;
using MediaState = System.Windows.Controls.MediaState;

partial class App
{
    void ShowDiscordExport(FileInfo file)
    {
        var window = new DarkForm
        {
            Text = "Discord için hazır klip", BackColor = bg, ForeColor = Color.White, Font = Font,
            StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(660, 520),
            MinimumSize = new Size(590, 480), KeyPreview = true
        };
        var media = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close };
        var preview = new ElementHost
        {
            Bounds = new Rectangle(22, 20, 616, 306), BackColor = Color.Black, Child = media,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        var play = new Tile
        {
            Text = "Oynat", Fill = field, Ink = Color.White, Bounds = new Rectangle(22, 339, 104, 34),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left, Enabled = false
        };
        var status = new Label
        {
            Bounds = new Rectangle(22, 461, 448, 42), ForeColor = sub, AutoEllipsis = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        var card = new Tile
        {
            Text = file.Name + "  ·  " + (file.Length / 1000000d).ToString("0.00") + " MB",
            Bounds = new Rectangle(22, 393, 616, 55), Fill = field, Ink = lilac,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AccessibleName = "Discord’a sürüklemek için hazır klip dosyası",
            Cursor = Cursors.SizeAll
        };
        var dragHint = new Label
        {
            Text = "Dosyayı aşağıdaki karttan sohbete sürükle.", ForeColor = sub,
            Bounds = new Rectangle(143, 346, 470, 24), Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        var copy = new Tile
        {
            Text = "Dosyayı kopyala", Fill = lilac, Ink = bg, Bounds = new Rectangle(478, 461, 160, 40),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        string sizeNote = file.Length >= 20000000 ? "  •  Dosya 20 MB sınırını aşıyor." : "";
        Action copyFile = () =>
        {
            try
            {
                if (!File.Exists(file.FullName)) throw new FileNotFoundException("Hazırlanan klip bulunamadı.");
                Clipboard.SetFileDropList(new StringCollection { file.FullName });
                status.Text = "Kopyalandı. Discord’da Ctrl+V’ye bas." + sizeNote;
            }
            catch (Exception error) { status.Text = error.Message; }
        };
        copy.Click += (sender, args) => copyFile();
        window.KeyDown += (sender, args) =>
        {
            if (args.KeyData != (Keys.Control | Keys.C)) return;
            args.SuppressKeyPress = true;
            copyFile();
        };
        Point dragStart = Point.Empty;
        bool dragging = false;
        card.MouseDown += (sender, args) => { dragging = args.Button == MouseButtons.Left; dragStart = args.Location; };
        card.MouseUp += (sender, args) => dragging = false;
        card.MouseMove += (sender, args) =>
        {
            if (!dragging || args.Button != MouseButtons.Left ||
                Math.Abs(args.X - dragStart.X) + Math.Abs(args.Y - dragStart.Y) < 8) return;
            dragging = false;
            if (!File.Exists(file.FullName)) { status.Text = "Hazırlanan klip bulunamadı."; return; }
            card.DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { file.FullName }), DragDropEffects.Copy);
        };

        bool playing = false;
        media.MediaOpened += (sender, args) => play.Enabled = true;
        media.MediaEnded += (sender, args) =>
        {
            media.Pause();
            media.Position = TimeSpan.Zero;
            playing = false;
            play.Text = "Oynat";
        };
        media.MediaFailed += (sender, args) => status.Text = "Önizleme açılamadı. MP4 dosyası paylaşılabilir.";
        play.Click += (sender, args) =>
        {
            if (playing) media.Pause();
            else media.Play();
            playing = !playing;
            play.Text = playing ? "Duraklat" : "Oynat";
        };
        window.Controls.AddRange(new Control[] { preview, play, dragHint, card, status, copy });
        window.Shown += (sender, args) =>
        {
            copyFile();
            media.Source = new Uri(file.FullName);
            media.Pause();
        };
        window.FormClosed += (sender, args) => media.Close();
        window.Show(DialogParent);
    }
}
