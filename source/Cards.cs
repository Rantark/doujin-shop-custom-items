using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HarmonyLib;
using Hshop;
using Hshop.Game;
using Hshop.Tcg;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CustomItems
{
    /// Card sets for the game's own card game, each with a booster pack, a booster box and its singles.
    /// Rarities, foils and pack odds are those of the game's first set.
    internal class CardSet
    {
        public const string Format = "card_set";
        private static readonly string[] Order = { "C", "UC", "R", "SR", "UR", "SEC" };

        public TcgSet set;
        public string dir, itemId;
        private string pack, box;
        private bool framed;
        private bool noBox;
        private string backPath;
        private Texture2D backTex;
        private Dictionary<string, string> files = new Dictionary<string, string>();   // card id -> its picture

        internal static readonly List<CardSet> all = new List<CardSet>();
        public static int Count => all.Count;
        private static readonly Dictionary<string, CardSet> owner = new Dictionary<string, CardSet>();
        private static readonly Dictionary<string, TcgLibrary.Entry> shown = new Dictionary<string, TcgLibrary.Entry>();
        private static readonly Dictionary<string, Texture2D> fronts = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> masks = new Dictionary<string, Texture2D>();
        private static readonly Queue<string> wanted = new Queue<string>();

        public static void Patch(Harmony h)
        {
            // Every hook on its own: one whose parameter names do not match the game's method must not take the rest down.
            Watch(h, "TcgSet.LoadShipped", () => h.Patch(AccessTools.Method(typeof(TcgSet), nameof(TcgSet.LoadShipped)), null, new HarmonyMethod(typeof(CardSet), nameof(AfterShipped))));
            Watch(h, "TcgSet.Load", () => h.Patch(AccessTools.Method(typeof(TcgSet), nameof(TcgSet.Load)), new HarmonyMethod(typeof(CardSet), nameof(BeforeLoad))));
            Watch(h, "TcgLibrary.Get", () => h.Patch(AccessTools.Method(typeof(TcgLibrary), nameof(TcgLibrary.Get)), new HarmonyMethod(typeof(CardSet), nameof(BeforeGet))));
            Watch(h, "TcgLibrary.Preload", () => h.Patch(AccessTools.Method(typeof(TcgLibrary), nameof(TcgLibrary.Preload)), new HarmonyMethod(typeof(CardSet), nameof(BeforePreload))));
            Watch(h, "TcgCatalogue.Box", () => h.Patch(AccessTools.Method(typeof(TcgCatalogue), nameof(TcgCatalogue.Box)), new HarmonyMethod(typeof(CardSet), nameof(BeforeBox))));
            // TcgCard.Apply builds its material through the private Make(set, key); MaterialFor() goes through it too.
            Watch(h, "TcgCard.Make", () => h.Patch(AccessTools.Method(typeof(TcgCard), "Make"), null, new HarmonyMethod(typeof(CardSet), nameof(AfterMaterial))));
            Watch(h, "TcgCard.Apply", () => h.Patch(AccessTools.Method(typeof(TcgCard), nameof(TcgCard.Apply)), null, new HarmonyMethod(typeof(CardSet), nameof(AfterApply))));
            // Single card products are copies of a template prefab; both hooks make sure a copy wears its own card.
            Watch(h, "TcgSingles.Template", () => h.Patch(AccessTools.Method(typeof(TcgSingles), "Template"), null, new HarmonyMethod(typeof(CardSet), nameof(AfterTemplate))));
            Watch(h, "Product.OnEnable", () => h.Patch(AccessTools.Method(typeof(Product), "OnEnable"), null, new HarmonyMethod(typeof(CardSet), nameof(AfterProductEnable))));
            // A single card product needs its holder model (ShopWorld.Extra[id].prefab); without it the shop falls back
            // to a placeholder cube, which is a missing shader in this game's URP build (flat magenta, card-holder sized).
            Watch(h, "ShopWorld.SpawnProduct", () => h.Patch(AccessTools.Method(typeof(ShopWorld), nameof(ShopWorld.SpawnProduct)), new HarmonyMethod(typeof(CardSet), nameof(BeforeSpawn))));
        }

        private static void Watch(Harmony h, string what, Action patch)
        {
            try { patch(); }
            catch (Exception ex) { Plugin.Log.LogError("Card sets: " + what + " could not be watched: " + ex.Message); }
        }

        /// A set marked "no_box" sells single packs only: the game's box product is left out.
        /// The argument is bound by position: 1.10.1 calls it `s`, older builds called it `set`.
        private static bool BeforeBox([HarmonyArgument(0)] TcgSet set, ref CatalogueItem __result)
        {
            if (set == null) return true;
            Plugin.Prepare();
            if (!all.Any(s => s.set == set && s.noBox)) return true;
            __result = null;
            return false;
        }

        private static readonly HashSet<string> backLogged = new HashSet<string>();
        private static bool watchedMake, watchedApply;

        /// The set's own card back (back.png in its folder), read once.
        /// _BackMap's alpha channel is the foil-stamped logo mask (the game's own, 1024 x 1024, has 255 on its gold
        /// parts and 0 elsewhere, and its art is stretched 1.396x sideways so the 0..1 face UVs squeeze it back).
        /// A card-aspect picture needs no stretching; one without any transparency must not turn the whole back
        /// into foil, so a uniform alpha becomes 0.
        private static Texture2D Back(CardSet s)
        {
            if (s.backPath == null) return null;
            if (s.backTex != null) return s.backTex;
            try
            {
                Texture2D t = Art.Load(s.backPath);
                Color32[] px = t.GetPixels32();
                bool same = true;
                for (int i = 1; i < px.Length && same; i++) if (px[i].a != px[0].a) same = false;
                if (same) { for (int i = 0; i < px.Length; i++) px[i].a = 0; t.SetPixels32(px); t.Apply(true); }
                s.backTex = Art.Finish(t, "custom_" + s.set.id + "_back");
                Plugin.Log.LogInfo(s.itemId + ": card back texture " + s.backTex.width + " x " + s.backTex.height + (same ? ", no foil mask" : ", alpha kept as foil mask"));
            }
            catch (Exception ex) { Plugin.Log.LogError(Path.GetFileName(s.dir) + ": the card back could not be loaded: " + ex.Message); s.backPath = null; return null; }
            return s.backTex;
        }

        /// Puts the set's own picture on the back of a card material (_BackMap, the sheet's "Card back" map).
        private static void Wear(CardSet s, Material m)
        {
            Texture2D t = Back(s);
            if (m == null || t == null) return;
            m.SetTexture("_BackMap", t);
            if (backLogged.Add(s.set.id)) Plugin.Log.LogInfo(s.itemId + ": card back " + Path.GetFileName(s.backPath) + " on " + m.name);
        }

        /// The material TcgCard.Make builds for every card, also when it comes back from the cache.
        private static void AfterMaterial(TcgSet set, string versionKey, ref Material __result)
        {
            if (!watchedMake) { watchedMake = true; Plugin.Log.LogInfo("Card backs: TcgCard.Make runs (first key " + versionKey + ")"); }
            if (__result == null || versionKey == null || !Mine(versionKey)) return;
            TcgSet.ParseKey(versionKey, out string card, out _);
            Wear(owner[card], __result);
        }

        private static readonly HashSet<string> singleLogged = new HashSet<string>();
        private static bool loggedTemplate;

        /// TcgCard.Apply hands that material to the card's renderer: whatever it got, it wears our back.
        private static void AfterApply(TcgCard __instance)
        {
            if (!watchedApply) { watchedApply = true; Plugin.Log.LogInfo("Card backs: TcgCard.Apply runs (first key " + (__instance != null ? __instance.key : null) + ")"); }
            if (__instance == null || __instance.key == null || !Mine(__instance.key)) return;
            TcgSet.ParseKey(__instance.key, out string card, out _);
            MeshRenderer r = __instance.GetComponent<MeshRenderer>();
            // A single card product is a copy of a template whose renderer still holds the template material.
            if (r != null && (r.sharedMaterial == null || r.sharedMaterial.name == "TcgCard_template"))
            {
                TcgSet s = TcgSet.Load(__instance.setId);
                if (s != null) r.sharedMaterial = TcgCard.MaterialFor(s, __instance.key);
            }
            if (r != null && r.sharedMaterial != null) Wear(owner[card], r.sharedMaterial);
            string single = SingleRoot(__instance);
            if (single != null && singleLogged.Add(__instance.key))
                Plugin.Log.LogInfo("card singles: " + __instance.key + " in " + single + " got " + Seen(r));
        }

        private static string Seen(MeshRenderer r)
        {
            if (r == null) return "no renderer";
            Material m = r.sharedMaterial;
            if (m == null) return "no material";
            string shader = m.shader != null ? m.shader.name : "no shader";
            bool front = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null;
            return m.name + " (" + shader + ", front " + (front ? "set" : "missing") + ")";
        }

        /// The name of the single card product a TcgCard sits in, if any.
        private static string SingleRoot(TcgCard card)
        {
            Transform t = card.transform;
            for (int i = 0; i < 4 && t != null; i++, t = t.parent)
                if (t.name.StartsWith(TcgSingles.Prefix)) return t.name;
            return null;
        }

        /// The single-card template is built with the blank template material and is never shown itself.
        private static void AfterTemplate(GameObject __result)
        {
            if (__result == null || loggedTemplate) return;
            TcgCard card = __result.GetComponentInChildren<TcgCard>(true);
            if (card == null || card.key == null || !card.key.StartsWith("cs")) return;
            loggedTemplate = true;
            MeshRenderer r = card.GetComponent<MeshRenderer>();
            Plugin.Log.LogInfo("card singles: template " + __result.name + " (" + card.key + ") card material " + (r != null && r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
        }

        /// Before the shop spawns a single card product of ours, make sure its holder model exists.
        /// Without ShopWorld.Extra[id].prefab the shop instantiates config.ProductPrefab(TcgSingle), which the game
        /// has no prefab for, so it makes a placeholder cube: a flat magenta box the size of the card holder.
        private static void BeforeSpawn([HarmonyArgument(0)] string id)
        {
            if (id == null || !id.StartsWith(TcgSingles.Prefix)) return;
            string card = id.Substring(TcgSingles.Prefix.Length);
            if (card.EndsWith("_p")) card = card.Substring(0, card.Length - 2);
            if (!owner.TryGetValue(card, out CardSet s)) return;
            ShopWorld.Extra.TryGetValue(id, out ProductData data);
            if (data != null && data.prefab != null) return;
            if (spawnLogged.Add(id))
                Plugin.Log.LogInfo("card singles: " + id + " was about to spawn with " + (data == null ? "no product data" : "no holder model") + "; making the templates");
            TcgSingles.RegisterData(s.set);
            ShopWorld.Extra.TryGetValue(id, out data);
            if (spawnLogged.Count == 1)
                Plugin.Log.LogInfo("card singles: after making the templates " + id + " has " + (data == null ? "no product data" : data.prefab != null ? "holder model " + data.prefab.name : "still no holder model"));
        }

        private static readonly HashSet<string> spawnLogged = new HashSet<string>();

        /// A spawned single is a copy of that template; make sure its card wears its own material, not the blank one.
        private static void AfterProductEnable(Product __instance)
        {
            if (__instance == null || __instance.format != ProductFormat.TcgSingle) return;
            TcgCard card = __instance.GetComponentInChildren<TcgCard>(true);
            if (card == null || card.key == null || !Mine(card.key)) return;
            MeshRenderer r = card.GetComponent<MeshRenderer>();
            if (r == null || (r.sharedMaterial != null && r.sharedMaterial.name != "TcgCard_template")) return;
            card.Apply();
            if (singleLogged.Add(card.key))
                Plugin.Log.LogInfo("card singles: " + card.key + " spawned with the template material, now " + (r.sharedMaterial != null ? r.sharedMaterial.name : "nothing"));
        }

        private static void AfterShipped(ref IEnumerable<TcgSet> __result)
        {
            Plugin.Prepare();
            if (all.Count > 0) __result = __result.Concat(all.Select(s => s.set)).ToList();
        }

        private static bool BeforeLoad(string setId, ref TcgSet __result)
        {
            if (setId == null || setId.StartsWith("yb")) return true;
            Plugin.Prepare();
            CardSet mine = all.Find(s => s.set.id == setId);
            __result = mine?.set;
            return mine == null;
        }

        private static bool BeforeGet(string key, ref TcgLibrary.Entry __result)
        {
            if (key == null || !Mine(key)) return true;
            __result = Show(key);
            return false;
        }

        private static bool BeforePreload(string key)
        {
            if (key == null || !Mine(key)) return true;
            if (!shown.ContainsKey(key) && !wanted.Contains(key)) wanted.Enqueue(key);
            return false;
        }

        /// Once a frame: one of the pictures the game says it will soon need.
        public static void Tick()
        {
            while (wanted.Count > 0)
            {
                string key = wanted.Dequeue();
                if (shown.ContainsKey(key)) continue;
                Show(key);
                return;
            }
        }

        private static bool Mine(string key) => all.Count > 0 && TcgSet.ParseKey(key, out string card, out _) && owner.ContainsKey(card);

        private static TcgLibrary.Entry Show(string key)
        {
            if (shown.TryGetValue(key, out TcgLibrary.Entry e)) return e;
            TcgSet.ParseKey(key, out string card, out bool foil);
            CardSet s = owner[card];
            if (!fronts.TryGetValue(card, out Texture2D front))
            {
                try { front = Art.Finish(Art.OnWhite(Art.Load(s.files[card])), card); }
                catch (Exception ex) { Plugin.Log.LogError(Path.GetFileName(s.dir) + ": card " + card + " has no picture: " + ex.Message); front = Texture2D.whiteTexture; }
                fronts[card] = front;
            }
            TcgCardDef def = s.set.Card(card);
            bool shiny = def.rarity.foil != "none";
            string where = !foil ? (shiny ? (s.framed ? "art" : "all") : "none") : s.framed && !shiny ? "frame" : "all";
            return shown[key] = new TcgLibrary.Entry { key = key, front = front, fx = Mask(where, s.framed) };
        }

        /// Where a card is foil (red), how glossy it is (green) and where its print is raised (blue).
        private static Texture2D Mask(string where, bool framed)
        {
            string name = where + (framed ? "_framed" : "");
            if (masks.TryGetValue(name, out Texture2D t)) return t;
            const int w = 192, h = 268;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + .5f) / w, v = 1f - (y + .5f) / h;   // v from the top
                    bool art = framed && u > .055f && u < .945f && v > .137f && v < .748f, plate = framed && u > .055f && u < .945f && v > .036f && v < .124f;
                    byte foil = where == "all" ? (byte)(art || !framed ? 150 : 255) : where == "art" ? (byte)(art ? 170 : 0) : where == "frame" ? (byte)(art ? 0 : 255) : (byte)0;
                    px[y * w + x] = new Color32(foil, (byte)(art ? 190 : 225), (byte)(plate ? 255 : 0), 255);
                }
            t = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            t.SetPixels32(px);
            t.Apply(true);
            return masks[name] = Art.Finish(t, "custom_fx_" + name);
        }

        public static CardSet Load(string dir, Dictionary<string, object> json)
        {
            string folder = Path.GetFileName(dir), title = json.S("title") ?? json.S("title_en") ?? folder;
            TcgSet like = TcgSet.Load("yb01") ?? throw new Exception("this version of the game has no card game");
            // The game reads the set's id out of card ids, up to the first underscore.
            string id = "cs" + Regex.Replace(json.S("id").Substring("custom-".Length), "[^a-z0-9]", "");
            CardSet had = all.Find(s => s.set.id == id);
            if (had != null && had.itemId != json.S("id")) throw new Exception("another card set has nearly the same ID, so the game could not tell them apart. Give one of them another ID");
            int wave = had?.set.wave ?? all.Select(s => s.set.wave).DefaultIfEmpty(2).Max() + 1;   // the game has two card sets of its own
            var set = new TcgSet
            {
                id = id, en = title, ja = Titles.Know(title, json.S("title_ja") ?? title), wave = wave, code = (json.S("code") ?? "CS" + wave.ToString("00")).ToUpperInvariant(),
                brandEn = like.brandEn, brandJa = like.brandJa, publisherEn = like.publisherEn, publisherJa = like.publisherJa,
                parallelMult = like.parallelMult, cardsPerPack = like.cardsPerPack, packsPerBox = like.packsPerBox, packWholesale = like.packWholesale, packRetail = like.packRetail
            };
            int retail = json.I("retail");
            if (retail > 0) { set.packRetail = Mathf.Clamp(retail, 100, 20000); set.packWholesale = Round10(set.packRetail * .5f); }
            int heat = Mathf.Clamp(json.I("heat"), 1, 5);
            foreach (TcgRarity r in like.rarities)
                set.rarities.Add(new TcgRarity { id = r.id, en = r.en, ja = r.ja, lewd = 0, heat = heat, single = r.single, foilMult = r.foilMult, frame = r.frame, foil = r.foil, index = r.index });
            foreach (var kv in like.parallelFoil) set.parallelFoil[kv.Key] = kv.Value;
            foreach (var kv in like.elements) set.elements[kv.Key] = kv.Value;
            foreach (var kv in like.factions) set.factions[kv.Key] = kv.Value;
            foreach (var kv in like.kinds) set.kinds[kv.Key] = kv.Value;

            var mine = new CardSet { set = set, dir = dir, itemId = json.S("id"), framed = !json.B("finished_cards") };
            mine.noBox = json.B("no_box");
            mine.backPath = Item.FindImage(dir, "back");
            Plugin.Log.LogInfo(mine.itemId + ": card back " + (mine.backPath != null ? Path.GetFileName(mine.backPath) : "none, the game's own"));
            var byId = (Dictionary<string, TcgCardDef>)AccessTools.Field(typeof(TcgSet), "byId").GetValue(set);
            List<object> cards = json.Has("cards") ? json["cards"] as List<object> : null;
            int at = 0;
            foreach (Dictionary<string, object> c in (cards ?? new List<object>()).OfType<Dictionary<string, object>>())
            {
                at++;
                int no = c.Has("no") ? c.I("no") : at;
                string name = c.S("name") ?? "Card " + no;
                try
                {
                    var card = new TcgCardDef { id = id + "_" + no.ToString("000"), no = no, en = name, ja = Titles.Know(name, c.S("name_ja") ?? name), charId = "", kind = "maiden", flavorEn = c.S("flavor") ?? "", value = Math.Max(0, c.I("value")), foilValue = Math.Max(0, c.I("foil_value")) };
                    card.flavorJa = c.S("flavor_ja") ?? card.flavorEn;
                    if (no < 1 || no > 999) throw new Exception("its number has to be from 1 to 999");
                    if (byId.ContainsKey(card.id)) throw new Exception("another card already has number " + no);
                    string rarity = (c.S("rarity") ?? "C").Trim().ToUpperInvariant();
                    card.rarity = set.Rarity(rarity) ?? throw new Exception("unknown rarity '" + rarity + "'. Use C, UC, R, SR, UR or SEC");
                    card.element = (c.S("element") ?? "").Trim().ToLowerInvariant();
                    if (!set.elements.ContainsKey(card.element)) card.element = set.elements.Keys.ElementAt((no - 1) % set.elements.Count);
                    int power = card.rarity.index;
                    card.cost = Mathf.Clamp(c.Has("cost") ? c.I("cost") : new[] { 2, 3, 3, 4, 5, 6 }[power], 0, 6);
                    card.charm = Mathf.Clamp(c.Has("attack") ? c.I("attack") : new[] { 2, 3, 5, 7, 9, 12 }[power], 0, 99);
                    card.allure = Mathf.Clamp(c.Has("health") ? c.I("health") : new[] { 2, 3, 5, 7, 9, 12 }[power], 1, 99);
                    mine.files[card.id] = Files.Picture(dir, c.S("picture"), "cards", no) ?? throw new Exception("its picture is missing, cards/" + no + ".png");
                    set.cards.Add(card);
                    byId[card.id] = card;
                }
                catch (Exception ex) { Plugin.Log.LogError($"{folder}: card {no} \"{name}\" was left out: {ex.Message}"); }
            }
            if (set.cards.Count == 0) throw new Exception("there are no usable \"cards\"");
            set.cards.Sort((a, b) => a.no.CompareTo(b.no));

            // Odds for a rarity the set has no cards of go to the next lower one it has, or else the next higher.
            string[] have = Order.Where(r => set.cards.Any(c => c.rarity.id == r)).ToArray();
            string Near(string r) => have.LastOrDefault(x => Array.IndexOf(Order, x) <= Array.IndexOf(Order, r)) ?? have[0];
            foreach (TcgPackSlot s in like.slots)
            {
                var slot = new TcgPackSlot { name = s.name, count = s.count };
                foreach (var g in s.table.GroupBy(e => (Near(e.rarity), e.parallel))) slot.table.Add(new TcgSlotEntry { rarity = g.Key.Item1, parallel = g.Key.Item2, w = g.Sum(e => e.w) });
                set.slots.Add(slot);
            }
            // With only rare cards a pack would be worth many times its price; singles are then cheaper.
            double worth = set.ExpectedPackValue(), usual = like.ExpectedPackValue() * set.packRetail / like.packRetail;
            if (worth > usual * 1.25) foreach (TcgRarity r in set.rarities) r.single = Math.Max(10, Round10((float)(r.single * usual / worth)));

            string cover = Item.FindImage(dir, "cover");
            mine.pack = Item.FindImage(dir, "pack") ?? cover ?? mine.files[set.cards.OrderByDescending(c => c.rarity.index).First().id];
            mine.box = Item.FindImage(dir, "box") ?? cover ?? mine.pack;
            return mine;
        }

        private static int Round10(float yen) => Mathf.RoundToInt(yen / 10f) * 10;

        /// Makes the set known to the game. An older version of the same set gives way; its cards may still be in use, so only the lists change.
        public void Keep()
        {
            Drop(set.id);
            all.Add(this);
            foreach (string card in files.Keys) owner[card] = this;
            TcgLibrary lib = TcgLibrary.Load();
            if (lib == null) return;
            lib.sets.RemoveAll(a => a != null && a.setId == set.id);
            lib.sets.Add(Prints());
        }

        internal TcgLibrary.SetArt Prints()
        {
            Texture2D front = Art.OnWhite(Art.Load(pack)), wide = Art.OnWhite(Art.Load(box));
            var a = new TcgLibrary.SetArt { setId = set.id, packSkin = Art.PackSheet(front, set.id), boxSkin = Art.BoxSheet(wide, front, set.id) };
            a.packFront = Art.Finish(front, set.id + "_pack");
            a.boxFront = Art.Finish(wide, set.id + "_box");
            return a;
        }

        /// Forgets a set and every picture of it, those on the game's card materials included.
        public static void Drop(string id)
        {
            all.RemoveAll(s => s.set.id == id);
            foreach (string card in owner.Keys.Where(k => k.StartsWith(id + "_")).ToList()) { owner.Remove(card); fronts.Remove(card); }
            foreach (string key in shown.Keys.Where(k => k.StartsWith(id + "_")).ToList()) { shown.Remove(key); TcgCard.Forget(key); }
        }

        /// The game's own copies of the numbers used in duels.
        private static readonly Dictionary<string, Hshop.Tcg.Duel.DuelCard> duel = AccessTools.Field(typeof(TcgDuelCards), "cache")?.GetValue(null) as Dictionary<string, Hshop.Tcg.Duel.DuelCard>;
        public static void DropDuel(string id) { if (duel != null) foreach (string k in duel.Keys.Where(k => k.StartsWith(id + "_")).ToList()) duel.Remove(k); }
    }
}
