using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Globalization;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class TrimTimeline : Control
{
    readonly Image[] thumbs = new Image[10];
    readonly string path;
    readonly double duration;
    readonly PictureBox preview;
    readonly Label time;
    readonly Timer seekTimer = new Timer { Interval = 85 };
    double start, end, cursor;
    int drag;
    bool decoding;
    int seeks;
    public event Action<double, double> RangeChanged;
    public event Action<double> SeekRequested;
    public event Action DragEnded;
    public Func<bool> UsesLivePreview;
    public bool IsDragging { get { return drag != 0; } }
    public double Position
    {
        get {
            return cursor;
        }
    }
    public void PlaybackPosition(double position)
    {
        cursor = position;
        time.Text = Stamp(cursor) + " / " + Stamp(duration);
        Invalidate();
    }

    public TrimTimeline(string path, double duration, PictureBox preview, Label time)
    {
        this.path = path;
        this.duration = duration;
        this.preview = preview;
        this.time = time;
        end = duration;
        DoubleBuffered = true;
        BackColor = App.bg;
        AccessibleName = "Kırpma zaman çizelgesi";
        seekTimer.Tick += (sender, args) =>
        {
            seekTimer.Stop();
            UpdatePreview();
        };
        HandleCreated += (sender, args) =>
        {
            Seek(0);
            LoadThumbnails();
        };
    }

    static Image Frame(string path, double seconds, int width)
    {
        string at = seconds.ToString("0.000", CultureInfo.InvariantCulture);
        var info =
            Replay.Info("-ss " + at + " -threads 1 -i \"" + path + "\" -map 0:v:0 -frames:v 1 -an " +
                        "-vf scale=" + width + ":-2 -filter_threads 1 -threads 1 -c:v mjpeg -f image2pipe pipe:1");
        info.RedirectStandardOutput = true;
        using (var proc = Process.Start(info)) using (var buffer = new MemoryStream())
        {
            proc.BeginErrorReadLine();
            Task read = proc.StandardOutput.BaseStream.CopyToAsync(buffer);
            if (!proc.WaitForExit(5000))
            {
                proc.Kill();
                proc.WaitForExit();
                read.GetAwaiter().GetResult();
                return null;
            }
            read.GetAwaiter().GetResult();
            if (proc.ExitCode != 0 || buffer.Length == 0)
                return null;
            buffer.Position = 0;
            using (var image = Image.FromStream(buffer)) return new Bitmap(image);
        }
    }

    async void LoadThumbnails()
    {
        for (int i = 0; i < thumbs.Length && !IsDisposed; i++)
        {
            double at = duration * (i + .5) / thumbs.Length;
            Image image = null;
            try
            {
                image = await Task.Run(() => Frame(path, at, 144));
            }
            catch (Exception)
            {
            }
            if (IsDisposed)
            {
                if (image != null)
                    image.Dispose();
                return;
            }
            thumbs[i] = image;
            Invalidate();
        }
    }

    async void UpdatePreview()
    {
        if (decoding || IsDisposed)
            return;
        decoding = true;
        int request = seeks;
        double at = Math.Max(0, Math.Min(cursor, duration - .08));
        Image image = null;
        try
        {
            image = await Task.Run(() => Frame(path, at, 752));
        }
        catch (Exception)
        {
        }
        decoding = false;
        if (IsDisposed)
        {
            if (image != null)
                image.Dispose();
            return;
        }
        if (image != null)
        {
            var previous = preview.Image;
            preview.Image = image;
            if (previous != null)
                previous.Dispose();
        }
        if (request != seeks)
            seekTimer.Start();
        else
            time.Text = Stamp(cursor) + " / " + Stamp(duration) + (image == null ? " · Önizleme alınamadı" : "");
    }

    static string Stamp(double seconds)
    {
        return TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss\.ff");
    }
    int X(double seconds)
    {
        return 10 + (int)Math.Round(seconds / duration * Math.Max(1, Width - 20));
    }
    double At(int x)
    {
        return duration * Math.Max(0, Math.Min(1, (double)(x - 10) / Math.Max(1, Width - 20)));
    }
    void Seek(double seconds)
    {
        cursor = Math.Max(0, Math.Min(duration, seconds));
        if (SeekRequested != null)
            SeekRequested(cursor);
        seeks++;
        time.Text = Stamp(cursor) + " / " + Stamp(duration);
        seekTimer.Stop();
        if (UsesLivePreview == null || !UsesLivePreview()) seekTimer.Start();
        Invalidate();
    }

    public void SetRange(double from, double to, bool seekEnd)
    {
        start = Math.Max(0, Math.Min(from, duration));
        end = Math.Max(start, Math.Min(to, duration));
        Seek(seekEnd ? end : start);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
            return;
        int a = Math.Abs(e.X - X(start)), b = Math.Abs(e.X - X(end));
        drag = Math.Min(a, b) <= 12 ? (a <= b ? 1 : 2) : 3;
        Capture = true;
        MovePointer(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Capture && drag != 0)
            MovePointer(e.X);
        else
            Cursor = Math.Min(Math.Abs(e.X - X(start)), Math.Abs(e.X - X(end))) <= 12 ? Cursors.SizeWE : Cursors.Hand;
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || drag == 0)
            return;
        MovePointer(e.X);
        drag = 0;
        Capture = false;
        if (DragEnded != null) DragEnded();
    }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (Capture || drag == 0) return;
        drag = 0;
        if (DragEnded != null) DragEnded();
    }
    void MovePointer(int x)
    {
        double at = At(x), minimum = Math.Min(.10, duration);
        if (drag == 1)
            at = start = Math.Max(0, Math.Min(end - minimum, at));
        if (drag == 2)
            at = end = Math.Min(duration, Math.Max(start + minimum, at));
        if (drag != 3 && RangeChanged != null)
            RangeChanged(start, end);
        Seek(at);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        const int top = 10, height = 56;
        int a = X(start), b = X(end), right = X(duration);
        using (var track = new SolidBrush(Color.FromArgb(53, 49, 73))) using (
            var shade = new SolidBrush(Color.FromArgb(
                175, App.bg))) using (var outline =
                                          new Pen(App.lilac,
                                                  2)) using (var handle =
                                                                 new SolidBrush(
                                                                     App.lilac)) using (var playhead =
                                                                                            new Pen(Color.White, 2))
        {
            g.FillRectangle(track, 10, top, right - 10, height);
            for (int i = 0; i < thumbs.Length; i++)
            {
                int left = X(duration * i / thumbs.Length), next = X(duration * (i + 1) / thumbs.Length);
                if (thumbs[i] != null)
                    g.DrawImage(thumbs[i], new Rectangle(left, top, next - left, height));
            }
            g.FillRectangle(shade, 10, top, a - 10, height);
            g.FillRectangle(shade, b, top, right - b, height);
            g.DrawRectangle(outline, a, top, b - a, height);
            g.FillRectangle(handle, a - 5, top - 3, 10, height + 6);
            g.FillRectangle(handle, b - 5, top - 3, 10, height + 6);
            int x = X(cursor);
            g.DrawLine(playhead, x, top - 8, x, top + height + 6);
        }
        for (int i = 0; i <= 4; i++)
        {
            double tick = duration * i / 4;
            int x = i == 4 ? Width - 83 : Math.Max(0, X(tick) - 28);
            TextRenderer.DrawText(g, Stamp(tick), Font, new Point(x, 77), App.sub);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            seekTimer.Dispose();
            foreach (var image in thumbs)
                if (image != null)
                    image.Dispose();
            if (preview.Image != null)
            {
                preview.Image.Dispose();
                preview.Image = null;
            }
        }
        base.Dispose(disposing);
    }
}
