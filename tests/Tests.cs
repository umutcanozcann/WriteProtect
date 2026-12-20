using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Windows.Forms;
using System.Drawing;
using WriteProtect;

class FakeStorage : IStorage
{
    public List<DiskInfo> Disks = new List<DiskInfo>();
    public List<string> Writes = new List<string>();
    public bool ThrowScan, ThrowSet, LieWritable, HardwareLock;
    public List<DiskInfo> Enumerate() { if (ThrowScan) throw new IOException("Scan failed"); return Disks; }
    public void Probe(DiskInfo disk) { disk.Writable = HardwareLock ? false : LieWritable ? true : !disk.ReadOnly; }
    public void SetReadOnly(DiskInfo disk, bool value) { if (ThrowSet) throw new IOException("Volume lock or set failed"); if (!disk.Eligible) throw new Exception("Unsafe disk mutation"); Writes.Add(disk.Number + ":" + value); disk.ReadOnly = value; disk.FileSystemReadOnly = value; }
}
class FakePolicy : IPolicy
{
    public bool Active, Fail;
    public int Restores;
    public void Restore() { if (Fail) throw new IOException("Policy failed"); Restores++; }
    public bool IsEnabled() { if (Fail) throw new IOException("Policy read failed"); return Active; }
}
class FakeJournal : IOwnership
{
    public HashSet<string> Keys = new HashSet<string>();
    public bool Fail;
    public HashSet<string> Load() { return new HashSet<string>(Keys); }
    public void Save(HashSet<string> keys) { if (Fail) throw new IOException("Journal failed"); Keys = new HashSet<string>(keys); }
}
class FakeTrust : ITrustedStore
{
    public List<TrustedDevice> Devices = new List<TrustedDevice>();
    public bool FailSave, FailLoad, FailCommit;
    public List<TrustedDevice> Load() { if (FailLoad) throw new IOException("Corrupt trust file"); return new List<TrustedDevice>(Devices); }
    public void Save(List<TrustedDevice> devices) { if (FailSave || (FailCommit && devices.Any(x => x.ProtectedBoot == null))) throw new IOException("Save failed"); Devices = new List<TrustedDevice>(devices); }
}
class Tests
{
    static int passed;
    static DateTime time = DateTime.UtcNow;
    static DiskInfo Disk(int n, bool ro)
    {
        return new DiskInfo { Number = n, Name = "TEST USB " + n, Serial = "serial" + n, UniqueId = "id" + n, Path = "fake-device-" + n, BusType = 7, SafetyKnown = true, Volumes = ((char)('E' + n)).ToString() + ":", Size = 32UL * 1024 * 1024 * 1024, ReadOnly = ro, FileSystemReadOnly = ro };
    }
    static Engine Engine(FakeStorage s, FakePolicy p, FakeJournal j, ITrustedStore t) { return new Engine(s, p, j, t, (a, b) => { }, () => time, "test"); }
    static Status Cmd(Engine engine, string verb, DiskInfo disk) { return engine.Command(verb + ":" + disk.CommandId, true); }
    static void Check(bool condition, string message) { if (!condition) throw new Exception("FAIL: " + message); Console.WriteLine("PASS: " + message); passed++; }
    static T Field<T>(object o, string name) { return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o); }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && args[0] == "--inventory") { Console.WriteLine(Json.Encode(new WindowsStorage().Enumerate())); return 0; }
            var lagStorage = new FakeStorage { ThrowSet = true }; DiskInfo lagDisk = Disk(30, true); lagDisk.FileSystemReadOnly = false; lagStorage.Disks.Add(lagDisk);
            var lagEngine = Engine(lagStorage, new FakePolicy(), new FakeJournal(), new FakeTrust()); lagEngine.Tick();
            Check(!lagEngine.Snapshot().Healthy && lagDisk.State != "KORUMA AÇIK", "NTFS RW mount with disk RO must never report protected");
            lagStorage.ThrowSet = false; lagEngine.Tick();
            Check(lagEngine.Snapshot().Healthy && lagDisk.FileSystemReadOnly == true && lagStorage.Writes.Count == 1, "existing disk RO is reconciled with mounted filesystem");
            Cmd(lagEngine, "off", lagDisk); lagDisk.FileSystemReadOnly = true; lagEngine.Tick();
            Check(lagDisk.FileSystemReadOnly == false && !lagDisk.ReadOnly, "OFF reconciles a stale read-only filesystem even when disk is writable");
            Cmd(lagEngine, "on", lagDisk); lagDisk.FileSystemReadOnly = null; lagStorage.ThrowSet = true; lagEngine.Tick();
            Check(!lagEngine.Snapshot().Healthy, "unknown filesystem state cannot report protection success");
            var s = new FakeStorage(); var p = new FakePolicy(); var j = new FakeJournal(); var t = new FakeTrust();
            DiskInfo usb = Disk(1, false), prelocked = Disk(2, true), internalDisk = Disk(0, false), systemUsb = Disk(3, false), unknown = Disk(4, false), pagefile = Disk(5, false);
            internalDisk.BusType = 17; systemUsb.IsSystem = true; unknown.SafetyKnown = false; pagefile.CriticalVolume = true;
            s.Disks.AddRange(new[] { usb, prelocked, internalDisk, systemUsb, unknown, pagefile });
            var engine = Engine(s, p, j, t); engine.Tick();
            Check(engine.Snapshot().Healthy && !p.Active, "per-device defaults do not impose global USB policy");
            Check(usb.ReadOnly && s.Writes.SequenceEqual(new[] { "1:True" }), "only eligible writable USB protected");
            Check(j.Keys.SetEquals(new[] { usb.Key }), "ownership excludes preexisting lock");
            Check(!engine.Command("off:" + usb.CommandId, false).Ok && usb.ReadOnly, "unelevated OFF rejected");
            Check(!engine.Command("pause15", true).Ok, "timed pause command removed");
            Check(!engine.Command("off:1", true).Ok, "raw disk number cannot authorize a mutation");
            Check(Cmd(engine, "off", usb).Ok && !usb.ReadOnly && prelocked.ReadOnly, "OFF affects selected drive only");
            time = time.AddDays(7); engine.Tick(); Check(!usb.ReadOnly, "manual OFF has no timer");
            Check(Cmd(engine, "on", usb).Ok && usb.ReadOnly, "manual ON re-protects selected drive");
            Check(Cmd(engine, "off", prelocked).Ok && !prelocked.ReadOnly, "explicit OFF can clear selected preexisting software lock");
            Cmd(engine, "on", prelocked);
            Cmd(engine, "off", usb); string oldToken = usb.CommandId;
            s.Disks.Remove(usb); engine.Tick(); s.Disks.Add(usb); engine.Tick();
            Check(usb.ReadOnly && usb.CommandId != oldToken, "untrusted replug defaults protected with a new token");
            Check(!engine.Command("off:" + oldToken, true).Ok && usb.ReadOnly, "stale connection token rejected");
            Cmd(engine, "off", usb); oldToken = usb.CommandId;
            engine.NotifyRemoved(usb.Path.ToUpperInvariant()); engine.Tick();
            Check(usb.ReadOnly && usb.CommandId != oldToken, "rapid unplug/replug between polls resets manual permission");
            Check(Cmd(engine, "trust", usb).Ok && usb.Trusted && !usb.ReadOnly && t.Devices.Count == 1, "trust persists and permits selected drive");
            Check(prelocked.ReadOnly, "trust never unlocks neighboring disk");
            string stableId = usb.TrustId; s.Disks.Remove(usb); engine.Tick();
            usb.Path = "another-usb-port"; usb.Number = 9; usb.Volumes = "Z:";  s.Disks.Add(usb); engine.Tick();
            Check(usb.TrustId == stableId && usb.Trusted && !usb.ReadOnly, "trust survives drive letter, port and disk number changes");
            usb.UniqueId = "replacement"; engine.Tick();
            Check(!usb.Trusted && usb.ReadOnly, "replacement with matching serial and different UniqueId protected");
            usb.UniqueId = "id1"; engine.Tick();
            Cmd(engine, "on", usb); Check(usb.ReadOnly && usb.Trusted, "trusted drive can be manually protected this connection");
            var restarted = Engine(s, p, j, t); restarted.Tick();
            Check(usb.Trusted && usb.ReadOnly, "manual protection survives service restart");
            var rebooted = new Engine(s,p,new FakeJournal(),t,(a,b)=>{},()=>time,"nextBoot"); usb.ReadOnly = false; prelocked.ReadOnly = false; rebooted.Tick();
            Check(usb.Trusted && !usb.ReadOnly && prelocked.ReadOnly, "PC restart: trusted writable, ordinary protected");
            Check(Cmd(rebooted, "untrust", usb).Ok && !usb.Trusted && usb.ReadOnly && t.Devices.Count == 0, "revoke trust immediately protects drive");
            int writesBeforeTrust = s.Writes.Count;
            t.FailSave = true; Check(!Cmd(rebooted, "trust", usb).Ok && usb.ReadOnly && !usb.Trusted && s.Writes.Count == writesBeforeTrust, "failed trust save never grants write permission"); t.FailSave = false;
            t.FailCommit = true;
            Check(!Cmd(rebooted,"trust",usb).Ok && usb.ReadOnly && !usb.Trusted && t.Devices.Count == 0, "final trust commit failure restores protection");
            t.FailCommit = false;
            Cmd(rebooted, "trust", usb); s.Disks.Remove(usb); rebooted.Tick();
            Check(rebooted.Command("forget:" + stableId, true).Ok && t.Devices.Count == 0, "offline trusted drive can be revoked");
            s.Disks.Add(usb); rebooted.Tick(); Check(usb.ReadOnly && !usb.Trusted, "forgotten drive returns protected");
            DiskInfo noSerial = Disk(10, false); noSerial.Serial = ""; s.Disks.Add(noSerial); rebooted.Tick();
            Check(noSerial.ReadOnly && !noSerial.CanTrust && !Cmd(rebooted, "trust", noSerial).Ok, "missing serial cannot become permanently trusted");
            Cmd(rebooted, "trust", usb);
            DiskInfo duplicate = Disk(11, false); duplicate.Name = usb.Name; duplicate.Serial = usb.Serial; duplicate.Size = usb.Size; s.Disks.Add(duplicate); rebooted.Tick();
            Check(!usb.Trusted && !duplicate.Trusted && usb.ReadOnly && duplicate.ReadOnly, "duplicate device identities both fail closed");
            s.Disks.Remove(duplicate); rebooted.Tick();
            Check(usb.Trusted && !usb.ReadOnly, "unique trusted identity recovers after collision removed");
            int before = s.Writes.Count; s.ThrowScan = true; rebooted.Tick();
            Check(!rebooted.Snapshot().Healthy && s.Writes.Count == before, "enumeration failure never reports healthy"); s.ThrowScan = false;
            s.LieWritable = true; rebooted.Tick(); Check(!rebooted.Snapshot().Healthy, "read-only with writable probe contradiction rejected"); s.LieWritable = false;
            p.Active = true; rebooted.Tick(); Check(!rebooted.Snapshot().Healthy && rebooted.Snapshot().PolicyEnabled, "existing global policy reported as conflict"); p.Active = false;
            Check(p.Restores == 3, "legacy policy migration only once per engine start");
            p.Fail = true; rebooted.Tick(); Check(!rebooted.Snapshot().Healthy, "policy query failure reported"); p.Fail = false;
            var s2 = new FakeStorage(); var p2 = new FakePolicy(); var j2 = new FakeJournal { Fail = true }; var t2 = new FakeTrust(); DiskInfo d2 = Disk(20, false); s2.Disks.Add(d2);
            var e2 = Engine(s2, p2, j2, t2); e2.Tick(); Check(d2.ReadOnly && !e2.Snapshot().Healthy && j2.Keys.Count == 0, "journal failure still protects without claiming lock");
            d2.ReadOnly = false; d2.FileSystemReadOnly = false;
            j2.Fail = false; s2.ThrowSet = true; e2.Tick(); Check(!e2.Snapshot().Healthy, "native mutation failure not reported as protected");
            s2.ThrowSet = false; e2.Tick(); Check(d2.ReadOnly && e2.Snapshot().Healthy, "native failure retried");
            s2.ThrowSet = true; Check(!Cmd(e2,"off",d2).Ok, "failed OFF rejected");
            s2.ThrowSet = false; e2.Tick(); Check(d2.ReadOnly, "failed OFF never retried");
            s2.HardwareLock = true; Check(!Cmd(e2, "off", d2).Ok && d2.ReadOnly, "hardware write lock not presented as writable"); s2.HardwareLock = false;
            Cmd(e2, "on", d2); e2.RestoreForUninstall(); Check(!d2.ReadOnly && j2.Keys.Count == 0, "uninstall releases own locks");
            t2.FailLoad = true; var corruptEngine = Engine(s2, p2, j2, t2); corruptEngine.Tick();
            Check(d2.ReadOnly && !corruptEngine.Snapshot().Healthy && !Cmd(corruptEngine, "trust", d2).Ok, "corrupt trust store defaults protected and blocks rule overwrite");
            string temp = Path.Combine(Path.GetTempPath(), "writeprotect-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
            try
            {
                string path = Path.Combine(temp, "journal.json"); var realJournal = new Journal(path, "boot1"); realJournal.Save(new HashSet<string> { "disk-A" });
                Check(new Journal(path, "boot1").Load().Contains("disk-A"), "atomic ownership journal round trip");
                realJournal.Save(new HashSet<string> { "disk-B" }); Check(new Journal(path, "boot1").Load().SetEquals(new[] { "disk-B" }), "atomic ownership replacement");
                Check(new Journal(path, "boot2").Load().Count == 0, "new boot expires temporary ownership");
                File.WriteAllText(path, "broken"); bool rejected = false; try { realJournal.Load(); } catch { rejected = true; } Check(rejected, "corrupt ownership rejected");
                string trustPath = Path.Combine(temp, "trusted.json"); var realTrust = new TrustedStore(trustPath);
                realTrust.Save(new List<TrustedDevice> { new TrustedDevice { Id = d2.TrustId } });
                Engine(s2,p2,new FakeJournal(),realTrust).Tick();
                Check(d2.ReadOnly && !d2.Trusted, "legacy rules require reconfirmation");
                realTrust.Save(new List<TrustedDevice> { new TrustedDevice { Id = d2.TrustId, ProtectedBoot = "*", UniqueId = d2.UniqueId } });
                Engine(s2,p2,new FakeJournal(),realTrust).Tick();
                Check(d2.ReadOnly && !d2.Trusted, "interrupted trust does not grant after restart");
                realTrust.Save(new List<TrustedDevice> { new TrustedDevice { Id = d2.TrustId, UniqueId = d2.UniqueId, Name = d2.Name, Serial = d2.Serial, Size = d2.Size } });
                var freshStore = new TrustedStore(trustPath); var persisted = Engine(s2, p2, new FakeJournal(), freshStore); persisted.Tick();
                Check(!d2.ReadOnly && d2.Trusted, "trusted rule from real persisted file grants permission after restart");
                realTrust.Save(new List<TrustedDevice>()); Check(new TrustedStore(trustPath).Load().Count == 0, "trusted file atomic revoke");
                File.WriteAllText(trustPath, "{\"Version\":99,\"Devices\":[]}"); rejected = false; try { realTrust.Load(); } catch { rejected = true; } Check(rejected, "unknown trusted file schema rejected");
            }
            finally { foreach (string file in Directory.GetFiles(temp)) File.Delete(file); Directory.Delete(temp); }
            using (var stream = new MemoryStream()) { PipeServer.WriteFrame(stream, "Türkçe — koruma açık"); stream.Position = 0; Check(PipeServer.ReadFrame(stream, 100) == "Türkçe — koruma açık", "UTF-8 IPC round trip"); }
            foreach (int length in new[] { -1, 0, 129 }) using (var stream = new MemoryStream(BitConverter.GetBytes(length)))
            { bool rejected = false; try { PipeServer.ReadFrame(stream, 128); } catch (IOException) { rejected = true; } Check(rejected, "IPC rejects length " + length); }
            using (var stream = new MemoryStream(new byte[] { 5, 0, 0, 0, 65 }))
            { bool rejected = false; try { PipeServer.ReadFrame(stream, 128); } catch (EndOfStreamException) { rejected = true; } Check(rejected, "truncated IPC rejected"); }
            rebooted.Tick();
            using (var server = new PipeServer(rebooted, true))
            {
                server.Start(); Status status = PipeClient.Call("status", true); Check(status.Ok && status.Diagnostic && status.Healthy, "real Windows named pipe status exchange");
                if (!Program.IsAdmin()) Check(!PipeClient.Call("off:" + usb.CommandId, true).Ok, "real pipe impersonation rejects unelevated device command");
                using (var stalled = new NamedPipeClientStream(".", PipeServer.Name + ".Diagnostic", PipeDirection.InOut)) { stalled.Connect(2000); Thread.Sleep(3300); }
                Check(PipeClient.Call("status", true).Ok, "stalled client timeout preserves service");
                using (var bad = new NamedPipeClientStream(".", PipeServer.Name + ".Diagnostic", PipeDirection.InOut)) { bad.Connect(2000); byte[] bytes = BitConverter.GetBytes(int.MaxValue); bad.Write(bytes, 0, bytes.Length); }
                Thread.Sleep(200); Check(PipeClient.Call("status", true).Ok, "oversize IPC does not kill server");
            }
            string spoofName = "WriteProtect.TestSpoof." + Guid.NewGuid().ToString("N");
            using (var spoof = new NamedPipeServerStream(spoofName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            using (var client = new NamedPipeClientStream(".", spoofName, PipeDirection.InOut))
            {
                var pending = spoof.BeginWaitForConnection(null, null); client.Connect(1000); bool rejected = false;
                try { typeof(PipeClient).GetMethod("VerifyServer", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { client }); }
                catch (TargetInvocationException ex) { rejected = ex.InnerException is IOException; }
                Check(rejected, "client rejects pipe not owned by SCM service"); if (pending.IsCompleted) spoof.EndWaitForConnection(pending);
            }
            using (var watcher = new DeviceWatcher(path => { }, () => { })) Check(true, "real Windows PnP notification registration and disposal");
            Application.EnableVisualStyles();
            L.Use("tr");
            using (var form = new TrayForm(false, "test-no-tray-icon"))
            {
                var apply = typeof(TrayForm).GetMethod("ApplyStatus", BindingFlags.Instance | BindingFlags.NonPublic);
                Status ui = rebooted.Snapshot(); ui.UpdatedUtc = DateTime.UtcNow.ToString("o"); apply.Invoke(form, new object[] { ui, null });
                var cards = Field<List<DriveCard>>(form, "cards");
                Check(cards.Count == ui.Disks.Count && cards.Select(c => c.Disk).Distinct().Count() == cards.Count, "UI shows one card per disk, each bound to its own drive");
                DriveCard usbCard = cards.First(c => c.Disk.CommandId == usb.CommandId);
                Check(usbCard.Protect.Enabled && usbCard.Allow.Enabled && usbCard.Trust.Text == "Güveni kaldır", "UI trusted drive card has ON/OFF/revoke actions");
                apply.Invoke(form, new object[] { ui, null }); usbCard = cards.First(c => c.Disk.CommandId == usb.CommandId);
                Check(cards.Count == ui.Disks.Count && usbCard.Protect.Enabled && usbCard.Trust.Text == "Güveni kaldır", "UI card actions survive refresh");
                DriveCard system = cards.First(c => !c.Disk.Eligible);
                Check(!system.ActionsShown && !system.Protect.Enabled && !system.Allow.Enabled && !system.Trust.Enabled, "UI cannot mutate excluded system disk");
                DiskInfo uiUsb = ui.Disks.First(d => d.CommandId == usb.CommandId); string savedState = uiUsb.State; uiUsb.State = "KORUMA TAMAMLANMADI";
                apply.Invoke(form, new object[] { ui, null }); usbCard = cards.First(c => c.Disk.CommandId == usb.CommandId);
                Check(usbCard.StateColor != Theme.Green && usbCard.StateText == "KORUMA TAMAMLANMADI", "UI never shows incomplete protection as protected");
                uiUsb.State = savedState;
                apply.Invoke(form, new object[] { ui, null });
                ui.UpdatedUtc = DateTime.UtcNow.AddMinutes(-2).ToString("o");
                typeof(TrayForm).GetMethod("CheckStale", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form,null);
                Check(usbCard.StateText == "DOĞRULANAMADI", "timer invalidates old protection label");
                usbCard = cards.First(c => c.Disk.CommandId == usb.CommandId);
                Check(!usbCard.Protect.Enabled && !usbCard.Allow.Enabled && !usbCard.Trust.Enabled, "stale service snapshot disables device commands");
                Check(usbCard.StateColor == Theme.Muted, "stale service snapshot shows last state unverified, not colored");
                // İngilizce arayüz: durum kodu Türkçe kalır (mantık değişmez), ekrandaki metin çevrilir.
                ui.UpdatedUtc = DateTime.UtcNow.ToString("o"); apply.Invoke(form, new object[] { ui, null });
                L.Use("en"); usbCard = cards.First(c => c.Disk.CommandId == usb.CommandId);
                Check(usbCard.Trust.Text == "Remove trust" && usbCard.Protect.Text == "Protection ON" && usbCard.Allow.Text == "Protection OFF", "English UI translates card actions immediately");
                Check(Field<Label>(form, "headline").Text == "Drive control active" && usbCard.StateText == usbCard.Disk.State, "English UI keeps Turkish state codes for logic");
                Check(L.T("KORUMA TAMAMLANMADI") == "PROTECTION INCOMPLETE" && L.Msg("Disk taraması: Bağlantı değişti.") == "Disk scan: Connection changed.", "English UI translates service states and composite messages");
                Check(L.Msg("Birim açılamadı: \\\\?\\Volume{x}") == "Volume could not be opened: \\\\?\\Volume{x}", "unknown message parts are kept verbatim");
                L.Use("tr");
                Check(usbCard.Trust.Text == "Güveni kaldır" && Field<Label>(form, "headline").Text == "Sürücü denetimi etkin", "switching back to Turkish restores texts");
            }
            {
                string repo = UpdateCheck.DefaultRepo; Version cur = new Version(1, 3, 1, 0);
                Func<string, string> rel = tag => "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://github.com/" + repo + "/releases/tag/" + tag + "\"}";
                UpdateInfo newer = UpdateCheck.Parse(rel("v1.3.2"), repo, cur);
                Check(newer != null && UpdateCheck.Display(newer.Version) == "1.3.2" && newer.Url.EndsWith("/releases/tag/v1.3.2"), "update check reports newer GitHub release");
                Check(UpdateCheck.Parse(rel("v1.3.1"), repo, cur) == null && UpdateCheck.Parse(rel("1.3"), repo, cur) == null && UpdateCheck.Parse(rel("v1.2.9"), repo, cur) == null, "update check ignores same and older versions");
                Check(UpdateCheck.Parse("{\"tag_name\":\"v9.0\",\"draft\":false,\"prerelease\":true}", repo, cur) == null && UpdateCheck.Parse("{\"tag_name\":\"v9.0\",\"draft\":true}", repo, cur) == null, "update check ignores drafts and prereleases");
                UpdateInfo spoof = UpdateCheck.Parse("{\"tag_name\":\"v2.0.0\",\"html_url\":\"https://evil.example/x\"}", repo, cur);
                Check(spoof != null && spoof.Url == "https://github.com/" + repo + "/releases/latest", "update link limited to the project's GitHub releases");
                Check(UpdateCheck.Parse("{\"tag_name\":\"latest\"}", repo, cur) == null && UpdateCheck.ParseVersion("v1.4.0-beta") == new Version(1, 4, 0), "update check tolerates unusual tags");
            }
            Console.WriteLine("RESULT: " + passed + " checks passed. No real disk or registry mutation."); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}
