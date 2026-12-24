using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Reflection;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace WriteProtect
{
    // GitHub'daki son yayını denetler; yalnız haber verir, kendiliğinden indirmez ve kurmaz.
    // Kapatma: HKLM\SOFTWARE\WriteProtectGuard\UpdateCheck = 0 (ör. ağa çıkmaması gereken inceleme bilgisayarı).
    // Depo değiştirme: HKLM\SOFTWARE\WriteProtectGuard\UpdateRepo = "sahip/depo".
    public class UpdateInfo
    {
        public Version Version; public string Tag; public string Url; public string Name; public string Notes;
    }

    public static class UpdateCheck
    {
        public const string DefaultRepo = "umutcanozcann/WriteProtect";
        public static Version Current { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        public static bool Enabled
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(L.MachineKey))
                    {
                        object v = key == null ? null : key.GetValue("UpdateCheck");
                        return v == null || Convert.ToInt32(v) != 0;
                    }
                }
                catch { return true; }
            }
        }
        public static string Repo
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(L.MachineKey))
                    {
                        string v = key == null ? null : key.GetValue("UpdateRepo") as string;
                        if (!string.IsNullOrEmpty(v) && System.Text.RegularExpressions.Regex.IsMatch(v, "^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$")) return v;
                    }
                }
                catch { }
                return DefaultRepo;
            }
        }

        // Ağ isteği: yalnız genel GitHub API; kullanıcı ya da makine bilgisi gönderilmez.
        // Dönüş: daha yeni sürüm varsa bilgisi, yoksa null. Ağ/depo hatası istisna fırlatır.
        public static UpdateInfo Fetch()
        {
            string repo = Repo;
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + repo + "/releases/latest");
            request.UserAgent = "WriteProtect-UpdateCheck"; request.Accept = "application/vnd.github+json";
            request.Timeout = 10000; request.ReadWriteTimeout = 10000; request.AllowAutoRedirect = true;
            try
            {
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), System.Text.Encoding.UTF8))
                {
                    char[] buffer = new char[512 * 1024]; int read = reader.ReadBlock(buffer, 0, buffer.Length);
                    return Parse(new string(buffer, 0, read), repo, Current);
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound) return null; // henüz yayın yok
                throw;
            }
        }

        // Saf işlev (testlenir): yayın JSON'unu okur, taslak/ön sürümü ve eski sürümü eler,
        // bağlantıyı yalnız bu deponun GitHub sayfasıysa kabul eder.
        public static UpdateInfo Parse(string json, string repo, Version current)
        {
            Dictionary<string, object> release = new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>;
            if (release == null) return null;
            if (IsTrue(release, "draft") || IsTrue(release, "prerelease")) return null;
            string tag = Text(release, "tag_name");
            Version version = ParseVersion(tag);
            if (version == null || Normalize(version) <= Normalize(current)) return null;
            string url = Text(release, "html_url");
            string expected = "https://github.com/" + repo + "/releases/";
            if (url == null || !url.StartsWith(expected, StringComparison.OrdinalIgnoreCase)) url = "https://github.com/" + repo + "/releases/latest";
            return new UpdateInfo { Version = version, Tag = tag, Url = url, Name = Text(release, "name"), Notes = Text(release, "body") };
        }
        public static Version ParseVersion(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string t = tag.Trim();
            if (t.StartsWith("v", StringComparison.OrdinalIgnoreCase)) t = t.Substring(1);
            int dash = t.IndexOfAny(new[] { '-', '+', ' ' }); if (dash >= 0) t = t.Substring(0, dash);
            Version v; if (!Version.TryParse(t.Contains(".") ? t : t + ".0", out v)) return null;
            return v;
        }
        public static string Display(Version v)
        {
            Version n = Normalize(v);
            return n.Revision > 0 ? n.ToString(4) : n.ToString(3);
        }
        private static Version Normalize(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision)); }
        private static bool IsTrue(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
        private static string Text(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v as string : null; }
    }
}
