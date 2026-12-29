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
        public const float Zoom = 14f / 13f;   // Ipmok and Xifez: their 13 px text becomes the 14 px of Xob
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
        static readonly LoaleoZeiten.IniFile ini = new LoaleoZeiten.IniFile(Path.Combine(Xob.Data, "einstellungen.ini"), true);
        public static string Get(string k, string d) { return ini.Get(k, d); }
        public static bool All;   // pictures for the automatic test: every app shown, nothing saved
        public static bool On(string k) { return All || Get(k, "0") == "1"; }
        public static void Set(string k, string v) { try { ini.Set(k, v); } catch (Exception ex) { Xob.Log("einstellungen", ex); } }
    }

    static class Tx
    {
        public static bool ForceEn;   // pictures
        public static bool En { get { return ForceEn || !Settings.All && Settings.Get("sprache", "de") == "en"; } }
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
        public Color Frame, SwOff;   // around a card; switch that is off
        public Color On;   // the chosen colour for "on" (icons left, dot): always clear against the background
        public Color Card, Edge, Hover, Soft, Key0, Knob;   // cards and their thin border, row under the mouse, quiet text, keys
        public bool Night;
        public static Color Blend(Color a, Color b, float t) { return Mix(a, b, t); }
        static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        // one colour for everything, as in Ipmok: white, graphite or the chosen colour
        public static Pal Now()
        {
            var p = new Pal();
            Loaleo.Palette e = Loaleo.Theme.Ground;
            p.Bg = e.Bg; p.Face = e.Face; p.Off = e.LedOff; p.Text = e.Text; p.Muted = e.Muted; p.Accent = e.Accent;
            p.Dark = e.ShadowDark; p.Frame = e.FaceOn; p.SwOff = e.LedOff;
            p.Night = e.Key == "graphit";
            p.Knob = p.Night ? e.Bg : Color.White;
            p.Card = Loaleo.Theme.CardOf(e);
            p.Edge = Loaleo.Theme.EdgeOf(e);
            p.Hover = Mix(p.Card, p.Text, 0.055f);
            p.Key0 = Mix(p.Card, p.Text, 0.16f);
            p.Soft = Mix(p.Muted, p.Text, 0.55f);
            p.Line = Mix(p.Card, p.Text, 0.08f);
            p.On = !Loaleo.Theme.Neutral && Contrast(p.Accent, p.Bg) >= 3.2 ? p.Accent : Clear(XifezApp.Theme.CrossColor, p.Bg);   // one tone where the accent is clear enough
            return p;
        }

        static double Light(Color c)
        {
            Func<int, double> f = delegate(int v) { double x = v / 255.0; return x <= 0.03928 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B);
        }
        public static double Contrast(Color a, Color b) { double x = Light(a) + 0.05, y = Light(b) + 0.05; return Math.Max(x, y) / Math.Min(x, y); }

        // the same hue at full strength, darker (or lighter on graphite) until it is at least 3.2 : 1
        static Color Clear(Color c, Color bg)
        {
            if (Contrast(c, bg) >= 3.2) return c;
            bool dark = Light(bg) < 0.18;
            float h = c.GetHue(), l = c.GetBrightness();
            Color r = c;
            for (int i = 0; i < 80 && Contrast(r, bg) < 3.2; i++) { l += dark ? 0.01f : -0.01f; r = Hsl(h, 1f, l); }
            return r;
        }
        static Color Hsl(float h, float s, float l)
        {
            l = Math.Max(0, Math.Min(1, l));
            float c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2, r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; } else if (h < 120) { r = x; g = c; } else if (h < 180) { g = c; b = x; } else if (h < 240) { g = x; b = c; } else if (h < 300) { r = x; b = c; } else { r = c; b = x; }
            return Color.FromArgb((int)Math.Round((r + m) * 255), (int)Math.Round((g + m) * 255), (int)Math.Round((b + m) * 255));
        }
        public string Key() { return Bg.ToArgb() + "/" + Accent.ToArgb(); }
    }

    // the drawings: logos (white on black, for start and settings) and line icons (side bar)
    static class Art
    {
        public static readonly Color Ink = ColorTranslator.FromHtml("#161616");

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

        // a frame in a deeper tone with a title, inside it the card; returns the card
        public static Rectangle Frame(Graphics g, Pal p, Rectangle r, int head, int foot)
        {
            float k = Shell.Scale;
            SmoothingMode keep = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Fill(g, r, 18 * k, p.Frame);
            g.SmoothingMode = keep;
            int e = (int)Math.Round(4 * k);
            var c = new Rectangle(r.X + e, r.Y + head, r.Width - 2 * e, r.Height - head - Math.Max(e, foot));
            Card(g, c, 14 * k, p.Card, p.Edge);
            return c;
        }

        // card with a thin border and a hint of shadow below
        public static void Card(Graphics g, Rectangle r, float rad, Color fill, Color edge)
        {
            SmoothingMode keep = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Rounded(new RectangleF(r.X + 0.5f, r.Y + 0.5f + Shell.Scale, r.Width - 1, r.Height - 1), rad))
            using (var b = new SolidBrush(Color.FromArgb(18, 0, 0, 0))) g.FillPath(b, p);
            using (var p = Rounded(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                using (var pen = new Pen(edge)) g.DrawPath(pen, p);
            }
            g.SmoothingMode = keep;
        }

        // logo on a 100 x 100 grid, white motif on a black tile
        public static void Logo(Graphics g, string key, RectangleF r)
        {
            GraphicsState keep = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 100f, r.Height / 100f);
            if (key == "xob") { Cube(g); g.Restore(keep); return; }   // free-standing like the taskbar icon
            bool night = Loaleo.Theme.Ground.Key == "graphit";
            Color Ink = night ? ColorTranslator.FromHtml("#3A3A3A") : Art.Ink;   // still a tile on graphite
            Fill(g, new RectangleF(0, 0, 100, 100), 26, Ink);
            using (var w = new SolidBrush(Color.White))
            using (var k = new SolidBrush(Ink))
            {
                switch (key)
                {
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

        static readonly Color Grey = ColorTranslator.FromHtml("#76787C");   // stands out on white, on graphite and on both taskbars
        // Xob: a cube, grey with a white Y - as plain as Ipmok's knob and Xifez's cross
        static void Cube(Graphics g)
        {
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(new[] { new PointF(50, 12), new PointF(85.2f, 27), new PointF(85.2f, 73), new PointF(50, 88), new PointF(14.8f, 73), new PointF(14.8f, 27) });
                using (var b = new SolidBrush(Grey)) g.FillPath(b, path);
                using (var pen = new Pen(Grey, 16) { LineJoin = LineJoin.Round }) g.DrawPath(pen, path);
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
                    case "home":
                        g.DrawLines(pen, new[] { new PointF(2.8f, 9.6f), new PointF(10, 3.4f), new PointF(17.2f, 9.6f) });
                        g.DrawLines(pen, new[] { new PointF(4.8f, 8.4f), new PointF(4.8f, 16.6f), new PointF(15.2f, 16.6f), new PointF(15.2f, 8.4f) });
                        break;
                    case "search":
                        g.DrawEllipse(pen, 3.2f, 3.2f, 9.6f, 9.6f); g.DrawLine(pen, 11.8f, 11.8f, 16.6f, 16.6f);
                        break;
                    case "gear":
                    case "settings":
                        g.DrawLine(pen, 3, 6, 10.6f, 6); g.DrawLine(pen, 15.4f, 6, 17, 6); g.DrawEllipse(pen, 10.8f, 3.8f, 4.4f, 4.4f);
                        g.DrawLine(pen, 3, 14, 4.6f, 14); g.DrawLine(pen, 9.4f, 14, 17, 14); g.DrawEllipse(pen, 4.8f, 11.8f, 4.4f, 4.4f);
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

    partial class Shell : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        public static float Scale = 1f;
        static int S(float v) { return (int)Math.Round(v * Scale); }
        Font normal, bold, small, brand, tiny, title, pageTitle;

        // one line for every head: "Xob" in the side bar, the page names, Ipmok and Xifez, minimise and close
        const int WinW = 1000, WinH = 500, SideW = 280;
        const int HeadMid = 42;   // vertical middle of the head line
        new const int Left = 288;     // where every page starts: titles, lists, the names of Ipmok and Xifez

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
            if (k == "xifez") return Tx.T("Schließt ablenkende Tabs", "Closes distracting tabs");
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
            Measures();
            Place();

            Upgrade();
            if (Settings.On("xifez")) BootXifez(still);
            MakeTray();
            page = Settings.Get("start", "") != "fertig" ? "start" : "home";

            timer.Tick += delegate
            {
                // colours changed in Ipmok or Xifez (or Xifez woke up): repaint the side bar
                if (Visible && !Settings.All && Settings.On("etsik")) muted = Loaleo.Sound.Muted;   // also switched by shortcut or Wi-Fi rule
                string k = Pal.Now().Key() + "|" + Active("xifez") + muted + BatteryText();
                if (k != palKey) { palKey = k; SyncLook(); Invalidate(); }
                // Xob can run for days: look for a new version now and then (at most every three hours, see Updater)
                if (DateTime.Now > nextCheck) { nextCheck = DateTime.Now.AddHours(1); if (!Settings.All && !testing) CheckInBackground(false); }
            };
            timer.Start();
            KeyDown += delegate(object o, KeyEventArgs e)
            {
                // Esc: one page back in Ipmok and Xifez, otherwise it closes the window
                if (e.KeyCode != Keys.Escape || page == "start") return;
                if (page == "etsik" && etsik != null && etsik.GoBack()) return;
                if (page == "xifez" && xifez != null && xifez.Back()) return;
                Close();
            };
            Deactivate += delegate { StopRec(); };
            Shown += delegate
            {
                try { uint d = GetDpiForWindow(Handle); if (d > 0) Rescale(d, null); } catch (Exception) { }   // opened on another screen
                Location = Inside(Bounds);
                ShowPage(page);
                nextCheck = DateTime.Now.AddHours(1);
                CheckInBackground(false);
            };
        }

        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        DateTime nextCheck = DateTime.Now.AddMinutes(2);
        bool testing;

        // settings of older versions
        static void Upgrade()
        {
            if (Settings.All) return;
            // two switches for one connection ("Ipmok-Fokus mitschalten", "Fokus weckt Xifez") are one now
            if (XifezApp.Settings.Get("etsik", "") == "1") { Loaleo.Partner.On = true; XifezApp.Settings.Set("etsik", "0"); }
            // "start with Windows" was turned off by hand
            if (Settings.Get("autostart", "") == "" && (Settings.On("xifez") || Settings.On("palette")) && !Autostart.On) Settings.Set("autostart", "0");
        }

        void Measures()
        {
            ClientSize = new Size(S(WinW), S(WinH));
            try { Icon = new Icon(Xob.InDir("xob.ico"), S(24), S(24)); } catch (Exception ex) { Xob.Log("logo", ex); }
            normal = LoaleoZeiten.Schrift.Make("Mittel", 14 * Scale);
            bold = LoaleoZeiten.Schrift.Make("Halbfett", 14 * Scale);
            small = LoaleoZeiten.Schrift.Make("Text", 12 * Scale);
            tiny = LoaleoZeiten.Schrift.Make("Mittel", 11.4f * Scale);
            title = LoaleoZeiten.Schrift.Make("Halbfett", 16 * Scale);
            brand = LoaleoZeiten.Schrift.Make("Titel", 18 * Scale);
            pageTitle = LoaleoZeiten.Schrift.Make("Titel", 28 * Scale);
        }

        // Windows scaling, but never bigger than the screen
        public static float Fit(float scale, Rectangle room) { return Math.Min(scale, Math.Min(room.Width / (float)WinW, room.Height / (float)WinH)); }

        public static void SetScale(float scale)
        {
            Scale = scale;
            // Ipmok and Xifez inside: their text as big as Xob's; notices and the cross on the screen stay their size
            Loaleo.Theme.Scale = XifezApp.Theme.Scale = scale * Xob.Zoom;
            XifezApp.Theme.Zoom = Xob.Zoom;
        }

        // moved to a screen with another scaling: everything is drawn again in the right size
        void Rescale(float dpi, Point? at)
        {
            Screen screen = at != null ? Screen.FromPoint(new Point(at.Value.X + Width / 2, at.Value.Y + S(20))) : Screen.FromControl(this);
            float want = Fit(dpi / 96f, screen.WorkingArea);
            if (Math.Abs(want - Scale) < 0.01f) return;
            StopRec();
            SetScale(want);
            Loaleo.Theme.MakeFonts();
            XifezApp.Theme.MakeFonts();
            Measures();
            if (at != null) Location = at.Value;
            if (palette != null) { palette.Dispose(); palette = null; }
            if (etsik != null) { Controls.Remove(etsik); etsik.Dispose(); etsik = null; }   // built again; a running clean-up is picked up
            if (xifez != null) { Fill(xifez); xifez.Rescale(); }
            if (page != null) ShowPage(page);
        }

        void Place()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            var pos = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
            string[] xy = Settings.Get("fenster", "").Split(';');
            int x, y;
            if (xy.Length == 2 && int.TryParse(xy[0], out x) && int.TryParse(xy[1], out y)) pos = Inside(new Rectangle(x, y, Width, Height));
            Location = pos;
        }

        // the whole window on the screen where most of it was; that screen may be gone or smaller now
        static Point Inside(Rectangle r)
        {
            Rectangle a = Screen.FromRectangle(r).WorkingArea;
            return new Point(Math.Max(a.Left, Math.Min(r.X, a.Right - r.Width)), Math.Max(a.Top, Math.Min(r.Y, a.Bottom - r.Height)));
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
            hotSet = "";
            HookPalette();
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
                    menu.Items.Add(new ToolStripMenuItem(Tx.T("Fokus an/aus", "Focus on/off") + (Shortcuts.Get("fokus") == null ? "" : " (" + Shortcuts.Get("fokus").Text + ")"), null, delegate { FocusNotice(); }));
                if (Settings.On("xifez") && xifez != null)
                {
                    bool awake = XifezApp.Guard.Awake;
                    menu.Items.Add(new ToolStripMenuItem(awake ? Tx.T("Xifez schlafen lassen", "Let Xifez sleep") : Tx.T("Xifez wecken", "Wake Xifez"), null, delegate { XifezApp.Guard.Set(!awake); }));
                }
                if (Settings.On("palette")) menu.Items.Add(new ToolStripMenuItem(Tx.T("Befehlspalette", "Command palette"), null, delegate { OpenPalette(); }));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(new ToolStripMenuItem(Tx.T("Beenden", "Quit"), null, delegate { Quit(); }));
            };
            menu.Items.Add("-");   // so that Opening runs
            tray.ContextMenuStrip = menu;
            tray.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenOn(null); };
            tray.Visible = Stays;
        }

        // Xifez watches and the palette waits for its shortcut: then Xob stays by the clock when its window is closed
        // (also if you want it to start with Windows: otherwise there would be nothing to start)
        public static bool Stays { get { return Settings.On("xifez") || Settings.On("palette") || Settings.Get("autostart", "") == "1"; } }
        void Background()
        {
            tray.Visible = Stays;
            string own = Settings.Get("autostart", "");   // your own choice counts; without one Xob starts with Windows when it has something to do
            Autostart.On = own == "" ? Stays : own == "1";
        }

        // focus on/off with the small notice, for when the window is not in front
        void FocusNotice()
        {
            try { Process.Start(new ProcessStartInfo(Loaleo.App.Exe, "--toggle") { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception ex) { Xob.Log("fokus", ex); }
        }

        // Ctrl+1 Ipmok, Ctrl+2 Xifez, Ctrl+, settings (unless changed) - also while Ipmok or Xifez has the focus
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (page != "start")
            {
                foreach (string id in new[] { "ipmok", "xifez", "settings" })
                {
                    Combo c = Shortcuts.Active(id) ? Shortcuts.Get(id) : null;
                    if (c != null && c.Data == keyData) { ShowPage(id == "ipmok" ? "etsik" : id); return true; }
                }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e) { Recorder.Unhook(); tray.Visible = false; tray.Dispose(); base.OnFormClosed(e); }

        void BootXifez(bool hidden)
        {
            if (xifez != null) return;
            try
            {
                XifezApp.App.OpenHook = delegate { OpenOn("xifez"); };
                XifezApp.App.QuitHook = delegate { Quit(); };
                wake.Reset(); free.Reset();   // from a time when Xifez was off
                xifez = XifezApp.Program.Boot(hidden, wake, free);
                Embed(xifez);
                SyncLook();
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
            Fill(f);
        }

        // beside the side bar; the title above is Xob's
        static void Fill(Form f) { f.Bounds = new Rectangle(S(Left + 24), S(76), S(664), S(388)); }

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
            StopRec();
            if (p != page) keyNote = keyBad ? keyNote : null;
            page = p;
            if (Settings.On("etsik") && !Settings.All) muted = Loaleo.Sound.Muted;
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
                        Background();
                    }
                    else if (xifez != null)
                    {
                        // Xifez stops watching and its icon by the clock goes; Xob keeps running
                        XifezApp.Guard.Stopped = true;
                        xifez.Visible = false;
                        Background();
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
            // Xifez or the palette is on: Xob stays in the background (icon next to the clock); otherwise it ends
            StopRec();
            if (!quitting && e.CloseReason == CloseReason.UserClosing && Stays) { e.Cancel = true; Hide(); return; }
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
                        if (!now && v != null)
                        {
                            if (Loaleo.Updater.Mode == "auto") InstallUpdate();   // set to "automatic" under Settings
                            else if (!Visible && Settings.Get("gemeldet", "") != v)   // window closed: say it once per version
                            {
                                Settings.Set("gemeldet", v);
                                new Loaleo.Notice(Loaleo.L.F("msg.update", v), Loaleo.L.T("msg.open"), 12000, delegate { InstallUpdate(); }).Show();
                            }
                        }
                        if (text != null) ClearNote();
                    });
                }
                catch (Exception) { checking = false; }
            });
        }

        // short messages beside the logo go away by themselves
        void ClearNote()
        {
            var t = new System.Windows.Forms.Timer { Interval = 4000 };
            t.Tick += delegate { t.Stop(); t.Dispose(); updateText = null; Invalidate(); };
            t.Start();
        }

        const string AfterUpdate = "nachUpdate";   // window was closed: the new version starts by the clock as well
        public static bool StartsStill()
        {
            DateTime t;
            string v = Settings.Get(AfterUpdate, "");
            if (v == "") return false;
            Settings.Set(AfterUpdate, "");
            return DateTime.TryParse(v, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t) && Math.Abs((DateTime.Now - t).TotalMinutes) < 10;
        }

        void InstallUpdate()
        {
            Settings.Set(AfterUpdate, Visible ? "" : DateTime.Now.ToString("s"));
            updateText = Tx.T("Lädt …", "Loading …");
            Invalidate();
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Loaleo.Updater.Install(); }
                catch (Exception ex)
                {
                    Xob.Log("update", ex);
                    try { BeginInvoke((Action)delegate { Settings.Set(AfterUpdate, ""); updateText = Tx.T("Hat nicht geklappt", "Didn't work"); Invalidate(); ClearNote(); }); } catch (Exception) { }
                }
            });
        }

        // --- painting ---------------------------------------------------------------
        bool Add(string id, Rectangle r, Action a) { spots.Add(new Spot { Id = id, R = r, Do = a }); return hover == id; }
        // PreserveGraphicsClipping: otherwise scrolled text is drawn over the head of the page
        void Draw(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags fl) { TextRenderer.DrawText(g, t, f, r, c, fl | TextFormatFlags.PreserveGraphicsClipping); }
        int Width0(Graphics g, string t, Font f) { return TextRenderer.MeasureText(g, t, f, Size.Empty, Base).Width; }

        // the icon has the chosen colour while Xifez is awake or the focus is on, otherwise it is black or white
        bool Active(string k) { return k == "xifez" ? xifez != null && XifezApp.Guard.Awake : muted == true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Pal.Now();
            g.Clear(p.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            spots.Clear();
            int w = ClientSize.Width, h = ClientSize.Height;

            // window: minimise and close, top right as in Windows
            var mr = new Rectangle(w - S(92), 0, S(46), S(32));
            bool mh = Add("min", mr, delegate { WindowState = FormWindowState.Minimized; });
            var cr = new Rectangle(w - S(46), 0, S(46), S(32));
            bool ch = Add("close", cr, delegate { Close(); });
            if (mh) using (var b = new SolidBrush(p.Edge)) g.FillRectangle(b, mr);
            if (ch) using (var b = new SolidBrush(ColorTranslator.FromHtml("#C42B1C"))) g.FillRectangle(b, cr);
            float d = 5 * Scale, cy = S(16);
            using (var pen = new Pen(mh ? p.Text : p.Soft, Math.Max(1f, Scale))) { float mx = mr.X + mr.Width / 2f; g.DrawLine(pen, mx - d, cy, mx + d, cy); }
            using (var pen = new Pen(ch ? Color.White : p.Soft, Math.Max(1f, Scale))) { float cx = cr.X + cr.Width / 2f; g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d); g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d); }

            if (page == "start") { Start(g, p, w, h); Border(g, p); return; }
            Side(g, p, h);
            if (page == "home") HomePage(g, p);
            else if (page == "etsik" || page == "xifez") PageTitle(g, p, page == "etsik" ? "Ipmok" : "Xifez");
            else if (page == "settings") SettingsPage(g, p);
            else if (page == "news") News(g, p, w, h);
            Border(g, p);
        }

        void Border(Graphics g, Pal p)
        {
            if (!round) using (var pen = new Pen(p.Dark)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        void Side(Graphics g, Pal p, int h)
        {
            Art.Logo(g, "xob", new RectangleF(S(22), S(HeadMid - 19), S(38), S(38)));
            Draw(g, Xob.Name, brand, new Rectangle(S(70), S(21), S(150), S(23)), p.Text, Lft);
            string v = updateText ?? (updateVersion != null ? updateVersion + Tx.T(" installieren", " install") : "v" + Xob.Version);
            var vr = new Rectangle(S(70), S(43), Width0(g, v, small) + S(4), S(20));
            bool vh = Add("version", vr, delegate { if (updateVersion != null) InstallUpdate(); else CheckInBackground(true); });
            Draw(g, v, small, vr, vh ? p.Text : updateVersion != null && updateText == null ? p.On : p.Muted, Lft);
            if (updateText == null)
            {
                string nt = Tx.T("Versionshinweise", "Release notes");
                var nr = new Rectangle(vr.Right + S(6), S(43), Width0(g, nt, small) + S(2), S(20));
                bool nh = Add("s-news", nr, delegate { ShowPage("news"); });
                Draw(g, nt, small, nr, page == "news" || nh ? p.Text : p.Muted, Lft);
                using (var pen = new Pen(Pal.Blend(p.Bg, p.Muted, nh ? 0.8f : 0.35f))) g.DrawLine(pen, nr.X, nr.Bottom - S(1), nr.Right - S(2), nr.Bottom - S(1));
            }

            // search: opens the command palette; its shortcut stands beside it
            var sr = new Rectangle(S(16), S(80), S(232), S(36));
            bool sh = Add("suche", sr, OpenPalette);
            Art.Card(g, sr, S(10), sh ? p.Hover : p.Card, p.Edge);
            Art.Icon(g, "search", new RectangleF(sr.X + S(10), sr.Y + S(10), S(16), S(16)), p.Muted);
            Draw(g, Tx.T("Suchen", "Search"), normal, new Rectangle(sr.X + S(34), sr.Y, S(100), sr.Height), p.Muted, Lft);
            Combo pc = Settings.On("palette") ? Shortcuts.Get("palette") : null;
            if (pc != null) Keys0(g, p, pc.Parts(), sr.Right - S(8), sr.Y, sr.Height, 20, p.Muted);

            int y = S(130), rw = S(232);
            Action<string, string, string, bool> row = delegate(string k, string name, string val, bool web)
            {
                var r = new Rectangle(S(16), y, rw, S(36));
                bool a = page == k;
                bool hv = Add("s-" + k, r, delegate { if (web) Xob.Open(k == "trainer" ? Xob.TrainerUrl : Xob.PriseUrl); else ShowPage(k); });
                if (a || hv) Art.Fill(g, r, S(8), Color.FromArgb(a ? 15 : 8, p.Text));
                Color ic = (k == "etsik" || k == "xifez") && Active(k) ? p.On : p.Text;
                Art.Icon(g, k, new RectangleF(r.X + S(10), r.Y + S(9), S(18), S(18)), ic);
                int vw = val == "" ? 0 : Width0(g, val, small) + S(8);
                Draw(g, name, normal, new Rectangle(r.X + S(40), r.Y, r.Width - S(50) - (web ? S(20) : vw), r.Height), p.Text, Lft);
                if (web) Art.Icon(g, "out", new RectangleF(r.Right - S(20), r.Y + S(13), S(10), S(10)), p.Muted);
                else if (vw > 0) Draw(g, val, small, new Rectangle(r.Right - S(10) - vw, r.Y, vw, r.Height), p.Muted, Rgt);
                y += S(38);
            };
            row("home", Tx.T("Startseite", "Home"), "", false);
            if (Settings.On("etsik")) row("etsik", "Ipmok", BatteryText(), false);
            if (Settings.On("xifez")) row("xifez", "Xifez", "", false);
            if (Settings.On("trainer") || Settings.On("prise"))
            {
                y += S(10);
                Draw(g, Tx.T("Im Browser", "In the browser"), small, new Rectangle(S(26), y, rw, S(20)), p.Muted, Lft);
                y += S(24);
                if (Settings.On("trainer")) row("trainer", "Dur-Moll-Trainer", "", true);
                if (Settings.On("prise")) row("prise", "Prise", "", true);
            }

            // bottom, always at the same place: settings, light/dark, colour
            y = h - S(52);
            rw = S(156);
            row("settings", Tx.T("Einstellungen", "Settings"), "", false);
            {
                float q = 6.5f * Scale, my = h - S(52) + S(18);
                var hr = new Rectangle(S(174), h - S(52), S(36), S(36));
                float mx = hr.X + hr.Width / 2f;
                if (Add("hell", hr, ToggleLook)) Art.Fill(g, hr, S(8), Color.FromArgb(8, p.Text));
                using (var b = new SolidBrush(p.Text)) g.FillPie(b, mx - q, my - q, 2 * q, 2 * q, 90, 180);
                using (var pen = new Pen(p.Text, 1.5f * Scale)) g.DrawEllipse(pen, mx - q, my - q, 2 * q, 2 * q);
                hr.Offset(S(38), 0); mx += S(38);
                if (Add("farbe", hr, delegate { Loaleo.Theme.NextColor(); LookChanged(); })) Art.Fill(g, hr, S(8), Color.FromArgb(8, p.Text));
                using (var b = new SolidBrush(p.On)) g.FillEllipse(b, mx - q, my - q, 2 * q, 2 * q);   // the chosen colour, also while white or graphite is on
            }
        }

        // keys as small chips, from the right edge to the left; returns where they begin
        int Keys0(Graphics g, Pal p, string[] parts, int right, int y, int h, int size, Color c)
        {
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                int kw = Math.Max(S(size), Width0(g, parts[i], tiny) + S(10));
                var k = new Rectangle(right - kw, y + (h - S(size)) / 2, kw, S(size));
                Art.Fill(g, k, S(size >= 24 ? 6 : 5), Pal.Blend(p.Card, p.Text, 0.06f));
                Draw(g, parts[i], tiny, k, c, Mid);
                right -= kw + S(4);
            }
            return right;
        }

        // charge of the battery beside Ipmok; nothing on a PC without one
        static string BatteryText()
        {
            if (Settings.All) return "84 %";
            try
            {
                PowerStatus s = SystemInformation.PowerStatus;
                if ((s.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery)) != 0 || s.BatteryLifePercent > 1f || (int)s.BatteryChargeStatus == 255) return "";
                return (int)Math.Round(s.BatteryLifePercent * 100) + " %";
            }
            catch (Exception) { return ""; }
        }

        void LookChanged() { if (etsik != null) etsik.ThemeChanged(); SyncLook(); Invalidate(); }
        void SyncLook() { Loaleo.Theme.State = XifezApp.Theme.State = Pal.Now().On; if (XifezApp.Theme.Follow(Loaleo.Theme.XifezLook, Loaleo.Theme.XifezColor) && xifez != null) xifez.LookChanged(); Loaleo.Theme.State = XifezApp.Theme.State = Pal.Now().On; }
        void ToggleLook() { Loaleo.Theme.ToggleNeutral(); LookChanged(); }

        // switch: a pill with a round knob
        void Switch(Graphics g, Pal p, Rectangle r, bool on)
        {
            r = new Rectangle(r.Right - S(34), r.Y + (r.Height - S(20)) / 2, S(34), S(20));
            Art.Fill(g, r, r.Height / 2f, on ? p.Accent : p.SwOff);
            float k = 16 * Scale;
            using (var b = new SolidBrush(p.Knob)) g.FillEllipse(b, on ? r.Right - S(2) - k : r.X + S(2), r.Y + (r.Height - k) / 2f, k, k);
        }

        bool? muted;   // focus of Ipmok

        // --- start page ------------------------------------------------------------------------
        const int Top = 80, HeadH = 36;   // where the first card begins; title line of a frame
        void FrameTitle(Graphics g, Pal p, string t, Rectangle r) { Draw(g, t, bold, new Rectangle(r.X + S(16), r.Y + S(1), r.Width - S(32), S(HeadH - 1)), p.Text, Lft); }
        void RowLine(Graphics g, Pal p, Rectangle card, int y) { using (var pen = new Pen(p.Line)) g.DrawLine(pen, card.X + 1, y, card.Right - 2, y); }
        void RowHover(Graphics g, Pal p, Rectangle r) { Art.Fill(g, Rectangle.Inflate(r, -S(4), -S(4)), S(10), p.Hover); }

        void HomePage(Graphics g, Pal p)
        {
            PageTitle(g, p, Tx.T("Startseite", "Home"));
            bool ip = Settings.On("etsik"), xi = Settings.On("xifez") && xifez != null, awake = XifezApp.Guard.Awake;
            Action<int, string, string, bool, Action> tile = delegate(int n, string k, string label, bool can, Action act)
            {
                var r = new Rectangle(S(Left) + n * S(175), S(Top), S(163), S(84));
                bool hv = can && Add("q-" + k, r, act);
                Art.Card(g, r, S(14), hv ? p.Hover : p.Card, p.Edge);
                Color ic = !can ? p.Off : (k == "etsik" || k == "xifez") && Active(k) ? p.On : p.Text;
                Art.Icon(g, k, new RectangleF(r.X + S(14), r.Y + S(14), S(20), S(20)), ic);
                Draw(g, label, normal, new Rectangle(r.X + S(14), r.Bottom - S(36), r.Width - S(20), S(24)), can ? p.Text : p.Muted, Lft);
                if (k == "trainer" || k == "prise") Art.Icon(g, "out", new RectangleF(r.Right - S(25), r.Y + S(15), S(10), S(10)), p.Muted);
            };
            tile(0, "etsik", ip && muted == null ? Tx.T("Kein Ton", "No sound") : ip && muted == true ? Tx.T("Fokus aus", "Focus off") : Tx.T("Fokus an", "Focus on"), ip && muted != null, delegate
            {
                muted = Loaleo.Sound.Toggle();
                if (muted != null) Loaleo.Partner.Focus(muted.Value);
            });
            tile(1, "xifez", awake && xi ? Tx.T("Schlafen lassen", "Let it sleep") : Tx.T("Xifez wecken", "Wake Xifez"), xi, delegate { XifezApp.Guard.Set(!awake); });
            tile(2, "trainer", "Trainer", true, delegate { Xob.Open(Xob.TrainerUrl); });
            tile(3, "prise", "Prise", true, delegate { Xob.Open(Xob.PriseUrl); });

            int rh = S(62);
            var frame = new Rectangle(S(Left), S(Top + 100), S(688), S(HeadH) + 4 * rh + S(4));
            var card = Art.Frame(g, p, frame, S(HeadH), 0);
            FrameTitle(g, p, "Apps", frame);
            int y = card.Y;
            foreach (string k in Apps)
            {
                string key = k;
                bool web = k == "trainer" || k == "prise", on = Settings.On(k);
                var r = new Rectangle(card.X, y, card.Width, rh);
                // the row opens the app, the switch turns it on and off
                if (web || on) { if (Add("o-" + k, r, delegate { if (web) Xob.Open(key == "trainer" ? Xob.TrainerUrl : Xob.PriseUrl); else ShowPage(key); })) RowHover(g, p, r); }
                if (y > card.Y) RowLine(g, p, card, y);
                Art.Logo(g, k, new RectangleF(r.X + S(14), r.Y + (rh - S(34)) / 2, S(34), S(34)));
                Draw(g, AppName(k), normal, new Rectangle(r.X + S(62), r.Y + S(11), S(300), S(20)), p.Text, Lft);
                Draw(g, web ? Tx.T("Im Browser", "In the browser") : AppWhat(k), small, new Rectangle(r.X + S(62), r.Y + S(31), S(300), S(20)), p.Muted, Lft);
                Add("a-" + k, new Rectangle(r.Right - S(76), r.Y, S(76), rh), delegate { Turn(key, !Settings.On(key)); if (key == "etsik") muted = Loaleo.Sound.Muted; });
                Switch(g, p, new Rectangle(r.Right - S(56), r.Y, S(40), rh), on);
                y += rh;
            }
        }

        void PageTitle(Graphics g, Pal p, string t)
        {
            Draw(g, t, pageTitle, new Rectangle(S(Left), S(HeadMid - 21), S(400), S(42)), p.Text, Lft);
        }

        void SettingsPage(Graphics g, Pal p)
        {
            PageTitle(g, p, Tx.T("Einstellungen", "Settings"));
            bool both = Settings.On("etsik") && Settings.On("xifez");
            int rh = S(62), n = 0;
            var frame = new Rectangle(S(Left), S(Top), S(392), S(HeadH) + rh * (both ? 5 : 4) + S(4));
            var card = Art.Frame(g, p, frame, S(HeadH), 0);
            FrameTitle(g, p, Tx.T("Allgemein", "General"), frame);
            Func<string, string, string, Action, Rectangle> line = delegate(string id, string label, string val, Action act)
            {
                var r = new Rectangle(card.X, card.Y + n * rh, card.Width, rh);
                if (Add(id, r, act)) RowHover(g, p, r);
                if (n++ > 0) RowLine(g, p, card, r.Y);
                string[] lb = label.Split('\n');   // second line: what it does
                Draw(g, lb[0], normal, new Rectangle(r.X + S(16), lb.Length > 1 ? r.Y + S(11) : r.Y, S(300), lb.Length > 1 ? S(20) : rh), p.Text, Lft);
                if (lb.Length > 1) Draw(g, lb[1], small, new Rectangle(r.X + S(16), r.Y + S(31), S(314), S(20)), p.Muted, Lft);
                if (val != null) Draw(g, val, small, new Rectangle(r.Right - S(156), r.Y, S(140), rh), p.Muted, Rgt);
                return new Rectangle(r.Right - S(56), r.Y, S(40), rh);
            };
            line("sprache", Tx.T("Sprache", "Language"), Tx.En ? "English" : "Deutsch", delegate { SetLanguage(!Tx.En); });
            line("updates", "Updates", UpdateModeName(), delegate { NextUpdateMode(); });
            Rectangle sw = line("autostart", Tx.T("Mit Windows starten", "Start with Windows"), null, delegate { Settings.Set("autostart", Autostart.On ? "0" : "1"); Background(); Invalidate(); });
            Switch(g, p, sw, Autostart.On);
            sw = line("palette", Tx.T("Befehlspalette\nAlles per Tastatur, auch ohne offenes Fenster", "Command palette\nEverything by keyboard, window open or not"), null, delegate { TurnPalette(!Settings.On("palette")); });
            Switch(g, p, sw, Settings.On("palette"));
            if (both)
            {
                sw = line("zusammen", Tx.T("Fokus und Xifez gemeinsam\nTon aus und Xifez wach, immer zusammen", "Focus and Xifez together\nSound off and Xifez awake, always both"), null, delegate { Loaleo.Partner.On = !Loaleo.Partner.On; XifezApp.Guard.Refresh(); Invalidate(); });
                Switch(g, p, sw, Loaleo.Partner.On);
            }

            KeysCard(g, p, S(Left + 404), S(Top), S(284));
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
                if (xifez != null) xifez.Relabel();
            }
            catch (Exception ex) { Xob.Log("sprache", ex); }
            Invalidate();
        }

        void News(Graphics g, Pal p, int w, int h)
        {
            PageTitle(g, p, Tx.T("Versionshinweise", "Release notes"));
            var frame = new Rectangle(S(Left), S(Top), S(688), h - S(Top) - S(24));
            var card = Art.Frame(g, p, frame, S(44), 0);
            int x = frame.X + S(10);
            foreach (string f in new[] { "Alle", "Xob", "Ipmok", "Xifez" })
            {
                string ff = f;
                string label = f == "Alle" ? Tx.T("Alle", "All") : f;
                int lw = Width0(g, label, normal);
                var r = new Rectangle(x, frame.Y + S(8), lw + S(20), S(28));
                bool hv = Add("f-" + f, r, delegate { filter = ff; scroll = 0; Invalidate(); });
                if (f == filter) Art.Card(g, r, S(8), p.Card, p.Edge);
                Draw(g, label, normal, r, f == filter || hv ? p.Text : p.Muted, Mid);
                x += r.Width + S(4);
            }
            string ut = updateText ?? (updateVersion != null ? updateVersion + Tx.T(" installieren", " install") : Tx.T("Nach Updates suchen", "Check for updates"));
            int uw = Width0(g, ut, normal);
            var ur = new Rectangle(frame.Right - S(16) - uw, frame.Y + S(8), uw, S(28));
            bool uh = updateText == null && Add("check", ur, delegate { if (updateVersion != null) InstallUpdate(); else CheckInBackground(true); });
            Draw(g, ut, normal, ur, updateVersion != null && updateText == null ? p.On : uh ? p.Text : p.Muted, Rgt);

            // the list, scrolls with the mouse wheel
            var area = new Rectangle(card.X + 1, card.Y + S(4), card.Width - 2, card.Height - S(8));
            GraphicsState keep = g.Save();
            g.SetClip(area);
            int y = area.Y - scroll;
            int total = 0;
            if (notes != null)
                foreach (Note n in notes)
                {
                    if (filter != "Alle" && n.App != filter) continue;
                    int bh = S(12) + S(22) + n.Points.Count * S(18) + S(12);
                    Color ic = p.Text;
                    if (n.App == "Xob") Art.Logo(g, "xob", new RectangleF(area.X + S(16), y + S(13), S(20), S(20)));
                    else Art.Icon(g, n.App.ToLowerInvariant(), new RectangleF(area.X + S(16), y + S(13), S(20), S(20)), ic);
                    string head = n.App + " " + n.Version;
                    int hw = Width0(g, head, normal);
                    Draw(g, head, bold, new Rectangle(area.X + S(50), y + S(12), hw + S(4), S(22)), p.Text, Lft);
                    Draw(g, n.Title, normal, new Rectangle(area.X + S(58) + hw, y + S(12), area.Width - S(160) - hw, S(22)), p.Text, Lft);
                    Draw(g, n.Date, small, new Rectangle(area.Right - S(110), y + S(12), S(94), S(22)), p.Muted, Rgt);
                    int py = y + S(36);
                    foreach (string pt in n.Points)
                    {
                        using (var b = new SolidBrush(p.Off)) g.FillEllipse(b, area.X + S(52), py + S(7), 4 * Scale, 4 * Scale);
                        Draw(g, pt, small, new Rectangle(area.X + S(62), py, area.Width - S(90), S(18)), p.Muted, Lft);
                        py += S(18);
                    }
                    y += bh;
                    total += bh;
                }
            g.Restore(keep);
            scrollMax = Math.Max(0, total - area.Height + S(20));
        }

        void Start(Graphics g, Pal p, int w, int h)
        {
            Draw(g, Tx.T("Was soll Xob für dich tun?", "What should Xob do for you?"), pageTitle, new Rectangle(0, S(56), w, S(42)), p.Text, Mid);
            Draw(g, Tx.T("Alles ist aus. Später auf der Startseite änderbar.", "Everything is off. You can change it later on the start page."), small, new Rectangle(0, S(106), w, S(20)), p.Muted, Mid);
            int tw = S(200), th = S(236), gap = S(16), x = (w - 4 * tw - 3 * gap) / 2, y = S(148);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                string k = Apps[i];
                var r = new Rectangle(x, y, tw, th);
                bool hv = Add("t-" + k, r, delegate { pick[n] = !pick[n]; Invalidate(); });
                Art.Card(g, r, S(18), hv ? p.Hover : p.Card, pick[i] ? p.Accent : p.Edge);
                Art.Logo(g, k, new RectangleF(r.X + (tw - S(56)) / 2f, r.Y + S(28), S(56), S(56)));
                Draw(g, AppName(k), title, new Rectangle(r.X, r.Y + S(100), tw, S(24)), p.Text, Mid);
                Draw(g, AppWhat(k), small, new Rectangle(r.X + S(8), r.Y + S(126), tw - S(16), S(18)), p.Muted, Mid);
                if (k == "trainer" || k == "prise") Draw(g, Tx.T("Im Browser", "In the browser"), small, new Rectangle(r.X, r.Y + S(146), tw, S(18)), p.Muted, Mid);
                Switch(g, p, new Rectangle(r.X + (tw - S(34)) / 2 - S(6), r.Bottom - S(44), S(40), S(22)), pick[i]);
                x += tw + gap;
            }
            bool any = pick[0] || pick[1] || pick[2] || pick[3];
            string go = Tx.T("Los", "Go"), later = Tx.T("Später", "Later");
            int gw = Width0(g, go, bold), lw = Width0(g, later, bold);
            var gr = new Rectangle(w - S(76) - gw, h - S(62), gw + S(28), S(36));
            var lr = new Rectangle(gr.X - S(20) - lw, gr.Y, lw, S(36));
            bool lh = Add("later", lr, delegate { Close(); });
            Draw(g, later, bold, lr, lh ? p.Text : p.Muted, Rgt);
            bool gh = any && Add("go", gr, Begin);
            Art.Fill(g, gr, S(10), !any ? p.SwOff : gh ? Pal.Blend(p.Accent, p.Bg, 0.14f) : p.Accent);
            Draw(g, go, bold, gr, p.Knob, Mid);
        }

        void Begin()
        {
            Settings.Set("start", "fertig");
            for (int i = 0; i < 4; i++) if (pick[i]) Turn(Apps[i], true);
            ShowPage("home");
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
            Loaleo.Dial.Still = true;
            Show();
            try { BootIpmok(); } catch (Exception ex) { Xob.Log("bilder etsik", ex); }
            try { XifezApp.Theme.Load(); xifez = new XifezApp.MainForm(false); Embed(xifez); } catch (Exception ex) { Xob.Log("bilder xifez", ex); }
            Settings.All = true;
            try { Loaleo.L.Load("de"); XifezApp.Tx.En = false; if (xifez != null) xifez.Relabel(); } catch (Exception ex) { Xob.Log("bilder sprache", ex); }
            foreach (string l0 in new[] { "graphit", "weiss", "himmel", "rose", "sand", "en" })
            {
                string look = l0;
                Tx.ForceEn = l0 == "en";
                if (Tx.ForceEn) try { Loaleo.L.Load("en"); XifezApp.Tx.En = true; if (xifez != null) xifez.Relabel(); } catch (Exception ex) { Xob.Log("bilder sprache", ex); }
                Loaleo.Theme.Use(Tx.ForceEn ? "graphit" : look);
                bool active = look == "graphit" || look == "himmel" || look == "sand";
                XifezApp.Guard.Awake = active; muted = active;
                LookChanged();
                foreach (string pg in new[] { "start", "home", "taste", "etsik", "etsik-battery", "etsik-times", "etsik-type", "etsik-rules", "etsik-calendar", "etsik-auto", "etsik-startup", "etsik-fokus", "etsik-running", "etsik-done", "etsik-result", "etsik-startupfull", "etsik-batteryfull", "etsik-hogs", "etsik-hog", "xifez", "xifez-Zeiten", "xifez-Seiten", "xifez-Animationen", "xifez-Zeit eintippen", "xifez-Kalender", "xifez-Wo", "settings", "news" })
                {
                    string[] sub = pg.Split('-');
                    if (sub[0] == "xifez" && xifez != null) xifez.Go(sub.Length > 1 ? sub[1] : "");
                    ShowPage(pg == "taste" ? "settings" : sub[0]);
                    if (sub[0] == "etsik" && etsik != null) etsik.ShowFor(sub.Length > 1 ? sub[1] : "main");
                    XifezApp.Guard.Awake = active;
                    if (pg == "taste") { rec = "palette"; keyBad = true; keyNote = Shortcuts.Problem("palette", Combo.Parse("Ctrl+C")); }   // a shortcut that is taken
                    Application.DoEvents();
                    using (var b = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(b, new Rectangle(0, 0, Width, Height));
                        foreach (Control c in Controls)
                            if (c.Visible) using (var cb = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(cb, new Rectangle(0, 0, c.Width, c.Height)); using (Graphics g = Graphics.FromImage(b)) g.DrawImageUnscaled(cb, c.Location); }
                        b.Save(Path.Combine(dir, look + "-" + pg.Replace(" ", "") + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    rec = null; keyNote = null; keyBad = false;
                }
                MakePalette();
                palette.Location = new Point(-5000, -5000);
                palette.Open(false);
                Application.DoEvents();
                using (var b = new Bitmap(palette.Width, palette.Height)) { palette.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, look + "-palette.png"), System.Drawing.Imaging.ImageFormat.Png); }
                palette.Hide();
            }
            quitting = true;
        }

        // --- automatic test on GitHub: real key presses into a shortcut field and into the palette ------
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        static void Press(params Keys[] keys)
        {
            foreach (Keys k in keys) keybd_event((byte)k, 0, 0, UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event((byte)keys[i], 0, 2, UIntPtr.Zero);
            for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); }
        }

        static void ClickOn(Control c, int x, int y)
        {
            if (c == null) return;
            var l = (IntPtr)((y << 16) | (x & 0xFFFF));
            SendMessage(c.Handle, 0x201, (IntPtr)1, l); SendMessage(c.Handle, 0x202, IntPtr.Zero, l);
            for (int i = 0; i < 12; i++) { Application.DoEvents(); Thread.Sleep(10); }
        }

        // taken: a shortcut that another program has registered (Ctrl+Alt+F9 in the workflow)
        public void Test(string file)
        {
            var o = new List<string>();
            Action<string, bool> ok = delegate(string what, bool good) { o.Add((good ? "ok    " : "FEHLER ") + what + (good ? "" : "   [rec " + (rec ?? "-") + ", " + (keyNote ?? "") + "]")); };
            testing = true;
            Settings.Set("sprache", "de");
            Show(); Activate();
            for (int i = 0; i < 150; i++) { Application.DoEvents(); Thread.Sleep(10); }   // until the window has settled
            ShowPage("home");
            foreach (string look in new[] { "graphit", "salbei", "weiss", "himmel" })
            {
                Loaleo.Theme.Use(look); LookChanged();
                foreach (bool wake in new[] { true, false })
                {
                    XifezApp.Guard.Awake = wake;
                    ok("eine Farbe ueberall: " + look + (wake ? ", wach" : ", schlaeft"), Loaleo.Theme.Ground.Bg.ToArgb() == Pal.Now().Bg.ToArgb() && XifezApp.Theme.P.Bg.ToArgb() == Pal.Now().Bg.ToArgb() && Loaleo.Theme.P.Bg.ToArgb() == Pal.Now().Bg.ToArgb() && Active("xifez") == wake);
                }
            }
            ok("eigene Schriften geladen: " + normal.Name + ", " + pageTitle.Name, LoaleoZeiten.Schrift.Own && normal.Name == "Xob Text Mittel" && pageTitle.Name == "Xob Titel" && Loaleo.Theme.Bold.Name == "Xob Text Halbfett" && XifezApp.Theme.Small.Name == "Xob Text");
            ok("Palette ist zuerst aus", !Settings.On("palette"));
            TurnPalette(true);
            ok("Palette hat ein freies Kuerzel: " + (Shortcuts.Get("palette") == null ? "-" : Shortcuts.Get("palette").Text), hotSet != "");
            string before = Shortcuts.Get("palette") + "";
            StartRec("palette");
            Press(Keys.ControlKey, Keys.C);
            ok("Strg+C: Meldung, Feld leer, wartet weiter: " + keyNote, keyBad && rec == "palette" && recNow == null);
            Press(Keys.ControlKey, Keys.Menu, Keys.F9);
            ok("von anderem Programm belegt: " + keyNote, keyBad && rec == "palette" && recNow == null);
            Press(Keys.LWin, Keys.E);
            ok("Win+E: " + keyNote, keyBad && rec == "palette");
            Press(Keys.ControlKey, Keys.D1);
            ok("schon in Xob (Strg+1): " + keyNote, keyBad && rec == "palette");
            ok("altes Kuerzel bleibt, solange kein neues gilt", Shortcuts.Get("palette") + "" == before);
            Press(Keys.ControlKey, Keys.ShiftKey, Keys.F8);
            ok("freies Kuerzel gespeichert: " + Shortcuts.Get("palette"), rec == null && Shortcuts.Get("palette") + "" == "Ctrl+Shift+F8" && hotSet == "Ctrl+Shift+F8");
            for (int i = 0; i < 40; i++) { Application.DoEvents(); Thread.Sleep(10); }
            Press(Keys.ControlKey, Keys.ShiftKey, Keys.F8);
            ok("Kuerzel oeffnet die Palette", palette != null && palette.Visible);
            Press(Keys.Escape);
            ok("Esc schliesst sie", palette != null && !palette.Visible);
            ok("Suche findet Aufräumen", PaletteForm.Find(Commands(), "aufraum").Count == 1);
            StartRec("fokus");
            Press(Keys.ControlKey, Keys.Menu, Keys.F7);
            ok("Fokus-Kuerzel: " + Loaleo.Hotkey.Keys, rec == null && Loaleo.Hotkey.Installed && Loaleo.Hotkey.Keys == "Ctrl+Alt+F7");
            StartRec("ipmok");
            Press(Keys.Delete);
            ok("Entf loescht das Kuerzel", rec == null && Shortcuts.Get("ipmok") == null);
            StartRec("ipmok");
            Press(Keys.Escape);
            ok("Esc bricht ab", rec == null && Shortcuts.Get("ipmok") == null);
            TurnPalette(false);
            ok("Palette aus: Kuerzel wieder frei", hotSet == "" && Shortcuts.RegisterHotKey(IntPtr.Zero, 7, 6, (uint)Keys.F8));
            // the lists of Ipmok and Xifez: a click lands on the right row, the way back works
            ShowPage("etsik");
            for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); }
            foreach (string[] t in new[] { new[] { "main.battery", "battery" }, new[] { "main.startup", "startup" }, new[] { "set.rules", "rules" }, new[] { "set.times", "times" }, new[] { "set.auto", "auto" } })
            {
                Control row = etsik.Entry(Loaleo.L.T(t[0]));
                if (row == null && t[1] == "battery") { o.Add("-     kein Akku auf diesem PC"); continue; }
                ClickOn(row, 40, 20);
                ok("Ipmok, Klick auf " + Loaleo.L.T(t[0]) + ": " + etsik.View, etsik.View == t[1]);
                ClickOn(etsik.Back, 10, 10);
                ok("   zurueck: " + etsik.View, etsik.View == "main");
            }
            if (xifez == null) BootXifez(false);
            ShowPage("xifez");
            for (int i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(10); }
            string[] names = { null, "Zeiten", "Wo", "Wie streng", "Animationen", "Seiten", "Browser" };
            for (int n = 1; n < names.Length; n++)
            {
                ClickOn(xifez, S(316 + 60), S((180 - 3.5f * 43 + 43 * n + 21) * Xob.Zoom));
                ok("Xifez, Klick auf " + names[n] + ": " + xifez.Page, xifez.Page == names[n]);
                ClickOn(xifez, S(316 + 40), S(19));
                ok("   zurueck: " + xifez.Page, xifez.Page == "");
            }
            Action<int> pause = delegate(int n) { for (int i = 0; i < n; i++) { Application.DoEvents(); Thread.Sleep(10); } };
            Func<bool, bool> waits = delegate(bool awake) { for (int i = 0; i < 400 && XifezApp.Guard.Awake != awake; i++) { Application.DoEvents(); Thread.Sleep(10); } return XifezApp.Guard.Awake == awake; };
            try
            {
                // by hand against the plan
                XifezApp.Guard.Everywhere = true;
                var full = new XifezApp.Day(); for (int i = 0; i < 48; i++) full.S[i] = true;
                for (int i = 0; i < 7; i++) XifezApp.Guard.SavePlan(i, full);
                XifezApp.Guard.FreeToday = false; XifezApp.Guard.Refresh();
                ok("nach Plan wach", XifezApp.Guard.Awake);
                XifezApp.Guard.Set(false);
                ok("Schlafen lassen wirkt auch gegen den Plan", !XifezApp.Guard.Awake);
                XifezApp.Guard.Set(true);
                ok("Wecken wirkt", XifezApp.Guard.Awake);
                for (int i = 0; i < 7; i++) XifezApp.Guard.SavePlan(i, new XifezApp.Day());
                XifezApp.Guard.Set(false); XifezApp.Guard.External(false);
                // one switch, both directions
                Loaleo.Partner.On = false;
                Loaleo.Partner.Focus(true); pause(60);
                ok("Schalter aus: Fokus weckt Xifez nicht", !XifezApp.Guard.Awake);
                Loaleo.Partner.On = true;
                Loaleo.Partner.Focus(true);
                ok("Schalter an: Fokus weckt Xifez", waits(true));
                Loaleo.Partner.Focus(false);
                ok("Fokus aus: Xifez schlaeft wieder", waits(false));
                Loaleo.Partner.On = false;
                // Esc: back, back, then close
                ShowPage("etsik"); etsik.ShowFor("times"); Activate();
                Press(Keys.Escape);
                ok("Esc auf Unterseite von Ipmok: " + etsik.View, Visible && etsik.View == "main");
                ShowPage("xifez"); xifez.Go("Kalender"); Activate();
                Press(Keys.Escape);
                ok("Esc im Kalender von Xifez: " + xifez.Page, Visible && xifez.Page == "Zeiten");
                Press(Keys.Escape);
                ok("Esc nochmal: Hauptseite", Visible && xifez.Page == "");
                // starting with Windows is your choice
                Settings.Set("xifez", "0"); Settings.Set("palette", "0"); Settings.Set("autostart", "1"); Background();
                ok("Mit Windows starten allein: Xob bleibt bei der Uhr", Stays && Autostart.On && tray.Visible);
                Settings.Set("autostart", "0"); TurnPalette(true);
                ok("Palette an aendert deine Wahl nicht", Stays && !Autostart.On);
                TurnPalette(false);
                Settings.Set("autostart", ""); Settings.Set("xifez", "1"); Background();
                ok("ohne eigene Wahl: startet mit Xifez", Autostart.On);
                // another scaling, as when dragged to another screen
                SendMessage(Handle, 0x02E0, (IntPtr)(72 | 72 << 16), IntPtr.Zero); pause(20);
                ShowPage("etsik"); pause(20);
                ok("anderer Bildschirm (75 %): Fenster " + ClientSize.Width + ", Ipmok " + (etsik == null ? 0 : etsik.Width), ClientSize.Width == 750 && etsik != null && etsik.Width == 498);
                ClickOn(etsik.Entry(Loaleo.L.T("set.times")), 40, 15);
                ok("   Klick in Ipmok: " + etsik.View, etsik.View == "times");
                ShowPage("xifez"); ClickOn(xifez, S(376), S((180 - 3.5f * 43 + 43 + 21) * Xob.Zoom));
                ok("   Klick in Xifez: " + xifez.Page, xifez.Page == "Zeiten");
                using (var b = new Bitmap(Width, Height)) { DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(Path.ChangeExtension(file, ".png")); }
                SendMessage(Handle, 0x02E0, (IntPtr)(96 | 96 << 16), IntPtr.Zero); pause(20);
                ok("   und zurueck: " + ClientSize.Width, ClientSize.Width == (int)Math.Round(WinW * Fit(1f, Screen.FromControl(this).WorkingArea)));
                // window half outside the screen
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Point q = Inside(new Rectangle(wa.Right - 200, wa.Bottom - 100, Width, Height));
                ok("Fenster immer ganz auf dem Bildschirm", wa.Contains(new Rectangle(q, Size)));
                // settings: two programs write the same file
                string ini = Path.Combine(Path.GetTempPath(), "xob-ini-test.ini");
                File.Delete(ini);
                var one = new LoaleoZeiten.IniFile(ini, false); var two = new LoaleoZeiten.IniFile(ini, false);
                one.Set("a", "1"); two.Set("b", "2"); one.Set("c", "3"); two.Set("a", "4");
                var both = new LoaleoZeiten.IniFile(ini, false);
                ok("Einstellungen: nichts geht verloren", both.Get("a", "") + both.Get("b", "") + both.Get("c", "") == "423");
                var threads = new List<Thread>();
                for (int t = 0; t < 4; t++) { int n = t; var th = new Thread(delegate() { var f = new LoaleoZeiten.IniFile(ini, false); for (int i = 0; i < 25; i++) f.Set("t" + n + "-" + i, "1"); }); threads.Add(th); th.Start(); }
                foreach (Thread th in threads) th.Join();
                int found = 0; both = new LoaleoZeiten.IniFile(ini, false);
                for (int t = 0; t < 4; t++) for (int i = 0; i < 25; i++) if (both.Get("t" + t + "-" + i, "") == "1") found++;
                ok("   auch gleichzeitig: " + found + " von 100", found == 100);
                // colours: "on" is easy to see in every look
                foreach (string look in new[] { "himmel", "lavendel", "rose", "sand", "salbei" })
                    foreach (string ground in new[] { look, "weiss", "graphit" })
                    {
                        Loaleo.Theme.Use(look); Loaleo.Theme.Use(ground); LookChanged();
                        double c = Pal.Contrast(Pal.Now().On, Pal.Now().Bg);
                        ok("Symbol an, " + look + " auf " + ground + ": " + ColorTranslator.ToHtml(Pal.Now().On) + " " + c.ToString("0.0"), c >= 3.1);
                    }
                // a failed update does not hide the release notes for ever
                updateText = "x"; ClearNote(); pause(450);
                ok("Meldung geht von selbst weg", updateText == null);
                // a cleanup that ended without a result is noticed
                {
                    string pf = Path.Combine(Path.GetTempPath(), "xob-lauf.txt");
                    Func<int, bool> lost = delegate(int pid)
                    {
                        File.WriteAllText(pf, "START|" + pid + "\r\nSTEP|2|6|x\r\n");
                        var j = new Loaleo.Job("cleanup", pf, null); j.Poll();
                        return j.Seen && j.Step == 2 && j.Lost();
                    };
                    var ps = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -Command Start-Sleep 60") { UseShellExecute = false, CreateNoWindow = true });
                    ok("Aufräumen läuft: wird weiter gezeigt", !lost(ps.Id));
                    ps.Kill(); ps.WaitForExit();
                    ok("Aufräumen abgestürzt: wird erkannt", lost(ps.Id));
                    File.Delete(pf);
                }
            }
            catch (Exception ex) { o.Add("FEHLER Ausnahme: " + ex); }
            File.WriteAllLines(file, o.ToArray(), Encoding.UTF8);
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
            bool still = mode == "--still" || mode == "--wach" || mode == "--frei";   // woken by the focus: no window
            if (mode == "--symbol") { Symbol.Refresh(); return 0; }   // Setup, after every install and update
            bool created;
            using (var mutex = new Mutex(true, "Local\\loaleoXob", out created))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXob.show"))
            using (var wake = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXifez.wach"))
            using (var free = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\loaleoXifez.frei"))
            {
                if (!created && mode != "--bilder" && mode != "--pruefe")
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
                Loaleo.App.Embedded = XifezApp.App.Embedded = true;
                Shell.SetScale(Shell.Fit(scale, Screen.PrimaryScreen.WorkingArea));   // small screens: the whole window still fits
                try { Loaleo.Theme.MakeFonts(); Loaleo.L.Load(Loaleo.Settings.Get("lang", Tx.En ? "en" : "de")); Loaleo.Theme.Load(); }
                catch (Exception ex) { Xob.Log("etsik-look", ex); }

                if (mode == "--bilder" && args.Length > 1)
                {
                    using (var f = new Shell(false, wake, free)) f.Pictures(args[1]);
                    return 0;
                }

                if (mode == "--pruefe" && args.Length > 1)
                {
                    using (var f = new Shell(false, wake, free)) f.Test(args[1]);
                    return 0;
                }

                if (mode == "" && Shell.StartsStill()) still = true;
                if (still && !Shell.Stays) return 0;   // started with Windows, but nothing runs in the background
                Symbol.RefreshInBackground();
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
