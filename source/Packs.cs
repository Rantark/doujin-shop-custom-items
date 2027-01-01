using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hshop;
using Hshop.UI;
using Hshop.UI.ViewModels;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems
{
    /// Which pack the custom items belong to, and the choice in the Custom tab to see only one pack or one maker.
    /// A pack is a folder with a pack.json. Folders without one count too, by their name.
    internal static class Packs
    {
        internal class Pack { public string Key, Name, Author = ""; }
        private static Dictionary<string, Pack> of = new Dictionary<string, Pack>();   // what the game sells it as -> its pack, null for an item in no folder
        private static int read = -1;
        /// "" for everything, else "pack:<folder>", "by:<maker>" or "none".
        public static string Chosen { get; private set; } = "";

        private static void Read()
        {
            if (read == Live.Version) return;
            read = Live.Version; of = new Dictionary<string, Pack>(); var known = new Dictionary<string, Pack>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, dir) in Live.Sold())
            {
                string under = ItemMaker.ItemFolders.Under(dir); Pack p = null;
                if (under.Length > 0 && !known.TryGetValue(under, out p))
                {
                    ItemMaker.PackInfo i = ItemMaker.PackInfo.Around(dir, out string at);
                    p = i != null ? new Pack { Key = "pack:" + at.ToLowerInvariant(), Name = i.Name, Author = i.Author } : new Pack { Key = "pack:" + under.Split('/')[0].ToLowerInvariant(), Name = under.Split('/')[0] };
                    known[under] = p;
                }
                of[id] = p;
            }
            if (Chosen.Length > 0 && !of.Values.Any(p => Fits(p))) Chosen = "";   // it was taken away
        }
        private static bool Fits(Pack p) => Chosen.Length == 0 || (p == null ? Chosen == "none" : Chosen == p.Key || Chosen == "by:" + p.Author.ToLowerInvariant());

        /// Is it to be seen now?
        public static bool Shows(string id) { if (Chosen.Length == 0) return true; Read(); return !of.TryGetValue(id, out Pack p) || Fits(p); }

        /// Which pack an item belongs to, or null when it is in no folder.
        public static Pack PackOf(string id) { Read(); return id != null && of.TryGetValue(id, out Pack p) ? p : null; }
        /// The makers named in pack.json files.
        public static List<string> Authors() { Read(); return of.Values.Where(p => p != null && !string.IsNullOrEmpty(p.Author)).GroupBy(p => p.Author, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First().Author).OrderBy(a => a, StringComparer.OrdinalIgnoreCase).ToList(); }
        public static void Choose(string key) => Chosen = key ?? "";

        private static List<(string key, string name)> Choices()
        {
            Read();
            List<Pack> all = of.Values.Where(p => p != null).GroupBy(p => p.Key).Select(g => g.First()).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(); var l = new List<(string, string)>();
            if (all.Count == 0) return l;
            l.Add(("", LocText.Pick("Everything", "すべて")));
            foreach (Pack p in all) l.Add((p.Key, p.Author.Length > 0 ? p.Name + LocText.Pick(" by ", " / ") + p.Author : p.Name));
            foreach (var g in all.Where(p => p.Author.Length > 0).GroupBy(p => p.Author, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)) l.Add(("by:" + g.Key.ToLowerInvariant(), LocText.Pick("All packs by ", "すべてのパック / ") + g.Key));
            if (of.Values.Any(p => p == null)) l.Add(("none", LocText.Pick("Other", "その他")));
            return l;
        }
        /// What the order screen's Pack dropdown offers: everything, each pack, and Other.
        public static List<(string key, string name)> DropdownChoices()
        {
            List<(string key, string name)> all = Choices();
            return all.Where(c => !c.key.StartsWith("by:") || c.key == Chosen).ToList();
        }
        public static string ChoiceName(string key)
        {
            List<(string key, string name)> all = Choices();
            foreach (var c in all) if (c.key == key) return c.name;
            return LocText.Pick("Everything", "すべて");
        }
        /// Changes whenever the button has to be made again.
        public static string State { get { Read(); return Chosen + "|" + read; } }

        /// Opens the pack list under any element on the order page.
        public static void Dropdown(VisualElement anchor, Action again)
        {
            List<(string key, string name)> all = DropdownChoices(); if (all.Count < 2) return;
            Open(anchor, all, again);
        }

        /// The button at the end of the tab's own row. `again` draws the page anew.
        public static void Button(VisualElement row, Action again)
        {
            List<(string key, string name)> all = Choices(); if (all.Count < 2) return;
            VisualElement tab = UiKit.Div("dp-tab"); tab.name = "custom-packs"; tab.style.marginLeft = StyleKeyword.Auto; tab.style.flexDirection = FlexDirection.Row; tab.style.maxWidth = 420;
            Label l = UiKit.L(LocText.Pick("Pack: ", "パック: ") + all.First(a => a.key == Chosen).name, "dp-tab__name", "f-bold"); l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.flexShrink = 1;
            tab.Add(l); var icon = new HsIcon("chevron-down"); icon.style.flexShrink = 0; icon.style.marginLeft = 6; tab.Add(icon);
            tab.EnableInClassList("dp-tab--on", Chosen.Length > 0);
            tab.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); HsSfx.Tab(); Open(tab, all, again); });
            row.Add(tab);
        }

        private static void Open(VisualElement tab, List<(string key, string name)> all, Action again)
        {
            VisualElement root = tab;
            while (root.parent != null && root.parent.name != "custom-pages" && root.Q("body") == null && root.Q(null, "pc-addressbar") == null && root.Q(null, "pc-filters") == null && !root.ClassListContains("hs-screen")) root = root.parent;
            while (root.parent != null && root.Q("body") == null && root.Q(null, "pc-addressbar") == null && root.Q(null, "pc-filters") == null) root = root.parent;
            if (root == null) return;
            // over the whole page, so a click beside the list closes it
            var over = new VisualElement { name = "custom-packs-list" }; over.style.position = Position.Absolute; over.style.left = over.style.right = over.style.top = over.style.bottom = 0;
            over.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); over.RemoveFromHierarchy(); });
            var list = new ScrollView { name = "list" }; IStyle s = list.style; s.position = Position.Absolute; s.width = 420; s.maxHeight = 460; s.backgroundColor = Color.white; s.paddingTop = s.paddingBottom = 6;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 8; s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1.5f;
            s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = Maker.Kit.Line;
            foreach (var c in all)
            {
                var line = new VisualElement(); line.style.paddingTop = line.style.paddingBottom = 9; line.style.paddingLeft = line.style.paddingRight = 14; Color rest = c.key == Chosen ? Maker.Kit.Pink : Color.clear; line.style.backgroundColor = rest; line.userData = c.key;
                Label t = UiKit.L(c.name, c.key == Chosen ? "f-bold" : "f-body"); t.style.fontSize = 18; t.style.whiteSpace = WhiteSpace.Normal; t.style.color = Maker.Kit.Ink; line.Add(t);
                line.RegisterCallback<PointerEnterEvent>(_ => line.style.backgroundColor = Maker.Kit.Pink); line.RegisterCallback<PointerLeaveEvent>(_ => line.style.backgroundColor = rest);
                line.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); HsSfx.Tab(); over.RemoveFromHierarchy(); if (Chosen == c.key) return; Chosen = c.key; again(); });
                list.Add(line);
            }
            over.Add(list); root.Add(over);
            Rect at = root.WorldToLocal(tab.worldBound); s.top = at.yMax + 4; s.left = Mathf.Max(8, Mathf.Min(at.x, root.layout.width - 428));
        }
    }
}
