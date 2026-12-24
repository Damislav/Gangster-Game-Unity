using System;

namespace MafiaSim.Core
{
    /// <summary>One kind of goods that businesses make, need and sell. Its number is its place in <see cref="EconomyRules.Goods"/>.</summary>
    public readonly struct GoodDef
    {
        /// <summary>Name in the interface, for example "Moonshine", and what one unit is, for example "barrel".</summary>
        public readonly string Name, Unit;
        /// <summary>Dollars for one unit from a wholesaler outside the district.</summary>
        public readonly int Price;
        /// <summary>Selling it earns dirty money and attention.</summary>
        public readonly bool Illegal;

        /// <summary>Defines one kind of goods.</summary>
        public GoodDef(string name, string unit, int price, bool illegal) { Name = name; Unit = unit; Price = price; Illegal = illegal; }
    }

    /// <summary>A number of units of one kind of goods.</summary>
    public readonly struct GoodAmount
    {
        public readonly int Good, Units;
        /// <summary>Defines an amount.</summary>
        public GoodAmount(int good, int units) { Good = good; Units = units; }
    }

    /// <summary>What a business does: the goods it needs for one round of work, the goods it makes and the money it takes in.</summary>
    public readonly struct TradeDef
    {
        /// <summary>For example "Speakeasy" or "Bakery".</summary>
        public readonly string Name;
        public readonly GoodAmount[] Needs, Makes;
        /// <summary>Length of one round of work.</summary>
        public readonly int Ticks;
        /// <summary>Most units of each kind of goods in the store room.</summary>
        public readonly int Capacity;
        /// <summary>Money from the guests for one round of work.</summary>
        public readonly int Income;
        /// <summary>Police attention for one round of work, and the most dirty dollars it can wash.</summary>
        public readonly int Heat, Wash;
        /// <summary>The income is dirty.</summary>
        public readonly bool Illegal;

        /// <summary>Defines one trade.</summary>
        public TradeDef(string name, GoodAmount[] needs, GoodAmount[] makes, int ticks, int capacity, int income, int heat, int wash, bool illegal)
        {
            Name = name; Needs = needs ?? Array.Empty<GoodAmount>(); Makes = makes ?? Array.Empty<GoodAmount>();
            Ticks = ticks; Capacity = capacity; Income = income; Heat = heat; Wash = wash; Illegal = illegal;
        }
    }

    /// <summary>Why a business works or stands still. The interface turns this into words.</summary>
    public enum TradeState { None, Working, NoStaff, NoGoods, StoreFull, Closed }

    /// <summary>The goods and trades of the district, and the rules of buying and selling.</summary>
    public sealed partial class EconomyRules
    {
        public GoodDef[] Goods;
        public TradeDef[] Trades;
        /// <summary>Trade of every address in mark order, or -1 for an address without a business.</summary>
        public int[] TradeOf;
        /// <summary>Price inside the district in percent of the wholesaler's price.</summary>
        public int LocalPercent = 75;
        /// <summary>Share of its sales that a maker hands to the family that protects it, in percent.</summary>
        public int ProtectorPercent = 30;
        /// <summary>Stolen goods without a store room are sold for this share of the full price, in percent.</summary>
        public int FencePercent = 50;
        /// <summary>Units on one hand cart, and the ticks it takes from a supplier in the district or from the wholesaler.</summary>
        public int CartUnits = 2, CartTicks = 700, WholesaleTicks = 1100;

        /// <summary>Reject a catalog that could stall the simulation.</summary>
        public void Validate(int addresses)
        {
            if (Goods == null || Trades == null || TradeOf == null || TradeOf.Length != addresses || LocalPercent < 1 || LocalPercent > 100 || ProtectorPercent < 0 || ProtectorPercent > 100 ||
                FencePercent < 0 || FencePercent > 100 || CartUnits < 1 || CartTicks < 1 || WholesaleTicks < 1) throw new ArgumentException("Invalid economy. Check the goods catalog.");
            foreach (int trade in TradeOf) if (trade < -1 || trade >= Trades.Length) throw new ArgumentException("An address has an unknown trade.");
            foreach (var trade in Trades)
            {
                if (trade.Ticks < 1 || trade.Capacity < 1 || trade.Income < 0 || trade.Heat < 0 || trade.Wash < 0) throw new ArgumentException("Invalid trade " + trade.Name + ".");
                Check(trade, trade.Needs);
                Check(trade, trade.Makes);
            }
        }

        // A round that needs more than the store room holds would never start.
        private void Check(in TradeDef trade, GoodAmount[] list)
        {
            foreach (var amount in list)
                if ((uint)amount.Good >= Goods.Length || amount.Units < 1 || amount.Units > trade.Capacity) throw new ArgumentException("Invalid goods for " + trade.Name + ".");
        }
    }

    /// <summary>Everything that ever happened to one kind of goods. In store plus on the road is always the start plus made plus imported, minus used and lost.</summary>
    public struct GoodsFlow
    {
        /// <summary>Units made here, brought in by wholesalers, used up by a business, and burnt or sold out of the district.</summary>
        public int Made, Imported, Used, Lost;
    }

    /// <summary>Money that entered and left the district through trade.</summary>
    public struct TradeBooks
    {
        /// <summary>Paid by guests of family businesses, by independent shops for goods of a family, by families for goods of others, and lost while washing.</summary>
        public long Guests, Sold, Bought, WashLoss;
    }

    /// <summary>
    /// Businesses that need and make goods. Optional: scenarios without <see cref="EnableEconomy"/> keep the older recipe of one input per site.
    /// An address that pays protection to a family buys from that family, so a new "customer" is a reason to extort a casino.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private int[] stock, carts;                 // mark * goods + good: units in the store room, and the tick a hand cart arrives or 0
        private int[] work, missing;                // per mark: ticks of the current round (0 = not begun), and the goods it waits for
        private TradeState[] states;
        private int[] profits;                      // per family: dollars earned with goods
        private int dryNews;                        // tick until which the player hears nothing more about empty shelves

        /// <summary>History of every kind of goods. Null without an economy.</summary>
        public GoodsFlow[] Flows { get; private set; }
        /// <summary>History of the money in trade.</summary>
        public TradeBooks Books => books;
        private TradeBooks books;

        /// <summary>Goods and trades, or null.</summary>
        public EconomyRules Economy { get; private set; }

        /// <summary>Open the goods economy. Call once after <see cref="EnableJobs"/> and before <see cref="EnableStreets"/>.</summary>
        public void EnableEconomy(EconomyRules rules)
        {
            if (Economy != null || Jobs == null || Streets != null || Clock.Ticks > 0) throw new InvalidOperationException("The economy opens once, after the jobs and before the streets.");
            rules.Validate(Marks.Length);
            Economy = rules;
            stock = new int[Marks.Length * rules.Goods.Length];
            carts = new int[stock.Length];
            work = new int[Marks.Length];
            missing = Filled(Marks.Length);
            states = new TradeState[Marks.Length];
            profits = new int[Families.Length];
            Flows = new GoodsFlow[rules.Goods.Length];
            for (int m = 0; m < Marks.Length; m++) FillShelves(m);
            for (int m = 0; m < Marks.Length; m++) Labour(m, 0);
            Mirror();
        }

        // The afternoon left something in every store room. Later goods come only from makers and wholesalers.
        // Businesses of a family wait for the first trucks, which are on the road already. A full cellar would
        // hand the rivals money for guns before the player has given a single order.
        private void FillShelves(int mark)
        {
            if (TradeOf(mark) < 0) return;
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[mark]];
            if (Holding(mark) < 0) foreach (var need in trade.Needs) stock[Slot(mark, need.Good)] = Math.Max(need.Units, trade.Capacity / 3);
            foreach (var product in trade.Makes) stock[Slot(mark, product.Good)] = trade.Capacity / 2;
        }

        // ---------------------------------------------------------------- questions
        private int Slot(int mark, int good) => mark * Economy.Goods.Length + good;
        /// <summary>Trade of an address as an index into <see cref="EconomyRules.Trades"/>, or -1.</summary>
        public int TradeOf(int mark) => Economy == null || (uint)mark >= Economy.TradeOf.Length ? -1 : Economy.TradeOf[mark];
        /// <summary>Units of one kind of goods in the store room of an address.</summary>
        public int Stock(int mark, int good) => TradeOf(mark) < 0 || (uint)good >= Economy.Goods.Length ? 0 : stock[Slot(mark, good)];
        /// <summary>Whether an address is working, and if not, why.</summary>
        public TradeState StateOf(int mark) => TradeOf(mark) < 0 ? TradeState.None : states[mark];
        /// <summary>Share of the current round of work that is done, 0 to 1.</summary>
        public float WorkDone(int mark) => TradeOf(mark) < 0 ? 0 : Math.Min(1, work[mark] / (float)Economy.Trades[Economy.TradeOf[mark]].Ticks);
        /// <summary>The goods an address is waiting for, or -1.</summary>
        public int Missing(int mark) => TradeOf(mark) < 0 ? -1 : missing[mark];
        /// <summary>Address that supplies these goods, or -1 when they come from a wholesaler outside the district.</summary>
        public int SupplierOf(int mark, int good) => TradeOf(mark) < 0 || !Needs(mark, good) ? -1 : BestSupplier(mark, good, 0);
        /// <summary>Family that earns from an address: its owner, or whoever collects protection there. -1 for nobody.</summary>
        public int EarnerOf(int mark) => mark < Catalog.Length && Buildings[mark].Owner >= 0 ? Buildings[mark].Owner : Marks == null ? -1 : Marks[mark].Protector;
        /// <summary>Dollars a minute an address takes from its guests while it works.</summary>
        public int IncomePerMinute(int mark)
        {
            if (TradeOf(mark) < 0) return 0;
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[mark]];
            return trade.Income * 60 * Rules.Frequency / trade.Ticks;
        }
        /// <summary>Dollars a family has earned with goods since the start.</summary>
        public int TradeProfit(int family) => profits == null ? 0 : profits[family];
        /// <summary>What an address pays for one unit now. Goods of the own family cost nothing.</summary>
        public int CostOf(int mark, int good) => TradeOf(mark) < 0 ? 0 : UnitPrice(mark, SupplierOf(mark, good), good);
        /// <summary>The n-th address that buys these goods here, or -1. A good of -1 counts everything that is sold here.</summary>
        public int CustomerOf(int mark, int good, int n)
        {
            if (TradeOf(mark) < 0) return -1;
            for (int m = 0; m < Marks.Length; m++) if (BuysFrom(m, mark, good) && n-- == 0) return m;
            return -1;
        }
        /// <summary>Write the addresses supplied by this one into a list. Returns how many there are, at most the length of the list.</summary>
        public int Customers(int mark, int[] into)
        {
            int count = 0;
            for (int m = 0; TradeOf(mark) >= 0 && m < Marks.Length && count < into.Length; m++) if (BuysFrom(m, mark, -1)) into[count++] = m;
            return count;
        }
        /// <summary>Seconds until a hand cart brings these goods, or -1 when none is on its way.</summary>
        public int CartDue(int mark, int good) => TradeOf(mark) < 0 || carts[Slot(mark, good)] == 0 ? -1 : Math.Max(0, carts[Slot(mark, good)] - (int)Clock.Ticks) / Rules.Frequency;

        private bool BuysFrom(int customer, int supplier, int good)
        {
            if (TradeOf(customer) < 0 || customer == supplier) return false;
            foreach (var need in Economy.Trades[Economy.TradeOf[customer]].Needs)
                if ((good < 0 || need.Good == good) && BestSupplier(customer, need.Good, 0) == supplier) return true;
            return false;
        }

        private bool Needs(int mark, int good) => Lists(Economy.Trades[Economy.TradeOf[mark]].Needs, good);
        private bool Makes(int mark, int good) => TradeOf(mark) >= 0 && Lists(Economy.Trades[Economy.TradeOf[mark]].Makes, good);
        private static bool Lists(GoodAmount[] list, int good)
        {
            foreach (var amount in list) if (amount.Good == good) return true;
            return false;
        }

        private int Room(int mark, int good) => Math.Max(0, Economy.Trades[Economy.TradeOf[mark]].Capacity - stock[Slot(mark, good)]);

        // ---------------------------------------------------------------- who supplies whom
        // The own family first, then independents, then rivals without a war. Among equals the closest. Units is what must be in store.
        private int BestSupplier(int mark, int good, int units)
        {
            int best = -1;
            float easiest = float.MaxValue;
            for (int s = 0; s < Marks.Length; s++)
            {
                if (s == mark || !Makes(s, good) || Shut(s) || !Sells(s, mark) || units > 0 && stock[Slot(s, good)] - Promised(s, good) < units) continue;
                float effort = Kinship(s, mark) * 10000 + (Outruns(mark, s, good) ? 1000 : 0) + Marks[s].Door.Distance(Marks[mark].Door);
                if (effort < easiest) { easiest = effort; best = s; }
            }
            return best;
        }

        // A busy restaurant would empty a small bakery in no time, so it orders from somebody who makes at least as much as it uses.
        private bool Outruns(int customer, int supplier, int good)
        {
            ref readonly var buyer = ref Economy.Trades[Economy.TradeOf[customer]];
            ref readonly var maker = ref Economy.Trades[Economy.TradeOf[supplier]];
            return UnitsOf(buyer.Needs, good) * (long)maker.Ticks > UnitsOf(maker.Makes, good) * (long)buyer.Ticks;
        }

        private static int UnitsOf(GoodAmount[] list, int good)
        {
            foreach (var amount in list) if (amount.Good == good) return amount.Units;
            return 0;
        }

        // Nobody arms the enemy, and nobody pours his whisky.
        private bool Sells(int supplier, int customer)
        {
            int seller = EarnerOf(supplier), buyer = EarnerOf(customer);
            return seller < 0 || buyer < 0 || seller == buyer || Relation(seller, buyer).State != Accord.War;
        }

        private int Kinship(int supplier, int customer)
        {
            int seller = EarnerOf(supplier);
            return seller < 0 ? 1 : seller == EarnerOf(customer) ? 0 : 2;
        }

        // ---------------------------------------------------------------- every tick
        private void TradeGoods()
        {
            int now = (int)Clock.Ticks;
            for (int m = 0; m < Marks.Length; m++) if (Economy.TradeOf[m] >= 0) Labour(m, 1);
            // Shelves are checked once a second, a slice per tick, so 8x speed stays cheap.
            for (int m = now % Rules.Frequency; m < Marks.Length; m += Rules.Frequency) if (Economy.TradeOf[m] >= 0) Restock(m, now);
            Mirror();
        }

        // One tick of work at one address. The needs are used up when a round begins, the products and the money appear when it ends.
        private void Labour(int mark, int ticks)
        {
            if (TradeOf(mark) < 0) return;
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[mark]];
            missing[mark] = -1;
            if (Shut(mark)) { states[mark] = TradeState.Closed; return; }
            if (!Staffed(mark)) { states[mark] = TradeState.NoStaff; return; }
            if (work[mark] == 0)
            {
                if (trade.Income == 0 && Full(mark, trade)) { states[mark] = TradeState.StoreFull; return; }
                foreach (var need in trade.Needs)
                {
                    if (stock[Slot(mark, need.Good)] >= need.Units) continue;
                    missing[mark] = need.Good;
                    if (states[mark] == TradeState.Working) RunDry(mark, need.Good);
                    states[mark] = TradeState.NoGoods;
                    return;
                }
                if (ticks == 0) return;                     // before the first tick nobody has begun
                foreach (var need in trade.Needs)
                {
                    stock[Slot(mark, need.Good)] -= need.Units;
                    Flows[need.Good].Used += need.Units;
                }
            }
            states[mark] = TradeState.Working;
            work[mark] += ticks;
            if (work[mark] < trade.Ticks) return;
            work[mark] = 0;
            Finish(mark, trade);
        }

        // A family needs an operator on duty. An independent shop needs its keeper, so a kidnapping closes the counter.
        private bool Staffed(int mark) => mark < Catalog.Length ? Buildings[mark].Owner < 0 || Buildings[mark].Staff > 0 : Marks[mark].State is not (KeeperState.Held or KeeperState.Dead);

        private bool Full(int mark, in TradeDef trade)
        {
            foreach (var product in trade.Makes) if (Room(mark, product.Good) > 0) return false;
            return trade.Makes.Length > 0;
        }

        private void RunDry(int mark, int good)
        {
            if (Holding(mark) != 0 || Clock.Ticks < dryNews) return;
            dryNews = (int)Clock.Ticks + Rules.Frequency * 60;
            News = Catalog[mark].Name + " ran out of " + Economy.Goods[good].Name.ToLowerInvariant() + " and stands still.";
        }

        private void Finish(int mark, in TradeDef trade)
        {
            foreach (var product in trade.Makes)
            {
                int units = Math.Min(product.Units, Room(mark, product.Good));
                stock[Slot(mark, product.Good)] += units;
                Flows[product.Good].Made += units;
            }
            if (Holding(mark) < 0) return;                  // independent keepers keep their own books
            ref var shop = ref Buildings[mark];
            ref var ledger = ref Families[shop.Owner];
            shop.Sales++;
            if (trade.Heat > 0) ledger.Heat = Math.Min(100, ledger.Heat + trade.Heat / (shop.Protection + 1));
            if (trade.Illegal) { shop.Till += trade.Income; books.Guests += trade.Income; return; }
            // Police cars at the door keep honest guests away. Only completed legal sales can conceal an illegal take.
            int revenue = trade.Income * (100 - ledger.Heat) / 100, wash = Math.Min(ledger.Dirty, Math.Min(trade.Wash, revenue));
            shop.Till += revenue;
            books.Guests += revenue;
            if (wash <= 0) return;
            int cleaned = wash * Rules.WashPercent / 100;
            ledger.Dirty -= wash;
            ledger.Clean += cleaned;
            ledger.Washed += cleaned;
            books.WashLoss += wash - cleaned;
        }

        // The older counters of a site show its first need and its first product, so every older reader stays right.
        private void Mirror()
        {
            for (int s = 0; s < Catalog.Length; s++)
            {
                if (Economy.TradeOf[s] < 0) continue;
                ref readonly var trade = ref Economy.Trades[Economy.TradeOf[s]];
                Buildings[s].InputStock = trade.Needs.Length > 0 ? stock[Slot(s, trade.Needs[0].Good)] : 0;
                Buildings[s].OutputStock = trade.Makes.Length > 0 ? stock[Slot(s, trade.Makes[0].Good)] : 0;
            }
        }

        // ---------------------------------------------------------------- hand carts
        // Trucks are few. Whoever waits too long for one gets a small cart: enough to stay alive, not enough to do well.
        private void Restock(int mark, int now)
        {
            foreach (var need in Economy.Trades[Economy.TradeOf[mark]].Needs)
            {
                int at = Slot(mark, need.Good), room = Shortage(mark, need.Good);
                if (room == 0 || Shut(mark) || stock[at] > Shelf(mark) / 2) { carts[at] = 0; continue; }
                if (carts[at] == 0)
                {
                    carts[at] = now + (BestSupplier(mark, need.Good, 1) >= 0 ? Economy.CartTicks : Economy.WholesaleTicks);
                    continue;
                }
                if (now < carts[at]) continue;
                carts[at] = 0;
                if (TruckFor(mark, need.Good) >= 0) continue;           // a truck is round the corner already
                int supplier = BestSupplier(mark, need.Good, 1), units = Math.Min(room, Math.Max(need.Units, Economy.CartUnits));
                if (supplier >= 0)
                {
                    units = Math.Min(units, stock[Slot(supplier, need.Good)]);
                    stock[Slot(supplier, need.Good)] -= units;
                }
                else Flows[need.Good].Imported += units;
                stock[at] += units;
                Settle(mark, supplier, need.Good, units);
            }
        }

        // Nobody fills the cellar of a business that has no operator. A small reserve lets it open at once.
        // The first loads of the evening were ordered before anybody knew who comes to work.
        private int Shelf(int mark)
        {
            int capacity = Economy.Trades[Economy.TradeOf[mark]].Capacity;
            return Unmanned(mark) ? Math.Max(1, capacity / 3) : capacity;
        }

        private bool Unmanned(int mark) => Holding(mark) >= 0 && Buildings[mark].Staff == 0 && Clock.Ticks > 0;

        private int Shortage(int mark, int good) => Math.Max(0, Shelf(mark) - stock[Slot(mark, good)]);

        // ---------------------------------------------------------------- money
        private int UnitPrice(int customer, int supplier, int good)
        {
            int price = Economy.Goods[good].Price;
            if (supplier < 0) return price;
            int seller = EarnerOf(supplier);
            if (seller >= 0 && seller == Holding(customer)) return 0;
            return price == 0 ? 0 : Math.Max(1, price * Economy.LocalPercent / 100);
        }

        // Paid on delivery. A family pays from the till first. What it cannot pay is written off, so an empty purse never closes a business for good.
        private void Settle(int customer, int supplier, int good, int units)
        {
            int sum = UnitPrice(customer, supplier, good) * units, payer = Holding(customer);
            if (sum == 0) return;
            if (payer >= 0)
            {
                int till = Math.Min(Buildings[customer].Till, sum), purse = Math.Min(Purse(payer), sum - till);
                Buildings[customer].Till -= till;
                Spend(payer, purse);
                sum = till + purse;
                books.Bought += sum;
            }
            int seller = supplier < 0 ? -1 : EarnerOf(supplier);
            if (seller < 0) return;                         // the money leaves the district
            if (Holding(supplier) == seller) Buildings[supplier].Till += sum;
            else
            {
                sum = sum * Economy.ProtectorPercent / 100;
                Families[seller].Dirty += sum;
            }
            profits[seller] += sum;
            books.Sold += sum;
        }

        /// <summary>Whether the till of a business holds dirty money.</summary>
        public bool DirtyTill(int site) => TradeOf(site) >= 0 ? Economy.Trades[Economy.TradeOf[site]].Illegal : Catalog[site].Suspicion > 0;

        // ---------------------------------------------------------------- theft and ruin
        // A bomb or a fire destroys the store room and the round of work in progress.
        private void Ruin(int mark)
        {
            if (TradeOf(mark) < 0) return;
            work[mark] = 0;
            for (int g = 0; g < Economy.Goods.Length; g++)
            {
                Flows[g].Lost += stock[Slot(mark, g)];
                stock[Slot(mark, g)] = 0;
            }
            Mirror();
        }

        // Raiders carry off half of everything on the shelves.
        private int Plunder(int mark, int family)
        {
            if (TradeOf(mark) < 0) return 0;
            int cash = 0;
            for (int g = 0; g < Economy.Goods.Length; g++)
            {
                int units = stock[Slot(mark, g)] / 2;
                stock[Slot(mark, g)] -= units;
                cash += Stash(family, g, units, mark, out _);
            }
            Mirror();
            return cash;
        }

        // Stolen goods go to our own store rooms first. The rest is sold cheaply, and the dollars are returned.
        private int Stash(int family, int good, int units, int except, out int kept)
        {
            kept = 0;
            for (int s = 0; s < Catalog.Length && units > 0; s++)
            {
                if (s == except || Buildings[s].Owner != family || TradeOf(s) < 0 || !Needs(s, good) && !Makes(s, good)) continue;
                int put = Math.Min(units, Room(s, good));
                stock[Slot(s, good)] += put;
                units -= put;
                kept += put;
            }
            Flows[good].Lost += units;                      // sold to somebody who takes it out of the district
            return units * Economy.Goods[good].Price * Economy.FencePercent / 100;
        }

        // ---------------------------------------------------------------- what rivals understand
        private const int FlowWorth = 45;           // one supply line counts as much as this many dollars in a rival's plans

        // How much it helps a family to take or to ruin this supplier. Taking it feeds own shops, ruining it starves enemies.
        private int Leverage(int family, int mark, bool take)
        {
            int worth = 0;
            for (int m = 0; TradeOf(mark) >= 0 && m < Marks.Length; m++)
            {
                if (m == mark) continue;
                int side = EarnerOf(m);
                if (side < 0) continue;
                bool own = side == family, enemy = !own && Relation(family, side).State == Accord.War;
                if (!own && !enemy) continue;
                if (own && take && Feeds(mark, m) || enemy && BuysFrom(m, mark, -1)) worth += FlowWorth;
                else if (own && !take && BuysFrom(m, mark, -1)) worth -= FlowWorth;     // nobody burns his own supplier
            }
            return worth;
        }

        private bool Feeds(int supplier, int customer)
        {
            if (TradeOf(customer) < 0) return false;
            foreach (var need in Economy.Trades[Economy.TradeOf[customer]].Needs) if (Makes(supplier, need.Good)) return true;
            return false;
        }

        // What a rival thinks a business brings in one trade cycle.
        private int SiteWorth(int family, int site)
        {
            if (TradeOf(site) < 0) return Catalog[site].Sale;
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[site]];
            return (int)((long)trade.Income * Rules.Cycle / trade.Ticks) + Leverage(family, site, true);
        }

        private bool Washes(int site) => (TradeOf(site) < 0 ? Catalog[site].WashLimit : Economy.Trades[Economy.TradeOf[site]].Wash) > 0;

        // Minutes of persuasion a family would gladly spend on a shop that buys from it or feeds it.
        private int Appetite(int family, int mark)
        {
            int wish = 0;
            for (int s = 0; TradeOf(mark) >= 0 && s < Catalog.Length; s++)
            {
                if (Buildings[s].Owner != family) continue;
                if (Feeds(s, mark)) wish += 14;
                if (Feeds(mark, s)) wish += 8;
            }
            return wish;
        }

        // The enemy address whose fire hurts most: what pays the enemy, and even more what feeds him.
        private int BestFire(int family)
        {
            int best = -1, most = 0;
            for (int m = 0; m < Marks.Length; m++)
            {
                int enemy = EarnerOf(m);
                if (enemy < 0 || enemy == family || TradeOf(m) < 0 || Shut(m) || Relation(family, enemy).State != Accord.War) continue;
                int starved = Leverage(family, m, false);
                if (m < Catalog.Length && starved <= 0) continue;           // a front that supplies nobody is worth more in one piece
                int worth = 20 + starved - (m < Catalog.Length ? Buildings[m].Protection * FlowWorth : 0);
                if (worth > most) { most = worth; best = m; }
            }
            return best;
        }
    }
}
