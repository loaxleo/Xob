// The icon in the taskbar, Start menu and on the desktop: always the one of the installed version.
// Windows remembers icons by file path. So every new drawing gets its own file name (xob-1a2b3c4d.ico),
// and all shortcuts to Xob, also the one pinned to the taskbar, are pointed to it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32;

namespace XobApp
{
    static class Symbol
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int what, uint flags, string item, IntPtr none);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, uint flags, IntPtr item, IntPtr none);

        // at every start, without holding up the window: also finds Xob if it was pinned later
        public static void RefreshInBackground()
        {
            var t = new Thread(delegate() { Refresh(); }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }

        static string Current()
        {
            byte[] ico = File.ReadAllBytes(Xob.InDir("xob.ico"));
            string id;
            using (var sha = SHA256.Create()) id = BitConverter.ToString(sha.ComputeHash(ico), 0, 4).Replace("-", "").ToLowerInvariant();
            string file = Xob.InDir("xob-" + id + ".ico");
            if (!File.Exists(file)) File.WriteAllBytes(file, ico);
            return file;
        }

        // returns how many shortcuts were changed
        public static int Refresh()
        {
            var changed = new List<string>();
            try
            {
                string icon = Current();
                var links = new List<string>
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Xob.lnk"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Xob.lnk")
                };
                string pinned = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
                if (Directory.Exists(pinned)) links.AddRange(Directory.GetFiles(pinned, "*.lnk"));

                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                bool all = true;
                foreach (string l in links)
                {
                    if (!File.Exists(l)) continue;
                    try
                    {
                        dynamic lnk = shell.CreateShortcut(l);
                        if (!string.Equals((string)lnk.TargetPath, Xob.Exe, StringComparison.OrdinalIgnoreCase)) continue;   // another program
                        if (string.Equals((string)lnk.IconLocation, icon + ",0", StringComparison.OrdinalIgnoreCase)) continue;
                        lnk.IconLocation = icon + ",0";
                        lnk.Save();
                        changed.Add(l);
                    }
                    catch (Exception ex) { all = false; Xob.Log("symbol " + Path.GetFileName(l), ex); }
                }

                // Windows Settings > Apps
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Xob", true))
                    if (k != null && (k.GetValue("DisplayIcon") as string) != icon) k.SetValue("DisplayIcon", icon);

                if (changed.Count > 0)
                {
                    // tell Windows to draw them again now
                    foreach (string l in changed) SHChangeNotify(0x2000, 0x0005, l, IntPtr.Zero);
                    SHChangeNotify(0x2000, 0x0005, Xob.Exe, IntPtr.Zero);
                    SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);
                }
                if (all)
                    foreach (string old in Directory.GetFiles(Xob.Dir, "xob-*.ico"))
                        if (!string.Equals(old, icon, StringComparison.OrdinalIgnoreCase)) try { File.Delete(old); } catch (Exception) { }
            }
            catch (Exception ex) { Xob.Log("symbol", ex); }
            return changed.Count;
        }
    }
}
