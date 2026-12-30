using System;
using System.Diagnostics;
using System.Drawing;
using System.Collections.Specialized;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class App
{
    const int ScreenshotHotkey = 2;
    ToolStripMenuItem screenshotMenu;
    Tile screenshotKey;
    Keys screenshotShortcut, boundScreenshot;
    bool takingScreenshot, editingScreenshot;

    static uint ScreenshotModifiers(Keys keys)
    {
        return 0x4000u | ((keys & Keys.Control) != 0 ? 2u : 0u) |
               ((keys & Keys.Shift) != 0 ? 4u : 0u) | ((keys & Keys.Alt) != 0 ? 1u : 0u);
    }

    bool TryBindScreenshot(Keys keys)
    {
        if (keys == Keys.None || keys == shortcut ||
            !RegisterHotKey(Handle, ScreenshotHotkey, ScreenshotModifiers(keys), (uint)(keys & Keys.KeyCode)))
            return false;
        boundScreenshot = keys;
        return true;
    }

    void BindScreenshot()
    {
        boundScreenshot = Keys.None;
        if (!TryBindScreenshot(screenshotShortcut) && screenshotShortcut == Keys.F9)
            TryBindScreenshot(Keys.Control | Keys.Shift | Keys.F9);
        EndScreenshotEdit();
    }

    void EndScreenshotEdit()
    {
        editingScreenshot = false;
        if (screenshotKey == null) return;
        string label = boundScreenshot == Keys.None ? "Tuş seç" : new KeysConverter().ConvertToString(boundScreenshot);
        screenshotKey.Text = label;
        if (screenshotMenu != null)
            screenshotMenu.Text = boundScreenshot == Keys.None ? "Ekran görüntüsü al" : "Ekran görüntüsü al (" + label + ")";
    }

    void EditScreenshotShortcut()
    {
        CancelListening();
        editingScreenshot = true;
        screenshotKey.Focus();
        screenshotKey.Text = "Tuşa bas…";
    }

    bool HandleScreenshotKey(Keys keys)
    {
        Keys code = keys & Keys.KeyCode;
        if (code == Keys.Escape) { EndScreenshotEdit(); return true; }
        if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu) return true;
        if (code == Keys.F12 ||
            ((keys & Keys.Modifiers) == 0 && code != Keys.PrintScreen && (code < Keys.F1 || code > Keys.F24)))
        {
            Tell("Bir işlev tuşu, Print Screen veya Ctrl, Alt ya da Shift ile bir kısayol seç. F12 ayrılmıştır.");
            return true;
        }

        Keys previous = boundScreenshot;
        if (keys != previous)
        {
            UnregisterHotKey(Handle, ScreenshotHotkey);
            boundScreenshot = Keys.None;
            if (!TryBindScreenshot(keys))
            {
                TryBindScreenshot(previous);
                Tell("Bu tuş kullanılamıyor. Başka bir kısayol seç.");
                EndScreenshotEdit();
                return true;
            }
        }
        screenshotShortcut = keys;
        Persist();
        EndScreenshotEdit();
        return true;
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

    internal static void CopyScreenshot(string path)
    {
        // Image editors use image data, while Explorer and some chat clients prefer a file.
        using (var png = new MemoryStream(File.ReadAllBytes(path), false))
        using (var image = Image.FromStream(png))
        using (var bitmap = new Bitmap(image))
        {
            var data = new DataObject();
            data.SetImage(bitmap);
            png.Position = 0;
            data.SetData("PNG", false, png);
            data.SetFileDropList(new StringCollection { path });
            Clipboard.SetDataObject(data, true, 5, 40);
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
            if (IsDisposed) return;
            bool copied = true;
            try { CopyScreenshot(output); }
            catch (Exception) { copied = false; }

            string message = copied ? "Kaydedildi ve panoya kopyalandı. Ctrl+V ile yapıştırabilirsin."
                                    : "Dosya kaydedildi. Görüntü panoya kopyalanamadı.";
            note.Text = message + " · " + Path.GetFileName(output);
            if (tray.Visible)
                tray.ShowBalloonTip(2200, "Ekran görüntüsü alındı", message, ToolTipIcon.Info);
        }
        catch (Exception error)
        {
            if (!IsDisposed) Tell(error.Message);
        }
        finally { takingScreenshot = false; }
    }
}
