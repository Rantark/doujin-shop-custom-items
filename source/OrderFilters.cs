using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Hshop;
using Hshop.Game;
using Hshop.UI;
using Hshop.UI.ViewModels;
using UnityEngine;
using UnityEngine.UIElements;

namespace CustomItems
{
    /// The Source, Author and Pack filters added to the left of the game's own order page.
    internal static class OrderFilters
    {
        public static bool Vanilla = true, Custom = true;
        public static string Author = "";
        private static readonly AccessTools.FieldRef<OrderScreen, VisualElement> filtersOf = AccessTools.FieldRefAccess<OrderScreen, VisualElement>("filters");
        private static readonly AccessTools.FieldRef<OrderScreen, VisualElement> heatOf = AccessTools.FieldRefAccess<OrderScreen, VisualElement>("fHeatEl");
        private static readonly AccessTools.FieldRef<OrderScreen, VisualElement> hypeOf = AccessTools.FieldRefAccess<OrderScreen, VisualElement>("fHypeEl");
        private static readonly AccessTools.FieldRef<OrderScreen, string> distOf = AccessTools.FieldRefAccess<OrderScreen, string>("dist");
        private static readonly System.Reflection.MethodInfo rebuild = AccessTools.Method(typeof(OrderScreen), "RebuildAll");

        private static string IdOf(IOffer o) => (o as GameUiModels.Offer)?.Id;

        public static bool Matches(string id)
        {
            bool mine = Store.Mine(id);
            if (mine ? !Custom : !Vanilla) return false;
            if (Author.Length > 0)
            {
                if (!mine) return false;
                Packs.Pack p = Packs.PackOf(id);
                if (p == null || !string.Equals(p.Author, Author, StringComparison.OrdinalIgnoreCase)) return false;
            }
            if (Packs.Chosen.Length > 0)
            {
                if (!mine) return false;
                return Packs.Shows(id);
            }
            return true;
        }

        public static void AfterFiltered(OrderScreen __instance, ref List<IOffer> __result)
        {
            if (__result == null || __result.Count == 0) return;
            string dist = distOf(__instance);
            if (dist == "__upgrades") return;
            if (Author.Length > 0 && !Packs.Authors().Contains(Author, StringComparer.OrdinalIgnoreCase)) Author = "";   // the last pack by them was taken away
            __result = __result.Where(o => Matches(IdOf(o))).ToList();
        }

        private static void Rebuild(OrderScreen screen)
        {
            if (screen != null && rebuild != null) rebuild.Invoke(screen, null);
        }
        private static void Later(OrderScreen screen)
        {
            if (screen != null) screen.Root.schedule.Execute(() => Rebuild(screen));
        }

        public static void AfterBuildFilters(OrderScreen __instance)
        {
            VisualElement filters = filtersOf(__instance);
            VisualElement heat = heatOf(__instance);
            if (filters == null) return;
            for (int i = filters.childCount - 1; i >= 0; i--)
            {
                VisualElement c = filters[i];
                if (c.name != null && c.name.StartsWith("custom-filter-")) c.RemoveFromHierarchy();
            }
            if (heat == null || heat.parent != filters) return;
            VisualElement hype = hypeOf(__instance);
            List<VisualElement> children = filters.Children().ToList();
            VisualElement headingProto = Heading(children, heat);
            VisualElement rowProto = heat;

            // Source, above Rating
            VisualElement sourceTitle = HeadingCopy(headingProto, LocText.Pick("SOURCE", "ソース"), "custom-filter-source-title");
            VisualElement sourceRow = RowCopy(rowProto, "custom-filter-source");
            sourceRow.Add(FilterChip(LocText.Pick("Vanilla", "通常"), Vanilla, () => { Vanilla = !Vanilla; Later(__instance); }));
            sourceRow.Add(FilterChip(LocText.Pick("Custom", "カスタム"), Custom, () => { Custom = !Custom; Later(__instance); }));
            int at = children.IndexOf(heat);
            if (headingProto != null)
            {
                int hi = children.IndexOf(headingProto);
                if (hi >= 0 && hi < at) at = hi;
            }
            if (at < 0) at = 0;
            filters.Insert(at, sourceTitle);
            filters.Insert(at + 1, sourceRow);

            // Pack dropdown and Author, at the end
            if (Packs.DropdownChoices().Count > 1)
            {
                filters.Add(HeadingCopy(headingProto, LocText.Pick("PACK", "パック"), "custom-filter-pack-title"));
                filters.Add(PackDropdown(__instance));
            }
            List<string> authors = Packs.Authors();
            if (authors.Count == 0) return;

            filters.Add(HeadingCopy(headingProto, LocText.Pick("AUTHOR", "作者"), "custom-filter-author-title"));
            VisualElement authorRow = RowCopy(rowProto, "custom-filter-author");
            authorRow.Add(FilterChip(LocText.Pick("All", "すべて"), Author.Length == 0, () => { Author = ""; Later(__instance); }));
            foreach (string a in authors)
            {
                string author = a;
                authorRow.Add(FilterChip(author, string.Equals(Author, author, StringComparison.OrdinalIgnoreCase), () => { Author = string.Equals(Author, author, StringComparison.OrdinalIgnoreCase) ? "" : author; Later(__instance); }));
            }
            filters.Add(authorRow);
        }

        private static VisualElement Heading(List<VisualElement> children, VisualElement anchor)
        {
            int at = children.IndexOf(anchor);
            for (int i = at - 1; i >= 0; i--)
            {
                VisualElement c = children[i];
                if (c is Label l && !l.ClassListContains("chip")) return c;
            }
            return null;
        }
        private static VisualElement HeadingCopy(VisualElement proto, string text, string name)
        {
            Label l = new Label(text) { name = name };
            if (proto != null) foreach (string c in proto.GetClasses()) l.AddToClassList(c);
            else l.AddToClassList("f-bold");
            return l;
        }
        private static VisualElement RowCopy(VisualElement proto, string name)
        {
            VisualElement row = new VisualElement { name = name };
            if (proto != null) foreach (string c in proto.GetClasses()) row.AddToClassList(c);
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            return row;
        }
        private static Label FilterChip(string text, bool on, Action click)
        {
            Label label = UiKit.Chip(text, on);
            label.RegisterCallback<ClickEvent>(e => { e.StopPropagation(); click(); });
            return label;
        }
        private static VisualElement PackDropdown(OrderScreen screen)
        {
            VisualElement row = new VisualElement { name = "custom-filter-pack" };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            List<(string key, string name)> all = Packs.DropdownChoices();
            if (all.Count == 0) return row;
            VisualElement box = new VisualElement();
            box.AddToClassList("chip");
            if (Packs.Chosen.Length > 0) box.AddToClassList("chip--on");
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.alignSelf = Align.FlexStart;
            Label l = UiKit.L(Packs.ChoiceName(Packs.Chosen));
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.flexShrink = 1;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            box.Add(l);
            var icon = new HsIcon("chevron-down");
            icon.style.flexShrink = 0;
            icon.style.marginLeft = 6;
            box.Add(icon);
            box.RegisterCallback<ClickEvent>(e =>
            {
                e.StopPropagation();
                HsSfx.Tab();
                Packs.Dropdown(box, () => Later(screen));
            });
            row.Add(box);
            return row;
        }
    }
}
