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
[assembly: System.Reflection.AssemblyVersion("1.3.1.0")]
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
            watcher = new DeviceWatcher(engine.NotifyRemoved, () => changed.Set());
            Audit.Write("service-start", "Yeni USB bağlantıları korumalı; güvenilir sürücüler yazılabilir. PID=" + Process.GetCurrentProcess().Id);
            server = new PipeServer(engine, false); server.Start();
            worker = new Thread(() =>
            {
                try { do { engine.Tick(); } while (WaitHandle.WaitAny(new WaitHandle[] { stop, changed }, 2000) != 0); }
                catch (Exception ex) { try { Audit.Write("fatal", ex.ToString()); } finally { Environment.Exit(1); } }
            }) { IsBackground = true, Name = "WriteProtect disk monitor" };
            worker.Start();
        }
        protected override void OnStop()
        {
            RequestAdditionalTime(20000);
            StopGuard();
        }
        private void StopGuard()
        {
            stop.Set(); if (server != null) server.Dispose();
            if (watcher != null) watcher.Dispose();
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
                    Status s = PipeClient.Call(args[1], false);
                    if (!s.Ok || !s.Healthy) throw new IOException(s.Message + "\n" + s.Error);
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
