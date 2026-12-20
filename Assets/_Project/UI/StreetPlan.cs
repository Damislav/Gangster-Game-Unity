using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Minimap of Little Italy. Buildings are drawn once as vector shapes. Only small markers move afterwards.
    /// A click sends the camera to that corner.
    /// </summary>
    internal sealed class StreetPlan
    {
        private static readonly Color street = new(.105f, .11f, .118f), house = new(.36f, .315f, .255f), edge = new(.58f, .49f, .35f), rail = new(.38f, .33f, .24f, .85f);

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly CityPlan plan;
        private readonly VisualElement sheet, view;
        private readonly VisualElement[] lots, people, witnesses;
        private readonly VisualElement patrol, ambulance;
        private readonly Color[] colors;

        internal StreetPlan(LittleItaly game, VisualElement sheet, Color[] colors)
        {
            this.game = game;
            this.sheet = sheet;
            this.colors = colors;
            sim = game.Sim;
            plan = game.plan;
            sheet.generateVisualContent += Draw;
            sheet.RegisterCallback<PointerDownEvent>(Go);
            view = Mark("call", "icon", "view");
            lots = new VisualElement[sim.Marks?.Length ?? sim.Catalog.Length];
            for (int i = 0; i < lots.Length; i++) lots[i] = Mark("lot");
            people = new VisualElement[sim.Crew.Length];
            for (int i = 0; i < people.Length; i++)
            {
                people[i] = Mark("blip");
                people[i].style.backgroundColor = colors[sim.Crew[i].Family];
            }
            witnesses = new VisualElement[sim.Witnesses?.Length ?? 0];
            for (int i = 0; i < witnesses.Length; i++) witnesses[i] = Mark("call", "icon", "phone", "witness");
            patrol = Mark("call", "icon", "police");
            ambulance = Mark("call", "icon", "ambulance");
        }

        private VisualElement Mark(params string[] classes)
        {
            var mark = new VisualElement { pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            foreach (string name in classes) mark.AddToClassList(name);
            sheet.Add(mark);
            return mark;
        }

        // ---------------------------------------------------------------- markers
        /// <summary>Move every marker. Called each frame and allocates nothing.</summary>
        internal void Refresh()
        {
            if (float.IsNaN(sheet.layout.width)) return;
            Put(view, game.focus.x, game.focus.z, 9, true);
            view.style.rotate = new Rotate(game.yaw);
            for (int i = 0; i < people.Length; i++)
            {
                var actor = sim.Crew[i];
                var at = game.models[i].position;
                Put(people[i], at.x, at.z, 3.5f, actor.Condition == Condition.Active);
            }
            for (int s = 0; s < witnesses.Length; s++)
            {
                var witness = sim.Witnesses[s];
                Put(witnesses[s], witness.Location.X, witness.Location.Z, 9, witness.State is WitnessState.Running or WitnessState.Calling);
            }
            bool emergency = sim.Emergency != null;
            Put(patrol, sim.Patrol.Location.X, sim.Patrol.Location.Z, 9, emergency && sim.Patrol.State != CallState.Idle);
            Put(ambulance, sim.Ambulance.Location.X, sim.Ambulance.Location.Z, 9, emergency && sim.Ambulance.State != CallState.Idle);
        }

        /// <summary>Recolour the addresses. Called a few times per second.</summary>
        internal void Recolour()
        {
            for (int i = 0; i < lots.Length; i++)
            {
                bool shop = i >= sim.Catalog.Length;
                int owner = shop ? sim.Marks[i].Protector : sim.Buildings[i].Owner;
                lots[i].style.backgroundColor = owner < 0 ? new Color(.78f, .75f, .68f) : colors[owner];
                lots[i].EnableInClassList("chosen", game.Mark == i);
                var door = shop ? sim.Marks[i].Door : sim.Catalog[i].Door;
                // The marker sits on the shop, not on the sidewalk in front of it.
                bool corner = Mathf.Abs(door.X) > 8;
                Put(lots[i], door.X + (corner ? 0 : door.X < 0 ? -5 : 5), door.Z + (!corner ? 0 : door.Z < 0 ? -5 : 5), 6, true);
            }
        }

        private void Put(VisualElement mark, float x, float z, float half, bool shown)
        {
            if (mark.visible != shown) mark.visible = shown;
            if (!shown) return;
            var p = Place(x, z);
            mark.style.translate = new Translate(p.x - half, p.y - half);
        }

        private float Scale => sheet.layout.width / plan.Span;
        private Vector2 Place(float x, float z) => new(sheet.layout.width * .5f + x * Scale, sheet.layout.height * .5f - z * Scale);

        private void Go(PointerDownEvent click)
        {
            game.LookAt(new Vector3((click.localPosition.x - sheet.layout.width * .5f) / Scale, 0, (sheet.layout.height * .5f - click.localPosition.y) / Scale));
            click.StopPropagation();
        }

        // ---------------------------------------------------------------- paper
        private void Draw(MeshGenerationContext context)
        {
            var pen = context.painter2D;
            Fill(pen, new Rect(0, 0, sheet.layout.width, sheet.layout.height), street);
            pen.strokeColor = edge;
            pen.lineWidth = .6f;
            foreach (var lot in plan.Footprints)
            {
                var corner = Place(lot.xMin, lot.yMax);
                var box = new Rect(corner.x, corner.y, lot.width * Scale, lot.height * Scale);
                if (box.xMax < 0 || box.yMax < 0 || box.xMin > sheet.layout.width || box.yMin > sheet.layout.height) continue;
                Fill(pen, box, house);
                pen.Stroke();
            }
            float top = Place(0, plan.Railway.y).y, bottom = Place(0, plan.Railway.x).y;
            pen.strokeColor = rail;
            pen.lineWidth = 1;
            for (float x = 0; x < sheet.layout.width; x += 4)       // sleepers of the elevated line
            {
                pen.BeginPath();
                pen.MoveTo(new Vector2(x, top));
                pen.LineTo(new Vector2(x, bottom));
                pen.Stroke();
            }
        }

        private static void Fill(Painter2D pen, Rect r, Color color)
        {
            pen.fillColor = color;
            pen.BeginPath();
            pen.MoveTo(r.min);
            pen.LineTo(new Vector2(r.xMax, r.yMin));
            pen.LineTo(r.max);
            pen.LineTo(new Vector2(r.xMin, r.yMax));
            pen.ClosePath();
            pen.Fill();
        }
    }
}
