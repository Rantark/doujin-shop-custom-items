using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Logging;
using CustomItems.Shared;
using HarmonyLib;
using Hshop;
using Hshop.Game;
using Hshop.Game.Depth;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Loads every folder in CustomItems/Items as a product or a decoration. Products go in through the game's own
    /// CatalogueHooks and ShopWorld.Extra. The furniture list has no such opening, so its loading is patched.
    /// Live.cs changes the same lists while a game is running.
    [BepInPlugin("doujinshop.customitems", "Custom Items", ItemMaker.Updates.Now)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static string ItemsDir;
        internal static List<Item> items;   // built once per launch, when the game first asks for its catalogue or furniture
        internal static readonly List<Decoration> decorations = new List<Decoration>();

        private void Awake()
        {
            Log = Logger;
            ModConfig.Bind(Config);
            ItemsDir = Path.Combine(Path.GetDirectoryName(Info.Location), "Items");
            Directory.CreateDirectory(ItemsDir);
            ItemMaker.ItemFolders.Root = ItemsDir;
            ItemMaker.FontFile.Folder = Path.Combine(Path.GetDirectoryName(Info.Location), "Fonts");
            ItemMaker.Updates.Load(ItemsDir);
            CatalogueHooks.Extenders.Add(Extend);
            Log.LogInfo("Items folder: " + ItemsDir);
            try { new Harmony("doujinshop.customitems").Patch(AccessTools.Method(typeof(FurnitureCatalog), nameof(FurnitureCatalog.Parse)), new HarmonyMethod(typeof(Plugin), nameof(Prepare)), new HarmonyMethod(typeof(Plugin), nameof(AfterFurniture))); }
            catch (Exception ex) { Log.LogError("Decorations are off, this version of the game loads its furniture differently: " + ex.Message); }
            Extra("Floors and wallpapers", Surface.Patch);
            Extra("Names in other languages and price stickers", Titles.Patch);
            Extra("The loading screen line", LoadText.Patch);
            Extra("Pictures across two pages", Book.Patch);
            Extra("Smaller copies of large pages", Art.Patch);
            Extra("Capsule toys", GachaSeries.Patch);
            Extra("Card sets", CardSet.Patch);
            Extra("Changes while a game is running", Live.Patch);
            Extra("Release rushes and sales", Buzz.Patch);
            Extra("The Custom tab in the store", Store.Patch);
            Extra("The Item Maker on the shop PC", Maker.MakerApp.Patch);
        }

        private static void Extra(string what, Action<Harmony> patch)
        {
            try { patch(new Harmony("doujinshop.customitems")); }
            catch (Exception ex) { Log.LogError(what + ": off, this version of the game works differently: " + ex.Message); }
        }

        private static bool quiet;
        private static void Try(Action a) { if (!quiet) try { a(); } catch (Exception e) { quiet = true; Log.LogError("The shop music: " + e); } }
        private void Update() { CardSet.Tick(); Live.Tick(); Buzz.Tick(); Try(Music.Tick); Maker.Dialogs.Tick(); Tell(); }

        private bool told;
        /// Once per start, when a save is open: there is a newer version.
        private void Tell()
        {
            if (told || ItemMaker.Updates.Newer == null || ShopGame.Instance?.state == null || ShopGame.Instance.Modal || Hshop.UI.ViewModels.UiHub.Nav == null || Hshop.UI.ViewModels.UiHub.Nav.IsOpen(Hshop.UI.ViewModels.UiScreen.Dialogue)) return;   // not behind a window or a conversation
            told = true;
            string v = ItemMaker.Updates.Newer.TrimStart('v', 'V');
            Log.LogInfo(ItemMaker.Updates.Text + " " + ItemMaker.Updates.Page);
            ShopGame.Instance.Log("Custom Items " + v + " is out. You can update in the Item Maker on the shop PC.", "Custom Items " + v + " が公開されました。ショップPCの「アイテムメーカー」から更新できます。");
        }

        /// For the patches: everything is read before the game sees any of its lists.
        internal static void Prepare()
        {
            try { Ready(); }
            catch (Exception ex) { Log.LogError(ex); }
        }

        /// Reads the folders, the first time it is called.
        /// Reads all folders, or the rest of them when the loading screen is still at it: the game must never see half of the items.
        private static void Ready()
        {
            if (items == null) BeginReady();
            if (!reading || inOne) return;
            while (readyAt < pending.Count) OneReady();
            EndReady();
        }

        private static readonly List<string> pending = new List<string>();
        private static int readyAt, readyRead;
        private static Stopwatch readyClock;
        private static bool reading, inOne;

        internal static bool NeedsReady => items == null;

        private static void BeginReady()
        {
            items = new List<Item>();
            reading = true;
            readyAt = readyRead = 0;
            readyClock = Stopwatch.StartNew();
            pending.Clear();
            try { pending.AddRange(ItemMaker.ItemFolders.All().Where(d => !Off(d))); }
            catch (Exception ex) { Log.LogError("The items could not be listed: " + ex); }
        }

        private static void OneReady()
        {
            string dir = pending[readyAt++];
            inOne = true;
            // one bad item never stops the others
            try { object it = Read(dir); Place(it); Live.Own(it, dir); readyRead++; Live.Seen(dir); }
            catch (Exception ex) { Log.LogError(Path.GetFileName(dir) + " was not loaded: " + ex.Message); try { Live.Seen(dir); } catch (Exception) { } }
            finally { inOne = false; }
        }

        private static void EndReady()
        {
            reading = false;
            Kept.Clean();
            Log.LogInfo($"{readyRead} item(s) read in {readyClock.ElapsedMilliseconds} ms, with {Kept.Found} finished set(s) of textures from before and {Kept.Made} new");
        }

        /// Reads the folders over a few frames under the loading screen, so that it keeps moving and can say what takes so long.
        /// Nothing in here may fail, as the save would then never load.
        internal static IEnumerator ReadyUnderLoader()
        {
            if (items != null) yield break;
            Loader(() => { Hshop.Build.HsBootLoader.Show(); Hshop.Build.HsBootLoader.Booting = true; });
            BeginReady();
            int made = Kept.Made;
            bool told = false;
            Stopwatch slice = Stopwatch.StartNew();
            while (reading && readyAt < pending.Count)
            {
                OneReady();
                // only when textures really are being made; from the next start on they are there
                if (Kept.Made > made)
                {
                    told = true;
                    Loader(() => Hshop.Build.HsBootLoader.Note = Hshop.UI.ViewModels.LocText.Pick("Preparing your custom items. The next start will be faster", "カスタムアイテムを準備しています。次回の起動は速くなります") + $" ({readyAt}/{pending.Count})");
                }
                Loader(() => Hshop.Build.HsBootLoader.Progress = Mathf.Max(Hshop.Build.HsBootLoader.Progress, .05f * readyAt / pending.Count));
                if (slice.ElapsedMilliseconds < 30) continue;
                yield return null;
                slice.Restart();
            }
            if (reading) EndReady();
            if (told) Loader(() => Hshop.Build.HsBootLoader.Note = "");
        }
        private static void Loader(Action a) { try { a(); } catch (Exception ex) { Log.LogDebug("Loading screen: " + ex.Message); } }

        internal static bool Off(string dir) => ItemMaker.ItemFolders.Off(dir);

        /// Makes what a folder describes, without telling the game about it.
        internal static object Read(string dir)
        {
            string folder = Path.GetFileName(dir);
            Dictionary<string, object> json = Item.ReadJson(dir);
            string id = json.S("id"), other = Live.FolderOf(id);
            if (other != null && !string.Equals(other, dir, StringComparison.OrdinalIgnoreCase) && Directory.Exists(other)) throw new Exception("'" + ItemMaker.ItemFolders.Under(other).TrimEnd('/') + "/" + Path.GetFileName(other) + "' already uses the ID " + id.Substring("custom-".Length) + ". Give one of them another ID in the Item Maker");
            string format = (json.S("format") ?? "").Trim().ToLowerInvariant();
            if (format == GachaSeries.Format)
            {
                GachaSeries g = GachaSeries.Load(dir, json);
                Log.LogInfo($"{folder}: \"{g.def.en}\" (capsule toys, {g.def.kind}, heat {g.def.heat}, {g.def.price} yen a turn, {g.def.items.Count} prizes)");
                return g;
            }
            if (format == CardSet.Format)
            {
                CardSet c = CardSet.Load(dir, json);
                Log.LogInfo($"{folder}: \"{c.set.en}\" (card set {c.set.code}, {c.set.cards.Count} cards, pack {Hshop.Tcg.TcgCatalogue.PackRetail(c.set)} yen, box {Hshop.Tcg.TcgCatalogue.BoxRetail(c.set)} yen)");
                return c;
            }
            DecorKind kind = DecorKind.Get(format);
            if (kind?.Surface != null)
            {
                Surface s = Surface.Load(dir, json, kind);
                Log.LogInfo($"{folder}: \"{s.finish.nameEn}\" ({kind.Id}, {s.finish.price} yen, one picture covers {s.size.x:F2} x {s.size.y:F2} m)");
                return s;
            }
            if (kind != null)
            {
                Decoration d = Decoration.Load(dir, json, kind);
                Log.LogInfo($"{folder}: \"{d.def.nameEn}\" ({kind.Id}, heat {d.def.heat}, {d.def.price} yen, {d.def.w:F2} x {d.def.h:F2} m)");
                return d;
            }
            Item item = Item.Load(dir, json, GameConfig.Load());
            Log.LogInfo($"{folder}: \"{item.line.titleEn}\" ({ProductFormats.Id(item.line.format)}, heat {item.line.heat}, retail {item.line.retail}, wholesale {item.line.wholesale}, {item.line.samples.Length} pages)");
            return item;
        }

        /// Puts it where the game's lists are filled from.
        internal static void Place(object it)
        {
            if (it is GachaSeries g) g.Keep();
            else if (it is CardSet c) c.Keep();
            else if (it is Surface s) s.Keep();
            else if (it is Decoration d)
            {
                decorations.Add(d);
                DepthConfig.Load().units.Add(new DepthConfig.UnitPrefab { unit = d.def.unit, prefab = d.prefab });
                if (d.picture != null && Live.Pictures != null) Live.Pictures[d.def.id] = d.picture;
                // Cutouts go into the game's own list of them, from which it makes the furniture entries itself.
                if (d.standee != null) StandeeCatalog.Override(StandeeCatalog.All.Where(s => s.id != d.standee.id).Concat(new[] { d.standee }).ToList());
            }
            else if (it is Item item)
            {
                items.Add(item);
                // Pillow covers are two products to the game: the cover itself (display stands) and "<id>_pack", its box.
                if (item.pillow == null) return;
                GameConfig cfg = GameConfig.Load();
                cfg.productCatalog.products.Add(item.pillow);
                cfg.productCatalog.products.Add(item.data);
            }
        }

        private static void AfterFurniture(FurnitureCatalog __result)
        {
            foreach (Decoration d in decorations)
            {
                FurnitureDef own = __result.Get(d.def.id);
                if (own == null) __result.defs.Add(d.def);
                else if (d.standee != null) { own.level = 1; own.descriptionEn = d.def.descriptionEn; own.descriptionJa = d.def.descriptionJa; }
            }
        }

        private static void Extend(Catalogue cat)
        {
            Live.Forget();
            Ready();
            int added = 0;
            foreach (Item item in items)
            {
                if (cat.Has(item.line.id))
                {
                    Log.LogWarning(item.folder + ": id '" + item.line.id + "' is already taken, skipped");
                    continue;
                }
                cat.Add(item.line);
                if (item.pillow == null) ShopWorld.Extra[item.line.id] = item.data;
                added++;
            }
            if (added > 0) cat.Source += " + " + added + " custom items";
            Log.LogInfo($"{added} custom product(s) in the catalogue, {decorations.Count} decoration(s), {Surface.all.Count} floor(s) and wallpaper(s), {GachaSeries.Count} capsule toy series, {CardSet.Count} card set(s)");
        }
    }

    internal class Item
    {
        public string folder;
        public CatalogueItem line;
        public ProductData data;
        public ProductData pillow;   // dakimakura only

        private static readonly string[] ImageTypes = { ".png", ".jpg", ".jpeg" };

        public static Dictionary<string, object> ReadJson(string dir)
        {
            string folder = Path.GetFileName(dir);
            string jsonPath = Path.Combine(dir, "item.json");
            if (!File.Exists(jsonPath)) throw new Exception("there is no item.json");
            Dictionary<string, object> json;
            try { json = MiniJson.ParseObject(File.ReadAllText(jsonPath)); }
            catch (Exception ex) { throw new Exception("item.json is not valid JSON (" + ex.Message + ")"); }

            // Always prefixed: a custom id can never collide with one of the game's, or with its save migrations.
            string id = json.Has("id") ? json["id"].ToString() : folder;
            id = Regex.Replace(id.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (id.Length == 0) throw new Exception("the id needs at least one letter a-z or digit (add \"id\" to item.json)");
            json["id"] = "custom-" + id;
            return json;
        }

        public static Item Load(string dir, Dictionary<string, object> json, GameConfig cfg)
        {
            string folder = Path.GetFileName(dir);
            // To the game a keychain is goods with its own model.
            string asked = (json.S("format") ?? "").Trim().ToLowerInvariant();
            bool keychain = asked == Charm.Id || asked == "goods" && (json.S("model_from") ?? "").StartsWith("goods_key");   // the second is how they were made before version 1.2
            bool stand = asked == Stand.Id || asked == "stand";   // shelf acrylic stands are goods to the game
            if (keychain || stand) json["format"] = "goods";
            if (!ProductFormats.TryParse(json.S("format"), out ProductFormat format))
                throw new Exception("unknown or missing \"format\". Use doujin, manga, magazine, dvd, game, goods, keychain, acrylic_stand, tapestry, dakimakura, figure, figure_loose, or for decorations poster_framed, poster, poster_hanging, cutout, floor_sticker, prop, floor or wallpaper, for capsule toys gacha, for cards card_set");
            if (format == ProductFormat.TcgPack || format == ProductFormat.TcgBox || format == ProductFormat.TcgSingle)
                throw new Exception("packs, boxes and single cards come with a whole set. Use \"card_set\"");

            string coverPath = FindImage(dir, "cover") ?? throw new Exception("there is no cover.png or cover.jpg");

            CatalogueItem line = CatalogueLoader.FromJson(json);
            if (!json.Has("title") && !json.Has("title_en")) line.titleEn = folder;
            line.cover = Path.GetFileName(coverPath);
            line.tags = new[] { ProductFormats.Id(line.format), "tier" + line.heat }.Concat(line.tags).Distinct().ToArray();
            if (line.heat == 0 && line.appeal.Count == 0) line.appeal = CatalogueLoader.AllAgesAppeal(line.id);
            line.samples = Pages(Path.Combine(dir, "pages"));
            line.samplesEn = Pages(Path.Combine(dir, "pages_en"));
            if (line.samples.Length == 0) line.samples = line.samplesEn;

            ProductData data = ScriptableObject.CreateInstance<ProductData>();
            data.hideFlags = HideFlags.HideAndDontSave;
            data.name = data.id = line.id;
            data.title = line.titleEn;
            data.titleJp = line.titleJa;
            Titles.Know(line.titleEn, line.titleJa); Titles.Bare.Remove(line.id);
            data.circle = line.circle;
            data.circleJp = line.circleJa;
            data.format = line.format;
            data.heat = line.heat;
            data.price = line.retail;

            string like = json.S("model_from"), model = line.format == ProductFormat.FigureLoose ? Models.Find(dir) : null;
            if (model != null) data.prefab = Models.Figure(model, json);
            else if (!string.IsNullOrEmpty(like))
            {
                ProductData source = cfg.productCatalog.products.Find(p => p != null && p.id == like);
                if (source == null) throw new Exception("model_from: the game has no product '" + like + "'");
                if (source.format != line.format)
                    throw new Exception($"model_from: '{like}' is a {ProductFormats.Id(source.format)}, this item is a {ProductFormats.Id(line.format)}");
                data.prefab = source.prefab;
                data.packaging = source.packaging;
            }

            if (keychain)
            {
                Keychain.Make(data, line, dir, coverPath, cfg);
                if (FindImage(dir, "skin") is string own) data.skin = Art.Finish(Art.Load(own), line.id + "_skin");
                return new Item { folder = folder, line = line, data = data };
            }
            if (stand)
            {
                Stand.Make(data, line, dir, coverPath, cfg);
                return new Item { folder = folder, line = line, data = data };
            }
            bool pillow = line.format == ProductFormat.Dakimakura || line.format == ProductFormat.DakimakuraPack;   // both know the whole pillow
            string skinPath = FindImage(dir, "skin");
            if (skinPath == null) Titles.Bare.Add(line.id);
            byte[] note = null;
            Texture2D[] looks = Kept.Get(dir, "product", new[] { coverPath, skinPath, FindImage(dir, "back"), FindImage(dir, "spine") }, ref note, () =>
            {
            Texture2D cover = Art.OnWhite(Art.Load(coverPath)), box = null, skin = null;
            // Its box has a picture of its own, else the upper part of the pillow: the middle would leave the head out.
            if (pillow && FindImage(dir, "spine") is string front) box = Art.OnWhite(Art.Load(front));
            if (box != null && box.width < box.height * .3f) { Object.Destroy(box); box = null; }   // the spine of a book it was before
            if (pillow && box == null) box = Art.Upper(cover, ProductFormats.FrontAspect(ProductFormat.DakimakuraPack));
            if (skinPath != null)
            {
                skin = Art.Finish(Art.Load(skinPath), line.id + "_skin");
            }
            else
            {
                Product prefab = data.prefab != null ? data.prefab.GetComponent<Product>() : null;
                if (prefab == null) prefab = cfg.ProductPrefab(line.format);
                if (prefab != null) skin = Art.BuildSkin(prefab, line, box ?? cover, FindImage(dir, "back"), pillow ? null : FindImage(dir, "spine"), line.format == ProductFormat.Goods && !string.IsNullOrEmpty(like) ? ItemMaker.Pic.Load(coverPath) : null);
            }
            // Goods come in many shapes, so nothing is cut off those.
            cover = Art.Finish(cover, line.id, pillow ? Art.Tall : skin != null ? Art.Cover : Art.Most,
                line.format == ProductFormat.Goods ? 0f : ProductFormats.FrontAspect(pillow ? ProductFormat.Dakimakura : line.format));
            if (line.format == ProductFormat.DakimakuraPack) box = Art.Finish(box, line.id + "_box", Art.Cover, ProductFormats.FrontAspect(ProductFormat.DakimakuraPack));
            else if (box != null) { Object.Destroy(box); box = null; }
            return new[] { skin, cover, box };
            });
            data.skin = looks[0]; data.cover = looks[1];
            var item = new Item { folder = folder, line = line, data = data };
            if (line.format == ProductFormat.DakimakuraPack)
            {
                item.pillow = Object.Instantiate(data);
                item.pillow.hideFlags = HideFlags.HideAndDontSave;
                item.pillow.name = line.id;
                item.pillow.format = ProductFormat.Dakimakura;
                item.pillow.skin = null;
                data.cover = looks[2];
                data.name = data.id = line.id + "_pack";
            }
            return item;
        }

        internal static string FindImage(string dir, string name)
        {
            return ImageTypes.Select(ext => Path.Combine(dir, name + ext)).FirstOrDefault(File.Exists);
        }

        private static string[] Pages(string dir)
        {
            if (!Directory.Exists(dir)) return Array.Empty<string>();
            return Directory.GetFiles(dir)
                .Where(f => ImageTypes.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .Where(f => !Path.GetFileNameWithoutExtension(f).EndsWith("_mosaic", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => Regex.Replace(Path.GetFileName(f), "[0-9]+", m => m.Value.PadLeft(8, '0')), StringComparer.OrdinalIgnoreCase)
                .Select(f => f.Replace('\\', '/'))
                .ToArray();
        }
    }
}
