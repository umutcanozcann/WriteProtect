# WriteProtect 3.0.2

**Yükseltme öncesi** Açık işleri bitirin. 1.2 güven kayıtlarında Windows UniqueId alanı yoktur. Bu kayıtlar listede saklanır ancak yeniden “Güvenilir yap” seçilene kadar bağlı uygun USB diskler korumaya alınır. Manuel AÇ aynı Windows açılışında yeniden takma ve servis yeniden başlatma sonrasında da geçerlidir. KAPA ile açıkça kaldırılabilir.

**Kapsam** Koruma Windows disk ve dosya sistemi durumunun son doğrulamasını gösterir. Takılma anından itibaren yazmasız erişim, ham protokol engeli veya servis yokken yeni disk koruması garanti edilmez.

Windows 10/11 x64 ve .NET Framework 4.8 için sürücü bazında USB yazma koruması. Arka planda otomatik Windows servisi, oturumda sistem tepsisi arayüzü çalışır.

## Arayüz dili

Arayüz Türkçe ve İngilizce kullanılabilir. Kurulumda seçilen dil tüm kullanıcılar için varsayılan olur. Her kullanıcı pencere başlığındaki **🌐 English / 🌐 Türkçe** düğmesiyle ya da tepsi menüsündeki **Dil / Language** ile değiştirebilir. Seçim kullanıcı başına saklanır (`HKCU\Software\WriteProtect\Language`) ve yönetici onayı istemez. Servis günlüğü (`events.jsonl`) ve iç durum kodları Türkçe kalır. İngilizce kullanım kılavuzu: `USAGE.md`.

## Güncelleme denetimi

Tepsi uygulaması her açılışta (oturum açılışı dahil) ve sonra günde bir kez `github.com/umutcanozcann/WriteProtect` deposundaki son yayını denetler. Daha yeni sürüm varsa başlıkta **⬇ x.y.z sürümü var** düğmesi ve yeniliklerin yazdığı bir pencere çıkar; **GitHub'dan indir** sürüm sayfasını açar. Program kendiliğinden indirmez ve kurmaz. Elle denetim: tepsi menüsü → **Güncellemeleri denetle**. İstek yalnız GitHub'ın genel API'sine gider, kullanıcı ya da disk bilgisi gönderilmez. Ağa çıkmaması gereken bilgisayarda kapatmak için yönetici olarak `HKLM\SOFTWARE\WriteProtectGuard` altına `UpdateCheck` = 0 (DWORD) yazın.

## İstenen davranış

| İşlem | Mevcut bağlantı | Tekrar takıldığında / PC açıldığında |
|---|---|---|
| Yeni, güvenilir olmayan disk | Otomatik koruma AÇIK | Otomatik koruma AÇIK |
| Sürücü kartında Koruma KAPA | Süresiz yazma izni | Tekrar korumalı |
| Sürücü kartında Koruma AÇ | Yazma koruması | Güvenilir değilse korumalı |
| Güvenilir yap | Yazılabilir; kalıcı kayıt oluşturulur | Otomatik yazılabilir |
| Güveni kaldır | Kayıt silinir, hemen korumaya alınır | Korumalı |

Süreli izin yoktur. Bir disk için verilen yazma izni diğer disklerin korumasını değiştirmez. Güvenilir diskte elle AÇ kararı aynı Windows açılışı boyunca saklanır. Kalıcı olarak tekrar korumalı başlatmak için Güveni kaldır kullanılır.

## Kurulum ve kullanım

1. `WriteProtect-Setup.exe` dosyasını çalıştırın, dili seçin ve Windows UAC isteğini onaylayın. Alternatif olarak paketi bir klasöre çıkarıp `Kur.cmd` dosyasını çalıştırın.
2. Servis otomatik başlar. İlk kurulumda bağlı olan ve güvenilir kaydı bulunmayan uygun USB diskler de korumaya alınır.
3. Sürücünün kartındaki **Koruma AÇ**, **Koruma KAPA** veya **Güvenilir yap** düğmesini kullanın. Aynı işlemler tepsi simgesinin sağ tık menüsünde her disk için bulunur.
4. **Güvenilir sürücüler** penceresi bağlı olmayan disklerin kalıcı kaydını da kaldırır.

Kurulum: `%ProgramFiles%\WriteProtect`. Servis: `WriteProtectGuard`. Pencereyi kapatmak tepsiye küçültür; arayüzden çıkmak servisi durdurmaz. Ayar değişiklikleri yönetici UAC onayı ister. Ürün Windows **Uygulamalar** (Yüklü uygulamalar) listesinde görünür ve oradan kaldırılabilir.

Güvenilir kayıt `%ProgramData%\WriteProtectGuard\trusted.json` dosyasındadır. Bilgisayar ve servis yeniden başlatmalarında korunur. Normal diskin elle KAPA seçimi yalnızca mevcut servis/aygıt bağlantısı içindir; servis yeniden başlarsa yeniden korumalı başlar.

## Yeni USB kalkanı (deneme)

Başlangıçta kapalıdır; başlıktaki **🛡 USB kalkanı** düğmesinden açılır. Açıkken Windows, ilk kez takılan USB depolama aygıtına (HDD, SSD, flash bellek, kart okuyucu) sürücü kurmaz; disk oluşmaz ve diske disk komutu gitmez. Daha önce tanınan aygıtlar etkilenmez. Seri numarası olmayan bir aygıt başka USB portunda yeni sayılabilir.

- **Orijinal sürücüyle aç:** Disk kendi sürücüsüyle, tam hızda açılır ve sonraki takılışlarda da öyle kalır. Bu anda Windows, koruma devreye girmeden önce diske yazabilir; delil diskine izin vermeyin.
- **Salt okunur aç:** `usbipd-win` ve `usbip-win2` (`C:\Program Files\USBip`) kuruluysa disk "HopeTech Protected Device - …" adıyla açılır. Windows'un komutu diske iletilmez; diske yalnız programın kurduğu okuma ve tanıtma komutları gider. Daha yavaştır. Bileşik aygıtlar, çok yuvalı kart okuyucular ve yalnız UASP sunan diskler desteklenmez; engelli kalır.
- Servis durursa salt okunur disk kaybolur, yazılabilir hâle gelmez; yeni diskler engelli kalır.
- Kalkanı kapatmak ya da programı kaldırmak ilkeyi siler ve devralınan diskleri orijinal sürücüsüne döndürür. Bilgisayarda kurumun kendi aygıt kurma ilkesi varsa kalkan açılmaz.

Kalkan, Windows'un aygıt kurma kısıtlamasını kullanır (`USB\Class_08`). Yönetici yetkili bir program bu ayarı kaldırabilir. Donanımsal yazma engelleyicinin yerini tutmaz.

## Günlük kendini sınama

`usbip-win2` kuruluysa servis günde bir kez içeriği bellekte duran yepyeni bir sanal USB disk takar ve ona ulaşan komutları sayar. Gerçek disklere dokunulmaz. Sonuç ekranın ortasında gösterilir:

- **Sisteminiz güvenli:** Kalkan açık; diske hiçbir komut gitmedi ve salt okunur açılan ikinci diskte yazma reddedildi.
- **Yeni diskler ilk anda korunmuyor:** Kalkan kapalı; varsa Windows'un gönderdiği yazma sayısı yazılır.
- **Güvenlik testi başarısız / yapılamadı:** Sonuç güvenli sayılmaz.

Aynı pencereden kapatılabilir ya da **Şimdi test et** ile elle çalıştırılabilir. Son sonuç: `%ProgramData%\WriteProtectGuard\selftest.json`.

## "Sürücü kullanımda" uyarısı

Açık dosyası olan sürücü güvenle salt okunur bağlanamaz ve **KORUMA TAMAMLANMADI** görünür. Bu durumda disk kilitli, dosya sistemi hâlâ yazılabilir görünebilir; uyarı kalkana kadar o sürücüye veri yazmayın. Kendi diskinizse **Güvenilir yap**'a basın: yazılabilir olur ve uyarı kalkar. Salt okunur olmasını istiyorsanız **Koruma AÇ**'a basın; sürücü hâlâ kullanımdaysa zorla koruma için onay sorulur. Zorla koruma bekleyen veriyi diske yazar, açık dosyaları kapatır, sürücüyü kısa süre çevrimdışı alıp salt okunur geri bağlar.

## USB'yi çıkarma ve zorla çıkarma

Sürücü kartındaki **⏏ Çıkar** önce Windows'tan güvenli çıkarma ister; açık dosya varsa hiçbir şey kapatılmaz. Sürücü kullanımdaysa zorla çıkarma için onay sorulur (varsayılan yanıt Hayır); pencerede engelleyen programların adı ve PID'si yazar. Engelleyen **System** ise diskteki ağ paylaşımları olası neden olarak gösterilir. Tepsi menüsünde her disk için **USB'yi çıkar** ve **USB'yi zorla çıkar…** bulunur.

Zorla çıkarma önbelleği diske yazar, birimleri açık dosyalara rağmen ayırır, diski geçici olarak çevrimdışı alır ve aygıtı çıkarır (yeniden takınca normal açılır; çıkarılamazsa disk geri çevrimiçi yapılır). Diskte ağ paylaşımı varsa ona bağlı bilgisayarların erişimi de kesilir. Programlarda kaydedilmemiş değişiklikler kaybolur, süren kopyalama yarım kalır. Önbellek yazılamazsa ya da Windows aygıtı yine bırakmazsa işlem başarısız gösterilir; bu durumda fişi çekmeyin. Aynı USB aygıtında (ör. iki yuvalı kutu) başka disk varsa işlem yapılmaz. Sistem ve dahili diskler çıkarılamaz. Güven kaydı değişmez. Çıkarılan sürücüyü yeniden kullanmak için fişini çıkarıp takın.

## Sürücü kimliği ve kapsam

Kalıcı güven sürücü harfine veya disk numarasına göre tutulmaz. Windows UniqueId, seri numarası, model ve kapasite birlikte kontrol edilir; USB portu ve harf değişse de kayıt eşleşir. Seri numarası yetersizse kalıcı güven kapalıdır. Aynı kimliği bildiren birden çok disk birlikte bağlıysa otomatik güven uygulanmaz. Cihazın kimliğini değiştiren USB köprü/kutu değişimleri yeniden güven tanımlamayı gerektirebilir. Bu eşleştirme kriptografik cihaz kimliği doğrulaması değildir; 'güvenilir' yalnızca otomatik yazma izni tercihidir.

Kapsam USB toplu depolama aygıtlarıdır: flash bellek ve USB HDD/SSD. Dahili SATA/NVMe, önyükleme/sistem, sayfa dosyası ve uygulama/veri klasörünü taşıyan diskler değiştirilmez. USB dışı eSATA/Thunderbolt, RAID, ağ sürücüleri ve MTP telefonlar kapsam dışıdır. USB üzerinden çalışan Windows desteklenmez.

**Koruma KAPA / Güvenilir yap**, seçili diskteki yazılımsal salt okunur özniteliğini kaldırmayı açıkça talep eder; önceden bu öznitelik ayarlanmış disk için de geçerlidir. Donanımsal anahtar, kurum politikası, BitLocker veya aygıt hatası nedeniyle yazma açılamazsa başarısızlık gösterilir. Sadece takılan ve işlem seçilmeyen diskin mevcut kilidi kaldırılmaz.

## Teknik sınırlar

1.1 ve sonraki sürümler tüm USB'leri engelleyen global yazma politikasını etkinleştirmez; aksi halde güvenilir diske ayrı yazma izni verilemez. Önceden 1.0 kurulmuşsa yalnızca o sürümün yedeklediği politika değerleri bir defa geri yüklenir. Başka uygulama veya kurumun genel politikası aşılmaz; çakışma durum olarak gösterilir. Eski politika sürücüde önbelleğe alınmışsa yeniden bağlama/yeniden başlatma gerekebilir.

Servis Windows PnP aygıt bağlantı olaylarını dinler, ayrıca her taramadan sonra iki saniye bekleyerek yeniden tarar. `IOCTL_DISK_SET_DISK_ATTRIBUTES` ile geçici salt okunur özniteliği uygular; özniteliği ve `IOCTL_DISK_IS_WRITABLE` sonucunu geri okuyarak doğrular. İçerik dosyası yazmaz ve biçimlendirmez. Diski yalnız onayladığınız zorla çıkarma veya zorla koruma sırasında geçici olarak çevrimdışı alır.

**Yeni diske koruma servis aygıtı algıladıktan sonra uygulanır.** Bağlantı ile algılama/uygulama arasında yazılabilir bir aralık olabilir. Windows başlangıcında servis başlamadan önceki yazmalar, servis durmuşken takılan diskler ve her aygıtın davranışı için sıfır-yazma garantisi yoktur. Bu, donanımsal adli yazma engelleyici ya da kernel filtre sürücüsü değildir. Ekrandaki doğrulama yazma girişimi değil, işletim sistemi sorgusudur. Uçtan uca engelleme testi deneme amaçlı bir USB üzerinde ayrıca yapılmalıdır.

Servis durunca mevcut sürücü durumlarını değiştirmez. SCM, beklenmeyen kapanmada 5/5/10 saniyelik yeniden başlatma kurtarması uygular. Yeniden başlayan servis kalıcı güven listesini yükler. Arayüz 20 saniyeden eski doğrulamayı güncel olarak göstermez.

## Günlük, doğrulama ve kaldırma

Günlük `%ProgramData%\WriteProtectGuard\events.jsonl` (5 MiB + bir önceki dosya). Disk içerikleri kaydedilmez. Program ve ayar dosyalarına yalnızca SYSTEM/yönetici yazabilir. Bağlantı başına rastgele işlem kimliği kullanılır; eski listeden seçilen çıkarılmış disk yerine aynı numarayı alan diske komut uygulanmaz.

Durum kontrolü:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "$env:ProgramFiles\WriteProtect\Verify-Service.ps1"
```

Yönetici PowerShell'de gerçek servis çökme kurtarmasını sınamak için aynı komuta `-CrashRecovery` ekleyin. Test yalnızca WriteProtect sürecini sonlandırır; fiziksel diske dosya yazmaz. Normal diskte elle yazma izni açıkken önce bu izni kapatmanız gerekir; servis yeniden başlatılması bu izni sıfırlar.

Kaldırma (Windows **Uygulamalar** ya da `Kaldir.cmd`): servisi durdurur, uygulamanın kendi koyduğu bağlı disk kilitlerini kaldırır, güvenilir kayıtlarını ve başlangıç kaydını siler. Önceden kilitli olup kullanıcı tarafından açılmamış disklerin kilidi kaldırılmaz. Günlükler saklanır. Geri yükleme başarısızsa servis kaydı/yedekler silinmez.

`Uninstall.ps1 -KeepProtection` mevcut disk kilitlerini ve ayar kayıtlarını bırakır; yeni takılan diskleri koruyacak servis artık çalışmaz.

## Kaynaklar

- [Microsoft: Aygıt bağlantı bildirimleri](https://learn.microsoft.com/en-us/windows/win32/api/cfgmgr32/ns-cfgmgr32-cm_notify_filter)
- [Microsoft: Disk özniteliği ayarlama](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-ioctl_disk_set_disk_attributes)
- [Microsoft: Yazılabilirlik sorgusu](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-ioctl_disk_is_writable)
## 1.2: NTFS koruma düzeltmesi

Diskin salt okunur bayrağı tek başına yeterli kabul edilmez. Her bağlı dosya sistemi biriminde `GetVolumeInformation / FILE_READ_ONLY_VOLUME` da kontrol edilir. Fiziksel disk salt okunur olup NTFS hâlâ ReadWrite ise ekran **KORUMA TAMAMLANMADI** gösterir.

AÇ/KAPA geçişi için seçili diskin volume GUID yolları fiziksel disk uzantılarıyla eşleştirilir. Koruma açılırken bütün ilgili birimler önce `FSCTL_LOCK_VOLUME` ile güvenle kilitlenir, kilit altında dosya sistemleri ayrılır, ardından disk özniteliği ayarlanır. Kilitler bırakıldıktan sonra yeniden bağlanan dosya sistemleri sorgulanır. Kilit alınamazsa kendiliğinden zorla ayırma yapılmaz; açık dosyaları kapatın ya da sorulduğunda zorla korumayı onaylayın. Koruma açılırken disk seviyesindeki kısmi engel korunur; uygulama onu gizlice kapatıp bekleyen yazmaları tamamlamaz. Kilitleme, koruma geçişinden önceki önbelleğe alınmış yazmaları diske aktarabilir. Bu nedenle yöntem ilk andan itibaren sıfır-yazma garantisi değildir.

Koruma KAPA açık bir yazma iznidir: önce disk kilidi kaldırılır; dosya sistemi hâlâ salt okunursa güvenli yeniden bağlama uygulanır. Eski sürümden kalan disk salt okunur / NTFS yazılabilir uyumsuzluğunda bekleyen yazmalar güvenli kilidi de engelleyebilir. Böyle bir durumda yalnızca yazılmasına izin verdiğiniz diskte KAPA, ardından AÇ geçişi yapın; koruma tamamlanana kadar ekrandaki uyarıyı dikkate alın.

Bu kontrol dosya sisteminin durumunu doğrular. Uçtan uca deneme ayrı, yalnızca kullanıcının belirlediği deneme belleğinde yapılır.

- [Microsoft: Güvenli birim kilidi ve önbellek davranışı](https://learn.microsoft.com/en-us/windows/win32/api/winioctl/ni-winioctl-fsctl_lock_volume)
- [Microsoft: Dosya sistemi salt okunur bayrağı](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-getvolumeinformationw)
