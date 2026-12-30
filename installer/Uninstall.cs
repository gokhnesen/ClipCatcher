using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

static class UninstallLauncher
{
    [STAThread]
    static void Main()
    {
        const string title = "ClipCatcher’ı kaldır";
        try
        {
            string executable, product;
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\ClipCatcher\Installer"))
            {
                executable = key == null ? null : key.GetValue("Executable") as string;
                product = key == null ? null : key.GetValue("ProductCode") as string;
            }
            Guid code;
            if (!Guid.TryParse(product, out code) ||
                !string.Equals(executable, Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ClipCatcher.exe"),
                               StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Bu klasöre ait MSI kurulumu bulunamadı. Windows Ayarlar → Uygulamalar → Yüklü uygulamalar bölümünü kontrol et.", title);
                return;
            }
            foreach (var application in Process.GetProcessesByName("ClipCatcher"))
            using (application)
            {
                try
                {
                    if (!string.Equals(application.MainModule.FileName, executable, StringComparison.OrdinalIgnoreCase))
                        continue;
                    MessageBox.Show("Önce sistem tepsisindeki ClipCatcher simgesine sağ tıklayıp Çıkış’ı seç. Sonra kaldırıcıyı yeniden aç.", title);
                    return;
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
            if (MessageBox.Show("ClipCatcher kaldırılsın mı? Kayıtlı klipler ve ekran görüntüleri korunur.",
                                title, MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                                MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;
            Process.Start(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), "/x " + code.ToString("B"));
        }
        catch (Exception error)
        {
            MessageBox.Show(error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
