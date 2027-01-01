using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomItems.Shared;
using Hshop;
using Hshop.Game;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Acrylic keychains. The pack, card, ring and chain are those of one of the game's own keychains, taken from the
    /// game while it runs; the charm in it is cut from the item's picture.
    internal static class Keychain
    {
        private const int Size = 2048;                                      // the game's packaging sheet
        private static readonly RectInt Print = new RectInt(16, 16, 800, 1024), Band = new RectInt(817, 376, 1216, 248), Price = new RectInt(225, 1245, 385, 130);   // from its top left
        private static ProductData model;
        private static Color32[] sheet;                                     // of the game's keychain, first row at the bottom

        public static void Make(ProductData data, CatalogueItem line, string dir, string picture, GameConfig cfg)
        {
            if (model == null) model = cfg.productCatalog.products.Find(p => p != null && p.id == "goods_key_bunny" && p.prefab != null && p.skin != null)
                ?? cfg.productCatalog.products.Find(p => p != null && p.prefab != null && p.skin != null && p.packaging == GoodsPack.OppKeychain)
                ?? throw new Exception("this version of the game has no keychain to take the pack from");

            // The charm's shape comes from how solid the picture is, which is kept along with the textures.
            byte[] note = null, solid = null; int gw = 0, gh = 0; Charm charm = null;
            Texture2D[] looks = Kept.Get(dir, "keychain", new[] { picture }, ref note, () =>
            {
                Texture2D pic = Art.Load(picture);
                float k = Mathf.Min(1f, 512f / Mathf.Max(pic.width, pic.height));
                gw = Mathf.Max(1, Mathf.RoundToInt(pic.width * k)); gh = Mathf.Max(1, Mathf.RoundToInt(pic.height * k));
                charm = Charm.Make(solid = Art.Alpha(pic, gw, gh), gw, gh);
                var art = new Source(pic, charm);
                Object.Destroy(pic);
                return new[] { Sheet(art, line), Picture(art, line.id) };
            }, () => BitConverter.GetBytes(gw).Concat(BitConverter.GetBytes(gh)).Concat(solid).ToArray());
            if (charm == null) charm = Charm.Make(note.Skip(8).ToArray(), BitConverter.ToInt32(note, 0), BitConverter.ToInt32(note, 4));

            data.packaging = GoodsPack.OppKeychain;
            data.prefab = Prefab(charm, line.id);
            data.skin = looks[0];
            data.cover = looks[1];
            Plugin.Log.LogInfo($"{line.id}: keychain charm {charm.Width * 1000:F0} x {charm.Height * 1000:F0} mm"
                + (charm.Solid ? ". The picture has no see-through background, so it is a plain rectangle" : "") + (charm.Dropped ? ". Parts of the picture far away from the rest were left out" : ""));
        }

        private static GameObject Prefab(Charm charm, string id)
        {
            GameObject go = Object.Instantiate(model.prefab, Models.Shelf, false);
            go.name = "custom_" + id;
            bool any = false;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                Material[] mats = mf.GetComponent<Renderer>().sharedMaterials;
                if (mats.Length < 4) continue;   // the price sticker
                mf.sharedMesh = Swap(mf.sharedMesh, mats, charm, mf.name.EndsWith("lod1"), id);
                any = true;
            }
            if (!any) throw new Exception("the game's keychain is built differently in this version");
            return go;
        }

        /// The game's mesh without its charm, and ours in its place. In these meshes Z is up and -Y faces the viewer.
        private static Mesh Swap(Mesh from, Material[] mats, Charm charm, bool far, string id)
        {
            Vector3[] v = from.vertices, n = from.normals;
            Vector4[] t = from.tangents;
            Vector2[] uv = from.uv;
            int Slot(string name) { int i = Array.FindIndex(mats, m => m != null && m.name.StartsWith(name)); return i >= 0 ? i : throw new Exception("the game's keychain has no part called " + name); }
            int faces = Slot("PROD_Acrylic"), edge = Slot("PROD_AcrylicEdge"), cover = Slot("PROD_Cover"), metal = Slot("PROD_Staple");

            // The ring hangs in the hole, which is somewhere else in ours.
            float left = 9f, right = -9f;
            foreach (int i in from.GetTriangles(metal)) if (v[i].z < .066f) { left = Mathf.Min(left, v[i].x); right = Mathf.Max(right, v[i].x); }
            float move = -(float)charm.HoleX - (left + right) / 2f;

            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ot = new List<Vector4>(); var ouv = new List<Vector2>();
            var tris = mats.Select(m => new List<int>()).ToArray();
            for (int s = 0; s < mats.Length; s++)
            {
                if (s == faces || s == edge) continue;
                int[] tri = from.GetTriangles(s);
                var map = new Dictionary<int, int>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    if (s == cover && Mathf.Max(v[tri[i]].z, Mathf.Max(v[tri[i + 1]].z, v[tri[i + 2]].z)) < .09f) continue;   // their print
                    for (int j = 0; j < 3; j++)
                    {
                        int o = tri[i + j];
                        if (!map.TryGetValue(o, out int at))
                        {
                            map[o] = at = ov.Count;
                            ov.Add(s == metal ? v[o] + new Vector3(move, 0f, 0f) : v[o]); on.Add(n[o]); ot.Add(t.Length > 0 ? t[o] : new Vector4(1f, 0f, 0f, 1f)); ouv.Add(uv[o]);
                        }
                        tris[s].Add(at);
                    }
                }
            }
            // `print`: 1 puts the part on the print's place on the sheet, 0 on a plain white spot of it
            void Add(Charm.Part p, int s, int print = -1)
            {
                int first = ov.Count;
                for (int i = 0; i < p.Pos.Count / 3; i++)
                {
                    ov.Add(new Vector3(-(float)p.Pos[i * 3], -(float)p.Pos[i * 3 + 2], (float)p.Pos[i * 3 + 1]));
                    on.Add(new Vector3(-(float)p.Nrm[i * 3], -(float)p.Nrm[i * 3 + 2], (float)p.Nrm[i * 3 + 1]));
                    ot.Add(new Vector4(-1f, 0f, 0f, 1f));
                    ouv.Add(print < 0 ? new Vector2(.5f, .5f) : print == 0 ? new Vector2(.6f, 1f - 700f / Size) : OnSheet(p.Uv[i * 2], p.Uv[i * 2 + 1]));
                }
                for (int i = 0; i < p.Tri.Count; i += 3) { tris[s].Add(first + p.Tri[i]); tris[s].Add(first + p.Tri[i + 2]); tris[s].Add(first + p.Tri[i + 1]); }
            }
            Add(far ? charm.FarFaces : charm.Faces, faces);
            Add(far ? charm.FarEdge : charm.Edge, edge);
            Add(far ? charm.FarPrint : charm.Print, cover, 1);
            Add(far ? charm.FarBack : charm.Back, cover, 0);

            var mesh = new Mesh { name = "custom_" + id + (far ? "_lod1" : "_lod0"), hideFlags = HideFlags.HideAndDontSave, indexFormat = ov.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(ov); mesh.SetNormals(on); mesh.SetTangents(ot); mesh.SetUVs(0, ouv);
            mesh.subMeshCount = mats.Length;
            for (int s = 0; s < mats.Length; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }

        private const int Rim = 6;   // kept white around the print, for its smaller copies
        private static Vector2 OnSheet(double u, double v) => new Vector2((Print.x + Rim + (float)u * (Print.width - 2 * Rim)) / Size, 1f - (Print.y + Rim + (float)v * (Print.height - 2 * Rim)) / Size);

        /// The game's sheet with our print, our colour and title on the card, and our price on the sticker.
        private static Texture2D Sheet(Source art, CatalogueItem line)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGB24, true);
            RenderTexture rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), was = RenderTexture.active;
            try
            {
                if (sheet == null)
                {
                    Graphics.Blit(model.skin, rt);
                    Read(rt, t);
                    sheet = t.GetPixels32();
                }
                var px = (Color32[])sheet.Clone();
                void Fill(RectInt r, Func<int, int, Color32> c) { for (int y = r.yMin; y < r.yMax; y++) for (int x = r.xMin; x < r.xMax; x++) px[(Size - 1 - y) * Size + x] = c(x, y); }
                Fill(Print, (x, y) => art.At((x + .5 - Print.x - Rim) / (Print.width - 2 * Rim), (y + .5 - Print.y - Rim) / (Print.height - 2 * Rim)));
                Fill(Band, (x, y) => art.Accent);
                Color32 card = px[(Size - 1 - Price.y) * Size + 60];
                Fill(Price, (x, y) => card);
                t.SetPixels32(px);
                t.Apply(true);

                try
                {
                    Graphics.Blit(t, rt);
                    RenderTexture.active = rt;
                    Font font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Segoe UI", "Arial" }, 120);
                    Title(font, string.IsNullOrEmpty(line.titleJa) ? line.titleEn : line.titleJa);
                    Text(font, "\u00A5" + line.retail, new Rect(Price.x, Price.y, Price.width, Price.height), 130, new Color(.09f, .09f, .1f));
                    Read(rt, t);
                    Object.Destroy(font);
                }
                catch (Exception ex) { Plugin.Log.LogWarning(line.id + ": the card stays without a title: " + ex.Message); }
            }
            finally { RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); }
            return Art.Finish(t, line.id + "_skin");
        }

        private static void Read(RenderTexture rt, Texture2D t)
        {
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            t.Apply(true);
        }

        /// On one line, or on two when it is long.
        private static void Title(Font font, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var box = new Rect(Band.x + 60, Band.y + 20, Band.width - 120, Band.height - 40);
            int cut = -1;
            if (Width(font, s, 120) > box.width * 1.25f)
                for (int i = 1; i < s.Length - 1; i++) if (s[i] == ' ' && (cut < 0 || Math.Abs(i - s.Length / 2) < Math.Abs(cut - s.Length / 2))) cut = i;
            if (cut < 0) { Text(font, s, box, 120, Color.white); return; }
            Text(font, s.Substring(0, cut), new Rect(box.x, box.y, box.width, box.height / 2), 92, Color.white);
            Text(font, s.Substring(cut + 1), new Rect(box.x, box.y + box.height / 2, box.width, box.height / 2), 92, Color.white);
        }

        private static float Width(Font font, string s, int size)
        {
            font.RequestCharactersInTexture(s, size, FontStyle.Bold);
            float w = 0f;
            foreach (char c in s) if (font.GetCharacterInfo(c, out CharacterInfo i, size, FontStyle.Bold)) w += i.advance;
            return w;
        }

        private static void Text(Font font, string s, Rect box, int size, Color colour)
        {
            float w = Width(font, s, size), k = Mathf.Min(1f, box.width / Mathf.Max(1f, w));
            float x = box.center.x - w * k / 2f, y = box.center.y + size * .36f * k;   // the line the letters stand on
            font.material.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Size, Size, 0);
            GL.Begin(GL.QUADS);
            GL.Color(colour);
            foreach (char c in s)
            {
                if (!font.GetCharacterInfo(c, out CharacterInfo i, size, FontStyle.Bold)) continue;
                float l = x + i.minX * k, r = x + i.maxX * k, top = y - i.maxY * k, low = y - i.minY * k;
                GL.TexCoord(i.uvTopLeft); GL.Vertex3(l, top, 0f);
                GL.TexCoord(i.uvTopRight); GL.Vertex3(r, top, 0f);
                GL.TexCoord(i.uvBottomRight); GL.Vertex3(r, low, 0f);
                GL.TexCoord(i.uvBottomLeft); GL.Vertex3(l, low, 0f);
                x += i.advance * k;
            }
            GL.End();
            GL.PopMatrix();
        }

        /// What the order site and menus show: the charm on a card in a pale shade of its colour.
        private static Texture2D Picture(Source art, string id)
        {
            const int w = 640, h = 960;
            Charm c = art.Charm;
            double left = Math.Min(-c.Width / 2, c.HoleX - .0085), right = Math.Max(c.Width / 2, c.HoleX + .0085), low = c.Low, top = .0852;
            double scale = Math.Max((right - left) / (w * .84), (top - low) / (h * .88));   // metres a pixel
            double ox = (left + right) / 2 - w / 2 * scale, oy = (low + top) / 2 - h / 2 * scale;
            Color32 a = art.Accent, white = new Color32(255, 255, 255, 255), pale = Color32.Lerp(a, white, .74f), metal = new Color32(150, 152, 160, 255);
            var px = new Color32[w * h];
            float Step(double v) => Mathf.Clamp01((float)(v / (scale * 1000)) + .5f);   // millimetres to an even edge
            for (int py = 0; py < h; py++)
                for (int x = 0; x < w; x++)
                {
                    double mx = ox + (x + .5) * scale, my = oy + (py + .5) * scale;
                    Color32 col = pale;
                    col = Color32.Lerp(col, a, .28f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-2.2f, 1.2f, (float)c.InSlab(mx - .0006, my + .0012))));
                    double hx = (mx - c.HoleX) * 1000, hy = (my - Charm.HoleY) * 1000, slab = Math.Min(c.InSlab(mx, my) + .35, Math.Sqrt(hx * hx + hy * hy) - 1.8);
                    col = Color32.Lerp(col, white, .92f * Step(slab));
                    col = Color32.Lerp(col, Color32.Lerp(pale, white, .55f), Step(slab - .4));
                    float print = Step(c.InPrint(mx, my));
                    if (print > 0f) { c.OnPrint(mx, my, out double u, out double v); col = Color32.Lerp(col, art.At(u, v), print); }
                    // the ring, seen from its side, and the ball chain
                    double ring = .45 - Math.Abs(Math.Sqrt(hx * hx * 6.5 + (hy - 3.9) * (hy - 3.9)) - 4.2) * (Math.Abs(hx) > 1 ? .42 : 1);
                    if (hy > 0 || hx > 0) col = Color32.Lerp(col, metal, Step(ring));
                    if (hy > 6)
                    {
                        double turn = Math.Atan2((hy - 16.7) / 8.9, hx / 7.4), ball = Math.Round(turn / (Math.PI / 13)) * (Math.PI / 13), bx = hx - Math.Cos(ball) * 7.4, by = hy - 16.7 - Math.Sin(ball) * 8.9;
                        double r = .8 - Math.Sqrt(bx * bx + by * by);
                        col = Color32.Lerp(col, Color32.Lerp(metal, white, Mathf.Clamp01((float)(by - bx) * .7f + .25f)), Step(r));
                    }
                    col.a = 255;
                    px[py * w + x] = col;
                }
            var t = new Texture2D(w, h, TextureFormat.RGB24, true);
            t.SetPixels32(px);
            t.Apply(true);
            return Art.Finish(t, id);
        }

        /// The picture as it is printed: on white, over the part of it the charm shows.
        private class Source
        {
            public readonly Charm Charm;
            public readonly Color32 Accent;
            private readonly Color32[] px;
            private readonly int w, h;

            public Source(Texture2D t, Charm c)
            {
                Charm = c;
                int mip = 0;
                while (mip + 1 < t.mipmapCount && (t.height >> mip) * (c.Bottom - c.Top) > 1500) mip++;
                px = t.GetPixels32(mip);
                w = Mathf.Max(1, t.width >> mip); h = Mathf.Max(1, t.height >> mip);
                int small = mip;
                while (small + 1 < t.mipmapCount && Mathf.Max(t.width, t.height) >> small > 64) small++;
                Color32[] few = t.GetPixels32(small);
                var rgba = new byte[few.Length * 4];
                for (int i = 0; i < few.Length; i++) { rgba[i * 4] = few[i].r; rgba[i * 4 + 1] = few[i].g; rgba[i * 4 + 2] = few[i].b; rgba[i * 4 + 3] = few[i].a; }
                Charm.Accent(rgba, out byte r, out byte g, out byte b);
                Accent = new Color32(r, g, b, 255);
            }

            /// u, v: 0..1 across the print, V down.
            public Color32 At(double u, double v)
            {
                double x = (Charm.Left + u * (Charm.Right - Charm.Left)) * w - .5, y = (1 - (Charm.Top + v * (Charm.Bottom - Charm.Top))) * h - .5;
                int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
                float tx = (float)(x - x0), ty = (float)(y - y0);
                Color32 On(int i, int j)
                {
                    if (i < 0 || j < 0 || i >= w || j >= h) return new Color32(255, 255, 255, 255);
                    Color32 c = px[j * w + i];
                    return new Color32((byte)(255 + (c.r - 255) * c.a / 255), (byte)(255 + (c.g - 255) * c.a / 255), (byte)(255 + (c.b - 255) * c.a / 255), 255);
                }
                return Color32.LerpUnclamped(Color32.LerpUnclamped(On(x0, y0), On(x0 + 1, y0), tx), Color32.LerpUnclamped(On(x0, y0 + 1), On(x0 + 1, y0 + 1), tx), ty);
            }
        }
    }
}
