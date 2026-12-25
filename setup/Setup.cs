using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("WriteProtect Setup")]
[assembly: AssemblyProduct("WriteProtect")]
[assembly: AssemblyDescription("WriteProtect 3.0.2 kurulum programı / installer")]
[assembly: AssemblyVersion("3.0.2.0")]
[assembly: AssemblyFileVersion("3.0.2.0")]

namespace WriteProtect.Setup
{
    // Tek dosyalı kurulum: paket dosyaları bu exe'ye gömülüdür ("payload/<ad>").
    // Dosyalar yalnız SYSTEM/Yöneticilerin yazabildiği geçici klasöre çıkarılır, Install.ps1 SHA256SUMS ile bütünlüğü doğrular ve kurar.
    // Kullanım: WriteProtect-Setup.exe [--lang tr|en] [--quiet] [--no-launch]
    public static class Program
    {
        public const string Version = "3.0.2";
        [STAThread]
        public static int Main(string[] args)
        {
            string lang = null, screenshot = null; bool quiet = false, launch = true;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i].ToLowerInvariant();
                if ((a == "--lang" || a == "/lang") && i + 1 < args.Length) lang = args[++i].ToLowerInvariant();
                else if (a == "--quiet" || a == "/quiet" || a == "/s") quiet = true;
                else if (a == "--no-launch") launch = false;
                else if (a == "--screenshot" && i + 1 < args.Length) screenshot = args[++i];
            }
            if (lang != "tr" && lang != "en") lang = DefaultLanguage();
            if (quiet)
            {
                string output; int code = Installer.Run(lang, out output);
                Console.WriteLine(output);
                if (code == 0 && launch) Installer.LaunchUnelevated();
                return code;
            }
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            SetupForm form = new SetupForm(lang);
            if (screenshot != null)
            {
                // Yalnız görsel doğrulama: pencereyi çizer, dosyaya kaydeder, hiçbir şey kurmadan çıkar.
                form.Shown += (s, e) =>
                {
                    using (Bitmap bitmap = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(bitmap, new Rectangle(0, 0, form.Width, form.Height)); bitmap.Save(screenshot, System.Drawing.Imaging.ImageFormat.Png); }
                    form.Close();
                };
            }
            Application.Run(form);
            return 0;
        }
        public static string DefaultLanguage()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WriteProtectGuard"))
                {
                    string v = key == null ? null : key.GetValue("Language") as string;
                    if (v == "tr" || v == "en") return v;
                }
            }
            catch { }
            return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "tr" : "en";
        }
        public static string InstalledVersion()
        {
            try { using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WriteProtectGuard")) return key == null ? null : key.GetValue("InstalledVersion") as string; }
            catch { return null; }
        }
    }

    public static class Installer
    {
        public static string Target { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WriteProtect"); } }
        public static IEnumerable<string> PayloadNames()
        {
            const string prefix = "payload/";
            return Assembly.GetExecutingAssembly().GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).Select(n => n.Substring(prefix.Length));
        }
        // Sonuç kodu: 0 başarı, diğerleri hata. output: Install.ps1 çıktısı veya hata metni.
        public static int Run(string lang, out string output)
        {
            string work = null;
            try
            {
                if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
                    throw new UnauthorizedAccessException(lang == "en" ? "Administrator rights are required." : "Yönetici yetkisi gerekli.");
                work = CreatePrivateFolder();
                List<string> names = PayloadNames().ToList();
                foreach (string name in new[] { "WriteProtect.exe", "Install.ps1", "SHA256SUMS.txt" })
                    if (!names.Contains(name)) throw new InvalidDataException((lang == "en" ? "Installer payload is incomplete: " : "Kurulum paketi eksik: ") + name);
                foreach (string name in names)
                {
                    if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.Contains("..")) throw new InvalidDataException("payload: " + name);
                    using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload/" + name))
                    using (FileStream dest = new FileStream(Path.Combine(work, name), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        source.CopyTo(dest);
                }
                string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
                ProcessStartInfo info = new ProcessStartInfo(powershell, "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(work, "Install.ps1") + "\" -NoTray -Quiet -Language " + lang)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8, WorkingDirectory = work
                };
                using (Process p = Process.Start(info))
                {
                    Task<string> err = p.StandardError.ReadToEndAsync();
                    string stdout = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    string stderr = err.Result;
                    output = (stdout + "\n" + stderr).Trim();
                    return p.ExitCode;
                }
            }
            catch (Exception ex) { output = ex.Message; return 1; }
            finally
            {
                if (work != null) try { Directory.Delete(work, true); } catch { }
            }
        }
        // Yalnız SYSTEM ve Yöneticiler erişebilir; yükseltilmemiş bir süreç dosyaları kurulumdan önce değiştiremez.
        private static string CreatePrivateFolder()
        {
            string path = Path.Combine(Path.GetTempPath(), "WriteProtect-Setup-" + Guid.NewGuid().ToString("N"));
            if (Directory.Exists(path) || File.Exists(path)) throw new IOException("Temp: " + path);
            DirectorySecurity security = new DirectorySecurity();
            security.SetAccessRuleProtection(true, false);
            foreach (WellKnownSidType sid in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid })
                security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
            DirectoryInfo dir = Directory.CreateDirectory(path, security);
            if ((dir.Attributes & FileAttributes.ReparsePoint) != 0 || dir.EnumerateFileSystemInfos().Any()) throw new IOException("Temp: " + path);
            return path;
        }
        // Tepsi uygulaması yükseltilmiş kurulumdan değil, oturum kullanıcısının yetkisiyle başlasın.
        public static void LaunchUnelevated()
        {
            string exe = Path.Combine(Target, "WriteProtect.exe");
            if (!File.Exists(exe)) return;
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + exe + "\"") { UseShellExecute = false }); }
            catch { }
        }
    }

    public class SetupForm : Form
    {
        private string lang;
        private readonly Label title, lead, warn, langLabel, status, version;
        private readonly RadioButton tr, en;
        private readonly CheckBox launch;
        private readonly Button install, cancel;
        private bool done, running;
        private static readonly Color Accent = Color.FromArgb(31, 94, 255), Ink = Color.FromArgb(29, 37, 51), Muted = Color.FromArgb(95, 107, 126), Back = Color.FromArgb(243, 244, 247);
        private static readonly Color WarnBack = Color.FromArgb(254, 243, 199), WarnInk = Color.FromArgb(120, 53, 15);

        public SetupForm(string language)
        {
            lang = language;
            AutoScaleMode = AutoScaleMode.Font; Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back; ForeColor = Ink; ClientSize = new Size(620, 470); Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Shield; Padding = new Padding(24, 18, 24, 16);

            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, BackColor = Back };
            for (int i = 0; i < 6; i++) layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            title = new Label { AutoSize = true, Font = new Font("Segoe UI", 16, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4) };
            version = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(2, 0, 0, 12) };
            FlowLayoutPanel langRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
            langLabel = new Label { AutoSize = true, Margin = new Padding(0, 6, 12, 0), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            tr = new RadioButton { Text = "Türkçe", AutoSize = true, Checked = lang == "tr" };
            en = new RadioButton { Text = "English", AutoSize = true, Checked = lang == "en", Margin = new Padding(12, 3, 3, 3) };
            tr.CheckedChanged += (s, e) => { if (tr.Checked) { lang = "tr"; ApplyTexts(); } };
            en.CheckedChanged += (s, e) => { if (en.Checked) { lang = "en"; ApplyTexts(); } };
            langRow.Controls.AddRange(new Control[] { langLabel, tr, en });
            lead = new Label { AutoSize = true, MaximumSize = new Size(570, 0), Margin = new Padding(0, 0, 0, 12) };
            warn = new Label { AutoSize = true, MaximumSize = new Size(570, 0), BackColor = WarnBack, ForeColor = WarnInk, Padding = new Padding(12, 10, 12, 10), Margin = new Padding(0, 0, 0, 12) };
            launch = new CheckBox { AutoSize = true, Checked = true, Margin = new Padding(0, 0, 0, 8) };
            status = new Label { AutoSize = true, MaximumSize = new Size(570, 0), ForeColor = Muted };
            layout.Controls.Add(title, 0, 0); layout.Controls.Add(version, 0, 1); layout.Controls.Add(langRow, 0, 2);
            layout.Controls.Add(lead, 0, 3); layout.Controls.Add(warn, 0, 4); layout.Controls.Add(launch, 0, 5); layout.Controls.Add(status, 0, 6);

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, BackColor = Back, Padding = new Padding(0, 8, 0, 0) };
            install = new Button { Size = new Size(140, 36), BackColor = Accent, ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            install.FlatAppearance.BorderSize = 0;
            cancel = new Button { Size = new Size(110, 36), FlatStyle = FlatStyle.Flat, BackColor = Color.White, Margin = new Padding(0, 3, 10, 3) };
            cancel.FlatAppearance.BorderColor = Color.FromArgb(211, 216, 225);
            install.Click += (s, e) => { if (done) Close(); else Install(); };
            cancel.Click += (s, e) => Close();
            buttons.Controls.AddRange(new Control[] { install, cancel });
            Controls.Add(buttons);
            AcceptButton = install; CancelButton = cancel;
            FormClosing += (s, e) => { if (running) e.Cancel = true; };
            ApplyTexts();
        }
        private string T(string trText, string enText) { return lang == "en" ? enText : trText; }
        private void ApplyTexts()
        {
            string installed = Program.InstalledVersion();
            Text = T("WriteProtect Kurulumu", "WriteProtect Setup");
            title.Text = T("WriteProtect " + Program.Version + " kurulumu", "WriteProtect " + Program.Version + " setup");
            version.Text = T("Hedef: ", "Target: ") + Installer.Target + (installed == null ? "" : T("   ·   Kurulu sürüm: ", "   ·   Installed version: ") + installed);
            langLabel.Text = T("Arayüz dili:", "Interface language:");
            lead.Text = T("Sürücü bazında USB yazma koruması. Arka planda bir Windows servisi (WriteProtectGuard) ve oturumda sistem tepsisi uygulaması kurulur. Seçtiğiniz dil varsayılan olur; her kullanıcı uygulamada değiştirebilir.",
                          "Per-drive USB write protection. A Windows service (WriteProtectGuard) runs in the background and a system tray application runs in the user session. The language you choose becomes the default; each user can change it in the application.");
            warn.Text = T("Dikkat: Kurulumdan hemen sonra bağlı ve güvenilir kaydı olmayan USB diskler salt okunur yapılır. Açık dosyaları önce kapatın.\nBu yazılım donanımsal adli yazma engelleyici değildir; yeni diske koruma, servis aygıtı algıladıktan sonra uygulanır.",
                           "Note: Right after installation, connected USB disks without a trust record are made read-only. Close open files first.\nThis software is not a hardware forensic write blocker; protection of a new disk is applied after the service detects the device.");
            launch.Text = T("Kurulumdan sonra WriteProtect'i aç", "Open WriteProtect after installation");
            if (!done && !running) { install.Text = installed == null ? T("Kur", "Install") : T("Güncelle", "Update"); status.Text = ""; }
            else if (done) install.Text = T("Bitir", "Finish");
            cancel.Text = T("İptal", "Cancel");
        }
        private async void Install()
        {
            running = true; install.Enabled = cancel.Enabled = tr.Enabled = en.Enabled = launch.Enabled = false;
            status.ForeColor = Muted; status.Text = T("Kuruluyor… Servis durdurulup yeniden başlatılabilir.", "Installing… The service may be stopped and restarted.");
            UseWaitCursor = true;
            string output = null; int code = 1; string chosen = lang;
            try { code = await Task.Run(() => Installer.Run(chosen, out output)); }
            finally { UseWaitCursor = false; running = false; }
            if (code == 0)
            {
                done = true; status.ForeColor = Color.FromArgb(21, 128, 61);
                status.Text = "✓  " + T("Kurulum tamamlandı. Yeni bağlantılar korumalı; güvenilir sürücüler yazılabilir.", "Installation complete. New connections are protected; trusted drives are writable.");
                if (launch.Checked) Installer.LaunchUnelevated();
                install.Enabled = true; ApplyTexts(); cancel.Visible = false;
            }
            else
            {
                status.ForeColor = Color.FromArgb(185, 28, 28);
                status.Text = T("Kurulum tamamlanamadı: ", "Installation could not be completed: ") + (string.IsNullOrWhiteSpace(output) ? "?" : output);
                install.Enabled = cancel.Enabled = tr.Enabled = en.Enabled = launch.Enabled = true; ApplyTexts();
                status.Text = T("Kurulum tamamlanamadı: ", "Installation could not be completed: ") + (string.IsNullOrWhiteSpace(output) ? "?" : output);
                status.ForeColor = Color.FromArgb(185, 28, 28);
            }
        }
    }
}
