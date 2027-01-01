using System;
using System.Collections.Generic;
using System.Linq;
using CustomItems.Shared;
using Hshop;
using Hshop.Game;
using Hshop.Game.Gacha;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Acrylic stands, built like the keychains (Keychain.cs): the pack, header card, base and bag are one of the
    /// game's own acrylic stand goods (goods_stand_*); its charm is cut out of the item's picture in its place and
    /// the item's own packaging sheet is painted over the game's (picture, name band, price).
    internal static class Stand
    {
        public const string Id = "acrylic_stand";
        private const int Size = 2048;                                            // the game's packaging sheet
        // Rectangles of the game's acrylic stand sheet (goods_stand_*_pack), from its top left.
        private static readonly RectInt Print = new RectInt(16, 16, 1011, 1173);  // the picture behind the charm
        private static readonly RectInt Band = new RectInt(1028, 264, 1004, 164); // the name band on the header card
        private static readonly RectInt Price = new RectInt(70, 1322, 420, 102);  // the price on the label card
        private static readonly RectInt Seal = new RectInt(1085, 1189, 344, 232);  // the name sticker on the bag front
        private static readonly Vector2Int CardAt = new Vector2Int(500, 1310);    // plain colour of the label card
        private const float PxPerMetre = 12441f;    // the game's picture scale on the sheet: 1011 px = 81.3 mm
        private const float CharmHeight = .0864f;   // the printed charm, in metres (1075 px on the sheet)
        private const float Foot = .0396f;          // where the charm starts above the bottom of the pack
        private const float Border = .0015f;        // clear acrylic around the picture
        private const float Thick = .005f;          // the game's own stand plate is 5 mm thick
        private const float Chamfer = .0005f;
        private const float PrintZ = .0011f;        // print inside the back face, seen through the acrylic
        private const float BackZ = .0014f;         // the white layer behind the print, seen from behind
        private const float BaseZ = .0375f;         // below this the game's stand is its base, not its charm

        private static ProductData model;
        private static Color32[] template;          // the game's own stand sheet, in pixels

        public static void Make(ProductData data, CatalogueItem line, string dir, string picture, GameConfig cfg)
        {
            if (model == null)
            {
                model = cfg.productCatalog.products.Find(p => p != null && p.id != null && p.id.StartsWith("goods_stand_") && p.prefab != null && p.skin != null)
                    ?? throw new Exception("this version of the game has no acrylic stand to take the pack from");
            }

            // The outline and the picture's place on the sheet are kept along with the textures, so the picture is not needed again.
            byte[] note = null;
            Texture2D[] looks = Kept.Get(dir, "stand", new[] { picture }, ref note, () =>
            {
                Texture2D pic = Art.Load(picture);
                try
                {
                    var art = new StandArt(pic);
                    CutoutMesh.Shape cut = CutoutMesh.FromArt(pic, CharmHeight, Border)
                        ?? throw new Exception("the picture has no outline: give it a transparent background");
                    note = Note(cut, art.At4);
                    return new[] { Sheet(art, line), Cover(art, line) };
                }
                finally { Object.Destroy(pic); }
            }, () => note);
            CutoutMesh.Shape shape = Shape(note, out Vector4 place);
            Mesh plate = CutoutMesh.Plate(shape, Thick, Chamfer, "custom_" + line.id + "_stand");
            Mesh cap = CutoutMesh.Cap(plate, PrintZ, "custom_" + line.id + "_print");

            GameObject go = Object.Instantiate(model.prefab, Models.Shelf, false);
            go.name = "custom_" + line.id;
            bool any = false;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                Material[] mats = mf.GetComponent<Renderer>().sharedMaterials;
                if (mats.Length < 4) continue;   // the price / label sticker
                mf.sharedMesh = Swap(mf.sharedMesh, mats, plate, cap, place, line.id);
                any = true;
            }
            if (!any) throw new Exception("the game's acrylic stand is built differently in this version");

            data.prefab = go;
            data.packaging = GoodsPack.OppStand;
            data.skin = looks[0];
            data.cover = looks[1];
            Plugin.Log.LogInfo($"{line.id}: acrylic stand charm {shape.w * 1000:F0} x {shape.h * 1000:F0} mm, {shape.outline.Count} outline points");
        }

        private static byte[] Note(CutoutMesh.Shape s, Vector4 place)
        {
            var all = new List<float> { place.x, place.y, place.z, place.w, s.w, s.h, s.vOffset };
            foreach (Vector2 p in s.outline) { all.Add(p.x); all.Add(p.y); }
            return all.SelectMany(BitConverter.GetBytes).ToArray();
        }
        private static CutoutMesh.Shape Shape(byte[] note, out Vector4 place)
        {
            float At(int i) => BitConverter.ToSingle(note, i * 4);
            place = new Vector4(At(0), At(1), At(2), At(3));
            var s = new CutoutMesh.Shape { w = At(4), h = At(5), vOffset = At(6) };
            for (int i = 7; i * 4 < note.Length; i += 2) s.outline.Add(new Vector2(At(i), At(i + 1)));
            return s;
        }

        /// Whether a UV of the game's mesh looks at the print rectangle.
        private static bool InPrint(Vector2 uv)
        {
            float x = uv.x * Size, y = (1f - uv.y) * Size;
            return x >= Print.x - 1 && x <= Print.x + Print.width + 1 && y >= Print.y - 1 && y <= Print.y + Print.height + 1;
        }

        /// The game's mesh with its charm replaced: its base, bag and header stay, the picture comes from ours.
        /// The prefab's coordinates: X right, Z up, the front faces -Y.
        private static Mesh Swap(Mesh from, Material[] mats, Mesh plate, Mesh cap, Vector4 place, string id)
        {
            Vector3[] v = from.vertices, n = from.normals;
            Vector4[] t = from.tangents;
            Vector2[] uv = from.uv;
            int Slot(string name) { int i = Array.FindIndex(mats, m => m != null && m.name.StartsWith(name)); return i >= 0 ? i : throw new Exception("the game's acrylic stand has no part called " + name); }
            int faces = Slot("PROD_Acrylic"), edge = Slot("PROD_AcrylicEdge"), cover = Slot("PROD_Cover");

            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ot = new List<Vector4>(); var ouv = new List<Vector2>();
            var tris = mats.Select(m => new List<int>()).ToArray();
            Vector2 white = Vector2.zero; bool backed = false;   // where the sheet is white, for the layer behind the print
            for (int s = 0; s < mats.Length; s++)
            {
                int[] tri = from.GetTriangles(s);
                var map = new Dictionary<int, int>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    if (s == faces || s == edge)
                    {
                        if (Mathf.Max(v[a].z, Mathf.Max(v[b].z, v[c].z)) >= BaseZ) continue;   // their charm, not the base
                    }
                    else if (s == cover && Mathf.Max(v[a].z, Mathf.Max(v[b].z, v[c].z)) >= BaseZ && Mathf.Min(v[a].y, Mathf.Min(v[b].y, v[c].y)) > (PrintZ + BackZ) / 2f)
                    {
                        white = uv[a]; backed = true;   // the white layer in the shape of their charm
                        continue;
                    }
                    else if (s == cover && InPrint(uv[a]) && InPrint(uv[b]) && InPrint(uv[c])) continue;   // their print
                    for (int j = 0; j < 3; j++)
                    {
                        int o = tri[i + j];
                        if (!map.TryGetValue(o, out int at))
                        {
                            map[o] = at = ov.Count;
                            ov.Add(v[o]); on.Add(n[o]);
                            ot.Add(t.Length > 0 ? t[o] : new Vector4(1f, 0f, 0f, 1f));
                            ouv.Add(uv[o]);
                        }
                        tris[s].Add(at);
                    }
                }
            }

            // CutoutMesh's shape y runs UP from the outline's foot (AlphaMask reads rows bottom-up) and its front
            // faces -Z. The prefab's front faces -Y with the viewer at -Y, so x has to turn around too, or the
            // mapping would mirror the mesh and turn every triangle inside out (Unity culls the print).
            Vector3 Pos(Vector3 p) => new Vector3(-p.x, p.z, Foot + p.y);
            // a UV of our charm (0..1 across the picture) on the sheet: u right, v runs up while the sheet runs down
            Vector2 ToSheet(Vector2 q) => new Vector2((place.x + q.x * place.z) / Size, 1f - (place.y + (1f - q.y) * place.w) / Size);
            Vector3 Nrm(Vector3 q) => new Vector3(-q.x, q.z, q.y);

            void Add(Mesh m, int sub, int s, bool print, bool back = false)
            {
                Vector3[] mv = m.vertices, mn = m.normals;
                Vector2[] mu = m.uv;
                Vector4[] mt = m.tangents;
                int[] tri = m.GetTriangles(sub);
                var map = new Dictionary<int, int>();
                for (int i = 0; i < tri.Length; i += 3)
                    for (int j = 0; j < 3; j++)
                    {
                        int o = tri[back ? i + 2 - j : i + j];
                        if (!map.TryGetValue(o, out int at))
                        {
                            map[o] = at = ov.Count;
                            Vector3 to = Pos(mv[o]);
                            ov.Add(back ? new Vector3(to.x, BackZ, to.z) : to); on.Add(back ? Vector3.up : Nrm(mn.Length > 0 ? mn[o] : Vector3.back));
                            ot.Add(mt.Length > 0 ? new Vector4(-mt[o].x, mt[o].z, mt[o].y, mt[o].w) : new Vector4(1f, 0f, 0f, 1f));
                            ouv.Add(back ? white : print ? ToSheet(mu[o]) : mu[o]);
                        }
                        tris[s].Add(at);
                    }
            }
            Add(plate, 0, faces, false);   // front faces
            Add(plate, 1, faces, false);   // back faces
            Add(plate, 2, edge, false);    // the clear edge
            Add(cap, 0, cover, true);      // the print
            if (backed) Add(cap, 0, cover, false, true);   // the white layer behind it

            var mesh = new Mesh { name = "custom_" + id + "_" + from.name, hideFlags = HideFlags.HideAndDontSave, indexFormat = ov.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(ov);
            mesh.SetNormals(on);
            mesh.SetTangents(ot);
            mesh.SetUVs(0, ouv);
            mesh.subMeshCount = mats.Length;
            for (int s = 0; s < mats.Length; s++) mesh.SetTriangles(tris[s], s);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// The game's sheet with our picture, our colour and name on the header band, and our price on the label.
        private static Texture2D Sheet(StandArt art, CatalogueItem line)
        {
            var t = new Texture2D(Size, Size, TextureFormat.RGB24, true);
            RenderTexture rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), was = RenderTexture.active;
            try
            {
                if (template == null)
                {
                    Graphics.Blit(model.skin, rt);
                    Read(rt, t);
                    template = t.GetPixels32();
                }
                var px = (Color32[])template.Clone();
                void Fill(RectInt r, Func<int, int, Color32> c) { for (int y = r.yMin; y < r.yMax; y++) for (int x = r.xMin; x < r.xMax; x++) px[(Size - 1 - y) * Size + x] = c(x, y); }
                Color32 card = px[(Size - 1 - CardAt.y) * Size + CardAt.x];
                Fill(Print, (x, y) => art.Card(x, y, art.Pale));
                Fill(Band, (x, y) => art.Accent);
                Fill(Seal, (x, y) => art.Accent);
                Fill(Price, (x, y) => card);
                t.SetPixels32(px);
                t.Apply(true);

                try
                {
                    Graphics.Blit(t, rt);
                    RenderTexture.active = rt;
                    Font font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo", "Noto Sans CJK JP", "Segoe UI", "Arial" }, 120);
                    string name = string.IsNullOrEmpty(line.titleJa) ? line.titleEn : line.titleJa;
                    Title(font, name);
                    Text(font, name, new Rect(Seal.x + 20, Seal.y + 16, Seal.width - 40, Seal.height - 32), 76, Color.white);
                    Text(font, "\u00A5" + line.retail, new Rect(Price.x, Price.y, Price.width, Price.height), 100, new Color(.09f, .09f, .1f));
                    Read(rt, t);
                    Object.Destroy(font);
                }
                catch (Exception ex) { Plugin.Log.LogWarning(line.id + ": the sheet stays without a title: " + ex.Message); }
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

        /// The name on the header band, on one line or two.
        private static void Title(Font font, string s)
        {
            if (string.IsNullOrEmpty(s)) return;
            var box = new Rect(Band.x + 60, Band.y + 20, Band.width - 120, Band.height - 40);
            int cut = -1;
            if (Width(font, s, 92) > box.width * 1.25f)
                for (int i = 1; i < s.Length - 1; i++) if (s[i] == ' ' && (cut < 0 || Math.Abs(i - s.Length / 2) < Math.Abs(cut - s.Length / 2))) cut = i;
            if (cut < 0) { Text(font, s, box, 92, Color.white); return; }
            Text(font, s.Substring(0, cut), new Rect(box.x, box.y, box.width, box.height / 2), 72, Color.white);
            Text(font, s.Substring(cut + 1), new Rect(box.x, box.y + box.height / 2, box.width, box.height / 2), 72, Color.white);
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

        /// What the order site and menus show: the picture on a card in a pale shade of its colour.
        private static Texture2D Cover(StandArt art, CatalogueItem line)
        {
            const int w = 640, h = 960;
            var px = new Color32[w * h];
            Color32 pale = Color32.Lerp(art.Accent, new Color32(255, 255, 255, 255), .74f);
            for (int i = 0; i < px.Length; i++) px[i] = pale;
            float k = Mathf.Min(w * .86f / art.w, h * .86f / art.h);
            float aw = art.w * k, ah = art.h * k, ax = (w - aw) / 2f, ay = (h - ah) / 2f;
            for (int y = (int)ay; y < ay + ah; y++)
                for (int x = (int)ax; x < ax + aw; x++)
                {
                    Color32 c = art.At((x + .5f - ax) / aw, (y + .5f - ay) / ah);
                    int i = (h - 1 - y) * w + x;
                    float a = c.a / 255f;
                    px[i] = new Color32((byte)(px[i].r + (c.r - px[i].r) * a), (byte)(px[i].g + (c.g - px[i].g) * a), (byte)(px[i].b + (c.b - px[i].b) * a), 255);
                }
            var t = new Texture2D(w, h, TextureFormat.RGB24, true);
            t.SetPixels32(px);
            t.Apply(true);
            return Art.Finish(t, line.id);
        }

        /// The item's picture, read for the sheet: its pixels, its outline's box and its colour.
        private class StandArt
        {
            public readonly int w, h;
            public readonly Color32 Accent, Pale;
            private readonly int x0, y0, x1, y1;
            private readonly Color32[] px;   // rows from the bottom, as Unity keeps them
            private readonly float ax, ay, aw, ah;
            /// Where the whole picture lies on the sheet: left, top, width, height.
            public Vector4 At4 => new Vector4(ax, ay, aw, ah);

            public StandArt(Texture2D t)
            {
                w = t.width; h = t.height; px = t.GetPixels32();
                x0 = w; y0 = h; x1 = -1; y1 = -1;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        if (px[(h - 1 - y) * w + x].a > 127) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                if (x1 < 0) throw new Exception("the picture is empty: every part of it is see-through");

                // The picture goes into the sheet's print rectangle at the game's scale (the charm's height in mm).
                float boxW = x1 - x0 + 1, boxH = y1 - y0 + 1;
                float k = Mathf.Min(CharmHeight * PxPerMetre / boxH, Mathf.Min((Print.width - 20f) / boxW, (Print.height - 20f) / boxH));
                aw = w * k; ah = h * k;
                ax = Print.x + Print.width / 2f - (x0 + x1 + 1) / 2f * k;
                ay = Print.y + 79f - y0 * k;   // the outline's top sits where the game's does

                int sw = (w + 2) / 3, sh = (h + 2) / 3;
                var few = new byte[sw * sh * 4];
                int n = 0;
                for (int y = 0; y < h; y += 3)
                    for (int x = 0; x < w; x += 3)
                    {
                        Color32 c = px[(h - 1 - y) * w + x];
                        few[n++] = c.r; few[n++] = c.g; few[n++] = c.b; few[n++] = c.a;
                    }
                Charm.Accent(few, out byte r, out byte g, out byte b);
                Accent = new Color32(r, g, b, 255);
                Pale = Color32.Lerp(Accent, new Color32(255, 255, 255, 255), .8f);
            }

            private Color32 At(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return new Color32(0, 0, 0, 0);
                return px[(h - 1 - y) * w + x];
            }

            /// u, v: 0..1 across the whole picture, V down.
            public Color32 At(float u, float v)
            {
                float x = u * w - .5f, y = v * h - .5f;
                int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
                float tx = x - xi, ty = y - yi;
                Color32 a = Color32.LerpUnclamped(At(xi, yi), At(xi + 1, yi), tx);
                Color32 b = Color32.LerpUnclamped(At(xi, yi + 1), At(xi + 1, yi + 1), tx);
                return Color32.LerpUnclamped(a, b, ty);
            }

            /// One pixel of the sheet's print rectangle, with the card colour behind it.
            public Color32 Card(int x, int y, Color32 card)
            {
                Color32 c = At((x + .5f - ax) / aw, (y + .5f - ay) / ah);
                if (c.a >= 255) return c;
                float k = c.a / 255f;
                return new Color32((byte)(card.r + (c.r - card.r) * k), (byte)(card.g + (c.g - card.g) * k), (byte)(card.b + (c.b - card.b) * k), 255);
            }
        }
    }
}
