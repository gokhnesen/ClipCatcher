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
    bool playing, opening, building, disposed;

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
        owner.Controls.Add(host);
        host.BringToFront();
        button.Click += (sender, args) => Toggle();
        timeline.SeekRequested += Stop;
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
        media.MediaEnded += (sender, args) => Finish();
        media.MediaFailed += (sender, args) =>
        {
            Stop();
            status.Text = "Video oynatılamadı. Zaman çizelgesinden kareleri inceleyebilirsin.";
        };
        timer.Tick += (sender, args) =>
        {
            double position = media.Position.TotalSeconds;
            if (position >= end())
                Finish();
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
                    button.Text = "▶ Oynat";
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

    void Finish()
    {
        if (!playing)
            return;
        media.Pause();
        playing = false;
        timer.Stop();
        media.Position = TimeSpan.FromSeconds(end());
        timeline.PlaybackPosition(end());
        button.Text = "▶ Oynat";
    }

    public void Stop()
    {
        if (disposed)
            return;
        opening = playing = false;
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
