using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hshop;
using Hshop.Game;
using Hshop.Game.Depth;
using Hshop.Game.Gacha;
using Hshop.UI;
using Hshop.UI.Depth;
using Hshop.UI.Gacha;
using Hshop.UI.ViewModels;
using Hshop.UI.ViewModels.Depth;
using Hshop.UI.ViewModels.Gacha;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems
{
    /// Everything custom is sold in the game's own store, under a tab of its own next to the game's suppliers. That tab has five
    /// pages, and each is one of the game's order pages (goods, furniture, floors and walls, capsules), which then show custom items only.
    internal static class Store
    {
        public const string App = "order", Goods = "custom_goods", Decor = "custom_decor", Toys = "custom_toys", Rooms = "custom_rooms", Sold = "custom_sales", Site = "custom-goods-market.jp";
        public const string NameEn = "Custom Goods Market";
        private const UiScreen Furniture = (UiScreen)201, Capsules = (UiScreen)211;

        /// The Custom tab is open.
        public static bool On { get; private set; }

        private static readonly (string id, string en, string ja)[] tabs = { (Goods, "Goods and cards", "グッズ・カード"), (Decor, "Decorations", "装飾"), (Rooms, "Floors and walls", "床と壁"), (Toys, "Capsule toys", "カプセルトイ"), (Sold, "Sales", "売上") };
        private static bool sales;   // the page about sales, which lies over the one for decorations

        public static bool Mine(string id) => id != null && (id.StartsWith("custom-") || id.StartsWith("standee_custom-") || id.StartsWith("tcg_cs") || id.StartsWith("tcgs_cs"));

        public static void Patch(Harmony h)
        {
            HarmonyMethod Me(string name) => new HarmonyMethod(typeof(Store), name);
            void Before(Type t, string method, string mine) => h.Patch(AccessTools.Method(t, method) ?? throw new Exception(t.Name + "." + method + " is missing"), Me(mine));
            void After(Type t, string method, string mine) => h.Patch(AccessTools.Method(t, method) ?? throw new Exception(t.Name + "." + method + " is missing"), null, Me(mine));

            barOf = AccessTools.FieldRefAccess<DepthPcScreen, PcAppBar>("bar"); section = AccessTools.FieldRefAccess<DepthPcScreen, string>("section"); furnitureTab = AccessTools.FieldRefAccess<DepthPcScreen, string>("tab");
            dist = AccessTools.FieldRefAccess<OrderScreen, string>("dist");
            offersField = AccessTools.FieldRefAccess<GameUiModels.OrderModel, List<IOffer>>("offers");

            After(typeof(Distributors), nameof(Distributors.Of), nameof(AfterOf));
            After(typeof(Distributors), nameof(Distributors.Name), nameof(AfterName));
            h.Patch(AccessTools.PropertyGetter(typeof(GameUiModels.OrderModel), "Distributors"), null, Me(nameof(AfterDistributors)));
            Before(typeof(OrderScreen), nameof(OrderScreen.SelectDistributor), nameof(BeforeSelect));
            h.Patch(AccessTools.Method(typeof(OrderScreen), "RebuildAll"), Me(nameof(BeforeGoods)), Me(nameof(AfterGoods)));
            h.Patch(AccessTools.Method(typeof(OrderScreen), "BuildFilters"), null, new HarmonyMethod(typeof(OrderFilters), nameof(OrderFilters.AfterBuildFilters)));
            h.Patch(AccessTools.Method(typeof(OrderScreen), "Filtered"), null, new HarmonyMethod(typeof(OrderFilters), nameof(OrderFilters.AfterFiltered)));
            fit = AccessTools.Method(typeof(OrderScreen), "FitTabs"); orderTabs = AccessTools.FieldRefAccess<OrderScreen, VisualElement>("tabs");
            After(typeof(OrderScreen), nameof(OrderScreen.ShowUpgrades), nameof(AfterShow));
            After(typeof(OrderScreen), "Url", nameof(AfterUrl));
            Before(typeof(DepthPcScreen), "Refresh", nameof(BeforeFurniture));
            After(typeof(DepthPcScreen), "Refresh", nameof(AfterFurniture));
            After(typeof(DepthPcScreen), "InSection", nameof(AfterInSection));
            h.Patch(AccessTools.PropertyGetter(typeof(GachaPcModel), "Series"), null, Me(nameof(AfterSeries)));
            h.Patch(AccessTools.Method(typeof(GachaPcScreen), "Refresh"), Me(nameof(BeforeCapsules)), Me(nameof(AfterCapsules)));
            After(typeof(PcApps), nameof(PcApps.SiteUrl), nameof(AfterSite));
            After(typeof(PcApps), nameof(PcApps.GoHome), nameof(Closed));
            After(typeof(PcApps), nameof(PcApps.ClearCurrent), nameof(Closed));
            Before(typeof(PcAppBar), nameof(PcAppBar.SetApp), nameof(BeforeBar));
            Before(typeof(PcDesktopScreen), "Launch", nameof(Launched));

            // things that are sold from a later day on
            Type model = typeof(GameUiModels.OrderModel);
            selected = AccessTools.FieldRefAccess<OrderScreen, IOffer>("selected");
            h.Patch(AccessTools.Method(model, "GetOffers"), Me(nameof(BeforeOffers)), Me(nameof(AfterOffers)), finalizer: Me(nameof(OffersDone)));
            h.Patch(AccessTools.Method(typeof(OrderScreen), "MakeCard"), Me(nameof(BeforeCard)), finalizer: Me(nameof(Asked)));
            h.Patch(AccessTools.Method(typeof(OrderScreen), "RefreshDetail"), Me(nameof(BeforeDetail)), finalizer: Me(nameof(Asked)));
            h.Patch(AccessTools.PropertyGetter(model, "MaxHeatAllowed"), null, Me(nameof(AfterMaxHeat)));
            After(model, "HeatLockedReason", nameof(AfterReason));
            Before(model, "SetCartQty", nameof(BeforeCart));
            h.Patch(typeof(OrderBook).GetMethods().Where(m => m.Name == "Validate").OrderByDescending(m => m.GetParameters().Length).First(), null, Me(nameof(AfterValidate)));
            h.Patch(AccessTools.PropertyGetter(typeof(DepthModels), "Offers"), null, Me(nameof(AfterFurnitureOffers)));
            h.Patch(typeof(FurnitureShop).GetMethods().Where(m => m.Name == "BuyNow").OrderByDescending(m => m.GetParameters().Length).First(), Me(nameof(BeforeBuy)));
            Before(typeof(GachaSystem), "Order", nameof(BeforeCarton));

        }

        private static void Closed() => On = false;
        // Custom things are in the game's own apps too, so what was saved while the game runs is loaded whichever of them is opened.
        private static void Launched() { On = false; Live.Sync(); }

        /// From the editor to the page an item is on.
        public static void Leave(HsScreen from, IUiNavigator nav, string tab)
        {
            bool surf = tab == Rooms && ModConfig.ShowSurfacesInInterior.Value;
            HsSfx.Tab(); Show(tab); if (On || surf) nav.Close(from.Id);
        }

        /// Turns to one of the tab's pages.
        public static void Show(string tab)
        {
            IUiNavigator nav = UiHub.Nav;
            if (tab == Rooms && ModConfig.ShowSurfacesInInterior.Value)
            {
                // custom walls and floors live in the game's own Interior app
                if (DepthHub.Pc == null) { HsSfx.Error(); return; }
                On = false; sales = false;
                PcApps.Opened("interior");
                foreach (UiScreen s in new[] { UiScreen.OrderPc, Furniture, Capsules }) if (nav.IsOpen(s)) nav.Close(s);
                Live.Sync();
                DepthHub.PcTab = "interior"; DepthHub.PcSection = null;
                nav.Open(Furniture);
                return;
            }
            if (tab == Toys && (GachaHub.Pc == null || !GachaHub.InstallOn(nav)) || (tab == Decor || tab == Rooms || tab == Sold) && DepthHub.Pc == null) { HsSfx.Error(); return; }
            On = true; sales = tab == Sold;
            PcApps.Opened(App);
            UiScreen to = tab == Goods ? UiScreen.OrderPc : tab == Toys ? Capsules : Furniture;
            foreach (UiScreen s in new[] { UiScreen.OrderPc, Furniture, Capsules }) if (s != to && nav.IsOpen(s)) nav.Close(s);
            if (to == Furniture)
            {
                Live.Sync();
                DepthHub.PcTab = tab == Rooms ? "interior" : "furniture"; DepthHub.PcSection = tab == Rooms ? null : Decor;
                // Decorations and floors are pages of the same screen, which only looks at these when it opens. When it is open it notices the next moment.
                if (nav.IsOpen(Furniture) && (nav as HsUIRoot)?.GetScreen(Furniture) is DepthPcScreen page) { furnitureTab(page) = DepthHub.PcTab; if (tab == Rooms) page.InteriorSelect(null, null); else { AfterFurniture(page); barOf(page)?.SetBrowser(PcApps.SiteUrl("furniture", "")); } }
            }
            nav.Open(to);
            if (tab == Goods) Supplier(Goods);
        }

        /// Turns to one of the suppliers in the game's store; Goods is the Custom tab.
        private static void Supplier(string id)
        {
            IUiNavigator nav = UiHub.Nav;
            foreach (UiScreen s in new[] { Furniture, Capsules }) if (nav.IsOpen(s)) nav.Close(s);
            PcApps.Opened(App);
            if (!nav.IsOpen(UiScreen.OrderPc)) nav.Open(UiScreen.OrderPc);
            if (!((nav as HsUIRoot)?.GetScreen(UiScreen.OrderPc) is OrderScreen page)) return;
            page.ShowUpgrades(false);
            page.SelectDistributor(id);
        }

        // ---- not out yet: shown with the day it comes, and not for sale

        private static AccessTools.FieldRef<OrderScreen, IOffer> selected;
        private static int asked;   // the day the card that is being drawn has to wait for
        private static string IdOf(IOffer o) => (o as GameUiModels.Offer)?.Id;
        private static string Sorry(string title, int day) => title + ": sold from day " + day;

        private static AccessTools.FieldRef<GameUiModels.OrderModel, List<IOffer>> offersField;

        private static void BeforeOffers(GameUiModels.OrderModel __instance, out List<CatalogueItem> __state)
        {
            List<CatalogueItem> all = ShopGame.Instance?.state?.catalogue?.Items;
            __state = all == null ? null : Live.Waiting.Where(i => !all.Contains(i)).ToList();
            if (all != null) all.AddRange(__state);
        }
        private static void AfterOffers(GameUiModels.OrderModel __instance, string distributorId, ref IReadOnlyList<IOffer> __result)
        {
            if (string.IsNullOrEmpty(distributorId)) return;
            if (distributorId == Goods)
            {
                if (Packs.Chosen.Length > 0) __result = __result.Where(o => Packs.Shows(IdOf(o))).ToList();
                return;
            }
            if (!ModConfig.MergeItemsInBaseTabs.Value) return;
            GameState st = ShopGame.Instance?.state;
            if (st == null || !Distributors.Open(distributorId, st.shopLevel)) return;
            List<IOffer> all = offersField(__instance);
            if (all == null) return;
            var extra = new List<IOffer>();
            foreach (IOffer o in all)
            {
                string id = IdOf(o);
                if (!Mine(id) || __result.Contains(o)) continue;
                CatalogueItem item = st.Item(id);
                if (item != null && BaseOf(item) == distributorId) extra.Add(o);
            }
            if (extra.Count > 0) __result = __result.Concat(extra).ToList();
        }
        private static string BaseOf(CatalogueItem i)
        {
            if (i == null) return "nekomata";
            if (i.format == ProductFormat.TcgPack || i.format == ProductFormat.TcgBox || i.format == ProductFormat.TcgSingle) return "nekomata";
            if (i.limited) return "ura_route";
            switch (i.format)
            {
                case ProductFormat.Figure:
                case ProductFormat.Dakimakura:
                case ProductFormat.Tapestry:
                case ProductFormat.FigureLoose:
                case ProductFormat.DakimakuraPack:
                    return "kurofune";
                case ProductFormat.Dvd:
                case ProductFormat.Game:
                    return i.heat < 3 ? "nekomata" : "sanji_direct";
                default:
                    return "nekomata";
            }
        }
        private static void OffersDone(List<CatalogueItem> __state)
        {
            List<CatalogueItem> all = ShopGame.Instance?.state?.catalogue?.Items;
            if (__state != null && all != null) foreach (CatalogueItem i in __state) all.Remove(i);
        }

        // A card or the panel beside it can only be locked for its rating, so while a waiting item is drawn no rating is allowed.
        private static void BeforeCard(IOffer o) => asked = Live.Early(IdOf(o));
        private static void BeforeDetail(OrderScreen __instance) => asked = Live.Early(IdOf(selected(__instance)));
        private static void Asked() => asked = 0;
        private static void AfterMaxHeat(ref int __result) { if (asked > 0) __result = -1; }
        private static void AfterReason(ref LocText __result) { if (asked > 0) __result = Live.Reason(asked); }
        private static bool BeforeCart(IOffer offer, int qty) => qty <= 0 || Live.Early(IdOf(offer)) == 0;

        private static void AfterValidate(Cart cart, Catalogue cat, ref string __result)
        {
            if (__result != null || cart == null) return;
            OrderLine l = cart.lines.FirstOrDefault(x => x.qty > 0 && Live.Early(x.id) > 0);
            if (l != null) __result = Sorry(cat.Get(l.id)?.Title, Live.Early(l.id));
        }

        private static void AfterFurnitureOffers(ref IReadOnlyList<FurnitureOffer> __result)
        {
            if (!__result.Any(o => Live.Early(o.Id) > 0)) return;
            __result = __result.Select(o => { int day = Live.Early(o.Id); if (day > 0) { o.Locked = true; o.LockedReason = Live.Reason(day); } return o; }).ToList();
        }

        private static bool BeforeBuy(FurnitureDef def, ref string error, ref FixtureRecord __result)
        {
            int day = Live.Early(def?.id);
            if (day == 0) return true;
            error = Sorry(def.nameEn, day); __result = null;
            return false;
        }

        private static bool BeforeCarton(string series, ref string __result)
        {
            int day = Live.Early(series);
            if (day > 0) __result = Live.Reason(day).En;
            return day == 0;
        }

        // ---- goods and cards

        private static void AfterOf(CatalogueItem i, ref string __result) { if (i != null && Mine(i.id)) __result = Goods; }

        private static void AfterName(string id, ref string __result) { if (id == Goods) __result = NameEn; }

        private static void AfterDistributors(ref IReadOnlyList<Distributor> __result)
        {
            if (!ModConfig.ShowCustomTab.Value && !On) return;
            __result = __result.Append(new Distributor { Id = Goods, Name = LocText.Of("Custom", "カスタム"), Blurb = LocText.Empty, Unlocked = true, LockedReason = LocText.Empty }).ToList();
        }

        // What Custom Item Maker saved while the game runs is loaded when the tab is opened.
        private static void BeforeSelect(string id) { if (id == Goods || ModConfig.MergeItemsInBaseTabs.Value) Live.Sync(); }

        private static AccessTools.FieldRef<OrderScreen, string> dist;
        private static void AfterShow(OrderScreen __instance, bool on) { if (!on && dist(__instance) == Goods) Live.Sync(); }

        private static void BeforeGoods(OrderScreen __instance) => On = dist(__instance) == Goods;
        private static void AfterGoods(OrderScreen __instance) => Pages(__instance.Root, "pc-addressbar", On ? Goods : null);

        private static void AfterUrl(ref string __result)
        {
            int at = __result.IndexOf(".jp");
            if (On && at >= 0) __result = Site + __result.Substring(at + 3);
        }

        // ---- decorations

        private static AccessTools.FieldRef<DepthPcScreen, string> section, furnitureTab; private static AccessTools.FieldRef<DepthPcScreen, PcAppBar> barOf;

        private static bool BeforeFurniture(DepthPcScreen __instance)
        {
            ref string s = ref section(__instance);
            if (!On) { Undress(__instance.Root); if (s == Decor || s == Goods || s == Toys) s = "decor"; return true; }
            if (furnitureTab(__instance) == "interior") return true;
            if (s == Goods || s == Toys)
            {
                string to = s;
                s = Decor;
                Show(to);
                return false;
            }
            s = Decor;
            return true;
        }

        private static void RefreshDepth(DepthPcScreen s) => AccessTools.Method(typeof(DepthPcScreen), "Refresh").Invoke(s, new object[] { false });
        private static void RefreshGacha(GachaPcScreen s) => AccessTools.Method(typeof(GachaPcScreen), "Refresh").Invoke(s, null);

        private static Label ListToggle(string text, bool on, Action<bool> changed)
        {
            Label label = UiKit.Chip(text, on);
            label.RegisterCallback<ClickEvent>(e =>
            {
                e.StopPropagation();
                HsSfx.Tab();
                bool now = !label.ClassListContains("chip--on");
                label.EnableInClassList("chip--on", now);
                changed(now);
            });
            return label;
        }

        private static void InjectListToggles(HsScreen screen, string name, bool decor, Action refresh)
        {
            VisualElement main = screen.Root?.Q("body")?.Q(null, "dp-main");
            if (main == null) return;
            main.Q(name)?.RemoveFromHierarchy();
            VisualElement row = UiKit.Div("row");
            row.name = name;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 6;
            row.style.marginBottom = 10;
            row.Add(ListToggle(LocText.Pick("Vanilla", "通常"), decor ? decorVanilla : gachaVanilla, v =>
            {
                if (decor) decorVanilla = v; else gachaVanilla = v;
                screen.Root.schedule.Execute(refresh);
            }));
            row.Add(ListToggle(LocText.Pick("Custom", "カスタム"), decor ? decorCustom : gachaCustom, v =>
            {
                if (decor) decorCustom = v; else gachaCustom = v;
                screen.Root.schedule.Execute(refresh);
            }));
            int at = main.childCount;
            for (int i = 0; i < main.childCount; i++)
            {
                VisualElement c = main[i];
                if (c is ScrollView || c.Q(null, "dp-grid") != null) { at = i; break; }
            }
            main.Insert(at, row);
        }

        private static void AfterFurniture(DepthPcScreen __instance)
        {
            if (!On)
            {
                if (ModConfig.ShowDecorInFurniture.Value && furnitureTab(__instance) == "furniture" && section(__instance) == "decor")
                    InjectListToggles(__instance, "custom-decor-toggles", true, () => RefreshDepth(__instance));
                return;
            }
            bool rooms = furnitureTab(__instance) == "interior";
            Sales.Show(__instance.Root.Q("body"), __instance.Root.Q("footer"), sales && !rooms);
            VisualElement sections = __instance.Root.Q("body")?.Q(null, "dp-chips");
            if (sections != null && !rooms) sections.style.display = DisplayStyle.None;
            Dress(__instance.Root);
            Tabs(__instance.Root.Q("tabs"));
            Pages(__instance.Root, "pc-browserbar", rooms ? Rooms : sales ? Sold : Decor);
            if (rooms && __instance.Root.Q("body")?.Q<Label>(null, "fo__owned") is Label seller) seller.text = LocText.Pick("Your own. Buy one once and it is yours for every room.", "自作の内装材。一度買えばどの部屋にも使えます。");
            if (sales && !rooms) return;
            if (rooms ? !Surface.all.Any(s => !s.withdrawn && Packs.Shows(s.finish.id)) : __instance.Root.Q(null, "dp-grid")?.childCount == 0) Empty(__instance);
        }

        private static readonly Dictionary<string, StyleSheet> sheets = new Dictionary<string, StyleSheet>();
        private static StyleSheet Sheet(string name) => sheets.TryGetValue(name, out StyleSheet s) && s != null ? s : sheets[name] = Resources.Load<StyleSheet>("HsUI/Styles/" + name);
        private static void Wear(VisualElement e, params string[] names) { foreach (string n in names) { StyleSheet s = Sheet(n); if (s != null && !e.styleSheets.Contains(s)) e.styleSheets.Add(s); } }

        /// The row with the tab's pages, under the address on each of them. Null takes it away.
        private static void Pages(VisualElement root, string under, string current)
        {
            VisualElement row = root.Q("custom-pages"), address = root.Q(null, under);
            if (current == null || address?.parent == null) { row?.RemoveFromHierarchy(); return; }
            string made = LocText.Pick("en", "ja") + current + (current == Sold ? "" : Packs.State);
            if (row != null && row.userData as string == made && row.parent == address.parent) return;    // a click on it is not lost when the page is drawn again
            row?.RemoveFromHierarchy();
            row = UiKit.Div("row", "dp-chips"); row.name = "custom-pages"; row.userData = made; Wear(row, "DepthPc");
            row.style.flexShrink = 0; row.style.marginTop = 8; row.style.marginBottom = 0; row.style.marginLeft = row.style.marginRight = 13;
            foreach (var t in tabs)
            {
                if (t.id == Rooms && ModConfig.ShowSurfacesInInterior.Value) continue;
                VisualElement tab = UiKit.Div("dp-tab");
                tab.Add(UiKit.L(LocText.Pick(t.en, t.ja), "dp-tab__name", "f-bold"));
                tab.EnableInClassList("dp-tab--on", t.id == current);
                if (t.id != current) tab.RegisterCallback<ClickEvent>(_ => { HsSfx.Tab(); Show(t.id); });
                row.Add(tab);
            }
            if (current != Sold && current != Goods) Packs.Button(row, () => Again(current));
            address.parent.Insert(address.parent.IndexOf(address) + 1, row);
        }
        /// The open page once more, after another pack was chosen.
        private static void Again(string tab)
        {
            var root = UiHub.Nav as HsUIRoot;
            if (tab == Goods) (root?.GetScreen(UiScreen.OrderPc) as OrderScreen)?.SelectDistributor(Goods);
            else if (tab == Toys) { if (root?.GetScreen(Capsules) is GachaPcScreen toys) AccessTools.Method(typeof(GachaPcScreen), "Refresh").Invoke(toys, null); }
            else if (root?.GetScreen(Furniture) is DepthPcScreen page) AccessTools.Method(typeof(DepthPcScreen), "Refresh").Invoke(page, new object[] { false });
        }

        private static System.Reflection.MethodInfo fit;
        private static AccessTools.FieldRef<OrderScreen, VisualElement> orderTabs;

        /// The suppliers' tabs of the game's store, on a page that has other tabs of its own.
        private static void Tabs(VisualElement bar)
        {
            if (bar == null || UiHub.Order == null) return;
            IReadOnlyList<Distributor> all = UiHub.Order.Distributors;
            string made = string.Join("|", all.Select(d => d.Id + d.Unlocked)) + LocText.Pick("en", "ja");
            if (bar.childCount == all.Count && bar[0].userData as string == made) return;
            bar.Clear(); Wear(bar, "Order", "OrderSort");
            bar.UnregisterCallback<GeometryChangedEvent>(FitTabs); bar.RegisterCallback<GeometryChangedEvent>(FitTabs);
            foreach (Distributor d in all)
            {
                VisualElement tab = UiKit.Div("pc-tab"); tab.userData = made;
                tab.Add(UiKit.L(Loc.Resolve(d.Name), "pc-tab__name", "f-bold"));
                if (!d.Unlocked) { tab.AddToClassList("pc-tab--locked"); var icon = new HsIcon("lock"); icon.AddToClassList("pc-tab__lock"); tab.Add(icon); }
                tab.EnableInClassList("pc-tab--on", d.Id == Goods);
                string id = d.Id;
                if (id != Goods) tab.RegisterCallback<ClickEvent>(_ => { HsSfx.Tab(); Supplier(id); });
                tab.RegisterCallback<GeometryChangedEvent>(FitTabs);
                bar.Add(tab);
            }
        }

        /// The game makes the letters smaller when the tabs do not fit. The same is done here, with the same code, so they match.
        private static void FitTabs(GeometryChangedEvent e)
        {
            var at = e.currentTarget as VisualElement; VisualElement bar = at != null && at.ClassListContains("pc-tab") ? at.parent : at;
            if (bar == null || !On || !((UiHub.Nav as HsUIRoot)?.GetScreen(UiScreen.OrderPc) is OrderScreen page)) return;
            ref VisualElement its = ref orderTabs(page); VisualElement was = its;
            try { its = bar; fit.Invoke(page, null); } finally { its = was; }
        }

        // ---- one look for all pages: the goods page is drawn smaller than the others and has a title bar of its own size

        private static readonly HashSet<VisualElement> dressed = new HashSet<VisualElement>();

        /// Gives a page the size and the title bar of the goods page.
        private static void Dress(VisualElement root)
        {
            if (dressed.Add(root)) root.RegisterCallback<GeometryChangedEvent>(Refit);
            Fit(root, 1200); Bar(root, true);
        }
        /// And back, when it is opened as the game's own page.
        private static void Undress(VisualElement root)
        {
            Sales.Show(root.Q("body"), root.Q("footer"), false); if (!dressed.Remove(root)) return;
            root.UnregisterCallback<GeometryChangedEvent>(Refit);
            Fit(root, HsUiScale.ScreenMin.y); Bar(root, false); Pages(root, "", null);
            VisualElement bar = root.Q("tabs"); if (bar == null) return;
            bar.Clear(); bar.UnregisterCallback<GeometryChangedEvent>(FitTabs);
            foreach (string n in new[] { "Order", "OrderSort" }) bar.styleSheets.Remove(Sheet(n));
        }
        private static void Refit(GeometryChangedEvent e) { if (On && e.currentTarget is VisualElement root) Fit(root, 1200); }

        /// What HsUiScale.FitScreen does, for another height.
        private static void Fit(VisualElement root, float height)
        {
            if (root.parent == null) return;
            float w = root.parent.layout.width, h = root.parent.layout.height;
            if (float.IsNaN(w) || float.IsNaN(h) || w < 1 || h < 1) return;
            float k = Mathf.Min(1, Mathf.Min(w / (HsUiScale.ScreenMin.x / HsUiScale.MinDivisor), h / (height / HsUiScale.MinDivisor)));
            IStyle s = root.style;
            if (k > .999f)
            {
                if (s.scale.keyword == StyleKeyword.Null) return;
                s.width = s.height = s.right = s.bottom = StyleKeyword.Null; s.scale = StyleKeyword.Null; s.transformOrigin = StyleKeyword.Null;
                return;
            }
            float rw = Mathf.Round(w / k), rh = Mathf.Round(h / k);
            if (s.scale.keyword == StyleKeyword.Undefined && Mathf.Approximately(s.width.value.value, rw) && Mathf.Approximately(s.height.value.value, rh)) return;
            s.right = s.bottom = StyleKeyword.Auto; s.width = rw; s.height = rh;
            s.transformOrigin = new TransformOrigin(0, 0); s.scale = new Scale(new Vector3(w / rw, h / rh, 1));
        }

        private static void Bar(VisualElement root, bool on)
        {
            StyleLength N(float v) => on ? new StyleLength(v) : new StyleLength(StyleKeyword.Null);
            void At(string cls, Action<IStyle> set) { VisualElement e = root.Q(null, cls); if (e != null) set(e.style); }
            At("dp-titlebar", s => { s.height = N(50); s.paddingLeft = N(18); s.paddingRight = N(8); });
            At("dp-title", s => { s.fontSize = N(25); s.marginRight = N(18); });
            At("dp-caption", s => s.fontSize = N(20));
            At("dp-money", s => { s.fontSize = N(32); s.marginRight = N(18); });
            At("dp-tabs", s => { s.height = N(57); s.paddingTop = N(8); });
            At("pc-browserbar", s => s.height = N(34));
            At("pc-browserbar__field", s => s.height = N(34));
            At("pc-browserbar__proto", s => s.fontSize = N(19));
            At("pc-browserbar__url", s => s.fontSize = N(19));
            bool twice = on && PcApps.TaskbarShowsCash(UiHub.Nav);    // the capsule page shows it even when the taskbar does
            foreach (string name in new[] { "money", "cash-caption" }) { VisualElement e = root.Q(name); if (e != null) e.style.display = twice ? DisplayStyle.None : new StyleEnum<DisplayStyle>(StyleKeyword.Null); }
            foreach (string cls in new[] { "dp-subtitle", "dp-levelbadge" }) At(cls, s => s.display = on ? DisplayStyle.None : new StyleEnum<DisplayStyle>(StyleKeyword.Null));
        }

        /// A page of the tab without anything on it says where things come from.
        private static void Empty(HsScreen page)
        {
            VisualElement to = page.Root.Q("body")?.Q<ScrollView>()?.contentContainer;
            if (to == null || to.Q("nothing-yet") != null) return;
            Label l = UiKit.L(Packs.Chosen.Length > 0 ? LocText.Pick("This pack has nothing of this kind.", "このパックにはありません。") : LocText.Pick("Nothing here yet. Make something in the Item Maker on this PC, and it is sold here at once.", "まだ何もありません。このPCの「アイテムメーカー」で作ると、すぐここに並びます。"), "f-body");
            l.name = "nothing-yet"; l.style.fontSize = 18; l.style.marginTop = 24; l.style.marginLeft = 8; l.style.whiteSpace = WhiteSpace.Normal; l.style.color = new UnityEngine.Color(.42f, .29f, .4f);
            to.Add(l);
        }

        private static bool decorVanilla = true, decorCustom = true, gachaVanilla = true, gachaCustom = true;

        private static void AfterInSection(DepthPcScreen __instance, FurnitureOffer o, ref bool __result)
        {
            bool mine = Mine(o.Id);
            if (On) { __result = mine && !Live.Gone(o.Id) && Packs.Shows(o.Id); return; }
            if (section(__instance) == "decor" && ModConfig.ShowDecorInFurniture.Value)
            {
                if (mine) __result = decorCustom && !Live.Gone(o.Id);
                else __result = __result && decorVanilla;
                return;
            }
            if (mine) __result = false;
        }

        // ---- capsule toys

        private static void AfterSeries(ref IReadOnlyList<GachaSeriesRow> __result)
        {
            __result = __result.Where(r =>
            {
                bool mine = Mine(r.Id);
                if (On) return mine && !Live.Gone(r.Id) && Packs.Shows(r.Id);
                if (mine) return ModConfig.ShowCapsulesInGacha.Value && gachaCustom && !Live.Gone(r.Id);
                return !ModConfig.ShowCapsulesInGacha.Value || gachaVanilla;
            })
            .Select(r => { int day = Live.Early(r.Id); if (day > 0) { r.Locked = true; r.LockedReason = Live.Reason(day); } return r; }).OrderBy(r => r.Locked).ToList();
        }

        private static void BeforeCapsules(GachaPcScreen __instance) { if (On) __instance.Tab = "series"; else Undress(__instance.Root); }

        private static void AfterCapsules(GachaPcScreen __instance)
        {
            if (!On)
            {
                if (ModConfig.ShowCapsulesInGacha.Value && __instance.Tab == "series")
                    InjectListToggles(__instance, "custom-gacha-toggles", false, () => RefreshGacha(__instance));
                return;
            }
            Label seller = __instance.Root.Q<Label>("subtitle");
            if (seller != null) seller.text = "";
            if (!((IGachaPcModel)AccessTools.Property(typeof(GachaPcScreen), "M").GetValue(__instance)).Series.Any()) Empty(__instance);
            Dress(__instance.Root);
            Tabs(__instance.Root.Q("tabs"));
            Pages(__instance.Root, "pc-browserbar", Toys);
        }

        // ---- the window around them

        private static void AfterSite(string id, ref string __result)
        {
            if (On && id == "furniture") __result = Site + (sales ? "/my-sales" : "/catalog/decorations");
            if (On && id == "interior") __result = Site + "/catalog/floors-and-walls";
            if (On && id == "gacha") __result = Site + "/catalog/capsule-toys";
        }

        private static void BeforeBar(ref string id) { if (On && (id == "furniture" || id == "interior" || id == "gacha")) id = App; }
    }
}
