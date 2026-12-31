using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CustomItems.Shared;
using HarmonyLib;
using Hshop;
using Hshop.Game.Gacha;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Capsule toy series. The game keeps its series in a list and their pictures in a second one; both get ours added.
    /// Toys are then cut, ordered, loaded and sold by the game like its own.
    internal class GachaSeries
    {
        public const string Format = "gacha";
        private static readonly int[] Prices = { 200, 300, 400, 500 };   // the machines have price plates for these only
        private const int Side = 1024;

        public GachaSeriesDef def;
        public GachaConfig.SeriesArt art;
        public readonly List<GachaConfig.FigurePrefab> figures = new List<GachaConfig.FigurePrefab>();

        internal static readonly List<GachaSeries> all = new List<GachaSeries>();
        public static int Count => all.Count;

        public static void Patch(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(GachaCatalog), nameof(GachaCatalog.Parse)), null, new HarmonyMethod(typeof(GachaSeries), nameof(AfterParse)));
            h.Patch(AccessTools.Method(typeof(GachaConfig), nameof(GachaConfig.Load)), null, new HarmonyMethod(typeof(GachaSeries), nameof(AfterConfig)));
            h.Patch(AccessTools.Method(typeof(CutoutMesh), nameof(CutoutMesh.FromArt)), new HarmonyMethod(typeof(GachaSeries), nameof(BeforeCut)));
            h.Patch(AccessTools.Method(typeof(GachaShop), nameof(GachaShop.Load)), new HarmonyMethod(typeof(GachaSeries), nameof(BeforeLoad)));
        }

        private static void AfterParse(GachaCatalog __result)
        {
            Plugin.Prepare();
            foreach (GachaSeries s in all) if (__result.Get(s.def.id) == null) __result.series.Add(s.def);
        }

        private static void AfterConfig(GachaConfig __result)
        {
            Plugin.Prepare();
            foreach (GachaSeries s in all)
            {
                if (__result.Series(s.def.id) != null) continue;
                __result.series.Add(s.art);
                __result.figures.AddRange(s.figures);
            }
        }

        /// A machine still holding a series that was deleted could never be sold empty, so what is left in it makes room.
        private static void BeforeLoad(GachaShop __instance, GachaMachineState m)
        {
            if (m != null && m.capsules > 0 && __instance.catalog.Get(m.series) == null) m.capsules = 0;
        }

        /// The game sizes toys by their height alone. Wide pictures of ours are made lower, so they still go into a capsule.
        private static void BeforeCut(Texture tex, ref float height)
        {
            if (tex != null && wide.TryGetValue(tex, out float aspect)) height *= Widest / aspect;
        }
        private const float Widest = 1.15f;
        private static readonly Dictionary<Texture, float> wide = new Dictionary<Texture, float>();

        public static string Kind(string s)
        {
            switch ((s ?? "").Trim().ToLowerInvariant())
            {
                case "": case "keychain": case "acrylic_keychain": return "keychain";
                case "strap": case "rubber": case "rubber_strap": return "strap";
                case "acst": case "stand": case "acrylic_stand": return "acst";
                case "badge": case "can_badge": return "badge";
                case "minifig": case "figure": case "mini_figure": return "minifig";
            }
            throw new Exception("unknown \"kind\" '" + s + "'. Use keychain, strap, acst (acrylic stand), badge or minifig");
        }

        public static GachaSeries Load(string dir, Dictionary<string, object> json)
        {
            string id = json.S("id"), title = json.S("title") ?? json.S("title_en") ?? Path.GetFileName(dir), folder = Path.GetFileName(dir);
            var d = new GachaSeriesDef
            {
                id = id, en = title, ja = Titles.Know(title, json.S("title_ja") ?? title), kind = Kind(json.S("kind")), heat = Mathf.Clamp(json.I("heat"), 0, 5),
                maker = json.S("circle") ?? json.S("maker") ?? "Akiba Charm", items = new List<GachaItemDef>()
            };
            d.makerJa = json.S("maker_ja") ?? (d.maker == "Akiba Charm" ? "アキバチャーム" : d.maker);
            d.capsule = d.kind == "acst" || d.kind == "minifig" ? 65 : 50;
            int price = json.Has("price") ? json.I("price") : 300;
            d.price = Prices.OrderBy(p => Math.Abs(p - price)).First();
            if (d.price != price) Plugin.Log.LogWarning($"{folder}: the machines have no {price} yen plate, so it costs {d.price} yen");

            var s = new GachaSeries { def = d, art = new GachaConfig.SeriesArt { id = id } };
            var numbers = new HashSet<int>();
            var tints = new List<string>();
            List<object> prizes = json.Has("prizes") ? json["prizes"] as List<object> : null;
            int at = 0;
            foreach (Dictionary<string, object> p in (prizes ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                at++;
                int no = p.Has("no") ? p.I("no") : at;
                string name = p.S("name") ?? "#" + no;
                try
                {
                    if (!numbers.Add(no)) throw new Exception("another prize already has number " + no);
                    var item = new GachaItemDef { id = id + "_" + no, en = name, ja = Titles.Know(name, p.S("name_ja") ?? name), secret = p.B("secret") };
                    item.weight = p.Has("weight") ? Mathf.Max(0f, p.F("weight")) : item.secret ? .25f : 1f;
                    string picture = Files.Picture(dir, p.S("picture"), "prizes", no), model = Files.Model(dir, p.S("model"), "prizes", no);
                    if (d.kind != "minifig") model = null;
                    if (picture == null && model == null) throw new Exception("its picture is missing, prizes/" + no + ".png");
                    if (model != null)
                    {
                        var shape = new Dictionary<string, object>(p) { ["id"] = item.id };
                        item.figure = item.id;
                        s.figures.Add(new GachaConfig.FigurePrefab { dir = item.id, prefab = Models.Build(model, shape, .07, .06, 0, out _) });
                    }
                    if (picture != null)
                    {
                        // Its colour and, for wide ones, its shape are kept along with the texture.
                        byte[] note = null; string tint = null; float shape = 0f;
                        Texture2D t = Kept.Get(dir, "prize" + no, new[] { picture }, ref note, () =>
                        {
                            Texture2D pic = Art.Load(picture); tint = Tint(pic);
                            if (d.kind == "badge") pic = Round(pic); else if (model == null) pic = Cut(pic, out shape);
                            return new[] { Art.Finish(pic, item.id, 1536) };
                        }, () => BitConverter.GetBytes(shape).Concat(System.Text.Encoding.ASCII.GetBytes(tint)).ToArray())[0];
                        shape = BitConverter.ToSingle(note, 0); if (shape > 0f) wide[t] = shape;
                        tints.Add(System.Text.Encoding.ASCII.GetString(note, 4, note.Length - 4));
                        s.art.items.Add(new GachaConfig.ItemArt { id = item.id, tex = t });
                    }
                    d.items.Add(item);
                }
                catch (Exception ex) { Plugin.Log.LogError($"{folder}: prize {no} \"{name}\" was left out: {ex.Message}"); }
            }
            if (d.items.Count == 0) throw new Exception("there are no usable \"prizes\"");
            if (d.TotalWeight <= 0f) foreach (GachaItemDef i in d.items) i.weight = 1f;

            string[] colors = (json.Has("colors") ? json["colors"] as List<object> : null)?.Select(c => c as string).Where(c => c != null && Regex.IsMatch(c, "^#[0-9a-fA-F]{6}$")).ToArray();
            d.colors = colors != null && colors.Length > 0 ? colors : tints.Distinct().Take(4).DefaultIfEmpty("#D94C8A").ToArray();

            string card = Item.FindImage(dir, "header") ?? Item.FindImage(dir, "cover");
            byte[] none = null;
            if (card != null) s.art.header = Kept.Get(dir, "header", new[] { card }, ref none, () => new[] { Art.Finish(Art.OnWhite(Art.Load(card)), id + "_header", Side) })[0];
            else s.art.header = s.art.items.Select(i => i.tex).FirstOrDefault();
            return s;
        }

        public void Keep() => all.Add(this);

        private static string Tint(Texture2D t)
        {
            int mip = Mathf.Clamp(Mathf.FloorToInt(Mathf.Log(Mathf.Max(t.width, t.height) / 64f, 2f)), 0, t.mipmapCount - 1);
            Color32[] px = t.GetPixels32(mip);
            var b = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { b[i * 4] = px[i].r; b[i * 4 + 1] = px[i].g; b[i * 4 + 2] = px[i].b; b[i * 4 + 3] = px[i].a; }
            Charm.Accent(b, out byte r, out byte g, out byte z);
            return "#" + r.ToString("X2") + g.ToString("X2") + z.ToString("X2");
        }

        /// The game cuts a toy out of the picture's solid part and lets the border reach into the see-through part around it,
        /// so the picture is trimmed to what is solid and given an even margin.
        private static Texture2D Cut(Texture2D t, out float shape)
        {
            shape = 0f;
            int mip = 0;
            while (mip + 1 < t.mipmapCount && Mathf.Max(t.width, t.height) >> mip > Side) mip++;
            int w = Mathf.Max(1, t.width >> mip), h = Mathf.Max(1, t.height >> mip), x0 = w, x1 = -1, y0 = h, y1 = -1;
            Color32[] px = t.GetPixels32(mip);
            Object.Destroy(t);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a >= 128) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            if (x1 < 0) throw new Exception("all of its picture is see-through");
            int iw = x1 - x0 + 1, ih = y1 - y0 + 1, pad = Mathf.CeilToInt(Math.Max(ih, iw / Widest) * .12f) + 2;
            int nw = (iw + pad * 2 + 3) / 4 * 4, nh = (ih + pad * 2 + 3) / 4 * 4, ox = (nw - iw) / 2, oy = (nh - ih) / 2;
            var to = new Color32[nw * nh];
            for (int i = 0; i < to.Length; i++) to[i] = new Color32(255, 255, 255, 0);
            for (int y = 0; y < ih; y++)
                for (int x = 0; x < iw; x++)
                {
                    Color32 c = px[(y0 + y) * w + x0 + x];
                    Color32 on = Color32.LerpUnclamped(new Color32(255, 255, 255, 255), new Color32(c.r, c.g, c.b, 255), c.a / 255f);
                    on.a = c.a;
                    to[(oy + y) * nw + ox + x] = on;
                }
            var r = new Texture2D(nw, nh, TextureFormat.RGBA32, true);
            r.SetPixels32(to);
            r.Apply(true);
            if (iw > ih * Widest) shape = (float)iw / ih;
            return r;
        }

        /// A badge shows the middle square of the picture.
        private static Texture2D Round(Texture2D t)
        {
            t = Art.OnWhite(t);
            int mip = 0;
            while (mip + 1 < t.mipmapCount && Mathf.Min(t.width, t.height) >> mip > Side) mip++;
            int w = Mathf.Max(1, t.width >> mip), h = Mathf.Max(1, t.height >> mip), n = Mathf.Max(4, Mathf.Min(w, h) / 4 * 4), x0 = Math.Max(0, (w - n) / 2), y0 = Math.Max(0, (h - n) / 2);
            Color32[] px = t.GetPixels32(mip);
            Object.Destroy(t);
            var to = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) to[y * n + x] = px[Math.Min(h - 1, y0 + y) * w + Math.Min(w - 1, x0 + x)];
            var r = new Texture2D(n, n, TextureFormat.RGBA32, true);
            r.SetPixels32(to);
            r.Apply(true);
            return r;
        }
    }

    /// The numbered files of prizes and cards.
    internal static class Files
    {
        public static string Picture(string dir, string given, string folder, int no) => Given(dir, given) ?? Item.FindImage(Path.Combine(dir, folder), no.ToString());

        public static string Model(string dir, string given, string folder, int no) =>
            Given(dir, given) ?? ModelFile.Types.Select(e => Path.Combine(dir, folder, no + e)).FirstOrDefault(File.Exists);

        private static string Given(string dir, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string path = Path.GetFullPath(Path.Combine(dir, name));
            if (!path.StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("'" + name + "' is not inside the item's folder");
            if (!File.Exists(path)) throw new Exception("the file " + name + " is missing");
            return path;
        }
    }
}
