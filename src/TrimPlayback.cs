using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using MediaElement = System.Windows.Controls.MediaElement;
using MediaState = System.Windows.Controls.MediaState;

sealed class TrimPlayback : IDisposable
{
    readonly ElementHost host;
    readonly MediaElement media;
    readonly PictureBox still;
    readonly TrimTimeline timeline;
    readonly Tile button;
    readonly Label status;
    readonly string source;
    readonly Func<string> audio;
    readonly Func<double> start, end;
    readonly Timer timer = new Timer { Interval = 40 };
    string prepared, preparedOptions;
    double resume;
    double? pendingSeek;
    long lastSeek, mutedUntil;
    static long Milliseconds { get { return (long)(System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency); } }
    bool playing, opening, building, disposed;
    bool restartAfterBuild;

    public TrimPlayback(Form owner, PictureBox still, TrimTimeline timeline, Tile button, Label status, string source,
                        Func<string> audio, Func<double> start, Func<double> end)
    {
        this.still = still;
        this.timeline = timeline;
        this.button = button;
        this.status = status;
        this.source = source;
        this.audio = audio;
        this.start = start;
        this.end = end;
        media = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Manual,
                                   ScrubbingEnabled = true };
        host = new ElementHost { Bounds = still.Bounds, BackColor = System.Drawing.Color.Black, Child = media,
                                 Visible = false };
        still.Parent.Controls.Add(host);
        host.TabStop = false;
        host.BringToFront();
        still.SizeChanged += (sender, args) => host.Bounds = still.Bounds;
        still.LocationChanged += (sender, args) => host.Bounds = still.Bounds;
        button.Click += (sender, args) => Toggle();
        timeline.SeekRequested += Seek;
        timeline.DragEnded += CommitSeek;
        timeline.UsesLivePreview = () => playing || opening;
        media.MediaOpened += (sender, args) =>
        {
            if (!opening)
                return;
            opening = false;
            media.Position = TimeSpan.FromSeconds(resume);
            media.Play();
            playing = true;
            timer.Start();
        };
        media.MediaEnded += (sender, args) => { if (!timeline.IsDragging && !pendingSeek.HasValue) Loop(); };
        media.MediaFailed += (sender, args) =>
        {
            Stop();
            status.Text = "Video oynatılamadı. Zaman çizelgesinden kareleri inceleyebilirsin.";
        };
        timer.Tick += (sender, args) =>
        {
            long now = Milliseconds;
            if (pendingSeek.HasValue && now - lastSeek >= 100) ApplySeek();
            if (timeline.IsDragging || pendingSeek.HasValue || now < mutedUntil) return;
            media.IsMuted = false;
            double position = media.Position.TotalSeconds;
            if (end() > start() && position >= end())
                Loop();
            else
                timeline.PlaybackPosition(position);
        };
    }

    async void Toggle()
    {
        if (playing || opening)
        {
            if (opening)
                Stop();
            else
            {
                pendingSeek = null;
                media.IsMuted = false;
                media.Pause();
                playing = false;
                timer.Stop();
                timeline.PlaybackPosition(media.Position.TotalSeconds);
                button.Text = "▶ Oynat";
            }
            return;
        }
        if (building || disposed || end() <= start())
            return;
        string options = audio();
        if (prepared == null || options != preparedOptions)
        {
            Stop();
            Delete(prepared);
            prepared = null;
            string target =
                Path.Combine(Path.GetTempPath(), "ClipCatcher-preview-" + Guid.NewGuid().ToString("N") + ".mp4");
            building = true;
            button.Text = "Hazırlanıyor…";
            try
            {
                await Task.Run(() => App.MediaCommand("-n -i \"" + source + "\" -map 0:v:0" + options +
                                                          " -c:v copy \"" + target + "\"",
                                                      false));
                if (disposed || options != audio())
                {
                    Delete(target);
                    return;
                }
                prepared = target;
                preparedOptions = options;
            }
            catch (Exception)
            {
                Delete(target);
                if (!disposed)
                    status.Text = "Oynatma önizlemesi hazırlanamadı.";
                return;
            }
            finally
            {
                building = false;
                if (!disposed)
                {
                    button.Text = "▶ Oynat";
                    if (restartAfterBuild && options != audio())
                        button.BeginInvoke(new Action(Toggle));
                }
                restartAfterBuild = false;
            }
        }
        double position = timeline.Position;
        resume = position < start() || position >= end() - .04 ? start() : position;
        host.Show();
        button.Text = "Ⅱ Duraklat";
        if (media.Source == null)
        {
            opening = true;
            media.Source = new Uri(prepared);
            media.Play();
        }
        else
        {
            media.Position = TimeSpan.FromSeconds(resume);
            media.Play();
            playing = true;
            timer.Start();
        }
    }

    void Loop()
    {
        if (!playing)
            return;
        if (end() > start())
        {
            media.Position = TimeSpan.FromSeconds(start());
            media.Play();
            timeline.PlaybackPosition(start());
            mutedUntil = Milliseconds + 70;
        }
        else
        {
            media.Position = TimeSpan.Zero;
            media.Play();
        }
    }

    void Seek(double position)
    {
        resume = Math.Max(start(), Math.Min(position, Math.Max(start(), end() - .08)));
        if (!playing) { if (!opening) Stop(); return; }
        pendingSeek = resume;
        media.IsMuted = true;
        if (!timeline.IsDragging) CommitSeek();
    }

    void ApplySeek()
    {
        if (!pendingSeek.HasValue) return;
        media.Position = TimeSpan.FromSeconds(pendingSeek.Value);
        pendingSeek = null;
        lastSeek = Milliseconds;
        mutedUntil = lastSeek + 75;
    }

    void CommitSeek()
    {
        if (!playing) return;
        ApplySeek();
        media.Play();
    }

    public void AudioChanged()
    {
        if (building) { restartAfterBuild = true; return; }
        if (!playing && !opening) return;
        Stop();
        Toggle();
    }

    public void Stop()
    {
        if (disposed)
            return;
        opening = playing = false;
        pendingSeek = null;
        mutedUntil = 0;
        media.IsMuted = false;
        timer.Stop();
        media.Close();
        media.Source = null;
        host.Hide();
        if (!building)
            button.Text = "▶ Oynat";
    }

    static void Delete(string path)
    {
        if (path == null)
            return;
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        Stop();
        disposed = true;
        timer.Dispose();
        host.Dispose();
        Delete(prepared);
    }
}
