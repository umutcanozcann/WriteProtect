using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WriteProtect
{
    public class WindowsStorage : IStorage
    {
        public List<DiskInfo> Enumerate()
        {
            Dictionary<int, List<string>> letters = new Dictionary<int, List<string>>();
            Dictionary<int, List<string>> volumePaths = new Dictionary<int, List<string>>();
            HashSet<string> critical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string location in new[] { Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), AppDomain.CurrentDomain.BaseDirectory })
                critical.Add(System.IO.Path.GetPathRoot(location).TrimEnd('\\'));
            using (ManagementObjectSearcher search = new ManagementObjectSearcher("SELECT Name FROM Win32_PageFileUsage"))
            using (ManagementObjectCollection records = search.Get())
                foreach (ManagementObject row in records) using (row) { critical.Add(System.IO.Path.GetPathRoot(Convert.ToString(row["Name"])).TrimEnd('\\')); }
            using (ManagementObjectSearcher search = Query("SELECT DiskNumber,DriveLetter,AccessPaths FROM MSFT_Partition"))
            using (ManagementObjectCollection records = search.Get())
                foreach (ManagementObject row in records) using (row)
                {
                    int number = Convert.ToInt32(row["DiskNumber"]);
                    if (!volumePaths.ContainsKey(number)) volumePaths[number] = new List<string>();
                    string[] paths = row["AccessPaths"] as string[];
                    if (paths != null) volumePaths[number].AddRange(paths.Where(p => p.StartsWith(@"\\?\Volume{", StringComparison.OrdinalIgnoreCase) && p.EndsWith(@"}\")));
                    string letter = Convert.ToString(row["DriveLetter"]);
                    if (letter.Length > 0 && char.IsLetter(letter[0]))
                    { if (!letters.ContainsKey(number)) letters[number] = new List<string>(); letters[number].Add(letter + ":"); }
                }
            List<DiskInfo> result = new List<DiskInfo>();
            using (ManagementObjectSearcher search = Query("SELECT Number,FriendlyName,SerialNumber,UniqueId,Path,Size,BusType,IsBoot,IsSystem,IsReadOnly FROM MSFT_Disk"))
            using (ManagementObjectCollection records = search.Get())
                foreach (ManagementObject row in records) using (row)
                {
                    int n = Convert.ToInt32(row["Number"]);
                    List<string> volumes = letters.ContainsKey(n) ? letters[n] : new List<string>();
                    result.Add(new DiskInfo { Number = n, Name = Convert.ToString(row["FriendlyName"]).Trim(), Serial = Convert.ToString(row["SerialNumber"]).Trim(),
                        UniqueId = Convert.ToString(row["UniqueId"]), Path = Convert.ToString(row["Path"]), Size = Convert.ToUInt64(row["Size"]),
                        BusType = Convert.ToInt32(row["BusType"]), SafetyKnown = row["IsBoot"] != null && row["IsSystem"] != null,
                        IsBoot = Convert.ToBoolean(row["IsBoot"]), IsSystem = Convert.ToBoolean(row["IsSystem"]), ReadOnly = Convert.ToBoolean(row["IsReadOnly"]),
                        Volumes = string.Join(", ", volumes), CriticalVolume = volumes.Any(critical.Contains), HasPartitions = volumePaths.ContainsKey(n),
                        VolumePaths = volumePaths.ContainsKey(n) ? volumePaths[n].Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>() });
                }
#if KERNEL_GATE
            foreach (var disk in result.Where(d => d.Eligible))
            {
                try
                {
                    using (var handle = Open(disk, true))
                        disk.KernelSession = KernelGate.Query(handle, null).Session.ToString("N");
                }
                catch (Exception ex) { disk.FileSystemError = ex.Message; }
            }
#endif
            return result.OrderBy(d => d.Number).ToList();
        }
        private static ManagementObjectSearcher Query(string query)
        {
            return new ManagementObjectSearcher(new ManagementScope(@"\\.\root\Microsoft\Windows\Storage"), new ObjectQuery(query), new EnumerationOptions { Timeout = TimeSpan.FromSeconds(8), ReturnImmediately = false });
        }
        public static string BootId()
        {
            using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT LastBootUpTime FROM Win32_OperatingSystem"))
            using (ManagementObjectCollection rows = s.Get())
                foreach (ManagementObject r in rows) using (r) { return Convert.ToString(r["LastBootUpTime"]); }
            throw new IOException("Windows başlangıç kimliği okunamadı.");
        }
        public void Probe(DiskInfo disk)
        {
#if KERNEL_GATE
            using (var handle = Open(disk, true))
            {
                var state = KernelGate.Query(handle, disk.KernelSession);
                disk.KernelBlocked = state.Writable ? false : state.Pending == 0 ? (bool?)true : null;
                if (disk.DesiredReadOnly) { ProbeFileSystems(disk); return; }
            }
#endif
            using (SafeFileHandle handle = Open(disk, false))
            {
                byte[] data = Ioctl(handle, 0x700f0, null, 16);
                disk.ReadOnly = (BitConverter.ToUInt64(data, 8) & 2) != 0;
                uint returned;
                if (DeviceIoControl(handle, 0x70024, null, 0, null, 0, out returned, IntPtr.Zero)) disk.Writable = true;
                else
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 19) disk.Writable = false;
                    else { disk.Writable = null; throw new Win32Exception(error, "Yazılabilirlik sorgusu: " + new Win32Exception(error).Message); }
                }
            }
            ProbeFileSystems(disk);
        }
        private static void ProbeFileSystems(DiskInfo disk)
        {
            disk.VolumeStates = new List<VolumeState>(); disk.FileSystemError = null; disk.WaitingUnlock = false;
            foreach (string path in disk.VolumePaths ?? new List<string>())
            {
                VolumeState state = new VolumeState { Path = path };
                uint serial, maximum, flags; StringBuilder fs = new StringBuilder(64);
                if (GetVolumeInformation(path, null, 0, out serial, out maximum, out flags, fs, (uint)fs.Capacity))
                { state.FileSystem = fs.ToString(); state.ReadOnly = (flags & 0x80000) != 0; }
                else
                {
                    int error = Marshal.GetLastWin32Error();
                    state.Locked = error == unchecked((int)0x80310000); // FVE_E_LOCKED_VOLUME
                    state.Error = new Win32Exception(error).Message;
                }
                disk.VolumeStates.Add(state);
            }
            disk.WaitingUnlock = disk.VolumeStates.Any(v => v.Locked) && disk.VolumeStates.All(v => v.Locked || v.ReadOnly == false);
            if (disk.VolumeStates.Count == 0)
            {
                disk.FileSystemReadOnly = disk.HasPartitions ? (bool?)null : disk.ReadOnly;
                if (disk.HasPartitions) disk.FileSystemError = "Bölüm var fakat dosya sistemi birimi doğrulanamadı.";
            }
            else if (disk.VolumeStates.All(v => v.ReadOnly == true)) disk.FileSystemReadOnly = true;
            else if (disk.VolumeStates.All(v => v.ReadOnly == false)) disk.FileSystemReadOnly = false;
            else { disk.FileSystemReadOnly = null; disk.FileSystemError = "Birimlerin salt okunur durumları belirsiz veya birbiriyle farklı: " + string.Join("; ", disk.VolumeStates.Where(v => v.Error != null).Select(v => v.Error)); }
        }
        public void SetReadOnly(DiskInfo disk, bool value)
        {
#if KERNEL_GATE
            using (var handle = Open(disk, true))
                KernelGate.Set(handle, disk.KernelSession, value);
#else
            if (!disk.Eligible) throw new InvalidOperationException("Sistem / dahili / belirsiz diske işlem yapılmaz.");
            using (SafeFileHandle handle = Open(disk, true))
            {
                List<SafeFileHandle> locked = new List<SafeFileHandle>();
                try
                {
                    // OFF is an explicit write authorization. Clear the disk layer first so an
                    // already-RW NTFS mount can flush its old cache; ON never takes this shortcut.
                    if (!value)
                    {
                        SetAttribute(handle, false); disk.ReadOnly = false; ProbeFileSystems(disk);
                        if (disk.FileSystemReadOnly == false) return;
                    }
                    if (disk.HasPartitions && (disk.VolumePaths == null || disk.VolumePaths.Count == 0)) throw new IOException("Disk birimleri güvenli yeniden bağlama için çözümlenemedi.");
                    foreach (string path in disk.VolumePaths ?? new List<string>())
                    {
                        SafeFileHandle volume = CreateFile(path.TrimEnd('\\'), 0xc0000000U, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                        if (volume.IsInvalid) { int error = Marshal.GetLastWin32Error(); volume.Dispose(); throw new Win32Exception(error, "Birim açılamadı: " + path); }
                        try
                        {
                            // A volume must resolve exclusively to the selected physical disk.
                            byte[] extents = Ioctl(volume, 0x560000, null, 32);
                            if (BitConverter.ToUInt32(extents, 0) != 1 || BitConverter.ToInt32(extents, 8) != disk.Number) throw new IOException("Birim seçilen tek diske ait değil; yeniden bağlama iptal edildi.");
                            // Never force a dismount. Lock fails if any file is open and flushes prior cached writes.
                            Ioctl(volume, 0x90018, null, 0);
                            locked.Add(volume);
                        }
                        catch { volume.Dispose(); throw; }
                    }
                    // Finish filesystem metadata/cache work while locks exclude all other users,
                    // BEFORE setting disk RO. Otherwise NTFS dismount itself can fail with ERROR_WRITE_PROTECT.
                    foreach (SafeFileHandle volume in locked) Ioctl(volume, 0x90020, null, 0);
                    SetAttribute(handle, value);
                }
                catch (Exception ex)
                {
                    // Retain physical protection as a partial safeguard, but never claim full protection.
                    // Do not clear read-only behind the user's back to flush a stale NTFS cache.
                    if (value) { try { SetAttribute(handle, true); } catch { } }
                    Win32Exception native = ex as Win32Exception;
                    if (native != null && (native.NativeErrorCode == 5 || native.NativeErrorCode == 32 || native.NativeErrorCode == 33))
                        throw new DriveInUseException("Sürücü kullanımda olduğu için koruma geçişi tamamlanamadı.");
                    throw new IOException("Koruma geçişi tamamlanamadı; birim güvenle kilitlenip yeniden bağlanamadı. Açık dosya/pencereleri kapatın. Zorla ayırma yapılmadı. " + ex.Message, ex);
                }
                finally
                {
                    foreach (SafeFileHandle volume in locked)
                    { uint returned; DeviceIoControl(volume, 0x9001c, null, 0, null, 0, out returned, IntPtr.Zero); volume.Dispose(); }
                }
            }
#endif
        }
        // Güvenli: yalnız Windows'tan ister; açık dosya varsa Windows reddeder ve hiçbir şey kapatılmaz.
        // Zorla: önbellek diske yazılır, birimler açık dosyalara rağmen ayrılır, sonra yeniden istenir.
        public void Eject(DiskInfo disk, bool force)
        {
            using (Open(disk, false)) { } // kimlik ve USB veri yolu denetimi
            string device = UsbEject.ResolveDevice(disk.Path); DateTime started = DateTime.UtcNow.AddMilliseconds(-50);
            string veto = null, offlineError = null; bool offline = false, ejected = false;
            System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                for (int attempt = 0; attempt < (force ? 3 : 1) && clock.Elapsed < TimeSpan.FromSeconds(90); attempt++)
                {
                    if (attempt > 0) System.Threading.Thread.Sleep(400);
                    if (force && !offline)
                    {
                        ForceDismount(disk);
                        // Ayrılan birimi Explorer ya da ağ paylaşımı hemen yeniden açar ve çıkarmayı engeller.
                        // Diski çevrimdışı almak birimi tümüyle kaldırır. Kalıcı değildir: yeniden takınca çevrimiçi gelir.
                        try { using (SafeFileHandle handle = Open(disk, true)) SetOffline(handle, true); offline = true; WaitVolumesGone(disk); }
                        catch (Exception ex) { offlineError = " Çevrimdışı: " + ex.Message; } // çıkarılabilir ortamda desteklenmeyebilir
                    }
                    if (!UsbEject.Request(disk.Path, out veto)) continue;
                    ejected = true;
                    for (int wait = 0; wait < 30 && UsbEject.IsPresent(disk.Path); wait++) System.Threading.Thread.Sleep(100);
                    if (UsbEject.IsPresent(disk.Path)) throw new IOException("Çıkarma istendi ancak aygıt hâlâ bağlı görünüyor. Fişi çekmeyin.");
                    return;
                }
            }
            finally
            {
                // Çıkarılamadıysa disk çevrimdışı bırakılmaz.
                if (offline && !ejected)
                    try { using (SafeFileHandle handle = Open(disk, true)) SetOffline(handle, false); }
                    catch (Exception ex) { offlineError += " Disk yeniden çevrimiçi yapılamadı: " + ex.Message; }
            }
            throw new DriveInUseException((force ? "Zorla çıkarma da başarısız oldu; Windows aygıtı bırakmıyor. Fişi çekmeyin." : "Sürücü kullanımda; açık dosya veya pencere var.") + " " + veto + offlineError) { Blockers = Blockers.Find(device, started, disk.Volumes) };
        }
        // Yalnız kullanıcı onayıyla: bekleyen veri yazılır, birim açık dosyalara rağmen ayrılır, disk salt okunur geri bağlanır.
        // Çevrimdışı adımı, ayrılan birimin başka programlarca yazılabilir olarak yeniden bağlanmasını önler.
        public void ForceReadOnly(DiskInfo disk)
        {
#if KERNEL_GATE
            SetReadOnly(disk, true);
#else
            string last = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                if (attempt > 0) System.Threading.Thread.Sleep(500);
                bool offline = false;
                using (SafeFileHandle handle = Open(disk, true))
                {
                    try
                    {
                        // Yarım korumada disk kilitli, dosya sistemi yazılabilirdir; önbellek ancak kilit açılınca yazılabilir.
                        SetAttribute(handle, false); disk.Writable = true;
                        ForceDismount(disk);
                        try { SetOffline(handle, true); offline = true; WaitVolumesGone(disk); }
                        catch (Exception ex) { last = "Çevrimdışı: " + ex.Message; } // çıkarılabilir ortamda desteklenmeyebilir
                    }
                    finally
                    {
                        try { SetAttribute(handle, true); }
                        finally { if (offline) SetOffline(handle, false); }
                    }
                }
                for (int wait = 0; wait < 50; wait++)
                {
                    ProbeFileSystems(disk);
                    if (disk.VolumeStates.All(v => v.Error == null)) break;
                    System.Threading.Thread.Sleep(100);
                }
                if (disk.FileSystemReadOnly == true) return;
            }
            throw new DriveInUseException("Zorla koruma da tamamlanamadı; bu sürücüye veri yazmayın. " + last);
#endif
        }
        private static void SetOffline(SafeFileHandle handle, bool value)
        {
            // SET_DISK_ATTRIBUTES, Persist = FALSE, yalnız OFFLINE (1) biti; salt okunur biti değişmez.
            byte[] input = new byte[40]; Buffer.BlockCopy(BitConverter.GetBytes(40U), 0, input, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(value ? 1UL : 0UL), 0, input, 8, 8);
            Buffer.BlockCopy(BitConverter.GetBytes(1UL), 0, input, 16, 8);
            Ioctl(handle, 0x7c0f4, input, 0);
            byte[] check = Ioctl(handle, 0x700f0, null, 16);
            if (((BitConverter.ToUInt64(check, 8) & 1) != 0) != value) throw new IOException("Disk özniteliği geri okuma doğrulaması başarısız.");
        }
        private static void WaitVolumesGone(DiskInfo disk)
        {
            for (int wait = 0; wait < 30; wait++)
            {
                bool any = false;
                foreach (string path in disk.VolumePaths ?? new List<string>())
                    using (SafeFileHandle volume = CreateFile(path.TrimEnd('\\'), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) any |= !volume.IsInvalid;
                if (!any) return;
                System.Threading.Thread.Sleep(100);
            }
        }
        private static void ForceDismount(DiskInfo disk)
        {
            if (disk.HasPartitions && (disk.VolumePaths == null || disk.VolumePaths.Count == 0)) throw new IOException("Disk birimleri çözümlenemedi; zorla işlem yapılmadı.");
            foreach (string path in disk.VolumePaths ?? new List<string>())
                using (SafeFileHandle volume = CreateFile(path.TrimEnd('\\'), 0xc0000000U, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (volume.IsInvalid) { int error = Marshal.GetLastWin32Error(); throw new Win32Exception(error, "Birim açılamadı: " + path); }
                    byte[] extents = Ioctl(volume, 0x560000, null, 32);
                    if (BitConverter.ToUInt32(extents, 0) != 1 || BitConverter.ToInt32(extents, 8) != disk.Number) throw new IOException("Birim seçilen tek diske ait değil; zorla işlem yapılmadı.");
                    // Salt okunur diskte yazılacak önbellek yoktur; yazılabilir diskte yazılamayan veri varken birim ayrılmaz.
                    if (!FlushFileBuffers(volume) && disk.Writable != false)
                    { int error = Marshal.GetLastWin32Error(); throw new Win32Exception(error, "Önbellek diske yazılamadı; zorla işlem durduruldu: " + new Win32Exception(error).Message); }
                    uint returned; DeviceIoControl(volume, 0x90018, null, 0, null, 0, out returned, IntPtr.Zero); // kilit alınabilirse alınır
                    Ioctl(volume, 0x90020, null, 0); // FSCTL_DISMOUNT_VOLUME: açık tanıtıcılar geçersiz olur
                }
        }
        private static void SetAttribute(SafeFileHandle handle, bool value)
        {
            byte[] input = new byte[40]; Buffer.BlockCopy(BitConverter.GetBytes(40U), 0, input, 0, 4);
            // Persist = FALSE. Only read-only changes; offline and other attributes are untouched.
            Buffer.BlockCopy(BitConverter.GetBytes(value ? 2UL : 0UL), 0, input, 8, 8);
            Buffer.BlockCopy(BitConverter.GetBytes(2UL), 0, input, 16, 8);
            Ioctl(handle, 0x7c0f4, input, 0);
            byte[] check = Ioctl(handle, 0x700f0, null, 16);
            if (((BitConverter.ToUInt64(check, 8) & 2) != 0) != value) throw new IOException("Disk özniteliği geri okuma doğrulaması başarısız.");
        }
        private static SafeFileHandle Open(DiskInfo disk, bool write)
        {
            // Open the stable device interface, never a reused PhysicalDriveN path.
            if (!disk.Eligible) throw new InvalidOperationException("Disk güvenlik denetimi başarısız.");
            SafeFileHandle handle = CreateFile(disk.Path, write ? 0xc0000000U : 0x80000000U, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (handle.IsInvalid) { int e = Marshal.GetLastWin32Error(); handle.Dispose(); throw new Win32Exception(e); }
            try
            {
                byte[] descriptor = Ioctl(handle, 0x2d1400, new byte[12], 1024);
                if (BitConverter.ToInt32(descriptor, 28) != 7) throw new IOException("Açılan aygıt USB değil; işlem iptal edildi.");
                byte[] identity = Ioctl(handle, 0x2d1080, null, 12);
                if (BitConverter.ToInt32(identity, 4) != disk.Number) throw new IOException("Disk kimliği değişti; sonraki tarama beklenecek.");
                return handle;
            }
            catch { handle.Dispose(); throw; }
        }
        private static byte[] Ioctl(SafeFileHandle handle, uint code, byte[] input, int outputLength)
        {
            byte[] output = outputLength > 0 ? new byte[outputLength] : null;
            uint returned;
            if (!DeviceIoControl(handle, code, input, input == null ? 0U : (uint)input.Length, output, (uint)outputLength, out returned, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            int minimum = code == 0x2d1400 ? 36 : outputLength;
            if (returned < minimum) throw new IOException("Aygıt eksik yanıt döndürdü.");
            return output;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetVolumeInformation(string root, StringBuilder label, uint labelLength, out uint serial, out uint maximumComponentLength, out uint flags, StringBuilder fileSystem, uint fileSystemLength);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FlushFileBuffers(SafeFileHandle handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] input, uint inputLength, byte[] output, uint outputLength, out uint returned, IntPtr overlapped);
    }
    public class WindowsPolicy : IPolicy
    {
        public static readonly string BackupPath = @"SOFTWARE\" + GuardService.Id + @"\PolicyBackup";
        private static readonly string[] Paths = { @"SYSTEM\CurrentControlSet\Control\StorageDevicePolicies", @"SOFTWARE\Policies\Microsoft\Windows\RemovableStorageDevices\{53f5630d-b6bf-11d0-94f2-00a0c91efb8b}" };
        private static readonly string[] Names = { "WriteProtect", "Deny_Write" };
        public void Restore()
        {
            // Only migrate a policy backup actually created by v1.0. Never disable unrelated policy.
            using (RegistryKey backup = Registry.LocalMachine.OpenSubKey(BackupPath, true))
            {
                if (backup == null) return;
                if (Convert.ToInt32(backup.GetValue("MigratedToPerDevice", 0)) == 1) return;
                if (Convert.ToInt32(backup.GetValue("Ready", 0)) != 1) throw new IOException("Politika yedeği tamamlanmamış.");
                for (int i = 0; i < Paths.Length; i++)
                {
                    using (RegistryKey key = Registry.LocalMachine.CreateSubKey(Paths[i]))
                    {
                        // Preserve a third party's new nonstandard value rather than destroying it.
                        object current = key.GetValue(Names[i]);
                        int original = Convert.ToInt32(backup.GetValue("Value" + i));
                        bool existed = Convert.ToInt32(backup.GetValue("Exists" + i)) == 1;
                        if (current != null && !Equals(current, 1) && !Equals(current, original))
                            throw new IOException("Politika başka bir uygulama tarafından değiştirilmiş; geri yükleme durduruldu.");
                        if (existed) { if (!Equals(current, original)) key.SetValue(Names[i], original, RegistryValueKind.DWord); }
                        else if (current != null) key.DeleteValue(Names[i], false);
                        key.Flush();
                    }
                }
                backup.SetValue("MigratedToPerDevice", 1, RegistryValueKind.DWord); backup.Flush();
            }
        }
        public bool IsEnabled()
        {
            for (int i = 0; i < Paths.Length; i++)
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(Paths[i]))
                    if (key != null && Equals(key.GetValue(Names[i]), 1)) return true;
            return false;
        }
    }
    public static class Audit
    {
        public static readonly string DirectoryPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), GuardService.Id);
        private static readonly object Gate = new object();
        public static void Write(string kind, string message)
        {
            lock (Gate)
            {
                string path = System.IO.Path.Combine(DirectoryPath, "events.jsonl");
                if (File.Exists(path) && new FileInfo(path).Length > 5 * 1024 * 1024)
                { string old = path + ".1"; if (File.Exists(old)) File.Delete(old); File.Move(path, old); }
                File.AppendAllText(path, Json.Encode(new { utc = DateTime.UtcNow.ToString("o"), kind = kind, message = message }) + Environment.NewLine, Encoding.UTF8);
            }
        }
    }
}
