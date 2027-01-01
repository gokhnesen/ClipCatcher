using System;
using System.Collections.Specialized;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using Wpf = System.Windows;
using WpfControls = System.Windows.Controls;
using WpfInput = System.Windows.Input;
using WpfMedia = System.Windows.Media;
using MediaElement = System.Windows.Controls.MediaElement;
using MediaState = System.Windows.Controls.MediaState;

partial class App
{
    void ShowDiscordExport(FileInfo file)
    {
        var window = new DarkForm
        {
            Text = "Discord için hazır klip", Icon = Icon, BackColor = bg, ForeColor = Color.White, Font = Font,
            StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(660, 520),
            MinimumSize = new Size(590, 480), KeyPreview = true
        };
        var media = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close,
                                       ScrubbingEnabled = true };
        var surface = new WpfControls.Grid { Background = WpfMedia.Brushes.Black };
        var hintText = new WpfControls.TextBlock
        {
            Text = "📄  Dosyayı sürükle", Foreground = WpfMedia.Brushes.White,
            FontFamily = new WpfMedia.FontFamily("Segoe UI"), FontSize = 13
        };
        var dragHint = new WpfControls.Border
        {
            Child = hintText, Background = new WpfMedia.SolidColorBrush(WpfMedia.Color.FromArgb(235, 25, 32, 40)),
            BorderBrush = new WpfMedia.SolidColorBrush(WpfMedia.Color.FromRgb(106, 120, 132)),
            BorderThickness = new Wpf.Thickness(1), CornerRadius = new Wpf.CornerRadius(5),
            Padding = new Wpf.Thickness(10, 6, 10, 6), Margin = new Wpf.Thickness(10),
            HorizontalAlignment = Wpf.HorizontalAlignment.Right, VerticalAlignment = Wpf.VerticalAlignment.Top
        };
        Wpf.Automation.AutomationProperties.SetName(dragHint, "MP4 dosyasını sürükle");
        media.IsHitTestVisible = false;
        surface.Children.Add(media);
        surface.Children.Add(dragHint);
        var preview = new ElementHost
        {
            Bounds = new Rectangle(22, 20, 616, 416), BackColor = Color.Black, Child = surface,
            AccessibleName = "Hazırlanan MP4 önizlemesi", TabStop = false,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        var play = new Tile
        {
            Text = "Oynat", Enabled = false, Fill = field, Ink = Color.White, Bounds = new Rectangle(22, 461, 104, 40),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left
        };
        var status = new Label
        {
            Bounds = new Rectangle(138, 462, 328, 42), ForeColor = sub, AutoEllipsis = true,
            Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        var copy = new Tile
        {
            Text = "Dosyayı kopyala", Fill = lilac, Ink = bg, Bounds = new Rectangle(478, 461, 160, 40),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        bool? available = null;
        string sizeNote = "";
        Action<bool> previewAvailabilityChanged = null;
        Action updateAvailability = () =>
        {
            file.Refresh();
            bool exists = file.Exists;
            if (exists != available)
            {
                available = exists;
                copy.Enabled = exists;
                dragHint.Visibility = exists ? Wpf.Visibility.Visible : Wpf.Visibility.Collapsed;
                surface.Cursor = exists ? WpfInput.Cursors.Hand : WpfInput.Cursors.Arrow;
                if (available != true) status.Text = "Hazırlanan klip bulunamadı.";
                if (previewAvailabilityChanged != null) previewAvailabilityChanged(exists);
            }
        };
        Action copyFile = () =>
        {
            try
            {
                updateAvailability();
                if (available != true) return;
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
        Wpf.Point? dragStart = null;
        surface.MouseLeftButtonDown += (sender, args) =>
        {
            updateAvailability();
            if (available == true && surface.CaptureMouse())
                dragStart = args.GetPosition(surface);
        };
        surface.MouseLeftButtonUp += (sender, args) =>
        {
            dragStart = null;
            if (surface.IsMouseCaptured) surface.ReleaseMouseCapture();
        };
        surface.LostMouseCapture += (sender, args) => dragStart = null;
        surface.MouseMove += (sender, args) =>
        {
            if (!dragStart.HasValue || args.LeftButton != WpfInput.MouseButtonState.Pressed) return;
            var point = args.GetPosition(surface);
            if (Math.Abs(point.X - dragStart.Value.X) < Wpf.SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(point.Y - dragStart.Value.Y) < Wpf.SystemParameters.MinimumVerticalDragDistance) return;
            dragStart = null;
            surface.ReleaseMouseCapture();
            updateAvailability();
            if (available != true) return;
            var payload = new Wpf.DataObject(Wpf.DataFormats.FileDrop, new[] { file.FullName });
            Wpf.DragDrop.DoDragDrop(surface, payload, Wpf.DragDropEffects.Copy);
        };

        var source = new Uri(file.FullName);
        media.MediaOpened += (sender, args) =>
        {
            play.Enabled = true;
            if (status.Text.StartsWith("Önizleme yükleniyor"))
                status.Text = "Önizleme hazır." + sizeNote;
        };
        bool playing = false, failed = false;
        Action<bool> setPlaying = active =>
        {
            playing = active;
            play.Text = active ? "Duraklat" : "Oynat";
        };
        media.MediaEnded += (sender, args) =>
        {
            media.Pause();
            media.Position = TimeSpan.Zero;
            setPlaying(false);
        };
        media.MediaFailed += (sender, args) =>
        {
            failed = true;
            play.Enabled = available == true;
            setPlaying(false);
            status.Text = "Önizleme açılamadı. Yeniden oynatabilir veya MP4 dosyasını paylaşabilirsin.";
        };
        play.Click += (sender, args) =>
        {
            if (playing)
            {
                media.Pause();
                setPlaying(false);
                return;
            }
            if (failed || media.Source == null)
            {
                failed = false;
                media.Close();
                media.Source = null;
                media.Source = source;
            }
            setPlaying(true);
            media.Play();
        };
        window.Controls.AddRange(new Control[] { preview, play, status, copy });
        window.ActiveControl = play;
        var availabilityTimer = new Timer { Interval = 750 };
        availabilityTimer.Tick += (sender, args) => updateAvailability();
        dragHint.Visibility = Wpf.Visibility.Collapsed;
        copy.Enabled = false;
        previewAvailabilityChanged = exists =>
        {
            play.Enabled = false;
            if (!exists)
            {
                media.Close();
                media.Source = null;
                setPlaying(false);
                return;
            }
            try
            {
                long bytes = file.Length;
                sizeNote = "  ·  " + (bytes / 1000000d).ToString("0.00") + " MB" +
                           (bytes >= 20000000 ? "  •  Dosya 20 MB sınırını aşıyor." : "");
                status.Text = "Önizleme yükleniyor…" + sizeNote;
                media.Source = source;
                media.Pause();
            }
            catch (IOException)
            {
                status.Text = "Hazırlanan klip bulunamadı.";
            }
        };
        window.Shown += (sender, args) =>
        {
            updateAvailability();
            if (available == true)
            {
                copyFile();
                if (status.Text.StartsWith("Kopyalandı"))
                    status.Text = "Önizleme yükleniyor… " + status.Text;
            }
            availabilityTimer.Start();
        };
        window.FormClosed += (sender, args) =>
        {
            availabilityTimer.Dispose();
            media.Close();
        };
        window.Show(DialogParent);
    }
}
