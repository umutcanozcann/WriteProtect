# WriteProtect 3.0.2

Açılışta (`--tray`) ana pencere önce gösterilip sonra gizleniyordu; kullanıcı bildirimi üzerine 3.0.1'de ölçüldü (üç denemede 31, 0 ve 15 ms görünür). 3.0.2 pencereyi hiç göstermez. Kaldırma betiği, içeriği değiştirilmiş `WriteProtect` başlangıç kaydını da siler. Servis, kalkan ve geçit kodu 3.0.1 ile aynıdır. Aynı ölçümde 3.0.2 penceresi 8 açılışın 8'inde hiç görünmedi (`FlashWatch`); 131 test geçti. Gerçek oturum açılışında ve değiştirilmiş başlangıç kaydıyla kaldırma henüz denenmedi.

## WriteProtect 3.0.1

Eklenen: Yeni USB kalkanı (`src/Shield.cs`), salt okunur USB geçidi (`src/UsbMsc.cs`), günlük kendini sınama ve yenilik pencereleri (`src/ShieldUi.cs`). C# testlerinde geçit, arkasında bilerek yazılabilir bir sahte diskle 256 komutun hepsine karşı sınandı; hiçbiri diske yazmadı. Aynı yöntemin Python denemesi gerçek bir SanDisk bellekte çalıştı: 46.156 komut gitti, hepsi okuma/tanıtma; içerik değişmedi. Canlı deneme (Windows 11, 24.12.2026 22:09, `lab/usbip-msc/ShieldLive.cs`, yalnız sanal diskler):

| Durum | Sonuç |
|---|---|
| Kalkan kapalı, günlük test (önceki NTFS imajla) | 196 komut, 42 yazma: KORUMASIZ |
| Kalkan açık, günlük test | 0 komut; salt okunur diskte yazma reddedildi: GÜVENLİ |
| Kalkan açık, yeni disk | Engellendi, yaklaşık 1 sn sonra salt okunur açıldı; 102 komut, 0 yazma |
| Orijinal sürücüyle aç | USBSTOR ile açıldı; Windows 45 yazma gönderdi |
| Kalkan kapatma | İlke kaldırıldı |

Günlük testin disk imajı artık program tarafından üretilir (`Shield.TestImage`: boş FAT16, önyükleme kodu yok); Windows'un biçimlendirdiği gömülü imaj kaldırıldı. Üretilen imaj salt okunur bağlandı: Windows FAT olarak tanıdı, `chkdsk` sorun bulmadı. Bu imajla, kesin derlemede (24.12.2026 22:32): kurulu serviste kalkan açıkken günlük test GÜVENLİ (0 komut, salt okunur diskte 1 yazma reddi); kalkansız yeni diske 9 sn içinde 96 komut, 18 yazma ulaştı, ilki ilk 250 ms içinde.

Gerçek disk (SanDisk Cruzer Blade 16 GB, kurulu servis, kalkan açık, 24.12.2026 22:16-22:20):

- Fiziksel takılışta Windows sürücü kurmadı; yaklaşık 1,2 sn sonra salt okunur açıldı.
- Dosya sistemini atlayan 16 SCSI yazma komutunun (WRITE 6/10/12/16, WRITE+VERIFY, WRITE SAME 10/16, UNMAP, MODE SELECT) hepsi geçit tarafından 7/27 ile reddedildi (`lab/usbip-msc/raw_write.ps1`). Ham WriteFile çağrısını Windows reddetti.
- 200 dosya ve ilk 512 MB + son 64 MB, denemeden önceki SHA-256 değerleriyle aynı. Diskin ortası karşılaştırılmadı.
- Servis yeniden başlatılıp disk baştan bağlandığında ilk 10 sn: Windows'tan 247 komut geldi, hiçbiri yazma değildi; diske 242 okuma/tanıtma komutu gitti.
- Sıralı okuma 26-28 MB/s; doğrudan 31 MB/s.

Çok yuvalı okuyucu, UASP disk, 4K sektör ve 2 TB üstü disk denenmedi.

## WriteProtect 1.4.6

23.12.2026'da WD Elements 2620 (X:) güvenilir listesindeyken bilgisayar açılışında korumada kaldı: ilk tarama sırasında birim BitLocker ile kilitliydi, dosya sistemi doğrulanamadı ve servis o bağlantı için kalıcı koruma kararı verdi; kilit açıldıktan sonra karar değişmedi. 1.4.6: yazma izni olan diskte tek engel BitLocker kilidiyse (FVE_E_LOCKED_VOLUME) durum "KİLİT AÇILMASI BEKLENİYOR" olur, kalıcı karar verilmez ve kilit açılınca sonraki tarama yeniden doğrular. Güvenilmeyen diskler ve diğer doğrulama hataları eskisi gibi korunur. Sahte depolamayla sınandı. **Gerçek BitLocker diskle açılış henüz denenmedi.**

## WriteProtect 1.4.5

Uygulama ve kurulum exe'sine simge eklendi (`assets/app.ico`); önceki sürümlerde exe içinde simge olmadığı için görev çubuğunda görünmüyordu. Servis mantığı 1.4.4 ile aynıdır.

## WriteProtect 1.4.4

1.4.3 Türkçe Windows'ta kuruldu. Orada açılışta kullanımda olan üç USB disk "KORUMA TAMAMLANMADI" durumunda kaldı ve servis, başka bir disk sorunluyken hiçbir diske izin vermediği için Güvenilir yap / Koruma KAPA da reddedildi. 1.4.4: izin yalnız genel hatalarda (politika, güven kaydı, sahiplik, tarama) engellenir; kullanımdaki diske onayla zorla koruma (`onforce`) eklendi. Sahte depolamayla sınandı. **Zorla koruma gerçek diskte henüz denenmedi.**

## WriteProtect 1.4.3

1.3.1–1.4.2 kurulumu, Windows bölge biçimi Türkçe olan bilgisayarda "Geçersiz paket manifesti" ile duruyordu: `Install.ps1` dosya adlarını harf duyarsız eşleştiriyordu ve tr-TR kültüründe büyük I harfi `[A-Za-z]` ile eşleşmiyordu. Eşleştirme harf duyarlı yapıldı; `Test.ps1` manifest denetimini ve C# testlerini artık hem tr-TR hem en-US kültüründe çalıştırır.

## WriteProtect 1.4.2

1.4.1 denemesinde güvenli çıkarma isteği yavaş yanıt veren WD Elements 2667'de 54 saniye sürdü; 30 saniyelik kanal sınırı aşıldığı için arayüz "Servis bağlı değil" gösterdi. 1.4.2 çıkarmayı servis kilidi dışında arka planda yürütür, istemci sonucu sorar; bu sırada öteki disklerin koruması sürer. 1.4.2 ile WD Elements 2667 (E:) kullanımdayken zorla çıkarıldı (22.12.2026 19:34:20–19:34:50); aygıt CM_PROB_HELD_FOR_EJECT durumuna geçti, öteki disk etkilenmedi. Yeniden takma sonrası durum henüz denenmedi.

## WriteProtect 1.4.1

1.4.0 gerçek bir USB diskte (WD Elements 2667) denendi: güvenli çıkarma, disk kullanımda olduğu için doğru biçimde reddedildi; zorla çıkarma iki kez başarısız oldu. Windows olay 225: Explorer ve System (PID 4) birimi tutuyordu. 1.4.1 zorla çıkarmada diski kalıcı olmayan biçimde çevrimdışı alır, çıkaramazsa geri çevrimiçi yapar. **Bu düzeltme gerçek diskte henüz denenmedi.**

## WriteProtect 1.4.0

Eklenen: USB'yi güvenli ve zorla çıkarma (`src/UsbEject.cs`, `eject` / `ejectforce` komutları), pakette `LICENSE`. Komut yetkisi, hedef seçimi, kullanımda / hata ayrımı ve güven kaydının korunması sahte depolamayla sınandı. Gerçek disklerde yalnız USB aygıtı eşleştirmesi salt okunur çalıştırıldı. **Gerçek bir USB sürücüsünde güvenli ya da zorla çıkarma henüz denenmedi.**

## WriteProtect 1.3.1

1.3.1, 1.3 servis mantığını değiştirmez. Eklenenler: Türkçe/İngilizce arayüz (`src/Lang.cs`, kullanıcı başına dil seçimi), İngilizce kılavuz `USAGE.md`, tek dosyalı kurulum exe'si `WriteProtect-1.3.1-Setup.exe`, Windows "Uygulamalar" kaldırma kaydı, `Install.ps1 -Language/-Quiet` ve `Uninstall.ps1 -Quiet`. Kayıt defterinde değer yokken hata veren okumalar düzeltildi. Açılışta ve günde bir GitHub sürüm denetimi (`src/UpdateCheck.cs`): yalnız haber verir, indirmez/kurmaz; `UpdateCheck` = 0 ile kapanır. Ayrıştırma 5 testle sınandı; canlı istek henüz yayın olmayan depoda hatasız 'yeni sürüm yok' döndü.

Doğrulanan: Release ve KERNEL_GATE derlemesi, 83 C# testi (dil ve güncelleme testleri dahil; gerçek disk/kayıt değişikliği yok), PowerShell ayrıştırması, kurulum exe'sindeki gömülü dosyaların `dist` ile SHA-256 eşliği, iki dilde arayüz ve kurulum penceresi görüntüsü. Kurulum exe'si, yeni `Install.ps1` / `Uninstall.ps1` ve "Uygulamalar" kaldırma kaydı gerçek kurulumda çalıştırılmadı. Kurulum exe'si imzasızdır.

## WriteProtect 1.3

Servis izin geçişleri, güven kimliği ve arayüz testleri simülasyonla sınanır. 1.3 için gerçek disk, açılış, ilk komut veya çekirdek testi yapılmadı. Aşağıdaki eski kayıtlar yalnızca belirtilen sürüm içindir.

## WriteProtect 1.2 doğrulaması — 19.09.2026

## Düzeltilen sorun

1.1 sürümünde G: Teclast CoolFlash için fiziksel disk salt okunur görünürken bağlı NTFS dosya sistemi ReadWrite durumundaydı. Kullanıcının izin verdiği başlangıç testinde dosya oluşturulabildi; veriyi diske aktarma Win32 19 (ERROR_WRITE_PROTECT) ile başarısız oldu. Bu, yalnızca fiziksel disk bayrağından koruma sonucu çıkarmanın yetersizliğini gösterdi. Kanıtlar: `artifacts/g-ntfs-write-before.json`, `artifacts/g-ntfs-service-before.json`.

1.2, disk ve dosya sistemi durumunu birlikte doğrular. Gerekli geçişlerde seçili diskin bütün birimlerini güvenle kilitler, kilit altında ayırır, disk özniteliğini değiştirir; kilitler bırakılınca yeniden bağlanan birimleri sorgular. Açık dosya varsa zorla ayırmaz ve tamamlanmamış korumayı başarılı göstermez. Koruma açılırken mevcut disk kilidini gizlice kaldırmaz. Eski uyumsuz durumda bekleyen NTFS yazmaları güvenli kilidi engellediği için kullanıcı tarafından test için izin verilen G: üzerinde açık KAPA → AÇ geçişi uygulandı.

## Canlı G: / NTFS testi — 21:04 (UTC+3)

Test yalnızca izin verilen Teclast CoolFlash G: üzerinde, aygıt arabirimi ve sürücü eşlemesi doğrulanarak yapıldı. Kullanıcı dosyaları kullanılmadı; benzersiz isimli test dosyaları oluşturuldu.

- KAPA: fiziksel disk ve NTFS yazılabilir. 32 ve 65.536 bayt yazma, WriteThrough / Flush(true) ve içerik karşılaştırmalı geri okuma başarılı.
- AÇ: fiziksel disk salt okunur, fiziksel yazılabilirlik false, NTFS salt okunur.
- Yeni dosya oluşturma: iki boyutta da dosya oluşmadan Win32 19 ile engellendi.
- Mevcut test dosyasına yazma: Win32 19 ile engellendi.
- Test dosyasını yeniden adlandırma ve silme: Win32 19 ile engellendi.
- KAPA sonrası yalnızca testin oluşturduğu dosyalar silindi. Temizlik doğrulandı ve G: yeniden korumaya alındı.
- Bağımsız `fsutil fsinfo volumeinfo G:` sonucu: NTFS / Is ReadOnly.

Deneme betiği: `tests/Live-G-NTFS.ps1`. Makineye özgü hedef doğrulaması içerir, genel kullanıcı testi olarak dağıtılmaz. Tam sonuç: `artifacts/g-ntfs-live-1.2.json`; failure=null ve tüm kontroller başarılı.

## Kurulu sürüm ve diğer sürücüler

- Kurulu uygulama 1.2.0.0. Kurulu EXE, Release EXE ve dağıtım EXE SHA-256 değerleri aynı: `2b4cbd22092e1a49f14b6cbd8686288296a52539f22ce3cbde6b9de660481c1d`.
- WriteProtectGuard Running / Auto. Doğrulanmış servis yanıtında Healthy=true, iki kalıcı güven kaydı, genel politika çakışması yok.
- ADATA SE800 F: ve WD Elements 2667 E: güvenilir ve yazılabilir kaldı. Bu disklerde yazma veya yeniden bağlama testi yapılmadı.
- Güvenilir kayıt dosyasının önce/sonra SHA-256 değeri değişmedi: `75b14a76d199f928b47a7750a13e559eab4fab9e299bbbdc26fdef13ff4e5a9f`.
- PNY sistem diski C:/D: kapsam dışında kaldı.
- Son durum: `artifacts/g-ntfs-service-after.json`. 1.2 arayüzü gerçek servisle açılıp `artifacts/ui-smoke-1.2.png` görüntüsünden incelendi; G: için NTFS / Salt okunur gösteriyor.
- Kurulum yükseltmesi canlı çalıştırıldı. Önceki sürecin kapanmasını bekleme, meşgul EXE kopyasını sınırlı yeniden deneme ve hata halinde mevcut servisi yeniden başlatma eklendi. Doğrulama betikleri EXE dosyasını kilitlemeden bellekten yüklüyor.

## Otomatik kontroller

- Debug ve Release derlemeleri başarılı; C# 5 / .NET Framework 4.8 / x64.
- `Test.ps1`: 64 kontrol geçti. Fiziksel disk ve politika değişiklikleri bu testlerde sahte arka uçlarla sınandı.
- Yeni regresyonlar: disk salt okunur / dosya sistemi yazılabilir uyuşmazlığında yanlış başarı verilmemesi, mevcut disk kilidinin dosya sistemiyle birlikte düzeltilmesi, KAPA sonrası dosya sistemi kilidinin doğrulanması ve belirsiz dosya sisteminin korumalı sayılmaması.
- Mevcut kontroller: sürücü bazında süresiz AÇ/KAPA, yeni bağlantıda koruma, eski bağlantı kimliğinin reddi, disk numarası yeniden kullanımı, hızlı PnP kaldırma olayı, kalıcı güven kaydı, belirsiz/çakışan kimlikte koruma, gerçek yerel dosya saklama, kimlik doğrulamalı named pipe, zaman aşımı/bozuk ileti/sahte sunucu reddi, gerçek PnP kaydı ve WinForms seçim/düğme davranışı.
- PowerShell betikleri ayrıştırma kontrolünden geçti.

## Doğrulamanın sınırları

Canlı uçtan uca sonuç bu bilgisayardaki Teclast NTFS belleğine aittir. Bu turda FAT32/exFAT, diğer donanımlar, temiz bilgisayara kurulum, Windows yeniden başlatması, fiziksel çıkarıp takma/port değişimi, kaldırma ve zorla servis sonlandırma kurtarması sınanmadı. Model testleri bu canlı testlerin yerine geçmez.

Yeni aygıt servis tarafından algılandıktan sonra korunur. Algılama öncesi, servis başlamadan önce ve servis kesintisinde sıfır-yazma garantisi yoktur. Güvenli birim kilidi geçiş öncesi bekleyen yazmaları aktarabilir. Bu uygulama donanımsal adli yazma engelleyici veya kernel filtre sürücüsü değildir.

## 2.0 çekirdek laboratuvar adayı — 21.09.2026

- Microsoft imzalı NuGet WDK 10.0.26100.6584, sistem SDK 10.0.26100.0 ve MSVC 14.44 kullanıldı. Paket imzaları `dotnet nuget verify --all` ile doğrulandı; WDK proje altına çıkarıldı, sisteme kurulmadı.
- Salt okunur SCSI CDB/queue ve depolama özellik sorgusu izin listesi: **3.930 kontrol, 0 hata**.
- x64 Native Debug ve Release SYS derlemeleri başarılı. Release derlemesi `/analyze`, `/W4`, `/WX`, `/GS`, CFG, NX ve integrity-check seçenekleriyle geçti.
- Extension INF yalnızca imkânsız `USBSTOR\WPG_LAB_PLACEHOLDER_DO_NOT_INSTALL` kimliğini hedefliyor; sınıf filtresi kayıt değeri ve function-driver kaydı yok. `infverif /v`: geçerli, uyarı/hata yok.
- Ayrı gereksinim ve kod kalitesi incelemelerinde bulunan queue SRB, özellik sorgusu, SRB hata durumu, INF hizmet rolü ve build provenansı eksikleri düzeltildi.
- Mevcut WriteProtect 1.2 servisi, tray, `dist` paketi ve disk güven kayıtları bu adayla değiştirilmedi. SYS imzasızdır; yüklenmedi.
- `tests/kernel/cases.json` içindeki 26 gerçek kernel/fiziksel vaka **NOT_RUN** durumundadır. Bu bilgisayarda Hyper-V etkin olsa da hazırlanmış VM yok; ayrı test bilgisayarı yok. İlk-I/O, filtre eksikliği halinde fail-closed, BOT/UASP, Secure Boot/HVCI ve fiziksel capture henüz kanıtlanmadı. Aday bu nedenle üretime hazır veya garantili olarak işaretlenmez.
