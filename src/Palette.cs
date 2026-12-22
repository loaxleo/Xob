// The command palette: one small window, everything by keyboard. Off until it is turned on under Settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XobApp
{
    class Command { public string Logo, Name, Sub, Right, Words; public Action Do; }

    // text field with a hint in a readable colour (the one of Windows is too dark on graphite)
    class HintBox : TextBox
    {
        public string Hint = "";
        public Color HintColor;
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != 0x000F && m.Msg != 0x0317 && m.Msg != 0x0318) return;
            if (TextLength > 0) return;   // only now: asking for the length sends a message to this method
            using (Graphics g = m.Msg == 0x000F ? Graphics.FromHwnd(Handle) : Graphics.FromHdc(m.WParam))
                TextRenderer.DrawText(g, Hint, Font, new Point(1, 0), HintColor, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    class PaletteForm : Form
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        const int Rows = 6;
        const TextFormatFlags Base = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

        readonly HintBox box = new HintBox();
        readonly Func<List<Command>> source;
        readonly Func<string> key;
        readonly Font big, normal, small;
        List<Command> all = new List<Command>(), hits = new List<Command>();
        int sel, first;
        Point lastMouse;
        Pal p = Pal.Now(false);
        static int S(float v) { return (int)Math.Round(v * Shell.Scale); }

        public PaletteForm(Func<List<Command>> source, Func<string> key)
        {
            this.source = source; this.key = key;
            Text = "Xob";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            ClientSize = new Size(S(640), S(420));
            big = new Font("Segoe UI", 16 * Shell.Scale, GraphicsUnit.Pixel);
            normal = new Font("Segoe UI", 14 * Shell.Scale, GraphicsUnit.Pixel);
            small = new Font("Segoe UI", 12 * Shell.Scale, GraphicsUnit.Pixel);
            box.BorderStyle = BorderStyle.None;
            box.Font = big;
            box.SetBounds(S(54), (S(56) - box.PreferredHeight) / 2, S(566), box.PreferredHeight);
            box.TextChanged += delegate { if (box.TextLength < 2) box.Invalidate(); Filter(); };
            Controls.Add(box);
            Deactivate += delegate { Hide(); };
        }

        protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80; c.ClassStyle |= 0x20000; return c; } }   // not in Alt+Tab
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int v = 2; DwmSetWindowAttribute(Handle, 33, ref v, 4); } catch (Exception) { }
        }

        public void Open(bool front)
        {
            p = Pal.Now(false);
            box.BackColor = p.Card; box.ForeColor = p.Text; box.HintColor = p.Muted;
            box.Hint = Tx.T("Was möchtest du tun?", "What do you want to do?");
            all = source();
            box.Text = "";
            Filter();
            if (front)
            {
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
                Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 3);
            }
            lastMouse = Cursor.Position;
            Show();
            if (front) { SetForegroundWindow(Handle); Activate(); box.Focus(); }
            Invalidate();
        }

        // "aufraumen" also finds "Aufräumen"
        static string Plain(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s.ToLowerInvariant().Replace("ß", "ss").Normalize(NormalizationForm.FormD))
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        public static List<Command> Find(List<Command> all, string text)
        {
            string[] words = Plain(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var start = new List<Command>(); var rest = new List<Command>();
            foreach (Command c in all)
            {
                string name = Plain(c.Name), hay = " " + name + " " + Plain(c.Sub + " " + c.Words);
                bool ok = true;
                foreach (string w in words) if (hay.IndexOf(w, StringComparison.Ordinal) < 0) { ok = false; break; }
                if (ok) (words.Length > 0 && name.StartsWith(words[0], StringComparison.Ordinal) ? start : rest).Add(c);
            }
            start.AddRange(rest);
            return start;
        }

        void Filter() { hits = Find(all, box.Text); sel = first = 0; Invalidate(); }

        void Move0(int d)
        {
            if (hits.Count == 0) return;
            sel = (sel + d + hits.Count) % hits.Count;
            if (sel < first) first = sel;
            if (sel >= first + Rows) first = sel - Rows + 1;
            Invalidate();
        }

        void Run()
        {
            if (sel >= hits.Count) return;
            Command c = hits[sel];
            Hide();
            try { c.Do(); } catch (Exception ex) { Xob.Log("palette", ex); }
        }

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Down || k == Keys.Tab) { Move0(1); return true; }
            if (k == Keys.Up || k == (Keys.Tab | Keys.Shift)) { Move0(-1); return true; }
            if (k == Keys.Return) { Run(); return true; }
            if (k == Keys.Escape) { Hide(); return true; }
            return base.ProcessCmdKey(ref m, k);
        }

        Rectangle Row(int i) { return new Rectangle(S(8), S(64) + i * S(48), ClientSize.Width - S(16), S(44)); }
        int RowAt(Point pt) { for (int i = 0; i < Rows && first + i < hits.Count; i++) if (Row(i).Contains(pt)) return first + i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Cursor.Position == lastMouse) return;   // the window opened under a resting mouse
            lastMouse = Cursor.Position;
            int i = RowAt(e.Location);
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            if (i >= 0 && i != sel) { sel = i; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e) { int i = RowAt(e.Location); if (i >= 0 && e.Button == MouseButtons.Left) { sel = i; Run(); } }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            first = Math.Max(0, Math.Min(Math.Max(0, hits.Count - Rows), first - Math.Sign(e.Delta)));
            sel = Math.Max(first, Math.Min(first + Rows - 1, sel));
            Invalidate();
        }

        void Text0(Graphics g, string t, Font f, Rectangle r, Color c, TextFormatFlags fl) { TextRenderer.DrawText(g, t, f, r, c, Base | fl); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            g.Clear(p.Card);
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Art.Logo(g, "xob", new RectangleF(S(20), S(17), S(22), S(22)));
            using (var pen = new Pen(p.Line)) g.DrawLine(pen, 0, S(56), w, S(56));
            for (int i = 0; i < Rows && first + i < hits.Count; i++)
            {
                Command c = hits[first + i];
                Rectangle r = Row(i);
                if (first + i == sel) Art.Fill(g, r, S(4), p.Hover);
                Art.Logo(g, c.Logo, new RectangleF(r.X + S(14), r.Y + S(10), S(24), S(24)));
                int nw = TextRenderer.MeasureText(g, c.Name, normal, Size.Empty, Base).Width;
                Text0(g, c.Name, normal, new Rectangle(r.X + S(52), r.Y, nw + S(4), r.Height), p.Text, TextFormatFlags.Left);
                Text0(g, c.Sub, small, new Rectangle(r.X + S(62) + nw, r.Y, S(200), r.Height), p.Muted, TextFormatFlags.Left);
                if (c.Right == "↗") Art.Icon(g, "out", new RectangleF(r.Right - S(24), r.Y + S(17), S(10), S(10)), p.Muted);
                else Text0(g, c.Right ?? "", small, new Rectangle(r.Right - S(214), r.Y, S(200), r.Height), p.Muted, TextFormatFlags.Right);
            }
            if (hits.Count == 0) Text0(g, Tx.T("Nichts gefunden", "Nothing found"), normal, new Rectangle(S(22), S(64), w, S(44)), p.Muted, TextFormatFlags.Left);
            using (var b = new SolidBrush(p.Side)) g.FillRectangle(b, 0, h - S(40), w, S(40));
            using (var pen = new Pen(p.Line)) g.DrawLine(pen, 0, h - S(40), w, h - S(40));
            Text0(g, Tx.T("Eingabe öffnet · Esc schließt", "Enter opens · Esc closes"), small, new Rectangle(S(20), h - S(40), S(300), S(40)), p.Muted, TextFormatFlags.Left);
            Text0(g, key(), small, new Rectangle(w - S(260), h - S(40), S(240), S(40)), p.Muted, TextFormatFlags.Right);
        }
    }

    partial class Shell
    {
        PaletteForm palette;

        void MakePalette()
        {
            if (palette == null) palette = new PaletteForm(Commands, delegate { Combo c = Settings.On("palette") ? Shortcuts.Get("palette") : null; return c == null ? "" : c.Text; });
        }
        void OpenPalette() { StopRec(); MakePalette(); palette.Open(true); }
        void TogglePalette() { if (palette != null && palette.Visible) palette.Hide(); else OpenPalette(); }

        void TurnPalette(bool on)
        {
            Settings.Set("palette", on ? "1" : "0");
            keyNote = null; keyBad = false;
            if (on)
            {
                Combo now = Shortcuts.Get("palette");
                // the suggestion may be taken on this PC: then the next one, or none
                if (Settings.Get("kuerzel.palette", "") == "")
                {
                    now = null;
                    foreach (string t in Shortcuts.PaletteTries)
                    {
                        Combo c = Combo.Parse(t);
                        Settings.Set("kuerzel.palette", "-");   // so that it is really checked
                        if (Shortcuts.Problem("palette", c) == null) { now = c; break; }
                    }
                    Shortcuts.Set("palette", now);
                }
                if (now == null) { keyBad = true; keyNote = Tx.T("Wähle ein Kürzel für die Palette.", "Choose a shortcut for the palette."); }
            }
            HookPalette();
            Background();
            Invalidate();
        }

        List<Command> Commands()
        {
            var l = new List<Command>();
            string ip = "Ipmok", br = Tx.T("Browser", "Browser");
            Func<string, string> k = delegate(string id) { Combo c = Shortcuts.Get(id); return c == null ? "" : c.Text; };
            if (Settings.On("etsik"))
            {
                bool? m = Settings.All ? false : Loaleo.Sound.Muted;
                l.Add(new Command { Logo = "etsik", Name = m == true ? Tx.T("Fokus aus", "Focus off") : Tx.T("Fokus an", "Focus on"), Sub = ip, Right = k("fokus"), Words = "ton stumm mute", Do = FocusNotice });
            }
            if (Settings.On("xifez") && xifez != null)
            {
                bool awake = XifezApp.Guard.Awake;
                l.Add(new Command { Logo = "xifez", Name = awake ? Tx.T("Xifez schlafen lassen", "Let Xifez sleep") : Tx.T("Xifez wecken", "Wake Xifez"), Sub = "Xifez", Words = "tabs", Do = delegate { XifezApp.Guard.External(!awake); } });
            }
            if (Settings.On("etsik"))
            {
                l.Add(new Command { Logo = "etsik", Name = Tx.T("Aufräumen", "Clean up"), Sub = ip, Words = "c: speicher platz disk space", Do = delegate { OpenOn("etsik"); if (etsik != null) etsik.RunTask("cleanup"); } });
                l.Add(new Command { Logo = "etsik", Name = "Check", Sub = ip, Words = "pc prüfen updates", Do = delegate { OpenOn("etsik"); if (etsik != null) etsik.RunTask("check"); } });
            }
            l.Add(new Command { Logo = "trainer", Name = "Dur-Moll-Trainer", Sub = br, Right = "↗", Words = "musik gehör music", Do = delegate { Xob.Open(Xob.TrainerUrl); } });
            l.Add(new Command { Logo = "prise", Name = "Prise", Sub = br, Right = "↗", Words = "rezepte kochen recipes", Do = delegate { Xob.Open(Xob.PriseUrl); } });
            l.Add(new Command { Logo = "xob", Name = Tx.T("Startseite", "Home"), Sub = "Xob", Words = "home", Do = delegate { OpenOn("home"); } });
            if (Settings.On("etsik")) l.Add(new Command { Logo = "etsik", Name = Tx.T("Ipmok öffnen", "Open Ipmok"), Sub = "Xob", Right = k("ipmok"), Do = delegate { OpenOn("etsik"); } });
            if (Settings.On("xifez")) l.Add(new Command { Logo = "xifez", Name = Tx.T("Xifez öffnen", "Open Xifez"), Sub = "Xob", Right = k("xifez"), Do = delegate { OpenOn("xifez"); } });
            l.Add(new Command { Logo = "xob", Name = Tx.T("Einstellungen", "Settings"), Sub = "Xob", Right = k("settings"), Words = "sprache language autostart windows updates kürzel tasten shortcuts farbe", Do = delegate { OpenOn("settings"); } });
            l.Add(new Command { Logo = "xob", Name = Tx.T("Versionshinweise", "Release notes"), Sub = "Xob", Words = "neu changelog", Do = delegate { OpenOn("news"); } });
            l.Add(new Command { Logo = "xob", Name = Tx.T("Nach Updates suchen", "Check for updates"), Sub = "Xob", Do = delegate { OpenOn("news"); CheckInBackground(true); } });
            l.Add(new Command { Logo = "xob", Name = Tx.T("Hell oder dunkel", "Light or dark"), Sub = "Xob", Words = "design theme farbe weiß graphit", Do = delegate { ToggleLook(); } });
            return l;
        }
    }
}
