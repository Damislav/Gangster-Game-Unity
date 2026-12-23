using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Labels and markers that float over the city: addresses, soldiers, health in a fight and emergency calls.</summary>
    internal sealed class CityPins
    {
        private const float StreetView = 31;        // below this camera distance the shop signs are readable without labels
        private const float HealthWidth = 36;

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement layer;
        private readonly Color[] colors;
        private readonly Button[] places;
        private readonly Label[] holders;
        private readonly VisualElement[] units, health, levels, witnesses;
        private readonly VisualElement patrol, ambulance;
        private int hovered = -1;

        internal CityPins(LittleItaly game, VisualElement layer, Color[] colors)
        {
            this.game = game;
            this.layer = layer;
            this.colors = colors;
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
            for (int i = 0; i < places.Length; i++) places[i] = Address(i);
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
            pin.Add(place);
            pin.Add(holders[id]);
            pin.EnableInClassList("shop", id >= sim.Catalog.Length);
            layer.Add(pin);
            return pin;
        }

        // ---------------------------------------------------------------- every frame
        internal void Refresh()
        {
            bool map = game.distance > StreetView;
            if (game.OnMap && hovered >= 0) game.Pointed = hovered;
            for (int i = 0; i < places.Length; i++)
            {
                var at = Anchor(i);
                var pin = places[i];
                bool shown = Project(at, out var p) && map && Speaks(i) && p.y > 70 && p.y < layer.layout.height - 150;
                Show(pin, shown);
                // On the map the label lies on its own ground instead of hanging above the shop sign.
                if (shown && !float.IsNaN(pin.layout.width)) pin.style.translate = new Translate(p.x - pin.layout.width * .5f, p.y - pin.layout.height * Mathf.Lerp(1, .5f, game.Map));
            }
            for (int i = 0; i < units.Length; i++) Soldier(i, map);
            for (int s = 0; s < witnesses.Length; s++) Witness(s);
            if (sim.Emergency == null || !game.services) return;
            Follow(patrol, game.services.PatrolCar.position, 2.7f, sim.Patrol.State != CallState.Idle);
            Follow(ambulance, game.services.AmbulanceCar.position, 2.9f, sim.Ambulance.State != CallState.Idle);
        }

        private Vector3 Anchor(int i) => game.Map > 0 ? Vector3.Lerp(Sign(i), game.Roof(i), game.Map) : Sign(i);

        // Twenty-four tenements would bury the map under their names. A house speaks up when somebody looks at it or something happens there.
        private bool Speaks(int i)
        {
            if (i < sim.Catalog.Length || sim.Marks[i].Kind != MarkKind.Tenement) return true;
            if (game.Hovered.Is(new Target(Aim.Address, i)) || game.Pointed == i || game.Picked && game.Aim == Aim.Address && game.Mark == i) return true;
            ref var mark = ref sim.Marks[i];
            return mark.Bomber >= 0 || mark.BurningUntil > sim.Clock.Ticks || sim.Shut(i) || mark.State == KeeperState.Held && mark.Holder == 0;
        }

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
            for (int i = 0; game.Aiming && i < places.Length && i < game.Targets.Count; i++) places[i].EnableInClassList("target", game.Targets.Prospect(i).Possible);
            for (int i = sim.Catalog.Length; i < places.Length; i++) Shop(i);
            for (int i = 0; i < sim.Catalog.Length; i++)
            {
                int owner = sim.Buildings[i].Owner, enemy = sim.Challenger[i];
                places[i].EnableInClassList("chosen", game.Picked && game.Mark == i);
                places[i].EnableInClassList("fight", enemy >= 0);
                places[i].EnableInClassList("quiet", enemy < 0);          // the colour of the ground already names the owner
                places[i].style.borderLeftColor = owner < 0 ? new Color(.78f, .75f, .68f) : colors[owner];
                holders[i].text = enemy < 0 ? owner < 0 ? "City" : sim.War.Names[owner] : Fight(i, enemy);
            }
        }

        private void Shop(int i)
        {
            ref var mark = ref sim.Marks[i];
            places[i].EnableInClassList("chosen", game.Picked && game.Mark == i);
            places[i].EnableInClassList("quiet", mark.Kind != MarkKind.Smuggler && mark.Bomber < 0 && mark.BurningUntil <= sim.Clock.Ticks && !sim.Shut(i));
            places[i].style.borderLeftColor = mark.Protector < 0 ? new Color(.78f, .75f, .68f) : colors[mark.Protector];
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
