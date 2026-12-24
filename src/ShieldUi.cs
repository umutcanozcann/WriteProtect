using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace WriteProtect
{
    // Kalkanın engellediği ya da açmakta olduğu USB disk.
    public class ShieldCard : RoundPanel
    {
        public ShieldDevice Device { get; private set; }
        public readonly PillButton Open, Allow;
        public event Action<ShieldCard, string> Command;
        private readonly float k; private bool canOpen;
        public ShieldCard(float scale)
        {
            k = scale; Radius = S(14); Stroke = Theme.Accent; Margin = Padding.Empty;
            Open = new PillButton("", Theme.GreenButton, Color.White); Allow = new PillButton("", Theme.Chip, Theme.Text);
            Open.Click += (s, e) => Raise("open"); Allow.Click += (s, e) => Raise("allow"); Controls.AddRange(new Control[] { Open, Allow });
        }
        private int S(float v) { return (int)Math.Round(v * k); }
        private void Raise(string verb) { if (Device != null && Command != null) Command(this, verb); }
        public void Bind(ShieldDevice device, bool canOpen, bool allowed)
        {
            Device = device; this.canOpen = canOpen; bool working = device.State == "AÇILIYOR";
            Open.Text = L.T("Salt okunur aç"); Allow.Text = L.T("Orijinal sürücüyle aç"); Open.Visible = canOpen;
            Open.Enabled = allowed && !working; Allow.Enabled = allowed && !working; Invalidate();
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e); int pad = S(16), bh = S(34), w = Width - pad * 2;
            Allow.SetBounds(pad, Height - pad - bh, w, bh); Open.SetBounds(pad, Allow.Top - S(6) - bh, w, bh);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (Device == null) return;
            Graphics g = e.Graphics; int pad = S(16), w = Width - pad * 2; bool bad = Device.State == "HATA";
            TextRenderer.DrawText(g, Device.Name, Theme.CardName, new Rectangle(pad, pad, w, S(24)), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, L.T("Yeni USB disk · Windows açmadı"), Theme.Small, new Rectangle(pad, pad + S(24), w, S(18)), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Rectangle badge = new Rectangle(pad, pad + S(54), w, S(38)); Color back = bad ? Theme.RedBg : Theme.TrustChip, fore = bad ? Theme.Red : Theme.TrustText;
            using (System.Drawing.Drawing2D.GraphicsPath p = Theme.Round(badge, S(10))) using (SolidBrush b = new SolidBrush(back)) g.FillPath(b, p);
            TextRenderer.DrawText(g, (bad ? "⚠  " : "■  ") + L.T(Device.State == "HATA" ? "ENGELLENDİ" : Device.State), Theme.Badge, badge, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            string text = Device.Error != null ? L.Msg(Device.Error) : canOpen ? L.T("Diske hiçbir komut gönderilmedi. Salt okunur açarsanız yazma komutları diske ulaşmaz.") : L.T("Diske hiçbir komut gönderilmedi. Salt okunur açmak için usbipd-win ve usbip-win2 kurulmalı.");
            int top = badge.Bottom + S(10), bottom = (canOpen ? Open.Top : Allow.Top) - S(8);
            TextRenderer.DrawText(g, text, Theme.Small, new Rectangle(pad, top, w, Math.Max(0, bottom - top)), Device.Error != null ? Theme.Red : Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // Ekran ortasında beliren sınama sonucu; odağı çalmaz, kendiliğinden kapanır.
    public class CenterNotice : Form
    {
        private readonly Timer timer = new Timer { Interval = 1000 }; private int left;
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80; return p; } } // TOPMOST | TOOLWINDOW
        public CenterNotice(float k, string title, string text, Tone tone, int seconds, string action, Action run)
        {
            Func<float, int> S = v => (int)Math.Round(v * k); left = seconds;
            AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; BackColor = tone.Fore; Padding = new Padding(S(2)); Font = Theme.Body;
            int inner = S(560) - S(4) - S(104), textHeight = TextRenderer.MeasureText(text, Theme.Body, new Size(inner, 0), TextFormatFlags.WordBreak).Height;
            Size = new Size(S(560), S(136) + textHeight); Rectangle area = Screen.PrimaryScreen.WorkingArea; Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            Panel body = new Panel { Dock = DockStyle.Fill, BackColor = Color.White }; Controls.Add(body);
            body.Controls.Add(new Label { Text = tone.Glyph, Font = new Font("Segoe UI Symbol", 30), ForeColor = tone.Fore, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(S(12), S(14)), Size = new Size(S(66), S(66)) });
            body.Controls.Add(new Label { Text = title, Font = Theme.Title, ForeColor = tone.Fore, AutoEllipsis = true, Location = new Point(S(84), S(16)), Size = new Size(inner, S(36)) });
            body.Controls.Add(new Label { Text = text, ForeColor = Theme.Text, Location = new Point(S(86), S(58)), Size = new Size(inner, textHeight + S(4)) });
            PillButton close = new PillButton(L.T("Tamam"), Theme.Chip, Theme.Text) { Size = new Size(S(110), S(36)), Radius = S(10) }; close.Location = new Point(Width - S(4) - S(18) - close.Width, Height - S(4) - S(14) - close.Height); close.Click += (s, e) => Close(); body.Controls.Add(close);
            if (action != null)
            {
                PillButton go = new PillButton(action, Theme.Accent, Color.White) { Size = new Size(S(170), S(36)), Radius = S(10) }; go.Location = new Point(close.Left - S(8) - go.Width, close.Top);
                go.Click += (s, e) => { Close(); run(); }; body.Controls.Add(go);
            }
            timer.Tick += (s, e) => { if (--left <= 0) Close(); }; Shown += (s, e) => timer.Start(); FormClosed += (s, e) => timer.Dispose();
        }
        public static void Texts(SelfTestResult r, out string title, out string text, out Tone tone)
        {
            if (r.Outcome == "GÜVENLİ")
            {
                tone = Tone.Ok; title = L.T("Sisteminiz güvenli"); text = L.T("Bugünkü USB testi geçti: Yeni takılan deneme diskini Windows açmadı, diske hiçbir komut gitmedi.")
                    + (r.GateTested ? " " + L.T("Salt okunur açılan diskte gönderilen yazma komutu reddedildi, içerik değişmedi.") : "") + "\n" + L.T("Deneme sanal diskle yapılır; delil disklerinde donanımsal yazma engelleyici kullanın.");
            }
            else if (r.Outcome == "KORUMASIZ" && !r.ShieldOn)
            {
                tone = Tone.Warn; title = L.T("Yeni diskler ilk anda korunmuyor");
                text = (r.Writes > 0 ? L.F("Bugünkü USB testinde Windows, koruma devreye girmeden yeni takılan deneme diskine {0} yazma komutu gönderdi.", r.Writes) : L.T("Bugünkü USB testinde yazma görülmedi, ancak yeni diskler koruma devreye girmeden önce kısa süre yazılabilir."))
                    + " " + L.T("Yeni USB kalkanını açarsanız Windows yeni diskleri hiç açmaz.");
            }
            else if (r.Outcome == "KORUMASIZ") { tone = Tone.Bad; title = L.T("Güvenlik testi başarısız"); text = L.F("Kalkan açık olduğu hâlde deneme diskine {0} komut ulaştı ya da yazma reddedilmedi. Önemli bir diski takmayın.", r.Commands); }
            else { tone = Tone.Warn; title = L.T("USB testi yapılamadı"); text = L.T("Güvenlik durumu bugün doğrulanamadı.") + " " + L.Msg(r.Error ?? ""); }
        }
    }

    // Sürüm notları: güncelleme varken ya da yeni sürüm ilk kez açıldığında ne değiştiğini gösterir.
    public class NotesForm : Form
    {
        public NotesForm(float k, string title, string subtitle, string notes, string action, Action run)
        {
            Func<float, int> S = v => (int)Math.Round(v * k);
            Text = "WriteProtect"; AutoScaleMode = AutoScaleMode.None; Font = Theme.Body; Icon = Theme.AppIcon; BackColor = Theme.Window; ForeColor = Theme.Text; ClientSize = new Size(S(640), S(520)); MinimumSize = new Size(S(480), S(360)); StartPosition = FormStartPosition.CenterScreen; Padding = new Padding(S(24), S(20), S(24), S(18)); MaximizeBox = false; MinimizeBox = false;
            RoundPanel box = new RoundPanel { Dock = DockStyle.Fill, Fill = Color.White, Stroke = Theme.Border, Radius = S(12), Padding = new Padding(S(16), S(14), S(8), S(14)) };
            box.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, WordWrap = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Color.White, ForeColor = Theme.Text, Font = Theme.Body, ScrollBars = ScrollBars.Vertical, TabStop = false, Text = notes.Replace("\r\n", "\n").Replace("\n", "\r\n") });
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = S(54) };
            PillButton close = new PillButton(L.T(action == null ? "Tamam" : "Sonra"), Color.White, Theme.Text) { Outline = Theme.Border, Size = new Size(S(110), S(38)), Radius = S(10) }; close.Click += (s, e) => Close(); bottom.Controls.Add(close);
            PillButton go = null; if (action != null) { go = new PillButton(action, Theme.GreenButton, Color.White) { Size = new Size(S(190), S(38)), Radius = S(10) }; go.Click += (s, e) => { run(); Close(); }; bottom.Controls.Add(go); }
            bottom.Resize += (s, e) => { close.Location = new Point(bottom.Width - close.Width, S(16)); if (go != null) go.Location = new Point(close.Left - S(8) - go.Width, S(16)); };
            Controls.Add(box); Controls.Add(bottom);
            Controls.Add(new Label { Dock = DockStyle.Top, Height = S(34), ForeColor = Theme.Muted, Text = subtitle }); Controls.Add(new Label { Dock = DockStyle.Top, Height = S(40), Font = Theme.Title, Text = title }); CancelButton = close;
        }
        // İki dilli notlardan seçili dilin bölümünü alır; basit Markdown işaretlerini temizler.
        public static string Section(string body, bool english)
        {
            if (string.IsNullOrWhiteSpace(body)) return L.T("Bu sürüm için not yazılmamış.");
            string[] lines = body.Replace("\r", "").Split('\n'); string want = english ? "English" : "Türkçe";
            int from = Array.FindIndex(lines, l => l.Trim() == "## " + want), to = lines.Length;
            if (from >= 0) { int next = Array.FindIndex(lines, from + 1, l => l.StartsWith("## ")); if (next > 0) to = next; } else from = -1;
            StringBuilder text = new StringBuilder();
            foreach (string line in lines.Skip(from + 1).Take(to - from - 1))
            {
                string t = line.Replace("**", "").Replace("`", "").TrimEnd(); if (t.StartsWith("#")) t = t.TrimStart('#', ' '); if (t.StartsWith("- ")) t = "•  " + t.Substring(2); if (t.StartsWith("|")) continue; text.AppendLine(t);
            }
            string result = text.ToString().Trim(); return result.Length > 20000 ? result.Substring(0, 20000) + "…" : result;
        }
        public static string Local()
        {
            using (Stream s = typeof(NotesForm).Assembly.GetManifestResourceStream("notes.md")) using (StreamReader r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd();
        }
    }
}
