using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using CustomItems.Shared;
using Hshop.UI;
using Hshop.UI.ViewModels;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems.Maker
{
    using ItemMaker;
    using Item = ItemMaker.Item;
    using static Kit;

    /// The Item Maker as an app on the shop PC: the same fields, rules and files as the desktop program (ItemMaker/MainWindow.cs),
    /// but what is saved goes straight into the running game.
    internal partial class MakerScreen : HsScreen, IBackHandler
    {
        public HsUIRoot Ui => ui;
        public Item Item = new Item();
        public bool Dirty { get; private set; }

        private PcAppBar bar;
        private VisualElement list, types, decor, sets, modelRow, modelMenu, shapeBox, setBox, slots, pagesBox, pages, sizeBox, codeCol, circleCol, seriesBox, ratings, tagsBox, tags, turnPrices, priceBoxes, wholesaleCol, lookBox, moreBox, actions, notice, sides, facts, stage;
        private Label heading, noticeText, modelLabel, modelHint, shapeName, shapeInfo, shapeError, picturesTitle, coverError, coverHint, pagesTitle, pagesEmpty, sizeHint, titleError, idError, seriesHint, retailLabel, priceHint, status, stageHint, sumTitle, sumCircle, ratingTitle, listEmpty;
        private Button toggle, modelPick, shapeChoose, shapeRemove, more, save, visit;
        private Box title, itemId, titleJa, circle, code, series, tag, retail, wholesale, fromDay; private Label dayHint;
        private Auto turn, height, look, hype, quality;
        private readonly List<Auto> appeal = new List<Auto>();
        private Slot cover, back, spine;
        private ScrollView scroll;
        private readonly Preview preview = new Preview();
        private readonly List<Texture2D> thumbs = new List<Texture2D>();
        private bool built, busy;

        public MakerScreen(HsUIRoot ui) : base(ui, MakerApp.Screen, "DepthPc") { }
        public override bool UseWipe => false;
        public override bool HidesHud => true;

        // ---- the window

        protected override void Build()
        {
            Label name = Q<Label>("title");
            bar = new PcAppBar(Root, name, Leave, null, () => { HsSfx.Back(); PcApps.Minimise(ui, Id); }, null);
            foreach (string n in new[] { "money", "level", "cash-caption", "tabs", "subtitle" }) Q(n)?.Show(false);
            Root.Q(null, "pc-winbtns").style.marginLeft = StyleKeyword.Auto;
            Label hint = Q<Label>("hint");
            if (hint != null) hint.text = "";
            if (hint?.parent != null && hint.parent != Root && hint.parent.Q("body") == null) hint.parent.Show(false);

            VisualElement body = Q("body");
            body.Clear();
            body.style.flexDirection = FlexDirection.Row; body.style.alignItems = Align.Stretch;
            body.Pad(0, 0);
            body.Put(Items(), Form(), Side());
            Root.RegisterCallback<KeyDownEvent>(e =>
            {
                if (!e.ctrlKey || HsConfirm.IsOpen || panel != null) return;
                if (e.keyCode == KeyCode.S) { Save(); e.StopPropagation(); }
                if (e.keyCode == KeyCode.N) { New(); e.StopPropagation(); }
            }, TrickleDown.TrickleDown);
            built = true;
        }

        private VisualElement Items()
        {
            VisualElement col = Col().Back(Pink).Round(10).Pad(14, 10).Gap(0, 12);
            col.style.width = 268; col.style.flexShrink = 0;
            col.Add(Primary("+  New pack", () => EditFolder(null, true)).Gap(0, 2, 16, 2));
            col.Add(Row().Gap(0, 0, 4, 6).Put(Caption("Your items").Gap()));
            col.Add(listEmpty = Hint("Nothing here yet. Press New item for a single item, or New pack for items that belong together.").Gap(0, 6, 0, 6));
            ScrollView s = Scroll(); list = s.contentContainer; col.Add(s);
            Label news = Text("", 15, true); news.style.whiteSpace = WhiteSpace.Normal;
            Button install = Primary("Update now", ItemMaker.Updates.Install).Gap(10);
            VisualElement update = Col().Back(White).Round(8).Pad(10, 12).Gap(8).Put(news, install, Link("See what's new", () => Application.OpenURL(ItemMaker.Updates.Page)).Gap(4)); update.style.flexShrink = 0; update.Show(false); col.Add(update);
            col.schedule.Execute(() => { bool any = ItemMaker.Updates.Newer != null; update.Show(any); if (any) news.text = ItemMaker.Updates.Text; install.Show(ItemMaker.Updates.CanInstall); }).Every(500);
            Button bring = Small("Import", OpenImport).Gap(0, 6), pack = Small("Export", OpenExport); bring.style.flexGrow = pack.style.flexGrow = 1; VisualElement share = Row().Gap(8).Put(bring, pack); share.style.flexShrink = 0; col.Add(share);
            col.Add(Link("Characters and series", OpenStories).Gap(8));
            col.Add(Link("Shop music", () => { if (panel == null && !busy) Lay(new MusicPanel()); }).Gap(8));
            col.Add(Link(ItemMaker.Slim.Title, () => LeaveItem(() => { if (panel == null && !busy) Lay(new SlimPanel(this)); })).Gap(8));
            col.Add(Link("Open the items folder", () => Application.OpenURL("file:///" + Plugin.ItemsDir.Replace('\\', '/'))).Gap(8));
            Button asks = Check("Tell me about new versions", v => ItemMaker.Updates.On = v, out Action<bool> showAsks); showAsks(ItemMaker.Updates.On); asks.tooltip = "Asks GitHub when the game starts. Nothing is downloaded until you press Update now."; asks.style.flexShrink = 0; col.Add(asks.Gap(4));
            return col;
        }

        private VisualElement Form()
        {
            scroll = Scroll(); scroll.style.flexBasis = 0;
            VisualElement f = scroll.contentContainer; f.Pad(4, 22); f.style.paddingBottom = 50;
            void H(string s) => f.Add(Title(s));

            heading = Text("", 26, true, null, false); heading.style.flexShrink = 1; heading.style.flexGrow = 1;
            actions = Row().Put(toggle = Small("", Toggle).Gap(0, 6), Small("Move", OpenMove).Gap(0, 6), Small("Duplicate", Duplicate).Gap(0, 6), Small("Delete", Delete, Bad)); actions.style.flexShrink = 0;
            VisualElement top = Row().Put(heading, actions); top.style.minHeight = 38; f.Add(top);
            f.Add(notice = Col().Back(new Color(1, .945f, .84f)).Border(1, new Color(.9f, .72f, .36f)).Round(8).Pad(10, 14).Gap(12).Put(noticeText = Text("", 15)));

            H("What is it?");
            f.Add(Caption("Something to sell")); f.Add(types = Row(true));
            f.Add(Caption("A decoration for your shop").Gap(8, 0, 6)); f.Add(decor = Row(true));
            f.Add(Caption("A whole series").Gap(8, 0, 6)); f.Add(sets = Row(true));
            foreach (Format x in Format.All)
            {
                Format format = x; bool wide = x.Decor != null || x.IsSet;
                var c = new Choice(x.Name, () => Pick(format), Icon(x.Icon), !wide) { Tag = x };
                c.style.width = wide ? 196 : 124; if (wide) c.style.justifyContent = Justify.FlexStart; else c.Pad(10, 4);
                (x.IsSet ? sets : wide ? decor : types).Add(c);
            }
            modelPick = Tap(() => modelMenu.Show(!modelMenu.Shown()), Text("", 17, false, null, false), new HsIcon("chevron-down")).Back(White).Border(1.5f, Edge).Pad(8, 12); modelPick.style.justifyContent = Justify.SpaceBetween;
            f.Add(modelRow = Col().Gap(10).Put(modelLabel = Caption(""), modelPick, modelMenu = Col().Back(White).Border(1.5f, Line).Round(8).Pad(4, 4).Gap(4), modelHint = Hint("").Gap(6)));
            modelRow.style.maxWidth = 460;

            // 3D model
            shapeName = Text("", 17, true, null, false); shapeInfo = Hint("").Gap(2);
            VisualElement about = Col().Put(shapeName, shapeInfo); about.style.flexGrow = 1; about.style.flexShrink = 1;
            VisualElement card = Row().Back(Panel).Round(8).Pad(12, 14).Put(about, shapeRemove = Link("Remove", () => { Item.Shape = null; Touch(); ShowShape(); ShowPictures(); ShowSize(); }), shapeChoose = Small("Choose a file", () => One("Choose a 3D model", Dialogs.Models, SetShape)).Gap(0, 0, 0, 6));
            turn = new Auto("Turn", 0, v => Math.Round(v) + "\u00B0"); turn.Range(-180, 180, 0); turn.style.flexGrow = 1;
            turn.Changed = () => { Item.Turn = turn.Value ?? 0; Touch(); preview.Show(Item); ShowSize(); TurnTo(0, false); };
            f.Add(shapeBox = Col().Put(Title("3D model"), card, shapeError = Error(), frontRow = FrontRow(Small(Shape3D.FrontText, SetFront)), Row().Gap(14).Put(turn, Small("Tip it over", () => { Item.Tilt = Shape3D.Tipped(Item.Tilt); Touch(); preview.Show(Item); Redraw(); ShowSize(); }).Gap(0, 0, 8, 12))));

            f.Add(setBox = Entries());

            // pictures
            f.Add(picturesTitle = Title("Pictures"));
            f.Add(slots = Row()); slots.style.alignItems = Align.FlexStart;
            cover = new Slot(); back = new Slot(); spine = new Slot(); back.Rename("Back", "Made from the cover"); spine.Rename("Spine", "");
            slots.Put(cover, back, spine);
            cover.Chosen = p => SetPicture(p, "cover", x => Item.Cover = x, -24); cover.Removed = () => { Item.Cover = null; Touch(); ShowPictures(); };
            back.Chosen = p => SetPicture(p, "back", x => Item.Back = x, 156); back.Removed = () => { Item.Back = null; Touch(); ShowPictures(); };
            spine.Chosen = p => SetPicture(p, "spine", x => Item.Spine = x, Item.Format.SideTurn); spine.Removed = () => { Item.Spine = null; Touch(); ShowPictures(); };
            cover.Make = () => MakeFor("cover"); spine.Make = () => MakeFor("spine"); back.Make = () => MakeFor("back");
            cover.Crop = () => CropPicture(new ArtSession(Item, "cover"), PicturesChanged); spine.Crop = () => CropPicture(new ArtSession(Item, "spine"), () => { PicturesChanged(); if (Item.Format.IsSet) { SetSide("Box"); ShowSeries(); } }); back.Crop = () => CropPicture(new ArtSession(Item, "back"), PicturesChanged);
            cover.Enlarge = () => Enlarge("cover"); spine.Enlarge = () => Enlarge("spine"); back.Enlarge = () => Enlarge("back");
            f.Add(PictureTools()); f.Add(coverError = Error()); f.Add(coverHint = Hint("").Gap(10));

            pagesTitle = Caption("").Gap(); pagesTitle.style.flexGrow = 1;
            f.Add(pagesBox = Col().Gap(26).Put(Row().Put(pagesTitle, Small("Make pictures", () => Draw(new List<PictureUse> { PictureUse.Pages(Item) }, null, true, (x, at) => { foreach (string o in x) Try("", () => { Item.Pages.Add(PictureUse.Pages(Item).Crop(Pic.Load(o))); Item.PagesChanged = true; }); Touch(); ShowPages(); })).Gap(0, 6), Small("Add pictures", () => Dialogs.Choose("Choose one or more pictures", Dialogs.Pictures, true, f2 => AddPages(f2)))),
                pagesTools = Row(true).Gap(8).Put(Small("New manga page", () => Edit(Pages.Fresh(false), PagesEdited)).Gap(0, 6, 6), Small("Picture across two pages", () => Edit(Pages.Fresh(true), PagesEdited)).Gap(0, 6, 6), readBook = Small("Read the book", ReadBook).Gap(0, 6, 6)),
                pagesLook = Row(true).Put(new VisualElement[] { Text("All pages:", 15, false, Soft, false).Gap(8, 8, 6) }.Concat(Enumerable.Range(0, Tones.All.GetLength(0)).Select(i => (VisualElement)Small(Tones.All[i, 1], () => ToneBook(Tones.All[i, 0])).Gap(0, 6, 6))).ToArray()),
                fullPages = Check(PageList.FullLabel, v => { Item.FullPages = v; Touch(); }, out showFull).Gap(4),
                Col().Back(Panel).Round(8).Pad(12, 12).Gap(8).Put(pagesEmpty = Hint(""), pages = Row(true)),
                pagesApart = Col().Gap(8).Put(pagesApartText = Hint(""), Small("Add an empty page before it", () => { if (Pages.Wrong >= 0) Pages.Blank(Pages.Wrong); PagesEdited(); }).Gap(6))));
            fullPages.tooltip = PageList.FullTip; pagesApart[1].style.alignSelf = Align.FlexStart;

            height = new Auto("Height", 77, v => Math.Round(v) + " cm", 100, 1); height.Changed = () => { Item.Height = height.Value / 100; Touch(); ShowSize(); };
            f.Add(sizeBox = Col().Put(Title("Size"), height, sizeHint = Hint("").Gap(2)));

            // details
            H("Details");
            f.Add(Caption("Title"));
            f.Add(title = new Box("", 120, v => { Item.Title = v.Trim(); Touch(); if (Item.Title.Length > 0) Fail(titleError, null); if (preview.Packed) { preview.Show(Item); Redraw(); } code.Hint = "Automatic: " + Sets.CodeFor(Item.Title); IdHint(); }));
            f.Add(titleError = Error());
            titleJa = new Box("Optional", 120, v => { Item.TitleJa = v.Trim(); Touch(); if (preview.Packed) { preview.Show(Item); Redraw(); } });
            circle = new Box("Optional", 120, v => { Item.Circle = v.Trim(); Touch(); });
            code = new Box("", 6, v => { Item.Code = Regex.Replace(v.ToUpperInvariant(), "[^A-Z0-9]", ""); Touch(); });
            VisualElement names = Pair(Field("Japanese title", titleJa), circleCol = Field("Circle, author or maker", circle)); names.Add(codeCol = Field("Set code", code)); f.Add(names);
            f.Add(seriesBox = Col().Gap(14).Put(Caption("Series"), series = new Box("Optional", 80, v => { Item.Series = v.Trim(); Touch(); }), seriesHint = Hint("").Gap(6)));
            f.Add(Caption("Item ID").Gap(14)); f.Add(itemId = new Box("", 100, v => { Item.Id = v; Fail(idError, null); Touch(); })); f.Add(idError = Error());
            f.Add(Hint("Saves know the item by this ID, so it stays the same when you change the title. If you change it, saves see a new item, and the item's folder is renamed too.").Gap(6));
            f.Add(ratingTitle = Caption("Rating").Gap(18, 0, 7)); f.Add(ratings = Row(true));
            for (int i = 0; i < 6; i++) { int heat = i; ratings.Add(new Choice(Rules.Ratings[i], () => { Item.Heat = heat; Touch(); Mark(ratings, r => (int)r.Tag == heat); ShowNumbers(); }) { Tag = i }); }
            tag = new Box("Add your own tag", 40, v => { }); tag.style.width = 260; tag.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) { AddTag(); e.StopPropagation(); } }, TrickleDown.TrickleDown);
            f.Add(tagsBox = Col().Put(Caption("Tags").Gap(10, 0, 3), Hint("Customers look for the things they like. Pick what fits.").Gap(0, 0, 8), tags = Row(true), Row().Gap(3).Put(tag, Small("Add", AddTag).Gap(0, 0, 0, 8))));

            // price
            H("Price");
            f.Add(turnPrices = Row(true));
            foreach (int p in Sets.Prices) { int price = p; turnPrices.Add(new Choice("\u00A5" + p, () => { Item.Retail = price; Touch(); Mark(turnPrices, r => (int)r.Tag == price); ShowNumbers(); }) { Tag = p }); }
            retail = new Box("", 6, v => { Item.Retail = Yen(v); Touch(); ShowNumbers(); }, true); wholesale = new Box("", 6, v => { Item.Wholesale = Yen(v); Touch(); ShowNumbers(); }, true);
            f.Add(priceBoxes = Pair(Col().Put(retailLabel = Caption(""), retail), wholesaleCol = Col().Put(Caption("What you pay per copy"), wholesale)).Gap());
            foreach (Box b in new[] { retail, wholesale }) b.style.width = 230;
            f.Add(priceHint = Hint("").Gap(8));
            fromDay = new Box("First day", 4, v => { Item.FromDay = Yen(v) > 1 ? Yen(v) : null; Touch(); ShowNumbers(); }, true); fromDay.style.width = 230; fromDay.style.alignSelf = Align.FlexStart;
            f.Add(Caption("Available from day").Gap(18)); f.Add(fromDay); f.Add(dayHint = Hint("").Gap(8));
            Box N(string hint, int max, float w, Action<int?> set) { var b = new Box(hint, max, v => { set(Yen(v)); Touch(); ShowEvents(); }, true); b.style.width = w; return b; }
            VisualElement Named(string s, VisualElement b) => Col().Gap(0, 12).Put(Hint(s).Gap(0, 0, 4), b);
            rushes = Row(true); for (int i = 0; i < SaleEvents.Rushes.GetLength(0); i++) { string k = SaleEvents.Rushes[i, 0]; rushes.Add(new Choice(SaleEvents.Rushes[i, 1], () => { Item.Events.Rush = k; Touch(); ShowEvents(); }) { Tag = k }); }
            f.Add(eventsBox = Col().Put(Caption("Release rush").Gap(18, 0, 6), rushes, rushLong = Row().Gap(8).Put(Text("For the first", 16).Gap(0, 8), rushDays = N("7", 2, 80, v => Item.Events.RushDays = v), Text("days on sale", 16).Gap(0, 0, 0, 8)),
                Caption("Sale").Gap(18, 0, 6), Row(true).Put(Named("Starts on day", saleDay = N("No sale", 4, 120, v => Item.Events.SaleDay = v)), saleMore = Row().Put(Named("Days", saleDays = N("7", 2, 80, v => Item.Events.SaleDays = v)), Named("Percent off", saleOff = N("20", 2, 90, v => Item.Events.SaleOff = v)), Named("Again every ... days", saleEvery = N("Only once", 3, 150, v => Item.Events.SaleEvery = v)))),
                eventsHint = Hint("").Gap(8)));
            look = new Auto("Adds to the look", 1, v => v.ToString("0.0", CultureInfo.InvariantCulture), 5, .1); look.Changed = () => { Item.Look = look.Value == null ? null : (double?)Math.Round(look.Value.Value, 1); Touch(); };
            f.Add(lookBox = Col().Gap(18).Put(look, Hint("Better looks raise your shop's rating. The game's own decorations add 0.3 to 3.")));

            // more
            f.Add(more = Link("", () => ShowMore(!moreBox.Shown())).Gap(26, 0, 0, -8)); more.style.alignSelf = Align.FlexStart;
            hype = new Auto("Popularity", 50); quality = new Auto("Quality", 50);
            hype.Changed = () => { Item.Hype = hype.Value / 100; Touch(); }; quality.Changed = () => { Item.Quality = (int?)quality.Value; Touch(); };
            f.Add(moreBox = Col().Gap(8).Put(Hint("All of this is optional. Anything left on Automatic is decided by the game.").Gap(0, 0, 12), hype, quality, Caption("How much each kind of customer wants it").Gap(16, 0, 8)));
            for (int i = 0; i < Rules.Customers.GetLength(0); i++)
            {
                string key = Rules.Customers[i, 0]; var a = new Auto(Rules.Customers[i, 1], 50);
                a.Changed = () => { if (a.Value == null) Item.Appeal.Remove(key); else Item.Appeal[key] = a.Value.Value / 100; Touch(); };
                appeal.Add(a); moreBox.Add(a);
            }
            return scroll;
        }

        private VisualElement Side()
        {
            VisualElement col = Col().Back(White).Round(10).Gap(0, 0, 0, 12); col.style.width = 372; col.style.flexShrink = 0; col.style.overflow = Overflow.Hidden;
            stage = Col().Back(Panel); stage.style.height = 330; stage.style.flexShrink = 0; stage.style.justifyContent = Justify.FlexEnd; stage.style.alignItems = Align.Center;
            stage.Add(stageHint = Hint("").Gap(0, 0, 16)); stageHint.pickingMode = PickingMode.Ignore;
            Stage();
            sides = Row(true).Gap(12, 10, 0, 14); sides.style.justifyContent = Justify.Center; sides.style.flexShrink = 0;
            foreach (string n in new[] { "Front", "Spine", "Back", "In its pack", "Prize", "Machine card", "Card", "Pack", "Box" }) { string side = n; var c = new Choice(n, () => Look(side)) { Tag = n }; c.Pad(4, 12).Gap(0, 6, 6); sides.Add(c); }
            ScrollView s = Scroll(); s.contentContainer.Pad(8, 20);
            s.Add(sumTitle = Text("", 21, true)); s.Add(sumCircle = Text("", 15, true, BerryDark, false).Gap(2)); s.Add(facts = Col().Gap(14));
            VisualElement foot = Col().Pad(12, 20); foot.style.flexShrink = 0; foot.style.paddingBottom = 18;
            foot.Put(status = Text("", 15, true).Gap(0, 0, 8), visit = Link("See it in the store", Visit).Gap(0, 0, 8, -8), save = Primary("Save item", Save));
            visit.style.alignSelf = Align.FlexStart;
            return col.Put(stage, sides, s, foot);
        }

        private readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();
        private Texture2D Icon(string data)
        {
            if (icons.TryGetValue(data, out Texture2D t) && t != null) return t;
            var v = new System.Windows.Media.DrawingVisual();
            using (var d = v.RenderOpen()) { d.PushTransform(new System.Windows.Media.ScaleTransform(3, 3)); d.DrawGeometry(null, new System.Windows.Media.Pen(System.Windows.Media.Brushes.White, 1.7), System.Windows.Media.Geometry.Parse(data)); d.Pop(); }
            var b = new RenderTargetBitmap(84, 84, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(v);
            t = b.Texture; BitmapSource.Textures.Remove(t);
            return icons[data] = t;
        }

        // ---- opening and leaving

        protected override void OnOpen()
        {
            bar.SetApp(MakerApp.App); bar.SetBrowser(null);
            if (!Dirty) { if (Item.Dir != null && Directory.Exists(Item.Dir)) Open(Item.Load(Item.Dir, true)); else Open(new Item()); }
            RefreshList();
        }
        /// What is not saved yet stays as it is until the app is opened again.
        private void Leave() { while (panel != null) { Sheet s = panel; s.Close(); sheets.Remove(s); } HsSfx.Back(); PcApps.GoHome(ui, Id); }
        public bool HandleBack()
        {
            if (Root.panel?.focusController?.focusedElement is VisualElement e && (e is TextField || e.GetFirstAncestorOfType<TextField>() != null)) { e.Blur(); return true; }
            if (panel != null) { panel.Back(); return true; }
            Leave();
            return true;
        }

        public void Open(Item it)
        {
            foreach (Texture2D t in BitmapSource.Textures) UnityEngine.Object.Destroy(t);
            BitmapSource.Textures.Clear();
            Item = it; if (built && it.Dir != null && Folds.Reveal(it.Dir)) Fold(); Dirty = false; Fill(); Say("", true); scroll.scrollOffset = Vector2.zero; SelectCurrent(); TurnTo(-24, false);
        }
        /// A new item where the one on screen is.
        public void New() => NewIn(Item?.Dir != null && ItemFolders.Under(Item.Dir) is string u && u.Length > 0 ? u : Folds.Other);

        /// Goes on when the item on screen may be replaced: nothing to save, saved now, or given up.
        private void LeaveItem(Action then)
        {
            if (busy) return;
            if (!Dirty) { then(); return; }
            HsConfirm.Show(Root, new HsConfirm.Spec
            {
                Title = "Save your changes?", Body = "\u201C" + Item.Name + "\u201D has changes that are not saved yet.", Ok = "Save", Cancel = "Cancel", OnOk = () => Save(then),
                Row = row => { var b = new Button(() => { HsConfirm.Close(); Dirty = false; then(); }) { text = "Don't save", name = "confirm-discard" }; b.AddToClassList("hs-btn"); b.AddToClassList("hs-confirm__cancel"); row.Add(b); row.schedule.Execute(() => { foreach (VisualElement x in row.Children()) { x.style.minWidth = 0; x.style.width = 168; x.style.marginLeft = x.style.marginRight = 6; x.style.paddingLeft = x.style.paddingRight = 4; } }); }
            });
        }

        private void Fill()
        {
            series.Value = Item.Series ?? ""; series.SetEnabled(Item.Series != null);
            look.Set(Item.Look); turn.Set(Item.Turn == 0 ? (double?)null : Item.Turn);
            title.Value = Item.Title; itemId.Value = Item.Id; IdHint(); Fail(idError, null); titleJa.Value = Item.TitleJa; circle.Value = Item.Circle; code.Value = Item.Code; tag.Value = "";
            retail.Value = Item.Retail?.ToString(); wholesale.Value = Item.Wholesale?.ToString(); fromDay.Value = Item.FromDay?.ToString(); rushDays.Value = Item.Events.RushDays?.ToString(); saleDay.Value = Item.Events.SaleDay?.ToString(); saleDays.Value = Item.Events.SaleDays?.ToString(); saleOff.Value = Item.Events.SaleOff?.ToString(); saleEvery.Value = Item.Events.SaleEvery?.ToString();
            dayHint.text = "Leave it empty to sell it from the first day. Until its day, the store shows it as locked." + (Hshop.Game.ShopGame.Instance?.state != null ? " Today is day " + Hshop.Game.ShopGame.Instance.state.Day + "." : "");
            hype.Set(Item.Hype * 100); quality.Set(Item.Quality);
            for (int i = 0; i < appeal.Count; i++) appeal[i].Set(Item.Appeal.TryGetValue(Rules.Customers[i, 0], out double v) ? v * 100 : (double?)null);
            actions.visible = Item.Dir != null;
            toggle.Rename(Item.On ? "Switch off" : "Switch on");
            string t = Item.Problem != null ? "Part of this item could not be read: " + Item.Problem.TrimEnd('.') + ". Fill in what is missing and save to repair it."
                : !Item.On ? "This item is switched off, so the game does not load it."
                : Item.HasSkin ? "This item has its own skin.png, so in the shop the game uses that instead of the cover, back and spine here." : null;
            notice.Show(t != null); noticeText.text = t ?? "";
            code.Hint = "Automatic: " + Sets.CodeFor(Item.Title);
            foreach (Label l in new[] { titleError, coverError, shapeError }) Fail(l, null);
            Entry was = current;
            OpenEntries();
            if (was != null && Item.Entries.Contains(was)) Select(was);
            ShowTags(); ShowFormat();
        }

        private void IdHint() => itemId.Hint = Item.Dir != null ? Item.Id : Item.Title.Length > 0 ? "Automatic: " + ItemFolders.FreeId(Item.Title) : "Automatic, from the title";
        private void Touch()
        {
            Dirty = true;
            if (Item.Format.IsSet) seriesAt = Time.unscaledTime + .22f;
            if (status.text.Length > 0) Say("", true);
            Heading();
        }

        private void Heading()
        {
            heading.text = Item.Name; bar.SetTitle("Item Maker" + (Dirty ? "  \u2022  not saved" : ""));
            sumTitle.text = Item.Title.Length > 0 ? Item.Title : "Untitled";
            sumCircle.text = Item.Circle; sumCircle.Show(Item.Circle.Length > 0 && Item.Format.Decor == null && Item.Format.Id != Sets.Cards);
        }

        // ---- type

        private void Pick(Format f)
        {
            if (f.Id == Item.Format.Id) return;
            Item.Format = f; Item.Model = ""; Item.OwnShape = f.Id == "figure_loose"; Item.Height = null; Item.Retail = null; retail.Value = "";
            Touch(); if (f.IsSet) OpenEntries(); ShowFormat(); TurnTo(-24);
        }

        private static void Mark(VisualElement row, Func<Choice, bool> on) { foreach (VisualElement c in row.Children()) if (c is Choice x) x.On = on(x); }

        private static readonly string[,] kinds = KindNames();
        private static string[,] KindNames() { var k = new string[5, 2]; for (int i = 0; i < 5; i++) { k[i, 0] = Sets.Kinds[i, 0]; k[i, 1] = Sets.Kinds[i, 1]; } return k; }

        private void ShowFormat()
        {
            Format f = Item.Format;
            foreach (VisualElement r in new[] { types, decor, sets }) Mark(r, c => c.Tag == f);
            ShowModels();
            bool deco = f.Decor != null;
            circleCol.Show(!deco && f.Id != Sets.Cards); tagsBox.Show(!deco && !f.IsSet); wholesaleCol.Show(!deco && !f.IsSet);
            more.Show(!deco && !f.IsSet);
            if (deco || f.IsSet) moreBox.Show(false); else ShowMore(Item.Hype != null || Item.Quality != null || Item.Appeal.Count > 0);
            lookBox.Show(deco && !f.IsSurface); ratingTitle.Show(!f.IsSurface); ratings.Show(!f.IsSurface); if (deco) look.Range(0, 5, f.Decor.Appeal);
            seriesBox.Show(!f.IsSet && (!deco || f.Id == "cutout"));
            seriesHint.text = f.Id == "cutout" ? "Products with exactly the same series sell a little better near this cutout." : "Needed only if a cutout should help sell it: give both the same series.";
            retailLabel.text = f.Id == Sets.Cards ? "One pack, in yen" : deco ? "Price in yen" : "List price in yen";
            // the game counts every card pack as at least mild
            ratings[0].Show(f.Id != Sets.Cards);
            int heat = f.Id == Sets.Cards ? Math.Max(1, Item.Heat) : Item.Heat; Mark(ratings, r => (int)r.Tag == heat);
            setBox.Show(f.IsSet); codeCol.Show(f.Id == Sets.Cards);
            turnPrices.Show(f.Id == Sets.Gacha); priceBoxes.Show(f.Id != Sets.Gacha); Mark(turnPrices, r => (int)r.Tag == (Item.Retail ?? 300));
            height.Range(5, Item.MaxHeight * 100, Item.UsualHeight * 100); height.Set(Item.Height * 100);
            ShowEvents(); back.Show(f.Back); spine.Show(f.Spine); pagesBox.Show(f.Pages != null);
            foreach (Choice r in sides.Children())
            {
                string n = (string)r.Tag, of = n == "Prize" || n == "Machine card" ? Sets.Gacha : n == "Card" || n == "Pack" || n == "Box" ? Sets.Cards : null;
                r.Show(!(of != (f.IsSet ? f.Id : null) || n == "Spine" && !f.HasSpine || n == "In its pack" && !f.Silhouette || n == "Back" && deco && f.Decor.Mount != "floor" && f.Decor.Mount != "ceiling"));
            }
            NoSide();
            preview.Packed = false; preview.Side = First;
            ShowShape(); ShowPages(); ShowPictures(); ShowNumbers();
        }

        private void ShowModels()
        {
            Format f = Item.Format;
            string[,] models = f.Id == "goods" ? Rules.GoodsModels : f.Id == "figure_loose" ? Rules.FigureModels : f.Id == Sets.Gacha ? kinds : null;
            modelRow.Show(models != null); modelMenu.Show(false);
            if (models == null) return;
            modelLabel.text = f.Id == Sets.Gacha ? "What is in the capsules?" : f.Id == "goods" ? "What kind of goods?" : "Which model?";
            string now = f.Id == Sets.Gacha ? Item.Kind : f.Id == "figure_loose" && Item.OwnShape ? Rules.Own : Item.Model, shown = now;   // else set by hand in item.json
            modelMenu.Clear();
            for (int i = 0; i < models.GetLength(0); i++)
            {
                string id = models[i, 0]; if (id == now) shown = models[i, 1];
                Button b = Link(models[i, 1], () => PickModel(id)); b.style.justifyContent = Justify.FlexStart; modelMenu.Add(b);
            }
            modelPick.Rename(shown);
            modelHint.text = f.Id == Sets.Gacha ? (Sets.Big(Item.Kind) ? "They come in large 65 mm capsules, 50 to a machine." : "They come in 50 mm capsules, 80 to a machine.") : f.Id == "figure_loose"
                ? Item.OwnShape ? "Your model stands on the shelf. You can also order it and sell it like any other figure." : (Item.Model == "" ? "A flat card figure with your picture on it." : "The shop shows the game's own 3D figure. Your cover is used on the order site and in menus.")
                : Item.Model == "" ? "A pack on a hook, with your picture on the front." : Item.Format.CardShape > 0 ? "It hangs in a clear bag with a printed card on top." : "Your picture is printed on the game's own model. The preview shows it as a plain pack.";
        }

        private VisualElement eventsBox, rushes, rushLong, saleMore; private Box rushDays, saleDay, saleDays, saleOff, saleEvery; private Label eventsHint;
        /// Release rush and sale of this item.
        private void ShowEvents()
        {
            eventsBox.Show(SaleEvents.For(Item.Format)); rushLong.Show(Item.Events.Rush.Length > 0); saleMore.Show(Item.Events.SaleDay != null); Mark(rushes, r => (string)r.Tag == Item.Events.Rush);
            eventsHint.text = Item.Events.Any ? Item.Events.Words : "Days on which more customers want it. A sale also makes it cheaper for you to order. Your own shelf prices stay as you set them.";
        }
        private void PickModel(string id)
        {
            if (Item.Format.Id == Sets.Gacha) { Item.Kind = id; Touch(); ShowModels(); RefreshEntries(); ShowPictures(); ShowNumbers(); TurnTo(-24); return; }
            Item.OwnShape = id == Rules.Own; Item.Model = Item.OwnShape ? "" : id; Touch(); if (Item.Format.Id == "goods") ShowFormat(); else ShowModels(); ShowShape(); ShowPictures(); ShowNumbers();
        }

        // ---- 3D model and size

        private void One(string what, string filter, Action<string> set) => Dialogs.Choose(what, filter, false, f => set(f[0]));

        public void SetShape(string path) => Try("", () => { Item.Shape = Shape3D.Load(path); Item.Turn = Item.Tilt = 0; turn.Set(null); Touch(); ShowShape(); ShowPictures(); ShowNumbers(); NoSide(); TurnTo(-24); });

        private VisualElement frontRow;
        private static VisualElement FrontRow(params VisualElement[] buttons)
        {
            VisualElement row = Row().Gap(12); foreach (VisualElement b in buttons) { b.style.flexShrink = 0; row.Add(b); }
            Label hint = Hint(Shape3D.FrontHint).Gap(0, 0, 0, 12); hint.style.flexShrink = 1; hint.style.flexGrow = 1; row.Add(hint); return row;
        }

        /// What the preview shows becomes the front of the 3D model.
        private void SetFront()
        {
            double now = Shape3D.Front(Item.Turn, angle); bool same = now == Item.Turn;
            if (!same) { Item.Turn = now; turn.Set(now == 0 ? (double?)null : now); Touch(); preview.Show(Item); ShowSize(); }
            NoSide(); TurnTo(0, same); Say(same ? Shape3D.FrontSame : Shape3D.FrontSet, true);
        }
        private void SetFront(Entry e)
        {
            if (preview.Side != First) { SetSide(First); ShowSeries(); TurnTo(0); return; }
            double now = Shape3D.Front(e.Turn, angle); bool same = now == e.Turn;
            if (!same) { e.Turn = now; e.Portrait(); Changed(); RefreshEntries(); ShowSeries(); }
            TurnTo(0, same); Say(same ? Shape3D.FrontSame : Shape3D.FrontSet, true);
        }

        private void ShowShape()
        {
            shapeBox.Show(Item.UsesShape);
            Shape3D s = Item.Shape; int n = s == null ? 0 : s.File.Triangles;
            shapeName.text = s == null ? "Choose your 3D model" : s.Name;
            shapeInfo.text = s == null ? "GLB works best. VRM, glTF, OBJ and STL work too." : n.ToString("N0") + " triangles." + (n > 150000 ? " That is a lot for one object. If the game slows down, use a simpler version." : "") + (s.File.Note != null ? " " + s.File.Note : "");
            shapeChoose.Rename(s == null ? "Choose a file" : "Replace"); shapeRemove.Show(s != null); turn.parent.Show(s != null); frontRow.Show(s != null);
            if (s != null) Fail(shapeError, null);
        }

        private static string Cm(double m) => Math.Max(1, Math.Round(m * 100)) + " cm";
        private void ShowSize()
        {
            bool on = Item.Format.Decor != null || Item.UsesShape;
            sizeBox.Show(on);
            if (!on) return;
            double[] s = Item.Size(); double wanted = Math.Min(Item.MaxHeight, Item.Height ?? Item.UsualHeight);
            sizeHint.Show(s != null);
            if (s != null) sizeHint.text = Item.Format.IsSurface ? Facts.Repeats(Item, s) : (Item.Format.Id == "floor_sticker" ? Cm(s[1]) + " long and " + Cm(s[0]) + " wide" : Cm(s[1]) + " tall and " + Cm(s[0]) + " wide") + (Item.UsesShape ? ", " + Cm(s[2]) + " deep" : "") + "."
                + (s[1] < wanted - .005 ? " It is so wide that it was made smaller to fit." : Item.Format.Id == "cutout" ? " An adult is about 170 cm." : "");
            ShowNumbers();
        }

        // ---- pictures

        private void SetPicture(string path, string side, Action<Pic> set, double angle) => Try("", () => { Pic p = PictureUse.Fit(Item, side, Pic.Load(path)); SetPicture(p, set, angle); if (PictureUse.Told(new[] { p }) is string t) Say(t, true); });
        private void SetPicture(Pic p, Action<Pic> set, double angle)
        {
            if (Item.Format.IsSet) { set(p); SetSide(Item.Format.Boxed && p == Item.Spine ? "Box" : Item.Format.Id == Sets.Cards ? (Item.Back == p ? "Back" : "Pack") : "Machine card"); Touch(); ShowPictures(); TurnTo(0); return; }
            if (Item.Format.Silhouette)
                try { var c = p.Charm; }
                catch (Exception ex) { throw new Exception("That picture cannot be used: " + ex.Message + "."); }
            set(p); Touch(); ShowPictures(); NoSide(); TurnTo(angle);
        }
        public void SetCover(string p) => cover.Chosen(p);
        public void SetBack(string p) => back.Chosen(p);
        public void SetSpine(string p) => spine.Chosen(p);

        private void ShowPictures()
        {
            Format f = Item.Format;
            cover.CanCrop = Item.Cover != null && new ArtSession(Item, "cover").CanCrop; back.CanCrop = Item.Back?.Edit == null || Item.Back.Edit.Base != null; spine.CanCrop = (Item.Spine ?? Item.Usual) != null && (Item.Spine?.Edit == null || Item.Spine.Edit.Base != null);
            cutPicture.Show(Item.Cover != null && PictureUse.Cover(Item).Cut);
            if (f.IsSet)
            {
                bool cards = f.Id == Sets.Cards;
                picturesTitle.text = cards ? "Pack and box" : "Machine card";
                cover.Rename(cards ? "Pack picture" : "Banner picture", cards ? "Taken from your rarest card. Click to choose another picture" : "Made from your prizes. Click to choose a wide picture instead");
                if (cards)
                {
                    cover.Show(Item.Cover, 236 * 832 / 1324f, 236); spine.Rename("Box", "Made from the pack picture");
                    double wide = Item.Spine != null && Item.Spine.Image.PixelWidth >= Item.Spine.Image.PixelHeight * 1.2 ? 1580 / 960.0 : f.SideShape; spine.Show(Item.Spine, (float)(165 * wide), 165, Item.Usual);
                }
                else cover.Show(Item.Cover, 440, 440 * 352 / 1024f);
                coverHint.text = cards ? "The pack picture is printed on the booster pack, with your title over it. Best size: 832 x 1324. The box shows its upper part. Press Crop under Box to choose another part, or give it a picture of its own: 790 x 960 beside the title, or 1580 x 960 for all of the front." : "The card behind the machine's window. It also shows your title, the prizes and the price. Best size: 1024 x 352.";
                Fail(coverError, null);
                if (cards)
                {
                    // the back of the cards: a picture kept as back.png in the item's folder
                    back.Show(true); back.Rename("Card back", Item.Back == null ? "Shown on the back of every card. Click to choose a picture" : "Click to choose another picture");
                    back.Show(Item.Back, 119, 166);
                    if (Item.Back == null) coverHint.text += " Your cards wear the game's own back until you add a card back. Best size: 756 x 1056.";
                }
                else back.Show(false);
                foreach (Choice r in sides.Children()) if ((string)r.Tag == "Back") r.Show(cards && Item.Back != null);
                SetSide(preview.Side == "Back" && Item.Back == null ? First : preview.Side ?? First); ShowSeries(); ShowSize();
                return;
            }
            double h = 250, w = h * f.W / f.H, bh = 165; bool deco = f.Decor != null, shape = Item.UsesShape, key = f.Silhouette;
            if (key && Item.Cover != null)
                try { var c = Item.Cover.Charm; }
                catch (Exception ex) { Item.Cover = null; Fail(coverError, "That picture cannot be used: " + ex.Message + "."); }
            picturesTitle.text = deco || key ? "Picture" : "Pictures";
            cover.Rename(deco || key ? "Picture" : "Cover", shape ? "Made from your model. Click to choose a picture instead" : key ? "Click to choose a PNG with a transparent background" : deco ? "Click to choose your picture" : "Click to choose your cover");
            if (deco || key)
            {
                // Decorations take the shape of their picture.
                double shown = Item.Cover != null ? (double)Item.Cover.Image.PixelWidth / Item.Cover.Image.PixelHeight : shape || key ? 1 : .707;
                h = Math.Min(250, 440 / shown); w = h * shown;
                cover.Show(Item.Cover, (float)w, (float)h);
                if (Item.PictureReady) Fail(coverError, null);
                bool solid = Item.Cover != null && Item.Cover.Outline.X.Length == 4;
                coverHint.text = key ? (f.Id == "acrylic_stand" ? StandHint() : KeyHint()) : shape ? "This is what the store shows. PNG or JPG."
                    : f.Id == "cutout" ? (solid ? "This picture has no see-through background, so the cutout is a plain rectangle. For a cut shape, use a PNG with a transparent background." : "Use a PNG with a transparent background. It is cut out around the edge, with a thin white border.")
                    : f.Id == "floor_sticker" ? "Any shape. A PNG with a transparent background is cut out around its edge." : f.IsSurface ? Facts.SurfaceHint(Item) : "Any shape, nothing is cut off. PNG or JPG, about 1000 x 1414 for a normal poster.";
                preview.Show(Item); Redraw(); ShowSize();
                return;
            }
            cover.Show(Item.Cover, (float)w, (float)h); spine.Rename(f.SideName, f.CardShape > 0 ? "Made from the title" : f.Boxed ? "Made from the cover" : ""); back.Rename(f.BackName, f.BackShape > 0 ? "Like the front" : "Made from the cover");
            double cw = 200; if (f.BackShape > 0) { h *= cw / w; w = cw; cover.Show(Item.Cover, (float)w, (float)h); } if (f.BackShape > 0) back.Show(Item.Back, (float)cw, (float)(cw / f.BackShape)); else back.Show(Item.Back, (float)(bh * f.W / f.H), (float)bh);
            if (f.Boxed) { cover.Show(Item.Cover, (float)(h * PictureUse.Cover(Item).Aspect), (float)h); spine.Show(Item.Spine, (float)(bh * f.SideShape), (float)bh, Item.Cover); } else if (f.CardShape > 0) spine.Show(Item.Spine, (float)cw, (float)(cw / f.CardShape)); else spine.Show(Item.Spine, (float)(Item.Spine != null ? bh * f.D / f.H : Math.Max(28, bh * f.D / f.H)), (float)bh);
            if (shape && Item.PictureReady) Fail(coverError, null);
            string hint = shape ? "The cover is what the order site and menus show." : "Best size: " + f.CoverHint + " or the same shape. PNG or JPG.";
            if (Item.Cover != null)
            {
                double a = (double)Item.Cover.Image.PixelWidth / Item.Cover.Image.PixelHeight / (f.W / f.H);
                if (f.Id == "dakimakura") hint = "The full pillow, " + f.CoverHint + ", is used on display stands. " + (Item.Spine == null ? "The box shows its upper part. Press Crop under Box to choose another part, or give it a picture of its own." : "The box has a picture of its own.");
                else if (a > 1.12) hint = "Your cover is wider than a " + f.Word + ", so its sides are cut off as shown. Best size: " + f.CoverHint + ".";
                else if (a < .88) hint = "Your cover is taller than a " + f.Word + ", so its top and bottom are cut off as shown. Best size: " + f.CoverHint + ".";
                Fail(coverError, null);
            }
            if (f.CardShape > 0) hint += " The cover is printed on the product itself. The card at the top of the bag has its own picture."; else if (f.HasSpine && Item.Spine == null) hint += " An empty spine is filled from the cover.";
            coverHint.text = hint;
            preview.Show(Item); Redraw(); ShowSize();
        }

        private string KeyHint()
        {
            if (Item.Cover == null) return "The charm is cut out around your picture, in clear acrylic with a thin white border. Your title goes on the card of its pack.";
            Charm c = Item.Cover.Charm; string N(double v) => Math.Round(v * 100, 1).ToString(CultureInfo.InvariantCulture);
            return (c.Solid ? "This picture has no see-through background, so the charm is a plain rectangle. For a cut shape, use a PNG with a transparent background."
                : c.Dropped ? "Some parts were too far from the rest to hold on to, so they were left out. Move them closer in your picture to keep them."
                : "Cut out around your picture, in clear acrylic with a thin white border.") + " The charm is " + N(c.Width) + " x " + N(c.Height) + " cm.";
        }

        private string StandHint()
        {
            if (Item.Cover == null) return "The stand is cut out around your picture, in clear acrylic on a base. Your title goes on the header card of its pack.";
            Charm c = Item.Cover.StandCharm; string N(double v) => Math.Round(v * 100, 1).ToString(CultureInfo.InvariantCulture);
            double h = .0864, w = h * c.Width / Math.Max(.001, c.Height);
            return (c.Solid ? "This picture has no see-through background, so the stand is a plain rectangle. For a cut shape, use a PNG with a transparent background."
                : c.Dropped ? "Some parts were too far from the rest to hold on to, so they were left out. Move them closer in your picture to keep them."
                : "Cut out around your picture, in clear acrylic on a base, with a thin white border.") + " The stand is " + N(w) + " x " + N(h) + " cm.";
        }

        public void AddPages(string[] files)
        {
            if (files.Length == 0) return;
            var failed = new List<string>();
            foreach (string f in Item.Sorted(files.Where(Pic.IsPicture)))
                try { Item.Pages.Add(PictureUse.Pages(Item).Fit(Pic.Load(f))); Item.PagesChanged = true; } catch (Exception) { failed.Add(Path.GetFileName(f)); }
            Touch(); ShowPages();
            string told = PictureUse.Told(Item.Pages);
            if (failed.Count > 0) Say("These could not be read and were left out: " + string.Join(", ", failed), false); else if (told != null) Say(told, true);
        }

        private VisualElement pagesTools, pagesApart, pagesLook; private Button readBook, fullPages; private Action<bool> showFull; private Label pagesApartText;
        private PageList Pages => new PageList(Item);
        private void ShowPages()
        {
            PageList list = Pages; pagesTools.Show(list.Book); fullPages.Show(list.Book); showFull(Item.FullPages); pagesLook.Show(list.Book && Item.Pages.Count > 0); readBook.Show(Item.Pages.Count > 0); pagesApartText.text = list.Book ? list.Warning : ""; pagesApart.Show(pagesApartText.text.Length > 0);
            string kind = Item.Format.Pages ?? "Pages";
            pagesTitle.text = kind + (Item.Pages.Count > 0 ? " (" + Item.Pages.Count + ")" : "");
            pagesEmpty.text = kind == "Pages" ? "Optional. Add all pages in one go, and they are put in order by file name." : "Optional. Add screenshots, and they are put in order by file name.";
            pagesEmpty.Show(Item.Pages.Count == 0);
            pages.Clear();
            for (int i = 0; i < Item.Pages.Count; i += list.Long(i))
            {
                int n = i; bool two = list.Two(n); string which = two ? "pages " + (n + 1) + " and " + (n + 2) : "page " + (n + 1);
                VisualElement pic = Tap(() => EnlargePage(n)).Size(two ? 172 : 118, 122); pic.tooltip = "See it large";
                if (two) foreach (int h in new[] { n + 1, n }) { BitmapSource b = Item.Pages[h].Image; VisualElement half = Col().Size(122f * b.PixelWidth / b.PixelHeight, 122); half.pickingMode = PickingMode.Ignore; half.Picture(b.Texture); pic.Add(half); } else pic.Picture(Item.Pages[i].Image.Texture, true);
                Button B(string icon, string what, bool on, Action act) { VisualElement k = icon == "edit" ? Sign(icon) : new HsIcon(icon); k.style.width = k.style.height = icon == "edit" ? 18 : 16; Button b = Tap(act, k).Size(28, 28); b.tooltip = what; b.SetEnabled(on); return b; }
                VisualElement row = Row().Put(B("chevron-left", "Move " + which + " earlier", n > 0, () => Move(n, -1)), B("edit", (list.Book ? "Panels, bubbles and text on " : "Put text on ") + which, true, () => Edit(Pages.Open(n), PagesEdited)), B("close", "Remove " + which, true, () => { Pages.Remove(n); PagesEdited(); }), B("chevron-right", "Move " + which + " later", n + list.Long(n) < Item.Pages.Count, () => Move(n, 1)));
                row.style.justifyContent = Justify.Center;
                pages.Add(Col().Gap(0, 10, 10).Put(pic, list.Book ? Number(two ? (n + 1) + " and " + (n + 2) : (n + 1).ToString()) : null, row));
            }
            Label Number(string s) { Label l = Text(s, 13, false, Soft, false).Gap(3); l.style.alignSelf = Align.Center; return l; }
        }
        public void Move(int n, int by) { Pages.Move(n, by); PagesEdited(); }
        private void PagesEdited() { Item.PagesChanged = true; Touch(); ShowPages(); }

        // ---- tags and numbers

        private void ShowTags()
        {
            tags.Clear();
            foreach (string t in Rules.Tags.Concat(Item.Tags.Where(x => !Rules.Tags.Contains(x))).ToList())
            {
                Choice c = null;
                c = new Choice(t == "scifi" ? "sci-fi" : t.Replace('_', ' '), () => { c.On = !c.On; if (c.On) Item.Tags.Add(t); else Item.Tags.Remove(t); Touch(); }) { On = Item.Tags.Contains(t) };
                tags.Add(c.Pad(4, 12));
            }
        }
        private void AddTag()
        {
            foreach (string t in tag.Value.Split(','))
            {
                string s = Regex.Replace(t.Trim().ToLowerInvariant(), "\\s+", "-");
                if (s == "sci-fi") s = "scifi"; if (s == "slice-of-life") s = "slice_of_life";
                if (s.Length > 0 && !Item.Tags.Contains(s)) { Item.Tags.Add(s); Touch(); }
            }
            tag.Value = ""; ShowTags();
        }
        private static int? Yen(string v) => int.TryParse(v, out int n) && n > 0 ? n : (int?)null;

        private void ShowNumbers()
        {
            int autoRetail = Item.Format.Retail(Item.Heat), price = Item.Retail ?? autoRetail, autoCost = Rules.Wholesale(price, Item.Heat), cost = Item.Wholesale ?? autoCost, gain = price - cost;
            retail.Hint = "Automatic: " + autoRetail.ToString("N0"); wholesale.Hint = "Automatic: " + autoCost.ToString("N0");
            Format f = Item.Format;
            priceHint.text = f.IsSurface ? "You pay this once. Then it is yours for every room, and you can change back at any time." : f.Decor != null ? "What one costs in the store. You get half of it back if you sell it."
                : f.Id == Sets.Gacha ? "What one turn of the machine costs. You pay half of that for each capsule, " + (Sets.Big(Item.Kind) ? 30 : 50) + " in a carton."
                : f.Id == Sets.Cards ? "You pay about half of this for a pack. A box of 20 costs customers a little less than 20 packs."
                : gain > 0 ? "You earn about \u00A5" + gain.ToString("N0") + " on every copy sold at list price. Prices drift a little with demand." : "At this price you lose money on every copy. Raise the list price or lower what you pay.";
            priceHint.style.color = f.Decor == null && !f.IsSet && gain <= 0 ? Bad : Soft;
            string[,] rows = Facts.Of(Item);
            facts.Clear();
            for (int i = 0; i < rows.GetLength(0); i++)
            {
                Label a = Text(rows[i, 0], 15, false, Soft), b = Text(rows[i, 1], 15, true); a.style.width = 96; a.style.flexShrink = 0; b.style.flexShrink = 1; b.style.flexGrow = 1; b.style.flexBasis = 0;
                VisualElement r = Row().Gap(0, 0, 7).Put(a, b); r.style.alignItems = Align.FlexStart; facts.Add(r);
            }
            Heading();
        }

        private void ShowMore(bool on) { moreBox.Show(on); more.Rename(on ? "Hide more options" : "More options: popularity, quality, customers"); }

        // ---- saving

        public void Save() => Save(null);
        private void Save(Action then)
        {
            if (busy) return;
            bool noTitle = Item.Title.Length == 0;
            Fail(titleError, noTitle ? "Give your item a title." : null);
            VisualElement at = null; string wrong = null, idWrong = Item.IdProblem();
            Fail(idError, idWrong);
            if (Item.Format.IsSet)
            {
                bool cards = Item.Format.Id == Sets.Cards; string one = cards ? "card" : "prize";
                int bare = Item.Entries.Count(e => e.Art == null && !(e.Shape != null && Item.Kind == "minifig"));
                string set = cards && Item.Entries.Count < Sets.MinCards ? "Add at least 5 cards. A pack holds 5 different ones." : Item.Entries.Count == 0 ? "Add at least one prize." : bare > 0 ? (bare == 1 ? "One " + one + " has no picture yet." : bare + " " + one + "s have no picture yet.") : null;
                Fail(coverError, null); Fail(shapeError, null); Fail(entryError, set);
                if (set != null) { wrong = set; at = setBox; } else if (noTitle) { wrong = "It still needs a title."; at = title; }
            }
            else
            {
                bool plain = Item.Format.Decor != null || Item.Format.Silhouette, noShape = Item.UsesShape && Item.Shape == null, noPicture = !Item.UsesShape && Item.Cover == null;
                Fail(shapeError, noShape ? "Add a 3D model file." : null);
                Fail(coverError, noPicture ? (plain ? "Add a picture. There is nothing to show without one." : "Add a cover picture. The game cannot show the item without one.") : null);
                if (noShape || noPicture || noTitle)
                {
                    wrong = "It still needs " + string.Join(" and ", new[] { noShape ? "a 3D model" : null, noPicture ? (plain ? "a picture" : "a cover") : null, noTitle ? "a title" : null }.Where(x => x != null)) + ".";
                    at = noShape ? shapeBox : noPicture ? slots : title;
                }
            }
            if (wrong == null && idWrong != null) { wrong = idWrong; at = itemId; }
            if (wrong != null) { HsSfx.Error(); Say("Not saved yet. " + wrong, false); if (at == title) title.Focus(); Root.schedule.Execute(() => scroll.ScrollTo(at)); return; }

            Work("Saving\u2026", () => Try("The item could not be saved. ", () =>
            {
                Item.Save(Plugin.ItemsDir);
                Dirty = false;
                string error = Item.On ? Live.Update(Item.Dir) : null;
                Fill(); RefreshList();
                if (error != null) Say("Saved, but the game cannot use it yet: " + error + ".", false);
                else Say(Item.On ? "Saved. It is in the store now, under Custom." : "Saved. It is switched off, so the store does not have it.", true);
                visit.Show(Item.On && error == null);
                then?.Invoke();
            }));
        }

        /// Says what is going on, lets the page show it, and then does it: drawing cards and packs takes a moment.
        private void Work(string what, Action act)
        {
            busy = true; Say(what, true); save.SetEnabled(false);
            Root.schedule.Execute(() => { try { act(); } finally { busy = false; save.SetEnabled(true); } }).StartingIn(60);
        }

        private void Visit() => Store.Leave(this, ui, Item.Format.IsSurface ? Store.Rooms : Item.Format.Decor != null ? Store.Decor : Item.Format.Id == Sets.Gacha ? Store.Toys : Store.Goods);

        private void Toggle() { if (busy) return; Work("One moment\u2026", () => Try("The item could not be switched. ", () =>
        {
            string old = Item.Dir;
            Item.Switch(!Item.On);
            string error = null;
            if (Item.On) error = Live.Update(Item.Dir); else Live.Withdraw(old);
            Fill(); RefreshList();
            Say(error != null ? "Switched on, but the game cannot use it yet: " + error + "." : Item.On ? "Switched on. It is in the store now, under Custom." : "Switched off. The store no longer has it. What your shop still has of it disappears the next time you load the save.", error == null);
        })); }

        private void Duplicate() => LeaveItem(() => Try("The item could not be duplicated. ", () =>
        {
            Item copy = Item.Copy(Item.Dir);
            Open(copy); Touch(); Say("This is a copy. It gets a folder when you save it.", true);
        }));

        private void Delete()
        {
            if (busy) return;
            string text = Item.Format.Id == Sets.Cards ? "The set goes to the Recycle Bin. Its cards leave your binder and decks, and its packs and boxes your shop, the next time you load the save." : Item.Format.Id == Sets.Gacha ? "The series goes to the Recycle Bin. Machines loaded with it are empty the next time you load the save." : Item.Format.IsSurface ? "The item goes to the Recycle Bin. Rooms that wear it get their old look back the next time you load the save." : Item.Format.Decor != null ? "The item goes to the Recycle Bin. Any you have in your shop disappear the next time you load the save." : "The item goes to the Recycle Bin. Copies on your shop's shelves disappear the next time you load the save, and unopened boxes of it can no longer be used.";
            HsConfirm.Show(Root, "Delete \u201C" + Item.Name + "\u201D?", text, "Delete item", () => Try("The item could not be deleted. ", () =>
            {
                string name = Item.Name, dir = Item.Dir;
                Item.Recycle(dir, true); Live.Withdraw(dir);
                RefreshList(); Open(new Item()); Say(name + " was moved to the Recycle Bin.", true);
            }), true, "Cancel");
        }

        // ---- the list

        private int drawn;
        public void RefreshList()
        {
            int draw = ++drawn;
            foreach (Texture2D t in thumbs) UnityEngine.Object.Destroy(t);
            thumbs.Clear(); list.Clear(); rows.Clear(); heads.Clear(); var faults = new Dictionary<string, int>();
            List<Item> all = ItemFolders.All().Select(d => Item.Load(d, false)).ToList();
            foreach (var part in Folds.Of(all))
            {
            string under = part.Key; int head = list.childCount;
            foreach (Item it in part.Value)
            {
                string dir = it.Dir; bool twin = it.On && all.Any(o => o != it && o.On && o.Id == it.Id);
                VisualElement pic = Col().Size(38, 50).Round(4).Back(Panel).Gap(0, 10); pic.style.flexShrink = 0;
                bool there = Thumb(pic, Item.Find(dir, "cover") ?? Item.Find(dir, "pack") ?? Item.Find(dir, "header"), thumbs, () => draw == drawn, RefreshList);
                bool broken = twin || it.Problem != null || it.Format.IsSet && it.Entries.Count == 0 || !there && !it.Format.IsSet && !(it.Format.Id == "prop" && Shape3D.Find(dir) != null);
                if (broken) faults[under] = (faults.TryGetValue(under, out int f0) ? f0 : 0) + 1;
                VisualElement text = Col().Put(Text(it.Name, 15, true, null, false), Text(twin ? "Same ID as another item" : broken ? "Needs fixing" : it.Format.Name + (it.On ? "" : ", off"), 14, false, broken ? Bad : Soft, false)); text.style.flexShrink = 1; text.style.flexGrow = 1; text.style.minWidth = 0;
                Button b = Tap(() => { if (dragged) { dragged = false; return; } if (dir != Item.Dir) LeaveItem(() => Open(Item.Load(dir, true))); }, pic, text).Pad(6, 8).Gap(0, 0, 3); b.style.justifyContent = Justify.FlexStart; b.style.opacity = it.On ? 1 : .6f; b.userData = dir; b.style.marginLeft = Folds.Depth(under) * 10; rows.Add((b, under)); CanDrag(b, dir, it.Name);
                list.Add(b);
            }
            if (under.Length == 0) continue;
            string folder = under; var arrow = new HsIcon("chevron-down"); arrow.style.width = arrow.style.height = 16; arrow.style.marginRight = 8; arrow.style.flexShrink = 0;
            Label about = Text("", 14, false, Soft, false); VisualElement words = Col().Put(Text(Folds.Name(folder), 15, true, null, false), about); words.style.flexShrink = 1; words.style.flexGrow = 1; words.style.minWidth = 0;
            Button fold = Tap(() => { Folds.Turn(folder); Fold(); }, arrow, words).Pad(6, 8); fold.style.justifyContent = Justify.FlexStart; fold.style.flexGrow = fold.style.flexShrink = 1; fold.style.minWidth = 0;
            VisualElement pen = Sign("edit"); pen.style.width = pen.style.height = 18; Button change = Tap(() => EditFolder(folder), pen).Size(28, 28); change.style.flexShrink = 0; change.tooltip = "Rename, fill or remove this folder";
            VisualElement line = Row().Round(8).Gap(4, 0, 3).Put(fold); bool main = folder == Folds.Other || Folds.Depth(folder) == 1; if (!main) { Button plus = Tap(() => NewIn(folder), Text("+", 20, true)).Size(28, 28); plus.style.flexShrink = 0; plus.style.justifyContent = Justify.Center; plus.tooltip = "New item in " + Folds.Name(folder); line.Put(plus); } if (folder != Folds.Other) line.Put(change); line.style.marginLeft = (Folds.Depth(folder) - 1) * 10; line.style.flexShrink = 0;
            if (main) { Button add = Tap(() => NewIn(folder), Text("+  New item", 15, true, Berry, false)).Pad(6, 8).Gap(0, 0, 3, 10); add.style.justifyContent = Justify.FlexStart; list.Insert(head, add); rows.Add((add, folder)); }
            list.Insert(head, line); rows.Add((line, Folds.Outer(folder))); heads[folder] = (arrow, about, all.Count(i => Folds.In(i, folder)));
            }
            foreach (var h in heads) h.Value.Item2.text = Folds.About(h.Key, h.Value.Item3, faults.Where(f => (f.Key + "/").StartsWith(h.Key + "/", StringComparison.OrdinalIgnoreCase)).Sum(f => f.Value));
            Fold();
            listEmpty.Show(all.Count == 0);
            SelectCurrent();
        }
        private readonly List<(VisualElement, string)> rows = new List<(VisualElement, string)>(); private readonly Dictionary<string, (VisualElement, Label, int)> heads = new Dictionary<string, (VisualElement, Label, int)>();
        /// Shows and hides the items by which folders are open.
        private void Fold()
        {
            foreach (var r in rows) r.Item1.Show(!Folds.Hidden(r.Item2));
            foreach (var h in heads) h.Value.Item1.style.rotate = new Rotate(new Angle(Folds.Closed(h.Key) ? -90 : 0));
        }
        private void SelectCurrent() { if (!built) return; foreach (VisualElement e in list.Children()) e.Back(Item.Dir != null && (string)e.userData == Item.Dir ? White : None); }

        /// Shows a small picture, now or as soon as it is read, while `wanted`. Its texture goes to `keep`, to be destroyed with the list.
        /// False when it is known that there is none; when that only turns out later, `none` is called.
        private static bool Thumb(VisualElement at, string path, List<Texture2D> keep, Func<bool> wanted, Action none = null)
        {
            void Show(BitmapSource i) { if (i == null) { none?.Invoke(); return; } Texture2D t = i.Copy(); keep.Add(t); at.Picture(t); }
            if (!Thumbs.Get(path, out BitmapSource img, Dialogs.Post, i => { if (wanted()) Show(i); })) return true;
            if (img != null) Show(img);
            return img != null;
        }

        // ---- small things

        private static void Fail(Label l, string text) { l.text = text ?? ""; l.Show(text != null); }
        private void Say(string text, bool good) { status.text = text; status.style.color = good ? Good : Bad; status.Show(text.Length > 0); visit.Show(false); }
        private void Try(string what, Action act)
        {
            try { act(); }
            catch (UnauthorizedAccessException) { Say(what + "Windows did not allow writing to the items folder.", false); }
            catch (Exception ex) { Plugin.Log.LogDebug(ex); Say(what + ex.Message, false); }
        }

        /// A place for one picture.
        private class Slot : VisualElement
        {
            public Action<string> Chosen; public Action Removed, Make, Enlarge, Crop; public bool CanCrop = true;
            private readonly Button button, large, crop; private readonly Label empty, label; private readonly Button remove; private string what = "";
            public Slot()
            {
                this.Gap(0, 20); style.flexShrink = 0;
                empty = Text("", 15, false, Soft); empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                button = Tap(() => Dialogs.Choose("Choose the " + what.ToLower(), Dialogs.Pictures, false, f => Chosen(f[0])), empty).Pad(6, 6); button.style.alignSelf = Align.FlexStart; button.style.overflow = Overflow.Hidden;
                button.RegisterCallback<PointerEnterEvent>(_ => Rim(Berry)); button.RegisterCallback<PointerLeaveEvent>(_ => Rim(Edge));
                remove = Link("Remove", () => Removed()).Gap(0, 0, 0, -8); remove.style.alignSelf = Align.FlexStart;
                Button make = Link("Make", () => Make()).Gap(0, 0, 0, -8); make.style.alignSelf = Align.FlexStart;
                large = Link("Enlarge", () => Enlarge()).Gap(0, 0, 0, -8); large.style.alignSelf = Align.FlexStart;
                this.Put(button, label = Text("", 15, true).Gap(7), make, crop = Link("Crop", () => Crop()).Gap(0, 0, 0, -8), large, remove); crop.style.alignSelf = Align.FlexStart; crop.tooltip = "Choose which part of the picture shows";
            }
            private bool full;
            private void Rim(Color c) => button.Border(full ? 0 : 1.5f, c);
            public string Name => what; public void Rename(string text, string emptyText) { what = label.text = text; empty.text = emptyText; }
            /// `usual` is what the game shows while there is no picture: its upper part.
            public void Show(Pic pic, float w, float h, Pic usual = null)
            {
                bool own = pic != null; full = own || usual != null; button.Size(w, h).Back(full ? None : White); Rim(Edge);
                button.Picture((pic ?? usual)?.Image.Texture); if (!own && full) button.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Top); empty.Show(!full); large.visible = remove.visible = own; crop.Show(full && CanCrop);
            }
        }
    }
}
