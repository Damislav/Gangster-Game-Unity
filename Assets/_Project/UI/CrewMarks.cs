using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Feedback for the hand on the mouse: the selection box, name plates over the chosen soldiers, a frame around whatever the
    /// mouse points at, footprints where a group walks to and a short pulse with the job and its odds when an order goes out.
    /// </summary>
    internal sealed class CrewMarks
    {
        private const int Steps = 8, Pulses = 4;
        private const float StepLife = .9f, PulseLife = 1.7f;       // seconds
        private const float PlateDistance = 70;     // metres of camera distance above which name plates would only clutter

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement layer, box, frame;
        private readonly VisualElement[] plates, steps = new VisualElement[Steps], pulses = new VisualElement[Pulses];
        private readonly Label[] names, pulseText = new Label[Pulses];
        private readonly Vector3[] stepAt = new Vector3[Steps], pulseAt = new Vector3[Pulses];
        private readonly float[] stepStart = new float[Steps], pulseStart = new float[Pulses];
        private int nextStep, nextPulse;

        internal CrewMarks(LittleItaly game, VisualElement layer)
        {
            this.game = game;
            this.layer = layer;
            sim = game.Sim;
            box = Elements.Part(layer, "selectBox");
            box.usageHints = UsageHints.DynamicTransform;
            Elements.Show(box, false);
            frame = Elements.Part(layer, "focusFrame");
            frame.usageHints = UsageHints.DynamicTransform;
            foreach (string corner in new[] { "tl", "tr", "bl", "br" }) Elements.Part(frame, "corner", corner);
            Elements.Show(frame, false);
            plates = new VisualElement[sim.PlayerCount];
            names = new Label[plates.Length];
            for (int i = 0; i < plates.Length; i++)
            {
                plates[i] = Elements.Anchor(layer);
                names[i] = Elements.Text(plates[i], "namePlate");
            }
            for (int s = 0; s < Steps; s++)
            {
                steps[s] = Elements.Anchor(layer);
                Elements.Part(steps[s], "footprint");
                stepStart[s] = -10;
            }
            for (int p = 0; p < Pulses; p++)
            {
                pulses[p] = Elements.Anchor(layer);
                Elements.Part(pulses[p], "pulseRing");
                pulseText[p] = Elements.Text(pulses[p], "pulseText");
                pulseStart[p] = -10;
            }
        }

        /// <summary>Show where a soldier walks to.</summary>
        internal void Footprint(Vector3 at)
        {
            stepAt[nextStep] = at;
            stepStart[nextStep] = Time.unscaledTime;
            nextStep = (nextStep + 1) % Steps;
        }

        /// <summary>Show that an order went out: a ring at the target and the job with its odds.</summary>
        internal void Confirm(Vector3 at, string text)
        {
            pulseAt[nextPulse] = at;
            pulseStart[nextPulse] = Time.unscaledTime;
            pulseText[nextPulse].text = text;
            nextPulse = (nextPulse + 1) % Pulses;
        }

        // ---------------------------------------------------------------- every frame
        internal void Refresh(bool street)
        {
            Box(street && game.Boxing);
            Frame(street);
            for (int i = 0; i < plates.Length; i++) Plate(i, street);
            for (int s = 0; s < Steps; s++) Fade(steps[s], stepAt[s], stepStart[s], StepLife, street, 1.2f, .5f);
            for (int p = 0; p < Pulses; p++) Fade(pulses[p], pulseAt[p], pulseStart[p], PulseLife, street, .6f, 1.4f);
        }

        private void Box(bool shown)
        {
            Elements.Show(box, shown);
            if (!shown) return;
            var area = Elements.ToPanel(layer, game.Box);
            box.style.translate = new Translate(area.x, area.y);
            box.style.width = area.width;
            box.style.height = area.height;
        }

        // Corner brackets around the person under the mouse. While a job is armed they say whether the click would work.
        private void Frame(bool street)
        {
            var target = game.Hovered;
            Rect body = default;
            bool shown = street && !game.Boxing && !game.OverPanel && game.Outline(target, out body);
            Elements.Show(frame, shown);
            if (!shown) return;
            var area = Elements.ToPanel(layer, body);
            frame.style.translate = new Translate(area.x - 3, area.y - 3);
            frame.style.width = area.width + 6;
            frame.style.height = area.height + 6;
            bool aiming = game.Aiming, good = aiming && game.Judge(game.ArmedJob, target).Possible;
            frame.EnableInClassList("good", good);
            frame.EnableInClassList("bad", aiming && !good);
            frame.EnableInClassList("ours", !aiming && target.Who < sim.PlayerCount && target.Aim == Aim.Person);
        }

        // A small plate with the name over each chosen soldier, so the group is clear at a glance.
        private void Plate(int i, bool street)
        {
            Rect body = default;
            bool shown = street && !game.OnMap && game.Selected(i) && sim.Crew[i].Condition == Condition.Active && game.distance < PlateDistance &&
                game.Outline(new Target(Aim.Person, i), out body);
            if (!shown) { Elements.Show(plates[i], false); return; }
            names[i].text = sim.Crew[i].Nickname;           // a dead soldier is replaced by somebody with another name
            var area = Elements.ToPanel(layer, body);
            Elements.Place(plates[i], area.yMin > 66, new Vector2(area.center.x, area.yMin - 4));
        }

        // A mark that grows and fades where something happened in the street.
        private void Fade(VisualElement mark, Vector3 at, float start, float life, bool street, float from, float to)
        {
            float age = (Time.unscaledTime - start) / life;
            var point = Vector2.zero;
            bool shown = street && age < 1 && Elements.Project(game.lens, layer, at, out point);
            if (!shown) { Elements.Show(mark, false); return; }
            Elements.Place(mark, true, point);
            float size = Mathf.Lerp(from, to, Mathf.Sqrt(age));
            mark[0].style.scale = new Scale(new Vector2(size, size));          // the ring grows, the text keeps its size
            mark.style.opacity = 1 - age * age;
        }
    }
}
