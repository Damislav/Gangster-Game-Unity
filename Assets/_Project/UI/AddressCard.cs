using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Everything the family knows about the chosen building: who runs it, what it pays, and who lives and works there.</summary>
    internal sealed class AddressCard
    {
        private const int Rows = 7;
        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Color[] colors;
        private readonly Label kind, address;
        private readonly VisualElement[] rows = new VisualElement[Rows];
        private readonly Label[] names = new Label[Rows], values = new Label[Rows];
        private readonly Button inspect;
        private readonly VisualElement panel;
        private readonly Label postal;
        private readonly TenantList tenants;
        private int used;

        internal AddressCard(LittleItaly game, VisualElement root, Color[] colors, Func<string, Action, Button> on)
        {
            this.game = game;
            this.colors = colors;
            sim = game.Sim;
            kind = root.Q<Label>("kind");
            address = root.Q<Label>("address");
            var facts = root.Q("facts");
            for (int i = 0; i < Rows; i++)
            {
                rows[i] = new VisualElement();
                rows[i].AddToClassList("fact");
                rows[i].Add(names[i] = new Label());
                rows[i].Add(values[i] = new Label());
                names[i].AddToClassList("caption");
                facts.Add(rows[i]);
            }
            panel = root.Q("site");
            postal = root.Q<Label>("postal");
            tenants = new TenantList(game, root);
            on("closeSite", game.Unpick);
            on("siteJobs", () => game.Offer(-1, -1, game.Mark)).style.display = sim.Jobs == null ? DisplayStyle.None : DisplayStyle.Flex;
            inspect = on("inspect", () => game.Center(true));
            on("locate", () => game.Center(false));
        }

        internal void Refresh()
        {
            panel.style.display = game.Picked ? DisplayStyle.Flex : DisplayStyle.None;
            if (!game.Picked) return;
            used = 0;
            inspect.style.display = game.Mark == game.Address ? DisplayStyle.Flex : DisplayStyle.None;       // only the businesses have rooms
            tenants.Refresh(game.Mark);
            postal.text = tenants.House;
            postal.style.display = tenants.House == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (game.Mark != game.Address) { Independent(); Trim(); return; }
            var place = sim.Catalog[game.Address];
            var books = sim.Buildings[game.Address];
            address.text = place.Name;
            kind.text = books.Owner < 0 ? "CITY SERVICE" : sim.War.Names[books.Owner].ToUpperInvariant() + (place.Suspicion > 0 ? ", ILLEGAL" : ", LEGAL FRONT");
            kind.style.color = books.Owner < 0 ? Color.white : colors[books.Owner];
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
                case Site.Warehouse:
                    Fact("Freight", books.OutputStock + " of " + place.StockLimit);
                    Fact("Deliveries", sim.Deliveries.ToString());
                    break;
                default:
                    Trade(place, books);
                    break;
            }
            Trim();
        }

        private void Trim()
        {
            for (int i = 0; i < Rows; i++) rows[i].style.display = i < used ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Independent()
        {
            ref var mark = ref sim.Marks[game.Mark];
            address.text = mark.Name;
            bool smuggler = mark.Kind == MarkKind.Smuggler;
            kind.text = smuggler ? "UNDER THE COUNTER" : mark.Protector < 0 ? mark.Kind == MarkKind.Tenement ? "PRIVATE HOUSE, PAYS NOBODY" : "INDEPENDENT SHOP" : "PAYS " + sim.War.Names[mark.Protector].ToUpperInvariant();
            kind.style.color = mark.Protector < 0 ? Color.white : colors[mark.Protector];
            Fact(mark.Trade == null ? "Keeper" : char.ToUpperInvariant(mark.Trade[0]) + mark.Trade.Substring(1), mark.Keeper);
            if (smuggler)
            {
                Fact("Guns for sale", mark.Stock + ", $" + sim.PriceOf(JobKind.BuyGun, game.Mark) + " each");
                Fact("Bomb", "$" + sim.PriceOf(JobKind.BuyBomb, game.Mark));
                Fact("Petrol", "$" + sim.PriceOf(JobKind.BuyPetrol, game.Mark));
                return;
            }
            Fact("Fear of us", sim.Fear(game.Mark, 0) + ", pays at " + sim.FearNeeded(game.Mark, 0));
            Fact("Protection", "$" + mark.Fee + " per collection");
            Fact("Condition", Condition(mark));
        }

        private string Condition(in Mark mark) => mark.Bomber >= 0 ? "A clock is ticking" : mark.BurningUntil > sim.Clock.Ticks ? "On fire" : mark.State switch
        {
            KeeperState.Held => mark.Holder == 0 ? "In our cellar" : "Keeper missing", KeeperState.Dead => "Keeper dead", KeeperState.Hurt => "Keeper hurt",
            _ => sim.Shut(game.Mark) ? "Boarded up" : mark.QuietUntil > sim.Clock.Ticks ? "On our payroll" : "Open"
        };

        private void Trade(in BuildingArchetypeDef place, in BuildingInstance books)
        {
            Fact(place.Input.ToString(), books.InputStock + " of " + place.StockLimit);
            Fact(place.Output == Goods.None ? "Sales" : "Barrels", (place.Output == Goods.None ? books.Sales : books.OutputStock).ToString());
            Fact("Till", "$" + books.Till);
            Fact("Staff and guards", books.Staff + " and " + books.Protection);
            if (sim.Jobs != null && books.Owner > 0) Fact(sim.Marks[game.Address].Keeper, "Fear " + sim.Fear(game.Address, 0) + " of " + sim.FearNeeded(game.Address, 0));
            if (sim.Challenger[game.Address] >= 0) Fact("Attack against defence", sim.Strength(game.Address, true) + " against " + sim.Strength(game.Address, false));
        }

        private void Fact(string name, string value)
        {
            names[used].text = name;
            values[used++].text = value;
        }

        private static string Duty(CallState state) => state switch { CallState.Idle => "Ready", CallState.Responding => "On a call", CallState.Working => "On the scene", _ => "Returning" };
    }

    /// <summary>The people who live or work in a building. A click on a name opens the same menu as a click on that person in the street.</summary>
    internal sealed class TenantList
    {
        private const int Rows = 6;
        private const float SameHouse = 3;          // metres between the door of a shop and the door of the house it belongs to

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement panel;
        private readonly Button[] rows = new Button[Rows];
        private readonly Label[] names = new Label[Rows], states = new Label[Rows];
        private readonly VisualElement[] eyes = new VisualElement[Rows];
        private readonly int[] people = new int[Rows];
        private int shown = -1, count;

        /// <summary>Postal address of the building, or null for the businesses of the district.</summary>
        internal string House { get; private set; }

        internal TenantList(LittleItaly game, VisualElement root)
        {
            this.game = game;
            sim = game.Sim;
            panel = root.Q("people");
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
            panel.style.display = count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            for (int i = 0; i < Rows; i++)
            {
                rows[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= count) continue;
                ref var person = ref sim.Residents[people[i]];
                names[i].text = person.Name;
                states[i].text = person.Trade + ", " + State(person);
                eyes[i].style.display = game.Witnessing(people[i]) ? DisplayStyle.Flex : DisplayStyle.None;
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
            count = 0;
            House = null;
            if (sim.Residents == null) return;
            int home = -1;
            var door = sim.Marks[mark].Door;
            for (int h = 0; mark >= sim.Catalog.Length && h < sim.Houses.Length; h++) if (sim.Houses[h].Door.Distance(door) < SameHouse) { home = h; break; }
            if (home >= 0) House = sim.Houses[home].Name;
            // Whoever works here comes first, then the tenants upstairs.
            for (int r = 0; r < sim.Residents.Length && count < Rows; r++) if (sim.Residents[r].Work == mark) people[count++] = r;
            for (int r = 0; r < sim.Residents.Length && count < Rows; r++) if (sim.Residents[r].Work != mark && home >= 0 && sim.Residents[r].Home == home) people[count++] = r;
        }
    }
}
