using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly:System.Reflection.AssemblyTitle("ClipCatcher")]
[assembly:System.Reflection.AssemblyProduct("ClipCatcher")]
[assembly:System.Reflection.AssemblyVersion("1.5.1.0")]

internal static class EncoderSetup
{
    const string Url = "https://github.com/GyanD/codexffmpeg/releases/download/9.1/ffmpeg-9.1-essentials_build.zip";
    const string ArchiveHash = "B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD";
    const string ExeHash = "ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07";
    const int DownloadBytes = 119467219;
    static string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    public static readonly string Cache = Path.Combine(Local, "ClipCatcher", "tools", "9.1", "ffmpeg.exe");
    public static string Executable { get; private set; }

    static string Locate()
    {
        var portable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe");
        if (File.Exists(portable))
            return portable;
        if (File.Exists(Cache))
            return Cache;
        string packages = Path.Combine(Local, @"Microsoft\WinGet\Packages");
        if (Directory.Exists(packages))
        {
            foreach (var dir in Directory.GetDirectories(packages, "Gyan.FFmpeg*"))
                foreach (var path in Directory.GetFiles(dir, "ffmpeg.exe", SearchOption.AllDirectories))
                    return path;
        }
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            try
            {
                string dir = folder.Trim().Trim('"');
                if (!Path.IsPathRooted(dir))
                    continue;
                var file = Path.Combine(dir, "ffmpeg.exe");
                if (File.Exists(file))
                    return file;
            }
            catch (ArgumentException)
            {
            }
        }
        return null;
    }
    internal static bool IsBundledDownload(string file)
    {
        try
        {
            Verify(file, ExeHash);
            return true;
        }
        catch
        {
            return false;
        }
    }
    static void Verify(string path, string expected)
    {
        using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) if (
            BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "") !=
            expected) throw new InvalidDataException("SHA-256 verification failed. The download was discarded.");
    }

    internal static void Install(string target, Action<int> progress, CancellationToken stop)
    {
        string root = Path.GetDirectoryName(target);
        Directory.CreateDirectory(root);
        string temp = Path.Combine(root, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            string zip = Path.Combine(temp, "download.zip"), exe = Path.Combine(temp, "ffmpeg.exe");
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(Url);
            req.UserAgent = "ClipCatcher/1.5.1";
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;
            using (stop.Register(req.Abort)) using (var resp = req.GetResponse()) using (
                var input = resp.GetResponseStream()) using (var output = File.Create(zip))
            {
                byte[] block = new byte[65536];
                int n, last = -1;
                while ((n = input.Read(block, 0, block.Length)) > 0)
                {
                    stop.ThrowIfCancellationRequested();
                    if (output.Length + n > DownloadBytes)
                        throw new InvalidDataException("Invalid package size.");
                    output.Write(block, 0, n);
                    int pct = (int)(output.Length * 95 / DownloadBytes);
                    if (pct != last)
                    {
                        last = pct;
                        progress(pct);
                    }
                }
            }
            Verify(zip, ArchiveHash);
            progress(97);
            using (var stream = File.OpenRead(zip)) using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var entry = archive.GetEntry("ffmpeg-9.1-essentials_build/bin/ffmpeg.exe");
                if (entry == null)
                    throw new InvalidDataException("Missing FFmpeg executable.");
                using (var src = entry.Open()) using (var dst = File.Create(exe)) src.CopyTo(dst);
            }
            Verify(exe, ExeHash);
            stop.ThrowIfCancellationRequested();
            File.Move(exe, target);
            progress(100);
        }
        finally
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, true);
        }
    }
    public static bool Ensure()
    {
        Executable = Locate();
        if (Executable != null)
            return true;
        bool tr = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr";
        using (var form = new DarkForm {
            Text = "ClipCatcher", ClientSize = new Size(466, 242), StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = App.bg,
            ForeColor = Color.White, Font = new Font("Segoe UI", 10)
        }) using (var cancel = new CancellationTokenSource())
        {
            var title = new Label { Text = tr ? "İlk kurulum" : "First launch", Bounds = new Rectangle(22, 17, 414, 38),
                                    Font = new Font("Segoe UI", 15, FontStyle.Bold), ForeColor = App.lilac };
            var message = new TextBox { ReadOnly = true, Multiline = true, WordWrap = true,
                ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
                BackColor = App.bg, ForeColor = App.sub,
                Bounds = new Rectangle(23, 62, 420, 92),
                Text =
                    tr ? "FFmpeg eksik. Gyan’ın GitHub sürümünden 119 MB indirilsin mi?\n\nArdından ekran, sistem sesi ve mikrofon belleğe alınacak. Sesleri uygulamadan kapatabilirsin."
                       : "Download FFmpeg from Gyan’s GitHub release (119 MB)?\n\nScreen, system audio and microphone buffering will start after setup. You can turn off either audio source in the app."
            };
            var bar = new ProgressBar { Bounds = new Rectangle(25, 159, 415, 8) };
            var button = new Tile { Text = tr ? "İndir ve aç" : "Download and open",
                                    Bounds = new Rectangle(236, 183, 205, 40), Fill = App.lilac, Ink = App.bg };
            var exit = new Tile { Text = tr ? "İptal" : "Cancel", Bounds = new Rectangle(23, 183, 116, 40),
                                  Fill = Theme.Control, Ink = Color.White };
            form.Controls.AddRange(new Control[] { title, message, bar, exit, button });
            form.ActiveControl = exit;
            form.CancelButton = exit;
            bool busy = false;
            form.FormClosing += (s, e) =>
            {
                if (busy)
                {
                    e.Cancel = true;
                    cancel.Cancel();
                }
            };
            exit.Click += (s, e) => form.Close();
            button.Click += async (s, e) =>
            {
                busy = true;
                button.Enabled = false;
                try
                {
                    Action<int> update = n => form.BeginInvoke(
                        new Action(() =>
                                   {
                                       bar.Value = n;
                                       title.Text = (tr ? "Kurulum  •  %" : "Setting up  •  ") + n + (tr ? "" : "%");
                                   }));
                    await Task.Run(() => Install(Cache, update, cancel.Token));
                    Executable = Cache;
                }
                catch (Exception ex)
                {
                    if (!cancel.IsCancellationRequested)
                    {
                        title.Text = tr ? "Kurulum tamamlanamadı" : "Setup failed";
                        button.Text = tr ? "Yeniden dene" : "Retry";
                        message.Text =
                            ex.Message + (tr ? "\nTekrar dene veya ffmpeg.exe dosyasını uygulamanın yanına koy."
                                             : "\nRetry or place ffmpeg.exe beside ClipCatcher.exe.");
                    }
                }
                finally
                {
                    busy = false;
                    button.Enabled = true;
                    if (Executable != null || cancel.IsCancellationRequested)
                        form.Close();
                }
            };
            form.ShowDialog();
        }
        return Executable != null;
    }
}
