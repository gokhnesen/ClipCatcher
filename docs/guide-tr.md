# ClipCatcher • Windows 11 x64

[ClipCatcher.exe dosyasını indir](https://github.com/gokhnesen/ClipCatcher/releases/latest/download/ClipCatcher.exe) ve çift tıkla. PowerShell gerekmez. FFmpeg eksikse ilk açılışta **İndir ve aç** seçeneğiyle 119 MB boyutundaki paket indirilir ve doğrulanır. Önceki sürüm çalışıyorsa önce sistem tepsisinden Çıkış seçeneğini kullan. Açılışta seçili ekran ve etkin ses kaynakları otomatik olarak belleğe alınır. F12 dahil seçilen kısayol yalnızca geçmişi kaydeder. Tamamen kapatmak için sistem tepsisindeki ClipCatcher simgesine sağ tıkla ve Çıkış seçeneğini kullan. Üstteki listeden Otomatik, NVIDIA NVENC, AMD AMF, Intel Quick Sync veya işlemci seçilebilir. Otomatik mod önce seçilen ekranın bağlı olduğu grafik kartına uygun kodlayıcıyı dener. Örneğin AMD için önce AMF denenir. Bir saniyelik görüntü kodlandıktan sonra çalışan seçeneğin adı üstte görünür. Uygun donanım bulunamazsa işlemci kullanılır. AMD ve Intel desteği deneyseldir ve bu kartlarda henüz sınanmadı. İşlemciyle kayıt daha fazla CPU kullanabilir. Uygulama herhangi bir sunucuya yükleme yapmaz.

## Büyük galeri

**Tüm klipler** ile kayıt klasörünü büyük önizlemelerle aç. Ctrl+F ile ad veya tarih ara. Yıldızla işaretlediğin anları Favoriler bölümünde bulabilirsin. Klipleri ada veya tarihe göre sırala. Çift tıklama videoyu açar. F2 ya da **Adı değiştir** gerçek MP4 dosyasını yeniden adlandırır. Var olan dosyaların üzerine yazılmaz.

## Kurulum ve kaldırma

MSI kurulumunda **Change…** düğmesinden uygulamanın kurulacağı klasörü seçebilirsin. MSI ile kurunca ClipCatcher, **Ayarlar → Uygulamalar → Yüklü uygulamalar** listesine eklenir. Uygulamanın içindeki **Uygulamayı kaldır…** seçeneği ClipCatcher’ı kapatır ve Dosya Gezgini’nde **ClipCatcher-Uninstall.exe** dosyasını seçer. Seçili dosyayı açıp kaldırmayı onayla. Klip ve ekran görüntüleri korunur. Taşınabilir EXE için Windows’ta kurulum kaydı oluşmaz.

[Windows için MSI](https://github.com/gokhnesen/ClipCatcher/releases/latest/download/ClipCatcher.msi) Başlat menüsüne kısayol ekler. Bu sürümü **Uygulamayı kaldır…** düğmesinden veya Windows Ayarlar → Uygulamalar → Yüklü uygulamalar bölümünden kaldırabilirsin. Ayarlar ve favoriler korunur.

Taşınabilir EXE sürümünde **Uygulamayı kaldır…** onayından sonra ortak ayarlar, favoriler ve uygulamanın indirdiği FFmpeg temizlenir. Dosya Gezgini’nde seçili EXE’yi uygulama kapandıktan sonra sil. İki sürüm de MP4 klipleri korur.

Dosyalar imzasızdır. Windows uyarı gösterebilir. Anti-cheat uyumluluğu oyun bazında değişebilir.

## Galeri ve Discord

Oyuna girmen gerekmez. Yakalama açıksa masaüstünü de kaydedebilirsin. F12 ilk kurulum kısayoludur. Geçerli kısayol Anında klip başlığının yanında görünür.

- Klibin yanındaki **çöp kutusu simgesine** tıkla veya klibi seçip Delete tuşuna bas. Dosya adını kontrol edip onayladığında klip Geri Dönüşüm Kutusu’na gönderilir. Bu özellik yerel sabit sürücülerde kullanılabilir.
- Her başarılı kayıtta kısa bir bildirim çıkar. Özel tam ekran modundaki bazı oyunlar bildirimi örtebilir.
- Kayıt klasörü pencerenin altındadır. Seçmediysen uygulama Videolar altında ClipCatcher klasörünü oluşturur. Klasörü Değiştir düğmesiyle seçebilirsin. Önceki klipler eski konumunda kalır.
- Kliplerim, seçili klasördeki MP4 dosyalarını gösterir. Bir klibi seçip Oynat veya Dosyayı göster düğmesine basabilirsin. Başka bir konumdaki MP4 için İçe aktar düğmesi dosyayı kayıt klasörüne kopyalar. Dışarıdan eklenen dosyalarda Yenile düğmesini kullan.
- Klibi seçip **Oynat** veya Enter tuşuna basarak ya da klibe çift tıklayarak kırpma ekranını aç. Başlangıcı, bitişi ve ses kanallarını seçip **Discord’a hazırla** düğmesine bas. Hazırlama sırasında FFmpeg zaman verisi varsa yüzde, aksi halde hareketli gösterge görünür. Hata olursa aynı seçimle yeniden deneyebilirsin. Başarılı dışa aktarma aralığı sonraki açılış için saklar. **Tam klip** orijinal aralığı seçer. Kaynak MP4 değişmez.
- Hazır çıktı ekranında **Oynat** ve **Duraklat** ile oluşturulan MP4’ü kontrol et. Videodan veya sağ üstteki dosya ipucundan Discord sohbetine sürükle. Dosya açılışta panoya kopyalanır. **Dosyayı kopyala** veya Ctrl+C ile yeniden kopyalayıp Discord’da Ctrl+V ile ekleyebilirsin. Dosyayı ve alıcıyı kontrol ettikten sonra gönder.

![Discord için hazır klip önizlemesi](discord-ready.png)

## İlk kullanım

1. Ayarlar otomatik uygulanır. Discord için 30 saniye, 30 FPS ve 20 MB ile başla. 60 saniye aynı dosya boyutuna daha fazla görüntü sığdırır, hareketli sahnelerde ayrıntı azalabilir. Yüksek modda boyut sınırı yoktur. Görüntü çözünürlüğü ekranla aynıdır.
2. Oyun ve sistem sesi ile Mikrofon seçeneklerini kontrol et. İkisi de başlangıçta seçilidir. Discord ve oyun sesinin aynı kayda girmesi için çıkışlarını Windows'un varsayılan çalma aygıtına yönlendir. Mikrofon için varsayılan giriş aygıtı kullanılır. Aygıt değiştirirsen ilgili ses seçeneğini kapatıp aç.
3. F12 düğmesine tıklayarak başka bir işlev tuşu veya Ctrl, Alt, Shift içeren bir kısayol seçebilirsin. Esc değişikliği iptal eder.
4. Süre, kare hızı, kalite, ekran veya ses kaynağını değiştirince geçmiş yeniden birikir. Pencereyi küçültebilirsin. Ekranın tamamı, bildirimler ve seçilen ses kaynakları yakalanır. Özel konuşmaları kaydetmeden önce katılımcıların iznini al.
5. Masaüstünde veya oyunda seçili kısayola bir kez bas. Dosya tuşa bastığın anda biter. Geçmiş birikmeye devam eder. F12 diğer programlarda da çalışabilir. Süre dolmadıysa o ana kadar biriken kısım kaydedilir. İlk saniyenin dolması gerekir. Başlangıç ana kareye hizalandığından süre yarım saniyeye kadar kısa olabilir.
6. Klipler varsayılan olarak Videolar altındaki ClipCatcher klasörüne yazılır. Aç düğmesi klasörü gösterir. Sağ alttaki ClipCatcher simgesine çift tıklarsan pencere geri gelir. Çarpı pencereyi gizler. Arka planda ekran ve seçili ses kaynakları bellekte tutulmaya devam eder.

## Teknik notlar

- Ekran, Direct3D 11 Desktop Duplication üzerinden H.264 ile kodlanır. Ses, WASAPI üzerinden alınır. MP4 dosyasında sesler tek AAC kanal grubunda birleştirilir. Mikrofon izni yoksa Windows gizlilik ayarlarını kontrol et veya mikrofonu kapat.
- Discord modunda son dosya 20.000.000 bayttan küçük olmalıdır. Sınır aşılırsa uygulama daha düşük bit hızıyla tekrar dener. Normal kayıtta görüntü tekrar kodlanmaz.
- Bellek kullanımı kaliteye ve süreye bağlıdır. Yüksek modda 60 saniye daha fazla RAM kullanır. Kaydetme sırasında geçici video ve ses dosyaları Windows geçici klasörüne yazılır, işlem sonunda silinir. Beklenmedik kapanmada geçici dosyalar kalabilir.
- Ekran sırası DXGI çıkış sırasıdır. Bazı tam ekran oyunlarda görüntü kesilirse kenarlıksız pencere modunu dene. Korumalı içerik kaydedilemeyebilir.
- Ayarlar %LOCALAPPDATA%\ClipCatcher\settings.xml konumundadır. Windows ile otomatik başlatma yapılmaz.
- Kaynak kod src klasöründe. Uygulama kapalıyken src\build.cmd ile .NET Framework 4.x x64 derleyicisini kullanarak yeniden derleyebilirsin. FFmpeg bu pakete dahil değildir. Arama sırası uygulama klasörü, uygulamanın FFmpeg önbelleği, WinGet Gyan.FFmpeg kurulumu ve PATH şeklindedir. ddagrab ve seçilen H.264 kodlayıcısı desteği gerekir.
