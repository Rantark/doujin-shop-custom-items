using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hshop.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems.Maker
{
    using ItemMaker;
    using Item = ItemMaker.Item;
    using static Kit;

    /// The prizes of a capsule toy series or the cards of a set, and the turning model.
    internal partial class MakerScreen
    {
        private Entry current;
        private Label entryTitle, entryEmpty, entryError, entryHint;
        private VisualElement tiles, entryForm;
        private Button finished; private Action<bool> showFinished;
        private float seriesAt;
        private bool Cards => Item.Format.Id == Sets.Cards;

        private VisualElement Entries()
        {
            entryTitle = Text("", 22, true); entryTitle.style.flexGrow = 1;
            finished = Check("My pictures are finished cards, so don't add a frame", v => { Item.Finished = v; Touch(); RefreshEntries(); }, out showFinished); finished.style.marginTop = 10;
            return Col().Put(
                Row().Gap(34, 0, 10).Put(entryTitle, Small("Make pictures", () => Draw(new List<PictureUse> { PictureUse.Entry(Item) }, null, true, (f, at) => AddEntries(f, PictureUse.Entry(Item)))).Gap(0, 6), Small("Add pictures", () => Dialogs.Choose(Cards ? "Choose one or more pictures, each becomes a card" : "Choose one or more pictures, each becomes a prize", !Cards && Item.Kind == "minifig" ? "Pictures and 3D models|" + Dialogs.Pictures.Split('|')[1] + ";" + Dialogs.Models.Split('|')[1] : Dialogs.Pictures, true, f => AddEntries(f)))),
                Col().Back(Panel).Round(8).Pad(12, 12).Put(entryEmpty = Hint(""), tiles = Row(true)),
                entryError = Error(), entryHint = Hint("").Gap(10), finished, entryForm = Col().Gap(16));
        }

        private void OpenEntries() { current = Item.Entries.OrderBy(e => e.No).FirstOrDefault(); Fail(entryError, null); RefreshEntries(); }
        private void Select(Entry e) { current = e; RefreshEntries(); Selected(); }
        private void Selected() { if (preview.Side != First) { SetSide(First); TurnTo(-24); } ShowSeries(); }
        private void Changed() { Touch(); ShowNumbers(); }

        public void AddEntries(string[] files, PictureUse use = null)
        {
            if (files.Length == 0) return;
            var failed = new List<string>(); Entry first = null;
            foreach (string f in Item.Sorted(files))
                try
                {
                    bool shape = !Cards && Item.Kind == "minifig" && Shape3D.IsModel(f);
                    if (!shape && !Pic.IsPicture(f)) continue;
                    Entry n = Item.Add(shape ? null : use != null ? use.Crop(Pic.Load(f)) : PictureUse.Entry(Item).Fit(Pic.Load(f)), Nice(Path.GetFileNameWithoutExtension(f)));
                    if (shape) try { SetShape(n, f); } catch { Item.Entries.Remove(n); throw; }
                    first = first ?? n;
                }
                catch (Exception ex) { failed.Add(ex.Message); }
            if (first != null) { current = first; Fail(entryError, null); Changed(); RefreshEntries(); Selected(); }
            string told = PictureUse.Told(Item.Entries.Select(x => x.Own));
            if (failed.Count > 0) Say("Left out: " + string.Join(" ", failed), false); else if (first == null) Say("There were no pictures in that.", false); else if (told != null) Say(told, true);
        }

        /// A first name from the file name; numbers and camera names are no names.
        private static string Nice(string file)
        {
            string s = Regex.Replace(file.Replace('_', ' ').Replace('-', ' '), "\\s+", " ").Trim();
            if (s.Count(char.IsLetter) < 2 || s.Length > 40 || Regex.IsMatch(s, "^(prizes|badges|cards full|cards art|img|image|dsc|screenshot|untitled|page|p)?\\s*[0-9 ()]+$", RegexOptions.IgnoreCase)) return "";
            return char.ToUpper(s[0]) + s.Substring(1);
        }

        private static void SetShape(Entry e, string file) { e.Shape = Shape3D.Load(file); e.Turn = e.Tilt = 0; e.Portrait(); }
        private string Label(Entry e) => e.Name.Length > 0 ? e.Name : e.NameJa.Length > 0 ? e.NameJa : (Cards ? "Card " : "Prize ") + e.No;

        private void RefreshEntries()
        {
            if (current != null && !Item.Entries.Contains(current)) current = Item.Entries.FirstOrDefault();
            entryTitle.text = (Cards ? "Cards" : "Prizes") + (Item.Entries.Count > 0 ? " (" + Item.Entries.Count + ")" : "");
            entryEmpty.text = Cards ? "Add your pictures in one go. Each one becomes a card." : Item.Kind == "minifig" ? "Add pictures or 3D models in one go. Each one becomes a prize." : "Add your pictures in one go. Each one becomes a prize.";
            entryEmpty.Show(Item.Entries.Count == 0); finished.Show(Cards); showFinished(Item.Finished);
            entryHint.text = Cards ? (Item.Finished ? "Best size: 756 x 1056. PNG or JPG." : "Any picture works, the middle of it is shown. The frame, name and numbers are drawn for you.") + " A pack holds 5 cards, so a set needs at least 5."
                : Item.Kind == "badge" ? "The middle of each picture is printed on a round badge. The game's own series have 6 prizes."
                : Item.Kind == "minifig" ? "A prize with a 3D model becomes a small figure, one with only a picture an acrylic stand. The game's own series have 6 prizes."
                : "Use PNGs with a transparent background, each is cut out around its edge. The game's own series have 6 prizes.";
            tiles.Clear();
            foreach (Entry x in Item.Entries.OrderBy(q => q.No))
            {
                Entry e = x; bool round = !Cards && Item.Kind == "badge";
                VisualElement pic = Col().Size(82, Cards ? 114 : 82).Round(round ? 41 : 4); if (e.Art != null) pic.Picture(e.Art.Image.Texture, !Cards && !round);
                Label name = Text(Label(e), 14, true, null, false).Gap(4), under = Text(Cards ? Sets.RarityNames[e.Power] : e.Secret ? "Secret" : " ", 13, false, Soft, false);
                foreach (Label l in new[] { name, under }) { l.style.width = 88; l.style.unityTextAlign = TextAnchor.UpperCenter; }
                Button b = Tap(() => { if (current != e) Select(e); }, pic, name, under).Pad(6, 4).Gap(0, 6, 6); b.style.flexDirection = FlexDirection.Column; b.Back(e == current ? White : None).Border(1.5f, e == current ? Berry : None);
                tiles.Add(b);
            }
            EntryForm();
        }

        private void EntryForm()
        {
            entryForm.Clear();
            Entry e = current; entryForm.Show(e != null);
            if (e == null) return;
            string one = Cards ? "card" : "prize";
            Label head = Text((Cards ? "Card " : "Prize ") + e.No, 18, true); head.style.flexGrow = 1;
            VisualElement row = Row().Gap(0, 0, 10).Put(head, Link("Remove", () =>
            {
                List<Entry> all = Item.Entries.OrderBy(q => q.No).ToList(); int at = all.IndexOf(e);
                Item.Entries.Remove(e); current = all.Count > 1 ? all[at + 1 < all.Count ? at + 1 : at - 1] : null;
                Changed(); RefreshEntries(); Selected();
            }));
            void Choose(string what, string filter, Action<string> set) => One(what, filter, f => Try("", () => { set(f); Changed(); RefreshEntries(); Selected(); if (PictureUse.Told(Item.Entries.Select(x => x.Own)) is string t) Say(t, true); }));
            if (!Cards && Item.Kind == "minifig")
            {
                if (e.Shape != null) row.Add(Link("Remove model", () => { e.Shape = null; e.Art = e.Own; Changed(); RefreshEntries(); Selected(); }));
                row.Add(Small(e.Shape == null ? "Add 3D model" : "Replace model", () => Choose("Choose a 3D model", Dialogs.Models, f => SetShape(e, f))).Gap(0, 0, 0, 6));
            }
            if (e.Art != null) row.Add(Link("Enlarge", () => { List<Entry> all = Item.Entries.Where(q => q.Art != null).OrderBy(q => q.No).ToList(); Lay(new ZoomPanel(all.Select(q => new ZoomPanel.Shot(q.Name.Length > 0 ? q.Name : "Number " + q.No, () => q.Art)).ToList(), all.IndexOf(e))); }));
            if (e.Own != null && !PictureUse.Entry(Item).Cut) row.Add(Small("Crop", () => CropPicture(new ArtSession(Item, "", e.Own, p => e.Art = e.Own = p, PictureUse.Entry(Item)), () => { Changed(); RefreshEntries(); Selected(); })).Gap(0, 0, 0, 6));
            if (e.Own != null) row.Add(Small("Add text", () => Edit(new ArtSession(Item, Cards ? "Card " + e.No : "Prize " + e.No, e.Own, p => e.Art = e.Own = p, PictureUse.Entry(Item)), () => { Changed(); RefreshEntries(); Selected(); })).Gap(0, 0, 0, 6));
            if (e.Own != null && PictureUse.Entry(Item).Cut) row.Add(Small("Remove background", () => Draw(new List<PictureUse> { PictureUse.Entry(Item) }, e.Own, false, (f, at) => Try("", () => { e.Art = e.Own = Pic.Load(f[0]); Changed(); RefreshEntries(); Selected(); }))).Gap(0, 0, 0, 6));
            row.Add(Small(e.Own == null ? "Add picture" : "Replace picture", () => Choose("Choose a picture for this " + one, Dialogs.Pictures, f => e.Art = e.Own = PictureUse.Entry(Item).Fit(Pic.Load(f)))).Gap(0, 0, 0, 6));
            entryForm.Add(row);

            Box B(string hint, string text, Action<string> set, int max = 60) => new Box(hint, max, v => { set(v.Trim()); Changed(); Relabel(); }) { Value = text };
            entryForm.Add(Pair(Field("Name", B("Automatic: " + (Cards ? "Card " : "#") + e.No, e.Name, v => e.Name = v)), Field("Japanese name", B("Optional", e.NameJa, v => e.NameJa = v))).Gap());
            if (!Cards)
            {
                Button secret = Check("Secret prize, four times as rare and shown as a question mark", v => { e.Secret = v; Changed(); RefreshEntries(); Selected(); }, out Action<bool> show); show(e.Secret);
                entryForm.Add(secret.Gap(14));
                if (Item.Kind == "minifig" && e.Shape != null) entryForm.Add(FrontRow(Small(Shape3D.FrontText, () => SetFront(e)), Small("Tip it over", () => { e.Tilt = Shape3D.Tipped(e.Tilt); e.Portrait(); Changed(); RefreshEntries(); Selected(); }).Gap(0, 0, 0, 6)));
                return;
            }
            VisualElement rarity = Row(true), element = Row(true), stats = Row().Gap(6);
            for (int i = 0; i < 6; i++) { int n = i; rarity.Add(new Choice(Sets.RarityNames[i], () => { e.Rarity = Sets.Rarities[n]; Changed(); RefreshEntries(); Selected(); }) { On = i == e.Power }); }
            for (int i = 0; i < 5; i++) { int n = i; element.Add(new Choice(Sets.Elements[i, 1], () => { e.Element = Sets.Elements[n, 0]; Mark(element, c => (int)c.Tag == n); Changed(); Selected(); }) { On = i == Sets.ElementAt(e.ElementOrUsual), Tag = i }); }
            void Number(string name, int? value, int usual, int lo, int hi, Action<int?> set)
            {
                Box b = null; b = new Box("Automatic: " + usual, 2, v => { set(int.TryParse(v, out int q) ? (int?)Math.Max(lo, Math.Min(hi, q)) : null); Changed(); }, true) { Value = value?.ToString() };
                b.RegisterCallback<FocusOutEvent>(_ => { if (int.TryParse(b.Value, out int q)) b.Value = Math.Max(lo, Math.Min(hi, q)).ToString(); });
                b.style.width = 150; stats.Add(Col().Gap(0, 14).Put(Caption(name), b));
            }
            Number("Cost", e.Cost, Sets.Cost[e.Power], 0, 6, v => e.Cost = v); Number("Attack", e.Attack, Sets.Strength[e.Power], 0, 99, v => e.Attack = v); Number("Health", e.Health, Sets.Strength[e.Power], 1, 99, v => e.Health = v);
            entryForm.Put(Caption("Rarity").Gap(14, 0, 7), rarity, Caption("Element").Gap(6, 0, 7), element, stats, Hint("Used in duels. A turn starts with little to spend, so strong cards should cost more. Cost goes from 0 to 6.").Gap(6),
                Pair(Field("Text on the card", B("Optional", e.Flavor, v => e.Flavor = v, 160)), Field("Japanese text", B("Optional", e.FlavorJa, v => e.FlavorJa = v, 160))));
        }

        /// Only the name under the chosen picture: building everything anew would take the cursor out of the text box.
        private void Relabel()
        {
            int at = Item.Entries.OrderBy(q => q.No).ToList().IndexOf(current);
            if (at >= 0 && at < tiles.childCount) tiles[at].Q<Label>().text = Label(current);
        }

        // ---- the turning model

        private string First => Cards ? "Card" : "Prize";
        private void NoSide() { foreach (VisualElement c in sides.Children()) ((Choice)c).On = false; }
        private void SetSide(string name) { preview.Side = name; Mark(sides, c => Item.Format.IsSet && (string)c.Tag == name); }
        private void ShowSeries() { seriesAt = 0; preview.Entry = current; preview.Show(Item); Redraw(); }

        private void Look(string n)
        {
            Mark(sides, c => (string)c.Tag == n);
            if (Item.Format.IsSet) { preview.Side = n; ShowSeries(); TurnTo(n == "Box" ? -24 : 0); return; }
            bool pack = n == "In its pack";
            if (preview.Packed != pack) { preview.Packed = pack; preview.Show(Item); }
            TurnTo(pack ? -24 : n == "Front" ? 0 : n == "Back" ? 180 : Item.Format.SpineOnRight ? -90 : 90);
        }

        private double angle = -24, from, to; private float began = -1, moved; private bool stale, rough, held; private Texture2D view; private int slow = 1;

        private void TurnTo(double a, bool animate = true)
        {
            from = angle % 360; if (from - a > 180) from -= 360; if (a - from > 180) from += 360;
            to = a; if (animate) began = Time.unscaledTime; else { began = -1; angle = a; }
            Redraw();
        }
        private void Redraw() => stale = true;

        private void Stage()
        {
            Vector2 start = default; double was = 0;
            stage.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; stage.CapturePointer(e.pointerId); held = true; start = e.position; was = angle; began = -1; });
            stage.RegisterCallback<PointerMoveEvent>(e => { if (!held || !stage.HasPointerCapture(e.pointerId)) return; angle = was + (e.position.x - start.x) * .8; if (preview.Side == null || !Item.Format.IsSet) NoSide(); Redraw(); });
            stage.RegisterCallback<PointerUpEvent>(e => { held = false; stage.ReleasePointer(e.pointerId); });
            stage.RegisterCallback<PointerCaptureOutEvent>(_ => held = false);
        }

        public override void Tick(float dt)
        {
            float now = Time.unscaledTime;
            if (seriesAt > 0 && now >= seriesAt) { if (Item.Format.IsSet) ShowSeries(); else seriesAt = 0; }
            if (began >= 0)
            {
                float k = Mathf.Clamp01((now - began) / .42f); angle = from + (to - from) * (1 - Mathf.Pow(1 - k, 5)); stale = true;
                if (k >= 1) { began = -1; angle = to; }
            }
            bool moving = held || began >= 0;
            if (stale) { Draw(moving); stale = false; moved = now; }
            else if (rough && now - moved > .1f) Draw(false);   // it stands still: once more, finer
        }

        private void Draw(bool moving)
        {
            float w = stage.resolvedStyle.width, h = stage.resolvedStyle.height;
            if (float.IsNaN(w) || w < 10) { Root.schedule.Execute(Redraw); return; }
            float k = Mathf.Clamp(Screen.height / 1080f, .7f, 1.6f) / (moving ? slow : 1);
            int pw = Mathf.RoundToInt(w * k), ph = Mathf.RoundToInt(h * k); float t = Time.realtimeSinceStartup;
            Color32[] px = preview.Draw(pw, ph, angle, moving ? 1 : 2);
            if (moving && Time.realtimeSinceStartup - t > .05f && slow < 3) slow++;
            rough = moving; stageHint.text = preview.Hint;
            stageHint.Show(px == null || (Item.Format.IsSet ? preview.Empty : !Item.PictureReady));
            if (px == null) { stage.style.backgroundImage = new StyleBackground(StyleKeyword.None); return; }
            if (view == null || view.width != pw || view.height != ph)
            {
                if (view != null) UnityEngine.Object.Destroy(view);
                view = new Texture2D(pw, ph, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            }
            view.SetPixels32(px); view.Apply(false);
            stage.Picture(view); stage.MarkDirtyRepaint();
        }
    }
}
