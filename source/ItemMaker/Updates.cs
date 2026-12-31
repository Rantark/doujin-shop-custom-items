using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace ItemMaker
{
    /// Asks GitHub once per start whether there is a newer version, and puts it in place when the player presses the button. Never by itself.
    public static class Updates
    {
        public const string Now = "1.13.0", Page = "https://github.com/Rantark/doujin-shop-custom-items/releases/latest";
        internal static string Ask = "https://api.github.com/repos/Rantark/doujin-shop-custom-items/releases/latest", From = "https://github.com/Rantark/doujin-shop-custom-items/releases/download/";

        /// The newer version, when there is one. Written by the thread that asks, read by the windows.
        public static volatile string Newer;
        /// What the update is doing, or how it ended. Null: not started.
        public static volatile string Status;
        public static volatile bool Busy, Done;
        public static bool CanInstall => Newer != null && url != null && !Busy && !Done;
        private static volatile string url, sha; private static long size;
        private static string mod;            // the mod's folder
        private static string file; private static volatile bool on = true; private static bool asked;

        /// Off means that nothing is sent at all.
        public static bool On
        {
            get => on;
            set
            {
                on = value;
                try { File.WriteAllText(file, JsonText.Write(new Dictionary<string, object> { ["check"] = value })); } catch (Exception) { }
                if (value) Start(); else Newer = null;
            }
        }

        public static void Load(string itemsDir)
        {
            string config = Path.GetFullPath(Path.Combine(itemsDir, "..", "..", "..", "config"));
            file = Path.Combine(Directory.Exists(config) ? config : Path.GetFullPath(Path.Combine(itemsDir, "..")), "CustomItems.Updates.json");
            mod = Path.GetFullPath(Path.Combine(itemsDir, "..")); Tidy();
            asked = false; Newer = null; on = true; Status = null; Done = false;
            try { if (File.Exists(file)) on = !(Json.Read(File.ReadAllText(file)) is Dictionary<string, object> d && d.TryGetValue("check", out object v) && v is bool b && !b); } catch (Exception) { }
            if (on) Start();
        }

        private static void Start()
        {
            if (asked) return;
            asked = true;
            new Thread(() =>
            {
                // Without internet, or when GitHub is busy, it just says nothing.
                try { string v = Latest(); if (on && Later(v, Now)) Newer = v; } catch (Exception) { }
            }) { IsBackground = true }.Start();
        }

        private static string Latest()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
            var r = (HttpWebRequest)WebRequest.Create(Ask);
            r.UserAgent = "CustomItemMaker"; r.Accept = "application/vnd.github+json"; r.Timeout = r.ReadWriteTimeout = 10000;
            Dictionary<string, object> d;
            using (WebResponse a = r.GetResponse()) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) d = Json.Read(s.ReadToEnd()) as Dictionary<string, object>;
            string Text(Dictionary<string, object> o, string k) => o != null && o.TryGetValue(k, out object v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : "";
            url = sha = null; bool maker = HasMaker, fits = false;
            if (d != null && d.TryGetValue("assets", out object all) && all is System.Collections.IEnumerable list)
                foreach (var one in list.OfType<Dictionary<string, object>>())
                {
                    string u = Text(one, "browser_download_url"), h = Text(one, "digest");
                    if (!u.StartsWith(From) || !u.EndsWith(".zip") || !h.StartsWith("sha256:") || !double.TryParse(Text(one, "size"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double n) || n > 500e6) continue;
                    // A release has up to three files: everything, "ModOnly" without the Windows program, and "Desktop" with nothing but that program.
                    string f = u.Substring(u.LastIndexOf('/') + 1);
                    if (f.StartsWith("Desktop", StringComparison.OrdinalIgnoreCase)) continue;
                    bool right = f.IndexOf("ModOnly", StringComparison.OrdinalIgnoreCase) >= 0 != maker;
                    if (fits || url != null && !right) continue;
                    size = (long)n; sha = h.Substring(7); url = u; fits = right;
                }
            return Text(d, "tag_name");
        }

        /// "v1.10.0" is later than "1.9.2". Anything that is not a plain version number is not.
        internal static bool Later(string found, string now)
        {
            int[] a = Parts(found), b = Parts(now);
            if (a == null || b == null) return false;
            for (int i = 0; i < 3; i++) if (a[i] != b[i]) return a[i] > b[i];
            return false;
        }
        private static int[] Parts(string v)
        {
            string[] p = (v ?? "").Trim().TrimStart('v', 'V').Split('.');
            var n = new int[3];
            if (p.Length < 2 || p.Length > 3) return null;
            for (int i = 0; i < p.Length; i++) if (p[i].Length > 5 || !p[i].All(c => c >= '0' && c <= '9') || !int.TryParse(p[i], out n[i])) return null;
            return n;
        }

        // ---- putting it in place

        public static void Install()
        {
            if (!CanInstall) return;
            Busy = true; Status = "Downloading\u2026";
            new Thread(() =>
            {
                try { Place(Download()); Done = true; Status = "Version " + Newer.TrimStart('v', 'V') + " is installed. Close the game and this program, and start them again to use it."; }
                catch (WebException) { Status = "The download did not work. Check your internet connection and try again."; }
                catch (Exception e) { Status = "The update did not work, and nothing was changed. " + e.Message; }
                finally { Busy = false; try { Directory.Delete(Path.Combine(mod, ".update"), true); } catch (Exception) { } }
            }) { IsBackground = true }.Start();
        }

        private static byte[] Download()
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "CustomItemMaker"; r.Timeout = r.ReadWriteTimeout = 30000;
            var m = new MemoryStream(); var part = new byte[81920];
            using (WebResponse a = r.GetResponse()) using (Stream s = a.GetResponseStream())
                for (int n; (n = s.Read(part, 0, part.Length)) > 0;)
                {
                    m.Write(part, 0, n);
                    if (m.Length > size) break;
                    Status = "Downloading, " + (m.Length / 1000000) + " of " + Math.Max(1, size / 1000000) + " MB";
                }
            byte[] zip = m.ToArray();
            // The same check sum GitHub shows for the file: nothing broken or swapped gets in.
            using (SHA256 h = SHA256.Create())
                if (!string.Equals(string.Concat(h.ComputeHash(zip).Select(b => b.ToString("x2"))), sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("The download arrived damaged. Try again.");
            return zip;
        }

        private const string Maker = "Custom Item Maker.exe";
        private static string Game => Path.GetFullPath(Path.Combine(mod, "..", "..", ".."));
        /// Whether this code runs in the Windows program and not in the game.
        internal static bool Program = typeof(Updates).Assembly.GetName().Name != "CustomItems";
        /// Who took the mod without the Windows program does not get it with an update either.
        private static bool HasMaker => File.Exists(Path.Combine(Game, Maker)) || Program && File.Exists(Path.Combine(Game, "DoujinShopSimulator.exe"));

        /// Where a file of the release goes; null for everything that is left alone, above all Items.
        private static string Target(string name)
        {
            const string home = "BepInEx/plugins/CustomItems/";
            if (name.EndsWith("/") || name.Contains("\\") || name.Contains(":") || name.Split('/').Any(p => p == ".." || p == "." || p.Length == 0)) return null;
            if (name == Maker) return HasMaker ? Path.Combine(Game, Maker) : null;
            if (!name.StartsWith(home)) return null;
            string rest = name.Substring(home.Length);
            return rest == "CustomItems.dll" || rest == "README.md" || rest.StartsWith("source/") || rest.StartsWith("Fonts/") ? Path.Combine(mod, rest.Replace('/', Path.DirectorySeparatorChar)) : null;
        }

        /// Everything is unpacked first. Then the files change places, and when one cannot, all of them go back.
        private static void Place(byte[] zip)
        {
            Status = "Installing\u2026";
            string fresh = Path.Combine(mod, ".update");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            Directory.CreateDirectory(fresh);
            var files = new List<KeyValuePair<string, string>>();
            using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    string to = Target(e.FullName);
                    if (to == null) continue;
                    var m = new MemoryStream(); using (Stream s = e.Open()) s.CopyTo(m);
                    if (File.Exists(to) && new FileInfo(to).Length == m.Length && File.ReadAllBytes(to).SequenceEqual(m.ToArray())) continue;
                    string at = Path.Combine(fresh, files.Count + ".new");
                    File.WriteAllBytes(at, m.ToArray()); files.Add(new KeyValuePair<string, string>(at, to));
                }
            if (!files.Any(f => f.Value.EndsWith("CustomItems.dll"))) throw new Exception("The download has no new version of the mod in it.");
            var undo = new Stack<Action>();
            try
            {
                foreach (var f in files)
                {
                    string at = f.Key, to = f.Value, old = to + ".old";
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    // A program or mod that is running can be renamed, but not overwritten.
                    if (File.Exists(to)) { File.Delete(old); File.Move(to, old); undo.Push(() => File.Move(old, to)); }
                    File.Move(at, to); undo.Push(() => File.Delete(to));
                }
            }
            catch (Exception) { while (undo.Count > 0) try { undo.Pop()(); } catch (Exception) { } throw; }
            Tidy();
        }

        /// What an update left behind because it was still in use then.
        private static void Tidy()
        {
            try
            {
                var old = new List<string>(Directory.GetFiles(mod, "*.old")) { Path.Combine(Game, Maker + ".old") };
                foreach (string d in new[] { "Fonts", "source" }) if (Directory.Exists(Path.Combine(mod, d))) old.AddRange(Directory.GetFiles(Path.Combine(mod, d), "*.old", SearchOption.AllDirectories));
                foreach (string f in old) try { if (File.Exists(f)) File.Delete(f); } catch (Exception) { }
            }
            catch (Exception) { }
        }

        public static string Text => Status ?? "Version " + (Newer ?? "").TrimStart('v', 'V') + " is out. You have " + Now + ".";
    }
}
