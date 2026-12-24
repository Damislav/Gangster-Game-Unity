using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// While a job is armed, every place, person or truck where it can be done carries its odds. Impossible targets carry nothing.
    /// When no possible target is in sight, an arrow at the edge of the street points to the best one and flies there on a click.
    /// Witnesses against the family always carry an eye, also in God mode where the crowd is hidden.
    /// </summary>
    internal sealed class TargetMarks
    {
        private const int Chips = 64, Eyes = 16;
        private const float Wide = 40, High = 20;   // panel units of one chip
        private const float Edge = 26;              // panel pixels between the arrow and the edge of the free street

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Acquaintance people;
        private readonly Room room;
        private readonly TerritoryBoard territory;
        private readonly CityPins pins;
        private readonly VisualElement layer, arrow, pointer;
        private readonly Label arrowText;
        private readonly VisualElement[] chips = new VisualElement[Chips], eyes = new VisualElement[Eyes];
        private readonly Label[] odds = new Label[Chips];
        private readonly TargetSlot[] chipSlots = new TargetSlot[Chips], eyeSlots = new TargetSlot[Eyes];
        private readonly Rect[] boxes = new Rect[Chips];
        private static readonly string[] written = new string[101];   // "0%" to "100%", made once
        private Target best, named;
        private int bestOdds, namedOdds = -1;

        /// <summary>For review tools: how many targets carry their odds right now.</summary>
        internal int Marked { get; private set; }
        /// <summary>For review tools: whether the arrow at the edge is shown.</summary>
        internal bool Pointing => arrow.style.display == DisplayStyle.Flex;

        internal TargetMarks(LittleItaly game, VisualElement layer, Room room, TerritoryBoard territory, CityPins pins, Acquaintance people)
        {
            this.game = game;
            this.layer = layer;
            this.room = room;
            this.territory = territory;
            this.pins = pins;
            this.people = people;
            sim = game.Sim;
            for (int i = 0; i < written.Length; i++) written[i] = i + "%";
            for (int c = 0; c < Chips; c++) Chip(c);
            for (int e = 0; e < Eyes; e++)
            {
                eyes[e] = Elements.Anchor(layer);
                eyes[e].userData = eyeSlots[e] = new TargetSlot(default);
                eyes[e].pickingMode = PickingMode.Ignore;
                var eye = Elements.Part(eyes[e], "eyeMark");
                eye.pickingMode = PickingMode.Position;
                Elements.Part(eye, "icon", "witness");
            }
            arrow = Elements.Anchor(layer);
            var button = new Button(() => game.Glide(best)) { focusable = false };
            button.AddToClassList("edgeArrow");
            pointer = Elements.Part(button, "edgePoint");
            arrowText = Elements.Text(button, "edgeText");
            arrow.Add(button);
        }

        /// <summary>Odds as text, from "0%" to "100%". Made once, so nothing is built while the marks move.</summary>
        internal static string Percent(int odds) => written[Mathf.Clamp(odds, 0, 100)];

        private void Chip(int c)
        {
            chips[c] = Elements.Anchor(layer);
            var chip = Elements.Part(chips[c], "oddsChip");
            chip.pickingMode = PickingMode.Position;            // a click on the odds sends the job there
            chip.userData = chipSlots[c] = new TargetSlot(default);
            odds[c] = Elements.Text(chip, "oddsText");
        }

        // ---------------------------------------------------------------- every frame
        internal void Refresh(bool street)
        {
            int used = street && game.Aiming ? Mark() : 0;
            for (int c = used; c < Chips; c++) Elements.Show(chips[c], false);
            Marked = used + pins.Quotes;
            Arrow(street && game.Aiming && Marked == 0 && best.Any);
            Witnesses(street);
        }

        private int Mark()
        {
            var list = game.Targets;
            var clear = room.Whole;
            int used = 0;
            best = default;
            bestOdds = -1;
            for (int i = 0; i < list.Count; i++)
            {
                var prospect = list.Prospect(i);
                if (!prospect.Possible) continue;
                var target = list[i];
                if (prospect.Odds > bestOdds) { best = target; bestOdds = prospect.Odds; }
                if (used == Chips || Folded(target) || Written(target) || !Above(target, out var at) || !clear.Contains(at) || !Clear(ref at, used)) continue;
                chipSlots[used].Target = target;
                odds[used].text = Percent(prospect.Odds);
                Elements.Place(chips[used++], true, at);
            }
            return used;
        }

        // The plate of an address carries the odds itself. On the map an address without a plate has no room for odds either.
        private bool Written(Target target) => target.Is(Aim.Address) && (game.OnMap || pins.Quoted(target.Who));

        // Chips of people who stand together climb over each other instead of covering each other.
        private bool Clear(ref Vector2 at, int used)
        {
            for (int step = 0; step < 4; step++, at.y -= High + 1)
            {
                var box = new Rect(at.x - Wide * .5f, at.y - High, Wide, High);
                bool free = !room.Taken(box);
                for (int c = 0; free && c < used; c++) free = !boxes[c].Overlaps(box);
                if (!free) continue;
                boxes[used] = box;
                return true;
            }
            return false;
        }

        // Somebody in a folded group on the map. The portrait on top speaks for all of them until the mouse opens the group.
        private bool Folded(Target target) => game.OnMap && target.Is(Aim.Person) && territory != null && territory.Folded(target.Who);

        // Panel point just above a target. People use their outline, so the chip never sits on a neighbour.
        private bool Above(Target target, out Vector2 at)
        {
            if ((target.Is(Aim.Person) || target.Is(Aim.Resident)) && game.Outline(target, out var body))
            {
                var box = Elements.ToPanel(layer, body);
                at = new Vector2(box.center.x, box.yMin - 4);
                return true;
            }
            if (!Elements.Project(game.lens, layer, game.Anchor(target), out at)) return false;
            return true;
        }

        // ---------------------------------------------------------------- the arrow to a target out of sight
        private void Arrow(bool shown)
        {
            if (!shown) { Elements.Show(arrow, false); return; }
            var clear = room.Clear();
            var middle = clear.center;
            var pixel = game.lens.WorldToScreenPoint(game.Anchor(best));
            var at = Elements.ToPanel(layer, pixel);
            var way = at - middle;
            if (pixel.z < 0) way = -way;            // behind the camera the picture is mirrored
            if (way.sqrMagnitude < 1) way = Vector2.down;
            // Walk from the middle along the direction until the edge of the free street.
            float reach = Mathf.Min(Mathf.Abs((clear.width * .5f - Edge) / (Mathf.Abs(way.x) + 1e-4f)), Mathf.Abs((clear.height * .5f - Edge) / (Mathf.Abs(way.y) + 1e-4f)));
            Elements.Place(arrow, true, middle + way * reach);
            pointer.style.rotate = new Rotate(Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg + 90);     // the picture points up
            if (best.Is(named) && bestOdds == namedOdds) return;
            (named, namedOdds) = (best, bestOdds);                  // the text changes rarely, so it is not built every frame
            arrowText.text = people.Name(best) + ", " + Percent(bestOdds);
        }

        // ---------------------------------------------------------------- witnesses
        // An eye over every witness against us. On the street only those in sight, in God mode also those indoors.
        private void Witnesses(bool street)
        {
            int used = 0;
            if (street && sim.Residents != null)
            {
                for (int r = 0; r < sim.Residents.Length && used < Eyes; r++)
                {
                    var target = new Target(Aim.Resident, r);
                    if (!game.Witnessing(r) || !game.OnMap && !game.Known(target)) continue;
                    if (!Above(target, out var at) || !room.Whole.Contains(at) || room.Taken(at)) continue;
                    eyeSlots[used].Target = target;
                    Elements.Place(eyes[used++], true, at);
                }
            }
            for (int e = used; e < Eyes; e++) Elements.Show(eyes[e], false);
        }
    }
}
