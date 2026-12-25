# WriteProtect 3.0.2

## Türkçe

**3.0.2 düzeltmeleri**
- Bilgisayar açılırken WriteProtect penceresi artık bir an görünüp kaybolmaz; program doğrudan saat yanındaki simgeyle başlar. Simgeye çift tıklayınca pencere açılır.
- Program kaldırılırken elle değiştirilmiş başlangıç kaydı da silinir.

3.0.1 ile gelenler:

**Yeni USB kalkanı (deneme, başlangıçta kapalı)**
- Yeni takılan USB diski Windows hiç açmaz; siz karar verene kadar diske hiçbir komut gitmez. Harici HDD ve SSD, flash bellek ve kart okuyucular kapsamdadır.
- Daha önce tanınan diskler ve sizin seçtikleriniz orijinal sürücüsüyle, tam hızda çalışır.
- Salt okunur açma: usbipd-win ve usbip-win2 kuruluysa yeni disk "HopeTech Protected Device - …" adıyla salt okunur açılır. Yazma komutları diske iletilmez.
- Açmak için: başlıktaki "USB kalkanı" düğmesi.

**Her gün kendini sınama**
- Günde bir kez yepyeni bir sanal USB disk takar, ona ulaşan komutları sayar ve sonucu ekranın ortasında gösterir.
- Kalkan kapalıysa bunu açıkça söyler; yalnız test geçerse "Sisteminiz güvenli" yazar. usbip-win2 kurulu olmalıdır.

**Güncelleme penceresi**
- GitHub'da yeni sürüm varsa program açılırken nelerin değiştiğini gösterir. Yeni sürüm ilk açıldığında da bu notlar görünür.

**Düzeltme**
- Güvenilir diskin birimi açılışta BitLocker ile kilitliyse disk artık kalıcı olarak korumada kalmaz; kilit açılınca yeniden doğrulanır.

**Bilinmesi gerekenler**
- Donanımsal adli yazma engelleyicinin yerini tutmaz. Delil disklerinde donanımsal olanı kullanın.
- Kalkan yalnız Windows 11'de denendi. Çok yuvalı kart okuyucular ve bileşik USB aygıtlar salt okunur açılamaz; engelli kalır.
- Salt okunur açılan disk daha yavaş çalışır.

## English

**Fixes in 3.0.2**
- The WriteProtect window no longer flashes for a moment at Windows startup; the program starts directly as the icon next to the clock. Double-click the icon to open the window.
- Uninstalling also removes a startup entry that was changed by hand.

Introduced in 3.0.1:

**New USB shield (experimental, off by default)**
- Windows does not open a newly connected USB disk at all; no command reaches it until you decide. External HDDs and SSDs, flash drives and card readers are covered.
- Disks already known to the computer, and the ones you choose, use their original driver at full speed.
- Read-only opening: if usbipd-win and usbip-win2 are installed, a new disk opens read-only as "HopeTech Protected Device - …". Write commands are never passed to the disk.
- To turn it on, use the "USB shield" button in the header.

**Daily self test**
- Once a day it connects a brand-new virtual USB disk, counts the commands that reach it and shows the result in the middle of the screen.
- If the shield is off it says so; "Your system is safe" appears only when the test passes. usbip-win2 must be installed.

**Update window**
- If GitHub has a newer version, the program shows what changed when it starts. The same notes appear when a new version is opened for the first time.

**Fix**
- If a trusted disk's volume is locked by BitLocker at startup, the disk no longer stays protected permanently; it is verified again once unlocked.

**Good to know**
- This does not replace a hardware forensic write blocker. Use a hardware one for evidence disks.
- The shield was tested on Windows 11 only. Multi-slot card readers and composite USB devices cannot be opened read-only; they stay blocked.
- A disk opened read-only runs slower.
