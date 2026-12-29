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

    async void SendClip(FileInfo file)
    {
        if (file == null)
            return;
        TrimPlayback playback = null;
        try
        {
            string input = file.FullName;
            string probe = await Task.Run(() => MediaCommand("-i \"" + input + "\"", true));
            var match = Regex.Match(probe, @"Duration:\s*(\d+:\d+:\d+\.\d+)");
            TimeSpan duration;
            if (!match.Success || !TimeSpan.TryParse(match.Groups[1].Value, CultureInfo.InvariantCulture, out duration))
                throw new IOException("Video süresi okunamadı.");

            using (var dialog =
                       new DarkForm { Text = "Discord için klibi düzenle", BackColor = bg, ForeColor = Color.White,
                                      Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false,
                                      MinimizeBox = false, StartPosition = FormStartPosition.CenterParent,
                                      ClientSize = new Size(860, 658), ShowInTaskbar = false, AllowFullScreen = true })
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
                var cancel = new Tile { Text = "Vazgeç", Fill = field, Ink = Color.White,
                                        Bounds = new Rectangle(533, 598, 115, 40), DialogResult = DialogResult.Cancel };
                var export = new Tile { Text = "Hazırla ve kopyala", Fill = lilac, Ink = bg,
                                        Bounds = new Rectangle(659, 598, 177, 40) };
                dialog.Controls.AddRange(
                    new Control[] { new Label { Text = "Başlangıç (sn)", Bounds = new Rectangle(24, 457, 150, 25) },
                                    new Label { Text = "Bitiş (sn)", Bounds = new Rectangle(194, 457, 150, 25) }, start,
                                    end, statusLabel, cancel, export });
                var preview =
                    new PictureBox { BackColor = Color.Black, SizeMode = PictureBoxSizeMode.Zoom,
                                     Bounds = new Rectangle(24, 17, 812, 288), AccessibleName = "Video önizlemesi" };
                var time = new Label { ForeColor = lilac, Bounds = new Rectangle(145, 318, 230, 26) };
                var hint =
                    new Label { Text = "Kareyi görmek için tıkla, kırpmak için uçları sürükle.", ForeColor = sub,
                                TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(382, 318, 454, 26) };
                var selected = new Label { ForeColor = lilac, Bounds = new Rectangle(24, 529, 382, 26) };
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
                updateLength();
                var playButton = new Tile { Text = "▶ Oynat", Fill = field, Ink = Color.White,
                                            Bounds = new Rectangle(24, 311, 111, 32) };
                dialog.Controls.Add(playButton);
                var full = new Tile { Text = "Tam ekran", Fill = field, Ink = Color.White,
                    Bounds = new Rectangle(720, 310, 116, 32) };
                full.Click += (sender, args) => dialog.ToggleFullScreen();
                dialog.Controls.Add(full);
                hint.Width -= 125;
                preview.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                foreach (Control control in dialog.Controls)
                    if (control != preview) control.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
                full.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                timeline.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
                export.Anchor = cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
                dialog.FullScreenChanged += (sender, args) => full.Text = dialog.IsFullScreen ? "Pencere" : "Tam ekran";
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
                    double length = Math.Min((double)end.Value, duration.TotalSeconds) - (double)start.Value;
                    if (length < .10)
                    {
                        statusLabel.Text = "En az 0,10 saniyelik bir bölüm seç.";
                        return;
                    }
                    string audioArgs = audioOptions();
                    string folder = Path.Combine(Path.GetDirectoryName(settings), "Discord");
                    string dest =
                        Path.Combine(folder, "Discord-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".mp4");
                    int kbps = Math.Min(16000, Math.Max(120, (int)(148000 / length) - 128));
                    string rate = kbps.ToString(CultureInfo.InvariantCulture) + "k";
                    string command = "-n -ss " + start.Value.ToString(CultureInfo.InvariantCulture) + " -i \"" + input +
                                     "\" -t " + length.ToString(CultureInfo.InvariantCulture) + " -map 0:v:0" +
                                     audioArgs + " -c:v libx264 -threads 2 -preset veryfast -pix_fmt yuv420p -b:v " +
                                     rate + " -maxrate " + rate + " -bufsize " + rate + " -movflags +faststart \"" +
                                     dest + "\"";
                    playButton.Enabled = false;
                    busy = true;
                    export.Enabled = cancel.Enabled = false;
                    statusLabel.Text = "Discord kopyası hazırlanıyor…";
                    try
                    {
                        await Task.Run(() =>
                                       {
                                           Directory.CreateDirectory(folder);
                                           MediaCommand(command, false);
                                       });
                        output = dest;
                    }
                    catch (Exception ex)
                    {
                        if (File.Exists(dest))
                            File.Delete(dest);
                        statusLabel.Text = ex.Message;
                    }
                    finally
                    {
                        busy = false;
                        playButton.Enabled = true;
                        export.Enabled = cancel.Enabled = true;
                    }
                    if (output != null)
                        dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(DialogParent) == DialogResult.OK && output != null)
                    CopyClipToDiscord(new FileInfo(output));
            }
        }
        catch (Exception error)
        {
            Tell(error.Message);
        }
        finally
        {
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
