using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

partial class App
{
    const string ProductCode = "{6CEE24E7-1CE8-4938-B1FB-6EFD484E0336}";
    static bool Installed()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\ClipCatcher\Installer")) return k != null &&
            string.Equals(k.GetValue("Executable") as string, Application.ExecutablePath,
                          StringComparison.OrdinalIgnoreCase);
    }
    void Uninstall()
    {
        if (importing || (engine != null && engine.Busy))
        {
            Tell("Dosya işleminin tamamlanmasını bekle.");
            return;
        }
        bool msi = Installed();
        string question =
            msi ? "Windows kaldırma sihirbazı açılsın mı?"
                : "Taşınabilir sürümün ayarları, favori listesi ve indirdiği FFmpeg kopyası temizlensin mi?\n\nUygulama kapanacak. Son adımda Dosya Gezgini’nde seçili EXE dosyasını kendin sil.";
        if (MessageBox.Show(DialogParent,
                            question + "\n\nKayıtlı kliplerin korunur. Kaydedilmemiş geçmiş silinir." +
                                (msi ? "" : " Aynı kullanıcıdaki diğer sürümler de bu ayarları kullanır."),
                            "ClipCatcher’ı kaldır", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        if (importing || (engine != null && engine.Busy))
        {
            Tell("Klip kaydediliyor. Daha sonra yeniden dene.");
            return;
        }
        try
        {
            if (msi)
            {
                Process.Start(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), "/x " + ProductCode);
            }
            else
            {
                timer.Stop();
                StopBuffer();
                try
                {
                    if (File.Exists(settings))
                        File.Delete(settings);
                    if (File.Exists(StarFile))
                        File.Delete(StarFile);
                    if (File.Exists(EncoderSetup.Cache) && EncoderSetup.IsBundledDownload(EncoderSetup.Cache))
                        File.Delete(EncoderSetup.Cache);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Bazı dosyalar temizlenemedi");
                }
                Open(Application.ExecutablePath, true);
            }
            removing = true;
            exiting = true;
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ClipCatcher");
        }
    }
    bool removing;
}
