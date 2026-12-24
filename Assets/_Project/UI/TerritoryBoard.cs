using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// What lies on the map in God mode: crew portraits, rivals, deliveries and the routes of running jobs.
    /// Click a portrait, a job and a target, or drag the portrait onto the target and choose from the menu there.
    /// Rivals and trucks are labels that stand for their target, so the street reads clicks on them like clicks on the street.
    /// </summary>
    internal sealed class TerritoryBoard
    {
        private const float Join = 40, Apart = 56;  // panel units between two people of one family before they fold into one portrait, and before they part again
        private const float Badge = 13;             // half the size of the round marks of trucks and cars
        private const float Fan = 42;               // panel units between the portraits of an opened group
        private const float Crowded = 37;           // pixels two tokens keep between each other
        private const float DragStart = 9;          // pixels before a press becomes a drag
        private const float Dash = 9, Gap = 7;
        private static readonly Color hunter = new(.96f, .30f, .22f), gold = new(.94f, .82f, .55f);

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Color[] colors;
        private readonly VisualElement layer, routes, empire;
        private readonly VisualElement[] tokens, arms, wheels, levels, trucks, cars, shares;
        private readonly Label[] counts, sums, crowds;
        private readonly int[] leaders, sizes;      // on whose portrait each person is folded, and how many people that portrait stands for
        private readonly Vector2[] badges;          // middle of every truck and car mark, trucks first
        private readonly bool[] badged;
        private int opened = -1;                    // the group under the mouse, spread out so everybody can be clicked
        private readonly Vector2[] spots;           // token centres in panel pixels, also used by the routes
        private readonly Vector2[] nudges;          // how far each token is pushed aside by its neighbours
        private readonly bool[] shown;
        private int dragged = -1, pressed = -1;
        private Vector2 pressedAt, pointer;
        private bool visible = true;

        /// <summary>Whether a portrait is being dragged across the map.</summary>
        internal bool Dragging => dragged >= 0;

        internal TerritoryBoard(LittleItaly game, VisualElement root, VisualElement layer, Texture2D[] photos, Color[] colors, System.Action<int> showCar)
        {
            this.game = game;
            this.layer = layer;
            this.colors = colors;
            sim = game.Sim;
            empire = root.Q("empire");
            int families = sim.Families.Length, crew = sim.Crew.Length;
            routes = Part(layer, "routes");
            routes.generateVisualContent += DrawRoutes;
            trucks = new VisualElement[sim.Trucks.Length];
            for (int t = 0; t < trucks.Length; t++) trucks[t] = Truck(t);
            cars = new VisualElement[sim.Cars == null ? 0 : sim.CarBook.Most];
            for (int c = 0; c < cars.Length; c++) cars[c] = Car(c, showCar);
            badges = new Vector2[trucks.Length + cars.Length];
            badged = new bool[badges.Length];
            tokens = new VisualElement[crew];
            wheels = new VisualElement[crew];
            crowds = new Label[crew];
            leaders = new int[crew];
            sizes = new int[crew];
            arms = new VisualElement[crew];
            levels = new VisualElement[crew];
            spots = new Vector2[crew];
            nudges = new Vector2[crew];
            shown = new bool[crew];
            for (int i = crew - 1; i >= 0; i--) tokens[i] = Token(i, i < photos.Length ? photos[i] : null);      // our own people lie on top
            // The crew cards at the edge of the screen can be dragged onto the map as well.
            int card = 0;
            root.Q("crew").Query<Button>(className: "soldier").ForEach(button => Grip(button, card++));
            shares = new VisualElement[families + 1];
            counts = new Label[families + 1];
            sums = new Label[families + 1];
            var bar = root.Q("shares");
            var legend = root.Q("shareNames");
            for (int f = 0; f <= families; f++) Share(f, bar, legend);
            Hide();
        }

        // ---------------------------------------------------------------- building blocks
        private static VisualElement Part(VisualElement parent, params string[] classes)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) part.AddToClassList(name);
            parent.Add(part);
            return part;
        }

        private static Label Text(VisualElement parent, params string[] classes)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) label.AddToClassList(name);
            parent.Add(label);
            return label;
        }

        private VisualElement Token(int id, Texture2D photo)
        {
            var token = Part(layer, "token");
            token.usageHints = UsageHints.DynamicTransform;
            token.pickingMode = PickingMode.Position;
            var tint = colors[sim.Crew[id].Family];
            var face = Part(token, "tokenFace");
            SetBorder(face, tint);
            if (photo) face.style.backgroundImage = photo;
            else
            {
                token.AddToClassList("enemy");
                face.style.backgroundColor = Color.Lerp(tint, Color.black, .62f);
                var initial = Text(face, "tokenInitial", "deco");
                initial.text = sim.Crew[id].Nickname.Substring(0, 1);
            }
            arms[id] = Part(token, "tokenSign");
            Part(arms[id], "icon", "gun");
            wheels[id] = Part(token, "tokenSign", "carSign");
            Part(wheels[id], "icon", "car");
            levels[id] = Part(Part(token, "tokenHealth"), "level");
            levels[id].style.backgroundColor = tint;
            crowds[id] = Text(token, "tokenCount", "deco");
            Text(Part(token, "tokenName")).text = sim.Crew[id].Nickname;
            token.userData = new TargetSlot(new Target(Aim.Person, id));
            if (photo) Grip(token, id);
            return token;
        }

        private static void SetBorder(VisualElement element, Color tint)
        {
            element.style.borderTopColor = element.style.borderBottomColor = element.style.borderLeftColor = element.style.borderRightColor = tint;
        }

        private VisualElement Truck(int id)
        {
            var mark = Part(layer, "cargo");
            mark.usageHints = UsageHints.DynamicTransform;
            mark.pickingMode = PickingMode.Position;
            Part(mark, "icon", "truck");
            mark.userData = new TargetSlot(new Target(Aim.Truck, id));
            return mark;
        }

        // A car of ours that waits somewhere. People inside carry a small car on their own portrait instead.
        private VisualElement Car(int id, System.Action<int> show)
        {
            var mark = Part(layer, "cargo");
            mark.usageHints = UsageHints.DynamicTransform;
            mark.pickingMode = PickingMode.Position;
            SetBorder(mark, colors[0]);
            Part(mark, "icon", "car");
            mark.RegisterCallback<PointerUpEvent>(_ => show(id));
            return mark;
        }

        private void Share(int f, VisualElement bar, VisualElement legend)
        {
            bool nobody = f == sim.Families.Length;
            var tint = nobody ? new Color(.55f, .52f, .46f) : colors[f];
            shares[f] = Part(bar, "share");
            shares[f].style.backgroundColor = tint;
            var row = Part(legend, "shareRow");
            Part(row, "shareSwatch").style.backgroundColor = tint;
            Text(row, "grow").text = nobody ? "Pay nobody" : sim.War.Names[f];
            sums[f] = Text(row, "typed");
            counts[f] = Text(row, "shareCount", "deco");
        }

        // ---------------------------------------------------------------- pressing and dragging a portrait
        private void Grip(VisualElement token, int id)
        {
            token.RegisterCallback<PointerDownEvent>(press =>
            {
                if (press.target is VisualElement hit && hit.ClassListContains("press")) return;        // the car mark is a button of its own
                if (!game.OnMap || press.button != 0) return;           // on the street a card is an ordinary button, and the right button belongs to the street
                pressed = id;
                pressedAt = pointer = press.position;
                token.CapturePointer(press.pointerId);
                press.StopImmediatePropagation();   // or the button would take the press for itself
            }, TrickleDown.TrickleDown);
            token.RegisterCallback<PointerMoveEvent>(move =>
            {
                if (pressed != id) return;
                pointer = move.position;
                if (dragged >= 0 || sim.Crew[id].Condition != Condition.Active || Vector2.Distance(pointer, pressedAt) < DragStart) return;
                dragged = id;
                if (!game.Selected(id)) game.Select(id, false);
            });
            token.RegisterCallback<PointerUpEvent>(release =>
            {
                if (pressed != id) return;
                token.ReleasePointer(release.pointerId);
                if (dragged >= 0) game.DropOn(dragged, Pixels(release.position));
                else game.Portrait(id, Keyboard.current?.shiftKey.isPressed == true);
                pressed = dragged = -1;
                release.StopPropagation();
            });
            token.RegisterCallback<PointerCaptureOutEvent>(_ => pressed = dragged = -1);
        }

        // Screen pixels, counted from the bottom left, of a point on the panel.
        private Vector2 Pixels(Vector2 at)
        {
            float scale = layer.layout.width / Screen.width;
            return new Vector2(at.x / scale, Screen.height - at.y / scale);
        }

        /// <summary>Screen box, counted from the bottom left, of a portrait on the map. False when it is not shown.</summary>
        internal bool TokenBox(int member, out Rect box)
        {
            box = default;
            if (!visible || !shown[member] || !game.OnMap) return false;
            float half = Half(member);
            box = Elements.ToScreen(layer, new Rect(spots[member].x - half, spots[member].y - half, half * 2, half * 2));
            return true;
        }

        private float Half(int member) => member < sim.PlayerCount ? 18 : 14;

        /// <summary>Whether a person is folded under the portrait of somebody else.</summary>
        internal bool Folded(int member) => visible && shown[member] && leaders[member] != member && opened != leaders[member];

        /// <summary>Whether a box on the panel would touch a portrait, a truck or a car.</summary>
        internal bool Taken(Rect box)
        {
            if (!visible) return false;
            for (int b = 0; b < badges.Length; b++) if (badged[b] && new Rect(badges[b].x - Badge, badges[b].y - Badge, Badge * 2, Badge * 2).Overlaps(box)) return true;
            return Crowd(box);
        }

        private bool Crowd(Rect box)
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!shown[i] || Folded(i)) continue;
                float half = Half(i) + 2;
                float top = game.Aiming ? half + 22 : half;         // the odds float above the portrait
                if (new Rect(spots[i].x - half, spots[i].y - top, half * 2, half + top).Overlaps(box)) return true;
            }
            return false;
        }

        private int Under(Vector2 at)
        {
            float scale = layer.layout.width / Screen.width;
            var ray = game.lens.ScreenPointToRay(new Vector3(at.x / scale, Screen.height - at.y / scale));
            return game.BuildingAt(ray);
        }

        // ---------------------------------------------------------------- every frame
        internal void Refresh(float dt)
        {
            float map = Mathf.InverseLerp(.35f, .95f, game.Map);
            if (map <= 0) { Hide(); return; }
            if (!visible) Reveal();
            layer.EnableInClassList("onMap", game.OnMap);
            for (int i = 0; i < tokens.Length; i++) shown[i] = sim.Crew[i].Condition is Condition.Active or Condition.Held && Project(game.models[i].position, out spots[i]);
            Fold();
            for (int i = 0; i < tokens.Length; i++) if (shown[i] && leaders[i] == i) Locate(i, dt);
            Spread();
            for (int i = 0; i < tokens.Length; i++) Draw(i, map);
            for (int t = 0; t < trucks.Length; t++)
            {
                var at = Vector2.zero;
                bool loaded = badged[t] = sim.Trucks[t].Load > 0 && Project(game.TruckAt(t), out at);
                Show(trucks[t], loaded);
                if (!loaded) continue;
                badges[t] = at;
                trucks[t].style.translate = new Translate(at.x - Badge, at.y - Badge);
                trucks[t].style.opacity = map;
            }
            for (int c = 0; c < cars.Length; c++) Waiting(c, map);
            if (dragged >= 0) game.Pointed = Under(pointer);
            routes.style.opacity = map;
            routes.MarkDirtyRepaint();
        }

        private void Hide()
        {
            if (!visible) return;
            visible = false;
            layer.RemoveFromClassList("onMap");
            empire.style.display = DisplayStyle.None;
            routes.visible = false;
            for (int i = 0; i < tokens.Length; i++) Veil(i);
            foreach (var truck in trucks) truck.visible = false;
            foreach (var car in cars) car.visible = false;
            opened = -1;
        }

        private void Reveal()
        {
            visible = true;
            empire.style.display = DisplayStyle.Flex;
            routes.visible = true;
            // A dead soldier is replaced by somebody with another name.
            for (int i = 0; i < tokens.Length; i++)
            {
                string nickname = sim.Crew[i].Nickname;
                tokens[i].Q(className: "tokenName").Q<Label>().text = nickname;
                var initial = tokens[i].Q<Label>(className: "tokenInitial");
                if (initial != null) initial.text = nickname.Substring(0, 1);
            }
        }

        // People of one family who stand together share one portrait with a number.
        private void Fold()
        {
            for (int i = 0; i < tokens.Length; i++)
            {
                int before = leaders[i];
                leaders[i] = i;
                sizes[i] = 1;
                if (!shown[i] || dragged == i) continue;
                for (int j = 0; j < i; j++)
                {
                    if (!shown[j] || leaders[j] != j || dragged == j || sim.Crew[j].Family != sim.Crew[i].Family) continue;
                    if (Vector2.Distance(spots[i], spots[j]) > (before == j ? Apart : Join)) continue;
                    leaders[i] = j;
                    sizes[j]++;
                    break;
                }
            }
        }

        // The portraits on top keep a distance to those of other groups.
        private void Locate(int i, float dt)
        {
            var push = Vector2.zero;
            for (int j = 0; j < i; j++)
            {
                if (!shown[j] || leaders[j] != j) continue;
                var away = spots[i] + push - spots[j];
                float pixels = away.magnitude;
                if (pixels >= Crowded) continue;
                var direction = pixels > 1 ? away / pixels : new Vector2(Mathf.Cos(i * 2.4f), Mathf.Sin(i * 2.4f));
                push += direction * (Crowded - pixels);
            }
            nudges[i] = Vector2.Lerp(nudges[i], push, 1 - Mathf.Exp(-dt * 9));
            spots[i] += nudges[i];
        }

        // Lays the members of the group under the mouse beside each other and everybody else under the portrait on top.
        private void Spread()
        {
            var mouse = Elements.ToPanel(layer, game.PointerAt);
            int group = -1;
            for (int i = 0; i < tokens.Length && group < 0 && dragged < 0; i++)
            {
                if (!shown[i] || leaders[i] != i || sizes[i] < 2) continue;
                float half = Half(i) + 4, wide = opened == i ? (sizes[i] - 1) * Fan : 0;
                if (new Rect(spots[i].x - half, spots[i].y - half, half * 2 + wide, half * 2).Contains(mouse)) group = i;
            }
            opened = group;
            int place = 0;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!shown[i] || leaders[i] == i) continue;
                spots[i] = spots[leaders[i]] + (leaders[i] == opened ? new Vector2(++place * Fan, 0) : Vector2.zero);
            }
        }

        private void Draw(int i, float map)
        {
            var token = tokens[i];
            if (!shown[i] || Folded(i)) { Veil(i); return; }
            Show(token, true);
            ref var person = ref sim.Crew[i];
            bool ours = i < sim.PlayerCount, open = opened == leaders[i];
            float half = Half(i);
            token.style.translate = new Translate(spots[i].x - half, spots[i].y - half);
            token.style.opacity = map;
            float scale = Mathf.Lerp(.5f, 1, map);
            token.style.scale = new Scale(new Vector2(scale, scale));
            token.EnableInClassList("chosen", ours ? open ? game.Selected(i) : Any(i) : game.Aim == Aim.Person && game.Who == i);
            token.EnableInClassList("fighting", sim.Fighting(i));
            token.EnableInClassList("prisoner", person.Condition == Condition.Held);
            Show(arms[i], sim.Jobs != null && sim.Armed(i));
            Show(wheels[i], sim.RideOf(i) >= 0);
            Show(crowds[i], sizes[i] > 1 && !open);
            levels[i].style.width = Length.Percent(person.Health);
        }

        // Whether anybody in a folded group is selected.
        private bool Any(int leader)
        {
            for (int i = leader; i < sim.PlayerCount; i++) if (leaders[i] == leader && game.Selected(i)) return true;
            return false;
        }

        private void Waiting(int c, float map)
        {
            ref var car = ref sim.Cars[c];
            var at = Vector2.zero;
            bool seen = car.Family == 0 && car.State != CarState.Wreck && sim.Riders(c) == 0 && Project(game.CarAt(c), out at);
            // A car at the kerb where its people stand would lie under their portrait, so its mark moves aside.
            for (int step = 0; seen && step < 3 && Crowd(new Rect(at.x - Badge, at.y - Badge, Badge * 2, Badge * 2)); step++) at.x += Badge * 1.5f;
            badged[trucks.Length + c] = seen;
            badges[trucks.Length + c] = at;
            Show(cars[c], seen);
            if (!seen) return;
            cars[c].style.translate = new Translate(at.x - Badge, at.y - Badge);
            cars[c].style.opacity = map;
        }

        // The signs switch their own visibility, so they do not follow the token.
        private void Veil(int i)
        {
            Show(tokens[i], false);
            Show(arms[i], false);
            Show(wheels[i], false);
            Show(crowds[i], false);
        }

        private bool Project(Vector3 world, out Vector2 point)
        {
            var pixel = game.lens.WorldToScreenPoint(world);
            point = RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(pixel.x, Screen.height - pixel.y));
            return pixel.z > 0;
        }

        private static void Show(VisualElement mark, bool seen)
        {
            if (mark.visible != seen) mark.visible = seen;
        }

        // ---------------------------------------------------------------- routes
        private void DrawRoutes(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            pen.lineCap = LineCap.Round;
            if (dragged >= 0) Route(pen, shown[dragged] ? spots[dragged] : pressedAt, pointer, gold, 3.4f);
            if (sim.Jobs == null) return;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!shown[i] || sim.Crew[i].Condition != Condition.Active) continue;
                bool ours = i < sim.PlayerCount;
                // The player sees his own orders, and everybody who comes for his people.
                bool threat = !ours && sim.Tasks[i].Active && sim.Tasks[i].Aim == Aim.Person && sim.Tasks[i].Who < sim.PlayerCount;
                if (!ours && !threat || !Destination(i, out var end)) continue;
                Route(pen, spots[i], end, threat ? hunter : game.Selected(i) ? gold : colors[0], threat ? 3 : 2.2f);
            }
        }

        private bool Destination(int i, out Vector2 end)
        {
            ref var task = ref sim.Tasks[i];
            end = default;
            if (task.Active && task.Aim == Aim.Person)
            {
                end = spots[task.Who];
                return shown[task.Who];
            }
            if (task.Active && task.Aim == Aim.Truck) return Project(game.TruckAt(task.Who), out end);
            if (task.Active) return Project(game.Roof(task.Mark), out end);
            if (!sim.Crew[i].Travelling) return false;
            var goal = sim.Crew[i].Goal;
            return Project(new Vector3(goal.X, 0, goal.Z), out end);
        }

        // A dashed line that flows towards the target.
        private static void Route(Painter2D pen, Vector2 from, Vector2 to, Color tint, float width)
        {
            var axis = to - from;
            float length = axis.magnitude;
            if (length < 30) return;
            axis /= length;
            pen.strokeColor = tint;
            pen.lineWidth = width;
            pen.BeginPath();
            for (float at = 20 + Mathf.Repeat(Time.unscaledTime * 26, Dash + Gap); at < length - 12; at += Dash + Gap)
            {
                pen.MoveTo(from + axis * at);
                pen.LineTo(from + axis * Mathf.Min(at + Dash, length - 12));
            }
            pen.Stroke();
            pen.BeginPath();
            pen.Arc(to, 7, 0, 360);
            pen.Stroke();
        }

        // ---------------------------------------------------------------- a few times per second
        /// <summary>Refresh the balance of power above the map.</summary>
        internal void Recolour()
        {
            if (!visible) return;
            for (int i = 0; i < crowds.Length; i++) if (sizes[i] > 1) crowds[i].text = sizes[i].ToString();
            int total = 0, free = 0, count = sim.Marks?.Length ?? sim.Catalog.Length;
            for (int m = 0; m < count; m++) if (Earns(m)) total++;
            free = total;
            for (int f = 0; f < sim.Families.Length; f++)
            {
                int held = 0;
                for (int m = 0; m < count; m++) if (Earns(m) && TerritoryMap.Holder(sim, m) == f) held++;
                free -= held;
                Fill(f, held);
            }
            Fill(sim.Families.Length, free);
        }

        // Family houses, the church and the precinct are not for sale, so they do not count.
        private bool Earns(int mark) => mark >= sim.Catalog.Length || sim.Catalog[mark].Input != Goods.None;

        private void Fill(int f, int held)
        {
            shares[f].style.flexGrow = held;
            counts[f].text = held.ToString();
            if (f < sim.Families.Length) sums[f].text = "$" + sim.Families[f].Washed;
        }
    }
}
