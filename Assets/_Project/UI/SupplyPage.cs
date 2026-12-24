using System.Text;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The supply chain of the family in the ledger: every kind of goods that our addresses make or need, who makes it,
    /// who needs it and what is missing. The clock stands still while the book is open, so it is only written a few times per second.
    /// </summary>
    internal sealed class SupplyPage
    {
        private const int Names = 3;                // addresses named in one cell before the rest is counted

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement[] rows, icons;
        private readonly Label[] goods, makers, users, states;
        private readonly string[] symbols;
        private readonly Label note;
        private readonly StringBuilder line = new();

        internal SupplyPage(LittleItaly game, VisualElement root)
        {
            this.game = game;
            sim = game.Sim;
            note = root.Q<Label>("supplyNote");
            int count = sim.Economy?.Goods.Length ?? 0;
            rows = new VisualElement[count];
            icons = new VisualElement[count];
            goods = new Label[count];
            makers = new Label[count];
            users = new Label[count];
            states = new Label[count];
            symbols = new string[count];
            var list = root.Q("supply");
            if (count > 0) Heading(list);
            for (int g = 0; g < count; g++) Row(list, g);
        }

        private static void Heading(VisualElement list)
        {
            var head = Elements.Part(list, "supplyRow", "head");
            Elements.Text(Elements.Part(head, "supplyGood"), "deco").text = "Goods";
            Elements.Text(head, "supplyCell", "deco").text = "Made by";
            Elements.Text(head, "supplyCell", "deco").text = "Needed by";
            Elements.Text(head, "supplyState", "deco").text = "Missing";
        }

        private void Row(VisualElement list, int g)
        {
            rows[g] = Elements.Part(list, "supplyRow");
            var name = Elements.Part(rows[g], "supplyGood");
            icons[g] = Elements.Part(name, "icon");
            goods[g] = Elements.Text(name, "goodName");
            goods[g].text = sim.Economy.Goods[g].Name;
            makers[g] = Elements.Text(rows[g], "supplyCell");
            users[g] = Elements.Text(rows[g], "supplyCell");
            states[g] = Elements.Text(rows[g], "supplyState");
            var look = game.charter.economy.goods[g];
            Elements.Picture(icons[g], ref symbols[g], string.IsNullOrEmpty(look.icon) ? "crate" : look.icon);
            icons[g].style.unityBackgroundImageTintColor = GoodsList.Ink(look.tint);
        }

        internal void Refresh()
        {
            int shown = 0;
            for (int g = 0; g < rows.Length; g++)
            {
                bool ours = Write(g);
                Elements.Show(rows[g], ours);
                if (ours) shown++;
            }
            note.text = shown == 0 ? "No business works for us yet. Take one over, or collect protection from a shop."
                : "Goods from our own addresses cost nothing. Trade brought us $" + sim.TradeProfit(0) + " so far.";
        }

        // Returns whether any of our addresses makes or needs these goods.
        private bool Write(int g)
        {
            bool made = List(g, true, out string from), needed = List(g, false, out string to);
            makers[g].text = made ? from : needed ? Source(g) : "";
            users[g].text = needed ? to : made ? Buyers(g) : "";
            if (!made && !needed) return false;
            int idle = Idle(g, out string where);
            states[g].EnableInClassList("bad", idle > 0);
            states[g].text = idle == 0 ? "Nothing" : idle == 1 ? where + " is out" : where + " and " + (idle - 1) + " more are out";
            return true;
        }

        private bool Ours(int mark) => sim.TradeOf(mark) >= 0 && sim.EarnerOf(mark) == 0;

        private bool Uses(int mark, int good, bool makes)
        {
            var trade = sim.Economy.Trades[sim.TradeOf(mark)];
            foreach (var amount in makes ? trade.Makes : trade.Needs) if (amount.Good == good) return true;
            return false;
        }

        private bool List(int good, bool makes, out string names)
        {
            int count = 0;
            line.Clear();
            for (int m = 0; m < sim.Economy.TradeOf.Length; m++)
            {
                if (!Ours(m) || !Uses(m, good, makes)) continue;
                if (count < Names) line.Append(count > 0 ? ", " : "").Append(sim.PlaceName(m)).Append(" (").Append(sim.Stock(m, good)).Append(')');
                count++;
            }
            if (count > Names) line.Append(" and ").Append(count - Names).Append(" more");
            names = line.ToString();
            return count > 0;
        }

        // Units one round of work takes, 0 when the address does not need these goods.
        private int Portion(int mark, int good)
        {
            foreach (var need in sim.Economy.Trades[sim.TradeOf(mark)].Needs) if (need.Good == good) return need.Units;
            return 0;
        }

        // Nobody of ours makes it, so the first address of ours that needs it says where it comes from.
        private string Source(int good)
        {
            for (int m = 0; m < sim.Economy.TradeOf.Length; m++)
            {
                if (!Ours(m) || !Uses(m, good, false)) continue;
                int supplier = sim.SupplierOf(m, good);
                return (supplier < 0 ? "Wholesaler" : sim.PlaceName(supplier)) + ", $" + sim.CostOf(m, good) + " each";
            }
            return "";
        }

        private string Buyers(int good)
        {
            int count = 0, first = -1;
            for (int m = 0; m < sim.Economy.TradeOf.Length; m++)
            {
                if (!Ours(m) || !Uses(m, good, true)) continue;
                for (int buyer; (buyer = sim.CustomerOf(m, good, count)) >= 0 && count < sim.Marks.Length; count++) if (first < 0) first = buyer;
                break;
            }
            return first < 0 ? "Nobody yet" : "Sold to " + sim.PlaceName(first) + (count > 1 ? " and " + (count - 1) + " more" : "");
        }

        // Our addresses with less of these goods than one round of work takes.
        private int Idle(int good, out string where)
        {
            int count = 0;
            where = "";
            for (int m = 0; m < sim.Economy.TradeOf.Length; m++)
            {
                if (!Ours(m) || sim.Stock(m, good) >= Portion(m, good)) continue;
                if (count++ == 0) where = sim.PlaceName(m);
            }
            return count;
        }
    }
}
