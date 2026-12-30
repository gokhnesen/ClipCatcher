using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

partial class App
{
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
            msi ? "Kurulum klasörü açılsın mı? ClipCatcher kapanacak. Açılan klasörde seçili ClipCatcher-Uninstall.exe dosyasına çift tıkla ve Windows kaldırma adımlarını izle."
                : "Taşınabilir sürümün ayarları, favori listesi ve indirdiği FFmpeg kopyası temizlensin mi?\n\nUygulama kapanacak. Son adımda Dosya Gezgini’nde seçili EXE dosyasını kendin sil.";
        if (!DarkForm.Prompt(DialogParent, "ClipCatcher’ı kaldır",
                             question + "\n\nKayıtlı kliplerin korunur. Kaydedilmemiş geçmiş silinir." +
                                 (msi ? "" : " Aynı kullanıcıdaki diğer sürümler de bu ayarları kullanır."),
                             msi ? "Klasörü aç" : "Devam et"))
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
                string remover = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ClipCatcher-Uninstall.exe");
                if (!File.Exists(remover))
                {
                    DarkForm.Prompt(this, "ClipCatcher’ı kaldır", "Kaldırıcı dosyası bulunamadı. Ayarlar → Uygulamalar → Yüklü uygulamalar → ClipCatcher → Kaldır yolunu kullan.");
                    return;
                }
                Open(remover, true);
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
                    DarkForm.Prompt(this, "Bazı dosyalar temizlenemedi", ex.Message);
                }
                Open(Application.ExecutablePath, true);
            }
            removing = true;
            exiting = true;
            Close();
        }
        catch (Exception ex)
        {
            DarkForm.Prompt(this, "ClipCatcher", ex.Message);
        }
    }
    bool removing;
}
