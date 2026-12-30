using System;
using System.Collections.Generic;
using System.Linq;

namespace ItemMaker
{
    /// The table beside the preview: what an item costs, where it is sold, and what the shop needs for it.
    public static class Facts
    {
        private static string Cm(double m) => Math.Max(1, Math.Round(m * 100)) + " cm";

        /// What the size of a floor or wallpaper means.
        public static string Repeats(Item it, double[] s) => "One picture covers " + Cm(s[0]) + " by " + Cm(s[1]) + ", then it starts again." + (it.Format.Decor.Surface == "walls" ? " The shop's walls are about 275 cm high, and posters cover the top 50 cm on the 1F." : "");
        public static string SurfaceHint(Item it) => (it.Format.Decor.Surface == "floor" ? "It is laid over the whole floor, one picture beside the other." : "It is put on all walls of a room, one picture beside the other.") + " A seamless texture works best: then no edges show. PNG or JPG.";

        /// The table, with the day it is sold from when that is not the first.
        public static string[,] Of(Item it)
        {
            string[,] t = Table(it);
            if (!(it.FromDay > 1)) return t;
            int n = t.GetLength(0);
            var o = new string[n + 1, 2];
            for (int i = 0; i < n; i++) for (int k = 0; k < 2; k++) o[i < n - 1 ? i : n, k] = t[i, k];
            o[n - 1, 0] = "Sold from"; o[n - 1, 1] = "Day " + it.FromDay;
            return o;
        }

        private static string[,] Table(Item it)
        {
            Format f = it.Format;
            int retail = it.Retail ?? f.Retail(it.Heat), cost = it.Wholesale ?? Rules.Wholesale(retail, it.Heat);
            string place = it.Heat >= 4 ? "The back room" : it.Heat == 3 ? "The 2F 18+ floor" : null, area = place ?? (it.Heat == 2 ? "An 18+ area" : null), free = it.FromDay > 1 ? "Nothing else" : "Nothing, it is there from day one";
            if (f.IsSurface)
            {
                double[] s = it.Size(); bool floor = f.Decor.Surface == "floor";
                return new[,] { { "Type", f.Name }, { "Price", "\u00A5" + retail.ToString("N0") + ", once" }, { "One picture", s == null ? "-" : Cm(s[0]) + " x " + Cm(s[1]) }, { "Goes", floor ? "On the floor of any room" : "On the walls of any room" },
                    { "Sold in", "Custom tab, Floors and walls" }, { "You need", free } };
            }
            if (f.Decor != null)
            {
                double[] s = it.Size();
                string goes = f.Decor.Mount == "wall" ? "On a wall" : f.Decor.Mount == "ceiling" ? "Hangs from the ceiling" : f.Decor.Mount == "flat" ? "Lies on the floor" : "Stands on the floor";
                return new[,] { { "Type", f.Name }, { "Rating", Rules.Ratings[it.Heat] }, { "Price", "\u00A5" + retail.ToString("N0") }, { "Size", s == null ? "-" : Cm(s[1]) + " x " + Cm(s[0]) }, { "Goes", goes },
                    { "Sold in", "Custom tab, Decorations" }, { "You need", place ?? (it.Heat == 2 ? "An 18+ area to put it in" : free) } };
            }
            if (f.Id == Sets.Gacha)
                return new[,] { { "Type", Sets.Kinds[Sets.KindAt(it.Kind), 1] }, { "Rating", Rules.Ratings[it.Heat] }, { "One turn", "\u00A5" + (it.Retail ?? 300) }, { "Prizes", it.Entries.Count + (it.Entries.Any(x => x.Secret) ? ", " + it.Entries.Count(x => x.Secret) + " secret" : "") },
                    { "A carton", "\u00A5" + ((it.Retail ?? 300) / 2 * (Sets.Big(it.Kind) ? 30 : 50)).ToString("N0") }, { "Sold in", "Custom tab, Capsule toys" }, { "You need", "A capsule machine" + (area != null ? " and " + char.ToLower(area[0]) + area.Substring(1) : "") } };
            if (f.Id == Sets.Cards)
            {
                string all = string.Join(", ", Enumerable.Range(0, 6).Select(i => Tuple.Create(i, it.Entries.Count(x => x.Power == i))).Where(x => x.Item2 > 0).Select(x => x.Item2 + " " + Sets.RarityNames[x.Item1].ToLower()));
                int pack = Rules.Round10(retail * (1 + .3 * Math.Max(0, it.Heat - 1)));
                var cardRows = new List<string[]> { new[] { "Type", "Card set for YOIBANA" }, new[] { "Rating", Rules.Ratings[Math.Max(1, it.Heat)] }, new[] { "Cards", it.Entries.Count + (all.Length > 0 ? ": " + all : "") }, new[] { "A pack", "\u00A5" + pack.ToString("N0") + ", 5 cards" } };
                if (!it.NoBox) cardRows.Add(new[] { "A box", "\u00A5" + Rules.Round10(pack * 20 * .95).ToString("N0") + ", 20 packs" });
                cardRows.Add(new[] { "Sold in", it.NoBox ? "Custom tab, as single packs" : "Custom tab, as pack and box" });
                cardRows.Add(new[] { "You need", area ?? free });
                var cardTable = new string[cardRows.Count, 2];
                for (int i = 0; i < cardRows.Count; i++) { cardTable[i, 0] = cardRows[i][0]; cardTable[i, 1] = cardRows[i][1]; }
                return cardTable;
            }
            return new[,] { { "Type", f.Name }, { "Rating", Rules.Ratings[it.Heat] }, { "List price", "\u00A5" + retail.ToString("N0") }, { "You pay", "\u00A5" + cost.ToString("N0") }, { "Sold in", "Custom tab, Goods and cards" }, { "You need", place ?? free } };
        }
    }
}
