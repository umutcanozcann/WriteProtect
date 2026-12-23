using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Management;
using System.Text;

namespace WriteProtect
{
    // Çıkarmayı engelleyen süreç. Shares yalnız System (PID 4) için doldurulur: olası neden, kesin tespit değildir.
    public class Blocker
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public List<string> Shares { get; set; }
    }

    // Windows, reddettiği her çıkarma isteğinde engelleyen süreci System günlüğüne yazar (Kernel-PnP, olay 225).
    public static class Blockers
    {
        public static List<Blocker> Find(string deviceId, DateTime sinceUtc, string volumes)
        {
            List<Blocker> found = new List<Blocker>();
            try
            {
                string query = "*[System[Provider[@Name='Microsoft-Windows-Kernel-PnP'] and (EventID=225) and TimeCreated[@SystemTime>='"
                    + sinceUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", System.Globalization.CultureInfo.InvariantCulture) + "']]]";
                // Olay günlüğe kısa gecikmeyle düşer.
                for (int attempt = 0; attempt < 5 && found.Count == 0; attempt++)
                {
                    if (attempt > 0) System.Threading.Thread.Sleep(200);
                    using (EventLogReader reader = new EventLogReader(new EventLogQuery("System", PathType.LogName, query)))
                        for (EventRecord record = reader.ReadEvent(); record != null; record = reader.ReadEvent())
                            using (record)
                            {
                                IList<EventProperty> p = record.Properties;
                                if (p.Count >= 5) Add(found, Convert.ToInt32(p[0].Value), Convert.ToString(p[2].Value), Convert.ToString(p[4].Value), deviceId);
                            }
                }
                Blocker system = found.FirstOrDefault(b => b.Pid == 4);
                if (system != null) system.Shares = Shares(volumes);
            }
            catch { /* Yalnız bilgi amaçlı; okunamazsa çıkarma sonucu değişmez. */ }
            return found;
        }
        public static void Add(List<Blocker> list, int pid, string process, string eventDevice, string deviceId)
        {
            if (!string.Equals((eventDevice ?? "").TrimEnd('\0'), deviceId, StringComparison.OrdinalIgnoreCase) || list.Any(b => b.Pid == pid)) return;
            string name = (process ?? "").TrimEnd('\0'); int slash = name.LastIndexOf('\\');
            list.Add(new Blocker { Pid = pid, Name = slash >= 0 ? name.Substring(slash + 1) : name });
        }
        private static List<string> Shares(string volumes)
        {
            string[] roots = (volumes ?? "").Split(',').Select(v => v.Trim()).Where(v => v.Length == 2).ToArray();
            List<string> shares = new List<string>();
            using (ManagementObjectSearcher search = new ManagementObjectSearcher("SELECT Name,Path FROM Win32_Share WHERE Type=0"))
            using (ManagementObjectCollection rows = search.Get())
                foreach (ManagementObject row in rows) using (row)
                {
                    string path = Convert.ToString(row["Path"]);
                    if (roots.Any(r => path.StartsWith(r, StringComparison.OrdinalIgnoreCase))) shares.Add(Convert.ToString(row["Name"]));
                }
            return shares;
        }
        // Pencerede gösterilen liste; engelleyen bilinmiyorsa bunu açıkça söyler.
        public static string Describe(List<Blocker> blockers)
        {
            if (blockers == null || blockers.Count == 0) return L.T("Engelleyen program Windows kaydında bulunamadı.");
            StringBuilder text = new StringBuilder(L.T("Engelleyen programlar:"));
            foreach (Blocker b in blockers)
            {
                string name = b.Pid == 4 ? L.T("Windows (System)") : string.Equals(b.Name, "explorer.exe", StringComparison.OrdinalIgnoreCase) ? L.T("Windows Gezgini (explorer.exe)") : b.Name;
                text.Append("\n  •  " + name + ", PID " + b.Pid);
                if (b.Shares != null && b.Shares.Count > 0) text.Append("\n      " + L.F("Olası neden: ağ paylaşımı ({0})", string.Join(", ", b.Shares)));
            }
            return text.ToString();
        }
    }
}
