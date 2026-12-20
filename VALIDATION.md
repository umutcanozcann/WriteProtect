# WriteProtect 1.3.1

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
