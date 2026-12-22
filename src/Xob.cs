// Xob - Ipmok and Xifez in one window, Dur-Moll-Trainer and Prise one click away.
// Nothing is on at first: you choose what Xob does for you.
// C# 5, compiled on the PC by Setup.ps1 together with etsik\App.cs, xifez\*.cs and Zeiten.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Xob")]
[assembly: System.Reflection.AssemblyProduct("Xob")]
[assembly: System.Reflection.AssemblyCompany("loaleo")]

namespace XobApp
{
    static partial class Xob
    {
        public const string Name = "Xob";
        public const float Zoom = 1.4f;   // Ipmok and Xifez are shown 1.4 times as big as on their own
        public const string TrainerUrl = "https://loaxleo.github.io/Dur-Moll-Trainer/";
        public const string PriseUrl = "https://priseapp.uk/";
        public static readonly string Exe = Application.ExecutablePath;
        public static readonly string Dir = Path.GetDirectoryName(Application.ExecutablePath);
        public static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
        public static string InDir(string f) { return Path.Combine(Dir, f); }

        public static void Log(string where, Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Data);
                File.AppendAllText(Path.Combine(Data, "protokoll.txt"), DateTime.Now.ToString("s") + "  " + where + ": " + ex.Message + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static void Open(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception ex) { Log("browser", ex); }
        }
    }

    // einstellungen.ini in %LOCALAPPDATA%\Xob: which apps are on, window position, language
    static class Settings
    {
        static readonly string File0 = Path.Combine(Xob.Data, "einstellungen.ini");
        static Dictionary<string, string> all;
        static void Read()
        {
            if (all != null) return;
            all = new Dictionary<string, string>();
            try
            {
                if (File.Exists(File0))
                    foreach (string l in File.ReadAllLines(File0, Encoding.UTF8))
                    {
                        int i = l.IndexOf('=');
                        if (i > 0) all[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
                    }
            }
            catch (Exception ex) { Xob.Log("einstellungen", ex); }
        }
        public static string Get(string k, string d) { Read(); string v; return all.TryGetValue(k, out v) ? v : d; }
        public static bool All;   // pictures for the automatic test: every app shown, nothing saved
        public static bool On(string k) { return All || Get(k, "0") == "1"; }
        public static void Set(string k, string v)
        {
            Read();
            all[k] = v;
            try
            {
                Directory.CreateDirectory(Xob.Data);
                var sb = new StringBuilder();
                foreach (var p in all) sb.Append(p.Key).Append('=').Append(p.Value).Append("\r\n");
                File.WriteAllText(File0, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { Xob.Log("einstellungen", ex); }
        }
    }

    static class Tx
    {
        public static bool En { get { return Settings.Get("sprache", "de") == "en"; } }
        public static string T(string de, string en) { return En ? en : de; }
    }

    // start with Windows: one entry for Xob (Xifez runs inside it)
    static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public static bool On
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) return k != null && k.GetValue(Xob.Name) != null; }
            set
            {
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key))
                        if (value) k.SetValue(Xob.Name, "\"" + Xob.Exe + "\" --still"); else k.DeleteValue(Xob.Name, false);
                }
                catch (Exception ex) { Xob.Log("autostart", ex); }
            }
        }
    }

    // colours: on the Xifez page those of Xifez (tinted while it is awake), otherwise those of Ipmok
    class Pal
    {
        public Color Bg, Face, Dark, Off, Text, Muted, Accent, Line;
        static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        public static Pal Now(bool xifez)
        {
            var p = new Pal();
            if (xifez)
            {
                XifezApp.Palette x = XifezApp.Theme.P;
                p.Bg = x.Bg; p.Face = x.Face; p.Off = x.Off; p.Text = x.Text; p.Muted = x.Muted; p.Accent = x.Accent;
                p.Dark = Mix(x.Bg, Color.Black, 0.18f);
            }
            else
            {
                Loaleo.Palette e = Loaleo.Theme.P;
                p.Bg = e.Bg; p.Face = e.Face; p.Off = e.LedOff; p.Text = e.Text; p.Muted = e.Muted; p.Accent = e.Accent;
                p.Dark = e.ShadowDark;
            }
            p.Line = Mix(p.Bg, p.Text, 0.09f);
            return p;
        }
        public string Key() { return Bg.ToArgb() + "/" + Accent.ToArgb(); }
    }

    // the drawings: logos (white on black, for start and settings) and line icons (side bar)
    static class Art
    {
        public static readonly Color Ink = ColorTranslator.FromHtml("#161616");
        public static readonly Color Ipmok = ColorTranslator.FromHtml("#FF5A1F");

        static GraphicsPath Rounded(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
        public static void Fill(Graphics g, RectangleF r, float rad, Color c) { using (var p = Rounded(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }

        // logo on a 100 x 100 grid, white motif on a black tile
        public static void Logo(Graphics g, string key, RectangleF r)
        {
            GraphicsState keep = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 100f, r.Height / 100f);
            if (key == "xob") { Cube(g); g.Restore(keep); return; }   // free-standing like the taskbar icon
            Fill(g, new RectangleF(0, 0, 100, 100), 22, Ink);
            using (var w = new SolidBrush(Color.White))
            using (var k = new SolidBrush(Ink))
            {
                switch (key)
                {
                    case "xob":
                        g.FillPolygon(w, new[] { new PointF(20, 37), new PointF(50, 22), new PointF(80, 37), new PointF(80, 70), new PointF(50, 82), new PointF(20, 70) });
                        using (var pen = new Pen(Ink, 5) { LineJoin = LineJoin.Round })
                        {
                            g.DrawLines(pen, new[] { new PointF(20, 37), new PointF(50, 52), new PointF(80, 37) });
                            g.DrawLine(pen, 50, 52, 50, 82);
                        }
                        using (var pen = new Pen(Ink, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, 35, 29.5f, 65, 44.5f);
                        break;
                    case "etsik":
                        g.FillEllipse(w, 19, 19, 62, 62);
                        using (var pen = new Pen(Ink, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, 50, 50, 64, 31);
                        break;
                    case "xifez":
                        using (var pen = new Pen(Color.White, 17) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        { g.DrawLine(pen, 28, 28, 72, 72); g.DrawLine(pen, 72, 28, 28, 72); }
                        break;
                    case "trainer":
                        Fill(g, new RectangleF(19, 24, 62, 52), 7, Color.White);
                        using (var pen = new Pen(Ink, 4)) { g.DrawLine(pen, 39.7f, 40, 39.7f, 76); g.DrawLine(pen, 60.3f, 40, 60.3f, 76); }
                        Fill(g, new RectangleF(33, 24, 13, 27), 3, Ink);
                        Fill(g, new RectangleF(54, 24, 13, 27), 3, Ink);
                        break;
                    case "prise":
                        using (var pot = new GraphicsPath())
                        {
                            pot.AddLine(22, 44, 78, 44); pot.AddLine(78, 44, 78, 66);
                            pot.AddArc(54, 54, 24, 24, 0, 90); pot.AddArc(22, 54, 24, 24, 90, 90);
                            pot.CloseFigure();
                            g.FillPath(w, pot);
                        }
                        Fill(g, new RectangleF(16, 35, 68, 7), 3.5f, Color.White);
                        using (var pen = new Pen(Color.White, 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        { g.DrawLine(pen, 40, 35, 40, 31); g.DrawBezier(pen, 40, 31, 46, 25, 54, 25, 60, 31); g.DrawLine(pen, 60, 31, 60, 35); }
                        using (var pen = new Pen(Color.White, 7) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        { g.DrawLine(pen, 22, 52, 14, 52); g.DrawLine(pen, 78, 52, 86, 52); }
                        break;
                }
            }
            g.Restore(keep);
        }

        // Xob: a cube, black with a white Y - as plain as Ipmok's knob and Xifez's cross
        static void Cube(Graphics g)
        {
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(new[] { new PointF(50, 12), new PointF(85.2f, 27), new PointF(85.2f, 73), new PointF(50, 88), new PointF(14.8f, 73), new PointF(14.8f, 27) });
                using (var b = new SolidBrush(Ink)) g.FillPath(b, path);
                using (var pen = new Pen(Ink, 16) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
            }
            using (var pen = new Pen(Color.White, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                g.DrawLines(pen, new[] { new PointF(20, 32), new PointF(50, 49), new PointF(80, 32) });
                g.DrawLine(pen, 50, 49, 50, 82);
            }
        }

        // line icon on a 20 x 20 grid
        public static void Icon(Graphics g, string key, RectangleF r, Color c)
        {
            GraphicsState keep = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 20f, r.Height / 20f);
            using (var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var b = new SolidBrush(c))
            {
                switch (key)
                {
                    case "etsik":
                    case "ipmok":
                        g.DrawEllipse(pen, 2.8f, 2.8f, 14.4f, 14.4f);
                        using (var p2 = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p2, 10, 10, 13.6f, 5.4f);
                        break;
                    case "xifez":
                        using (var p3 = new Pen(c, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawLine(p3, 4.5f, 4.5f, 15.5f, 15.5f); g.DrawLine(p3, 15.5f, 4.5f, 4.5f, 15.5f); }
                        break;
                    case "trainer":
                        using (var path = Rounded(new RectangleF(2.8f, 3.8f, 14.4f, 12.4f), 2)) g.DrawPath(pen, path);
                        using (var p1 = new Pen(c, 1.4f)) { g.DrawLine(p1, 7.6f, 4.5f, 7.6f, 15.5f); g.DrawLine(p1, 12.4f, 4.5f, 12.4f, 15.5f); }
                        g.FillRectangle(b, 6.1f, 3.8f, 3, 6.6f); g.FillRectangle(b, 10.9f, 3.8f, 3, 6.6f);
                        break;
                    case "prise":
                        using (var pot = new GraphicsPath())
                        {
                            pot.AddLine(4, 8.5f, 16, 8.5f); pot.AddLine(16, 8.5f, 16, 14);
                            pot.AddArc(11, 11.5f, 5, 5, 0, 90); pot.AddArc(4, 11.5f, 5, 5, 90, 90);
                            pot.CloseFigure();
                            g.DrawPath(pen, pot);
                        }
                        g.DrawLine(pen, 2.5f, 8.5f, 17.5f, 8.5f);
                        g.DrawBezier(pen, 8, 7.2f, 9, 6, 11, 6, 12, 7.2f);
                        g.DrawLine(pen, 4, 11, 2.2f, 11); g.DrawLine(pen, 16, 11, 17.8f, 11);
                        break;
                    case "gear":
                    case "settings":
                        g.DrawEllipse(pen, 7.4f, 7.4f, 5.2f, 5.2f);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(pen, 10 + (float)Math.Cos(a) * 5.2f, 10 + (float)Math.Sin(a) * 5.2f, 10 + (float)Math.Cos(a) * 7.2f, 10 + (float)Math.Sin(a) * 7.2f);
                        }
                        break;
                    case "out":   // opens in the browser
                        g.DrawLine(pen, 6, 4, 16, 4); g.DrawLine(pen, 16, 4, 16, 14); g.DrawLine(pen, 16, 4, 5, 15);
                        break;
                }
            }
            g.Restore(keep);
        }
    }

    // one release note: "# Ipmok 7.5.0 | 22.12.2026 | Titel" followed by "- point" lines (neuigkeiten.txt)
    class Note
    {
        public string App, Version, Date, Title;
        public List<string> Points = new List<string>();
        public static List<Note> Load()
        {
            var all = new List<Note>();
            try
            {
                Note n = null;
                foreach (string raw in File.ReadAllLines(Xob.InDir("neuigkeiten.txt"), Encoding.UTF8))
                {
                    string l = raw.Trim();
                    if (l.StartsWith("# "))
                    {
                        string[] p = l.Substring(2).Split('|');
                        string[] av = p[0].Trim().Split(' ');
                        n = new Note { App = av[0], Version = av.Length > 1 ? av[1] : "", Date = p.Length > 1 ? p[1].Trim() : "", Title = p.Length > 2 ? p[2].Trim() : "" };
                        all.Add(n);
                    }
                    else if (l.StartsWith("- ") && n != null) n.Points.Add(l.Substring(2));
                }
            }
            catch (Exception ex) { Xob.Log("neuigkeiten", ex); }
            return all;
        }
    }

    class Spot { public Rectangle R; public Action Do; public string Id; }

    class Shell : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        public static float Scale = 1f;
        static int S(float v) { return (int)Math.Round(v * Scale); }
        Font normal, bold, small, smallBold, title, pageTitle;

        // one line for every head: "Xob" in the side bar, the page names, Ipmok and Xifez, minimise and close
        const int HeadMid = 35;   // vertical middle of the head line
        const int Left = 264;     // where every page starts: titles, lists, the names of Ipmok and Xifez

        const TextFormatFlags Base = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
        const TextFormatFlags Lft = Base | TextFormatFlags.Left | TextFormatFlags.EndEllipsis, Rgt = Base | TextFormatFlags.Right, Mid = Base | TextFormatFlags.HorizontalCenter;

        readonly List<Spot> spots = new List<Spot>();
        string page, hover, down;
        bool still, round, quitting;
        Loaleo.MainForm etsik;
        XifezApp.MainForm xifez;
        readonly EventWaitHandle wake, free;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 400 };
        string palKey = "";
        List<Note> notes;
        string filter = "Alle";
        int scroll, scrollMax;
        string updateText, updateVersion;
        bool checking;
        readonly bool[] pick = new bool[4];   // first start
        readonly NotifyIcon tray = new NotifyIcon();   // by the clock while Xob runs in the background (Xifez on)

        static readonly string[] Apps = { "etsik", "xifez", "trainer", "prise" };
        static string AppName(string k) { return k == "etsik" ? "Ipmok" : k == "xifez" ? "Xifez" : k == "trainer" ? "Dur-Moll-Trainer" : "Prise"; }
        static string AppWhat(string k)
        {
            if (k == "etsik") return Tx.T("Fokus, Check und Aufräumen", "Focus, check and clean-up");
            if (k == "xifez") return Tx.T("Schliesst ablenkende Tabs", "Closes distracting tabs");
            if (k == "trainer") return Tx.T("Dur und Moll hören üben", "Practise hearing major and minor");
            return Tx.T("Rezepte sammeln", "Collect recipes");
        }

        public Shell(bool still, EventWaitHandle wake, EventWaitHandle free)
        {
            this.still = still; this.wake = wake; this.free = free;
            Text = Xob.Name;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            ClientSize = new Size(S(880), S(560));
            try { Icon = new Icon(Xob.InDir("xob.ico"), S(24), S(24)); } catch (Exception ex) { Xob.Log("logo", ex); }
            normal = new Font("Segoe UI", 13 * Scale, GraphicsUnit.Pixel);
            bold = new Font("Segoe UI Semibold", 13 * Scale, GraphicsUnit.Pixel);
            small = new Font("Segoe UI", 11 * Scale, GraphicsUnit.Pixel);
            smallBold = new Font("Segoe UI Semibold", 11 * Scale, GraphicsUnit.Pixel);
            title = new Font("Segoe UI Semibold", 15 * Scale, GraphicsUnit.Pixel);
            pageTitle = new Font("Segoe UI Semibold", 13 * Xob.Zoom * Scale, GraphicsUnit.Pixel);   // same as the names "Ipmok" and "Xifez" in their heads
            Place();

            if (Settings.On("xifez")) BootXifez(still);
            MakeTray();
            page = Settings.Get("start", "") != "fertig" ? "start" : First();

            timer.Tick += delegate
            {
                // colours changed in Ipmok or Xifez (or Xifez woke up): repaint the side bar
                string k = Pal.Now(page == "xifez").Key() + "|" + SideValue("etsik") + SideValue("xifez");
                if (k != palKey) { palKey = k; Invalidate(); }
            };
            timer.Start();
            KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && (page == "news" || page == "settings")) Close(); };
            Shown += delegate { ShowPage(page); CheckInBackground(false); };
        }

        string First()
        {
            if (Settings.On("etsik")) return "etsik";
            if (Settings.On("xifez")) return "xifez";
            return "settings";
        }

        void Place()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            var pos = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            string[] xy = Settings.Get("fenster", "").Split(';');
            int x, y;
            if (xy.Length == 2 && int.TryParse(xy[0], out x) && int.TryParse(xy[1], out y))
                foreach (Screen s in Screen.AllScreens)
                    if (s.WorkingArea.Contains(new Rectangle(x, y, S(160), S(80)))) pos = new Point(x, y);
            Location = pos;
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.Style |= 0x20000 | 0x80000; return p; }   // minimise box and system menu: a click on the taskbar button minimises and restores
        }

        protected override void SetVisibleCore(bool value)
        {
            if (still) { still = false; if (!IsHandleCreated) CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int v = 2; round = DwmSetWindowAttribute(Handle, 33, ref v, 4) == 0; } catch (Exception) { }
        }

        // --- the two apps inside the window ---------------------------------------------
        // the icon by the clock: open, focus, Xifez awake/asleep, quit
        void MakeTray()
        {
            try { tray.Icon = new Icon(Xob.InDir("xob.ico"), SystemInformation.SmallIconSize); } catch (Exception ex) { Xob.Log("logo", ex); }
            tray.Text = Xob.Name;
            var menu = new ContextMenuStrip();
            menu.Opening += delegate
            {
                menu.Items.Clear();
                var open = new ToolStripMenuItem(Tx.T("Öffnen", "Open"), null, delegate { OpenOn(null); });
                open.Font = new Font(open.Font, FontStyle.Bold);
                menu.Items.Add(open);
                if (Settings.On("etsik") && File.Exists(Loaleo.App.Exe))
                    menu.Items.Add(new ToolStripMenuItem(Tx.T("Fokus an/aus (Strg+Alt+M)", "Focus on/off (Ctrl+Alt+M)"), null, delegate
                    {
                        try { Process.Start(new ProcessStartInfo(Loaleo.App.Exe, "--toggle") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Xob.Log("fokus", ex); }
                    }));
                if (Settings.On("xifez") && xifez != null)
                {
                    bool awake = XifezApp.Guard.Awake;
                    menu.Items.Add(new ToolStripMenuItem(awake ? Tx.T("Xifez schlafen lassen", "Let Xifez sleep") : Tx.T("Xifez wecken", "Wake Xifez"), null, delegate { XifezApp.Guard.External(!awake); }));
                }
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(new ToolStripMenuItem(Tx.T("Beenden", "Quit"), null, delegate { Quit(); }));
            };
            menu.Items.Add("-");   // so that Opening runs
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenOn(null); };
            tray.Visible = Settings.On("xifez");
        }

        // Ctrl+1 Ipmok, Ctrl+2 Xifez, Ctrl+, settings - also while Ipmok or Xifez has the focus
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (page != "start")
            {
                if (keyData == (Keys.Control | Keys.D1) && Settings.On("etsik")) { ShowPage("etsik"); return true; }
                if (keyData == (Keys.Control | Keys.D2) && Settings.On("xifez")) { ShowPage("xifez"); return true; }
                if (keyData == (Keys.Control | Keys.Oemcomma)) { ShowPage("settings"); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { tray.Visible = false; tray.Dispose(); base.OnFormClosed(e); }

        void BootXifez(bool hidden)
        {
            if (xifez != null) return;
            try
            {
                XifezApp.App.OpenHook = delegate { OpenOn("xifez"); };
                XifezApp.App.QuitHook = delegate { Quit(); };
                xifez = XifezApp.Program.Boot(hidden, wake, free);
                Embed(xifez);
            }
            catch (Exception ex) { Xob.Log("xifez", ex); xifez = null; }
        }

        void BootIpmok()
        {
            if (etsik != null) return;
            try { etsik = Loaleo.Program.Boot(); Embed(etsik); }
            catch (Exception ex) { Xob.Log("etsik", ex); etsik = null; }
        }

        void Embed(Form f)
        {
            f.TopLevel = false;
            f.FormBorderStyle = FormBorderStyle.None;
            f.ShowInTaskbar = false;
            f.Visible = false;
            Controls.Add(f);
            // their name (20 in, middle 31 down, times the zoom) lands on the same line and edge as Xob's page titles
            f.Location = new Point(S(Left) - S(20 * Xob.Zoom), S(HeadMid) - S(31 * Xob.Zoom));
        }

        public void OpenOn(string p)
        {
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            if (p != null && page != "start") ShowPage(p);
        }

        void ShowPage(string p)
        {
            if (p == "etsik" && !Settings.On("etsik")) p = "settings";
            if (p == "xifez" && (!Settings.On("xifez") || xifez == null)) p = "settings";
            page = p;
            if (p == "etsik") BootIpmok();
            if (etsik != null) { etsik.Visible = p == "etsik"; if (p == "etsik") { etsik.Shown2(); etsik.BringToFront(); } }
            if (xifez != null) { xifez.Visible = p == "xifez"; if (p == "xifez") xifez.BringToFront(); }
            if (p == "news" && notes == null) notes = Note.Load();
            scroll = 0;
            hover = null;
            Invalidate();
        }

        // --- turning apps on and off ------------------------------------------------------
        void Turn(string k, bool on)
        {
            Settings.Set(k, on ? "1" : "0");
            try
            {
                if (k == "etsik")
                {
                    // Wi-Fi rules, update check and Ctrl+Alt+M only while Ipmok is on
                    Loaleo.App.RunHidden("Background.ps1", on ? "-Sync -Apply" : "-Remove");
                    if (File.Exists(Loaleo.App.Exe)) Process.Start(new ProcessStartInfo(Loaleo.App.Exe, "--hotkey " + (on ? "on" : "off")) { UseShellExecute = false, CreateNoWindow = true });
                    if (!on && etsik != null) { Controls.Remove(etsik); etsik.Dispose(); etsik = null; }
                }
                else if (k == "xifez")
                {
                    if (on)
                    {
                        if (xifez == null) BootXifez(false); else XifezApp.Guard.Start();
                        Autostart.On = true;
                        tray.Visible = true;
                    }
                    else if (xifez != null)
                    {
                        // Xifez stops watching and its icon by the clock goes; Xob keeps running
                        XifezApp.Guard.Stopped = true;
                        xifez.Visible = false;
                        tray.Visible = false;
                        Autostart.On = false;
                    }
                }
            }
            catch (Exception ex) { Xob.Log("an-aus " + k, ex); }
            Invalidate();
        }

        void Quit()
        {
            quitting = true;
            tray.Visible = false;
            Settings.Set("fenster", Left + ";" + Top);
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (Visible) Settings.Set("fenster", Left + ";" + Top);
            // Xifez keeps watching in the background (icon next to the clock); otherwise Xob ends
            if (!quitting && e.CloseReason == CloseReason.UserClosing && xifez != null && Settings.On("xifez")) { e.Cancel = true; Hide(); return; }
            base.OnFormClosing(e);
            if (!e.Cancel && e.CloseReason == CloseReason.UserClosing) Application.Exit();
        }

        // --- updates: Xob looks for them, also for Ipmok and Xifez ---------------------------
        void CheckInBackground(bool now)
        {
            if (checking) return;
            checking = true;
            if (now) { updateText = Tx.T("Suche nach Updates …", "Looking for updates …"); Invalidate(); }
            ThreadPool.QueueUserWorkItem(delegate
            {
                string v = null, text = null;
                try { v = now ? Loaleo.Updater.Check(true) : Loaleo.Updater.CheckDaily(); if (now && v == null) text = Tx.T("Neueste Version", "Latest version"); }
                catch (Exception ex)
                {
                    bool none = ex.Message.Contains("404");   // no release yet
                    if (!none) Xob.Log("update", ex);
                    if (now) text = none ? Tx.T("Neueste Version", "Latest version") : Tx.T("Keine Verbindung", "No connection");
                }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        checking = false; updateVersion = v; updateText = text;
                        Invalidate();
                        if (!now && v != null && Loaleo.Updater.Mode == "auto") InstallUpdate();   // set to "automatic" under Settings
                        if (text != null) { var t = new System.Windows.Forms.Timer { Interval = 4000 }; t.Tick += delegate { t.Stop(); t.Dispose(); updateText = null; Invalidate(); }; t.Start(); }
                    });
                }
                catch (Exception) { checking = false; }
            });
        }

        void InstallUpdate()
        {
            updateText = Tx.T("Lädt …", "Loading …");
            Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Loaleo.Updater.Install(); }
                catch (Exception ex)
                {
                    Xob.Log("update", ex);
                    try { BeginInvoke((Action)delegate { updateText = Tx.T("Hat nicht geklappt", "Didn't work"); Invalidate(); }); } catch (Exception) { }
                }
            });
        }

        // --- painting ---------------------------------------------------------------
        bool Add(string id, Rectangle r, Action a) { spots.Add(new Spot { Id = id, R = r, Do = a }); return hover == id; }
        // PreserveGraphicsClipping: otherwise scrolled text is drawn over the head of the page
        void Draw(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags fl) { TextRenderer.DrawText(g, t, f, r, c, fl | TextFormatFlags.PreserveGraphicsClipping); }
        int Width0(Graphics g, string t, Font f) { return TextRenderer.MeasureText(g, t, f, Size.Empty, Base).Width; }

        string SideValue(string k)
        {
            try
            {
                if (k == "etsik")
                {
                    if (SystemInformation.PowerStatus.BatteryChargeStatus == BatteryChargeStatus.NoSystemBattery) return "";
                    return Math.Round(SystemInformation.PowerStatus.BatteryLifePercent * 100) + " %";
                }
                if (k == "xifez" && xifez != null) return XifezApp.Guard.Awake ? Tx.T("wach", "awake") : Tx.T("schläft", "asleep");
            }
            catch (Exception) { }
            return "";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Pal.Now(page == "xifez");
            g.Clear(p.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            spots.Clear();
            int w = ClientSize.Width, h = ClientSize.Height;

            // window: minimise and close, top right
            Color quiet = p.Muted;
            var mr = new Rectangle(w - S(70), S(HeadMid - 13), S(26), S(26));
            bool mh = Add("min", mr, delegate { WindowState = FormWindowState.Minimized; });
            using (var pen = new Pen(mh ? p.Text : quiet, 1.5f * Scale)) g.DrawLine(pen, mr.X + S(8), mr.Y + S(13), mr.Right - S(8), mr.Y + S(13));
            var cr = new Rectangle(w - S(42), S(HeadMid - 13), S(26), S(26));
            bool ch = Add("close", cr, delegate { Close(); });
            using (var pen = new Pen(ch ? p.Text : quiet, 1.5f * Scale))
            {
                float cx = cr.X + cr.Width / 2f, cy = cr.Y + cr.Height / 2f, d = 4.5f * Scale;
                g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d); g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d);
            }

            if (page == "start") { Start(g, p, w, h); Border(g, p); return; }
            Side(g, p, h);
            if (page == "settings") SettingsPage(g, p, w, h);
            else if (page == "news") News(g, p, w, h);
            Border(g, p);
        }

        void Border(Graphics g, Pal p)
        {
            if (!round) using (var pen = new Pen(p.Dark)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        void Head(Graphics g, Pal p, int x, int y)
        {
            int lw = Width0(g, Xob.Name, bold);
            Draw(g, Xob.Name, bold, new Rectangle(x, y, lw + S(4), S(30)), p.Text, Lft);
            // light/dark and colour: bottom left, next to Settings (same place on every page)
        }

        void Side(Graphics g, Pal p, int h)
        {
            int sw = S(224);
            using (var pen = new Pen(p.Line)) g.DrawLine(pen, sw, 0, sw, h);
            Head(g, p, S(22), S(20));
            int y = S(72), x = S(16), rw = sw - S(32);
            Action<string, string, string, bool> row = delegate(string k, string name, string val, bool web)
            {
                var r = new Rectangle(x, y, rw, S(40));
                bool a = page == k;
                bool hv = Add("s-" + k, r, delegate { if (web) Xob.Open(k == "trainer" ? Xob.TrainerUrl : Xob.PriseUrl); else ShowPage(k); });
                if (a || hv)
                {
                    if (a) Art.Fill(g, new RectangleF(r.X + 2, r.Y + 2, r.Width, r.Height), S(12), Color.FromArgb(110, p.Dark));
                    Art.Fill(g, r, S(12), p.Face);
                }
                Color ic = k == "etsik" ? Art.Ipmok : k == "xifez" ? XifezApp.Theme.CrossColor : (a || hv ? p.Text : p.Muted);
                Art.Icon(g, k, new RectangleF(r.X + S(14), r.Y + S(10), S(20), S(20)), ic);
                Draw(g, name, a ? bold : normal, new Rectangle(r.X + S(46), r.Y, r.Width - S(90), r.Height), a || hv ? p.Text : p.Muted, Lft);
                if (web) Art.Icon(g, "out", new RectangleF(r.Right - S(24), r.Y + S(15), S(10), S(10)), p.Muted);   // right edge with the values above
                else Draw(g, val, small, new Rectangle(r.Right - S(70), r.Y, S(56), r.Height), p.Muted, Rgt);
                y += S(44);
            };
            if (Settings.On("etsik")) row("etsik", "Ipmok", SideValue("etsik"), false);
            if (Settings.On("xifez")) row("xifez", "Xifez", SideValue("xifez"), false);
            if (Settings.On("trainer") || Settings.On("prise"))
            {
                y += S(14);
                Draw(g, Tx.T("Öffnet im Browser", "Opens in the browser"), small, new Rectangle(x + S(20), y, rw, S(20)), p.Muted, Lft);
                y += S(26);
                if (Settings.On("trainer")) row("trainer", "Dur-Moll-Trainer", "", true);
                if (Settings.On("prise")) row("prise", "Prise", "", true);
            }
            y = h - S(20) - S(26) - S(44);
            int keepW = rw;
            rw -= S(60);   // room for light/dark and colour at a fixed place
            row("settings", Tx.T("Einstellungen", "Settings"), "", false);
            rw = keepW;
            {
                float q = 6.5f * Scale, my = y - S(44) + S(20);
                Color quiet = Loaleo.Theme.Mix(p.Bg, p.Muted, 0.67f);
                var hr = new Rectangle(x + rw - S(52), y - S(44) + S(7), S(26), S(26));
                float mx = hr.X + hr.Width / 2f;
                Color c = Add("hell", hr, delegate { Loaleo.Theme.ToggleNeutral(); if (etsik != null) etsik.ThemeChanged(); if (xifez != null) xifez.Invalidate(); }) ? p.Text : quiet;
                using (var b = new SolidBrush(c)) g.FillPie(b, mx - q, my - q, 2 * q, 2 * q, 90, 180);
                using (var pen = new Pen(c, 1.5f * Scale)) g.DrawEllipse(pen, mx - q, my - q, 2 * q, 2 * q);
                hr.Offset(S(26), 0); mx += S(26);
                bool hc = Add("farbe", hr, delegate { Loaleo.Theme.NextColor(); if (etsik != null) etsik.ThemeChanged(); if (xifez != null) xifez.Invalidate(); });
                using (var b = new SolidBrush(p.Accent)) g.FillEllipse(b, mx - q, my - q, 2 * q, 2 * q);
                if (hc) using (var pen = new Pen(p.Text, 1.5f * Scale)) g.DrawEllipse(pen, mx - q, my - q, 2 * q, 2 * q);
            }
            var nr = new Rectangle(x, h - S(20) - S(26), rw, S(26));
            bool nh = Add("s-news", nr, delegate { ShowPage("news"); });
            Draw(g, Tx.T("Versionshinweise", "Release notes"), page == "news" ? smallBold : small, new Rectangle(nr.X + S(14), nr.Y, S(100), nr.Height), page == "news" || nh ? p.Text : p.Muted, Lft);
            string v = updateVersion != null ? updateVersion + Tx.T(" installieren", " install") : "Xob v" + Xob.Version;
            var vr = new Rectangle(nr.Right - S(110), nr.Y, S(96), nr.Height);
            bool vh = Add("version", vr, delegate { if (updateVersion != null) InstallUpdate(); else CheckInBackground(true); });
            Draw(g, v, updateVersion != null ? smallBold : small, vr, vh ? p.Text : updateVersion != null ? p.Accent : p.Muted, Rgt);
        }

        void Switch(Graphics g, Pal p, Rectangle r, bool on)
        {
            Art.Fill(g, r, r.Height / 2f, on ? p.Accent : p.Dark);
            int k = S(16), m = S(3);
            var kr = new Rectangle(on ? r.Right - m - k : r.X + m, r.Y + (r.Height - k) / 2, k, k);
            using (var b = new SolidBrush(on ? (p.Accent.GetBrightness() > 0.7f ? p.Bg : Color.White) : p.Off)) g.FillEllipse(b, kr);
        }

        void PageTitle(Graphics g, Pal p, string t)
        {
            Draw(g, t, pageTitle, new Rectangle(S(Left), S(HeadMid - 20), S(400), S(40)), p.Text, Lft);
        }

        void SettingsPage(Graphics g, Pal p, int w, int h)
        {
            PageTitle(g, p, Tx.T("Einstellungen", "Settings"));
            int lx = S(248), top = S(92), cw = S(290);
            Draw(g, "Apps", small, new Rectangle(lx + S(16), top, cw, S(20)), p.Muted, Lft);
            int y = top + S(28);
            foreach (string k in Apps)
            {
                string key = k;
                var r = new Rectangle(lx, y, cw, S(52));
                bool on = Settings.On(k);
                bool hv = Add("a-" + k, r, delegate { Turn(key, !Settings.On(key)); });
                if (hv) Art.Fill(g, r, S(12), p.Face);
                Art.Logo(g, k, new RectangleF(r.X + S(16), r.Y + S(12), S(28), S(28)));
                Draw(g, AppName(k), normal, new Rectangle(r.X + S(56), r.Y + S(8), S(160), S(20)), p.Text, Lft);
                Draw(g, k == "trainer" || k == "prise" ? Tx.T("Öffnet im Browser", "Opens in the browser") : AppWhat(k), small, new Rectangle(r.X + S(56), r.Y + S(27), S(170), S(18)), p.Muted, Lft);
                Switch(g, p, new Rectangle(r.Right - S(56), r.Y + S(15), S(40), S(22)), on);
                y += S(56);
            }

            int rx = S(554);
            Draw(g, Tx.T("Allgemein", "General"), small, new Rectangle(rx + S(16), top, cw, S(20)), p.Muted, Lft);
            y = top + S(28);
            Action<string, string, Action, bool?> line = delegate(string id, string label, Action act, bool? sw)
            {
                var r = new Rectangle(rx, y, S(300), S(44));
                bool hv = Add(id, r, act);
                if (hv) Art.Fill(g, r, S(12), p.Face);
                Draw(g, label, normal, new Rectangle(r.X + S(16), r.Y, S(170), r.Height), p.Text, Lft);
                y += S(48);
            };
            line("sprache", Tx.T("Sprache", "Language"), delegate { SetLanguage(!Tx.En); }, null);
            Draw(g, Tx.En ? "English" : "Deutsch", small, new Rectangle(rx + S(150), y - S(48), S(134), S(44)), p.Muted, Rgt);
            if (xifez != null && Settings.On("xifez"))
            {
                line("kreuz", Tx.T("Kreuzfarbe", "Cross colour"), delegate { xifez.NextCross(); }, null);
                float d = 12 * Scale;
                using (var b = new SolidBrush(XifezApp.Theme.CrossColor)) g.FillEllipse(b, rx + S(284) - d, y - S(48) + (S(44) - d) / 2f, d, d);
            }
            bool auto = Autostart.On;
            line("autostart", Tx.T("Mit Windows starten", "Start with Windows"), delegate { Autostart.On = !Autostart.On; }, auto);
            Switch(g, p, new Rectangle(rx + S(244), y - S(48) + S(11), S(40), S(22)), auto);
            line("updates", "Updates", delegate { NextUpdateMode(); }, null);
            Draw(g, UpdateModeName(), small, new Rectangle(rx + S(150), y - S(48), S(134), S(44)), p.Muted, Rgt);
        }

        static string LookName()
        {
            string k = Loaleo.Theme.P.Key;
            if (k == "weiss") return Tx.T("Weiss", "White");
            if (k == "graphit") return Tx.T("Graphit", "Graphite");
            if (k == "himmel") return Tx.T("Himmel", "Sky");
            if (k == "lavendel") return Tx.T("Lavendel", "Lavender");
            if (k == "rose") return "Rosé";
            if (k == "sand") return "Sand";
            if (k == "salbei") return Tx.T("Salbei", "Sage");
            return Tx.T("Farbe", "Colour");
        }

        static string UpdateModeName()
        {
            string m = Loaleo.Updater.Mode;
            return m == "auto" ? Tx.T("automatisch", "automatic") : m == "off" ? Tx.T("aus", "off") : Tx.T("melden", "notify");
        }

        void NextUpdateMode()
        {
            string m = Loaleo.Updater.Mode;
            Loaleo.Settings.Set("update", m == "notify" ? "auto" : m == "auto" ? "off" : "notify");
            Invalidate();
        }

        void SetLanguage(bool en)
        {
            Settings.Set("sprache", en ? "en" : "de");
            try
            {
                Loaleo.Settings.Set("lang", en ? "en" : "de");
                Loaleo.L.Load(en ? "en" : "de");
                XifezApp.Tx.En = en;
                XifezApp.Settings.Set("sprache", en ? "en" : "de");
                if (etsik != null) etsik.ThemeChanged();
                if (xifez != null) xifez.Invalidate();
            }
            catch (Exception ex) { Xob.Log("sprache", ex); }
            Invalidate();
        }

        void News(Graphics g, Pal p, int w, int h)
        {
            PageTitle(g, p, Tx.T("Versionshinweise", "Release notes"));
            int x = S(264);
            foreach (string f in new[] { "Alle", "Xob", "Ipmok", "Xifez" })
            {
                string ff = f;
                string label = f == "Alle" ? Tx.T("Alle", "All") : f;
                int lw = Width0(g, label, f == filter ? bold : normal);
                var r = new Rectangle(x - S(4), S(72), lw + S(8), S(30));
                bool hv = Add("f-" + f, r, delegate { filter = ff; scroll = 0; Invalidate(); });
                Draw(g, label, f == filter ? bold : normal, new Rectangle(x, S(72), lw + S(4), S(24)), f == filter || hv ? p.Text : p.Muted, Lft);
                if (f == filter) using (var b = new SolidBrush(p.Accent)) g.FillEllipse(b, x + lw / 2f - 2.5f * Scale, S(98), 5 * Scale, 5 * Scale);
                x += lw + S(26);
            }
            string ut = updateText ?? (updateVersion != null ? updateVersion + Tx.T(" installieren", " install") : Tx.T("Nach Updates suchen", "Check for updates"));
            int uw = Width0(g, ut, bold);
            var ur = new Rectangle(w - S(40) - uw, S(72), uw, S(24));
            bool uh = updateText == null && Add("check", ur, delegate { if (updateVersion != null) InstallUpdate(); else CheckInBackground(true); });
            Draw(g, ut, bold, ur, uh ? p.Text : updateText != null ? p.Muted : p.Accent, Rgt);

            // the list, scrolls with the mouse wheel
            var area = new Rectangle(S(Left - 16), S(118), w - S(Left - 16) - S(24), h - S(118));
            GraphicsState keep = g.Save();
            g.SetClip(area);
            int y = area.Y - scroll;
            int total = 0;
            if (notes != null)
                foreach (Note n in notes)
                {
                    if (filter != "Alle" && n.App != filter) continue;
                    int bh = S(12) + S(22) + n.Points.Count * S(17) + S(12);
                    Color ic = n.App == "Ipmok" ? Art.Ipmok : n.App == "Xifez" ? XifezApp.Theme.CrossColor : p.Text;
                    if (n.App == "Xob") Art.Logo(g, "xob", new RectangleF(area.X + S(16), y + S(13), S(20), S(20)));
                    else Art.Icon(g, n.App.ToLowerInvariant(), new RectangleF(area.X + S(16), y + S(13), S(20), S(20)), ic);
                    string head = n.App + " " + n.Version;
                    int hw = Width0(g, head, bold);
                    Draw(g, head, bold, new Rectangle(area.X + S(50), y + S(12), hw + S(4), S(22)), p.Text, Lft);
                    Draw(g, n.Title, normal, new Rectangle(area.X + S(58) + hw, y + S(12), area.Width - S(160) - hw, S(22)), p.Text, Lft);
                    Draw(g, n.Date, small, new Rectangle(area.Right - S(110), y + S(12), S(94), S(22)), p.Muted, Rgt);
                    int py = y + S(36);
                    foreach (string pt in n.Points)
                    {
                        using (var b = new SolidBrush(p.Off)) g.FillEllipse(b, area.X + S(52), py + S(7), 4 * Scale, 4 * Scale);
                        Draw(g, pt, small, new Rectangle(area.X + S(62), py, area.Width - S(90), S(17)), p.Muted, Lft);
                        py += S(17);
                    }
                    y += bh;
                    total += bh;
                }
            g.Restore(keep);
            scrollMax = Math.Max(0, total - area.Height + S(20));
        }

        void Start(Graphics g, Pal p, int w, int h)
        {
            Head(g, p, S(22), S(HeadMid - 15));   // same place as in the side bar
            Draw(g, Tx.T("Was soll Xob für dich tun?", "What should Xob do for you?"), title, new Rectangle(0, S(96), w, S(26)), p.Text, Mid);
            Draw(g, Tx.T("Alles ist aus. Später unter Einstellungen änderbar.", "Everything is off. You can change it later in Settings."), small, new Rectangle(0, S(122), w, S(20)), p.Muted, Mid);
            int tw = S(184), th = S(236), gap = S(20), x = (w - 4 * tw - 3 * gap) / 2, y = S(178);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                string k = Apps[i];
                var r = new Rectangle(x, y, tw, th);
                bool hv = Add("t-" + k, r, delegate { pick[n] = !pick[n]; Invalidate(); });
                if (pick[i])
                {
                    Art.Fill(g, new RectangleF(r.X + S(3), r.Y + S(3), r.Width, r.Height), S(14), Color.FromArgb(120, p.Dark));
                    Art.Fill(g, r, S(14), p.Face);
                }
                else if (hv) Art.Fill(g, r, S(14), Color.FromArgb(120, p.Face));
                Art.Logo(g, k, new RectangleF(r.X + (tw - S(56)) / 2f, r.Y + S(28), S(56), S(56)));
                Draw(g, AppName(k), title, new Rectangle(r.X, r.Y + S(100), tw, S(24)), p.Text, Mid);
                Draw(g, AppWhat(k), small, new Rectangle(r.X + S(8), r.Y + S(126), tw - S(16), S(18)), p.Muted, Mid);
                if (k == "trainer" || k == "prise") Draw(g, Tx.T("Öffnet im Browser ↗", "Opens in the browser ↗"), small, new Rectangle(r.X, r.Y + S(146), tw, S(18)), p.Muted, Mid);
                Switch(g, p, new Rectangle(r.X + (tw - S(40)) / 2, r.Bottom - S(44), S(40), S(22)), pick[i]);
                x += tw + gap;
            }
            bool any = pick[0] || pick[1] || pick[2] || pick[3];
            string go = Tx.T("Los", "Go"), later = Tx.T("Später", "Later");
            int gw = Width0(g, go, bold), lw = Width0(g, later, bold);
            var gr = new Rectangle(w - S(48) - gw, h - S(58), gw, S(30));
            var lr = new Rectangle(gr.X - S(32) - lw, gr.Y, lw, S(30));
            bool lh = Add("later", lr, delegate { Close(); });
            Draw(g, later, bold, lr, lh ? p.Text : p.Muted, Rgt);
            bool gh = any && Add("go", gr, Begin);
            Draw(g, go, bold, gr, !any ? p.Off : gh ? p.Text : p.Accent, Rgt);
        }

        void Begin()
        {
            Settings.Set("start", "fertig");
            for (int i = 0; i < 4; i++) if (pick[i]) Turn(Apps[i], true);
            ShowPage(First());
        }

        // --- mouse -------------------------------------------------------------------
        Spot At(Point pt) { for (int i = spots.Count - 1; i >= 0; i--) if (spots[i].R.Contains(pt)) return spots[i]; return null; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Spot s = At(e.Location);
            string id = s == null ? null : s.Id;
            Cursor = s == null ? Cursors.Default : Cursors.Hand;
            if (id != hover) { hover = id; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { if (hover != null) { hover = null; Invalidate(); } base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Spot s = At(e.Location);
                if (s == null) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }   // move the window
                else down = s.Id;
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            Spot s = At(e.Location);
            if (s != null && s.Id == down && e.Button == MouseButtons.Left) { down = null; s.Do(); Invalidate(); }
            down = null;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (page == "news") { scroll = Math.Max(0, Math.Min(scrollMax, scroll - e.Delta / 2)); Invalidate(); }
            base.OnMouseWheel(e);
        }

        // --- pictures of every page (automatic test on GitHub) ------------------------------
        public void Pictures(string dir)
        {
            Directory.CreateDirectory(dir);
            Location = new Point(-5000, -5000);
            ShowInTaskbar = false;
            Show();
            try { BootIpmok(); } catch (Exception ex) { Xob.Log("bilder etsik", ex); }
            try { XifezApp.Theme.Load(); xifez = new XifezApp.MainForm(false); Embed(xifez); } catch (Exception ex) { Xob.Log("bilder xifez", ex); }
            Settings.All = true;
            foreach (string look in new[] { "graphit", "weiss" })
            {
                Loaleo.Theme.Use(look);
                if (etsik != null) etsik.ThemeChanged();
                foreach (string pg in new[] { "start", "etsik", "xifez", "settings", "news" })
                {
                    ShowPage(pg);
                    Application.DoEvents();
                    using (var b = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                        foreach (Control c in Controls)
                            if (c.Visible) using (var cb = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(cb, new Rectangle(0, 0, c.Width, c.Height)); using (Graphics g = Graphics.FromImage(b)) g.DrawImageUnscaled(cb, c.Location); }
                        b.Save(Path.Combine(dir, look + "-" + pg + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
            }
            quitting = true;
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] static extern uint GetDpiForSystem();

        [STAThread]
        static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            bool still = mode == "--still";
            bool created;
            using (var mutex = new Mutex(true, "Local\\loaleoXob", out created))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXob.show"))
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXifez.wach"))
            using (var free = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXifez.frei"))
            {
                if (!created && mode != "--bilder")
                {
                    // already running: Ipmok focus wakes Xifez, otherwise bring the window to the front
                    if (mode == "--wach") wake.Set();
                    else if (mode == "--frei") free.Set();
                    else if (!still) show.Set();
                    return 0;
                }
                bool dpi = false;
                try { dpi = SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch (Exception) { }
                if (!dpi) try { SetProcessDPIAware(); } catch (Exception) { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object o, ThreadExceptionEventArgs e) { Xob.Log("fenster", e.Exception); };
                float scale;
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) scale = g.DpiX / 96f;
                try { uint sys = GetDpiForSystem(); if (sys > 0) scale = Math.Max(scale, sys / 96f); } catch (Exception) { }
                Shell.Scale = scale;
                // Ipmok and Xifez inside: bigger, but notices and the cross on the screen stay their size
                Loaleo.App.Embedded = XifezApp.App.Embedded = true;
                Loaleo.Theme.Scale = XifezApp.Theme.Scale = scale * Xob.Zoom;
                XifezApp.Theme.Zoom = Xob.Zoom;
                try { Loaleo.Theme.MakeFonts(); Loaleo.L.Load(Loaleo.Settings.Get("lang", Tx.En ? "en" : "de")); Loaleo.Theme.Load(); }
                catch (Exception ex) { Xob.Log("etsik-look", ex); }

                if (mode == "--bilder" && args.Length > 1)
                {
                    using (var f = new Shell(false, wake, free)) f.Pictures(args[1]);
                    return 0;
                }

                if (still && !Settings.On("xifez")) return 0;   // started with Windows, but nothing runs in the background
                var form = new Shell(still, wake, free);
                if (mode == "--wach") wake.Set();
                new Thread(delegate()
                {
                    while (true)
                    {
                        show.WaitOne();
                        try { form.BeginInvoke((Action)delegate { form.OpenOn(null); }); } catch (Exception) { return; }
                    }
                }) { IsBackground = true }.Start();
                Application.Run(form);
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
