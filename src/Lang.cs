using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.Win32;

namespace WriteProtect
{
    // Arayüz dili (Türkçe / English).
    // Servis, günlükler ve durum kodları ("KORUMA AÇIK" gibi) Türkçe kalır; bunlar protokol değeridir.
    // Arayüz yalnız ekranda gösterirken çevirir. Anahtar Türkçe metnin kendisidir; çevirisi yoksa Türkçe gösterilir.
    // Seçim sırası: HKCU\Software\WriteProtect\Language -> HKLM\SOFTWARE\WriteProtectGuard\Language (kurulumda seçilen) -> Windows arayüz dili.
    public static class L
    {
        public const string UserKey = @"Software\WriteProtect";
        public const string MachineKey = @"SOFTWARE\WriteProtectGuard";
        private static string current;
        public static event Action Changed;
        public static string Current { get { if (current == null) current = Resolve(); return current; } }
        public static bool En { get { return Current == "en"; } }
        public static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;
            value = value.Trim().ToLowerInvariant();
            return value == "tr" || value == "en" ? value : null;
        }
        public static string Resolve()
        {
            string v = null;
            try { using (RegistryKey key = Registry.CurrentUser.OpenSubKey(UserKey)) if (key != null) v = Normalize(key.GetValue("Language") as string); } catch { }
            if (v != null) return v;
            try { using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MachineKey)) if (key != null) v = Normalize(key.GetValue("Language") as string); } catch { }
            if (v != null) return v;
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
        }
        // Yalnız bu süreç için dili ayarlar (testler ve --lang bağımsız değişkeni).
        public static void Use(string language)
        {
            string v = Normalize(language) ?? "tr";
            if (v == current) return;
            current = v;
            if (Changed != null) Changed();
        }
        // Kullanıcının seçimini kalıcı yazar (yönetici gerekmez) ve hemen uygular.
        public static void Save(string language)
        {
            string v = Normalize(language) ?? "tr";
            try { using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UserKey)) key.SetValue("Language", v, RegistryValueKind.String); } catch { }
            Use(v);
        }

        public static string T(string tr)
        {
            if (tr == null || !En) return tr;
            string en;
            if (Ui.TryGetValue(tr, out en)) return en;
            foreach (KeyValuePair<string, string> pair in Messages) if (pair.Key == tr) return pair.Value;
            return tr;
        }
        public static string F(string trFormat, params object[] args) { return string.Format(T(trFormat), args); }
        // Servisten gelen birleşik hata metinleri: bilinen Türkçe cümle parçaları İngilizceye çevrilir.
        // Windows hata iletileri (Win32) işletim sisteminin dilinde kalır.
        public static string Msg(string text)
        {
            if (string.IsNullOrEmpty(text) || !En) return text;
            string exact;
            if (Ui.TryGetValue(text, out exact)) return exact;
            foreach (KeyValuePair<string, string> pair in Messages) text = text.Replace(pair.Key, pair.Value);
            return text;
        }

        private static readonly Dictionary<string, string> Ui = new Dictionary<string, string>
        {
            // Disk durumları (servis değerleri)
            { "KORUMA AÇIK", "PROTECTED" },
            { "KORUMA KAPALI", "WRITABLE" },
            { "KORUMA TAMAMLANMADI", "PROTECTION INCOMPLETE" },
            { "KİLİT AÇILMASI BEKLENİYOR", "WAITING FOR UNLOCK" },
            { "YAZMA İZNİ BELİRSİZ", "WRITE ACCESS UNCERTAIN" },
            { "KAPSAM DIŞI", "OUT OF SCOPE" },
            { "ÇIKARILIYOR", "EJECTING" },
            { "KORUMA UYGULANIYOR", "APPLYING PROTECTION" },
            { "Sürücü kullanımda; koruma yarım kaldı. Kendi diskinizse Güvenilir yap'a, salt okunur olsun istiyorsanız Koruma AÇ'a basın.", "The drive is in use; protection is incomplete. If it is your own drive, press Trust drive; to make it read-only, press Protection ON." },
            { "{0} sürücü kullanımda olduğu için korumaya alınamadı. Kendi diskinizse kartından Güvenilir yap'a, salt okunur olsun istiyorsanız Koruma AÇ'a basın. Uyarı kalkana kadar bu sürücülere veri yazmayın.", "{0} drive(s) could not be protected because they are in use. If a drive is your own, press Trust drive on its card; to make it read-only, press Protection ON. Do not write data to these drives until this warning clears." },
            { "Sürücü kullanımda; koruma güvenle uygulanamadı.", "The drive is in use; protection could not be applied safely." },
            { "Zorla korumaya alınsın mı? Bekleyen veriler diske yazılır, bu sürücüdeki açık dosyalar kapatılır ve sürücü kısa süre kaybolup salt okunur geri gelir. Programlarda kaydedilmemiş değişiklikler kaybolur.", "Force protection? Pending data is written to the disk, open files on this drive are closed, and the drive briefly disappears and returns read-only. Unsaved changes in programs will be lost." },
            { "WriteProtect — Zorla koruma", "WriteProtect — Force protection" },
            { "DOĞRULANAMADI", "NOT VERIFIED" },
            { "FİLTRE DOĞRULANAMADI", "FILTER NOT VERIFIED" },
            { "KERNEL KORUMALI", "KERNEL PROTECTED" },
            { "KERNEL İZİNLİ", "KERNEL WRITABLE" },
            { "Salt okunur (envanter)", "Read-only (inventory)" },
            { "Yazılabilir (envanter)", "Writable (inventory)" },
            // Sürücü kartı
            { "Koruma AÇ", "Protection ON" },
            { "Koruma KAPA", "Protection OFF" },
            { "Güvenilir yap", "Trust drive" },
            { "Güveni kaldır", "Remove trust" },
            { "Sürücüyü salt okunur yapar; disk ve dosya sistemi katmanında doğrulanır.", "Makes the drive read-only; verified at the disk and file system layers." },
            { "Bu sürücü bu bağlantı boyunca yazılabilir olur.", "The drive stays writable for this connection." },
            { "Kalıcı güveni kaldırır; sonraki bağlantıda sürücü korumalı başlar.", "Removes persistent trust; the drive starts protected on its next connection." },
            { "Tercih sonraki bağlantılarda ve PC açılışında da geçerli.", "The choice also applies to later connections and at PC startup." },
            { "Seri numarası/kimliği yetersiz; güvenilir yapılamaz.", "Serial number/identity insufficient; cannot be trusted." },
            { "Yalnızca bu sürücüye işlem uygulanır.", "Actions apply to this drive only." },
            { "Dahili / sistem / kritik disk; değiştirilmez.", "Internal / system / critical disk; never modified." },
            { " / Salt okunur", " / Read-only" },
            { " / Yazılabilir", " / Writable" },
            { " / Belirsiz", " / Uncertain" },
            { "★ GÜVENİLİR", "★ TRUSTED" },
            { "Standart", "Standard" },
            { "Kimlik yetersiz", "Insufficient identity" },
            { "Bilinmeyen aygıt", "Unknown device" },
            { "birim yok", "no volume" },
            { "Dahili / sistem / kritik disk. Değiştirilmez.", "Internal / system / critical disk. Never modified." },
            { "Servis bağlı değil; yalnız Windows envanteri.", "Service not connected; Windows inventory only." },
            // Ana pencere
            { "WriteProtect 3.0.1 • Sürücü Bazında USB Koruması", "WriteProtect 3.0.1 • Per-Drive USB Protection" },
            { "WriteProtect 2.0 • Kernel test sürümü", "WriteProtect 2.0 • Kernel test build" },
            { "Her sürücü için ayrı yazma koruması  ·  kalıcı güvenilir listesi", "Separate write protection for each drive  ·  persistent trusted list" },
            { "⟳  Yenile", "⟳  Refresh" },
            { "★  Güvenilir sürücüler", "★  Trusted drives" },
            { "★  Güvenilir sürücüler ({0})", "★  Trusted drives ({0})" },
            { "Servisi kur", "Install service" },
            { "Servise bağlanılıyor…", "Connecting to the service…" },
            { "Koruma durumu sorgulanıyor.", "Querying protection status." },
            { "Koruma KAPA: bu bağlantı boyunca yazılabilir  ·  Güvenilir yap: sonraki bağlantılarda ve PC açılışında da geçerli\nYeni cihaz koruması algılandıktan sonra uygulanır; ilk bağlantı anı için donanımsal yazma engelleme garantisi yoktur.",
              "Protection OFF: writable for this connection  ·  Trust drive: also applies to later connections and at PC startup\nProtection for a new device is applied after it is detected; there is no hardware write-blocking guarantee for the moment of first connection." },
            { "WriteProtect — durum sorgulanıyor", "WriteProtect — querying status" },
            { "Servis bağlı değil", "Service not connected" },
            { "Koruma durumu güncel değil", "Protection status is not current" },
            { "Sürücü kontrolü gerekli", "Drive check required" },
            { "Sürücü denetimi etkin", "Drive control active" },
            { "Servis bağlantısı yok. Yeni disklerin yazma koruması doğrulanamıyor.", "No service connection. Write protection of new disks cannot be verified." },
            { "Servisten güncel doğrulama bekleniyor. Sürücü komutları kapalı.", "Waiting for a current verification from the service. Drive commands are disabled." },
            { "Servisten güncel doğrulama bekleniyor.", "Waiting for a current verification from the service." },
            { "{0} sürücü korumalı  •  {1} sürücü yazılabilir  •  Süre sınırı yok", "{0} drive(s) protected  •  {1} drive(s) writable  •  No time limit" },
            { "{0} filtre korumalı / {1} yazılabilir • İlk bağlantı doğrulanmadı", "{0} filter-protected / {1} writable • First connection not verified" },
            { "WriteProtect — {0} korumalı / {1} yazılabilir", "WriteProtect — {0} protected / {1} writable" },
            { "WriteProtect — durum doğrulanamadı", "WriteProtect — status not verified" },
            { "SERVİS: ÇALIŞIYOR   •   GÜVENİLİR KAYIT: {0}   •   DENETİM: {1}", "SERVICE: RUNNING   •   TRUSTED RECORDS: {0}   •   CHECK: {1}" },
            { "GÜNCEL", "CURRENT" },
            { "BEKLENİYOR", "PENDING" },
            { "SERVİS: BAĞLANTI YOK   •   ARAYÜZÜ KAPATMAK SERVİSİ DURDURMAZ", "SERVICE: NOT CONNECTED   •   CLOSING THE WINDOW DOES NOT STOP THE SERVICE" },
            // USB kalkanı, günlük test, sürüm notları
            { "SALT OKUNUR KALKAN", "READ-ONLY SHIELD" },
            { "ENGELLENDİ", "BLOCKED" },
            { "AÇILIYOR", "OPENING" },
            { "SALT OKUNUR", "READ-ONLY" },
            { "GÜVENLİ", "SAFE" },
            { "KORUMASIZ", "NOT PROTECTED" },
            { "YAPILAMADI", "NOT COMPLETED" },
            { "🛡  USB kalkanı", "🛡  USB shield" },
            { "Reddedilen yazma: {0}", "Refused writes: {0}" },
            { "Salt okunur aç", "Open read-only" },
            { "Orijinal sürücüyle aç", "Use original driver" },
            { "Yeni USB disk · Windows açmadı", "New USB disk · not opened by Windows" },
            { "Diske hiçbir komut gönderilmedi. Salt okunur açarsanız yazma komutları diske ulaşmaz.", "No command was sent to the disk. If you open it read-only, write commands never reach it." },
            { "Diske hiçbir komut gönderilmedi. Salt okunur açmak için usbipd-win ve usbip-win2 kurulmalı.", "No command was sent to the disk. usbipd-win and usbip-win2 are required to open it read-only." },
            { "Tamam", "OK" },
            { "Sonra", "Later" },
            { "Sisteminiz güvenli", "Your system is safe" },
            { "Bugünkü USB testi geçti: Yeni takılan deneme diskini Windows açmadı, diske hiçbir komut gitmedi.", "Today's USB test passed: Windows did not open the newly connected test disk and no command reached it." },
            { "Salt okunur açılan diskte gönderilen yazma komutu reddedildi, içerik değişmedi.", "On the disk opened read-only, the write command was refused and the contents did not change." },
            { "Deneme sanal diskle yapılır; delil disklerinde donanımsal yazma engelleyici kullanın.", "The test uses a virtual disk; use a hardware write blocker for evidence disks." },
            { "Yeni diskler ilk anda korunmuyor", "New disks are not protected at first contact" },
            { "Bugünkü USB testinde Windows, koruma devreye girmeden yeni takılan deneme diskine {0} yazma komutu gönderdi.", "In today's USB test, Windows sent {0} write command(s) to the newly connected test disk before protection took effect." },
            { "Bugünkü USB testinde yazma görülmedi, ancak yeni diskler koruma devreye girmeden önce kısa süre yazılabilir.", "No write was seen in today's USB test, but new disks are writable for a short time before protection takes effect." },
            { "Yeni USB kalkanını açarsanız Windows yeni diskleri hiç açmaz.", "If you turn on the New USB shield, Windows will not open new disks at all." },
            { "Güvenlik testi başarısız", "Security test failed" },
            { "Kalkan açık olduğu hâlde deneme diskine {0} komut ulaştı ya da yazma reddedilmedi. Önemli bir diski takmayın.", "Although the shield is on, {0} command(s) reached the test disk or a write was not refused. Do not connect an important disk." },
            { "USB testi yapılamadı", "USB test could not be completed" },
            { "Güvenlik durumu bugün doğrulanamadı.", "The security state could not be verified today." },
            { "Bu sürüm için not yazılmamış.", "No notes were written for this version." },
            { "WriteProtect {0} yenilikleri", "What's new in WriteProtect {0}" },
            { "Bu sürümle gelen değişiklikler", "Changes in this version" },
            { "WriteProtect {0} yayınlandı", "WriteProtect {0} is available" },
            { "Sizdeki sürüm {0}. Yeni sürümde değişenler:", "You have version {0}. What changed in the new version:" },
            { "GitHub'dan indir", "Download from GitHub" },
            { "USB kalkanı ve günlük test", "USB shield and daily test" },
            { "Kalkana al (salt okunur)", "Move to shield (read-only)" },
            { "USB kalkanını aç…", "Turn on USB shield…" },
            { "Disk orijinal sürücüsüyle açılınca Windows, koruma devreye girmeden önce diske yazabilir. Delil diskiyse izin vermeyin. Bu disk sonraki takılışlarda da orijinal sürücüsüyle açılır. Devam edilsin mi?", "When the disk opens with its original driver, Windows may write to it before protection takes effect. Do not allow this for an evidence disk. This disk will also use its original driver on later connections. Continue?" },
            { "Bu ayarlar için servis bağlantısı gerekli.", "A service connection is required for these settings." },
            { "Şimdi test et", "Test now" },
            { "AÇIK · Kapat", "ON · Turn off" },
            { "KAPALI · Aç", "OFF · Turn on" },
            { "Yeni USB kalkanı (deneme)", "New USB shield (experimental)" },
            { "Yeni takılan USB diski Windows açmaz; siz karar verene kadar diske hiçbir komut gitmez. Tanınan diskler ve izin verdikleriniz orijinal sürücüsüyle çalışır.", "Windows does not open a newly connected USB disk; no command reaches it until you decide. Known disks and the ones you allow use their original driver." },
            { "Yeni diski kendiliğinden salt okunur aç", "Open new disks read-only automatically" },
            { "Yeni disk \"HopeTech Protected Device\" adıyla, yazma komutları diske iletilmeden açılır. Daha yavaş çalışır.", "The new disk opens as \"HopeTech Protected Device\" without passing write commands to it. It runs slower." },
            { "Bunun için usbipd-win ve usbip-win2 (Program Files\\USBip) kurulu olmalı. Kurulu değilken yeni disk yalnız engellenir.", "This requires usbipd-win and usbip-win2 (Program Files\\USBip). Without them, a new disk is only blocked." },
            { "Her gün kendini sına", "Test itself every day" },
            { "Günde bir kez sanal bir USB disk takar, ona ulaşan komutları sayar ve sonucu ekranın ortasında gösterir. Gerçek disklerinize dokunmaz.", "Once a day it connects a virtual USB disk, counts the commands that reach it and shows the result in the middle of the screen. Your real disks are not touched." },
            { "Sınama için usbip-win2 (Program Files\\USBip) kurulu olmalı.", "The test requires usbip-win2 (Program Files\\USBip)." },
            { "Henüz test yapılmadı.", "No test has been run yet." },
            { "{0:dd.MM.yyyy HH:mm} — {1} · komut {2}, yazma {3}", "{0:yyyy-MM-dd HH:mm} — {1} · commands {2}, writes {3}" },
            { "Son test", "Last test" },
            { "Bu kalkan donanımsal yazma engelleyicinin yerini tutmaz; delil disklerinde donanımsal olanı kullanın.", "This shield does not replace a hardware write blocker; use a hardware one for evidence disks." },
            // USB çıkarma
            { "⏏  Çıkar", "⏏  Eject" },
            { "USB aygıtını çıkarır. Sürücü kullanımdaysa zorla çıkarma için onay sorulur.", "Ejects the USB device. If the drive is in use, asks before forcing it." },
            { "USB'yi çıkar", "Eject USB" },
            { "USB'yi zorla çıkar…", "Force eject USB…" },
            { "USB sürücü çıkarıldı. Yeniden kullanmak için çıkarıp takın.", "USB drive ejected. Unplug and reconnect it to use it again." },
            { "Sürücü kullanımda; Windows güvenli çıkarmayı reddetti.", "The drive is in use; Windows refused a safe eject." },
            { "Zorla çıkarılsın mı? Bu sürücüdeki açık dosyalar kapatılır; programlarda kaydedilmemiş değişiklikler kaybolur. Süren kopyalama varsa yarım kalır.", "Force eject? Open files on this drive will be closed; unsaved changes in programs will be lost. Any copy in progress will be left incomplete." },
            { "WriteProtect — Zorla çıkar", "WriteProtect — Force eject" },
            { "Engelleyen program Windows kaydında bulunamadı.", "The blocking program was not found in the Windows log." },
            { "Engelleyen programlar:", "Blocking programs:" },
            { "Windows (System)", "Windows (System)" },
            { "Windows Gezgini (explorer.exe)", "File Explorer (explorer.exe)" },
            { "Olası neden: ağ paylaşımı ({0})", "Possible cause: network share ({0})" },
            // Güncelleme denetimi
            { "⬇  {0} sürümü var", "⬇  Version {0} available" },
            { "GitHub'daki sürüm sayfasını açar; indirme ve kurulum sizin onayınızla yapılır.", "Opens the release page on GitHub; download and installation happen only with your approval." },
            { "Güncelleme var: {0} — indir", "Update available: {0} — download" },
            { "Güncellemeleri denetle", "Check for updates" },
            { "Güncelleme denetimi kapalı (UpdateCheck = 0).", "Update check is disabled (UpdateCheck = 0)." },
            { "Güncelleme denetlenemedi: ", "Could not check for updates: " },
            { "WriteProtect güncel ({0}).", "WriteProtect is up to date ({0})." },
            { "WriteProtect güncellemesi", "WriteProtect update" },
            { "Yeni sürüm yayınlandı: WriteProtect {0}. İndirmek için tıklayın.", "New version released: WriteProtect {0}. Click to download." },
            // Tepsi menüsü
            { "WriteProtect'i aç", "Open WriteProtect" },
            { " [güvenilir]", " [trusted]" },
            { "Güvenilir yap (açılışta yazılabilir)", "Trust (writable at startup)" },
            { "Servis durumu doğrulanamıyor", "Service status cannot be verified" },
            { "Güvenilir sürücüler", "Trusted drives" },
            { "Günlük klasörü", "Log folder" },
            { "Dil / Language", "Language / Dil" },
            { "Arayüzden çık (servis çalışır)", "Exit window (service keeps running)" },
            // Güvenilir sürücüler penceresi
            { "Güvenilir listeyi yönetmek için servis bağlantısı gerekli.", "A service connection is required to manage the trusted list." },
            { "Kalıcı güvenilir sürücüler", "Persistent trusted drives" },
            { "Onay bekliyor • ", "Awaiting confirmation • " },
            { "Seri: ", "Serial: " },
            { "Kayıtlı güvenilir sürücü yok.", "No trusted drives are registered." },
            { "Kapat", "Close" },
            { "Bu liste PC yeniden başlatıldığında korunur. Kimlik seri, model ve boyuttan oluşur; bağlı olmayan sürücülerin güvenini de kaldırabilirsiniz.",
              "This list survives a PC restart. Identity is built from serial, model and size; you can also remove trust from drives that are not connected." },
            { "Kurulum için WriteProtect-Setup.exe veya Kur.cmd dosyasını çalıştırın.", "To install, run WriteProtect-Setup.exe or Kur.cmd." },
            { "Servis kurulduğunda günlük klasörü oluşturulur.", "The log folder is created when the service is installed." },
            // Program.cs
            { "WriteProtect sistem tepsisinde zaten çalışıyor. Saat yanındaki simgeye çift tıklayın.", "WriteProtect is already running in the system tray. Double-click the icon next to the clock." },
            { "WriteProtect — İşlem tamamlanamadı", "WriteProtect — Operation could not be completed" },
        };

        // Servis / depolama katmanı iletileri. Uzun parçalar önce gelir; kısa parça uzun cümlenin içini bozmasın.
        private static readonly List<KeyValuePair<string, string>> Messages = new[]
        {
            P("Salt okunur açmak için usbipd-win ve usbip-win2 gerekli.", "usbipd-win and usbip-win2 are required to open read-only."),
            P("Bu disk salt okunur kalkanda. Yazmak için önce orijinal sürücüyle açın.", "This disk is in the read-only shield. To write, open it with its original driver first."),
            P("Bu bilgisayarda kurumun aygıt kurma ilkesi var; değiştirilmedi.", "This computer has an organizational device installation policy; it was not changed."),
            P("Bileşik USB aygıtı salt okunur kalkanda desteklenmiyor.", "Composite USB devices are not supported in the read-only shield."),
            P("Çok yuvalı kart okuyucu salt okunur kalkanda desteklenmiyor.", "Multi-slot card readers are not supported in the read-only shield."),
            P("Orijinal sürücü yüklenmedi; diski çıkarıp yeniden takın.", "The original driver was not loaded; unplug and reconnect the disk."),
            P("Bazı diskler orijinal sürücüsüne döndürülemedi:", "Some disks could not be returned to their original driver:"),
            P("Disk Bulk-Only modunu desteklemiyor.", "The disk does not support Bulk-Only mode."),
            P("Salt okunur disk Windows'ta görünmedi.", "The read-only disk did not appear in Windows."),
            P("Sanal USB disk Windows'ta görünmedi.", "The virtual USB disk did not appear in Windows."),
            P("USB aygıtının yeri belirlenemedi.", "The USB device location could not be determined."),
            P("Önce bu diskte Koruma AÇ'a basın.", "Press Protection ON for this disk first."),
            P("Önce Yeni USB kalkanını açın.", "Turn on the New USB shield first."),
            P("USB/IP istemcisi kurulu değil.", "The USB/IP client is not installed."),
            P("USB aygıtı devralınamadı.", "The USB device could not be taken over."),
            P("USB kilidi doğrulanamadı.", "The USB lock could not be verified."),
            P("USB kilidi kaldırılamadı.", "The USB lock could not be removed."),
            P("Sanal USB bağlanamadı:", "The virtual USB could not be connected:"),
            P("usbipd durumu okunamadı.", "The usbipd state could not be read."),
            P("Disk devralınamadı", "The disk could not be taken over"),
            P("USB aygıtları listelenemedi.", "USB devices could not be listed."),
            P("usbipd diski bırakmadı", "usbipd did not release the disk"),
            P("usbipd-win kurulu değil.", "usbipd-win is not installed."),
            P("Beklenmeyen USB yanıtı.", "Unexpected USB response."),
            P("Geçersiz USB isteği.", "Invalid USB request."),
            P("Geçersiz disk durum paketi.", "Invalid disk status packet."),
            P("Geçersiz disk komutu.", "Invalid disk command."),
            P("USB aktarım hatası:", "USB transfer error:"),
            P("Yazma izni iptal edildi.", "Write permission was cancelled."),
            P("Aynı USB aygıtına bağlı başka disk var; o da çıkacağı için işlem yapılmadı.", "Another disk is attached to the same USB device and would be ejected too; nothing was done."),
            P("Zorla çıkarma da başarısız oldu; Windows aygıtı bırakmıyor. Fişi çekmeyin.", "Force eject also failed; Windows will not release the device. Do not unplug it."),
            P("Çıkarma istendi ancak aygıt hâlâ bağlı görünüyor. Fişi çekmeyin.", "Eject was requested but the device still appears connected. Do not unplug it."),
            P("Önbellek diske yazılamadı; zorla işlem durduruldu:", "Cached data could not be written to the disk; the forced operation stopped:"),
            P("Birim seçilen tek diske ait değil; zorla işlem yapılmadı.", "The volume does not belong to the selected disk alone; nothing was forced."),
            P("Disk birimleri çözümlenemedi; zorla işlem yapılmadı.", "Disk volumes could not be resolved; nothing was forced."),
            P("Diskin USB aygıtı belirlenemedi; çıkarma yapılmadı.", "The disk's USB device could not be identified; nothing was ejected."),
            P("Sürücü kullanımda; açık dosya veya pencere var.", "The drive is in use; a file or window is open."),
            P("Disk yeniden çevrimiçi yapılamadı:", "The disk could not be brought back online:"),
            P("Çevrimdışı:", "Offline:"),
            P("Servis zamanında yanıt vermedi; işlemin sonucu bilinmiyor. Durumu yenileyip kontrol edin.", "The service did not answer in time; the result is unknown. Refresh and check the status."),
            P("Sürücü kullanımda olduğu için koruma geçişi tamamlanamadı.", "The protection change could not be completed because the drive is in use."),
            P("Zorla koruma da tamamlanamadı; bu sürücüye veri yazmayın.", "Forced protection also failed; do not write data to this drive."),
            P("Güven kaldırıldı ancak koruma tamamlanamadı.", "Trust was removed but protection could not be completed."),
            P("İşlem hâlâ bitmedi; sürücü yanıt vermiyor. Fişi çekmeyin.", "The operation has still not finished; the drive is not responding. Do not unplug it."),
            P("Çıkarma kaydı bulunamadı.", "Eject record not found."),
            P("Çıkarma sürüyor.", "An eject is in progress."),
            P("USB aygıtı çıkarılamadı.", "The USB device could not be ejected."),
            P("Koruma tamamlanmadı: fiziksel disk VE bağlı dosya sistemleri salt okunur olarak doğrulanmalı.", "Protection incomplete: the physical disk AND its mounted file systems must be verified read-only."),
            P("Yazma izni istendi ancak aygıt / dosya sistemi / Windows politikası yazmayı engelliyor veya doğrulanamıyor.", "Write access was requested but the device / file system / Windows policy blocks writing or cannot be verified."),
            P("Koruma geçişi tamamlanamadı; birim güvenle kilitlenip yeniden bağlanamadı. Açık dosya/pencereleri kapatın. Zorla ayırma yapılmadı.", "Protection change could not be completed; the volume could not be safely locked and remounted. Close open files/windows. No forced dismount was done."),
            P("Windows genel USB yazma politikası açık; sürücü bazında yazma iznini engelleyebilir.", "The Windows global USB write policy is on; it may block per-drive write access."),
            P("Güvenilir listesi okunamadı; tüm yeni diskler korunur.", "Trusted list could not be read; all new disks are protected."),
            P("Disk sahiplik kaydı okunamadı; kilit kaldırma devre dışı.", "Disk ownership record could not be read; unlocking is disabled."),
            P("Birimlerin salt okunur durumları belirsiz veya birbiriyle farklı:", "Volume read-only states are uncertain or differ from each other:"),
            P("Bölüm var fakat dosya sistemi birimi doğrulanamadı.", "A partition exists but its file system volume could not be verified."),
            P("Disk birimleri güvenli yeniden bağlama için çözümlenemedi.", "Disk volumes could not be resolved for a safe remount."),
            P("Birim seçilen tek diske ait değil; yeniden bağlama iptal edildi.", "The volume does not belong to the selected disk alone; remount cancelled."),
            P("Politika başka bir uygulama tarafından değiştirilmiş; geri yükleme durduruldu.", "The policy was changed by another application; restore stopped."),
            P("Sistem / dahili / belirsiz diske işlem yapılmaz.", "No action is taken on a system / internal / uncertain disk."),
            P("İletişim kanalı çalışan WriteProtect servisine ait değil.", "The communication channel does not belong to the running WriteProtect service."),
            P("Disk özniteliği geri okuma doğrulaması başarısız.", "Disk attribute read-back verification failed."),
            P("Disk salt okunur özniteliği kaldırılamadı.", "Disk read-only attribute could not be cleared."),
            P("Dosya sistemi yazılabilirliği doğrulanamadı.", "File system writability could not be verified."),
            P("Disk/dosya sistemi kilidi geri yüklenemedi:", "Disk/file system lock could not be restored:"),
            P("Bazı disk kilitleri güvenle kaldırılamadı.", "Some disk locks could not be safely removed."),
            P("Disk kimliği değişti; sonraki tarama beklenecek.", "Disk identity changed; waiting for the next scan."),
            P("Açılan aygıt USB değil; işlem iptal edildi.", "The opened device is not USB; operation cancelled."),
            P("Bağlantı değişti. Sürücüyü yeniden seçin.", "Connection changed. Select the drive again."),
            P("USB bağlantı olaylarına kayıt başarısız.", "Registering for USB connection events failed."),
            P("İstenen disk durumu doğrulanamadı.", "The requested disk state could not be verified."),
            P("Servis iletişim kimliği doğrulanamadı.", "Service communication identity could not be verified."),
            P("Windows başlangıç kimliği okunamadı.", "Windows boot identity could not be read."),
            P("Windows başlangıcı doğrulanamadı.", "Windows startup could not be verified."),
            P("Güvenilir sürücü listesi geçersiz.", "Trusted drive list is invalid."),
            P("Servis yöneticisine erişilemiyor.", "Cannot access the service manager."),
            P("Önceki disk işlemleri henüz bitmedi.", "Previous disk operations have not finished yet."),
            P("Politika yedeği tamamlanmamış.", "Policy backup is incomplete."),
            P("Disk güvenlik denetimi başarısız.", "Disk safety check failed."),
            P("Bu işlem yönetici onayı gerektirir.", "This operation requires administrator approval."),
            P("Benzersiz disk kimliği gerekli.", "A unique disk identity is required."),
            P("WriteProtect servisi kurulu değil.", "The WriteProtect service is not installed."),
            P("Kernel filtresi doğrulanamadı.", "Kernel filter could not be verified."),
            P("Yazılabilirlik sorgusu:", "Writability query:"),
            P("Aygıt eksik yanıt döndürdü.", "The device returned an incomplete response."),
            P("Geçersiz ileti uzunluğu.", "Invalid message length."),
            P("Geçersiz filtre yanıtı.", "Invalid filter response."),
            P("Disk bağlantısı değişti.", "Disk connection changed."),
            P("Güven kaydı bulunamadı.", "Trust record not found."),
            P("Yazma izni doğrulanamadı.", "Write access could not be verified."),
            P("Kimlik doğrulanamadı.", "Identity could not be verified."),
            P("Filtre bağlantısı yok.", "No filter connection."),
            P("Filtre kararı değişti.", "Filter decision changed."),
            P("Yönetici yetkisi gerekli.", "Administrator rights required."),
            P("Önce servisi durdurun.", "Stop the service first."),
            P("Bağlantı değişti.", "Connection changed."),
            P("Geçersiz komut.", "Invalid command."),
            P("Birim açılamadı:", "Volume could not be opened:"),
            P("Sahiplik kaydı:", "Ownership record:"),
            P("Disk taraması:", "Disk scan:"),
            P("Günlük:", "Log:"),
            P("Servis başlatılıyor", "Service starting"),
            P("Sürücü bazında koruma; yeni bağlantılar varsayılan korumalı", "Per-drive protection; new connections are protected by default"),
        }.OrderByDescending(p => p.Key.Length).ToList();
        private static KeyValuePair<string, string> P(string tr, string en) { return new KeyValuePair<string, string>(tr, en); }
    }
}
