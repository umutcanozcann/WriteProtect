using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace WriteProtect
{
    public class ShieldDevice
    {
        public string Id { get; set; }
        public string InstanceId { get; set; }
        public string Name { get; set; }
        public string State { get; set; } // ENGELLENDİ, AÇILIYOR, SALT OKUNUR, HATA
        public string Error { get; set; }
        public long Refused { get; set; }
    }
    public class SelfTestResult
    {
        public string Utc { get; set; }
        public string Outcome { get; set; } // GÜVENLİ, KORUMASIZ, YAPILAMADI
        public bool ShieldOn { get; set; }
        public int Commands { get; set; }
        public int Writes { get; set; }
        public bool GateTested { get; set; }
        public int GateRefused { get; set; }
        public string Error { get; set; }
    }
    public class ShieldInfo
    {
        public bool Enabled { get; set; }
        public bool Auto { get; set; }
        public bool DailyTest { get; set; }
        public bool CanOpen { get; set; }
        public bool CanTest { get; set; }
        public bool Busy { get; set; }
        public bool Testing { get; set; }
        public string Error { get; set; }
        public List<ShieldDevice> Devices { get; set; }
        public SelfTestResult Test { get; set; }
    }

    // Aygıt ağacı (Configuration Manager) için küçük, yalnız gereken işlemler.
    public static class DevNodes
    {
        public class Node { public string Id; public uint Problem; public string Service; public string Compatible; public string Name; }
        public static Node Get(string id)
        {
            uint node; if (CM_Locate_DevNode(out node, id, 0) != 0) return null;
            uint status, problem; if (CM_Get_DevNode_Status(out status, out problem, node, 0) != 0) return null;
            DevKey desc = new DevKey { Id = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), Pid = 4 };
            uint type, size = 1024; byte[] data = new byte[size];
            string name = CM_Get_DevNode_Property(node, ref desc, out type, data, ref size, 0) == 0 && type == 0x12 ? Text(data, size) : null;
            return new Node { Id = id, Problem = (status & 0x400) != 0 ? problem : 0, Service = Registry(node, 5), Compatible = Registry(node, 3) ?? "", Name = name };
        }
        public static List<string> List(string enumerator, bool present)
        {
            uint flags = 1u | (present ? 0x100u : 0u), size;
            if (CM_Get_Device_ID_List_Size(out size, enumerator, flags) != 0) throw new IOException("USB aygıtları listelenemedi.");
            char[] buffer = new char[size]; if (CM_Get_Device_ID_List(enumerator, buffer, size, flags) != 0) throw new IOException("USB aygıtları listelenemedi.");
            return new string(buffer).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }
        public static string Child(string id)
        {
            uint node, child; if (CM_Locate_DevNode(out node, id, 0) != 0 || CM_Get_Child(out child, node, 0) != 0) return null;
            StringBuilder text = new StringBuilder(512); return CM_Get_Device_ID(child, text, 512, 0) == 0 ? text.ToString() : null;
        }
        // Yalnız Aygıt Yöneticisi'nde görünen ad; aygıta yazmaz.
        public static void SetFriendlyName(string id, string name)
        {
            uint node; if (id == null || CM_Locate_DevNode(out node, id, 0) != 0) return;
            DevKey key = new DevKey { Id = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Pid = 14 }; byte[] data = Encoding.Unicode.GetBytes(name + "\0");
            CM_Set_DevNode_Property(node, ref key, 0x12, data, (uint)data.Length, 0);
        }
        private static string Text(byte[] data, uint size) { return Encoding.Unicode.GetString(data, 0, (int)size).TrimEnd('\0'); }
        private static string Registry(uint node, uint property)
        {
            uint size = 4096; byte[] data = new byte[size];
            if (CM_Get_DevNode_Registry_Property(node, property, IntPtr.Zero, data, ref size, 0) != 0) return null;
            string text = Text(data, size); return text.Length == 0 ? null : text.Replace('\0', ' ');
        }
        [StructLayout(LayoutKind.Sequential)] private struct DevKey { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")] private static extern uint CM_Locate_DevNode(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] private static extern uint CM_Get_Child(out uint child, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")] private static extern uint CM_Get_Device_ID(uint node, StringBuilder text, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_List_SizeW")] private static extern uint CM_Get_Device_ID_List_Size(out uint length, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_ID_ListW")] private static extern uint CM_Get_Device_ID_List(string filter, [Out] char[] buffer, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_Registry_PropertyW")] private static extern uint CM_Get_DevNode_Registry_Property(uint node, uint property, IntPtr type, byte[] buffer, ref uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_DevNode_PropertyW")] private static extern uint CM_Get_DevNode_Property(uint node, ref DevKey key, out uint type, byte[] buffer, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Set_DevNode_PropertyW")] private static extern uint CM_Set_DevNode_Property(uint node, ref DevKey key, uint type, byte[] buffer, uint size, uint flags);
    }

    // Windows'un "aygıt kurma kısıtlaması" ilkesi: yeni USB depolama aygıtına sürücü kurulmaz, kurulu olanlar etkilenmez.
    // Başkasının (kurumun) tanımladığı ilkeye dokunulmaz; yalnız ShieldPolicy işaretiyle bizim yazdığımız kaldırılır.
    public static class ShieldPolicy
    {
        private const string Parent = @"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall", Key = Parent + @"\Restrictions";
        public const string Blocked = @"USB\Class_08";
        private static bool Mine() { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(L.MachineKey)) return k != null && Equals(k.GetValue("ShieldPolicy"), 1); }
        private static void Mark(bool on) { using (RegistryKey k = Registry.LocalMachine.CreateSubKey(L.MachineKey)) { if (on) k.SetValue("ShieldPolicy", 1, RegistryValueKind.DWord); else k.DeleteValue("ShieldPolicy", false); } }
        public static bool Active()
        {
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(Key)) using (RegistryKey ids = k == null ? null : k.OpenSubKey("DenyDeviceIDs"))
                return ids != null && Equals(k.GetValue("DenyDeviceIDs"), 1) && ids.GetValueNames().Any(n => string.Equals(ids.GetValue(n) as string, Blocked, StringComparison.OrdinalIgnoreCase));
        }
        public static void Apply(IEnumerable<string> allowedInstances)
        {
            using (RegistryKey existing = Registry.LocalMachine.OpenSubKey(Key))
                if (existing != null && !Mine() && (existing.ValueCount > 0 || existing.SubKeyCount > 0)) throw new IOException("Bu bilgisayarda kurumun aygıt kurma ilkesi var; değiştirilmedi.");
            Mark(true);
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(Key))
            {
                using (RegistryKey ids = k.CreateSubKey("AllowInstanceIDs"))
                {
                    List<string> want = allowedInstances.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                    foreach (string n in ids.GetValueNames()) if (!want.Contains(ids.GetValue(n) as string ?? "", StringComparer.OrdinalIgnoreCase)) ids.DeleteValue(n);
                    List<string> have = ids.GetValueNames().Select(n => ids.GetValue(n) as string).ToList(); int next = 1;
                    foreach (string id in want.Where(w => !have.Contains(w, StringComparer.OrdinalIgnoreCase))) { while (ids.GetValue(next.ToString()) != null) next++; ids.SetValue(next.ToString(), id, RegistryValueKind.String); }
                }
                using (RegistryKey ids = k.CreateSubKey("DenyDeviceIDs")) ids.SetValue("1", Blocked, RegistryValueKind.String);
                k.SetValue("AllowDenyLayered", 1, RegistryValueKind.DWord); k.SetValue("AllowInstanceIDs", 1, RegistryValueKind.DWord);
                k.SetValue("DenyDeviceIDsRetroactive", 0, RegistryValueKind.DWord); k.SetValue("DenyDeviceIDs", 1, RegistryValueKind.DWord); k.Flush();
            }
            if (!Active()) throw new IOException("USB kilidi doğrulanamadı.");
        }
        public static void Remove()
        {
            if (!Mine()) return;
            using (RegistryKey p = Registry.LocalMachine.OpenSubKey(Parent, true))
            {
                if (p != null) p.DeleteSubKeyTree("Restrictions", false);
                if (p != null && p.SubKeyCount == 0 && p.ValueCount == 0) { p.Close(); Registry.LocalMachine.DeleteSubKey(Parent, false); }
            }
            if (Active()) throw new IOException("USB kilidi kaldırılamadı.");
            Mark(false);
        }
    }

    // Yalnız Program Files altındaki (yönetici korumalı) hazır USB/IP araçları kullanılır.
    public static class UsbTools
    {
        private static string Find(string folder, string file) { string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), folder, file); return File.Exists(p) ? p : null; }
        public static string Usbipd { get { return Find("usbipd-win", "usbipd.exe"); } }
        public static string Client { get { return Find("USBip", "usbip.exe"); } }
        public static string Run(string exe, string arguments, int seconds, out int code)
        {
            ProcessStartInfo info = new ProcessStartInfo(exe, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(exe) };
            using (Process p = Process.Start(info))
            {
                System.Threading.Tasks.Task<string> output = p.StandardOutput.ReadToEndAsync(), error = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(seconds * 1000)) { try { p.Kill(); } catch { } throw new IOException(Path.GetFileName(exe) + ": süre doldu."); }
                code = p.ExitCode; string text = output.Result; return code == 0 ? text : text + error.Result;
            }
        }
        public static void Pnputil(string arguments) { int code; Run(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), arguments, 20, out code); }
        public static void Attach(int port)
        {
            if (Client == null) throw new IOException("USB/IP istemcisi kurulu değil.");
            int code; string text = Run(Client, "--tcp-port " + port + " attach -r 127.0.0.1 -b 1-1 --once", 20, out code);
            if (code != 0) throw new IOException("Sanal USB bağlanamadı: " + text.Trim());
        }
        public class State { public List<Device> Devices { get; set; } }
        public class Device { public string BusId { get; set; } public string InstanceId { get; set; } public string PersistedGuid { get; set; } }
        public static string BusId(string instance)
        {
            int code; string json = Run(Usbipd, "state", 15, out code); if (code != 0) throw new IOException("usbipd durumu okunamadı.");
            Device d = Json.Decode<State>(json).Devices.FirstOrDefault(x => string.Equals(x.InstanceId, instance, StringComparison.OrdinalIgnoreCase));
            if (d == null || string.IsNullOrEmpty(d.BusId)) throw new IOException("USB aygıtının yeri belirlenemedi."); return d.BusId;
        }
    }

    public class Shield : IDisposable
    {
        public const string GuardPrefix = "WPGUARD", TestPrefix = "WPTEST";
        private class Session { public MscServer Server; public RemoteDisk Disk; public string Instance; public string Presented; public Stopwatch Age = Stopwatch.StartNew(); public bool Logged; public long Seen; }
        private readonly object gate = new object();
        private readonly Action<string, string> log;
        private readonly string resultPath;
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Queue<string> requests = new Queue<string>();
        private readonly Dictionary<string, Session> sessions = new Dictionary<string, Session>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> transient = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ShieldDevice> devices = new Dictionary<string, ShieldDevice>(StringComparer.OrdinalIgnoreCase);
        private readonly Stopwatch uptime = Stopwatch.StartNew();
        private Thread worker; private volatile bool stopping, busy, testing; private string error; private SelfTestResult lastTest;
        private bool enabled, auto, daily;
        public Shield(string dataFolder, Action<string, string> log)
        {
            this.log = log; resultPath = Path.Combine(dataFolder, "selftest.json");
            enabled = Flag("Shield", false); auto = Flag("ShieldAuto", true); daily = Flag("DailyTest", true);
            try { if (File.Exists(resultPath)) lastTest = Json.Decode<SelfTestResult>(File.ReadAllText(resultPath)); } catch { }
        }
        public void Start() { worker = new Thread(Loop) { IsBackground = true, Name = "WriteProtect USB shield" }; worker.Start(); }
        public void Dispose()
        {
            stopping = true; wake.Set(); if (worker != null) worker.Join(8000);
            lock (gate) { foreach (Session s in sessions.Values) { try { log("shield-end", s.Instance + " toplam: " + s.Disk.Summary()); } catch { } s.Server.Dispose(); } sessions.Clear(); }
        }
        public void Wake() { wake.Set(); }

        private static bool Flag(string name, bool fallback) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(L.MachineKey)) { object v = k == null ? null : k.GetValue(name); return v is int ? (int)v != 0 : fallback; } }
        private static void SetFlag(string name, bool value) { using (RegistryKey k = Registry.LocalMachine.CreateSubKey(L.MachineKey)) k.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord); }
        private static List<string> Stored(string name) { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(L.MachineKey)) { string[] v = k == null ? null : k.GetValue(name) as string[]; return v == null ? new List<string>() : v.ToList(); } }
        private static void Store(string name, string id, bool add)
        {
            List<string> list = Stored(name).Where(x => !string.Equals(x, id, StringComparison.OrdinalIgnoreCase)).ToList(); if (add) list.Add(id);
            using (RegistryKey k = Registry.LocalMachine.CreateSubKey(L.MachineKey)) k.SetValue(name, list.ToArray(), RegistryValueKind.MultiString);
        }
        private static bool Contains(string name, string id) { return Stored(name).Contains(id, StringComparer.OrdinalIgnoreCase); }

        public ShieldInfo Snapshot()
        {
            lock (gate) return new ShieldInfo
            {
                Enabled = enabled, Auto = auto, DailyTest = daily, Busy = busy, Testing = testing, Error = error, Test = lastTest,
                CanOpen = UsbTools.Usbipd != null && UsbTools.Client != null, CanTest = UsbTools.Client != null,
                Devices = devices.Values.Select(d => new ShieldDevice { Id = d.Id, InstanceId = d.InstanceId, Name = d.Name, State = d.State, Error = d.Error, Refused = sessions.ContainsKey(d.InstanceId) ? sessions[d.InstanceId].Disk.Refused : 0 }).ToList()
            };
        }
        // Diskin yolu şu an bizim sunduğumuz bir aygıta aitse o aygıtın kimliği, değilse null.
        public string IdOf(string diskPath)
        {
            if (string.IsNullOrEmpty(diskPath)) return null;
            lock (gate)
            {
                Session s = sessions.Values.FirstOrDefault(x => diskPath.IndexOf("#" + SerialOf(x.Presented) + "&", StringComparison.OrdinalIgnoreCase) >= 0); ShieldDevice d;
                return s != null && devices.TryGetValue(s.Instance, out d) ? d.Id : null;
            }
        }
        private static string SerialOf(string instance) { return instance.Substring(instance.LastIndexOf('\\') + 1); }
        // Komutlar kuyruğa alınır; servis kilidi ve boru kanalı uzun USB işlemlerini beklemez. Yetki denetimi Engine'dedir.
        public Status Command(string verb, string token)
        {
            string[] known = { "shield", "shieldauto", "dailytest", "allow", "open", "selftest" };
            if (!known.Contains(verb)) return null;
            if (verb == "allow" || verb == "open") { lock (gate) if (!devices.Values.Any(d => d.Id == token)) return new Status { Ok = false, Message = "Bağlantı değişti. Sürücüyü yeniden seçin." }; }
            else if (verb != "selftest" && token != "on" && token != "off") return new Status { Ok = false, Message = "Geçersiz komut." };
            lock (gate) { requests.Enqueue(verb + ":" + token); busy = true; }
            wake.Set(); return new Status { Ok = true, Pending = true };
        }
        // Zaten açık ve KORUMA AÇIK olan bir diski kalkana alır.
        public Status TakeOpenDisk(string diskPath)
        {
            string id; try { id = UsbEject.ResolveDevice(diskPath); } catch (Exception ex) { return new Status { Ok = false, Message = ex.Message }; }
            if (!enabled || UsbTools.Usbipd == null || UsbTools.Client == null) return new Status { Ok = false, Message = "Önce Yeni USB kalkanını açın." };
            lock (gate) { requests.Enqueue("take:" + id); busy = true; }
            wake.Set(); return new Status { Ok = true, Pending = true };
        }

        private void Loop()
        {
            if (enabled) try { ShieldPolicy.Apply(Allowed()); } catch (Exception ex) { SetError(ex.Message); }
            while (!stopping)
            {
                try
                {
                    string request = null; lock (gate) if (requests.Count > 0) request = requests.Dequeue();
                    if (request != null) { try { Handle(request); SetError(null); } catch (Exception ex) { SetError(ex.Message); log("shield-error", request + ": " + ex.Message); } }
                    Scan();
                    if (request == null && daily && UsbTools.Client != null && uptime.Elapsed > TimeSpan.FromSeconds(90) && !TestedToday()) RunTest();
                }
                catch (Exception ex) { SetError(ex.Message); }
                bool more; lock (gate) { more = requests.Count > 0; busy = more; }
                if (!more) wake.WaitOne(2000);
            }
        }
        private void SetError(string text) { lock (gate) error = text; }
        private bool TestedToday()
        {
            DateTime at; return lastTest != null && DateTime.TryParse(lastTest.Utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out at) && at.ToLocalTime().Date == DateTime.Now.Date;
        }
        private List<string> Allowed() { lock (gate) return Stored("ShieldAllowed").Concat(transient).ToList(); }
        private void Exempt(string instance, bool add)
        {
            lock (gate) { if (add) transient.Add(instance); else transient.Remove(instance); }
            if (enabled) ShieldPolicy.Apply(Allowed());
        }
        private void Handle(string request)
        {
            int colon = request.IndexOf(':'); string verb = request.Substring(0, colon), arg = request.Substring(colon + 1); bool on = arg == "on"; string id = null;
            if (verb == "allow" || verb == "open") lock (gate) { ShieldDevice d = devices.Values.FirstOrDefault(x => x.Id == arg); if (d == null) throw new IOException("Bağlantı değişti. Sürücüyü yeniden seçin."); id = d.InstanceId; }
            if (verb == "shield") { if (on) TurnOn(); else TurnOff(); }
            else if (verb == "shieldauto") { SetFlag("ShieldAuto", on); auto = on; }
            else if (verb == "dailytest") { SetFlag("DailyTest", on); daily = on; }
            else if (verb == "selftest") RunTest();
            else if (verb == "allow") Allow(id);
            else if (verb == "open") Take(id);
            else if (verb == "take") { Store("ShieldAllowed", arg, false); Take(arg); }
            log("shield", request.StartsWith("allow") || request.StartsWith("open") ? verb + ":" + id : request);
        }
        private void TurnOn() { ShieldPolicy.Apply(Allowed()); SetFlag("Shield", true); lock (gate) enabled = true; }
        // Kapatınca devralınan diskler orijinal sürücüsüne döner; hiçbir disk sahipsiz bırakılmaz.
        public void TurnOff()
        {
            List<string> failed = new List<string>();
            foreach (string id in Stored("ShieldTaken")) try { Close(id); Unbind(id); Store("ShieldTaken", id, false); } catch (Exception ex) { failed.Add(ex.Message); }
            List<string> blocked = BlockedNow(); ShieldPolicy.Remove(); SetFlag("Shield", false);
            lock (gate) { enabled = false; devices.Clear(); }
            foreach (string id in blocked) Reinstall(id);
            if (failed.Count > 0) throw new IOException("Bazı diskler orijinal sürücüsüne döndürülemedi: " + string.Join("; ", failed));
        }
        private static bool Ours(string id) { string s = SerialOf(id); return s.StartsWith(GuardPrefix, StringComparison.OrdinalIgnoreCase) || s.StartsWith(TestPrefix, StringComparison.OrdinalIgnoreCase); }
        private static bool Storage(DevNodes.Node n) { return n != null && (" " + n.Compatible + " ").IndexOf(" " + ShieldPolicy.Blocked + " ", StringComparison.OrdinalIgnoreCase) >= 0; }
        private static List<string> BlockedNow() { return DevNodes.List("USB", true).Where(id => !Ours(id)).Select(DevNodes.Get).Where(n => Storage(n) && n.Problem != 0 && n.Service == null).Select(n => n.Id).ToList(); }
        private static void Reinstall(string id) { UsbTools.Pnputil("/remove-device \"" + id + "\""); UsbTools.Pnputil("/scan-devices"); }
        private void Scan()
        {
            if (!enabled) return;
            List<string> present = DevNodes.List("USB", true);
            foreach (string id in sessions.Keys.ToList())
                if (sessions[id].Server.Ended || !present.Contains(id, StringComparer.OrdinalIgnoreCase)) { log("shield", "kapandı:" + id + " " + sessions[id].Server.Error); Close(id); }
            // İlk bağlantının dökümü bir kez; sonradan reddedilen her yeni yazma ayrıca günlüğe yazılır.
            foreach (Session s in sessions.Values.ToList())
            {
                if (!s.Logged && s.Age.Elapsed > TimeSpan.FromSeconds(10)) { s.Logged = true; s.Seen = s.Disk.Refused; log("shield-first", s.Instance + " ilk 10 sn: " + s.Disk.Summary()); }
                else if (s.Logged && s.Disk.Refused != s.Seen) { log("shield-refused", s.Instance + " yeni reddedilen yazma=" + (s.Disk.Refused - s.Seen) + " toplam=" + s.Disk.Refused); s.Seen = s.Disk.Refused; }
            }
            List<string> taken = Stored("ShieldTaken"), blocked = BlockedNow();
            lock (gate) foreach (string gone in devices.Keys.Where(k => !present.Contains(k, StringComparer.OrdinalIgnoreCase) || (!blocked.Contains(k, StringComparer.OrdinalIgnoreCase) && !taken.Contains(k, StringComparer.OrdinalIgnoreCase))).ToList()) devices.Remove(gone);
            foreach (string id in blocked)
            {
                ShieldDevice d = Track(id, "ENGELLENDİ");
                if (auto && d.Error == null && d.State == "ENGELLENDİ" && id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) < 0 && UsbTools.Usbipd != null && UsbTools.Client != null) Attempt(id, () => Take(id));
            }
            foreach (string id in taken.Where(t => present.Contains(t, StringComparer.OrdinalIgnoreCase) && !sessions.ContainsKey(t)))
            {
                ShieldDevice d = Track(id, "AÇILIYOR"); if (d.Error == null) Attempt(id, () => Open(id));
            }
        }
        private ShieldDevice Track(string id, string state)
        {
            lock (gate)
            {
                ShieldDevice d; if (devices.TryGetValue(id, out d)) return d;
                DevNodes.Node n = DevNodes.Get(id); d = new ShieldDevice { Id = Guid.NewGuid().ToString("N"), InstanceId = id, Name = n == null || string.IsNullOrWhiteSpace(n.Name) ? "USB disk" : n.Name, State = state };
                devices[id] = d; log("shield", state + ":" + id); return d;
            }
        }
        private void Mark(string id, string state, string problem) { ShieldDevice d = Track(id, state); lock (gate) { d.State = state; d.Error = problem; } }
        private void Attempt(string id, Action action) { try { action(); } catch (Exception ex) { Mark(id, "HATA", ex.Message); log("shield-error", id + ": " + ex.Message); } }
        private void Take(string id)
        {
            if (UsbTools.Usbipd == null || UsbTools.Client == null) throw new IOException("Salt okunur açmak için usbipd-win ve usbip-win2 gerekli.");
            if (id.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) >= 0) throw new IOException("Bileşik USB aygıtı salt okunur kalkanda desteklenmiyor.");
            Mark(id, "AÇILIYOR", null); string bus = UsbTools.BusId(id);
            // İstisna yalnız taşıyıcı sürücü kurulurken açıktır; sonra hemen kaldırılır.
            Exempt(id, true);
            try
            {
                int code; string text = UsbTools.Run(UsbTools.Usbipd, "bind --busid " + bus + " --force", 40, out code);
                DevNodes.Node n = DevNodes.Get(id);
                if (code != 0 || n == null || !string.Equals(n.Service, "VBoxUSB", StringComparison.OrdinalIgnoreCase)) throw new IOException("Disk devralınamadı (kod " + code + ").");
            }
            finally { Exempt(id, false); }
            Store("ShieldTaken", id, true); Open(id);
        }
        private static string PresentedSerial(string id)
        {
            string s = SerialOf(id);
            if (s.Length >= 4 && s.Length <= 60 && s.All(c => c < 128 && char.IsLetterOrDigit(c))) return GuardPrefix + s;
            using (SHA256 h = SHA256.Create()) return GuardPrefix + BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(id.ToUpperInvariant()))).Replace("-", "").Substring(0, 20);
        }
        private void Open(string id)
        {
            Mark(id, "AÇILIYOR", null); RemoteDisk disk = new RemoteDisk(UsbTools.BusId(id), 3240); MscServer server = null; string name = "HopeTech Protected Device - " + disk.Product;
            try
            {
                server = new MscServer(disk, disk.VendorId, disk.ProductId, name, PresentedSerial(id)); Exempt(server.InstanceId, true);
                lock (gate) sessions[id] = new Session { Server = server, Disk = disk, Instance = id, Presented = server.InstanceId };
                UsbTools.Attach(server.Port);
                string child = null; for (int i = 0; i < 60 && (child = DevNodes.Child(server.InstanceId)) == null && !server.Ended; i++) Thread.Sleep(200);
                if (child == null) throw new IOException("Salt okunur disk Windows'ta görünmedi. " + server.Error);
                DevNodes.SetFriendlyName(server.InstanceId, name); DevNodes.SetFriendlyName(child, name);
                lock (gate) devices[id].Name = disk.Product; Mark(id, "SALT OKUNUR", null); log("shield", "salt okunur açıldı:" + id);
            }
            catch { if (server == null) disk.Dispose(); Close(id); throw; }
        }
        private void Close(string id)
        {
            Session s; lock (gate) { if (!sessions.TryGetValue(id, out s)) return; sessions.Remove(id); }
            log("shield-end", id + " toplam: " + s.Disk.Summary()); s.Server.Dispose(); for (int i = 0; i < 30 && DevNodes.Get(s.Presented) != null; i++) Thread.Sleep(100);
            Exempt(s.Presented, false);
        }
        private static void Unbind(string id)
        {
            DevNodes.Node n = DevNodes.Get(id); if (UsbTools.Usbipd == null) throw new IOException("usbipd-win kurulu değil."); int code; string text;
            if (n != null) UsbTools.Run(UsbTools.Usbipd, "unbind --busid " + UsbTools.BusId(id), 40, out code);
            else
            {
                text = UsbTools.Run(UsbTools.Usbipd, "state", 15, out code);
                UsbTools.Device d = Json.Decode<UsbTools.State>(text).Devices.FirstOrDefault(x => string.Equals(x.InstanceId, id, StringComparison.OrdinalIgnoreCase));
                if (d == null || d.PersistedGuid == null) return; UsbTools.Run(UsbTools.Usbipd, "unbind --guid " + d.PersistedGuid, 40, out code);
            }
            if (code != 0) throw new IOException("usbipd diski bırakmadı (kod " + code + ").");
        }
        // Kullanıcının seçtiği disk: orijinal sürücüsüyle, tam hızda açılır ve sonraki takılışlarda da öyle kalır.
        private void Allow(string id)
        {
            Store("ShieldAllowed", id, true); ShieldPolicy.Apply(Allowed());
            if (Contains("ShieldTaken", id)) { Close(id); Unbind(id); Store("ShieldTaken", id, false); } else Reinstall(id);
            for (int i = 0; i < 40; i++) { DevNodes.Node n = DevNodes.Get(id); if (n != null && n.Service != null && n.Problem == 0 && n.Service != "VBoxUSB") { lock (gate) devices.Remove(id); return; } Thread.Sleep(250); }
            throw new IOException("Orijinal sürücü yüklenmedi; diski çıkarıp yeniden takın.");
        }

        // Kendini sınama: içeriği bellekte olan yepyeni bir sanal USB disk takar ve ona ulaşan komutları sayar. Gerçek disk kullanılmaz.
        // 12 MiB'lık boş FAT16 disk; her bayt burada üretilir. Önyükleme kodu yoktur: MBR'de yalnız disk imzası ve bölüm
        // tablosu, bölümün ilk sektöründe yalnız dosya sistemi alanları (BPB) bulunur.
        public static byte[] TestImage()
        {
            const int sectors = 24576, start = 128, count = sectors - start, fat = 24, rootEntries = 512;
            byte[] d = new byte[sectors * 512];
            BitConverter.GetBytes(0x31545057u).CopyTo(d, 440); // disk imzası
            int p = 446; d[p + 1] = 0xFE; d[p + 2] = 0xFF; d[p + 3] = 0xFF; d[p + 4] = 0x0E; d[p + 5] = 0xFE; d[p + 6] = 0xFF; d[p + 7] = 0xFF;
            BitConverter.GetBytes((uint)start).CopyTo(d, p + 8); BitConverter.GetBytes((uint)count).CopyTo(d, p + 12); d[510] = 0x55; d[511] = 0xAA;
            int b = start * 512; d[b] = 0xEB; d[b + 1] = 0x3C; d[b + 2] = 0x90; Encoding.ASCII.GetBytes("WPTEST  ").CopyTo(d, b + 3);
            d[b + 12] = 2; d[b + 13] = 4; d[b + 14] = 1; d[b + 16] = 2; BitConverter.GetBytes((ushort)rootEntries).CopyTo(d, b + 17); BitConverter.GetBytes((ushort)count).CopyTo(d, b + 19);
            d[b + 21] = 0xF8; d[b + 22] = fat; d[b + 24] = 63; d[b + 26] = 255; BitConverter.GetBytes((uint)start).CopyTo(d, b + 28);
            d[b + 36] = 0x80; d[b + 38] = 0x29; BitConverter.GetBytes(0x20261224u).CopyTo(d, b + 39);
            Encoding.ASCII.GetBytes("WPTEST     ").CopyTo(d, b + 43); Encoding.ASCII.GetBytes("FAT16   ").CopyTo(d, b + 54); d[b + 510] = 0x55; d[b + 511] = 0xAA;
            foreach (int copy in new[] { 0, 1 }) { int f = b + (1 + copy * fat) * 512; d[f] = 0xF8; d[f + 1] = 0xFF; d[f + 2] = 0xFF; d[f + 3] = 0xFF; }
            int root = b + (1 + 2 * fat) * 512; Encoding.ASCII.GetBytes("WPTEST     ").CopyTo(d, root); d[root + 11] = 0x08; // birim etiketi
            return d;
        }
        public static string Judge(bool shieldOn, bool appeared, bool driver, int commands, int writes, bool gateTested, bool gateOk)
        {
            if (!appeared) return "YAPILAMADI";
            if (shieldOn) return !driver && commands == 0 && (!gateTested || gateOk) ? "GÜVENLİ" : "KORUMASIZ";
            return "KORUMASIZ"; // kalkan kapalıyken ilk an koruması yoktur; tek denemede yazma gelmemesi güvence sayılmaz
        }
        private void RunTest()
        {
            testing = true; SelfTestResult r = new SelfTestResult { Utc = DateTime.UtcNow.ToString("o"), ShieldOn = enabled }; List<string> used = new List<string>();
            try
            {
                if (UsbTools.Client == null) throw new IOException("USB/IP istemcisi kurulu değil.");
                byte[] image = TestImage(); bool appeared = false, driver = false, gateOk = false; string serial = NewSerial();
                MemoryDisk probe = new MemoryDisk((byte[])image.Clone(), true, serial);
                using (MscServer server = new MscServer(probe, 0xFFFF, 0x0010, "WriteProtect self test", serial))
                {
                    used.Add(server.InstanceId); UsbTools.Attach(server.Port);
                    for (int i = 0; i < 40 && !appeared; i++) { appeared = DevNodes.Get(server.InstanceId) != null; Thread.Sleep(200); }
                    Thread.Sleep(7000); DevNodes.Node n = DevNodes.Get(server.InstanceId); appeared &= n != null; driver = n != null && n.Service != null; r.Commands = probe.Commands; r.Writes = probe.Writes;
                }
                if (enabled && appeared)
                {
                    serial = NewSerial(); byte[] copy = (byte[])image.Clone(); MemoryDisk locked = new MemoryDisk(copy, false, serial); r.GateTested = true;
                    using (MscServer server = new MscServer(locked, 0xFFFF, 0x0010, "WriteProtect self test", serial))
                    {
                        used.Add(server.InstanceId); Exempt(server.InstanceId, true);
                        try
                        {
                            UsbTools.Attach(server.Port); string path = null;
                            for (int i = 0; i < 60 && path == null; i++) { Thread.Sleep(200); path = DiskPath(serial); }
                            int before = locked.Refused; if (path != null) for (int i = 0; i < 10 && locked.Refused == before; i++) { SendTestWrite(path, serial); Thread.Sleep(200); }
                            r.GateRefused = locked.Refused; gateOk = path != null && locked.Refused > before && copy.SequenceEqual(image);
                        }
                        finally { Exempt(server.InstanceId, false); }
                    }
                }
                r.Outcome = Judge(enabled, appeared, driver, r.Commands, r.Writes, r.GateTested, gateOk);
                if (!appeared) r.Error = "Sanal USB disk Windows'ta görünmedi.";
            }
            catch (Exception ex) { r.Outcome = "YAPILAMADI"; r.Error = ex.Message; }
            finally
            {
                Thread.Sleep(1500); foreach (string id in used) Forget(SerialOf(id));
                lock (gate) lastTest = r; testing = false;
                try { Json.SaveAtomic(resultPath, r); } catch { }
                log("selftest", r.Outcome + " kalkan=" + r.ShieldOn + " komut=" + r.Commands + " yazma=" + r.Writes + " ret=" + r.GateRefused + " " + r.Error);
            }
        }
        private static string NewSerial() { return TestPrefix + Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant(); }
        // Yalnız bu denemenin, artık bağlı olmayan sanal aygıt kayıtlarını siler.
        private static void Forget(string serial)
        {
            if (!serial.StartsWith(TestPrefix, StringComparison.Ordinal) || serial.Length != TestPrefix.Length + 12) return;
            foreach (string root in new[] { "USBSTOR", "USB" })
                try { foreach (string id in DevNodes.List(root, false).Where(x => x.IndexOf("\\" + serial, StringComparison.OrdinalIgnoreCase) >= 0 && DevNodes.Get(x) == null)) UsbTools.Pnputil("/remove-device \"" + id + "\""); } catch { }
        }
        private static string DiskPath(string serial)
        {
            string id = DevNodes.List("USBSTOR", true).FirstOrDefault(x => x.IndexOf("\\" + serial + "&", StringComparison.OrdinalIgnoreCase) >= 0);
            return id == null ? null : @"\\?\" + id.Replace('\\', '#') + "#{53f56307-b6bf-11d0-94f2-00a0c91efb8b}";
        }
        // Medya içeriğine dokunmayan bir "yazma sınıfı" komut (MODE SELECT) gönderir. Yol, deneme diskinin seri numarasını içermek zorundadır.
        private static void SendTestWrite(string path, string serial)
        {
            if (!serial.StartsWith(TestPrefix, StringComparison.Ordinal) || path.IndexOf("#" + serial + "&", StringComparison.OrdinalIgnoreCase) < 0) throw new InvalidOperationException();
            using (SafeFileHandle h = CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return; byte[] data = new byte[4], b = new byte[88]; GCHandle pin = GCHandle.Alloc(data, GCHandleType.Pinned);
                try
                {
                    BitConverter.GetBytes((ushort)56).CopyTo(b, 0); b[6] = 6; b[7] = 32; BitConverter.GetBytes(data.Length).CopyTo(b, 12); BitConverter.GetBytes(5).CopyTo(b, 16);
                    BitConverter.GetBytes(pin.AddrOfPinnedObject().ToInt64()).CopyTo(b, 24); BitConverter.GetBytes(56).CopyTo(b, 32); b[36] = 0x15; b[37] = 0x10; b[40] = 4;
                    uint returned; DeviceIoControl(h, 0x4D014, b, (uint)b.Length, b, (uint)b.Length, out returned, IntPtr.Zero);
                }
                finally { pin.Free(); }
            }
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool DeviceIoControl(SafeFileHandle handle, uint code, byte[] input, uint inputLength, byte[] output, uint outputLength, out uint returned, IntPtr overlapped);
    }
}
