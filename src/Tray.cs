using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WriteProtect
{
    // Kart Izgarası (açık tema) — tasarım 2. Renkler ve yazı tipleri tek yerde.
    public static class Theme
    {
        public static readonly Color Window = Color.FromArgb(243, 244, 247);
        public static readonly Color Card = Color.White;
        public static readonly Color CardOut = Color.FromArgb(236, 238, 242);
        public static readonly Color Text = Color.FromArgb(29, 37, 51);
        public static readonly Color Muted = Color.FromArgb(95, 107, 126);
        public static readonly Color Border = Color.FromArgb(211, 216, 225);
        public static readonly Color Chip = Color.FromArgb(234, 237, 243);
        public static readonly Color ChipText = Color.FromArgb(61, 72, 89);
        public static readonly Color Accent = Color.FromArgb(31, 94, 255);
        public static readonly Color TrustChip = Color.FromArgb(219, 230, 255);
        public static readonly Color TrustText = Color.FromArgb(31, 63, 153);
        public static readonly Color Green = Color.FromArgb(21, 128, 61);
        public static readonly Color GreenBg = Color.FromArgb(220, 252, 231);
        public static readonly Color GreenButton = Color.FromArgb(22, 163, 74);
        public static readonly Color Amber = Color.FromArgb(180, 83, 9);
        public static readonly Color AmberBg = Color.FromArgb(254, 243, 199);
        public static readonly Color AmberButton = Color.FromArgb(245, 158, 11);
        public static readonly Color AmberInk = Color.FromArgb(35, 20, 0);
        public static readonly Color Red = Color.FromArgb(185, 28, 28);
        public static readonly Color RedBg = Color.FromArgb(254, 226, 226);
        public static readonly Color MutedBg = Color.FromArgb(226, 229, 235);
        public static readonly Font Title = new Font("Segoe UI", 17, FontStyle.Bold);
        public static readonly Font Heading = new Font("Segoe UI", 12.5f, FontStyle.Bold);
        public static readonly Font CardName = new Font("Segoe UI", 11, FontStyle.Bold);
        public static readonly Font Body = new Font("Segoe UI", 9.5f);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Badge = new Font("Segoe UI", 10, FontStyle.Bold);
        public static readonly Font BadgeSmall = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        public static readonly Font Button = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        public static readonly Font Glyph = new Font("Segoe UI Symbol", 17);
        public static readonly Font Logo = new Font("Segoe UI", 16, FontStyle.Bold);
        public static readonly Icon AppIcon = LoadIcon();
        private static Icon LoadIcon()
        {
            using (Stream stream = typeof(Theme).Assembly.GetManifestResourceStream("app.ico"))
                return stream == null ? SystemIcons.Shield : new Icon(stream);
        }
        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath(); float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path;
        }
        public static Color Blend(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    }

    // Durum tonu: renk yanında simge + metin taşır; durum yalnız renkle anlatılmaz.
    public struct Tone
    {
        public Color Fore; public Color Back; public string Glyph;
        public static readonly Tone Ok = new Tone { Fore = Theme.Green, Back = Theme.GreenBg, Glyph = "✓" };
        public static readonly Tone Warn = new Tone { Fore = Theme.Amber, Back = Theme.AmberBg, Glyph = "!" };
        public static readonly Tone Bad = new Tone { Fore = Theme.Red, Back = Theme.RedBg, Glyph = "⚠" };
        public static readonly Tone Neutral = new Tone { Fore = Theme.Muted, Back = Theme.MutedBg, Glyph = "—" };
    }

    public class RoundPanel : Panel
    {
        public int Radius = 14; public Color Fill = Color.White; public Color Stroke = Color.Empty; public float StrokeWidth = 1;
        public RoundPanel() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float inset = Stroke.IsEmpty ? 0 : StrokeWidth / 2f;
            using (GraphicsPath path = Theme.Round(new RectangleF(inset, inset, Width - 1 - inset * 2, Height - 1 - inset * 2), Radius))
            {
                using (SolidBrush brush = new SolidBrush(Fill)) e.Graphics.FillPath(brush, path);
                if (!Stroke.IsEmpty) using (Pen pen = new Pen(Stroke, StrokeWidth)) e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }
    }

    public class PillButton : Button
    {
        public Color Fill; public Color Ink; public Color Outline = Color.Empty; public int Radius = 9;
        private bool hover;
        public PillButton(string text, Color fill, Color ink)
        {
            Text = text; Fill = fill; Ink = ink; FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand; Font = Theme.Button; UseVisualStyleBackColor = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }
        private Color Surround() { RoundPanel panel = Parent as RoundPanel; return panel != null ? panel.Fill : Parent != null ? Parent.BackColor : BackColor; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Color back = Surround(); g.Clear(back); g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = !Enabled ? Theme.Blend(Fill, back, 0.55f) : hover ? Theme.Blend(Fill, Color.Black, 0.07f) : Fill;
            Color ink = Enabled ? Ink : Theme.Blend(Ink, back, 0.55f);
            using (GraphicsPath path = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 2, Height - 2), Radius))
            {
                using (SolidBrush brush = new SolidBrush(fill)) g.FillPath(brush, path);
                if (!Outline.IsEmpty) using (Pen pen = new Pen(Outline)) g.DrawPath(pen, path);
                if (Focused && ShowFocusCues) using (Pen pen = new Pen(Theme.Accent, 2)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    // Bir sürücünün kartı: durum, birim bilgisi ve yalnız bu sürücüye giden komut düğmeleri.
    public class DriveCard : RoundPanel
    {
        public DiskInfo Disk { get; private set; }
        public long ShieldRefused;
        public string StateText { get; private set; }
        public Color StateColor { get { return tone.Fore; } }
        public bool ActionsShown { get; private set; }
        public readonly PillButton Protect;
        public readonly PillButton Allow;
        public readonly PillButton Trust;
        public readonly PillButton Eject;
        public event Action<DriveCard, string> Command;
        private readonly float k;
        private readonly ToolTip tips;
        private Tone tone;
        private string fileSystem;
        private string trustText;
        private bool connected;
        public DriveCard(float scale, ToolTip tips)
        {
            k = scale; this.tips = tips; Radius = S(14); Stroke = Theme.Border; Margin = Padding.Empty;
            Protect = new PillButton(L.T("Koruma AÇ"), Theme.GreenButton, Color.White);
            Allow = new PillButton(L.T("Koruma KAPA"), Theme.AmberButton, Theme.AmberInk);
            Trust = new PillButton(L.T("Güvenilir yap"), Theme.Chip, Theme.Text);
            Eject = new PillButton(L.T("⏏  Çıkar"), Theme.Chip, Theme.Text); Eject.Click += (s, e) => Raise("eject");
            Protect.Click += (s, e) => Raise("on"); Allow.Click += (s, e) => Raise("off");
            Trust.Click += (s, e) => Raise(Disk != null && Disk.ShieldId != null ? "allow" : Disk != null && Disk.Trusted ? "untrust" : "trust");
            Controls.AddRange(new Control[] { Protect, Allow, Trust, Eject });
        }
        private int S(float v) { return (int)Math.Round(v * k); }
        private void Raise(string verb) { if (Disk != null && Disk.CommandId != null && Command != null) Command(this, verb); }
        public void Bind(DiskInfo disk, bool connected, bool verified, bool commandsAllowed)
        {
            Disk = disk; this.connected = connected;
            Protect.Text = L.T("Koruma AÇ"); Allow.Text = L.T("Koruma KAPA");
            tips.SetToolTip(Protect, L.T("Sürücüyü salt okunur yapar; disk ve dosya sistemi katmanında doğrulanır."));
            tips.SetToolTip(Allow, L.T("Bu sürücü bu bağlantı boyunca yazılabilir olur."));
            StateText = connected && !verified && disk.Eligible ? "DOĞRULANAMADI" : connected ? disk.State : disk.Eligible ? (disk.ReadOnly ? "Salt okunur (envanter)" : "Yazılabilir (envanter)") : "KAPSAM DIŞI";
#if KERNEL_GATE
            if (connected && verified && disk.Eligible && disk.KernelBlocked.HasValue &&
                (StateText == "KORUMA AÇIK" || StateText == "KORUMA KAPALI"))
                StateText = disk.KernelBlocked.Value ? "KERNEL KORUMALI" : "KERNEL İZİNLİ";
#endif
            // Güncel doğrulama yoksa son bilinen durum yeşil/turuncu gösterilmez; "?" ile soluk gösterilir.
            tone = !disk.Eligible ? Tone.Neutral : !connected || !verified ? new Tone { Fore = Theme.Muted, Back = Theme.MutedBg, Glyph = "?" }
                : StateText == "KORUMA AÇIK" || StateText == "KERNEL KORUMALI" ? Tone.Ok : StateText == "KORUMA KAPALI" || StateText == "KERNEL İZİNLİ" ? new Tone { Fore = Theme.Amber, Back = Theme.AmberBg, Glyph = "✎" } : StateText == "ÇIKARILIYOR" || StateText == "KORUMA UYGULANIYOR" ? new Tone { Fore = Theme.Accent, Back = Theme.TrustChip, Glyph = "…" } : Tone.Bad;
            fileSystem = !verified || disk.VolumeStates == null || disk.VolumeStates.Count == 0 ? "—" : string.Join(", ", disk.VolumeStates.Select(v => (v.FileSystem ?? "?") + L.T(v.ReadOnly == true ? " / Salt okunur" : v.ReadOnly == false ? " / Yazılabilir" : " / Belirsiz")));
            trustText = !connected || !disk.Eligible || Working(disk) ? null : L.T(disk.Trusted ? "★ GÜVENİLİR" : disk.CanTrust ? "Standart" : "Kimlik yetersiz");
            Fill = disk.Eligible ? Theme.Card : Theme.CardOut; Stroke = disk.Eligible ? Theme.Border : Color.Empty;
            ActionsShown = disk.Eligible; bool shield = disk.ShieldId != null; Trust.Visible = ActionsShown; Protect.Visible = Allow.Visible = Eject.Visible = ActionsShown && !shield; if (shield && StateText == "KORUMA AÇIK") StateText = "SALT OKUNUR KALKAN"; if (shield) trustText = null;
            Eject.Text = L.T("⏏  Çıkar"); tips.SetToolTip(Eject, L.T("USB aygıtını çıkarır. Sürücü kullanımdaysa zorla çıkarma için onay sorulur."));
            Trust.Text = shield ? L.T("Orijinal sürücüyle aç") : L.T(connected && disk.Trusted ? "Güveni kaldır" : "Güvenilir yap");
            tips.SetToolTip(Trust, L.T(disk.Trusted ? "Kalıcı güveni kaldırır; sonraki bağlantıda sürücü korumalı başlar." : disk.CanTrust ? "Tercih sonraki bağlantılarda ve PC açılışında da geçerli." : "Seri numarası/kimliği yetersiz; güvenilir yapılamaz."));
            tips.SetToolTip(this, disk.Error != null ? L.Msg(disk.Error) : L.T(disk.Eligible ? "Yalnızca bu sürücüye işlem uygulanır." : "Dahili / sistem / kritik disk; değiştirilmez."));
            SetCommandsAllowed(commandsAllowed); Invalidate();
        }
        private static bool Working(DiskInfo d) { return d.State == "ÇIKARILIYOR" || d.State == "KORUMA UYGULANIYOR"; }
        public void SetCommandsAllowed(bool allowed)
        {
            bool can = allowed && Disk != null && Disk.Eligible && Disk.CommandId != null && !Working(Disk);
            Protect.Enabled = can; Allow.Enabled = can; Trust.Enabled = can && (Disk.CanTrust || Disk.Trusted || Disk.ShieldId != null); Eject.Enabled = can;
        }
        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int pad = S(16), bh = S(34), gap = S(6), w = Width - pad * 2;
            int ew = (int)(w * 0.42f); bool alone = Disk != null && Disk.ShieldId != null; Trust.SetBounds(pad, Height - pad - bh, alone ? w : w - ew - gap, bh); Eject.SetBounds(Trust.Right + gap, Trust.Top, ew, bh);
            Allow.SetBounds(pad, Trust.Top - gap - bh, w, bh);
            Protect.SetBounds(pad, Allow.Top - gap - bh, w, bh);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Disk == null) return;
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = S(16), x = pad, y = pad, w = Width - pad * 2;
            // Sürücü simgesi
            Rectangle icon = new Rectangle(x, y, S(40), S(40));
            using (GraphicsPath p = Theme.Round(icon, S(10))) using (SolidBrush b = new SolidBrush(tone.Back)) g.FillPath(b, p);
            using (GraphicsPath p = Theme.Round(new RectangleF(icon.X + S(9), icon.Y + S(14), S(22), S(12)), S(3))) using (Pen pen = new Pen(tone.Fore, Math.Max(1.5f, 1.6f * k))) g.DrawPath(pen, p);
            using (SolidBrush b = new SolidBrush(tone.Fore)) g.FillEllipse(b, icon.X + S(24), icon.Y + S(18.5f), S(3.5f), S(3.5f));
            int tx = x + S(50);
            TextRenderer.DrawText(g, Disk.Name ?? L.T("Bilinmeyen aygıt"), Theme.CardName, new Rectangle(tx, y - S(1), Width - tx - pad, S(24)), Disk.Eligible ? Theme.Text : Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            string meta = "Disk " + Disk.Number + " · " + (string.IsNullOrEmpty(Disk.Volumes) ? L.T("birim yok") : Disk.Volumes) + " · " + (Disk.Size / 1073741824.0).ToString("0.0") + " GiB";
            TextRenderer.DrawText(g, meta, Theme.Small, new Rectangle(tx, y + S(23), Width - tx - pad, S(18)), Theme.Muted, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            // Durum rozeti
            y += S(54); Rectangle badge = new Rectangle(x, y, w, S(38));
            using (GraphicsPath p = Theme.Round(badge, S(10))) using (SolidBrush b = new SolidBrush(tone.Back)) g.FillPath(b, p);
            string badgeText = tone.Glyph + "  " + L.T(StateText); Font badgeFont = Theme.Badge;
            if (TextRenderer.MeasureText(g, badgeText, badgeFont, Size.Empty, TextFormatFlags.NoPadding).Width > badge.Width - S(16)) badgeFont = Theme.BadgeSmall;
            bool badgeFits = TextRenderer.MeasureText(g, badgeText, badgeFont, Size.Empty, TextFormatFlags.NoPadding).Width <= badge.Width - S(16);
            TextRenderer.DrawText(g, badgeText, badgeFont, Rectangle.Inflate(badge, -S(6), 0), tone.Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | (badgeFits ? TextFormatFlags.SingleLine : TextFormatFlags.WordBreak) | TextFormatFlags.EndEllipsis);
            // Etiketler
            y = badge.Bottom + S(10); int cx = x, ch = S(22);
            List<KeyValuePair<string, bool>> chips = new List<KeyValuePair<string, bool>>();
            if (fileSystem != "—") chips.Add(new KeyValuePair<string, bool>(fileSystem, false));
            if (Disk.ShieldId != null) chips.Add(new KeyValuePair<string, bool>(L.F("Reddedilen yazma: {0}", ShieldRefused), false));
            if (trustText != null) chips.Add(new KeyValuePair<string, bool>(trustText, Disk.Trusted));
            foreach (KeyValuePair<string, bool> chip in chips)
            {
                int cw = Math.Min(w, TextRenderer.MeasureText(g, chip.Key, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + S(16));
                if (cx > x && cx + cw > x + w) { cx = x; y += ch + S(6); }
                Rectangle r = new Rectangle(cx, y, cw, ch);
                using (GraphicsPath p = Theme.Round(r, S(6))) using (SolidBrush b = new SolidBrush(chip.Value ? Theme.TrustChip : Theme.Chip)) g.FillPath(b, p);
                TextRenderer.DrawText(g, chip.Key, Theme.Small, r, chip.Value ? Theme.TrustText : Theme.ChipText, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                cx += cw + S(6);
            }
            if (chips.Count > 0) y += ch + S(10);
            int bottom = ActionsShown ? Protect.Top - S(8) : Height - pad;
            if (!Disk.Eligible)
                TextRenderer.DrawText(g, L.T("Dahili / sistem / kritik disk. Değiştirilmez."), Theme.Small, new Rectangle(x, bottom - S(36), w, S(36)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.Bottom | TextFormatFlags.NoPadding);
            else if (!string.IsNullOrEmpty(Disk.Error) && connected && bottom > y)
                TextRenderer.DrawText(g, Disk.InUse ? L.T("Sürücü kullanımda; koruma yarım kaldı. Kendi diskinizse Güvenilir yap'a, salt okunur olsun istiyorsanız Koruma AÇ'a basın.") : L.Msg(Disk.Error), Theme.Small, new Rectangle(x, y, w, bottom - y), Theme.Red, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            else if (!connected)
                TextRenderer.DrawText(g, L.T("Servis bağlı değil; yalnız Windows envanteri."), Theme.Small, new Rectangle(x, y, w, Math.Max(0, bottom - y)), Theme.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }

    // Kartları genişliğe göre 1-4 sütuna dizer; sığmazsa dikey kaydırır.
    public class CardGrid : Panel
    {
        private readonly float k;
        public CardGrid(float scale) { k = scale; AutoScroll = true; SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true); }
        private int S(float v) { return (int)Math.Round(v * k); }
        protected override void OnLayout(LayoutEventArgs e)
        {
            List<Control> cards = Controls.Cast<Control>().ToList();
            if (cards.Count > 0)
            {
                int gap = S(14), minW = S(230), minH = S(372), w = ClientSize.Width;
                int cols = Math.Max(1, Math.Min(4, (w + gap) / (minW + gap)));
                int rows = (cards.Count + cols - 1) / cols;
                if (!VerticalScroll.Visible && rows * minH + gap * (rows - 1) > ClientSize.Height)
                {
                    w -= SystemInformation.VerticalScrollBarWidth;
                    cols = Math.Max(1, Math.Min(4, (w + gap) / (minW + gap))); rows = (cards.Count + cols - 1) / cols;
                }
                int cw = Math.Max(1, (w - gap * (cols - 1)) / cols);
                int chh = Math.Max(minH, (ClientSize.Height - gap * (rows - 1)) / rows);
                Point o = AutoScrollPosition;
                for (int i = 0; i < cards.Count; i++) cards[i].SetBounds(o.X + (i % cols) * (cw + gap), o.Y + (i / cols) * (chh + gap), cw, chh);
            }
            base.OnLayout(e);
        }
    }

    public class TrayForm : Form
    {
        private readonly NotifyIcon tray;
        private readonly RoundPanel banner;
        private readonly Label glyph;
        private readonly Label headline;
        private readonly Label detail;
        private readonly Label footer;
        private readonly Label hint;
        private readonly CardGrid cardGrid;
        private readonly TableLayoutPanel root;
        private readonly TableLayoutPanel foot;
        private readonly Label subtitle;
        private readonly FlowLayoutPanel actions;
        private readonly List<DriveCard> cards = new List<DriveCard>();
        private readonly PillButton manage;
        private readonly PillButton install;
        private readonly PillButton refresh;
        private readonly PillButton language;
        private readonly PillButton update;
        private readonly PillButton shieldButton;
        private readonly List<ShieldCard> shieldCards = new List<ShieldCard>();
        private CenterNotice notice;
        private string shownTest;
        private UpdateInfo available;
        private bool updateNotified;
        private readonly Icon trayIcon = new Icon(Theme.AppIcon, SystemInformation.SmallIconSize);
        private bool checkingUpdate;
        private readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer { Interval = 24 * 60 * 60 * 1000 };
        private string lastFailure;
        private bool statusSeen;
        private readonly ToolTip tips = new ToolTip { InitialDelay = 400, AutoPopDelay = 15000 };
        private readonly ContextMenuStrip menu;
        private readonly float k;
        private Status lastStatus;
        private bool connected;
        private bool fresh;
        private readonly System.Windows.Forms.Timer timer;
        private readonly string screenshot;
        private bool busy;
        private bool acting;
        private bool quitting;
        private readonly bool startHidden;
        private bool begun;
        private int captures;
        private int S(float v) { return (int)Math.Round(v * k); }
        public TrayForm(bool startHidden, string screenshot)
        {
            this.startHidden = startHidden; this.screenshot = screenshot;
            AutoScaleMode = AutoScaleMode.None;
            using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
            Size = new Size(S(1100), S(700)); MinimumSize = new Size(S(900), S(640));
            StartPosition = FormStartPosition.CenterScreen; BackColor = Theme.Window; ForeColor = Theme.Text;
            Font = Theme.Body; DoubleBuffered = true; Icon = Theme.AppIcon; ShowInTaskbar = true;
            root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(S(28), S(22), S(28), S(14)), ColumnCount = 1, RowCount = 4, BackColor = Theme.Window };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(64))); root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(96)));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(48)));
            Controls.Add(root);

            // Başlık: logo, ad, sağda genel komutlar
            Panel header = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            RoundPanel logo = new RoundPanel { Fill = Theme.Accent, Radius = S(12), Size = new Size(S(44), S(44)), Location = new Point(0, S(4)) };
            logo.Paint += (s, e) => TextRenderer.DrawText(e.Graphics, "W", Theme.Logo, logo.ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            header.Controls.Add(logo);
            header.Controls.Add(new Label { Text = "WriteProtect", Font = Theme.Title, AutoSize = true, Location = new Point(S(56), 0), ForeColor = Theme.Text });
            subtitle = new Label { ForeColor = Theme.Muted, AutoEllipsis = true, Location = new Point(S(58), S(33)), Size = new Size(S(420), S(22)) };
            header.Controls.Add(subtitle);
            actions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, S(6), 0, 0), BackColor = Theme.Window };
            refresh = Ghost("", S(104)); refresh.Click += (s, e) => RefreshStatus();
            manage = Ghost("", S(210)); manage.Click += (s, e) => ManageTrusted();
            shieldButton = Ghost("", S(136)); shieldButton.Click += (s, e) => ShieldSettings();
            language = Ghost("", S(112)); language.Click += (s, e) => L.Save(L.En ? "tr" : "en");
            install = new PillButton("", Theme.Accent, Color.White) { Size = new Size(S(140), S(38)), Margin = new Padding(S(8), 0, 0, 0), Radius = S(10) }; install.Click += (s, e) => InstallService();
            update = new PillButton("", Theme.GreenButton, Color.White) { Size = new Size(S(190), S(38)), Margin = new Padding(S(8), 0, 0, 0), Radius = S(10), Visible = false };
            update.Click += (s, e) => OpenUpdate();
            actions.Controls.AddRange(new Control[] { language, refresh, manage, shieldButton, install, update });
            header.Controls.Add(actions); actions.BringToFront();
            root.Controls.Add(header, 0, 0);

            // Durum şeridi
            banner = new RoundPanel { Dock = DockStyle.Fill, Radius = S(14), Fill = Theme.AmberBg, Margin = new Padding(0, S(4), 0, S(14)) };
            glyph = new Label { Text = "!", Font = Theme.Glyph, TextAlign = ContentAlignment.MiddleCenter, Location = new Point(S(14), 0), Size = new Size(S(40), S(78)) };
            headline = new Label { Font = Theme.Heading, AutoEllipsis = true, Location = new Point(S(60), S(12)), Height = S(26) };
            detail = new Label { AutoEllipsis = true, Location = new Point(S(60), S(38)), Height = S(36) };
            banner.Controls.AddRange(new Control[] { glyph, headline, detail });
            banner.Resize += (s, e) => { headline.Width = detail.Width = Math.Max(0, banner.Width - S(76)); detail.Height = Math.Max(S(20), banner.Height - S(46)); glyph.Height = banner.Height; };
            Resize += (s, e) => FitRows();
            root.Controls.Add(banner, 0, 1);

            cardGrid = new CardGrid(k) { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Window };
            root.Controls.Add(cardGrid, 0, 2);

            foot = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, BackColor = Theme.Window };
            foot.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); foot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer = new Label { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Bottom, ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 0, S(16), S(2)) };
            hint = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = Theme.Small, TextAlign = ContentAlignment.BottomRight, Margin = Padding.Empty };
            foot.Controls.Add(footer, 0, 0); foot.Controls.Add(hint, 1, 0);
            root.Controls.Add(foot, 0, 3);

            menu = new ContextMenuStrip(); menu.Opening += (s, e) => BuildMenu();
            tray = new NotifyIcon { Icon = SystemIcons.Warning, ContextMenuStrip = menu, Visible = screenshot == null };
            tray.DoubleClick += (s, e) => ShowWindow();
            timer = new System.Windows.Forms.Timer { Interval = 3000 }; timer.Tick += (s, e) => { CheckStale(); RefreshStatus(); };
            Shown += (s, e) => Begin();
            FormClosing += (s, e) => { if (!quitting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
            L.Changed += OnLanguageChanged;
            FormClosed += (s, e) => { L.Changed -= OnLanguageChanged; timer.Dispose(); updateTimer.Dispose(); tips.Dispose(); tray.Visible = false; tray.Dispose(); };
            SetBanner(Tone.Warn);
            ApplyLanguage();
        }
        // Açılışta (--tray) pencere hiç gösterilmez. Önce gösterip sonra gizlemek, oturum açılırken pencerenin bir an belirmesine yol açıyordu.
        protected override void SetVisibleCore(bool value)
        {
            if (value && startHidden && !begun) { if (!IsHandleCreated) CreateHandle(); base.SetVisibleCore(false); Begin(); return; }
            base.SetVisibleCore(value);
        }
        // İlk açılış işleri; pencere gizli başlasa da görünür başlasa da bir kez çalışır.
        private void Begin()
        {
            if (begun) return; begun = true;
            timer.Start(); RefreshStatus();
#if !KERNEL_GATE
            if (screenshot == null) ShowNewVersionNotes();
            // Açılışta (oturum açılışı dahil) ve sonra günde bir GitHub'daki son sürüm denetlenir; ekran görüntüsü/test kipinde ağa çıkılmaz.
            if (screenshot == null && UpdateCheck.Enabled)
            {
                System.Windows.Forms.Timer first = new System.Windows.Forms.Timer { Interval = 5000 };
                first.Tick += (a, b) => { first.Stop(); first.Dispose(); CheckUpdates(false); };
                first.Start();
                updateTimer.Tick += (a, b) => CheckUpdates(false); updateTimer.Start();
            }
#endif
        }
        // Sabit metinler; dil değişince yeniden yazılır. Duruma bağlı metinler ApplyStatus içinde çevrilir.
        private void ApplyLanguage()
        {
            Text = L.T("WriteProtect 3.0.2 • Sürücü Bazında USB Koruması");
#if KERNEL_GATE
            Text = L.T("WriteProtect 2.0 • Kernel test sürümü");
#endif
            subtitle.Text = L.T("Her sürücü için ayrı yazma koruması  ·  kalıcı güvenilir listesi");
            refresh.Text = L.T("⟳  Yenile"); install.Text = L.T("Servisi kur");
            language.Text = L.En ? "🌐  Türkçe" : "🌐  English";
            tips.SetToolTip(language, L.En ? "Arayüz dilini Türkçe yap" : "Switch the interface to English");
            ShowUpdate(); shieldButton.Text = L.T("🛡  USB kalkanı");
            hint.Text = L.T("Koruma KAPA: bu bağlantı boyunca yazılabilir  ·  Güvenilir yap: sonraki bağlantılarda ve PC açılışında da geçerli\nYeni cihaz koruması algılandıktan sonra uygulanır; ilk bağlantı anı için donanımsal yazma engelleme garantisi yoktur.");
            if (!statusSeen)
            {
                headline.Text = L.T("Servise bağlanılıyor…"); detail.Text = L.T("Koruma durumu sorgulanıyor.");
                tray.Text = L.T("WriteProtect — durum sorgulanıyor"); manage.Text = L.T("★  Güvenilir sürücüler");
            }
            FitRows();
        }
        private void OnLanguageChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(OnLanguageChanged)); return; }
            menu.Close(); ApplyLanguage();
            if (statusSeen) ApplyStatus(lastStatus, lastFailure);
        }
        private PillButton Ghost(string title, int width)
        {
            return new PillButton(title, Color.White, Theme.Text) { Outline = Theme.Border, Size = new Size(width, S(38)), Margin = new Padding(S(8), 0, 0, 0), Radius = S(10) };
        }
        // Uzun hata metni ve dar pencere: şerit ve alt bilgi metni kırpmadan sığacak kadar büyür.
        private void FitRows()
        {
            if (root == null || foot == null) return;
            int inner = ClientSize.Width - root.Padding.Horizontal;
            int detailH = TextRenderer.MeasureText(detail.Text ?? "", detail.Font, new Size(Math.Max(1, inner - S(76)), 0), TextFormatFlags.WordBreak).Height;
            root.RowStyles[1].Height = Math.Min(S(200), Math.Max(S(96), detailH + S(64)));
            int hintW = Math.Max(1, inner - footer.PreferredWidth - S(16));
            int hintH = TextRenderer.MeasureText(hint.Text, hint.Font, new Size(hintW, 0), TextFormatFlags.WordBreak).Height;
            root.RowStyles[3].Height = Math.Max(S(48), hintH + S(12));
            if (subtitle != null && actions != null) subtitle.Width = Math.Max(0, actions.Left - subtitle.Left - S(10));
        }
        private void SetBanner(Tone tone)
        {
            banner.Fill = tone.Back; glyph.Text = tone.Glyph;
            foreach (Label l in new[] { glyph, headline, detail }) { l.BackColor = tone.Back; l.ForeColor = tone.Fore; }
            banner.Invalidate(); FitRows();
        }
        private void ShowWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); RefreshStatus(); }
        private async void RefreshStatus()
        {
            if (busy || IsDisposed) return; busy = true;
            try
            {
                Status status = null; string failure = null;
                await Task.Run(() =>
                {
                    try { status = PipeClient.Call("status", false); }
                    catch (Exception ex)
                    {
                        failure = ex.Message;
                        try { status = new Status { Disks = new WindowsStorage().Enumerate() }; } catch { }
                    }
                });
                if (IsDisposed) return;
                ApplyStatus(status, failure);
                if (screenshot != null && captures++ == 0)
                {
                    using (Bitmap bitmap = new Bitmap(Width, Height)) { DrawToBitmap(bitmap, new Rectangle(0, 0, Width, Height)); bitmap.Save(screenshot, System.Drawing.Imaging.ImageFormat.Png); }
                    quitting = true; Close();
                }
            }
            catch (Exception ex) { if (!IsDisposed) detail.Text = ex.Message; }
            finally { busy = false; }
        }
        private void CheckStale()
        {
            DateTime stamp;
            if (fresh && connected && lastStatus != null &&
                (!DateTime.TryParse(lastStatus.UpdatedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out stamp) ||
                 DateTime.UtcNow - stamp.ToUniversalTime() >= TimeSpan.FromSeconds(20) || stamp.ToUniversalTime() > DateTime.UtcNow))
            {
                menu.Close();
                ApplyStatus(lastStatus, null);
            }
        }
        private void UpdateActions() { bool allowed = connected && fresh && !acting; foreach (DriveCard card in cards) card.SetCommandsAllowed(allowed); foreach (ShieldCard card in shieldCards) if (card.Device != null) card.Bind(card.Device, lastStatus != null && lastStatus.Shield != null && lastStatus.Shield.CanOpen, allowed); }
        private void OnCardCommand(DriveCard card, string verb)
        {
            if (card.Disk != null && card.Disk.ShieldId != null) { if (verb == "allow") AllowOriginal(card.Disk.ShieldId, card.Disk.Name); return; }
            if (connected && fresh && card.Disk != null && card.Disk.Eligible && card.Disk.CommandId != null) Act(verb + ":" + card.Disk.CommandId);
        }
        private void BuildMenu()
        {
            menu.Items.Clear(); menu.Items.Add(L.T("WriteProtect'i aç"), null, (s, e) => ShowWindow()); menu.Items.Add(new ToolStripSeparator());
            if (connected && fresh && lastStatus != null)
                foreach (DiskInfo disk in lastStatus.Disks.Where(d => d.Eligible && d.ShieldId == null && !TestDisk(d)))
                {
                    string token = disk.CommandId;
                    ToolStripMenuItem device = new ToolStripMenuItem(disk.Volumes + "  " + disk.Name + " — " + L.T(disk.State) + (disk.Trusted ? L.T(" [güvenilir]") : "")) { Enabled = !acting };
                    device.DropDownItems.Add(L.T("Koruma AÇ"), null, (s, e) => Act("on:" + token));
                    device.DropDownItems.Add(L.T("Koruma KAPA"), null, (s, e) => Act("off:" + token));
                    ToolStripItem trustItem = device.DropDownItems.Add(L.T(disk.Trusted ? "Güveni kaldır" : "Güvenilir yap (açılışta yazılabilir)"), null, (s, e) => Act((disk.Trusted ? "untrust:" : "trust:") + token));
                    trustItem.Enabled = disk.CanTrust || disk.Trusted;
                    device.DropDownItems.Add(new ToolStripSeparator());
                    device.DropDownItems.Add(L.T("USB'yi çıkar"), null, (s, e) => Act("eject:" + token));
                    device.DropDownItems.Add(L.T("USB'yi zorla çıkar…"), null, (s, e) => Act("ejectforce:" + token));
                    if (lastStatus.Shield != null && lastStatus.Shield.Enabled && lastStatus.Shield.CanOpen)
                        device.DropDownItems.Add(new ToolStripMenuItem(L.T("Kalkana al (salt okunur)"), null, (s, e) => Act("take:" + token)) { Enabled = disk.State == "KORUMA AÇIK" });
                    menu.Items.Add(device);
                }
            else menu.Items.Add(new ToolStripMenuItem(L.T("Servis durumu doğrulanamıyor")) { Enabled = false });
            menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(L.T("Güvenilir sürücüler"), null, (s, e) => ManageTrusted());
            menu.Items.Add(L.T("USB kalkanı ve günlük test"), null, (s, e) => ShieldSettings());
            menu.Items.Add(L.T("Günlük klasörü"), null, (s, e) => OpenLogs());
#if !KERNEL_GATE
            if (available != null) menu.Items.Insert(1, new ToolStripMenuItem(L.F("Güncelleme var: {0} — indir", UpdateCheck.Display(available.Version)), null, (s, e) => OpenUpdate()) { Font = new Font(menu.Font, FontStyle.Bold) });
            menu.Items.Add(new ToolStripMenuItem(L.T("Güncellemeleri denetle"), null, (s, e) => CheckUpdates(true)) { Enabled = !checkingUpdate });
#endif
            ToolStripMenuItem lang = new ToolStripMenuItem(L.T("Dil / Language"));
            ToolStripMenuItem tr = new ToolStripMenuItem("Türkçe", null, (s, e) => L.Save("tr")) { Checked = !L.En };
            ToolStripMenuItem en = new ToolStripMenuItem("English", null, (s, e) => L.Save("en")) { Checked = L.En };
            lang.DropDownItems.Add(tr); lang.DropDownItems.Add(en); menu.Items.Add(lang);
            menu.Items.Add(L.T("Arayüzden çık (servis çalışır)"), null, (s, e) => { quitting = true; Close(); });
        }
        private void ApplyStatus(Status status, string failure)
        {
            lastStatus = status; lastFailure = failure; statusSeen = true; connected = failure == null && status != null && status.Ok; fresh = false; DateTime stamp;
            if (connected && DateTime.TryParse(status.UpdatedUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out stamp)) fresh = stamp.ToUniversalTime() <= DateTime.UtcNow && DateTime.UtcNow - stamp.ToUniversalTime() < TimeSpan.FromSeconds(20);
            bool healthy = connected && fresh && status.Healthy;
            int protectedCount = connected ? status.Disks.Count(d => d.Eligible && d.State == "KORUMA AÇIK") : 0;
            int writableCount = connected ? status.Disks.Count(d => d.Eligible && d.State == "KORUMA KAPALI") : 0;
            headline.Text = L.T(!connected ? "Servis bağlı değil" : !fresh ? "Koruma durumu güncel değil" : !healthy ? "Sürücü kontrolü gerekli" : "Sürücü denetimi etkin");
            detail.Text = !connected ? L.T("Servis bağlantısı yok. Yeni disklerin yazma koruması doğrulanamıyor.")
                : !fresh ? L.T("Servisten güncel doğrulama bekleniyor. Sürücü komutları kapalı.")
                : !healthy ? (string.IsNullOrEmpty(status.Error) ? L.T("Servisten güncel doğrulama bekleniyor.") : status.GlobalError == null && status.Disks.Any(d => d.InUse) && status.Disks.All(d => d.Error == null || d.InUse)
                    ? L.F("{0} sürücü kullanımda olduğu için korumaya alınamadı. Kendi diskinizse kartından Güvenilir yap'a, salt okunur olsun istiyorsanız Koruma AÇ'a basın. Uyarı kalkana kadar bu sürücülere veri yazmayın.", status.Disks.Count(d => d.InUse))
                    : L.Msg(status.Error))
                : L.F("{0} sürücü korumalı  •  {1} sürücü yazılabilir  •  Süre sınırı yok", protectedCount, writableCount);
            SetBanner(healthy ? Tone.Ok : connected && fresh ? Tone.Bad : Tone.Warn);
            tips.SetToolTip(detail, detail.Text);
            install.Visible = !connected; tray.Icon = healthy ? trayIcon : SystemIcons.Warning;
#if KERNEL_GATE
            install.Visible = false;
            if (healthy) detail.Text = L.F("{0} filtre korumalı / {1} yazılabilir • İlk bağlantı doğrulanmadı", protectedCount, writableCount);
#endif
            string trayText = healthy ? L.F("WriteProtect — {0} korumalı / {1} yazılabilir", protectedCount, writableCount) : L.T("WriteProtect — durum doğrulanamadı");
            tray.Text = trayText.Length > 63 ? trayText.Substring(0, 63) : trayText;
            manage.Text = connected && status.TrustedDevices != null ? L.F("★  Güvenilir sürücüler ({0})", status.TrustedDevices.Count) : L.T("★  Güvenilir sürücüler");
            footer.Text = connected ? L.F("SERVİS: ÇALIŞIYOR   •   GÜVENİLİR KAYIT: {0}   •   DENETİM: {1}", status.TrustedDevices.Count, L.T(fresh ? "GÜNCEL" : "BEKLENİYOR")) : L.T("SERVİS: BAĞLANTI YOK   •   ARAYÜZÜ KAPATMAK SERVİSİ DURDURMAZ");
            footer.ForeColor = healthy ? Theme.Muted : Theme.Amber; FitRows();
            List<DiskInfo> disks = status != null && status.Disks != null ? status.Disks.Where(d => !TestDisk(d)).ToList() : new List<DiskInfo>();
            // Kartlar diske sırayla değil kimlikle bağlanır: araya takılan/çıkan disk düğmeleri başka sürücüye kaydırmaz.
            cardGrid.SuspendLayout();
            List<DriveCard> unused = new List<DriveCard>(cards), next = new List<DriveCard>();
            bool allowed = connected && fresh && !acting;
            foreach (DiskInfo disk in disks)
            {
                string key = CardKey(disk);
                DriveCard card = unused.FirstOrDefault(c => CardKey(c.Disk) == key);
                if (card != null) unused.Remove(card);
                else { card = new DriveCard(k, tips); card.Command += OnCardCommand; cardGrid.Controls.Add(card); }
                ShieldDevice guard = disk.ShieldId == null || status.Shield == null ? null : status.Shield.Devices.FirstOrDefault(d => d.Id == disk.ShieldId); card.ShieldRefused = guard == null ? 0 : guard.Refused;
                card.Bind(disk, connected, fresh, allowed); next.Add(card);
            }
            foreach (DriveCard old in unused) { cardGrid.Controls.Remove(old); old.Dispose(); }
            for (int i = 0; i < next.Count; i++) cardGrid.Controls.SetChildIndex(next[i], i);
            cards.Clear(); cards.AddRange(next);
            ShieldInfo shield = connected ? status.Shield : null;
            List<ShieldDevice> waiting = shield == null ? new List<ShieldDevice>() : shield.Devices.Where(d => d.State != "SALT OKUNUR").ToList();
            while (shieldCards.Count > waiting.Count) { ShieldCard old = shieldCards[shieldCards.Count - 1]; shieldCards.Remove(old); cardGrid.Controls.Remove(old); old.Dispose(); }
            while (shieldCards.Count < waiting.Count) { ShieldCard card = new ShieldCard(k); card.Command += OnShieldCommand; shieldCards.Add(card); cardGrid.Controls.Add(card); }
            for (int i = 0; i < waiting.Count; i++) shieldCards[i].Bind(waiting[i], shield.CanOpen, allowed);
            shieldButton.Outline = shield != null && shield.Enabled ? Theme.GreenButton : Theme.Border; shieldButton.Invalidate();
            if (shield != null && screenshot == null) ShowTestResult(shield);
            cardGrid.ResumeLayout(true);
        }
        private static string CardKey(DiskInfo disk)
        {
            if (disk == null) return "";
            return disk.CommandId ?? ("n:" + disk.Number + "|" + disk.Name + "|" + disk.Size + "|" + disk.Path);
        }
        // Günlük sınamanın sanal diski listede ve menüde gösterilmez.
        private static bool TestDisk(DiskInfo d) { return d.Path != null && d.Path.IndexOf("#" + Shield.TestPrefix, StringComparison.OrdinalIgnoreCase) >= 0; }
        private void OnShieldCommand(ShieldCard card, string verb)
        {
            if (verb == "allow") AllowOriginal(card.Device.Id, card.Device.Name); else Act(verb + ":" + card.Device.Id);
        }
        private void AllowOriginal(string id, string name)
        {
            if (MessageBox.Show(this, name + "\n\n" + L.T("Disk orijinal sürücüsüyle açılınca Windows, koruma devreye girmeden önce diske yazabilir. Delil diskiyse izin vermeyin. Bu disk sonraki takılışlarda da orijinal sürücüsüyle açılır. Devam edilsin mi?"), L.T("Orijinal sürücüyle aç"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes) Act("allow:" + id);
        }
        private void ShowTestResult(ShieldInfo shield)
        {
            SelfTestResult r = shield.Test; DateTime at; if (r == null || r.Utc == null || r.Utc == shownTest) return; shownTest = r.Utc;
            if (UserValue("LastSelfTest") == r.Utc || !DateTime.TryParse(r.Utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out at) || DateTime.UtcNow - at.ToUniversalTime() > TimeSpan.FromHours(24)) return;
            UserValue("LastSelfTest", r.Utc); string title, text; Tone tone; CenterNotice.Texts(r, out title, out text, out tone); if (notice != null) notice.Close();
            bool offer = r.Outcome == "KORUMASIZ" && !r.ShieldOn; notice = new CenterNotice(k, title, text, tone, 25, offer ? L.T("USB kalkanını aç…") : null, () => { ShowWindow(); ShieldSettings(); }); notice.FormClosed += (s, e) => { if (notice == s) notice = null; }; notice.Show();
        }
        private static string UserValue(string name) { try { using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(L.UserKey)) return key == null ? null : key.GetValue(name) as string; } catch { return null; } }
        private static void UserValue(string name, string value) { try { using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(L.UserKey)) key.SetValue(name, value); } catch { } }
        private void ShowNewVersionNotes()
        {
            string now = UpdateCheck.Display(UpdateCheck.Current); if (UserValue("LastSeenVersion") == now) return; UserValue("LastSeenVersion", now);
            new NotesForm(k, L.F("WriteProtect {0} yenilikleri", now), L.T("Bu sürümle gelen değişiklikler"), NotesForm.Section(NotesForm.Local(), L.En), null, null).Show();
        }
        private void ShieldSettings()
        {
            ShieldInfo shield = connected && fresh && lastStatus != null ? lastStatus.Shield : null;
            if (shield == null) { MessageBox.Show(this, L.T("Bu ayarlar için servis bağlantısı gerekli."), "WriteProtect"); return; }
            string command = null;
            using (Form dialog = new Form { Text = L.T("USB kalkanı ve günlük test"), AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(S(620), S(560)), StartPosition = Visible ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen, BackColor = Theme.Window, ForeColor = Theme.Text, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, Icon = Icon })
            {
                int y = S(18), w = dialog.ClientSize.Width - S(44);
                Action<string, string, bool, bool, string, string> row = (title, text, on, enabled, turnOn, turnOff) =>
                {
                    int h = TextRenderer.MeasureText(text, Theme.Small, new Size(w - S(178), 0), TextFormatFlags.WordBreak).Height;
                    RoundPanel p = new RoundPanel { Fill = Color.White, Stroke = on ? Theme.GreenButton : Theme.Border, Radius = S(12), Location = new Point(S(22), y), Size = new Size(w, Math.Max(S(74), h + S(48))) };
                    p.Controls.Add(new Label { Text = title, Font = Theme.CardName, BackColor = Color.White, AutoEllipsis = true, Location = new Point(S(14), S(10)), Size = new Size(w - S(178), S(24)) });
                    p.Controls.Add(new Label { Text = text, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Color.White, Location = new Point(S(15), S(36)), Size = new Size(w - S(178), h + S(4)) });
                    PillButton b = new PillButton(L.T(turnOff == null ? "Şimdi test et" : on ? "AÇIK · Kapat" : "KAPALI · Aç"), on ? Theme.GreenButton : Theme.Chip, on ? Color.White : Theme.Text) { Size = new Size(S(138), S(36)), Radius = S(10), Enabled = enabled && !acting };
                    b.Location = new Point(w - S(14) - b.Width, (p.Height - b.Height) / 2); b.Click += (s, e) => { command = on && turnOff != null ? turnOff : turnOn; dialog.Close(); }; p.Controls.Add(b); dialog.Controls.Add(p); y += p.Height + S(10);
                };
                row(L.T("Yeni USB kalkanı (deneme)"), L.T("Yeni takılan USB diski Windows açmaz; siz karar verene kadar diske hiçbir komut gitmez. Tanınan diskler ve izin verdikleriniz orijinal sürücüsüyle çalışır."), shield.Enabled, true, "shield:on", "shield:off");
                row(L.T("Yeni diski kendiliğinden salt okunur aç"), shield.CanOpen ? L.T("Yeni disk \"HopeTech Protected Device\" adıyla, yazma komutları diske iletilmeden açılır. Daha yavaş çalışır.") : L.T("Bunun için usbipd-win ve usbip-win2 (Program Files\\USBip) kurulu olmalı. Kurulu değilken yeni disk yalnız engellenir."), shield.Auto && shield.CanOpen, shield.CanOpen && shield.Enabled, "shieldauto:on", "shieldauto:off");
                row(L.T("Her gün kendini sına"), shield.CanTest ? L.T("Günde bir kez sanal bir USB disk takar, ona ulaşan komutları sayar ve sonucu ekranın ortasında gösterir. Gerçek disklerinize dokunmaz.") : L.T("Sınama için usbip-win2 (Program Files\\USBip) kurulu olmalı."), shield.DailyTest && shield.CanTest, shield.CanTest, "dailytest:on", "dailytest:off");
                string last = L.T("Henüz test yapılmadı."); DateTime at;
                if (shield.Test != null && DateTime.TryParse(shield.Test.Utc, null, System.Globalization.DateTimeStyles.RoundtripKind, out at)) last = L.F("{0:dd.MM.yyyy HH:mm} — {1} · komut {2}, yazma {3}", at.ToLocalTime(), L.T(shield.Test.Outcome), shield.Test.Commands, shield.Test.Writes);
                row(L.T("Son test"), last + (shield.Error == null ? "" : "\n" + L.Msg(shield.Error)), false, shield.CanTest && !shield.Testing, "selftest:now", null);
                Label note = new Label { Text = L.T("Bu kalkan donanımsal yazma engelleyicinin yerini tutmaz; delil disklerinde donanımsal olanı kullanın."), ForeColor = Theme.Muted, Font = Theme.Small, Location = new Point(S(24), y), Size = new Size(w - S(120), S(36)) };
                PillButton close = new PillButton(L.T("Kapat"), Color.White, Theme.Text) { Outline = Theme.Border, Size = new Size(S(100), S(36)), Radius = S(10), Location = new Point(S(22) + w - S(100), y) }; close.Click += (s, e) => dialog.Close();
                dialog.Controls.Add(note); dialog.Controls.Add(close); dialog.CancelButton = close; dialog.ClientSize = new Size(dialog.ClientSize.Width, y + S(52)); dialog.ShowDialog(this);
            }
            if (command != null) Act(command);
        }
        private void ManageTrusted()
        {
            if (!connected || !fresh || lastStatus == null) { MessageBox.Show(this, L.T("Güvenilir listeyi yönetmek için servis bağlantısı gerekli."), "WriteProtect"); return; }
            using (Form dialog = new Form { Text = L.T("Kalıcı güvenilir sürücüler"), AutoScaleMode = AutoScaleMode.None, ClientSize = new Size(S(600), S(400)), StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Window, ForeColor = Theme.Text, Font = Font, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, Padding = new Padding(S(22), S(18), S(22), S(16)), Icon = Icon })
            {
                FlowLayoutPanel list = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Window, Padding = new Padding(0, S(6), 0, 0) };
                foreach (TrustedDevice device in lastStatus.TrustedDevices)
                {
                    TrustedDevice item = device;
                    RoundPanel row = new RoundPanel { Fill = Color.White, Stroke = Theme.Border, Radius = S(10), Height = S(58), Margin = new Padding(0, 0, 0, S(8)) };
                    Label name = new Label { Text = (string.IsNullOrEmpty(item.UniqueId) ? L.T("Onay bekliyor • ") : "★  ") + item.Name, Font = Theme.CardName, AutoEllipsis = true, BackColor = Color.White, Location = new Point(S(14), S(8)), Height = S(22) };
                    Label meta = new Label { Text = L.T("Seri: ") + (string.IsNullOrEmpty(item.Serial) ? "—" : item.Serial) + "   ·   " + (item.Size / 1073741824.0).ToString("0.0") + " GiB", ForeColor = Theme.Muted, Font = Theme.Small, AutoEllipsis = true, BackColor = Color.White, Location = new Point(S(16), S(31)), Height = S(18) };
                    PillButton remove = new PillButton(L.T("Güveni kaldır"), Theme.AmberButton, Theme.AmberInk) { Size = new Size(S(128), S(34)), Enabled = !acting };
                    remove.Click += (s, e) => { dialog.Close(); Act("forget:" + item.Id); };
                    row.Controls.AddRange(new Control[] { name, meta, remove });
                    row.Resize += (s, e) => { remove.Location = new Point(row.Width - remove.Width - S(12), (row.Height - remove.Height) / 2); name.Width = meta.Width = Math.Max(0, remove.Left - S(24)); };
                    list.Controls.Add(row);
                }
                if (lastStatus.TrustedDevices.Count == 0) list.Controls.Add(new Label { Text = L.T("Kayıtlı güvenilir sürücü yok."), ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, S(8), 0, 0) });
                list.Resize += (s, e) => { foreach (Control c in list.Controls) if (c is RoundPanel) c.Width = list.ClientSize.Width - S(2); };
                Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = S(44), BackColor = Theme.Window };
                PillButton close = new PillButton(L.T("Kapat"), Color.White, Theme.Text) { Outline = Theme.Border, Size = new Size(S(100), S(36)), Radius = S(10), Anchor = AnchorStyles.Right | AnchorStyles.Bottom };
                close.Click += (s, e) => dialog.Close(); bottom.Controls.Add(close); bottom.Resize += (s, e) => close.Location = new Point(bottom.Width - close.Width, bottom.Height - close.Height);
                Label info = new Label { Dock = DockStyle.Top, Height = S(44), ForeColor = Theme.Muted, Text = L.T("Bu liste PC yeniden başlatıldığında korunur. Kimlik seri, model ve boyuttan oluşur; bağlı olmayan sürücülerin güvenini de kaldırabilirsiniz.") };
                Label title = new Label { Dock = DockStyle.Top, Height = S(30), Font = Theme.Heading, Text = L.T("Kalıcı güvenilir sürücüler") };
                dialog.Controls.Add(list); dialog.Controls.Add(bottom); dialog.Controls.Add(info); dialog.Controls.Add(title);
                dialog.CancelButton = close; dialog.ShowDialog(this);
            }
        }
        private async void Act(string command)
        {
            CheckStale();
            if (acting || !connected || !fresh) return;
            acting = true; UpdateActions();
            try
            {
                string executable = Application.ExecutablePath; int exit = -1;
                await Task.Run(() =>
                {
                    using (Process p = Process.Start(new ProcessStartInfo(executable, "--lang " + L.Current + " --command " + command) { UseShellExecute = true, Verb = "runas", WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory }))
                    { p.WaitForExit(); exit = p.ExitCode; }
                });
                if (exit == 0 && command.StartsWith("eject"))
                {
                    tray.ShowBalloonTip(8000, "WriteProtect", L.T("USB sürücü çıkarıldı. Yeniden kullanmak için çıkarıp takın."), ToolTipIcon.Info);
                }
            }
            catch (System.ComponentModel.Win32Exception ex) { if (ex.NativeErrorCode != 1223) MessageBox.Show(this, L.Msg(ex.Message), "WriteProtect"); }
            finally { acting = false; RefreshStatus(); UpdateActions(); }
        }
        private async void InstallService()
        {
            string script = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Install.ps1");
            if (!File.Exists(script)) { MessageBox.Show(this, L.T("Kurulum için WriteProtect-Setup.exe veya Kur.cmd dosyasını çalıştırın."), "WriteProtect"); return; }
            install.Enabled = false;
            try
            {
                await Task.Run(() => { using (Process p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -NoTray") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) p.WaitForExit(); });
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "WriteProtect"); }
            finally { install.Enabled = true; RefreshStatus(); }
        }
        private void ShowUpdate()
        {
            if (update == null) return;
            update.Visible = available != null;
            if (available != null) { update.Text = L.F("⬇  {0} sürümü var", UpdateCheck.Display(available.Version)); tips.SetToolTip(update, L.T("GitHub'daki sürüm sayfasını açar; indirme ve kurulum sizin onayınızla yapılır.")); }
            FitRows();
        }
        private async void CheckUpdates(bool manual)
        {
            if (checkingUpdate || IsDisposed) return;
            if (!UpdateCheck.Enabled) { if (manual) MessageBox.Show(this, L.T("Güncelleme denetimi kapalı (UpdateCheck = 0)."), "WriteProtect"); return; }
            checkingUpdate = true; UpdateInfo found = null; string error = null;
            try { await Task.Run(() => { try { found = UpdateCheck.Fetch(); } catch (Exception ex) { error = ex.Message; } }); }
            finally { checkingUpdate = false; }
            if (IsDisposed) return;
            if (error != null) { if (manual) MessageBox.Show(this, L.T("Güncelleme denetlenemedi: ") + error, "WriteProtect"); return; }
            available = found; ShowUpdate();
            if (found == null) { if (manual) MessageBox.Show(this, L.F("WriteProtect güncel ({0}).", UpdateCheck.Display(UpdateCheck.Current)), "WriteProtect"); return; }
            if (manual || !updateNotified)
            {
                updateNotified = true;
                new NotesForm(k, L.F("WriteProtect {0} yayınlandı", UpdateCheck.Display(found.Version)), L.F("Sizdeki sürüm {0}. Yeni sürümde değişenler:", UpdateCheck.Display(UpdateCheck.Current)), NotesForm.Section(found.Notes, L.En), L.T("GitHub'dan indir"), OpenUpdate).Show();
            }
        }
        // Yalnız doğrulanmış GitHub sürüm sayfası tarayıcıda açılır.
        private void OpenUpdate()
        {
            if (available == null || available.Url == null || !available.Url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)) return;
            try { Process.Start(new ProcessStartInfo(available.Url) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message, "WriteProtect"); }
        }
        private void OpenLogs()
        {
            if (Directory.Exists(Audit.DirectoryPath)) Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Audit.DirectoryPath + "\"") { UseShellExecute = true });
            else MessageBox.Show(this, L.T("Servis kurulduğunda günlük klasörü oluşturulur."), "WriteProtect");
        }
    }
}
