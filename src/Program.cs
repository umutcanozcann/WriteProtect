using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("WriteProtect")]
#if KERNEL_GATE
[assembly: System.Reflection.AssemblyVersion("2.0.0.4")]
#else
[assembly: System.Reflection.AssemblyVersion("3.0.1.0")]
#endif
[assembly: System.Reflection.AssemblyDescription("USB yazma koruma servisi ve sistem tepsisi")]

namespace WriteProtect
{
    public class GuardService : ServiceBase
    {
#if KERNEL_GATE
        public const string Id = "WriteProtectKernelLab";
#else
        public const string Id = "WriteProtectGuard";
#endif
        private Engine engine;
        private PipeServer server;
        private Thread worker;
        private DeviceWatcher watcher;
        private Shield shield;
        private readonly ManualResetEvent stop = new ManualResetEvent(false);
        private readonly AutoResetEvent changed = new AutoResetEvent(false);
        public GuardService() { ServiceName = Id; CanStop = true; CanShutdown = true; AutoLog = true; }
        protected override void OnStart(string[] args)
        {
#if KERNEL_GATE
            var security = new System.Security.AccessControl.DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            foreach (var sid in new[] { "S-1-5-18", "S-1-5-32-544" })
                security.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(
                    new SecurityIdentifier(sid), System.Security.AccessControl.FileSystemRights.FullControl,
                    System.Security.AccessControl.InheritanceFlags.ContainerInherit | System.Security.AccessControl.InheritanceFlags.ObjectInherit,
                    System.Security.AccessControl.PropagationFlags.None, System.Security.AccessControl.AccessControlType.Allow));
            Directory.CreateDirectory(Audit.DirectoryPath, security);
            var info = new DirectoryInfo(Audit.DirectoryPath);
            var owner = info.GetAccessControl().GetOwner(typeof(SecurityIdentifier)).Value;
            if ((info.Attributes & FileAttributes.ReparsePoint) != 0 || (owner != "S-1-5-18" && owner != "S-1-5-32-544"))
                throw new IOException("Kernel servis klasörü güvenilir değil.");
            info.SetAccessControl(security);
#endif
            engine = Program.CreateEngine();
#if !KERNEL_GATE
            shield = new Shield(Audit.DirectoryPath, Audit.Write); engine.Shield = shield;
#endif
            watcher = new DeviceWatcher(engine.NotifyRemoved, () => { changed.Set(); if (shield != null) shield.Wake(); });
            Audit.Write("service-start", "Yeni USB bağlantıları korumalı; güvenilir sürücüler yazılabilir. PID=" + Process.GetCurrentProcess().Id);
            server = new PipeServer(engine, false); server.Start();
            worker = new Thread(() =>
            {
                try { do { engine.Tick(); } while (WaitHandle.WaitAny(new WaitHandle[] { stop, changed }, 2000) != 0); }
                catch (Exception ex) { try { Audit.Write("fatal", ex.ToString()); } finally { Environment.Exit(1); } }
            }) { IsBackground = true, Name = "WriteProtect disk monitor" };
            worker.Start(); if (shield != null) shield.Start();
        }
        protected override void OnStop()
        {
            RequestAdditionalTime(20000);
            StopGuard();
        }
        private void StopGuard()
        {
            // Zorla çıkarma sırasında disk geçici çevrimdışıdır; yarıda kalmasın.
            for (int wait = 0; wait < 80 && engine != null && engine.EjectRunning; wait++) Thread.Sleep(100);
            stop.Set(); if (server != null) server.Dispose();
            if (watcher != null) watcher.Dispose(); if (shield != null) shield.Dispose();
            if (worker != null && !worker.Join(10000)) { ExitCode = 1; return; }
            Audit.Write("service-stop", "Mevcut disk durumları korundu. Yeni bağlantı denetimi servis başlayınca devam eder.");
        }
        protected override void OnShutdown() { StopGuard(); }
    }
    public static class Program
    {
        public static Engine CreateEngine()
        {
            string boot = WindowsStorage.BootId();
            return new Engine(new WindowsStorage(), new WindowsPolicy(), new Journal(Path.Combine(Audit.DirectoryPath, "ownership.json"), boot), new TrustedStore(Path.Combine(Audit.DirectoryPath, "trusted.json")), Audit.Write, () => DateTime.UtcNow, boot);
        }
        // Tek yönetici onayında: önce güvenli çıkarma, sürücü kullanımdaysa kullanıcıya sorup zorla. 2 = kullanıcı vazgeçti.
        private static int EjectCommand(string command)
        {
            string[] parts = command.Split(':');
            if (parts.Length != 2) throw new ArgumentException(command);
            bool force = parts[0] == "ejectforce";
            DiskInfo disk = PipeClient.Call("status", false).Disks.Find(d => d.CommandId == parts[1]);
            string name = disk == null ? "" : (disk.Name + "  (" + disk.Volumes + ")\n\n");
            string blockers = "";
            if (!force)
            {
                Status safe = EjectAndWait(command);
                if (safe.Ok) return 0;
                if (!safe.InUse) throw new IOException(safe.Message);
                blockers = Blockers.Describe(safe.Blockers) + "\n\n";
            }
            string question = name + (force ? "" : L.T("Sürücü kullanımda; Windows güvenli çıkarmayı reddetti.") + "\n\n" + blockers)
                + L.T("Zorla çıkarılsın mı? Bu sürücüdeki açık dosyalar kapatılır; programlarda kaydedilmemiş değişiklikler kaybolur. Süren kopyalama varsa yarım kalır.");
            if (MessageBox.Show(question, L.T("WriteProtect — Zorla çıkar"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly) != DialogResult.Yes) return 2;
            Status result = EjectAndWait("ejectforce:" + parts[1]);
            if (!result.Ok) throw new IOException(L.Msg(result.Message) + (result.InUse ? "\n\n" + Blockers.Describe(result.Blockers) : ""));
            return 0;
        }
        // Kalkan işlemleri serviste arka planda yürür; bitene kadar beklenir ve hata gösterilir.
        private static int ShieldCommand(string command)
        {
            Status s = PipeClient.Call(command, false); if (!s.Ok) throw new IOException(s.Message);
            DateTime limit = DateTime.UtcNow.AddMinutes(3); ShieldInfo info;
            do
            {
                if (DateTime.UtcNow > limit) throw new IOException("İşlem hâlâ bitmedi; sürücü yanıt vermiyor. Fişi çekmeyin.");
                Thread.Sleep(400); info = null; try { info = PipeClient.Call("status", false).Shield; } catch (System.TimeoutException) { }
            } while (info == null || info.Busy);
            if (info.Error != null) throw new IOException(info.Error); return 0;
        }
        private static int ForceProtect(string token)
        {
            DiskInfo disk = PipeClient.Call("status", false).Disks.Find(d => d.CommandId == token);
            string name = disk == null ? "" : (disk.Name + "  (" + disk.Volumes + ")\n\n");
            string question = name + L.T("Sürücü kullanımda; koruma güvenle uygulanamadı.") + "\n\n"
                + L.T("Zorla korumaya alınsın mı? Bekleyen veriler diske yazılır, bu sürücüdeki açık dosyalar kapatılır ve sürücü kısa süre kaybolup salt okunur geri gelir. Programlarda kaydedilmemiş değişiklikler kaybolur.");
            if (MessageBox.Show(question, L.T("WriteProtect — Zorla koruma"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2, MessageBoxOptions.DefaultDesktopOnly) != DialogResult.Yes) return 2;
            Status result = EjectAndWait("onforce:" + token);
            if (!result.Ok) throw new IOException(result.Message);
            return 0;
        }
        private static Status EjectAndWait(string command)
        {
            Status result = PipeClient.Call(command, false);
            DateTime limit = DateTime.UtcNow.AddMinutes(4);
            while (result.Pending)
            {
                if (DateTime.UtcNow > limit) throw new IOException("İşlem hâlâ bitmedi; sürücü yanıt vermiyor. Fişi çekmeyin.");
                Thread.Sleep(400);
                try { result = PipeClient.Call("ejectresult:" + command.Split(':')[1], false); }
                catch (System.TimeoutException) { } // kanal o an meşgul
            }
            return result;
        }
        public static bool IsAdmin() { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
        [STAThread]
        public static int Main(string[] args)
        {
            // --lang tr|en yalnız bu çalıştırmanın arayüz dilini seçer; kayıtlı tercihi değiştirmez.
            int langAt = Array.IndexOf(args, "--lang");
            if (langAt >= 0 && langAt + 1 < args.Length)
            {
                L.Use(args[langAt + 1]);
                string[] rest = new string[args.Length - 2];
                Array.Copy(args, 0, rest, 0, langAt); Array.Copy(args, langAt + 2, rest, langAt, args.Length - langAt - 2); args = rest;
            }
            try
            {
                if (args.Length > 0 && args[0] == "--service") { ServiceBase.Run(new GuardService()); return 0; }
                if (args.Length == 1 && args[0] == "--shield-off")
                {
                    // Kaldırma sırasında, servis dururken: ilke silinir, devralınan diskler orijinal sürücüsüne döner.
                    if (!IsAdmin()) throw new UnauthorizedAccessException("Yönetici yetkisi gerekli.");
                    new Shield(Audit.DirectoryPath, Audit.Write).TurnOff(); return 0;
                }
                if (args.Length > 0 && args[0] == "--restore")
                {
                    if (!IsAdmin()) throw new UnauthorizedAccessException("Yönetici yetkisi gerekli.");
                    using (ServiceController controller = new ServiceController(GuardService.Id))
                    { if (controller.Status != ServiceControllerStatus.Stopped) throw new InvalidOperationException("Önce servisi durdurun."); }
                    CreateEngine().RestoreForUninstall(); return 0;
                }
                if (args.Length == 2 && args[0] == "--command")
                {
                    if (!IsAdmin()) throw new UnauthorizedAccessException("Yönetici yetkisi gerekli.");
                    if (args[1].StartsWith("eject")) return EjectCommand(args[1]);
                    if (System.Text.RegularExpressions.Regex.IsMatch(args[1], "^(shield|shieldauto|dailytest|allow|open|take|selftest):")) return ShieldCommand(args[1]);
                    Status s = PipeClient.Call(args[1], false);
                    if (!s.Ok && s.InUse && args[1].StartsWith("on:")) return ForceProtect(args[1].Substring(3));
                    if (!s.Ok) throw new IOException(s.Message);
                    return 0;
                }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                bool created;
                using (Mutex mutex = new Mutex(true, "Local\\WriteProtect.Tray", out created))
                {
                    if (!created && Array.IndexOf(args, "--ui-smoke") < 0)
                    { MessageBox.Show(L.T("WriteProtect sistem tepsisinde zaten çalışıyor. Saat yanındaki simgeye çift tıklayın."), "WriteProtect"); return 0; }
                    string screenshot = args.Length == 2 && args[0] == "--ui-smoke" ? args[1] : null;
                    Application.Run(new TrayForm(Array.IndexOf(args, "--tray") >= 0, screenshot));
                }
                return 0;
            }
            catch (Exception ex)
            {
                if (Array.IndexOf(args, "--service") >= 0) { try { Audit.Write("fatal-start", ex.ToString()); } catch { } }
                else MessageBox.Show(L.Msg(ex.Message), L.T("WriteProtect — İşlem tamamlanamadı"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
