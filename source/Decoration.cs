using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomItems.Shared;
using Hshop;
using Hshop.Game;
using Hshop.Game.Depth;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Posters, cutouts, stickers and props for the Furniture app, built here because the game's own have their
    /// pictures and sizes fixed. The front of every model faces +Z, as with the game's.
    internal class Decoration
    {
        public string folder, id;    // the id in item.json; the game knows a cutout by another one
        public FurnitureDef def;
        public GameObject prefab;
        public Texture2D picture;    // what the Furniture app shows
        public StandeeDef standee;   // cutouts only: the game then has them help the sales around them, like its own

        public static Decoration Load(string dir, Dictionary<string, object> json, DecorKind kind)
        {
            string id = json.S("id"), folder = Path.GetFileName(dir);
            string title = json.S("title_en") ?? json.S("title") ?? folder, ja = json.S("title_ja") ?? title;
            int heat = Mathf.Clamp(json.I("heat"), 0, 5);
            double height = json.F("height");
            float w, h, d;
            GameObject go;
            Texture2D picture = null;
            if (kind.Id == "prop")
            {
                go = Models.Build(Models.Find(dir) ?? throw new Exception("there is no model.glb"), json, height > 0 ? Math.Min(height, kind.MaxHeight) : kind.Height, DecorKind.MaxWidth, 0, out Vector3 size);
                var box = go.AddComponent<BoxCollider>();
                box.size = size;
                box.center = new Vector3(0f, size.y * .5f, 0f);
                (w, h, d) = (size.x, size.y, size.z);
                if (Item.FindImage(dir, "cover") is string shown) { byte[] none = null; picture = Kept.Get(dir, "cover", new[] { shown }, ref none, () => new[] { Art.Finish(Art.Load(shown), id) })[0]; }
            }
            else
            {
                string cover = Item.FindImage(dir, "cover") ?? throw new Exception("there is no cover.png or cover.jpg");
                // Its size and how solid it is are kept along with the textures.
                byte[] note = null, solid = null; int iw = 0, ih = 0;
                Texture2D[] looks = Kept.Get(dir, "print", new[] { cover }, ref note, () =>
                {
                    Texture2D pic = Art.Load(cover);
                    iw = pic.width; ih = pic.height;
                    Outline.Grid(iw, ih, out int gw, out int gh); solid = Art.Alpha(pic, gw, gh);
                    return new[] { Art.Small(pic), Art.Finish(Art.OnWhite(pic), id) };
                }, () => BitConverter.GetBytes(iw).Concat(BitConverter.GetBytes(ih)).Concat(solid).ToArray());
                iw = BitConverter.ToInt32(note, 0); ih = BitConverter.ToInt32(note, 4);
                picture = looks[0];
                kind.Size(height, (double)iw / ih, out double pw, out double ph);
                go = Build(kind.Id, id, looks[1], () => { Outline.Grid(iw, ih, out int gw, out int gh); return Outline.Trace(note.Skip(8).ToArray(), gw, gh); }, (float)pw, (float)ph, out w, out h, out d);
            }
            go.name = "DR_Custom_" + id;
            go.transform.SetParent(Models.Shelf, false);

            int price = json.Has("retail") && json.I("retail") > 0 ? json.I("retail") : kind.Price;
            float appeal = json.Has("look") ? Mathf.Clamp(json.F("look"), 0f, 10f) : (float)kind.Appeal;
            var deco = new Decoration { folder = folder, id = id, prefab = go, picture = picture };
            deco.def = new FurnitureDef
            {
                id = id, unit = go.name, nameEn = title, nameJa = Titles.Know(title, ja), price = price, level = 1, w = Mathf.Max(.03f, w), d = Mathf.Max(.01f, d), h = Mathf.Max(.01f, h),
                category = "decor", mount = kind.Mount, access = "none", pivot = kind.Mount == "wall" ? "back" : "centre", appeal = appeal, heat = heat, adult = heat >= 2, family = id,
                mountZ = kind.Mount == "wall" ? 1.55f : kind.Mount == "ceiling" ? 2.7f : kind.Mount == "flat" ? .002f : 0f, surfaceOffset = kind.Mount == "wall" ? .004f : 0f,
                descriptionEn = json.S("description") ?? "Custom decoration." + (heat >= 2 ? " 18+ zones only." : ""), descriptionJa = json.S("description_ja") ?? json.S("description") ?? "カスタム装飾。" + (heat >= 2 ? "18禁エリアのみ。" : "")
            };
            if (kind.Id == "cutout")
            {
                deco.standee = new StandeeDef { id = id, unit = go.name, en = title, ja = ja, heat = heat, series = json.S("series") ?? "", stand = "base", height = h, appeal = appeal, price = price, w = w, d = d, h = h, popEn = "", popJa = "", tagEn = "", tagJa = "" };
                go.AddComponent<Standee>().unit = go.name;
                deco.def.id = deco.def.family = "standee_" + id;   // the id the game itself gives a cutout
            }
            return deco;
        }

        private static GameObject Build(string kind, string id, Texture2D pic, Func<Outline> trace, float pw, float ph, out float w, out float h, out float d)
        {
            var b = new Shape();
            (w, h, d) = (pw, ph, .02f);
            float x = pw / 2, y = ph / 2;
            switch (kind)
            {
                case "poster_framed":
                {
                    const float bar = .014f, deep = .016f;
                    b.Quad(Look.Print(pic, id), new Rect(-x, -y, pw, ph), .008f, true);
                    Material alu = Look.Game("DR_PosterFrame_AA_00", "M_DR_Alu");
                    b.Box(alu, new Vector3(0, y, deep / 2), new Vector3(pw + bar, bar, deep));
                    b.Box(alu, new Vector3(0, -y, deep / 2), new Vector3(pw + bar, bar, deep));
                    b.Box(alu, new Vector3(-x, 0, deep / 2), new Vector3(bar, ph - bar, deep));
                    b.Box(alu, new Vector3(x, 0, deep / 2), new Vector3(bar, ph - bar, deep));
                    w += bar; h += bar;
                    break;
                }
                case "poster":
                {
                    b.Quad(Look.Print(pic, id), new Rect(-x, -y, pw, ph), .002f, true);
                    Material tape = Look.Game("DR_PosterTaped_AA_00", "M_DR_TapeClear");
                    foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                        b.Quad(tape, new Rect(-.03f, -.01f, .06f, .02f), .0032f, true, new Vector2(sx * (x - .004f), sy * (y - .004f)), -45f * sx * sy);
                    d = .01f;
                    break;
                }
                case "poster_hanging":
                {
                    float top = -(float)DecorKind.Wire;
                    Material print = Look.Print(pic, id), alu = Look.Game("DR_PosterHanger_AA_00", "M_DR_Alu"), wire = Look.Game("DR_Banner_0", "M_DR_Wire");
                    b.Quad(print, new Rect(-x, top - ph, pw, ph), .0015f, true);
                    b.Quad(print, new Rect(-x, top - ph, pw, ph), -.0015f, false);
                    b.Box(alu, new Vector3(0, top, 0), new Vector3(pw + .01f, .018f, .014f));
                    b.Box(alu, new Vector3(0, top - ph, 0), new Vector3(pw + .01f, .018f, .014f));
                    foreach (int s in new[] { -1, 1 }) b.Box(wire, new Vector3(s * x * .8f, top / 2, 0), new Vector3(.002f, -top, .002f));
                    h = ph - top + .01f; w += .01f; d = .04f;
                    break;
                }
                case "floor_sticker":
                {
                    Outline o = trace();
                    b.Flat(Look.Print(pic, id, .1f), o, pw, ph);
                    h = .01f; d = ph;
                    break;
                }
                case "cutout":
                {
                    const float card = .006f, plate = .014f;
                    Outline o = trace();
                    float low = (float)o.Y.Max(), high = (float)o.Y.Min(), left = (float)o.X.Min(), right = (float)o.X.Max();
                    float mid = (left + right) / 2;
                    // The whole board, border included, is as high as asked for.
                    float s = ph / ((low - high) * ph);
                    float bw = pw * s, bh = ph * s;
                    Vector2 At(int i) => new Vector2(((float)o.X[i] - mid) * bw, (low - (float)o.Y[i]) * bh + plate * .5f);
                    Material white = Look.Plain("card", new Color(.93f, .92f, .9f), .25f), brown = Look.Plain("card_back", new Color(.72f, .58f, .42f), .1f);
                    b.Board(Look.Print(pic, id, .25f), brown, white, o, At, card);
                    w = (right - left) * bw; h = ph + plate; d = .3f;
                    float foot = Mathf.Max(.24f, Mathf.Min(w * .8f, .7f));
                    b.Box(white, new Vector3(0, plate / 2, 0), new Vector3(foot, plate, d));
                    w = Mathf.Max(w, foot);
                    GameObject go = b.Finish(id);
                    var body = go.AddComponent<BoxCollider>();
                    body.center = new Vector3(0, h / 2, 0); body.size = new Vector3(w * .8f, h, .03f);
                    var ground = go.AddComponent<BoxCollider>();
                    ground.center = new Vector3(0, plate / 2, 0); ground.size = new Vector3(foot, plate, d);
                    return go;
                }
            }
            return b.Finish(id);
        }
    }

    /// Materials made from the game's own, so they are lit the same and only use shader variants the game ships.
    internal static class Look
    {
        private static readonly Dictionary<string, Material> plain = new Dictionary<string, Material>();

        public static Material Game(string unit, string name)
        {
            GameObject g = DepthConfig.Load().Prefab(unit);
            Material m = g != null ? g.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(x => x != null && x.name.StartsWith(name)) : null;
            return m != null ? m : Plain(name, new Color(.75f, .75f, .77f), .5f);
        }

        private static Material Copy(string unit, string name)
        {
            Material from = Game(unit, name);
            var m = new Material(from) { hideFlags = HideFlags.HideAndDontSave };
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            return m;
        }

        public static Material Print(Texture2D pic, string id, float smooth = -1f)
        {
            Material m = Copy("DR_PosterFrame_AA_00", "M_DR_PosterAA");
            m.name = "custom_" + id;
            m.SetTexture("_BaseMap", pic);
            m.SetColor("_BaseColor", Color.white);
            if (smooth >= 0f) m.SetFloat("_Smoothness", smooth);
            return m;
        }

        public static Material Plain(string name, Color c, float smooth)
        {
            if (plain.TryGetValue(name, out Material m)) return m;
            GameObject g = DepthConfig.Load().Prefab("DR_PosterFrame_AA_00");
            m = new Material(g.GetComponent<Renderer>().sharedMaterials.First(x => x.name.StartsWith("M_DR_PosterAA"))) { name = "custom_" + name, hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return plain[name] = m;
        }

        public static Material Model(ModelFile.Mat from, string id, Dictionary<byte[], Texture2D> pics, string path)
        {
            Texture2D Tex(byte[] file, bool colour)
            {
                if (file == null) return null;
                if (pics.TryGetValue(file, out Texture2D t)) return t;
                byte[] none = null;
                t = Kept.Get(Path.GetDirectoryName(path), Path.GetFileName(path) + "|" + pics.Count, new[] { path }, ref none, () =>
                {
                    var made = new Texture2D(2, 2, TextureFormat.RGBA32, true, !colour);
                    if (made.LoadImage(file)) return new[] { Art.Finish(made, id, linear: !colour) };
                    Object.Destroy(made); return new Texture2D[] { null };
                })[0];
                if (t == null) return pics[file] = null;
                t.wrapMode = TextureWrapMode.Repeat;
                return pics[file] = t;
            }
            Texture2D image = Tex(from.Image, true), normal = from.Cutout ? null : Tex(from.Normal, false);
            Material m = from.Cutout ? Copy("DR_FloorSticker_Sale", "M_DR_AtlasCut") : Copy("DR_PosterFrame_AA_00", "M_DR_PosterAA");
            m.name = "custom_" + id + "_" + from.Name;
            m.SetTexture("_BaseMap", image);
            m.SetColor("_BaseColor", new Color(from.R, from.G, from.B, 1f));
            m.SetFloat("_Smoothness", Mathf.Clamp(from.Smooth, 0f, .9f));
            m.SetFloat("_Metallic", Mathf.Clamp(from.Metallic, 0f, .8f));
            m.SetFloat("_Cull", from.TwoSided ? 0f : 2f);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            return m;
        }
    }

    /// Collects flat pieces and boxes into one mesh with a part per material.
    internal class Shape
    {
        private readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Material> mats = new List<Material>();
        private readonly List<List<int>> tris = new List<List<int>>();

        private List<int> Part(Material m)
        {
            int i = mats.IndexOf(m);
            if (i < 0) { i = mats.Count; mats.Add(m); tris.Add(new List<int>()); }
            return tris[i];
        }
        private int Add(Vector3 p, Vector3 normal, Vector2 t) { v.Add(p); n.Add(normal); uv.Add(t); return v.Count - 1; }

        /// A triangle that is seen from the side its normal points to.
        private void Tri(List<int> to, int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n[a]) < 0f) { int k = b; b = c; c = k; }
            to.Add(a); to.Add(b); to.Add(c);
        }

        /// Upright picture. Seen from the front, +X is on the left, so the picture runs from +X to -X there.
        public void Quad(Material m, Rect r, float z, bool front, Vector2 move = default, float turn = 0f)
        {
            Quaternion q = Quaternion.Euler(0f, 0f, turn);
            Vector3 normal = front ? Vector3.forward : Vector3.back;
            int i = v.Count;
            foreach (Vector2 c in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) })
                Add(q * new Vector3(r.x + r.width * c.x, r.y + r.height * c.y) + new Vector3(move.x, move.y, z), normal, new Vector2(front ? 1 - c.x : c.x, c.y));
            Tri(Part(m), i, i + 1, i + 2);
            Tri(Part(m), i, i + 2, i + 3);
        }

        public void Box(Material m, Vector3 centre, Vector3 size)
        {
            foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                Vector3 a = new Vector3(d.y, d.z, d.x), b = Vector3.Cross(d, a), half = size * .5f;
                int i = v.Count;
                foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                    Add(centre + Vector3.Scale(d + a * c.x + b * c.y, half), d, (c + Vector2.one) * .5f);
                Tri(Part(m), i, i + 1, i + 2);
                Tri(Part(m), i, i + 2, i + 3);
            }
        }

        /// Lying on the floor, its foot towards the viewer in front (+Z).
        public void Flat(Material m, Outline o, float w, float h)
        {
            int first = v.Count;
            for (int i = 0; i < o.X.Length; i++) Add(new Vector3((.5f - (float)o.X[i]) * w, .002f, ((float)o.Y[i] - .5f) * h), Vector3.up, new Vector2((float)o.X[i], 1f - (float)o.Y[i]));
            for (int i = 0; i < o.Tri.Length; i += 3) Tri(Part(m), first + o.Tri[i], first + o.Tri[i + 1], first + o.Tri[i + 2]);
        }

        public void Board(Material front, Material back, Material side, Outline o, Func<int, Vector2> at, float thick)
        {
            int count = o.X.Length;
            foreach (int s in new[] { 1, -1 })
            {
                int first = v.Count;
                for (int i = 0; i < count; i++) { Vector2 p = at(i); Add(new Vector3(-p.x, p.y, s * thick / 2), new Vector3(0, 0, s), new Vector2((float)o.X[i], 1f - (float)o.Y[i])); }
                for (int i = 0; i < o.Tri.Length; i += 3) Tri(Part(s > 0 ? front : back), first + o.Tri[i], first + o.Tri[i + 1], first + o.Tri[i + 2]);
            }
            for (int i = 0; i < count; i++)
            {
                Vector2 a = at(i), b = at((i + 1) % count);
                // clockwise on screen: outwards is to the left of the way along the edge
                Vector2 along = b - a;
                Vector3 normal = new Vector3(along.y, along.x, 0f).normalized;
                int k = v.Count;
                Add(new Vector3(-a.x, a.y, thick / 2), normal, Vector2.zero); Add(new Vector3(-b.x, b.y, thick / 2), normal, Vector2.zero);
                Add(new Vector3(-b.x, b.y, -thick / 2), normal, Vector2.zero); Add(new Vector3(-a.x, a.y, -thick / 2), normal, Vector2.zero);
                Tri(Part(side), k, k + 1, k + 2);
                Tri(Part(side), k, k + 2, k + 3);
            }
        }

        public GameObject Finish(string id)
        {
            var mesh = new Mesh { name = "custom_" + id, hideFlags = HideFlags.HideAndDontSave, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            mesh.subMeshCount = mats.Count;
            for (int i = 0; i < mats.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            var go = new GameObject();
            go.transform.SetParent(Models.Shelf, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats.ToArray();
            return go;
        }
    }

    internal static class Models
    {
        private static Transform shelf;
        /// Where our prefabs are kept: switched off, so nothing on them runs or shows until the game makes a copy.
        public static Transform Shelf
        {
            get
            {
                if (shelf == null)
                {
                    var g = new GameObject("CustomItems prefabs");
                    g.SetActive(false);
                    Object.DontDestroyOnLoad(g);
                    shelf = g.transform;
                }
                return shelf;
            }
        }

        public static string Find(string dir) => ModelFile.Types.Select(e => Path.Combine(dir, "model" + e)).FirstOrDefault(File.Exists);

        public static GameObject Build(string path, Dictionary<string, object> json, double height, double maxWidth, int layer, out Vector3 size)
        {
            ModelFile file = ModelFile.Load(path, MiniJson.Parse);
            double[] s = file.Place(height, json.F("model_turn"), json.F("model_tilt"), maxWidth);
            size = new Vector3((float)s[0], (float)s[1], (float)s[2]);
            string id = json.S("id");

            // One mesh with a part per material. Unity's X runs the other way, which also turns the triangles around.
            int count = file.Parts.Sum(p => p.Pos.Length / 3), at = 0;
            var v = new Vector3[count]; var n = new Vector3[count]; var uv = new Vector2[count];
            var groups = file.Parts.GroupBy(p => p.Mat).ToList();
            var tris = new List<int[]>();
            foreach (var g in groups)
            {
                var t = new List<int>();
                foreach (ModelFile.Part p in g)
                {
                    for (int i = 0; i < p.Pos.Length / 3; i++)
                    {
                        v[at + i] = new Vector3(-p.Pos[i * 3], p.Pos[i * 3 + 1], p.Pos[i * 3 + 2]);
                        n[at + i] = new Vector3(-p.Nrm[i * 3], p.Nrm[i * 3 + 1], p.Nrm[i * 3 + 2]);
                        uv[at + i] = new Vector2(p.Uv[i * 2], 1f - p.Uv[i * 2 + 1]);
                    }
                    for (int i = 0; i + 2 < p.Tri.Length; i += 3) { t.Add(at + p.Tri[i]); t.Add(at + p.Tri[i + 2]); t.Add(at + p.Tri[i + 1]); }
                    at += p.Pos.Length / 3;
                }
                tris.Add(t.ToArray());
            }
            var mesh = new Mesh { name = "custom_" + id, hideFlags = HideFlags.HideAndDontSave, indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = v; mesh.normals = n; mesh.uv = uv;
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            if (groups.Any(g => g.Key.Normal != null)) mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var pics = new Dictionary<byte[], Texture2D>();
            var root = new GameObject("custom_" + id) { layer = layer };
            root.transform.SetParent(Shelf, false);
            var body = new GameObject("Model") { layer = layer };
            body.transform.SetParent(root.transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = mesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = groups.Select(g => Look.Model(g.Key, id, pics, path)).ToArray();
            Plugin.Log.LogInfo($"{id}: 3D model with {file.Triangles} triangles, {size.x:F2} x {size.y:F2} x {size.z:F2} m" + (file.Note != null ? ". " + file.Note : ""));
            return root;
        }

        /// A figure for the shelf, laid out like the game's: standing on its origin, which is at its front.
        public static GameObject Figure(string path, Dictionary<string, object> json)
        {
            double height = json.F("height");
            GameObject go = Build(path, json, height > 0 ? Math.Min(height, DecorKind.FigureMax) : DecorKind.FigureHeight, DecorKind.FigureWidth, 11, out Vector3 size);
            go.transform.GetChild(0).localPosition = new Vector3(0f, 0f, -size.z / 2);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.center = new Vector3(0f, size.y / 2, -size.z / 2);
            go.AddComponent<Product>().format = ProductFormat.FigureLoose;
            return go;
        }
    }
}
