using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;

partial class App
{
    internal static string MediaCommand(string args, bool inspect)
    {
        var info = Replay.Info(args);
        if (inspect)
            info.Arguments = info.Arguments.Replace("-loglevel error", "-loglevel info");
        using (var proc = Process.Start(info))
        {
            string log = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (!inspect && proc.ExitCode != 0)
                throw new IOException(log);
            return log;
        }
    }

    static void EncodeDiscord(string command, double duration, Action<int> report)
    {
        var info = Replay.Info("-progress pipe:1 -nostats " + command);
        info.RedirectStandardOutput = true;
        using (var process = Process.Start(info))
        {
            var error = process.StandardError.ReadToEndAsync();
            int last = -1;
            string line;
            while ((line = process.StandardOutput.ReadLine()) != null)
            {
                const string prefix = "out_time_us=";
                long microseconds;
                if (!line.StartsWith(prefix, StringComparison.Ordinal) ||
                    !long.TryParse(line.Substring(prefix.Length), NumberStyles.Integer,
                                   CultureInfo.InvariantCulture, out microseconds) || microseconds < 0)
                    continue;
                int percent = (int)Math.Min(99, microseconds / (duration * 10000));
                if (percent > last)
                {
                    last = percent;
                    report(percent);
                }
            }
            process.WaitForExit();
            string log = error.GetAwaiter().GetResult();
            if (process.ExitCode != 0)
                throw new IOException(string.IsNullOrWhiteSpace(log) ? "FFmpeg çıktıyı tamamlayamadı." : log.Trim());
        }
    }

    bool openingEditor;

    static bool TrimPathMatches(SavedTrim trim, string path)
    {
        return trim != null && string.Equals(trim.Path, path, StringComparison.OrdinalIgnoreCase);
    }

    SavedTrim GetSavedTrim(FileInfo file)
    {
        return cfg.SavedTrims.Find(trim => TrimPathMatches(trim, file.FullName) &&
                                          trim.Length == file.Length &&
                                          trim.ModifiedUtc == file.LastWriteTimeUtc.Ticks);
    }

    void MoveSavedTrim(FileInfo file, string destination)
    {
        if (file.FullName == destination) return;
        var trim = GetSavedTrim(file);
        int removed = cfg.SavedTrims.RemoveAll(item => TrimPathMatches(item, file.FullName) ||
                                                     TrimPathMatches(item, destination));
        if (trim != null)
        {
            trim.Path = destination;
            cfg.SavedTrims.Add(trim);
        }
        if (removed > 0) Persist();
    }

    async void SendClip(FileInfo file)
    {
        if (file == null || openingEditor)
            return;
        openingEditor = true;
        TrimPlayback playback = null;
        try
        {
            file.Refresh();
            long sourceLength = file.Length, sourceModified = file.LastWriteTimeUtc.Ticks;
            string input = file.FullName;
            string probe = await Task.Run(() => MediaCommand("-i \"" + input + "\"", true));
            var match = Regex.Match(probe, @"Duration:\s*(\d+:\d+:\d+\.\d+)");
            TimeSpan duration;
            if (!match.Success || !TimeSpan.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out duration))
                throw new IOException("Video süresi okunamadı.");

            using (var dialog =
                       new DarkForm { Text = "Discord için klibi düzenle", Icon = Icon, BackColor = bg,
                                      ForeColor = Color.White,
                                      Font = Font, FormBorderStyle = FormBorderStyle.Sizable, MaximizeBox = true,
                                      MinimizeBox = true, StartPosition = FormStartPosition.CenterParent,
                                      ClientSize = new Size(860, 658), ShowInTaskbar = true, MinimumSize = new Size(710, 460) })
            {
                decimal max = Math.Ceiling((decimal)duration.TotalSeconds * 100) / 100;
                var start = new NumericUpDown { Maximum = max,           DecimalPlaces = 2,
                                                Increment = .1m,         BackColor = field,
                                                ForeColor = Color.White, Bounds = new Rectangle(24, 485, 150, 28) };
                var end = new NumericUpDown { Maximum = max,
                                              Value = max,
                                              DecimalPlaces = 2,
                                              Increment = .1m,
                                              BackColor = field,
                                              ForeColor = Color.White,
                                              Bounds = new Rectangle(194, 485, 150, 28) };
                var streams = Regex.Matches(
                    probe,
                    @"(?m)^\s*Stream #0:(\d+)[^\r\n]*Audio:[^\r\n]*(?:(?!\r?\n[ \t]*Stream #)[\s\S])*?(?=\r?\n[ \t]*Stream #|\z)");
                var tracks = new List<Tuple<int, CheckBox>>();
                bool hasStems = Regex.IsMatch(probe, @"handler_name\s*:\s*System\b") &&
                                Regex.IsMatch(probe, @"handler_name\s*:\s*Microphone\b");
                foreach (Match audio in streams)
                {
                    string details = audio.Value;
                    if (hasStems && Regex.IsMatch(details, @"handler_name\s*:\s*Mix\b"))
                        continue;
                    string name = Regex.IsMatch(details, @"handler_name\s*:\s*System\b")       ? "Sistem sesi"
                                  : Regex.IsMatch(details, @"handler_name\s*:\s*Microphone\b") ? "Mikrofon"
                                  : streams.Count == 1                                         ? "Klip sesi"
                                                       : "Ses kanalı " + (tracks.Count + 1);
                    if (tracks.Count == 4)
                        break;
                    var toggle = new CheckBox { Text = name, Checked = true,
                                                Bounds = new Rectangle(435 + tracks.Count % 2 * 191,
                                                                       483 + tracks.Count / 2 * 30, 182, 26) };
                    tracks.Add(Tuple.Create(int.Parse(audio.Groups[1].Value), toggle));
                    dialog.Controls.Add(toggle);
                }
                var statusLabel =
                    new Label { ForeColor = sub, AutoEllipsis = true, Bounds = new Rectangle(24, 603, 475, 42) };
                var progressBar = new ExportProgress { Bounds = new Rectangle(24, 573, 812, 10), Visible = false };
                var cancel = new Tile { Text = "Vazgeç", Fill = field, Ink = Color.White,
                                        Bounds = new Rectangle(533, 598, 115, 40), DialogResult = DialogResult.Cancel };
                var export = new Tile { Text = "Discord’a hazırla", Fill = lilac, Ink = bg,
                                        Bounds = new Rectangle(659, 598, 177, 40) };
                dialog.Controls.AddRange(
                    new Control[] { new Label { Text = "Başlangıç (sn)", Bounds = new Rectangle(24, 457, 150, 25) },
                                    new Label { Text = "Bitiş (sn)", Bounds = new Rectangle(194, 457, 150, 25) }, start,
                                    end, statusLabel, progressBar, cancel, export });
                var preview =
                    new PictureBox { BackColor = Color.Black, SizeMode = PictureBoxSizeMode.Zoom,
                                     Bounds = new Rectangle(24, 17, 812, 288), AccessibleName = "Video önizlemesi" };
                var time = new Label { ForeColor = lilac, Bounds = new Rectangle(145, 318, 230, 26) };
                var hint =
                    new Label { Text = "Kareyi görmek için tıkla, kırpmak için uçları sürükle.", ForeColor = sub,
                                TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(382, 318, 454, 26) };
                var selected = new Label { ForeColor = lilac, Bounds = new Rectangle(24, 529, 382, 26) };
                var full = new Tile { Text = "Tam klip", Fill = field, Ink = Color.White,
                                      Bounds = new Rectangle(254, 522, 110, 34) };
                selected.Width = 220;
                dialog.Controls.Add(full);
                var timeline = new TrimTimeline(input, duration.TotalSeconds, preview,
                                                time) { Bounds = new Rectangle(24, 347, 812, 100) };
                dialog.Controls.AddRange(new Control[] { preview, time, hint, timeline, selected,
                                                         new Label { Text = "Ses kanalları", ForeColor = sub,
                                                                     Bounds = new Rectangle(435, 457, 220, 25) } });
                if (tracks.Count == 0)
                    dialog.Controls.Add(new Label { Text = "Ses kanalı yok", ForeColor = sub,
                                                    Bounds = new Rectangle(435, 483, 220, 25) });
                bool updatingRange = false;
                Action updateLength = () => selected.Text =
                    "Seçili süre  •  " +
                    Math.Max(0, Math.Min((double)end.Value, duration.TotalSeconds) - (double)start.Value)
                        .ToString("0.00") +
                    " sn";
                timeline.RangeChanged += (from, to) =>
                {
                    updatingRange = true;
                    start.Value = Math.Min(max, Math.Round((decimal)from, 2));
                    end.Value = Math.Min(max, Math.Round((decimal)to, 2));
                    updatingRange = false;
                    updateLength();
                };
                start.ValueChanged += (sender, args) =>
                {
                    if (updatingRange)
                        return;
                    timeline.SetRange((double)start.Value, (double)end.Value, false);
                    updateLength();
                };
                end.ValueChanged += (sender, args) =>
                {
                    if (updatingRange)
                        return;
                    timeline.SetRange((double)start.Value, (double)end.Value, true);
                    updateLength();
                };
                Action<decimal, decimal> setRange = (from, to) =>
                {
                    updatingRange = true;
                    start.Value = from;
                    end.Value = to;
                    updatingRange = false;
                    timeline.SetRange((double)from, (double)to, false);
                    updateLength();
                };
                full.Click += (sender, args) => setRange(0, max);
                var saved = GetSavedTrim(file);
                if (saved != null && saved.Start >= 0 && saved.End <= max &&
                    Math.Min((double)saved.End, duration.TotalSeconds) - (double)saved.Start >= .10)
                    setRange(saved.Start, saved.End);
                else
                    updateLength();
                var playButton = new Tile { Text = "▶ Oynat", Fill = field, Ink = Color.White,
                                            Bounds = new Rectangle(24, 311, 111, 32) };
                dialog.Controls.Add(playButton);
                var fileName = new Label { Text = file.Name, ForeColor = lilac, AutoEllipsis = true,
                                       UseMnemonic = false, Bounds = new Rectangle(24, 14, 812, 25) };
                var body = new Panel { AutoScroll = true, TabStop = false };
                var footer = new Panel { BackColor = card, TabStop = false };
                var layout = new Dictionary<Control, Rectangle>();
                foreach (Control control in new List<Control>(System.Linq.Enumerable.Cast<Control>(dialog.Controls)))
                {
                    if (control == export || control == cancel || control == statusLabel || control == progressBar)
                        footer.Controls.Add(control);
                    else
                    {
                        layout.Add(control, control.Bounds);
                        body.Controls.Add(control);
                    }
                }
                body.Controls.Add(fileName);
                dialog.Controls.AddRange(new Control[] { body, footer });
                playButton.TabIndex = 0;
                start.TabIndex = 1;
                end.TabIndex = 2;
                for (int i = 0; i < tracks.Count; i++) tracks[i].Item2.TabIndex = 3 + i;
                full.TabIndex = 3 + tracks.Count;
                cancel.TabIndex = 0;
                export.TabIndex = 1;
                body.TabIndex = 0;
                footer.TabIndex = 1;
                Action arrange = () =>
                {
                    int width = dialog.ClientSize.Width, height = dialog.ClientSize.Height;
                    bool narrow = width < 810;
                    int footerHeight = narrow ? 110 : 80;
                    int bodyHeight = height - footerHeight;
                    int videoHeight = Math.Max(160, bodyHeight - (narrow ? 407 : 317));
                    int shift = videoHeight - 288 + 28;
                    body.Bounds = new Rectangle(0, 0, width, bodyHeight);
                    footer.Bounds = new Rectangle(0, bodyHeight, width, footerHeight);
                    int contentHeight = 562 + shift + (narrow ? 90 : 0);
                    body.AutoScrollMinSize = new Size(0, contentHeight);
                    int contentWidth = body.ClientSize.Width;
                    Point scroll = body.AutoScrollPosition;
                    fileName.Bounds = new Rectangle(24 + scroll.X, 14 + scroll.Y, contentWidth - 48, 25);
                    foreach (var entry in layout)
                    {
                        Rectangle bounds = entry.Value;
                        if (entry.Key == preview)
                            bounds = new Rectangle(24, 45, contentWidth - 48, videoHeight);
                        else
                        {
                            bounds.Y += shift;
                            if (entry.Key == timeline) bounds.Width = contentWidth - 48;
                            if (entry.Key == hint)
                            {
                                bounds.X = 330;
                                bounds.Width = contentWidth - 354;
                            }
                            if (narrow && entry.Value.X >= 435 && entry.Value.Y >= 457)
                            {
                                bounds.X -= 411;
                                bounds.Y += 90;
                            }
                        }
                        bounds.Offset(scroll);
                        entry.Key.Bounds = bounds;
                    }
                    progressBar.Bounds = new Rectangle(24, 9, width - 48, 8);
                    int buttonY = footerHeight - 52;
                    cancel.Bounds = new Rectangle(width - 324, buttonY, 115, 40);
                    export.Bounds = new Rectangle(width - 201, buttonY, 177, 40);
                    statusLabel.Bounds = new Rectangle(24, narrow ? 22 : buttonY + 2,
                                                       width - (narrow ? 48 : 364), 36);
                };
                dialog.Resize += (sender, args) => arrange();
                arrange();
                dialog.Load += (sender, args) => dialog.FitWorkingArea();
                Func<string> audioOptions = () =>
                    PreviewAudio(tracks.FindAll(track => track.Item2.Checked).ConvertAll(track => track.Item1));
                playback = new TrimPlayback(dialog, preview, timeline, playButton, statusLabel, input, audioOptions,
                                            () => (double)start.Value,
                                            () => Math.Min(duration.TotalSeconds, (double)end.Value));
                dialog.FormClosed += (sender, args) => playback.Dispose();
                foreach (var track in tracks)
                    track.Item2.CheckedChanged += (sender, args) => playback.AudioChanged();
                dialog.CancelButton = cancel;
                bool busy = false;
                string output = null;
                statusLabel.Text = "Seçilen bölüm ayrı bir MP4 olarak hazırlanır.";
                dialog.FormClosing += (sender, args) =>
                {
                    if (busy)
                        args.Cancel = true;
                };
                export.Click += async (sender, args) =>
                {
                    if (busy) return;
                    decimal exportStart = start.Value, exportEnd = end.Value;
                    double length = Math.Min((double)exportEnd, duration.TotalSeconds) - (double)exportStart;
                    if (length < .10)
                    {
                        statusLabel.Text = "En az 0,10 saniyelik bir bölüm seç.";
                        return;
                    }
                    string audioArgs = audioOptions();
                    string folder = Path.Combine(Path.GetDirectoryName(settings), "Discord");
                    string dest =
                        Path.Combine(folder, "Discord-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".mp4");
                    string temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".part.mp4");
                    int kbps = Math.Min(16000, Math.Max(120, (int)(148000 / length) - 128));
                    string rate = kbps.ToString(CultureInfo.InvariantCulture) + "k";
                    string command = "-n -ss " + exportStart.ToString(CultureInfo.InvariantCulture) + " -i \"" + input +
                                     "\" -t " + length.ToString(CultureInfo.InvariantCulture) + " -map 0:v:0" +
                                     audioArgs + " -c:v libx264 -threads 2 -preset veryfast -pix_fmt yuv420p -b:v " +
                                     rate + " -maxrate " + rate + " -bufsize " + rate + " -movflags +faststart \"" +
                                     temporary + "\"";
                    busy = true;
                    playback.Stop();
                    playButton.Enabled = export.Enabled = cancel.Enabled = false;
                    progressBar.Visible = true;
                    progressBar.UpdateProgress(-1);
                    statusLabel.Text = "Discord kopyası hazırlanıyor…";
                    int reported = -1;
                    int shown = -1;
                    using (var progressTimer = new Timer { Interval = 100 })
                    {
                        progressTimer.Tick += (source, tick) =>
                        {
                            int percent = System.Threading.Volatile.Read(ref reported);
                            progressBar.UpdateProgress(percent);
                            if (shown != percent)
                            {
                                shown = percent;
                                statusLabel.Text = "Discord kopyası hazırlanıyor… %" + percent;
                            }
                        };
                        progressTimer.Start();
                        try
                        {
                            await Task.Run(() =>
                            {
                                Directory.CreateDirectory(folder);
                                EncodeDiscord(command, length, percent =>
                                    System.Threading.Interlocked.Exchange(ref reported, percent));
                                File.Move(temporary, dest);
                            });
                            output = dest;
                            cfg.SavedTrims.RemoveAll(trim => TrimPathMatches(trim, input));
                            cfg.SavedTrims.Add(new SavedTrim { Path = input, Length = sourceLength,
                                ModifiedUtc = sourceModified, Start = exportStart, End = exportEnd });
                            Persist();
                            progressBar.UpdateProgress(100);
                        }
                        catch (Exception error)
                        {
                            try { File.Delete(temporary); }
                            catch (IOException) { }
                            catch (UnauthorizedAccessException) { }
                            string detail = error.Message.Split(new[] { '\r', '\n' },
                                                                StringSplitOptions.None)[0];
                            statusLabel.Text = "Hazırlanamadı. Tekrar deneyebilirsin. " + detail;
                            export.Focus();
                        }
                        finally
                        {
                            progressTimer.Stop();
                            progressBar.Visible = false;
                            busy = false;
                            playButton.Enabled = export.Enabled = cancel.Enabled = true;
                        }
                    }
                    if (output != null)
                        dialog.DialogResult = DialogResult.OK;
                    else
                        export.Focus();
                };
                if (dialog.ShowDialog(DialogParent) == DialogResult.OK && output != null)
                    ShowDiscordExport(new FileInfo(output));
            }
        }
        catch (Exception error)
        {
            Tell(error.Message);
        }
        finally
        {
            openingEditor = false;
            if (playback != null)
                playback.Dispose();
        }
    }

    internal static string PreviewAudio(List<int> enabled)
    {
        if (enabled.Count == 0)
            return " -an";
        if (enabled.Count == 1)
            return " -map 0:" + enabled[0] + " -c:a aac -b:a 128k";
        string inputs = string.Concat(enabled.ConvertAll(track => "[0:" + track + "]"));
        return " -filter_complex \"" + inputs + "amix=inputs=" + enabled.Count +
               ":duration=longest[a]\" -map \"[a]\" -c:a aac -b:a 128k";
    }
}
