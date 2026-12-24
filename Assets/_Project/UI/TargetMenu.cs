using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The small menu at the mouse that starts with the target: Talk, Threaten, Bribe, Attack or Leave alone for a person,
    /// the jobs of an address, an ambush for a truck. Every row shows the odds, or the reason why it cannot be done.
    /// </summary>
    internal sealed class TargetMenu
    {
        private enum Act { Job, Attack, Leave, Order, Select }

        private const int Rows = 20;                // more than any target ever needs
        private const float Gap = 12;               // panel pixels between the mouse and the menu

        // Jobs against people in the order of their danger. Everything violent hides under Attack.
        private static readonly JobKind[] calm = { JobKind.Talk, JobKind.Threaten, JobKind.Extort, JobKind.Bribe };
        private static readonly JobKind[] violent =
        {
            JobKind.BeatUp, JobKind.Vandalize, JobKind.BreakKnees, JobKind.Raid, JobKind.Kidnap, JobKind.Rescue,
            JobKind.Kill, JobKind.Torch, JobKind.Bomb, JobKind.Torture
        };
        private static readonly JobKind[] errands = { JobKind.BuyGun, JobKind.BuyBomb, JobKind.BuyPetrol, JobKind.RobArmoury };

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Acquaintance people;
        private readonly JobCatalog catalog;
        private readonly Action invalidate;
        private readonly Room room;
        private readonly VisualElement layer, menu, warning, list;
        private readonly Label name, role, state, story, reason;
        private readonly Button[] rows = new Button[Rows];
        private readonly VisualElement[] icons = new VisualElement[Rows];
        private readonly Label[] titles = new Label[Rows], odds = new Label[Rows], notes = new Label[Rows];
        private readonly Act[] acts = new Act[Rows];
        private readonly JobKind[] kinds = new JobKind[Rows];
        private readonly Order[] orders = new Order[Rows];
        private readonly bool[] under = new bool[Rows];         // the row belongs to Attack
        private readonly bool[] listed = new bool[Rows];        // the row makes sense for this target
        private readonly string[] symbols = new string[Rows];
        private int count, hovered = -1, refused = -1;
        private bool expanded, pinned;
        private Target target;
        private Vector2 at, size = new(272, 200);

        /// <summary>Whether the menu is on the screen.</summary>
        internal bool Open { get; private set; }
        /// <summary>What the menu is about.</summary>
        internal Target Target => target;
        /// <summary>Number of rows the player can see right now.</summary>
        internal int Visible
        {
            get
            {
                int shown = 0;
                for (int r = 0; r < count; r++) if (rows[r].style.display == DisplayStyle.Flex) shown++;
                return shown;
            }
        }

        internal TargetMenu(LittleItaly game, VisualElement root, VisualElement layer, Room room, Acquaintance people, JobCatalog catalog, Action invalidate)
        {
            this.game = game;
            this.layer = layer;
            this.room = room;
            this.people = people;
            this.catalog = catalog;
            this.invalidate = invalidate;
            sim = game.Sim;
            menu = root.Q("menu"); warning = root.Q("menuWarning"); list = root.Q("menuRows");
            name = root.Q<Label>("menuName"); role = root.Q<Label>("menuRole"); state = root.Q<Label>("menuState");
            story = root.Q<Label>("menuStory"); reason = root.Q<Label>("menuReason");
            menu.usageHints = UsageHints.DynamicTransform;
            menu.RegisterCallback<GeometryChangedEvent>(change => { if (change.newRect.width > 1) size = change.newRect.size; Place(); });
            for (int r = 0; r < Rows; r++) Row(r);
            Elements.Show(menu, false);
        }

        private void Row(int r)
        {
            var row = rows[r] = new Button(() => Press(r)) { focusable = false };
            row.AddToClassList("menuRow");
            icons[r] = Elements.Part(row, "icon");
            var words = Elements.Part(row, "menuWords");
            titles[r] = Elements.Text(words, "menuTitle");
            notes[r] = Elements.Text(words, "menuNote");
            odds[r] = Elements.Text(row, "menuOdds");
            row.RegisterCallback<PointerEnterEvent>(_ => { hovered = r; Explain(); });
            row.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == r) hovered = -1; Explain(); });
            list.Add(row);
        }

        // ---------------------------------------------------------------- opening and closing
        /// <summary>Open the menu for a target at a screen position. A pinned menu waits for its person to come into sight.</summary>
        internal void Show(Target aim, Vector2 screen, bool keep)
        {
            target = aim;
            pinned = keep;
            expanded = false;
            hovered = refused = -1;
            at = Elements.ToPanel(layer, screen);
            Open = true;
            Build();
            Rewrite();
            Elements.Show(menu, true);
            Place();
        }

        internal void Close()
        {
            if (!Open) return;
            Open = false;
            Elements.Show(menu, false);
        }

        // ---------------------------------------------------------------- rows
        private void Build()
        {
            count = 0;
            switch (target.Aim)
            {
                case Aim.Person when target.Who < sim.PlayerCount: Friend(); break;
                case Aim.Truck: Add(Act.Job, JobKind.Ambush, false); break;
                case Aim.Address: Place(target.Who); break;
                default: Stranger(); break;
            }
            Add(Act.Leave, default, false);
        }

        // A civilian or a rival: a word first, violence behind one more click.
        private void Stranger()
        {
            foreach (var kind in calm) Add(Act.Job, kind, false);
            Add(Act.Attack, default, false);
            foreach (var kind in violent) Add(Act.Job, kind, true);
        }

        private void Friend()
        {
            if (!game.Selected(target.Who)) Add(Act.Select, default, false);
            Add(Act.Job, JobKind.Protect, false);
        }

        // An address: the orders of our own business, then the jobs that make sense there.
        private void Place(int mark)
        {
            int owner = mark < sim.Catalog.Length ? sim.Buildings[mark].Owner : -1;
            if (owner >= 0 && sim.Catalog[mark].Input != Goods.None)            // city services are not for sale
            {
                Add(Act.Order, default, false, owner > 0 ? Order.Takeover : Order.Operate);
                if (owner == 0)
                {
                    Add(Act.Order, default, false, Order.Guard);
                    Add(Act.Order, default, false, Order.Collect);
                }
            }
            foreach (var kind in calm) Add(Act.Job, kind, false);
            foreach (var kind in errands) Add(Act.Job, kind, false);
            Add(Act.Attack, default, false);
            foreach (var kind in violent) Add(Act.Job, kind, true);
        }

        private void Add(Act act, JobKind kind, bool attack, Order order = Order.Move)
        {
            if (act == Act.Job && !game.Defined(kind) || count == Rows) return;
            acts[count] = act;
            kinds[count] = kind;
            orders[count] = order;
            under[count] = attack;
            string icon = act switch
            {
                Act.Job => catalog.Icon(kind), Act.Attack => "attack", Act.Leave => "leave", Act.Select => "view",
                _ => order switch { Order.Takeover => "take", Order.Guard => "guard", Order.Collect => "collect", _ => "operate" }
            };
            if (symbols[count] != null) icons[count].RemoveFromClassList(symbols[count]);
            icons[count].AddToClassList(symbols[count] = icon);
            rows[count].EnableInClassList("sub", attack);
            titles[count].text = act switch
            {
                Act.Job => catalog.Title(kind), Act.Attack => "Attack", Act.Leave => "Leave alone", Act.Select => "Choose " + sim.Crew[target.Who].Nickname,
                _ => order switch { Order.Takeover => "Take over", Order.Guard => "Guard", Order.Collect => "Collect the till", _ => "Run the business" }
            };
            count++;
        }

        // ---------------------------------------------------------------- text
        /// <summary>Odds and reasons change while the clock runs, so they are written again a few times per second.</summary>
        internal void Rewrite()
        {
            if (!Open) return;
            var facts = people.Describe(target);
            name.text = facts.Name;
            role.text = facts.Role;
            state.text = facts.State;
            story.text = facts.Warning ?? "";
            Elements.Show(warning, facts.Warning != null);
            int violence = 0;
            for (int r = 0; r < count; r++) if (Write(r) && under[r]) violence++;
            for (int r = 0; r < count; r++)
            {
                if (acts[r] == Act.Attack) Attack(r, violence);
                else if (under[r]) Elements.Show(rows[r], expanded && Shown(r));
            }
            for (int r = count; r < Rows; r++) Elements.Show(rows[r], false);
            Explain();
        }

        private bool Shown(int r) => listed[r];

        // Writes a row and says whether it belongs on the menu at all. Jobs that make no sense here are left out.
        private bool Write(int r)
        {
            listed[r] = false;
            rows[r].RemoveFromClassList("blocked");
            odds[r].text = "";
            switch (acts[r])
            {
                case Act.Leave: notes[r].text = "Esc or a click elsewhere"; break;
                case Act.Select: notes[r].text = "Give orders to this soldier"; break;
                case Act.Order: notes[r].text = Duty(orders[r]); break;
                case Act.Attack: return true;
                default:
                    var prospect = game.Judge(kinds[r], target);
                    if (prospect.Obstacle == Obstacle.WrongPlace) { Elements.Show(rows[r], false); return false; }
                    bool possible = prospect.Possible;
                    rows[r].EnableInClassList("blocked", !possible);
                    odds[r].text = possible ? prospect.Odds + "%" : "";
                    notes[r].text = possible ? catalog.Price(kinds[r]) : JobCatalog.Short(prospect.Obstacle);
                    break;
            }
            listed[r] = true;
            if (!under[r]) Elements.Show(rows[r], true);
            return true;
        }

        private string Duty(Order order)
        {
            return order == Order.Takeover ? "Fight the owners for it, $" + sim.War.Fee : "Send " + game.GroupName;
        }

        private void Attack(int r, int violence)
        {
            Elements.Show(rows[r], violence > 0);
            listed[r] = violence > 0;
            odds[r].text = expanded ? "-" : "+";
            notes[r].text = violence == 1 ? "1 way" : violence + " ways";
        }

        // The line at the bottom explains the row under the mouse, or the last refusal.
        private void Explain()
        {
            int r = hovered >= 0 ? hovered : refused;
            bool job = r >= 0 && r < count && acts[r] == Act.Job;
            var prospect = job ? game.Judge(kinds[r], target) : default;
            bool blocked = job && !prospect.Possible;
            reason.EnableInClassList("bad", blocked);
            reason.text = !job ? "Pick what to do with " + people.Name(target) + "." :
                blocked ? JobBoard.Reason(prospect.Obstacle) : catalog.Story(kinds[r]) + " " + catalog.Risk(kinds[r]) + ".";
        }

        /// <summary>Open the violent jobs under Attack, as a click on Attack does.</summary>
        internal void Expand()
        {
            expanded = true;
            Rewrite();
        }

        // ---------------------------------------------------------------- choosing
        private void Press(int r)
        {
            switch (acts[r])
            {
                case Act.Leave: Close(); break;
                case Act.Attack:
                    expanded = !expanded;
                    Rewrite();
                    break;
                case Act.Select:
                    game.Select(target.Who, false);
                    Close();
                    break;
                case Act.Order:
                    game.Issue(orders[r]);
                    Close();
                    break;
                default:
                    if (game.Act(kinds[r], target)) { Close(); break; }
                    refused = r;                    // the reason stays readable under the rows
                    Rewrite();
                    break;
            }
            invalidate();
        }

        // ---------------------------------------------------------------- place
        /// <summary>Close the menu when its person is gone: dead, taken away or out of sight.</summary>
        internal void Follow(bool street)
        {
            if (!Open) return;
            if (!street || Gone()) Close();
        }

        private bool Gone()
        {
            switch (target.Aim)
            {
                case Aim.Resident:
                    ref var person = ref sim.Residents[target.Who];
                    if (person.Life is Life.Dead or Life.Held) return true;
                    return !pinned && !game.Known(target);
                case Aim.Person: return sim.Crew[target.Who].Condition is not Condition.Active;
                case Aim.Truck: return sim.Trucks[target.Who].Load < 1;
                default: return false;
            }
        }

        // Beside the mouse and inside the street between the papers. A tall menu slides up until it fits.
        private void Place()
        {
            if (!Open) return;
            room.Measure();                         // the board of the soldiers may have come up since the last frame
            var clear = room.Clear();
            float x = at.x + Gap, y = at.y + Gap;
            if (x + size.x > clear.xMax) x = at.x - Gap - size.x;
            x = Mathf.Clamp(x, clear.xMin, Mathf.Max(clear.xMin, clear.xMax - size.x));
            y = Mathf.Clamp(y, clear.yMin, Mathf.Max(clear.yMin, clear.yMax - size.y));
            menu.style.translate = new Translate(x, y);
        }
    }
}
