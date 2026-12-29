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
    static string MediaCommand(string args, bool inspect)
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
                                      ClientSize = new Size(510, 328), ShowInTaskbar = false })
            {
                decimal max = Math.Ceiling((decimal)duration.TotalSeconds * 100) / 100;
                var start = new NumericUpDown { Maximum = max,           DecimalPlaces = 2,
                                                Increment = .1m,         BackColor = field,
                                                ForeColor = Color.White, Bounds = new Rectangle(26, 56, 210, 28) };
                var end = new NumericUpDown { Maximum = max,
                                              Value = max,
                                              DecimalPlaces = 2,
                                              Increment = .1m,
                                              BackColor = field,
                                              ForeColor = Color.White,
                                              Bounds = new Rectangle(266, 56, 210, 28) };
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
                                                Bounds = new Rectangle(26 + tracks.Count % 2 * 240,
                                                                       116 + tracks.Count / 2 * 30, 230, 26) };
                    tracks.Add(Tuple.Create(int.Parse(audio.Groups[1].Value), toggle));
                    dialog.Controls.Add(toggle);
                }
                var statusLabel =
                    new Label { ForeColor = sub, AutoEllipsis = true, Bounds = new Rectangle(25, 205, 460, 58) };
                var cancel = new Tile { Text = "Vazgeç", Fill = field, Ink = Color.White,
                                        Bounds = new Rectangle(208, 267, 110, 40), DialogResult = DialogResult.Cancel };
                var export = new Tile { Text = "Hazırla ve kopyala", Fill = lilac, Ink = bg,
                                        Bounds = new Rectangle(329, 267, 157, 40) };
                dialog.Controls.AddRange(
                    new Control[] { new Label { Text = "Başlangıç (sn)", Bounds = new Rectangle(26, 26, 205, 25) },
                                    new Label { Text = "Bitiş (sn)", Bounds = new Rectangle(266, 26, 205, 25) }, start,
                                    end, statusLabel, cancel, export });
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
                    var enabled = tracks.FindAll(track => track.Item2.Checked);
                    string audioArgs = " -an";
                    if (enabled.Count == 1)
                        audioArgs = " -map 0:" + enabled[0].Item1 + " -c:a aac -b:a 128k";
                    if (enabled.Count > 1)
                    {
                        string inputs = string.Concat(enabled.ConvertAll(track => "[0:" + track.Item1 + "]"));
                        audioArgs = " -filter_complex \"" + inputs + "amix=inputs=" + enabled.Count +
                                    ":duration=longest[a]\" -map \"[a]\" -c:a aac -b:a 128k";
                    }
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
    }
}
