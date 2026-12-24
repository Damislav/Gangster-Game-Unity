using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Labels and markers that float over the city: addresses, soldiers, health in a fight and emergency calls.
    /// The plates of the addresses make room for each other, for the portraits on the map and for the papers on the desk.
    /// The most important one gets its place first, and a plate without any free place stays away.
    /// </summary>
    internal sealed class CityPins
    {
        private const float StreetView = 31;        // below this camera distance the shop signs are readable without labels
        private const float HealthWidth = 36;
        private const float Air = 3;                // panel units between two plates
        private const float Glide = 12;             // how fast a plate moves to a new place, per second
        // Places beside the address in the order they are tried, in widths and heights of the plate.
        private static readonly Vector2[] tries =
        {
            new(0, 0), new(0, -1.15f), new(0, 1.15f), new(.35f, 0), new(-.35f, 0), new(.35f, -1.15f), new(-.35f, -1.15f), new(.35f, 1.15f), new(-.35f, 1.15f), new(0, -2.3f), new(0, 2.3f), new(.6f, 0), new(-.6f, 0)
        };

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement layer;
        private readonly Color[] colors;
        private readonly Button[] places;
        private readonly Label[] holders;
        private readonly VisualElement[] units, health, levels, witnesses;
        private readonly VisualElement patrol, ambulance;
        private readonly Room room;
        private readonly int[] order, chosen, rank;         // addresses from important to unimportant, the last place of each plate, and how important it is
        private readonly Vector2[] offsets;
        private readonly bool[] placed;
        private readonly Rect[] boxes;              // plates that already have a place in this frame
        private readonly Label[] odds;              // chance of the armed job, written on the plate itself so nothing has to float over it
        private int taken, hovered = -1;

        internal CityPins(LittleItaly game, VisualElement layer, Color[] colors, Room room)
        {
            this.game = game;
            this.layer = layer;
            this.colors = colors;
            this.room = room;
            sim = game.Sim;
            int crew = sim.Crew.Length;
            units = new VisualElement[crew];
            health = new VisualElement[crew];
            levels = new VisualElement[crew];
            for (int i = 0; i < crew; i++)
            {
                var tint = colors[sim.Crew[i].Family];
                units[i] = Mark(layer, "unit");
                units[i].style.backgroundColor = tint;
                health[i] = Mark(layer, "combatHp");
                levels[i] = Mark(health[i], "level");
                levels[i].style.backgroundColor = tint;
            }
            witnesses = new VisualElement[sim.Witnesses?.Length ?? 0];
            for (int i = 0; i < witnesses.Length; i++) witnesses[i] = Mark(layer, "call", "icon", "phone", "witness");
            patrol = Mark(layer, "call", "icon", "police");
            ambulance = Mark(layer, "call", "icon", "ambulance");
            places = new Button[sim.Catalog.Length + (game.shops?.Length ?? 0)];
            holders = new Label[places.Length];
            odds = new Label[places.Length];
            order = new int[places.Length];
            chosen = new int[places.Length];
            rank = new int[places.Length];
            offsets = new Vector2[places.Length];
            placed = new bool[places.Length];
            boxes = new Rect[places.Length];
            for (int i = 0; i < places.Length; i++) places[order[i] = i] = Address(i);
        }

        private static VisualElement Mark(VisualElement parent, params string[] classes)
        {
            var mark = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            foreach (string name in classes) mark.AddToClassList(name);
            parent.Add(mark);
            return mark;
        }

        private Button Address(int id)
        {
            // The street reads clicks on a pin like clicks on the house itself, so the pin only says which address it stands for.
            var pin = new Button { focusable = false, usageHints = UsageHints.DynamicTransform, userData = new TargetSlot(new Target(Aim.Address, id)) };
            var place = new Label(sim.PlaceName(id)) { pickingMode = PickingMode.Ignore };
            place.AddToClassList("place");
            holders[id] = new Label { pickingMode = PickingMode.Ignore };
            holders[id].AddToClassList("holder");
            pin.RegisterCallback<PointerEnterEvent>(_ => hovered = id);
            pin.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == id) hovered = -1; });
            odds[id] = new Label { pickingMode = PickingMode.Ignore };
            odds[id].AddToClassList("plateOdds");
            pin.Add(odds[id]);
            pin.Add(place);
            pin.Add(holders[id]);
            pin.AddToClassList("plate");
            pin.EnableInClassList("house", id >= sim.Catalog.Length && sim.Marks[id].Kind == MarkKind.Tenement);
            layer.Add(pin);
            return pin;
        }

        // ---------------------------------------------------------------- every frame
        internal void Refresh(TerritoryBoard portraits, float dt)
        {
            bool map = game.distance > StreetView;
            if (game.OnMap && hovered >= 0) game.Pointed = hovered;
            Sort();
            taken = 0;
            foreach (int i in order) Plate(i, map, portraits, dt);
            for (int i = 0; i < units.Length; i++) Soldier(i, map);
            for (int s = 0; s < witnesses.Length; s++) Witness(s);
            if (sim.Emergency == null || !game.services) return;
            Follow(patrol, game.services.PatrolCar.position, 2.7f, sim.Patrol.State != CallState.Idle);
            Follow(ambulance, game.services.AmbulanceCar.position, 2.9f, sim.Ambulance.State != CallState.Idle);
        }

        /// <summary>Whether the plate of an address is on the screen and shows the odds of the armed job.</summary>
        internal bool Quoted(int mark) => placed[mark] && game.Aiming;

        /// <summary>How many plates show the odds of the armed job. For review tools.</summary>
        internal int Quotes
        {
            get
            {
                int count = 0;
                for (int i = 0; game.Aiming && i < places.Length && i < game.Targets.Count; i++) if (placed[i] && game.Targets.Prospect(i).Possible) count++;
                return count;
            }
        }

        private Vector3 Anchor(int i) => game.Map > 0 ? Vector3.Lerp(Sign(i), game.Roof(i), game.Map) : Sign(i);

        private void Plate(int i, bool map, TerritoryBoard portraits, float dt)
        {
            var pin = places[i];
            Vector2 at = default, goal = default;
            bool shown = map && rank[i] > 0 && Project(Anchor(i), out at) && pin.layout.width > 1 && Settle(i, at, portraits, out goal);
            Show(pin, shown);
            if (!shown) { placed[i] = false; return; }
            // A plate that was away appears at its place. One that is already there glides when another one needs the room.
            offsets[i] = placed[i] ? Vector2.Lerp(offsets[i], goal, 1 - Mathf.Exp(-dt * Glide)) : goal;
            placed[i] = true;
            pin.style.translate = new Translate(at.x + offsets[i].x - pin.layout.width * .5f, at.y + offsets[i].y - pin.layout.height * .5f);
        }

        // Finds the first free place round the address. The last place is kept while it is free, so plates do not dance.
        private bool Settle(int i, Vector2 at, TerritoryBoard portraits, out Vector2 offset)
        {
            var size = places[i].layout.size;
            float lift = -size.y * .5f * (1 - game.Map);            // in the street the plate hangs above the shop sign
            offset = default;
            for (int k = -2; k < tries.Length; k++)
            {
                int way = k == -2 ? 0 : k == -1 ? chosen[i] : k;
                offset = new Vector2(tries[way].x * size.x, tries[way].y * size.y + lift);
                // Going back to the middle needs a little extra room, or the plate would flicker between two places.
                float extra = k == -2 && chosen[i] != 0 ? 6 : 0;
                var box = new Rect(at.x + offset.x - size.x * .5f - extra, at.y + offset.y - size.y * .5f - extra, size.x + extra * 2, size.y + extra * 2);
                if (!Free(box, portraits)) continue;
                chosen[i] = way;
                boxes[taken++] = new Rect(box.x + extra - Air, box.y + extra - Air, size.x + Air * 2, size.y + Air * 2);
                return true;
            }
            return false;
        }

        private bool Free(Rect box, TerritoryBoard portraits)
        {
            if (box.xMin < 4 || box.xMax > layer.layout.width - 4 || box.yMax > layer.layout.height - 4 || room.Taken(box)) return false;
            for (int b = 0; b < taken; b++) if (boxes[b].Overlaps(box)) return false;
            return portraits == null || !portraits.Taken(box);
        }

        // Insertion sort by importance. The order hardly changes from one frame to the next, so this is a single pass.
        private void Sort()
        {
            for (int a = 1; a < order.Length; a++)
            {
                int i = order[a], b = a - 1;
                for (; b >= 0 && rank[order[b]] < rank[i]; b--) order[b + 1] = order[b];
                order[b + 1] = i;
            }
        }

        // How important a plate is: chosen or under the mouse, then trouble, the businesses of the families, the shops, and houses with
        // a business downstairs. Houses with flats only would bury the map, so they speak up when somebody looks at them.
        private int Rank(int i)
        {
            if (Looked(i) || game.Picked && game.Aim == Aim.Address && game.Mark == i) return 5;
            // While a job looks for its target the plates carry the odds, and addresses where it cannot work make room.
            if (game.Aiming && game.OnMap) return i < game.Targets.Count && game.Targets.Prospect(i).Possible ? 3 : 0;
            if (i < sim.Catalog.Length) return sim.Challenger[i] >= 0 ? 4 : 3;
            ref var mark = ref sim.Marks[i];
            if (mark.Bomber >= 0 || mark.BurningUntil > sim.Clock.Ticks || sim.Shut(i) || mark.State == KeeperState.Held && mark.Holder == 0) return 4;
            return mark.Kind != MarkKind.Tenement ? 2 : sim.TradeOf(i) >= 0 ? 1 : 0;
        }

        private bool Looked(int i) => game.Hovered.Is(new Target(Aim.Address, i)) || game.Pointed == i;

        private Vector3 Sign(int i)
        {
            if (i >= game.fronts.Length) return game.shops[i - game.fronts.Length].sign.position;
            var front = game.fronts[i];
            return front.roof.activeSelf ? front.sign.position : front.door.position;
        }

        private void Soldier(int i, bool map)
        {
            var actor = sim.Crew[i];
            bool seen = Project(game.models[i].position + Vector3.up * 2.15f, out var p) && actor.Condition == Condition.Active;
            bool fighting = actor.Destination >= 0 && sim.Challenger[actor.Destination] >= 0 || sim.Foe(i) >= 0;
            Show(units[i], seen && map && game.Map < .35f);
            Show(health[i], seen && !map && fighting);
            if (units[i].visible) units[i].style.translate = new Translate(p.x - 5, p.y - 5);
            if (!health[i].visible) return;
            health[i].style.translate = new Translate(p.x - HealthWidth * .5f, p.y - 8);
            levels[i].style.width = HealthWidth * actor.Health / 100;
        }

        private void Witness(int site)
        {
            bool running = sim.Witnesses[site].State is WitnessState.Running or WitnessState.Calling;
            var at = new Vector3(sim.Witnesses[site].Location.X, 0, sim.Witnesses[site].Location.Z);
            if (running && game.crowd && game.crowd.TryWitness(site, out var body)) at = body;
            Follow(witnesses[site], at, 2.35f, running);
        }

        private void Follow(VisualElement mark, Vector3 at, float height, bool active)
        {
            bool shown = Project(at + Vector3.up * height, out var p) && active;
            Show(mark, shown);
            if (shown) mark.style.translate = new Translate(p.x - 15, p.y - 30);
        }

        private bool Project(Vector3 world, out Vector2 point)
        {
            var pixel = game.lens.WorldToScreenPoint(world);
            point = RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(pixel.x, Screen.height - pixel.y));
            return pixel.z > 0;
        }

        private static void Show(VisualElement mark, bool shown)
        {
            if (mark.visible != shown) mark.visible = shown;
        }

        // ---------------------------------------------------------------- a few times per second
        /// <summary>Refresh owners and fights on the address labels.</summary>
        internal void Recolour()
        {
            // While a job is armed the addresses where it works stay bright. Addresses come first in the list of targets.
            for (int i = 0; i < places.Length; i++)
            {
                bool possible = game.Aiming && i < game.Targets.Count && game.Targets.Prospect(i).Possible;
                places[i].EnableInClassList("target", possible);
                if (possible) odds[i].text = TargetMarks.Percent(game.Targets.Prospect(i).Odds);
            }
            for (int i = 0; i < places.Length; i++) rank[i] = Rank(i);
            for (int i = sim.Catalog.Length; i < places.Length; i++) Shop(i);
            for (int i = 0; i < sim.Catalog.Length; i++)
            {
                int owner = sim.Buildings[i].Owner, enemy = sim.Challenger[i];
                places[i].EnableInClassList("chosen", game.Picked && game.Mark == i);
                places[i].EnableInClassList("fight", enemy >= 0);
                places[i].EnableInClassList("quiet", enemy < 0);          // the edge of the plate and the paint on the house name the owner
                places[i].style.borderLeftColor = owner < 0 ? new Color(.55f, .47f, .36f) : colors[owner];
                holders[i].text = enemy < 0 ? owner < 0 ? "City" : sim.War.Names[owner] : Fight(i, enemy);
            }
        }

        private void Shop(int i)
        {
            ref var mark = ref sim.Marks[i];
            places[i].EnableInClassList("chosen", game.Picked && game.Mark == i);
            places[i].EnableInClassList("quiet", mark.Kind != MarkKind.Smuggler && mark.Bomber < 0 && mark.BurningUntil <= sim.Clock.Ticks && !sim.Shut(i));
            places[i].style.borderLeftColor = mark.Protector < 0 ? new Color(.55f, .47f, .36f) : colors[mark.Protector];
            holders[i].text = mark.Bomber >= 0 ? "A clock is ticking" : mark.BurningUntil > sim.Clock.Ticks ? "On fire" : sim.Shut(i) ? "Closed" :
                mark.Kind == MarkKind.Smuggler ? "Under the counter: " + mark.Stock + (mark.Stock == 1 ? " gun" : " guns") :
                mark.Protector < 0 ? "Pays nobody" : "Pays " + sim.War.Names[mark.Protector];
        }

        private string Fight(int site, int enemy)
        {
            string name = sim.War.Names[enemy];
            if (sim.Strength(site, true) == 0) return name + " on the way";
            if (sim.Strength(site, false) > 0) return name + " attacking";
            int left = (sim.War.Duration - sim.Progress[site] + sim.Rules.Frequency - 1) / sim.Rules.Frequency;
            return name + " moving in, " + left + "s";
        }
    }
}
