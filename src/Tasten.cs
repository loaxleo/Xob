// Keyboard shortcuts: chosen by the user, checked against Windows, other programs and Xob itself.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XobApp
{
    // one shortcut, saved as "Ctrl+Alt+M"
    class Combo
    {
        public bool Ctrl, Alt, Shift, Win;
        public Keys Key;

        public static Combo Parse(string s)
        {
            if (string.IsNullOrEmpty(s) || s == "-") return null;
            var c = new Combo();
            foreach (string part in s.Split('+'))
            {
                string p = part.Trim();
                if (p == "Ctrl") c.Ctrl = true;
                else if (p == "Alt") c.Alt = true;
                else if (p == "Shift") c.Shift = true;
                else if (p == "Win") c.Win = true;
                else if (p.Length == 1 && p[0] >= '0' && p[0] <= '9') c.Key = Keys.D0 + (p[0] - '0');
                else { Keys k; if (Enum.TryParse(p, out k)) c.Key = k; }
            }
            return c.Key == Keys.None ? null : c;
        }

        static bool Digit(Keys k) { return k >= Keys.D0 && k <= Keys.D9; }
        public override string ToString() { return Mods("Ctrl", "Shift") + (Digit(Key) ? ((int)(Key - Keys.D0)).ToString() : Key.ToString()); }
        string Mods(string ctrl, string shift) { return (Win ? "Win+" : "") + (Ctrl ? ctrl + "+" : "") + (Alt ? "Alt+" : "") + (Shift ? shift + "+" : ""); }
        public string Text { get { return string.Join("+", Parts()); } }

        // what stands on the keys: "Strg", "Alt", "M"
        public string[] Parts()
        {
            var l = new List<string>();
            if (Win) l.Add("Win");
            if (Ctrl) l.Add(Tx.T("Strg", "Ctrl"));
            if (Alt) l.Add("Alt");
            if (Shift) l.Add(Tx.T("Umschalt", "Shift"));
            if (Key != Keys.None) l.Add(KeyName(Key));
            return l.ToArray();
        }

        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        static string KeyName(Keys k)
        {
            if (Digit(k)) return ((int)(k - Keys.D0)).ToString();
            if (k >= Keys.NumPad0 && k <= Keys.NumPad9) return "Num " + (int)(k - Keys.NumPad0);
            switch (k)
            {
                case Keys.Space: return Tx.T("Leertaste", "Space");
                case Keys.Return: return Tx.T("Eingabe", "Enter");
                case Keys.Escape: return "Esc";
                case Keys.Tab: return "Tab";
                case Keys.Delete: return Tx.T("Entf", "Del");
                case Keys.Insert: return Tx.T("Einfg", "Ins");
                case Keys.Back: return Tx.T("Rücktaste", "Backspace");
                case Keys.Home: return Tx.T("Pos1", "Home");
                case Keys.End: return Tx.T("Ende", "End");
                case Keys.PageUp: return Tx.T("Bild auf", "Page up");
                case Keys.PageDown: return Tx.T("Bild ab", "Page down");
                case Keys.Left: return "←";
                case Keys.Right: return "→";
                case Keys.Up: return "↑";
                case Keys.Down: return "↓";
                case Keys.PrintScreen: return Tx.T("Druck", "PrtScn");
            }
            if (k >= Keys.Oem1 && k <= Keys.OemBackslash)
                try { uint c = MapVirtualKey((uint)k, 2) & 0x7FFF; if (c > 32) return char.ToUpper((char)c).ToString(); } catch (Exception) { }   // ',' '.' 'Ü' as on this keyboard
            return k.ToString();
        }

        public bool Same(Combo o) { return o != null && o.ToString() == ToString(); }
        public int Count { get { return (Ctrl ? 1 : 0) + (Alt ? 1 : 0) + (Shift ? 1 : 0) + (Win ? 1 : 0); } }
        public Keys Data { get { return Key | (Ctrl ? Keys.Control : 0) | (Alt ? Keys.Alt : 0) | (Shift ? Keys.Shift : 0); } }
        public uint Flags { get { return (Alt ? 1u : 0) | (Ctrl ? 2u : 0) | (Shift ? 4u : 0) | (Win ? 8u : 0); } }
        public bool FKey { get { return Key >= Keys.F1 && Key <= Keys.F24; } }
    }

    // which shortcuts Xob has, where they are saved, and whether a new one is still free
    static class Shortcuts
    {
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] static extern short VkKeyScan(char c);

        public static readonly string[] Ids = { "fokus", "ipmok", "xifez", "palette", "settings" };
        public static string Name(string id)
        {
            return id == "fokus" ? Tx.T("Fokus", "Focus") : id == "ipmok" ? "Ipmok" : id == "xifez" ? "Xifez" : id == "palette" ? Tx.T("Palette", "Palette") : Tx.T("Einstellungen", "Settings");
        }
        // works everywhere in Windows; the others only while the Xob window is in front
        public static bool Global(string id) { return id == "fokus" || id == "palette"; }
        static string Default(string id) { return id == "ipmok" ? "Ctrl+1" : id == "xifez" ? "Ctrl+2" : id == "settings" ? "Ctrl+Oemcomma" : id == "palette" ? "Win+Alt+X" : "Ctrl+Alt+M"; }
        public static readonly string[] PaletteTries = { "Win+Alt+X", "Ctrl+Alt+Space", "Ctrl+Alt+Shift+X" };

        public static Combo Get(string id)
        {
            if (Settings.All) return Combo.Parse(Default(id));   // pictures
            if (id == "fokus") return Loaleo.Hotkey.Installed ? Combo.Parse(Loaleo.Hotkey.Keys) : null;
            return Combo.Parse(Settings.Get("kuerzel." + id, Default(id)));
        }

        public static void Set(string id, Combo c)
        {
            if (id == "fokus")
            {
                // a Start menu shortcut: works even while Xob is closed
                Loaleo.Settings.Set("hotkey", c == null ? "-" : c.ToString());
                Loaleo.Hotkey.Set(c != null);
            }
            else Settings.Set("kuerzel." + id, c == null ? "-" : c.ToString());
        }

        // null = free, otherwise the message for the user
        public static string Problem(string id, Combo c)
        {
            string t = c.Text;
            if (c.Same(Get(id))) return null;   // unchanged
            foreach (string o in Ids)
                if (o != id && Active(o) && c.Same(Get(o))) return Taken(t, "Xob: " + Name(o));
            string known = Known(c);
            if (known != null) return Taken(t, known);
            if (c.Win && c.Count == 1) return Taken(t, "Windows");
            if (c.Count == 0 || (c.Count == 1 && c.Shift))
                if (!c.FKey || Global(id)) return Tx.T("Nimm Strg oder Alt dazu.", "Add Ctrl or Alt.");
            if (Global(id) && c.Count < 2)
                return Tx.T(t + " brauchen andere Programme. Nimm zwei von Strg, Alt und Umschalt.", "Other programs need " + t + ". Use two of Ctrl, Alt and Shift.");
            if (c.Win && id != "palette") return Tx.T("Die Windows-Taste geht nur bei der Palette.", "The Windows key only works for the palette.");
            if (id == "fokus" && !(c.FKey || (c.Key >= Keys.A && c.Key <= Keys.Z) || (c.Key >= Keys.D0 && c.Key <= Keys.D9)))
                return Tx.T("Beim Fokus gehen nur Buchstaben, Ziffern und F-Tasten.", "Focus only takes letters, digits and F keys.");
            string sign = AltGr(c);
            if (sign != null) return Taken(t, Tx.T("Zeichen ", "types ") + sign);
            // ask Windows: fails if Windows or any running program has registered it
            if (!RegisterHotKey(IntPtr.Zero, 0x5842, c.Flags | 0x4000, (uint)c.Key)) return Taken(t, Tx.T("Windows oder ein anderes Programm", "Windows or another program"));
            UnregisterHotKey(IntPtr.Zero, 0x5842);
            return null;
        }
        static string Taken(string t, string by) { return Tx.T(t + " gibt es schon (" + by + "). Wähle ein anderes.", t + " is already used (" + by + "). Choose another."); }

        public static bool Active(string id)
        {
            if (id == "fokus" || id == "ipmok") return Settings.On("etsik");
            if (id == "xifez") return Settings.On("xifez");
            if (id == "palette") return Settings.On("palette");
            return true;
        }

        // Ctrl+Alt is AltGr: on a German keyboard Ctrl+Alt+Q types @, Ctrl+Alt+E €
        static string AltGr(Combo c)
        {
            if (!c.Ctrl || !c.Alt || c.Win || c.Shift) return null;
            foreach (char ch in "@€{[]}\\~|")
            {
                short s = VkKeyScan(ch);
                if (s != -1 && (s & 0xFF) == (int)c.Key && ((s >> 8) & 7) == 6) return ch.ToString();
            }
            return null;
        }

        // shortcuts Windows and nearly every program use without registering them
        static readonly Dictionary<string, string[]> known = new Dictionary<string, string[]>
        {
            { "Ctrl+C", new[] { "Kopieren", "Copy" } }, { "Ctrl+V", new[] { "Einfügen", "Paste" } }, { "Ctrl+X", new[] { "Ausschneiden", "Cut" } },
            { "Ctrl+Z", new[] { "Rückgängig", "Undo" } }, { "Ctrl+Y", new[] { "Wiederholen", "Redo" } }, { "Ctrl+A", new[] { "Alles markieren", "Select all" } },
            { "Ctrl+S", new[] { "Speichern", "Save" } }, { "Ctrl+P", new[] { "Drucken", "Print" } }, { "Ctrl+F", new[] { "Suchen", "Find" } },
            { "Ctrl+N", new[] { "Neu", "New" } }, { "Ctrl+O", new[] { "Öffnen", "Open" } }, { "Ctrl+W", new[] { "Schließen", "Close" } }, { "Ctrl+T", new[] { "Neuer Tab", "New tab" } },
            { "Ctrl+F4", new[] { "Schließen", "Close" } }, { "Ctrl+Tab", new[] { "Nächster Tab", "Next tab" } }, { "Ctrl+Shift+Tab", new[] { "Voriger Tab", "Previous tab" } },
            { "Ctrl+Escape", new[] { "Startmenü", "Start menu" } }, { "Ctrl+Shift+Escape", new[] { "Task-Manager", "Task Manager" } },
            { "Ctrl+Alt+Delete", new[] { "Windows", "Windows" } }, { "Ctrl+Alt+Tab", new[] { "Fenster wechseln", "Switch windows" } },
            { "Alt+Tab", new[] { "Fenster wechseln", "Switch windows" } }, { "Alt+Shift+Tab", new[] { "Fenster wechseln", "Switch windows" } }, { "Alt+Escape", new[] { "Fenster wechseln", "Switch windows" } },
            { "Alt+F4", new[] { "Schließen", "Close" } }, { "Alt+Space", new[] { "Fenstermenü", "Window menu" } },
            { "F1", new[] { "Hilfe", "Help" } }, { "F5", new[] { "Aktualisieren", "Refresh" } }, { "F11", new[] { "Vollbild", "Full screen" } }, { "F12", new[] { "Windows", "Windows" } },
            { "Win+Shift+S", new[] { "Bildschirmausschnitt", "Snipping" } }, { "Win+Shift+R", new[] { "Bildschirmaufnahme", "Screen recording" } }, { "Win+Shift+M", new[] { "Fenster zurückholen", "Restore windows" } },
            { "Win+Ctrl+D", new[] { "Neuer Desktop", "New desktop" } }, { "Win+Ctrl+F4", new[] { "Desktop schließen", "Close desktop" } }, { "Win+Ctrl+C", new[] { "Farbfilter", "Colour filter" } },
            { "Win+Ctrl+Return", new[] { "Sprachausgabe", "Narrator" } }, { "Win+Ctrl+O", new[] { "Bildschirmtastatur", "On-screen keyboard" } }, { "Win+Ctrl+Q", new[] { "Remotehilfe", "Quick Assist" } }, { "Win+Ctrl+V", new[] { "Tonausgabe", "Sound output" } },
            { "Win+Alt+D", new[] { "Kalender", "Calendar" } }, { "Win+Alt+K", new[] { "Mikrofon", "Microphone" } }, { "Win+Alt+B", new[] { "HDR", "HDR" } },
            { "Win+Alt+R", new[] { "Spielaufnahme", "Game recording" } }, { "Win+Alt+G", new[] { "Spielaufnahme", "Game recording" } }, { "Win+Alt+M", new[] { "Spielaufnahme", "Game recording" } }, { "Win+Alt+T", new[] { "Spielaufnahme", "Game recording" } },
            { "Win+Ctrl+Shift+B", new[] { "Grafik neu starten", "Restart graphics" } },
        };
        static string Known(Combo c)
        {
            string[] n;
            if (known.TryGetValue(c.ToString(), out n)) return Tx.T(n[0], n[1]);
            if (c.Key == Keys.PrintScreen) return Tx.T("Bildschirmfoto", "Screenshot");
            bool arrow = c.Key >= Keys.Left && c.Key <= Keys.Down, digit = c.Key >= Keys.D0 && c.Key <= Keys.D9;
            if (c.Win && (arrow || digit)) return Tx.T("Fenster und Taskleiste", "Windows and taskbar");
            return null;
        }
    }

    // while a field waits for a shortcut: sees every key before Windows does, so that shortcuts
    // that already exist can be recognised instead of being carried out
    static class Recorder
    {
        delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);

        static readonly Proc proc = Hook;   // kept: Windows calls it
        static IntPtr hook;
        static readonly HashSet<int> held = new HashSet<int>();
        static bool ending;
        static Control owner;
        static Action<Combo> changed;       // Key == None: only Ctrl, Alt ... so far
        static readonly Timer guard = new Timer { Interval = 1500 };
        static Recorder() { guard.Tick += delegate { Unhook(); }; }

        public static void Start(Control ui, Action<Combo> onKey)
        {
            Unhook();
            owner = ui; changed = onKey;
            hook = SetWindowsHookEx(13, proc, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) Xob.Log("tasten", new Exception("hook " + Marshal.GetLastWin32Error()));
        }

        // keeps swallowing until the keys are released, so that the new shortcut does not act right away
        public static void Stop()
        {
            if (hook == IntPtr.Zero) return;
            if (held.Count == 0) { Unhook(); return; }
            ending = true;
            guard.Stop(); guard.Start();
        }

        public static void Unhook()
        {
            guard.Stop();
            if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero; ending = false; held.Clear();
        }

        static bool Down(params int[] vks) { foreach (int v in vks) if (held.Contains(v)) return true; return false; }

        static IntPtr Hook(int code, IntPtr w, IntPtr l)
        {
            if (code < 0) return CallNextHookEx(hook, code, w, l);
            int vk = Marshal.ReadInt32(l), m = (int)w;
            bool down = m == 0x100 || m == 0x104;
            if (!down)
            {
                bool ours = held.Remove(vk);
                if (ours && !ending) Tell(new Combo(), true);
                if (ending && held.Count == 0) { try { owner.BeginInvoke((Action)Unhook); } catch (Exception) { Unhook(); } }
                return ours ? (IntPtr)1 : CallNextHookEx(hook, code, w, l);
            }
            bool again = !held.Add(vk);
            if (!ending && !again) Tell(new Combo { Key = vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C || vk >= 0x10 && vk <= 0x12 ? Keys.None : (Keys)vk }, false);
            return (IntPtr)1;
        }

        static void Tell(Combo c, bool up)
        {
            c.Shift = Down(0xA0, 0xA1, 0x10); c.Ctrl = Down(0xA2, 0xA3, 0x11); c.Alt = Down(0xA4, 0xA5, 0x12); c.Win = Down(0x5B, 0x5C);
            Action<Combo> a = changed;
            try { owner.BeginInvoke((Action)delegate { if (!ending && hook != IntPtr.Zero) a(c); }); } catch (Exception) { }
        }
    }

    partial class Shell
    {
        const int HotPalette = 0x586F;
        string rec;            // the field that waits for a shortcut
        Combo recNow;          // held so far
        string keyNote;        // message under the list
        bool keyBad;
        string hotSet = "";    // what is registered for the palette

        // the palette's shortcut works everywhere while Xob runs
        void HookPalette()
        {
            if (!IsHandleCreated || Settings.All) return;
            Combo c = Settings.On("palette") ? Shortcuts.Get("palette") : null;
            string want = c == null ? "" : c.ToString();
            if (want == hotSet) return;
            if (hotSet != "") Shortcuts.UnregisterHotKey(Handle, HotPalette);
            hotSet = "";
            if (c == null) return;
            if (Shortcuts.RegisterHotKey(Handle, HotPalette, c.Flags | 0x4000, (uint)c.Key)) hotSet = want;
            else
            {
                keyBad = true;
                keyNote = Tx.T(c.Text + " benutzt gerade ein anderes Programm. Wähle für die Palette ein anderes.", c.Text + " is used by another program. Choose another one for the palette.");
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && (int)m.WParam == HotPalette) { TogglePalette(); return; }
            if (m.Msg == 0x02E0)   // another scaling: moved to another screen, or changed in Windows
            {
                Point? at = null;
                if (m.LParam != IntPtr.Zero) at = new Point(Marshal.ReadInt32(m.LParam), Marshal.ReadInt32(m.LParam, 4));
                try { Rescale((int)((long)m.WParam & 0xFFFF), at); } catch (Exception ex) { Xob.Log("skalierung", ex); }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        void StartRec(string id)
        {
            rec = id; recNow = null; keyBad = false;
            keyNote = Tx.T("Kürzel drücken. Entf löscht es, Esc bricht ab.", "Press a shortcut. Del removes it, Esc cancels.");
            Recorder.Start(this, Recorded);
            Invalidate();
        }

        void StopRec()
        {
            if (rec == null) return;
            rec = null; recNow = null;
            Recorder.Stop();
            Invalidate();
        }

        void Recorded(Combo c)
        {
            if (rec == null) return;
            string id = rec;
            if (c.Key == Keys.None) { recNow = c.Count > 0 ? c : null; Invalidate(); return; }
            if (c.Count == 0 && c.Key == Keys.Escape) { keyNote = null; StopRec(); return; }
            bool clear = c.Count == 0 && (c.Key == Keys.Delete || c.Key == Keys.Back);
            string bad = clear ? null : Shortcuts.Problem(id, c);
            recNow = null;
            if (bad != null) { keyNote = bad; keyBad = true; Invalidate(); return; }   // the field is empty again and waits for another one
            try
            {
                Shortcuts.Set(id, clear ? null : c);
                keyBad = false;
                keyNote = clear ? null : Shortcuts.Name(id) + ": " + c.Text;
                if (id == "palette") HookPalette();
                if (id == "fokus" && etsik != null) etsik.ThemeChanged();   // shown under the button
            }
            catch (Exception ex) { Xob.Log("kuerzel", ex); keyBad = true; keyNote = Tx.T("Hat nicht geklappt.", "Didn't work."); }
            StopRec();
        }

        // the list of shortcuts: a click on a row changes it
        void KeysCard(Graphics g, Pal p, Rectangle r)
        {
            Art.Card(g, r, S(8), p.Card, p.Edge);
            int rh = S(44), y = r.Y + S(2), n = 0, pad = S(16);
            foreach (string s in Shortcuts.Ids)
            {
                string id = s;
                bool active = Shortcuts.Active(id);
                if (!active && id != "palette") continue;
                var row = new Rectangle(r.X + S(4), y, r.Width - S(8), rh);
                bool hv = Add("k-" + id, row, delegate
                {
                    if (id == "palette" && !Settings.On("palette")) TurnPalette(true);
                    else if (rec == id) { keyNote = null; StopRec(); }
                    else StartRec(id);
                });
                if (n++ > 0) using (var pen = new Pen(p.Line)) g.DrawLine(pen, r.X + 1, y, r.Right - 2, y);
                if (hv && rec != id) Art.Fill(g, Rectangle.Inflate(row, 0, -S(3)), S(4), p.Hover);
                int right = r.Right - pad;
                if (rec == id)
                {
                    var f = new Rectangle(right - S(136), y + S(8), S(136), rh - S(16));
                    Art.Card(g, f, S(4), p.Bg, p.Edge);
                    using (var b = new SolidBrush(p.Accent)) g.FillRectangle(b, f.X + S(3), f.Bottom - S(2), f.Width - S(6), S(2));
                    string t = recNow == null ? "" : recNow.Text + "+";
                    Draw(g, t, small, new Rectangle(f.X + S(10), f.Y, f.Width - S(20), f.Height), p.Text, Lft);
                    if (t == "") using (var pen = new Pen(p.Text)) g.DrawLine(pen, f.X + S(10), f.Y + S(7), f.X + S(10), f.Bottom - S(7));
                    right = f.X;
                }
                else
                {
                    Combo c = active ? Shortcuts.Get(id) : null;
                    if (c == null) { string none = active ? Tx.T("keines", "none") : Tx.T("aus", "off"); Draw(g, none, small, new Rectangle(right - S(80), y, S(80), rh), p.Muted, Rgt); right -= S(60); }
                    else
                    {
                        string[] parts = c.Parts();
                        for (int i = parts.Length - 1; i >= 0; i--)
                        {
                            int kw = Math.Max(S(20), Width0(g, parts[i], tiny) + S(12));
                            var k = new Rectangle(right - kw, y + (rh - S(20)) / 2, kw, S(20));
                            Art.Card(g, k, S(4), p.Card, p.Key0);
                            Draw(g, parts[i], tiny, k, p.Text, Mid);
                            right -= kw + S(4);
                        }
                    }
                }
                Draw(g, Shortcuts.Name(id), normal, new Rectangle(r.X + pad, y, right - r.X - pad - S(8), rh), rec == id ? p.Text : p.Soft, Lft);
                y += rh;
            }
            using (var pen = new Pen(p.Line)) g.DrawLine(pen, r.X + 1, y, r.Right - 2, y);
            string note = keyNote ?? Tx.T("Zum Ändern anklicken.", "Click to change.");
            TextRenderer.DrawText(g, note, small, new Rectangle(r.X + pad, y + S(8), r.Width - 2 * pad, r.Bottom - y - S(10)), keyBad && keyNote != null ? p.Accent : p.Muted, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }
}
