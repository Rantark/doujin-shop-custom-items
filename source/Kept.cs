using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Finished textures, kept on disk between starts. Making them from the pictures takes most of the time a save needs to load.
    /// They lie in BepInEx/cache/CustomItems. That folder can be deleted at any time; what is missing is made again.
    internal static class Kept
    {
        /// To be raised whenever a finished texture would come out differently than before.
        private const string Look = "1";
        private const uint Mark = 0x31544943;   // CIT1
        internal static string Folder = Path.Combine(BepInEx.Paths.CachePath, "CustomItems");
        internal static int Found, Made;

        private class Data { public byte[] raw; public bool linear; }
        private static Dictionary<Texture2D, Data> watching;   // what was finished since Get began to make something
        private static readonly HashSet<string> used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string build;

        /// The textures of one part of an item, in the order `make` returns them, and `note`, which `make` can fill with what else it found out.
        /// They are made anew when the item's item.json or one of the files changed, or the game did.
        public static Texture2D[] Get(string dir, string part, IEnumerable<string> files, ref byte[] note, Func<Texture2D[]> make, Func<byte[]> tell = null)
        {
            string file = null, key = null;
            try
            {
                dir = Path.GetFullPath(dir);
                file = Path.Combine(Folder, Hash(dir.ToLowerInvariant() + "|" + part) + ".tex");
                build = build ?? Application.version + "|" + typeof(Hshop.Game.ShopGame).Module.ModuleVersionId;
                string json = Path.Combine(dir, "item.json");
                key = Hash(Look + "|" + build + "|" + (File.Exists(json) ? File.ReadAllText(json) : "") + string.Concat(files.Where(f => f != null).Select(f => new FileInfo(f)).Select(f => "|" + f.Name + "|" + f.Length + "|" + f.LastWriteTimeUtc.Ticks)));
                used.Add(file);
                Texture2D[] had = Read(file, key, ref note);
                if (had != null) { Found++; return had; }
            }
            catch (Exception e) { Plugin.Log.LogDebug("Kept textures: " + e.Message); file = null; }

            Dictionary<Texture2D, Data> before = watching;
            watching = file != null ? new Dictionary<Texture2D, Data>() : null;
            try
            {
                Texture2D[] all = make();
                Made++;
                if (tell != null) note = tell();
                if (file != null && all.All(t => t == null || watching.ContainsKey(t))) Write(file, key, note, all, watching);
                return all;
            }
            finally { watching = before; }
        }

        /// Called with a texture that is finished, before its copy in the computer's memory is dropped.
        public static void Watch(Texture2D t) { if (watching != null) watching[t] = new Data { raw = t.GetRawTextureData(), linear = !t.isDataSRGB }; }

        private static string Hash(string s) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(Encoding.UTF8.GetBytes(s)).Take(16).Select(b => b.ToString("x2"))); }

        private static Texture2D[] Read(string file, string key, ref byte[] note)
        {
            if (!File.Exists(file)) return null;
            var made = new List<Texture2D>();
            try
            {
                using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 12, FileOptions.SequentialScan))
                {
                    var head = new BinaryReader(s, Encoding.UTF8);
                    if (head.ReadUInt32() != Mark || head.ReadInt64() != s.Length || head.ReadString() != key) return null;
                    int more = head.ReadInt32();
                    byte[] told = more < 0 ? null : head.ReadBytes(more);
                    for (int n = head.ReadInt32(); n > 0; n--)
                    {
                        if (!head.ReadBoolean()) { made.Add(null); continue; }
                        string name = head.ReadString();
                        int w = head.ReadInt32(), h = head.ReadInt32(), mips = head.ReadInt32();
                        var t = new Texture2D(w, h, (TextureFormat)head.ReadInt32(), mips, head.ReadBoolean()) { name = name, hideFlags = HideFlags.HideAndDontSave };
                        made.Add(t);
                        t.wrapMode = (TextureWrapMode)head.ReadInt32(); t.filterMode = (FilterMode)head.ReadInt32(); t.anisoLevel = head.ReadInt32();
                        int size = head.ReadInt32();
                        Span<byte> to = t.GetRawTextureData<byte>().AsSpan();
                        if (to.Length != size) throw new Exception("another size");
                        while (to.Length > 0) { int got = s.Read(to); if (got <= 0) throw new EndOfStreamException(); to = to.Slice(got); }
                        t.Apply(false, true);
                    }
                    note = told;
                    return made.ToArray();
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Kept textures: " + e.Message);
                foreach (Texture2D t in made) if (t != null) Object.Destroy(t);
                return null;
            }
        }

        private static readonly object writing = new object();
        private static void Write(string file, string key, byte[] note, Texture2D[] all, Dictionary<Texture2D, Data> data)
        {
            var head = new List<byte[]>();
            byte[] Bytes(Action<BinaryWriter> put) { var m = new MemoryStream(); using (var b = new BinaryWriter(m, Encoding.UTF8)) put(b); return m.ToArray(); }
            head.Add(Bytes(b => { b.Write(key); b.Write(note?.Length ?? -1); if (note != null) b.Write(note); b.Write(all.Length); }));
            foreach (Texture2D t in all)
                if (t == null) head.Add(Bytes(b => b.Write(false)));
                else
                {
                    Data d = data[t];
                    head.Add(Bytes(b => { b.Write(true); b.Write(t.name ?? ""); b.Write(t.width); b.Write(t.height); b.Write(t.mipmapCount); b.Write((int)t.format); b.Write(d.linear); b.Write((int)t.wrapMode); b.Write((int)t.filterMode); b.Write(t.anisoLevel); b.Write(d.raw.Length); }));
                    head.Add(d.raw);
                }
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    lock (writing)
                    {
                        Directory.CreateDirectory(Folder);
                        string part = file + ".part";
                        using (var s = new FileStream(part, FileMode.Create, FileAccess.Write))
                        {
                            s.Write(BitConverter.GetBytes(Mark), 0, 4); s.Write(BitConverter.GetBytes(12L + head.Sum(b => (long)b.Length)), 0, 8);
                            foreach (byte[] b in head) s.Write(b, 0, b.Length);
                        }
                        File.Delete(file); File.Move(part, file);
                    }
                }
                catch (Exception e) { Plugin.Log.LogDebug("Kept textures: " + e.Message); }
            });
        }

        /// Throws away what belongs to items that are no longer there.
        public static void Clean()
        {
            try
            {
                if (!Directory.Exists(Folder)) return;
                foreach (string f in Directory.GetFiles(Folder, "*.tex")) if (!used.Contains(f)) File.Delete(f);
            }
            catch (Exception e) { Plugin.Log.LogDebug("Kept textures: " + e.Message); }
        }
    }
}
