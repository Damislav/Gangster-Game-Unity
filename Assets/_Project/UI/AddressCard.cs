using System;
using MafiaSim.Core;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The index card of the chosen address: what is upstairs and downstairs, who collects there, how afraid the keeper is,
    /// which goods come in and go out, why the business stands still, and who lives and works there.
    /// </summary>
    internal sealed class AddressCard
    {
        private const int Rows = 5;
        private static readonly Color nobody = new(.36f, .27f, .20f);

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Color[] inks;
        private readonly VisualElement panel, up, down, mood, moodFill, moodNeed;
        private readonly Label address, postal, kind, upstairs, downstairs, trading, moodText, trouble;
        private readonly VisualElement[] rows = new VisualElement[Rows];
        private readonly Label[] names = new Label[Rows], values = new Label[Rows];
        private readonly Button inspect;
        private readonly TenantList tenants;
        private readonly GoodsList goods;
        private int used;

        internal AddressCard(LittleItaly game, VisualElement root, Color[] inks, Func<string, Action, Button> on, Action cars)
        {
            this.game = game;
            this.inks = inks;
            sim = game.Sim;
            panel = root.Q("site");
            address = root.Q<Label>("address"); postal = root.Q<Label>("postal"); kind = root.Q<Label>("kind");
            upstairs = root.Q<Label>("upstairs"); downstairs = root.Q<Label>("downstairs"); trading = root.Q<Label>("trading");
            up = upstairs.parent; down = downstairs.parent;
            mood = root.Q("mood"); moodText = root.Q<Label>("moodText"); moodFill = root.Q("moodFill"); moodNeed = root.Q("moodNeed");
            trouble = root.Q<Label>("trouble");
            var facts = root.Q("facts");
            for (int i = 0; i < Rows; i++)
            {
                rows[i] = Elements.Part(facts, "fact");
                names[i] = Elements.Text(rows[i], "caption");
                values[i] = Elements.Text(rows[i], "typed");
            }
            tenants = new TenantList(game, root);
            goods = new GoodsList(game, root.Q("goods"));
            on("closeSite", game.Unpick);
            Elements.Show(on("siteJobs", () => game.Offer(-1, -1, game.Mark)), sim.Jobs != null);
            inspect = on("inspect", () => { if (Garage) cars(); else game.Center(true); });
            on("locate", () => game.Center(false));
        }

        // Cars are bought where the sign says garage.
        private bool Garage => sim.Cars != null && Shop && (Says(Shop.shopName) || Shop.business && Says(Shop.business.tradeName));
        private ShopSO Shop => game.Mark < sim.Catalog.Length ? null : game.shops[game.Mark - sim.Catalog.Length].shop;
        private static bool Says(string name) => name != null && name.IndexOf("garage", StringComparison.OrdinalIgnoreCase) >= 0;

        internal void Refresh(bool shown)
        {
            Elements.Slide(panel, shown);
            if (!shown) return;
            used = 0;
            tenants.Refresh(game.Mark);
            goods.Refresh(game.Mark);
            postal.text = tenants.House;
            Elements.Show(postal, tenants.House != null);
            bool garage = Garage;
            Elements.Show(inspect, garage || game.Mark == game.Address);       // only the family businesses have rooms
            inspect.text = garage ? "Buy a car" : "Look inside";
            address.text = sim.PlaceName(game.Mark);
            if (game.Mark == game.Address) Business();
            else Independent();
            Trouble();
            for (int i = 0; i < Rows; i++) Elements.Show(rows[i], i < used);
        }

        private void Stamp(string words, int family)
        {
            var ink = family < 0 ? nobody : inks[family];
            kind.text = words;
            kind.style.color = ink;
            kind.style.borderTopColor = kind.style.borderBottomColor = kind.style.borderLeftColor = kind.style.borderRightColor = ink;
        }

        private void Fact(string name, string value)
        {
            if (used == Rows) return;
            names[used].text = name;
            values[used++].text = value;
        }

        // ---------------------------------------------------------------- floors
        private void Floors(string above, string below, string income)
        {
            Elements.Show(up, above != null);
            Elements.Show(down, below != null);
            upstairs.text = above;
            downstairs.text = below;
            trading.text = income;
        }

        // Name and income of the business on the ground floor when the goods economy is on.
        private bool Working(out string name, out string income)
        {
            int trade = sim.TradeOf(game.Mark);
            name = trade < 0 ? null : sim.Economy.Trades[trade].Name;
            int money = sim.IncomePerMinute(game.Mark);
            income = money > 0 ? "$" + money + " a minute" : "";       // a workshop earns through its customers, not over the counter
            return trade >= 0;
        }

        // ---------------------------------------------------------------- a business of the families
        private void Business()
        {
            var place = sim.Catalog[game.Address];
            var books = sim.Buildings[game.Address];
            Stamp(books.Owner < 0 ? "City service" : place.Kind == Site.Compound ? sim.War.Names[books.Owner] + " family" : sim.War.Names[books.Owner] + (sim.DirtyTill(game.Address) ? ", illegal" : ", honest front"), books.Owner);
            bool works = Working(out string trade, out string income);
            Floors(null, works ? trade : null, income);
            Fear(sim.Jobs != null && books.Owner > 0);
            switch (place.Kind)
            {
                case Site.Precinct:
                    Fact("Captain", sim.Ledger.Captain.ToString());
                    Fact("Raid", sim.Ledger.Police == Response.Quiet ? "None planned" : sim.Ledger.Police.ToString());
                    if (sim.Emergency != null) Fact("Patrol car", Duty(sim.Patrol.State));
                    break;
                case Site.Hospital:
                    if (sim.Emergency != null) Fact("Ambulance", Duty(sim.Ambulance.State));
                    Fact("Recovery", sim.War.Recovery / sim.Rules.Frequency + " seconds");
                    break;
                case Site.Compound:
                    Fact("Home", game.charter.compound[Mathf.Clamp(sim.Ledger.CompoundTier, 1, game.charter.compound.Length) - 1].title);
                    Fact("Guards", books.Protection.ToString());
                    break;
                default:
                    Till(place, books, works);
                    break;
            }
        }

        private void Till(in BuildingArchetypeDef place, in BuildingInstance books, bool works)
        {
            if (!works && place.Kind == Site.Warehouse)
            {
                Fact("Freight", books.OutputStock + " of " + place.StockLimit);
                Fact("Deliveries", sim.Deliveries.ToString());
                return;
            }
            if (!works) Fact(place.Input.ToString(), books.InputStock + " of " + place.StockLimit);
            Fact("In the till", "$" + books.Till);
            Fact("Staff and guards", books.Staff + " and " + books.Protection);
            if (sim.Challenger[game.Address] >= 0) Fact("Attack against defence", sim.Strength(game.Address, true) + " against " + sim.Strength(game.Address, false));
        }

        // ---------------------------------------------------------------- an independent house or shop
        private void Independent()
        {
            ref var mark = ref sim.Marks[game.Mark];
            bool smuggler = mark.Kind == MarkKind.Smuggler, house = mark.Kind == MarkKind.Tenement;
            int flats = Shop ? Shop.flats : 0;
            Stamp(smuggler && mark.Protector < 0 ? "Under the counter" : mark.Protector < 0 ? "Pays nobody" : "Pays " + sim.War.Names[mark.Protector], mark.Protector);
            bool works = Working(out string trade, out string income);
            Floors(flats > 0 ? flats + (flats == 1 ? " flat upstairs" : " flats upstairs") : null, works ? trade : house ? null : "Shop on the ground floor", works ? income : "");
            Fact(string.IsNullOrEmpty(mark.Trade) ? "Keeper" : char.ToUpperInvariant(mark.Trade[0]) + mark.Trade.Substring(1), mark.Keeper);
            Fear(!smuggler);
            if (smuggler)
            {
                Fact("Guns for sale", mark.Stock + ", $" + sim.PriceOf(JobKind.BuyGun, game.Mark) + " each");
                Fact("Bomb", "$" + sim.PriceOf(JobKind.BuyBomb, game.Mark));
                Fact("Petrol", "$" + sim.PriceOf(JobKind.BuyPetrol, game.Mark));
                return;
            }
            Fact("Protection", "$" + mark.Fee + " per collection");
            string condition = Condition(mark);
            if (condition != null) Fact("Condition", condition);
        }

        private string Condition(in Mark mark) => mark.Bomber >= 0 ? "A clock is ticking" : mark.BurningUntil > sim.Clock.Ticks ? "On fire" : mark.State switch
        {
            KeeperState.Held => mark.Holder == 0 ? "In our cellar" : "Keeper missing", KeeperState.Dead => "Keeper dead", KeeperState.Hurt => "Keeper hurt",
            _ => sim.Shut(game.Mark) ? "Boarded up" : mark.QuietUntil > sim.Clock.Ticks ? "On our payroll" : null
        };

        private void Fear(bool shown)
        {
            Elements.Show(mood, shown);
            if (!shown) return;
            int fear = sim.Fear(game.Mark, 0), need = sim.FearNeeded(game.Mark, 0);
            moodText.text = fear >= need ? fear + ", pays" : fear + ", pays at " + need;
            moodFill.style.width = Length.Percent(fear);
            moodNeed.style.left = Length.Percent(need);
        }

        // ---------------------------------------------------------------- why it stands still
        private void Trouble()
        {
            string words = Reason();
            Elements.Show(trouble, words != null);
            trouble.text = words;
            trouble.EnableInClassList("fine", sim.StateOf(game.Mark) == TradeState.Working);
        }

        private string Reason() => sim.StateOf(game.Mark) switch
        {
            TradeState.Working => "Business is running.",
            TradeState.NoStaff => game.Mark < sim.Catalog.Length && sim.Buildings[game.Mark].Owner == 0 ? "Stands still. Send somebody to run it." : "Stands still. Nobody is at work.",
            TradeState.NoGoods => sim.Missing(game.Mark) is var good && good >= 0 ? "Stands still. Out of " + sim.Economy.Goods[good].Name.ToLowerInvariant() + "." : "Stands still. The store room is empty.",
            TradeState.StoreFull => "Stands still. The store room is full and nobody buys.",
            TradeState.Closed => "Closed for now.",
            _ => null
        };

        private static string Duty(CallState state) => state switch { CallState.Idle => "Ready", CallState.Responding => "On a call", CallState.Working => "On the scene", _ => "Returning" };
    }

    /// <summary>Goods of a business as small meters: what it needs and from where, what it makes and for whom.</summary>
    internal sealed class GoodsList
    {
        private const int Rows = 5, Pips = 6;

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement panel;
        private readonly VisualElement[] rows = new VisualElement[Rows], icons = new VisualElement[Rows], pips = new VisualElement[Rows * Pips];
        private readonly Label[] names = new Label[Rows], partners = new Label[Rows], counts = new Label[Rows];
        private readonly string[] symbols = new string[Rows];
        private readonly int[] buyers;

        internal GoodsList(LittleItaly game, VisualElement panel)
        {
            this.game = game;
            this.panel = panel;
            sim = game.Sim;
            buyers = new int[sim.Marks?.Length ?? sim.Catalog.Length];
            for (int i = 0; i < Rows; i++)
            {
                rows[i] = Elements.Part(panel, "ware");
                icons[i] = Elements.Part(Elements.Part(rows[i], "goodIcon"), "icon");
                var words = Elements.Part(rows[i], "goodWords");
                names[i] = Elements.Text(words, "goodName");
                partners[i] = Elements.Text(words, "goodWho");
                var stock = Elements.Part(rows[i], "wareStock");
                counts[i] = Elements.Text(stock, "goodCount", "typed");
                var meter = Elements.Part(stock, "pips");
                for (int p = 0; p < Pips; p++) pips[i * Pips + p] = Elements.Part(meter, "pip");
            }
        }

        internal void Refresh(int mark)
        {
            int trade = sim.TradeOf(mark), used = 0;
            Elements.Show(panel, trade >= 0);
            if (trade < 0) return;
            var work = sim.Economy.Trades[trade];
            foreach (var need in work.Needs) if (used < Rows) Write(used++, mark, need.Good, work.Capacity, From(mark, need.Good), sim.Stock(mark, need.Good) < need.Units);
            foreach (var made in work.Makes) if (used < Rows) Write(used++, mark, made.Good, work.Capacity, To(mark, made.Good), false);
            for (int i = used; i < Rows; i++) Elements.Show(rows[i], false);
        }

        private void Write(int row, int mark, int good, int capacity, string partner, bool empty)
        {
            var look = game.charter.economy.goods[good];
            int stock = sim.Stock(mark, good);
            Elements.Show(rows[row], true);
            Elements.Picture(icons[row], ref symbols[row], string.IsNullOrEmpty(look.icon) ? "crate" : look.icon);
            icons[row].style.unityBackgroundImageTintColor = Ink(look.tint);
            names[row].text = sim.Economy.Goods[good].Name;
            partners[row].text = partner;
            counts[row].text = stock + "/" + capacity;
            rows[row].EnableInClassList("empty", empty);
            int full = stock <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(stock * Pips / (float)capacity), 1, Pips);
            for (int p = 0; p < Pips; p++) pips[row * Pips + p].EnableInClassList("full", p < full);
        }

        /// <summary>The colour of a kind of goods, dark enough for paper.</summary>
        internal static Color Ink(Color tint)
        {
            var ink = Color.Lerp(tint, Color.black, .42f);
            ink.a = 1;
            return ink;
        }

        private string From(int mark, int good)
        {
            int supplier = sim.SupplierOf(mark, good), cost = sim.CostOf(mark, good);
            return "from " + (supplier < 0 ? "a wholesaler" : sim.PlaceName(supplier)) + (cost > 0 ? ", $" + cost : ", free");
        }

        private string To(int mark, int good)
        {
            int count = 0, first = -1;
            for (int buyer; (buyer = sim.CustomerOf(mark, good, count)) >= 0 && count < buyers.Length; count++) if (first < 0) first = buyer;
            return count == 0 ? "nobody buys it yet" : "to " + sim.PlaceName(first) + (count > 1 ? " and " + (count - 1) + " more" : "");
        }
    }

    /// <summary>The people who live or work in a building. A click on a name opens the same menu as a click on that person in the street.</summary>
    internal sealed class TenantList
    {
        private const int Rows = 4;
        private const float SameHouse = 3;          // metres between the door of a shop and the door of the house it belongs to

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement panel;
        private readonly Label more;
        private readonly Button[] rows = new Button[Rows];
        private readonly Label[] names = new Label[Rows], states = new Label[Rows];
        private readonly VisualElement[] eyes = new VisualElement[Rows];
        private readonly int[] people = new int[Rows];
        private int shown = -1, count, total;

        /// <summary>Postal address of the building, or null for the businesses of the district.</summary>
        internal string House { get; private set; }

        internal TenantList(LittleItaly game, VisualElement root)
        {
            this.game = game;
            sim = game.Sim;
            panel = root.Q("people");
            more = root.Q<Label>("moreTenants");
            var list = root.Q("tenants");
            for (int i = 0; i < Rows; i++)
            {
                int row = i;
                rows[i] = new Button { focusable = false };
                rows[i].AddToClassList("tenant");
                rows[i].RegisterCallback<ClickEvent>(click => Open(row, click.position));
                var words = Elements.Part(rows[i], "tenantWords");
                names[i] = Elements.Text(words, "tenantName");
                states[i] = Elements.Text(words, "tenantState");
                eyes[i] = Elements.Part(rows[i], "icon", "witness");
                list.Add(rows[i]);
            }
        }

        private void Open(int row, Vector2 at)
        {
            float scale = panel.panel.visualTree.layout.width / Screen.width;
            game.Ask(new Target(Aim.Resident, people[row]), new Vector2(at.x / scale, Screen.height - at.y / scale));
        }

        /// <summary>Show the people of an address. The list of names is only searched when another address is chosen.</summary>
        internal void Refresh(int mark)
        {
            if (shown != mark) Find(mark);
            Elements.Show(panel, count > 0);
            Elements.Show(more, total > count);
            more.text = "and " + (total - count) + " more";
            for (int i = 0; i < Rows; i++)
            {
                Elements.Show(rows[i], i < count);
                if (i >= count) continue;
                ref var person = ref sim.Residents[people[i]];
                names[i].text = person.Name;
                states[i].text = person.Trade + ", " + State(person);
                Elements.Show(eyes[i], game.Witnessing(people[i]));
                rows[i].EnableInClassList("gone", person.Life == Life.Dead);
            }
        }

        private static string State(in Resident person) => person.Life == Life.Dead ? "dead" : person.Life == Life.Held ? "in a cellar" : person.Place switch
        {
            Whereabouts.Street => "out in the street", Whereabouts.Fleeing => "running away", Whereabouts.Down => "lying in the street", Whereabouts.Led => "being led away",
            Whereabouts.Ward => "in hospital", Whereabouts.Cellar => "in a cellar", _ => person.Life == Life.Hurt ? "indoors, hurt" : "indoors"
        };

        private void Find(int mark)
        {
            shown = mark;
            count = total = 0;
            House = null;
            if (sim.Residents == null) return;
            int home = -1;
            var door = sim.Marks[mark].Door;
            for (int h = 0; mark >= sim.Catalog.Length && h < sim.Houses.Length; h++) if (sim.Houses[h].Door.Distance(door) < SameHouse) { home = h; break; }
            if (home >= 0) House = sim.Houses[home].Name;
            // Whoever works here comes first, then the tenants upstairs.
            for (int r = 0; r < sim.Residents.Length; r++) if (sim.Residents[r].Work == mark) Add(r);
            for (int r = 0; r < sim.Residents.Length; r++) if (sim.Residents[r].Work != mark && home >= 0 && sim.Residents[r].Home == home) Add(r);
        }

        private void Add(int resident)
        {
            if (count < Rows) people[count++] = resident;
            total++;
        }
    }
}
