using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Hshop;
using Hshop.Game;
using Hshop.Game.Depth;
using Hshop.Game.Gacha;
using Hshop.Tcg;
using Hshop.UI.ViewModels;
using Hshop.UI.ViewModels.Depth;
using Hshop.UI.ViewModels.Mocks;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Adds, changes and withdraws items while a game is running.
    /// The game keeps references to its list entries everywhere, so a changed item is copied into the object that is already known.
    /// A withdrawn item can no longer be bought, but what the shop still has of it stays until the save is loaded the next time.
    internal static class Live
    {
        private class Known { public string dir; public object what; public int day; public ItemMaker.SaleEvents events; }
        private static readonly Dictionary<string, Known> known = new Dictionary<string, Known>();   // by the id in item.json
        private static readonly Dictionary<string, DateTime> seen = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);   // folder -> when its item.json was written
        private static readonly HashSet<string> gone = new HashSet<string>();   // furniture and capsule toys that were withdrawn
        private static readonly List<Action> later = new List<Action>();        // to do before the game builds its lists again

        internal static readonly Dictionary<string, Texture2D> Pictures = AccessTools.Field(typeof(DepthHub), "pictures")?.GetValue(null) as Dictionary<string, Texture2D>;

        public static void Patch(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(CatalogueHooks), nameof(CatalogueHooks.Apply)), new HarmonyMethod(typeof(Live), nameof(Forget)));
            h.Patch(AccessTools.Method(typeof(PriceTags), "Make") ?? throw new Exception("PriceTags.Make is missing"), new HarmonyMethod(typeof(Live), nameof(BeforeTag)));
        }

        // ---- "from_day": an item can wait until a day of the save

        private static readonly Dictionary<string, int> days = new Dictionary<string, int>();   // what the game sells it as -> its first day
        private static GameState lastState; private static int lastDay;
        internal static readonly List<CatalogueItem> Waiting = new List<CatalogueItem>();       // goods and cards that are not out yet

        private static ItemMaker.SaleEvents EventsIn(string dir) { try { Dictionary<string, object> j = Item.ReadJson(dir); return ItemMaker.SaleEvents.Read(k => j.TryGetValue(k, out object v) ? v : null); } catch (Exception) { return new ItemMaker.SaleEvents(); } }
        internal static IEnumerable<(string id, string en, string ja)> Toys() => known.Values.Select(k => k.what).OfType<GachaSeries>().Select(g => (g.def.id, g.def.en, g.def.ja));
        private static int DayIn(string dir) { try { return Item.ReadJson(dir).I("from_day"); } catch (Exception) { return 0; } }

        /// Another number whenever items came, went or changed.
        internal static int Version { get; private set; }
        /// Everything custom that can be bought, with the folder it comes from.
        internal static IEnumerable<(string id, string dir)> Sold() => known.Values.SelectMany(k => Ids(k.what).Select(id => (id, k.dir)));
        private static string[] Ids(object what) => what is Item i ? new[] { i.line.id } : what is Decoration d ? new[] { d.def.id } : what is GachaSeries g ? new[] { g.def.id } : what is Surface s ? new[] { s.finish.id } : new[] { TcgCatalogue.PackId(((CardSet)what).set), TcgCatalogue.BoxId(((CardSet)what).set) };

        /// The day it is sold from, when that is still to come; else 0.
        internal static int Early(string id) => id != null && days.TryGetValue(id, out int day) && Game?.state != null && Game.state.Day < day ? day : 0;
        internal static LocText Reason(int day) => LocText.Of("From day " + day, day + "日目から");

        /// Every frame; does something only on a new day or in another save.
        internal static void Tick()
        {
            GameState s = Game?.state;
            if (s == null || s == lastState && s.Day == lastDay) return;
            lastState = s; lastDay = s.Day;
            Refresh();
        }

        /// What is not out yet is not in the game's list of goods, so no customer asks for it. The Custom tab adds it as locked.
        private static void Days()
        {
            Version++;
            days.Clear(); Waiting.Clear(); Buzz.Plans.Clear(); Buzz.Version++;
            foreach (Known k in known.Values.Where(k => k.events != null && k.events.Any))
            {
                CatalogueItem line = (k.what as Item)?.line; int from = k.day;
                if (line != null) Buzz.Plans[line.id] = new Buzz.Plan { Id = line.id, Title = line.titleEn, From = from, Events = k.events };
                else if (k.what is CardSet c) foreach (string id in new[] { TcgCatalogue.PackId(c.set), TcgCatalogue.BoxId(c.set) }) Buzz.Plans[id] = new Buzz.Plan { Id = id, Title = c.set.en, From = from, Events = k.events };
            }
            foreach (Known k in known.Values.Where(k => k.day > 1))
                foreach (string id in k.what is Item i ? new[] { i.line.id } : k.what is Decoration d ? new[] { d.def.id } : k.what is GachaSeries g ? new[] { g.def.id } : k.what is Surface s ? new[] { s.finish.id } : new[] { TcgCatalogue.PackId(((CardSet)k.what).set), TcgCatalogue.BoxId(((CardSet)k.what).set) })
                    days[id] = k.day;
            Catalogue cat = Game?.state?.catalogue;
            if (cat == null) return;
            foreach (string id in days.Keys)
            {
                CatalogueItem line = cat.Get(id);
                if (line == null) continue;
                // What the shop has bought before stays known to the game, it may be on the shelves.
                if (Early(id) > 0 && Game.state.market.Ordered(id) == 0) { cat.Hide(id); Waiting.Add(line); }
                else if (!cat.Items.Contains(line)) cat.Items.Add(line);
            }
        }

        // ---- shelf labels

        /// A new price tag. The game would start it at today's market price; an item from here starts at its own list price.
        private static void BeforeTag(string id)
        {
            GameState s = Game?.state;
            if (s != null && known.Values.Any(k => k.what is Item i && i.line.id == id || k.what is CardSet c && (TcgCatalogue.PackId(c.set) == id || TcgCatalogue.BoxId(c.set) == id))) Price(s, s.Item(id));
        }

        /// The price in the shop follows the list price when that is changed. A price the player set stays until then.
        /// The save remembers which list price it last saw, so this also works for changes made while the game was closed.
        private static void Price(GameState s, CatalogueItem line)
        {
            if (line == null) return;
            var note = new CatalogueItem { id = "customitems_list:" + line.id };
            int list = PriceBook.Clamp(line.retail);
            bool noted = s.prices.HasPrice(note.id), changed = noted && s.prices.Get(note) != list;
            if (changed || !s.prices.HasPrice(line.id)) s.prices.Set(line.id, list);
            if (changed || !noted) s.prices.Set(note.id, list);
        }

        /// Before a game is loaded: withdrawn items are now gone for good.
        internal static void Forget()
        {
            foreach (Action a in later.ToList()) try { a(); } catch (Exception ex) { Plugin.Log.LogError(ex); }
            later.Clear();
            gone.Clear();
        }

        internal static bool Gone(string id) => gone.Contains(id);
        internal static string FolderOf(string id) => known.TryGetValue(id, out Known k) ? k.dir : null;
        internal static void Own(object it, string dir) => known[IdOf(it)] = new Known { dir = dir, what = it, day = DayIn(dir), events = EventsIn(dir) };
        internal static void Seen(string dir) => seen[dir] = Written(dir);
        private static DateTime Written(string dir) { string f = Path.Combine(dir, "item.json"); return File.Exists(f) ? File.GetLastWriteTimeUtc(f) : default; }

        private static string IdOf(object it) => it is Item i ? i.line.id : it is Decoration d ? d.id : it is GachaSeries g ? g.def.id : it is Surface s ? s.finish.id : ((CardSet)it).itemId;

        /// Looks for folders that were added, saved or taken away since, with the desktop program for example.
        public static int Sync()
        {
            if (Plugin.items == null) return 0;
            int changes = 0;
            // An item that left a folder and comes back to it later has to be looked at again.
            foreach (string gone in seen.Keys.Where(d => !Directory.Exists(d)).ToList()) seen.Remove(gone);
            foreach (string dir in ItemMaker.ItemFolders.All())
            {
                if (Plugin.Off(dir) || seen.TryGetValue(dir, out DateTime t) && t == Written(dir)) continue;
                Update(dir); changes++;
            }
            // After the others: a folder that was only moved or renamed has been found again under its new name.
            foreach (Known k in known.Values.ToList())
                if (!Directory.Exists(k.dir) || Plugin.Off(k.dir)) { Withdraw(k.dir); changes++; }
            return changes;
        }

        /// Loads a folder again, or for the first time. Null when it worked, else what is wrong with it; then the game keeps what it had.
        public static string Update(string dir)
        {
            Plugin.Prepare();
            Seen(dir);
            object now;
            try { now = Plugin.Read(dir); }
            catch (Exception ex) { Plugin.Log.LogError(Path.GetFileName(dir) + " was not loaded: " + ex.Message); return ex.Message; }
            try
            {
                foreach (string page in Pages.Keys.Where(p => p != null && Path.GetFullPath(p).StartsWith(Path.GetFullPath(dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).ToList()) Pages.Remove(page);
                string id = IdOf(now);
                known.TryGetValue(id, out Known had);
                // The same folder with another id is another item.
                foreach (string old in known.Where(k => k.Key != id && string.Equals(k.Value.dir, dir, StringComparison.OrdinalIgnoreCase)).Select(k => k.Key).ToList()) { Take(known[old].what); known.Remove(old); }
                if (had != null && had.what.GetType() != now.GetType()) { Take(had.what); had = null; }
                if (now is Item i) Put(i, had?.what as Item);
                else if (now is Decoration d) Put(d, had?.what as Decoration);
                else if (now is GachaSeries g) Put(g, had?.what as GachaSeries);
                else if (now is Surface s) Put(s, had?.what as Surface);
                else Put((CardSet)now, had?.what as CardSet);
                known[id] = new Known { dir = dir, what = now, day = DayIn(dir), events = EventsIn(dir) };
                Refresh();
                return null;
            }
            catch (Exception ex) { Plugin.Log.LogError(ex); return "the game could not take it in (" + ex.Message + "). Load your save again to see it"; }
        }

        /// The folder was deleted or switched off.
        public static void Withdraw(string dir)
        {
            seen.Remove(dir);
            foreach (var kv in known.Where(k => string.Equals(k.Value.dir, dir, StringComparison.OrdinalIgnoreCase)).ToList())
            {
                known.Remove(kv.Key);
                try { Take(kv.Value.what); } catch (Exception ex) { Plugin.Log.LogError(ex); }
                Plugin.Log.LogInfo(Path.GetFileName(dir) + " was withdrawn");
            }
            Refresh();
        }

        private static ShopGame Game => ShopGame.Instance;
        internal static Dictionary<string, Texture2D> Pages => AccessTools.Field(typeof(MockProducts), "texCache")?.GetValue(null) as Dictionary<string, Texture2D> ?? new Dictionary<string, Texture2D>();

        /// Every field of one object into another of the same kind.
        private static void Copy<T>(T from, T to) where T : class
        {
            if (ReferenceEquals(from, to)) return;
            for (Type t = from.GetType(); t != null && t != typeof(object) && t != typeof(Object) && t != typeof(ScriptableObject); t = t.BaseType)
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) f.SetValue(to, f.GetValue(from));
        }

        private static CatalogueItem Line(CatalogueItem line)
        {
            Catalogue cat = Game?.state?.catalogue;
            if (cat == null || line == null) return line;
            CatalogueItem had = cat.Get(line.id);
            if (had == null) { cat.Add(line); return line; }
            Price(Game.state, had);
            Copy(line, had);
            Price(Game.state, had);
            if (!cat.Items.Contains(had)) cat.Items.Add(had);   // it had been withdrawn
            return had;
        }

        // ---- products

        private static void Put(Item now, Item had)
        {
            now.line = Line(now.line);
            if (had == null || (had.pillow == null) != (now.pillow == null))
            {
                if (had != null) Leave(had);
                Plugin.Place(now);
            }
            else
            {
                // Copies on the shelves hold on to the old object, so that is the one that changes.
                Copy(now.data, had.data); had.data.name = now.data.name; now.data = had.data;
                if (now.pillow != null) { Copy(now.pillow, had.pillow); now.pillow = had.pillow; }
                Plugin.items[Plugin.items.IndexOf(had)] = now;
            }
            if (now.pillow == null) ShopWorld.Extra[now.line.id] = now.data;
            ShopWorld w = Game != null ? Game.world : null;
            if (w == null) return;
            if (now.pillow != null && AccessTools.Field(typeof(ShopWorld), "data")?.GetValue(w) is Dictionary<string, ProductData> all)
            {
                all[now.pillow.id] = now.pillow; all[now.data.id] = now.data;
                (AccessTools.Field(typeof(ShopWorld), "packData")?.GetValue(w) as Dictionary<string, ProductData>)?.Remove(now.line.id);
            }
            foreach (Product p in Object.FindObjectsByType<Product>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.data == now.data || now.pillow != null && p.data == now.pillow) p.Apply();
        }

        private static void Leave(Item it)
        {
            Plugin.items.Remove(it);
            if (it.pillow == null) return;
            GameConfig.Load().productCatalog.products.RemoveAll(p => p == it.pillow || p == it.data);
        }

        // ---- decorations

        private static void Put(Decoration now, Decoration had)
        {
            if (had != null) Leave(had);
            Plugin.Place(now);
            gone.Remove(now.def.id);
            DepthGame d = DepthGame.Instance;
            if (d == null || d.catalog == null) return;
            FurnitureDef def = now.def;
            // The game makes the entry of a cutout itself, from its own list.
            if (now.standee != null) def = FurnitureCatalog.Parse(Resources.Load<TextAsset>("hshop_furniture")?.text)?.Get(now.def.id) ?? now.def;
            FurnitureDef own = d.catalog.Get(def.id);
            if (own == null) d.catalog.defs.Add(def); else { Copy(def, own); if (now.standee == null) now.def = own; }
            // Pieces that stand in the shop already get the new look at once; a new size counts from the next load on.
            MeshFilter mesh = now.prefab.GetComponentInChildren<MeshFilter>(true); Renderer look = mesh.GetComponent<Renderer>();
            foreach (DepthFixture f in d.fixtures.all)
            {
                if (f == null || f.def == null || f.def.id != def.id || f.unit == null) continue;
                MeshFilter m = f.unit.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.name.StartsWith("custom_"));
                if (m != null) { m.sharedMesh = mesh.sharedMesh; m.GetComponent<Renderer>().sharedMaterials = look.sharedMaterials; }
            }
        }

        private static void Leave(Decoration it)
        {
            Plugin.decorations.Remove(it);
            DepthConfig.Load().units.RemoveAll(u => u != null && u.unit == it.def.unit);
            Pictures?.Remove(it.def.id);
            if (it.standee != null) StandeeCatalog.Override(StandeeCatalog.All.Where(s => s.id != it.standee.id).ToList());
        }

        // ---- floors and wallpapers

        private static void Put(Surface now, Surface had)
        {
            Surface old = had ?? Surface.all.FirstOrDefault(s => s.finish.id == now.finish.id);
            now.Keep();
            Surface.Wear();
            old?.Destroy();
        }

        // ---- capsule toys

        private static void Put(GachaSeries now, GachaSeries had)
        {
            GachaConfig cfg = GachaConfig.Load();
            if (had != null) Leave(had);
            now.Keep();
            gone.Remove(now.def.id);
            cfg.series.Add(now.art); cfg.figures.AddRange(now.figures);
            GachaSystem s = GachaSystem.Instance;
            if (s == null || s.catalog == null) return;
            GachaSeriesDef own = s.catalog.Get(now.def.id);
            if (own == null) s.catalog.series.Add(now.def); else { Copy(now.def, own); now.def = own; }
            foreach (GachaMachine m in s.Machines)
                if (m.state != null && m.state.series == now.def.id) { m.state.capsules = Math.Min(m.state.capsules, GachaRules.Capacity(now.def)); m.Show(m.state, now.def, cfg); }
        }

        private static void Leave(GachaSeries it)
        {
            GachaConfig cfg = GachaConfig.Load();
            GachaSeries.all.RemoveAll(g => g.def.id == it.def.id);
            cfg.series.RemoveAll(a => a != null && a.id == it.def.id);
            cfg.figures.RemoveAll(f => it.figures.Any(x => x.dir == f.dir));
            // What was cut and coloured from the old pictures.
            GachaToys.ClearCache();
            if (AccessTools.Field(typeof(GachaToys), "texMats")?.GetValue(null) is IDictionary mats)
                foreach (object k in mats.Keys.Cast<object>().Where(k => k.ToString().Contains(it.def.id)).ToList()) mats.Remove(k);
        }

        // ---- cards

        private static void Put(CardSet now, CardSet had)
        {
            if (had != null) { Copy(now.set, had.set); now.set = had.set; }
            now.Keep();
            CardSet.DropDuel(now.set.id);
            foreach (TcgPull p in now.set.AllVersions())   // singles are cards in a holder, made once per card
                if (ShopWorld.Extra.TryGetValue(TcgSingles.Id(p), out ProductData single) && single != null) single.prefab = null;
            TcgGame.RegisterData(now.set);
            TcgSingles.RegisterData(now.set);
            int singles = 0, held = 0;
            foreach (TcgPull p in now.set.AllVersions())
                if (ShopWorld.Extra.TryGetValue(TcgSingles.Id(p), out ProductData d) && d != null) { singles++; if (d.prefab != null) held++; }
            Plugin.Log.LogInfo(now.itemId + ": single card products " + singles + " of " + now.set.AllVersions().Count() + " in the world data, " + held + " with a holder model");
            Catalogue cat = Game?.state?.catalogue;
            if (cat == null) return;
            Line(TcgCatalogue.Pack(now.set));
            Line(TcgCatalogue.Box(now.set));
            foreach (TcgPull p in now.set.AllVersions())
            {
                CatalogueItem line = TcgSingles.Item(now.set, p), own = cat.Get(line.id);
                if (own != null) Copy(line, own); else { cat.Add(line); cat.Hide(line.id); }
            }
        }

        // ---- withdrawing

        private static void Take(object it)
        {
            Catalogue cat = Game?.state?.catalogue;
            if (it is Item i)
            {
                Plugin.items.Remove(i);
                cat?.Hide(i.line.id);
                later.Add(() => { if (known.ContainsKey(i.line.id)) return; Leave(i); ShopWorld.Extra.Remove(i.line.id); });
            }
            else if (it is Decoration d)
            {
                Plugin.decorations.Remove(d);
                gone.Add(d.def.id);
                later.Add(() => { if (!Plugin.decorations.Any(x => x.def.id == d.def.id)) Leave(d); });
            }
            else if (it is GachaSeries g)
            {
                gone.Add(g.def.id);
                later.Add(() => { if (!(known.TryGetValue(g.def.id, out Known k) && k.what is GachaSeries)) Leave(g); });
            }
            else if (it is Surface u)
            {
                u.withdrawn = true;
                later.Add(() => { if (u.withdrawn) Surface.all.Remove(u); });
            }
            else if (it is CardSet c)
            {
                cat?.Hide(TcgCatalogue.PackId(c.set)); cat?.Hide(TcgCatalogue.BoxId(c.set));
                later.Add(() =>
                {
                    if (known.TryGetValue(c.itemId, out Known k) && k.what is CardSet) return;
                    CardSet.Drop(c.set.id);
                    TcgLibrary.Load()?.sets.RemoveAll(a => a != null && a.setId == c.set.id);
                    foreach (string id in ShopWorld.Extra.Keys.Where(x => x.StartsWith("tcg_" + c.set.id + "_") || x.StartsWith("tcgs_" + c.set.id + "_")).ToList()) ShopWorld.Extra.Remove(id);
                });
            }
        }

        /// The shop's pages show their lists anew.
        private static void Refresh()
        {
            Days();
            // The labels on the storage racks are printed with the name and picture, and again only when told to.
            if (StorageLabels.Instance != null && AccessTools.Field(typeof(StorageLabels), "cards")?.GetValue(StorageLabels.Instance) is Dictionary<StorageRack, StorageLabels.Card[]> cards)
                foreach (StorageLabels.Card c in cards.Values.SelectMany(a => a)) if (c != null) AccessTools.Field(typeof(StorageLabels.Card), "key")?.SetValue(c, null);
            if (UiHub.Order is GameUiModels.OrderModel order)
            {
                AccessTools.Field(typeof(GameUiModels.OrderModel), "offers").SetValue(order, null);
                (AccessTools.Field(typeof(GameUiModels.OrderModel), "offersBy").GetValue(order) as IDictionary)?.Clear();
                FieldInfo rev = AccessTools.Field(typeof(GameUiModels.OrderModel), "rev");
                rev.SetValue(order, (int)rev.GetValue(order) + 1);
            }
            if (DepthHub.Pc is DepthModels pc) { pc.Bump(); (AccessTools.Field(typeof(DepthModels), "cache")?.GetValue(pc) as IDictionary)?.Clear(); }
            (Hshop.UI.ViewModels.Gacha.GachaHub.Pc as GachaPcModel)?.Bump();
        }
    }
}
