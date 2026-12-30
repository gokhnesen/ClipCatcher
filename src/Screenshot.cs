using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class App
{
    const int ScreenshotHotkey = 2;
    ToolStripMenuItem screenshotMenu;
    bool takingScreenshot;

    void BindScreenshot()
    {
        if (RegisterHotKey(Handle, ScreenshotHotkey, 0x4000, (uint)Keys.F9))
            screenshotMenu.Text = "Ekran görüntüsü al (F9)";
        else if (RegisterHotKey(Handle, ScreenshotHotkey, 0x4006, (uint)Keys.F9))
            screenshotMenu.Text = "Ekran görüntüsü al (Ctrl+Shift+F9)";
        else
            screenshotMenu.Text = "Ekran görüntüsü al";
    }

    internal static void CapturePng(int screen, string path)
    {
        string args = "-n -filter_complex_threads 1 -filter_complex \"ddagrab=output_idx=" + screen +
                      ":framerate=30:draw_mouse=0,hwdownload,format=bgra\" " +
                      "-frames:v 1 -threads 1 -c:v png \"" + path + "\"";
        using (var process = Process.Start(Replay.Info(args)))
        {
            process.BeginErrorReadLine();
            if (!process.WaitForExit(5000))
            {
                process.Kill();
                process.WaitForExit();
                throw new IOException("Ekran görüntüsü zamanında alınamadı.");
            }
            if (process.ExitCode != 0 || !File.Exists(path) || new FileInfo(path).Length == 0)
                throw new IOException("Ekran görüntüsü alınamadı. Ekran bağlantısı hazır olduğunda tekrar dene.");
        }
    }

    async void TakeScreenshot()
    {
        if (takingScreenshot) return;
        takingScreenshot = true;
        int screen = cfg.Screen;
        string folder = Path.Combine(cfg.Folder, "Ekran görüntüleri");
        string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        string partial = Path.Combine(folder, "Ekran-" + timestamp + ".tmp.png");
        string output = Path.Combine(folder, "Ekran-" + timestamp + ".png");
        try
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(folder);
                try
                {
                    CapturePng(screen, partial);
                    File.Move(partial, output);
                }
                finally
                {
                    if (File.Exists(partial)) File.Delete(partial);
                }
            });
            if (!IsDisposed) note.Text = "Ekran görüntüsü kaydedildi · " + Path.GetFileName(output);
        }
        catch (Exception error)
        {
            if (!IsDisposed) Tell(error.Message);
        }
        finally { takingScreenshot = false; }
    }
}
