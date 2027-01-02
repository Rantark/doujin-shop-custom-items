using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Hshop.Game;
using UnityEngine;

namespace CustomItems
{
    /// How pages are printed. The game gives every page a margin and a number. Pictures across two pages have no margin at the fold, so that their halves meet,
    /// and books with "full_pages" have neither margins nor numbers.
    internal static class Book
    {
        private static bool half, full; private static BookPrinter last;
        private static readonly Dictionary<string, int> known = new Dictionary<string, int>(); private static readonly Dictionary<string, object> read = new Dictionary<string, object>();
        private static readonly AccessTools.FieldRef<BookPrinter, List<string>> samples = AccessTools.FieldRefAccess<BookPrinter, List<string>>("samples");
        private static readonly AccessTools.FieldRef<BookPrinter, int> wide = AccessTools.FieldRefAccess<BookPrinter, int>("w"), high = AccessTools.FieldRefAccess<BookPrinter, int>("h");

        public static void Patch(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(BookPrinter), "Print") ?? throw new Exception("BookPrinter.Print is missing"), new HarmonyMethod(typeof(Book), nameof(BeforePrint)));
            h.Patch(AccessTools.Method(typeof(BookPrinter), nameof(BookPrinter.ArtRect)), null, new HarmonyMethod(typeof(Book), nameof(AfterArtRect)));
        }

        private static void BeforePrint(BookPrinter __instance, ref PageSpec p)
        {
            half = full = false;
            try
            {
                if (__instance != last) { last = __instance; known.Clear(); read.Clear(); }   // another book, or the same one after it was changed
                List<string> all = samples(__instance);
                if (p.Kind != PageKind.Sample || p.Sample < 0 || p.Sample >= all.Count || all[p.Sample] == null) return;
                // the right half on a right page, the left one on a left page; anything else is torn apart anyway
                int h = Half(all[p.Sample]); half = h == 2 && BookPrinter.Side(p) < 0 || h == 1 && BookPrinter.Side(p) > 0;
                full = ItemMaker.Json.At(Settings(all[p.Sample]), "full_pages") is bool b && b; if (full) p.Printed = 0;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Pages: " + e.Message); }
        }
        private static void AfterArtRect(BookPrinter __instance, float artAspect, int side, ref Vector4 __result)
        {
            if (full)
            {
                // over the whole page: what does not fit its shape goes over the edges, on two pages never over the fold
                float k = Mathf.Max(.1f, artAspect) * high(__instance) / wide(__instance), fw = Mathf.Max(1, k), fh = Mathf.Max(1, 1 / k), x = half ? side > 0 ? 1 - fw : 0 : (1 - fw) / 2, y = (1 - fh) / 2;
                __result = new Vector4(x, y, x + fw, y + fh); return;
            }
            if (!half) return;
            float w = __result.z - __result.x;
            if (side > 0) { __result.x = 1 - w; __result.z = 1; } else { __result.x = 0; __result.z = w; }
        }

        /// Which half of a picture a page is, from "spreads" in its item's item.json: 1 the left one, 2 the right one.
        private static int Half(string file)
        {
            if (known.TryGetValue(file, out int h)) return h;
            string name = Path.GetFileNameWithoutExtension(file);
            if (name.EndsWith("_mosaic", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 7);
            if (int.TryParse(name, out int n))
                foreach (object s in ItemMaker.Json.List(ItemMaker.Json.At(Settings(file), "spreads")))
                    if (ItemMaker.Json.Number(s)) { int first = Convert.ToInt32(s); if (first == n) h = 2; else if (first == n - 1) h = 1; }
            return known[file] = h;
        }
        /// The item.json of the item that a page belongs to, null for the game's own books.
        private static object Settings(string page)
        {
            string dir = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(page))); if (dir == null) return null;
            if (read.TryGetValue(dir, out object o)) return o;
            string json = Path.Combine(dir, "item.json");
            return read[dir] = dir.StartsWith(Path.GetFullPath(Plugin.ItemsDir), StringComparison.OrdinalIgnoreCase) && File.Exists(json) ? ItemMaker.Json.Read(File.ReadAllText(json)) : null;
        }
    }
}
