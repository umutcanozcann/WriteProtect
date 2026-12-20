using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Concurrent;
using System.Web.Script.Serialization;

namespace WriteProtect
{
    public class DiskInfo
    {
        public int Number { get; set; }
        public string Name { get; set; }
        public string Serial { get; set; }
        public string UniqueId { get; set; }
        public string KernelSession { get; set; }
        public bool? KernelBlocked { get; set; }
        public string Path { get; set; }
        public string Volumes { get; set; }
        public ulong Size { get; set; }
        public int BusType { get; set; }
        public bool SafetyKnown { get; set; }
        public bool IsBoot { get; set; }
        public bool IsSystem { get; set; }
        public bool CriticalVolume { get; set; }
        public bool ReadOnly { get; set; }
        public bool? Writable { get; set; }
        public List<string> VolumePaths { get; set; }
        public bool HasPartitions { get; set; }
        public bool? FileSystemReadOnly { get; set; }
        public string FileSystemError { get; set; }
        public List<VolumeState> VolumeStates { get; set; }
        public string State { get; set; }
        public string Error { get; set; }
        public string CommandId { get; set; }
        public bool Trusted { get; set; }
        public bool CanTrust { get; set; }
        public bool DesiredReadOnly { get; set; }
        public string TrustId
        {
            get
            {
                string serial = (Serial ?? "").Trim().ToUpperInvariant();
                if (serial.Length < 4 || serial == "UNKNOWN" || serial == "NONE" || serial == "DEFAULT STRING" || serial.All(c => c == '0' || c == ' ' || c == '-')) return null;
                string input = (Name ?? "").Trim().ToUpperInvariant() + "\n" + serial + "\n" + Size.ToString(System.Globalization.CultureInfo.InvariantCulture);
                using (SHA256 hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(input))).Replace("-", "").ToLowerInvariant();
            }
        }
        public string Key { get { return Path + "|" + UniqueId + "|" + Serial + "|" + Size + (KernelSession == null ? "" : "|" + KernelSession); } }
        public bool Eligible { get { return BusType == 7 && SafetyKnown && !IsBoot && !IsSystem && !CriticalVolume && !string.IsNullOrWhiteSpace(Path) && Size > 0; } }
    }
    public class VolumeState
    {
        public string Path { get; set; }
        public string FileSystem { get; set; }
        public bool? ReadOnly { get; set; }
        public string Error { get; set; }
    }
    public class Status
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        public bool PolicyEnabled { get; set; }
        public bool Healthy { get; set; }
        public bool Diagnostic { get; set; }
        public string UpdatedUtc { get; set; }
        public string Error { get; set; }
        public List<DiskInfo> Disks { get; set; }
        public List<TrustedDevice> TrustedDevices { get; set; }
    }
    public interface IStorage
    {
        List<DiskInfo> Enumerate();
        void Probe(DiskInfo disk);
        void SetReadOnly(DiskInfo disk, bool value);
    }
    public interface IPolicy
    {
        void Restore();
        bool IsEnabled();
    }
    public class TrustedDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Serial { get; set; }
        public ulong Size { get; set; }
        public string UniqueId { get; set; }
        public string ProtectedBoot { get; set; }
        public string AddedUtc { get; set; }
    }
    public interface ITrustedStore
    {
        List<TrustedDevice> Load();
        void Save(List<TrustedDevice> devices);
    }
    public class TrustedStore : ITrustedStore
    {
        public class Record { public int Version { get; set; } public List<TrustedDevice> Devices { get; set; } }
        private readonly string path;
        public TrustedStore(string path) { this.path = path; }
        public List<TrustedDevice> Load()
        {
            if (!File.Exists(path)) return new List<TrustedDevice>();
            Record data = Json.Decode<Record>(File.ReadAllText(path));
            if (data == null || data.Version != 1 || data.Devices == null || data.Devices.Any(d => d == null || d.Id == null || d.Id.Length != 64 || d.Id.Any(c => !Uri.IsHexDigit(c))) || data.Devices.Select(d => d.Id).Distinct().Count() != data.Devices.Count)
                throw new InvalidDataException("Güvenilir sürücü listesi geçersiz.");
            return data.Devices;
        }
        public void Save(List<TrustedDevice> devices) { Json.SaveAtomic(path, new Record { Version = 1, Devices = devices }); }
    }
    public interface IOwnership
    {
        HashSet<string> Load();
        void Save(HashSet<string> keys);
    }
    public static class Json
    {
        public static string Encode(object data) { return new JavaScriptSerializer().Serialize(data); }
        public static T Decode<T>(string data) { return new JavaScriptSerializer().Deserialize<T>(data); }
        public static void SaveAtomic(string path, object data)
        {
            string temp = path + ".new";
            byte[] bytes = Encoding.UTF8.GetBytes(Encode(data));
            using (FileStream f = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            { f.Write(bytes, 0, bytes.Length); f.Flush(true); }
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }
    public class Journal : IOwnership
    {
        public class Record { public string Boot { get; set; } public List<string> Keys { get; set; } }
        private readonly string path;
        private readonly string boot;
        public Journal(string path, string boot) { this.path = path; this.boot = boot; }
        public HashSet<string> Load()
        {
            if (!File.Exists(path)) return new HashSet<string>();
            Record record = Json.Decode<Record>(File.ReadAllText(path));
            if (record == null || record.Keys == null) throw new InvalidDataException("Disk sahiplik kaydı okunamadı; kilit kaldırma devre dışı.");
            return record.Boot == boot ? new HashSet<string>(record.Keys) : new HashSet<string>();
        }
        public void Save(HashSet<string> keys)
        {
            Json.SaveAtomic(path, new Record { Boot = boot, Keys = keys.ToList() });
        }
    }
    public class Engine
    {
        private readonly object gate = new object();
        private readonly IStorage storage;
        private readonly IPolicy policy;
        private readonly IOwnership journal;
        private readonly ITrustedStore trustedStore;
        private readonly Action<string, string> log;
        private readonly Func<DateTime> now;
        private HashSet<string> owned;
        private List<TrustedDevice> trusted;
        private readonly string trustError;
        private bool policyPrepared;
        private class Connection { public string Id = Guid.NewGuid().ToString("N"); public string Path; public bool? Override; }
        private readonly Dictionary<string, Connection> connections = new Dictionary<string, Connection>();
        private readonly ConcurrentQueue<string> removed = new ConcurrentQueue<string>();
        private Status status = new Status { Ok = true, Healthy = false, Message = "Servis başlatılıyor", Disks = new List<DiskInfo>(), TrustedDevices = new List<TrustedDevice>() };
        private string lastSummary;
        private readonly string boot;
        private string journalError;
        private void RecordOwnership(HashSet<string> keys, List<string> errors)
        {
            try { journal.Save(keys); owned = keys; }
            catch (Exception ex) { errors.Add("Sahiplik kaydı: " + ex.Message); }
        }
        private void SetHold(DiskInfo disk, string value)
        {
            var next = Json.Decode<List<TrustedDevice>>(Json.Encode(trusted));
            var record = next.FirstOrDefault(t => t.Id == disk.TrustId && t.UniqueId == disk.UniqueId);
            if (record == null || record.ProtectedBoot == value) return;
            record.ProtectedBoot = value;
            SaveTrust(next);
        }
        public Engine(IStorage storage, IPolicy policy, IOwnership journal, ITrustedStore trustedStore, Action<string, string> log, Func<DateTime> now, string bootId)
        {
            this.storage = storage; this.policy = policy; this.journal = journal; this.log = log; this.now = now;
            if (string.IsNullOrWhiteSpace(bootId)) throw new IOException("Windows başlangıcı doğrulanamadı.");
            boot = bootId;
            try { owned = journal.Load(); }
            catch (Exception ex) { owned = new HashSet<string>(); journalError = ex.Message; }
            this.trustedStore = trustedStore;
            try { trusted = trustedStore.Load(); }
            catch (Exception ex) { trusted = new List<TrustedDevice>(); trustError = "Güvenilir listesi okunamadı; tüm yeni diskler korunur. " + ex.Message; }
        }
        public void NotifyRemoved(string path) { if (!string.IsNullOrEmpty(path)) removed.Enqueue(path); }
        public Status Snapshot() { lock (gate) { return Json.Decode<Status>(Json.Encode(status)); } }
        public Status Command(string command, bool admin)
        {
            lock (gate)
            {
                if (command == "status") return Snapshot();
                if (!admin) return new Status { Ok = false, Message = "Bu işlem yönetici onayı gerektirir." };
                string[] parts = (command ?? "").Split(':');
                if (parts.Length != 2 || !new[] { "on", "off", "trust", "untrust", "forget" }.Contains(parts[0])) return Failure("Geçersiz komut.");
                string verb = parts[0], token = parts[1];
                bool grant = verb == "off" || verb == "trust";
                Connection pending = null;
                List<TrustedDevice> previousRules = null;
                try
                {
                    Tick();
                    if (verb == "forget")
                    {
                        if (!trusted.Any(d => d.Id == token)) return Failure("Güven kaydı bulunamadı.");
                        SaveTrust(trusted.Where(d => d.Id != token).ToList());
                        foreach (var item in status.Disks.Where(d => d.TrustId == token && connections.ContainsKey(d.Key)))
                            connections[item.Key].Override = true;
                    }
                    else
                    {
                        var disk = status.Disks.FirstOrDefault(d => d.CommandId == token && d.Eligible);
                        if (disk == null || !connections.TryGetValue(disk.Key, out pending))
                            return Failure("Bağlantı değişti. Sürücüyü yeniden seçin.");
                        if (grant && (!status.Healthy || status.PolicyEnabled || trustError != null || journalError != null || !removed.IsEmpty))
                            return Failure("Yazma izni doğrulanamadı.");
                        if (verb == "trust" && !disk.CanTrust) return Failure("Benzersiz disk kimliği gerekli.");
                        if (verb == "trust")
                        {
                            // Persist a blocked rule before touching the disk. A failed save cannot unlock it.
                            var staged = trusted.Where(d => d.Id != disk.TrustId).ToList();
                            staged.Add(new TrustedDevice { Id = disk.TrustId, UniqueId = disk.UniqueId, Name = disk.Name, Serial = disk.Serial, Size = disk.Size, AddedUtc = now().ToString("o"), ProtectedBoot = "*" });
                            var previous = trusted;
                            SaveTrust(staged);
                            previousRules = previous;
                        }
                        pending.Override = !grant;
                        if (disk.Trusted && !grant) SetHold(disk, boot);
                        if (verb == "untrust") SaveTrust(trusted.Where(d => d.Id != disk.TrustId).ToList());
                    }
                    log("command", command);
                    Tick();
                    var current = status.Disks.FirstOrDefault(d => d.CommandId == token);
                    if (verb != "forget" && (current == null || current.Error != null ||
                        current.State != (grant ? "KORUMA KAPALI" : "KORUMA AÇIK")))
                        throw new IOException("İstenen disk durumu doğrulanamadı. " + status.Error);
                    if (grant)
                    {
                        if (!removed.IsEmpty || !status.Healthy) throw new IOException("Yazma izni iptal edildi. " + status.Error);
                        if (verb == "trust")
                        {
                            if (!current.Trusted) throw new IOException("Kimlik doğrulanamadı.");
                            SetHold(current, null);
                            pending.Override = null;
                        }
                        else if (current.Trusted) SetHold(current, null);
                        status.TrustedDevices = trusted;
                    }
                    return Snapshot();
                }
                catch (Exception ex)
                {
                    if (previousRules != null)
                    {
                        try { SaveTrust(previousRules); }
                        catch (Exception restore) { journalError = restore.Message; }
                    }
                    if (pending != null)
                    {
                        pending.Override = true;
                        Tick();
                    }
                    return Failure(ex.Message + " " + status.Error);
                }
            }
        }
        private static Status Failure(string message) { return new Status { Ok = false, Message = message }; }
        private void SaveTrust(List<TrustedDevice> next)
        {
            if (trustError != null) throw new IOException(trustError);
            trustedStore.Save(next); trusted = next;
        }
        public void Tick()
        {
            lock (gate)
            {
                List<DiskInfo> disks = new List<DiskInfo>();
                List<string> errors = new List<string>();
                bool policyEnabled = false;
                if (trustError != null) errors.Add(trustError);
                if (journalError != null) errors.Add(journalError);
                try
                {
                    if (!policyPrepared) { policy.Restore(); policyPrepared = true; }
                    policyEnabled = policy.IsEnabled();
                    if (policyEnabled) errors.Add("Windows genel USB yazma politikası açık; sürücü bazında yazma iznini engelleyebilir.");
                }
                catch (Exception ex) { errors.Add("Politika: " + ex.Message); }
                try
                {
                    bool denyGrants = errors.Count != 0;
                    disks = storage.Enumerate();
                    string removedPath;
                    while (removed.TryDequeue(out removedPath))
                        foreach (string key in connections.Where(pair => string.Equals(pair.Value.Path, removedPath, StringComparison.OrdinalIgnoreCase)).Select(pair => pair.Key).ToList()) connections.Remove(key);
                    HashSet<string> present = new HashSet<string>(disks.Select(d => d.Key));
                    foreach (string key in connections.Keys.Where(key => !present.Contains(key)).ToList()) connections.Remove(key);
                    HashSet<string> remaining = new HashSet<string>(owned.Where(present.Contains));
                    if (!remaining.SetEquals(owned)) RecordOwnership(remaining, errors);
                    if (errors.Count > 0) denyGrants = true;
                    foreach (DiskInfo disk in disks)
                    {
                        disk.Error = null; disk.CommandId = null; disk.Trusted = false; disk.CanTrust = false;
                        if (!disk.Eligible) { connections.Remove(disk.Key); disk.State = "KAPSAM DIŞI"; continue; }
                        Connection connection;
                        if (!connections.TryGetValue(disk.Key, out connection)) { connection = new Connection { Path = disk.Path }; connections.Add(disk.Key, connection); }
                        disk.CommandId = connection.Id;
#if KERNEL_GATE
                        if (string.IsNullOrEmpty(disk.KernelSession))
                        {
                            disk.CommandId = null;
                            disk.State = "FİLTRE DOĞRULANAMADI";
                            disk.Error = disk.FileSystemError;
                            errors.Add("Disk " + disk.Number + ": " + disk.Error);
                            continue;
                        }
#endif
                        disk.CanTrust = disk.TrustId != null && !string.IsNullOrWhiteSpace(disk.UniqueId)
                            && disks.Count(d => d.TrustId == disk.TrustId) == 1
                            && disks.Count(d => string.Equals(d.UniqueId, disk.UniqueId, StringComparison.OrdinalIgnoreCase)) == 1;
                        var rule = disk.CanTrust ? trusted.FirstOrDefault(t => t.Id == disk.TrustId && t.UniqueId == disk.UniqueId) : null;
                        if (rule != null && rule.ProtectedBoot == "*" && connection.Override != false) rule = null;
                        disk.Trusted = rule != null;
                        disk.DesiredReadOnly = denyGrants || (connection.Override ?? (rule == null || rule.ProtectedBoot == "*" || rule.ProtectedBoot == boot));
                        try
                        {
#if KERNEL_GATE
                            if (disk.DesiredReadOnly)
                                storage.SetReadOnly(disk, true);
                            if (!disk.DesiredReadOnly)
                            {
                                if (!removed.IsEmpty) throw new IOException("Bağlantı değişti.");
                                storage.SetReadOnly(disk, false);
                            }
                            storage.Probe(disk);
                            if (disk.KernelBlocked != disk.DesiredReadOnly)
                                throw new IOException("Kernel filtresi doğrulanamadı.");
                            if (!disk.DesiredReadOnly && (disk.ReadOnly || disk.Writable != true ||
                                disk.FileSystemReadOnly != false || !removed.IsEmpty))
                                throw new IOException("Dosya sistemi yazılabilirliği doğrulanamadı.");
#else
                            storage.Probe(disk);
                            if (disk.DesiredReadOnly && (!disk.ReadOnly || disk.FileSystemReadOnly != true))
                            {
                                // Persist ownership BEFORE mutation so crash recovery can safely release our own lock.
                                if (!disk.ReadOnly) { HashSet<string> next = new HashSet<string>(owned); next.Add(disk.Key); RecordOwnership(next, errors); }
                                storage.SetReadOnly(disk, true);
                                storage.Probe(disk);
                            }
                            else if (!disk.DesiredReadOnly)
                            {
                                // A per-device OFF or saved trusted rule explicitly authorizes clearing software read-only.
                                if (!removed.IsEmpty) throw new IOException("Bağlantı değişti.");
                                if (disk.ReadOnly || disk.FileSystemReadOnly != false) { storage.SetReadOnly(disk, false); storage.Probe(disk); }
                                if (disk.ReadOnly) throw new IOException("Disk salt okunur özniteliği kaldırılamadı.");
                                
                            }
                            if (disk.DesiredReadOnly && (!disk.ReadOnly || disk.Writable != false || disk.FileSystemReadOnly != true))
                                throw new IOException("Koruma tamamlanmadı: fiziksel disk VE bağlı dosya sistemleri salt okunur olarak doğrulanmalı. " + disk.FileSystemError);
                            if (!disk.DesiredReadOnly && (!removed.IsEmpty || disk.Writable != true || disk.FileSystemReadOnly != false || policyEnabled)) throw new IOException("Yazma izni istendi ancak aygıt / dosya sistemi / Windows politikası yazmayı engelliyor veya doğrulanamıyor.");
                            if (!disk.DesiredReadOnly && owned.Contains(disk.Key))
                            {
                                var next = new HashSet<string>(owned);
                                next.Remove(disk.Key);
                                journal.Save(next);
                                owned = next;
                            }
#endif
                            disk.State = disk.DesiredReadOnly ? "KORUMA AÇIK" : "KORUMA KAPALI";
                        }
                        catch (Exception ex)
                        {
                            disk.Error = ex.Message;
                            disk.State = "KORUMA TAMAMLANMADI";
                            if (!disk.DesiredReadOnly)
                            {
                                connection.Override = true;
                                disk.DesiredReadOnly = true;
                                try
                                {
                                    storage.SetReadOnly(disk, true);
                                    storage.Probe(disk);
#if KERNEL_GATE
                                    if (disk.KernelBlocked == true)
#else
                                    if (disk.ReadOnly && disk.Writable == false && disk.FileSystemReadOnly == true)
#endif
                                        disk.State = "KORUMA AÇIK";
                                }
                                catch (Exception rollback) { disk.Error += " Geri alma: " + rollback.Message; }
                            }
                            errors.Add("Disk " + disk.Number + ": " + disk.Error);
                        }
                    }
                }
                catch (Exception ex) { connections.Clear(); errors.Add("Disk taraması: " + ex.Message); }
                status = new Status { Ok = true, PolicyEnabled = policyEnabled, Healthy = errors.Count == 0, UpdatedUtc = now().ToString("o"),
                    Error = string.Join(" | ", errors), Disks = disks, TrustedDevices = trusted,
                    Message = "Sürücü bazında koruma; yeni bağlantılar varsayılan korumalı" };
                string summary = policyEnabled + "|" + status.Error + "|" + string.Join(";", disks.Select(d => d.Number + ":" + d.State + ":" + d.Trusted));
                if (summary != lastSummary)
                {
                    try { log("state", summary); lastSummary = summary; }
                    catch (Exception ex) { status.Healthy = false; status.Error += " Günlük: " + ex.Message; }
                }
            }
        }
        public void RestoreForUninstall()
        {
            lock (gate)
            {
                if (journalError != null) throw new IOException(journalError);
                policy.Restore();
                List<DiskInfo> disks = storage.Enumerate();
#if KERNEL_GATE
                foreach (DiskInfo disk in disks.Where(d => d.Eligible))
                    storage.SetReadOnly(disk, true);
#else
                foreach (DiskInfo disk in disks.Where(d => d.Eligible && owned.Contains(d.Key)))
                {
                    storage.SetReadOnly(disk, false); storage.Probe(disk);
                    if (disk.ReadOnly || disk.FileSystemReadOnly != false) throw new IOException("Disk/dosya sistemi kilidi geri yüklenemedi: " + disk.Number);
                    HashSet<string> next = new HashSet<string>(owned); next.Remove(disk.Key); journal.Save(next); owned = next;
                }
                HashSet<string> remaining = new HashSet<string>(owned.Where(key => disks.Any(d => d.Key == key)));
                journal.Save(remaining); owned = remaining;
                if (owned.Count != 0) throw new IOException("Bazı disk kilitleri güvenle kaldırılamadı.");
#endif
            }
        }
    }
}
