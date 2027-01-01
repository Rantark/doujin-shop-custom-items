using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CustomItems.Shared;
using HarmonyLib;
using Hshop;
using Hshop.Game.Depth;
using Hshop.UI.Depth;
using Hshop.UI.ViewModels.Depth;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Floors and wallpapers. The game has a list of finishes of which each room wears one for its floor and one for its walls.
    /// That list is fixed, so the places that read it are patched. The save only keeps ids, and falls back to the
    /// shop's own floor or walls when one of them is not known any more.
    internal class Surface
    {
        internal static readonly List<Surface> all = new List<Surface>();

        public string folder;
        public InteriorFinish finish;
        public Material material, upstairs;   // wallpaper starts at the floor, and that of the 2F is 3.3 metres up
        public Vector2 size;        // metres one picture covers
        public bool withdrawn;      // deleted or switched off, but a shop that bought it wears it until the next load

        private static readonly Dictionary<string, Material> materials = AccessTools.Field(typeof(InteriorWorld), "loaded")?.GetValue(null) as Dictionary<string, Material>;

        public static void Patch(Harmony h)
        {
            HarmonyMethod Me(string name) => new HarmonyMethod(typeof(Surface), name);
            if (materials == null) throw new Exception("InteriorWorld.loaded is missing");
            h.Patch(AccessTools.Method(typeof(InteriorCatalog), nameof(InteriorCatalog.Get)), null, Me(nameof(AfterGet)));
            h.Patch(AccessTools.Method(typeof(InteriorCatalog), nameof(InteriorCatalog.Of)), null, Me(nameof(AfterOf)));
            h.Patch(AccessTools.Method(typeof(InteriorShop), nameof(InteriorShop.CanBuy)), null, Me(nameof(AfterCanBuy)));
            h.Patch(AccessTools.Method(typeof(InteriorWorld), nameof(InteriorWorld.Apply)), null, Me(nameof(AfterApply)));
            h.Patch(AccessTools.Method(typeof(InteriorModel), nameof(InteriorModel.Finishes)), null, Me(nameof(AfterFinishes)));
            h.Patch(AccessTools.Method(typeof(DepthPcScreen), "Swatch") ?? throw new Exception("DepthPcScreen.Swatch is missing"), null, Me(nameof(AfterSwatch)));
        }

        public static Surface Load(string dir, Dictionary<string, object> json, DecorKind kind)
        {
            string id = json.S("id"), folder = Path.GetFileName(dir), title = json.S("title_en") ?? json.S("title") ?? folder;
            bool floor = kind.Surface == "floor";
            string cover = Item.FindImage(dir, "cover") ?? throw new Exception("there is no cover.png or cover.jpg");
            byte[] note = null; int iw = 0, ih = 0; double w = 0, h = 0;
            Texture2D pic = Kept.Get(dir, "surface", new[] { cover }, ref note, () =>
            {
                Texture2D t = Art.Load(cover); iw = t.width; ih = t.height;
                kind.Size(json.F("height"), (double)iw / ih, out double tw, out double th);
                return new[] { Art.Finish(Art.OnWhite(t), id, Mathf.Max((float)tw, (float)th) > 1.5f ? 4096 : Art.Most) };   // seen from close by, however much of a wall it covers
            }, () => BitConverter.GetBytes(iw).Concat(BitConverter.GetBytes(ih)).ToArray())[0];
            kind.Size(json.F("height"), (double)BitConverter.ToInt32(note, 0) / BitConverter.ToInt32(note, 4), out w, out h);
            string about = json.S("description");
            Material material = Print(pic, id, floor, (float)w, (float)h), upstairs = null;
            if (!floor)
            {
                upstairs = new Material(material) { name = material.name, hideFlags = HideFlags.HideAndDontSave };
                material.SetTextureOffset("_BaseMap", new Vector2(0, -Low / (float)h)); upstairs.SetTextureOffset("_BaseMap", new Vector2(0, -Low2F / (float)h));
            }
            return new Surface
            {
                folder = folder, size = new Vector2((float)w, (float)h), material = material, upstairs = upstairs,
                finish = new InteriorFinish
                {
                    id = id, surface = kind.Surface, material = "custom_" + id, level = 1, nameEn = title, nameJa = Titles.Know(title, json.S("title_ja") ?? title), price = json.Has("retail") && json.I("retail") > 0 ? json.I("retail") : kind.Price,
                    descEn = about ?? (floor ? "Custom floor." : "Custom wallpaper."), descJa = json.S("description_ja") ?? about ?? (floor ? "カスタム床材。" : "カスタム壁紙。")
                }
            };
        }

        private const float Low = .1f, Low2F = 3.3f;   // where the walls start, in the metres their texture coordinates are

        /// One of the game's own finishes with another picture and nothing else on it, so it is lit like they are.
        private static Material Print(Texture2D pic, string id, bool floor, float w, float h)
        {
            Material from = Resources.Load<Material>(InteriorCatalog.ResourceDir + (floor ? "M_Fin_FloorConcrete" : "M_Fin_WallCream")) ?? throw new Exception("this version of the game has other floors and walls");
            var m = new Material(from) { name = "custom_" + id, hideFlags = HideFlags.HideAndDontSave };
            foreach (string map in m.GetTexturePropertyNames())
                // Without its map a shiny material would count as metal all over.
                if (map == "_MetallicGlossMap" && m.GetTexture(map) != null) m.SetTexture(map, Dull(floor)); else if (map.StartsWith("_") && !map.StartsWith("unity")) m.SetTexture(map, null);
            pic.wrapMode = TextureWrapMode.Repeat;
            m.SetTexture("_BaseMap", pic);
            m.SetTextureScale("_BaseMap", new Vector2(1 / w, 1 / h));
            m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", new Color(.8f, .8f, .8f));   // white paint is not as white as a white picture, and the shop is lit for paint
            m.SetFloat("_Smoothness", floor ? .35f : .1f);
            return m;
        }

        private static readonly Texture2D[] dull = new Texture2D[2];
        private static Texture2D Dull(bool floor)
        {
            ref Texture2D t = ref dull[floor ? 1 : 0];
            if (t != null) return t;
            t = new Texture2D(1, 1, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, new Color(0, 0, 0, 1)); t.Apply(false, true);
            return t;
        }

        // ---- the list, also while a game is running

        private static Surface Find(string id) => id == null ? null : all.FirstOrDefault(s => s.finish.id == id);

        public void Keep()
        {
            all.RemoveAll(s => s.finish.id == finish.id);
            all.Add(this);
            materials[finish.material] = material;
        }

        /// The rooms put on what the save says, with the pictures as they are now.
        public static void Wear()
        {
            InteriorState s = DepthGame.Instance?.data?.interior;
            if (s == null) return;
            s.Normalise();   // a floor that became a wallpaper is no floor any more
            InteriorWorld.ApplyAll(s);
        }

        /// After the rooms have changed to the new one.
        public void Destroy()
        {
            Object.Destroy(material.GetTexture("_BaseMap")); Object.Destroy(material); if (upstairs != null) Object.Destroy(upstairs);
        }

        private static void AfterApply(string room, string surface, string finishId)
        {
            Material up = room == InteriorCatalog.Room2F && surface == InteriorCatalog.Walls ? Find(finishId)?.upstairs : null;
            if (up == null) return;
            foreach (InteriorWorld.Slot s in InteriorWorld.Slots)
            {
                if (s.room != room || s.surface != surface || s.renderer == null) continue;
                Material[] all = s.renderer.sharedMaterials;
                if (s.index < all.Length) { all[s.index] = up; s.renderer.sharedMaterials = all; }
            }
        }

        private static void AfterGet(string id, ref InteriorFinish __result)
        {
            if (__result != null || id == null) return;
            Plugin.Prepare();   // a save is read before anything else has asked for the items
            __result = Find(id)?.finish;
        }

        private static void AfterOf(string surface, ref IEnumerable<InteriorFinish> __result) => __result = __result.Concat(all.Where(s => s.finish.surface == surface).Select(s => s.finish)).ToList();

        private static void AfterCanBuy(string finish, ref string __result)
        {
            if (__result != null) return;
            if (Find(finish)?.withdrawn == true) __result = "No such finish";
            else if (Live.Early(finish) is int day && day > 0) __result = Live.Reason(day).En;
        }

        /// The Custom tab shows the custom ones and what the room wears now. The game's own page shows its own and those that were bought.
        private static void AfterFinishes(ref IReadOnlyList<InteriorFinishView> __result)
        {
            __result = __result.Where(v =>
            {
                bool mine = Store.Mine(v.Id), old = mine && Find(v.Id)?.withdrawn == true;
                if (v.Applied) return true;
                if (!mine) return !Store.On;
                if (old) return v.Owned;
                if (ModConfig.ShowSurfacesInInterior.Value) return true;
                return v.Owned || Store.On && Packs.Shows(v.Id);
            })
                .Select(v => { int day = v.Owned ? 0 : Live.Early(v.Id); if (day > 0) { v.Locked = true; v.LockedReason = Live.Reason(day); } return v; }).ToList();
        }

        /// The game's swatches are stretched to fit, which is fine for tiles. Pictures keep their shape, with two metres from top to bottom.
        private static void AfterSwatch(InteriorFinishView f, string cls, VisualElement __result)
        {
            Surface s = Find(f.Id);
            if (s == null) return;
            float high = cls == "ix__swatch" ? 150 : 260, metre = high / Mathf.Max(2, s.size.y);
            __result.style.unityBackgroundImageTintColor = Color.white;
            __result.style.backgroundSize = new BackgroundSize(new Length(s.size.x * metre, LengthUnit.Pixel), new Length(s.size.y * metre, LengthUnit.Pixel));
        }
    }
}
