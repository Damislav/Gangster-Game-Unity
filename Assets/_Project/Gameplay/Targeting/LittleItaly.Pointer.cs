using MafiaSim.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>What lies under the mouse from the interface's point of view.</summary>
    internal enum Surface { Street, Label, Panel }

    /// <summary>
    /// Press, drag, release and hover. Every step takes a screen position, so a review tool can play them without a mouse.
    /// Left looks and selects, right acts. A click on empty ground lets everybody go and clears the screen.
    /// </summary>
    public sealed partial class LittleItaly
    {
        private const float DoubleClick = .34f;     // seconds between two clicks on the same soldier
        private const float Linger = .12f;          // seconds a card stays when the mouse slips off, so it never flickers
        private const float PortraitView = 24;      // metres of camera distance after a double click
        private const float BoxStart = .009f;       // share of the screen height before a press becomes a box
        private const float StepApart = 1.45f;      // metres between soldiers who walk to the same place

        private bool pressed, swallowed;
        private Vector2 pressedAt;
        private float hoveredAt, clickedAt = -1;
        private int clicked = -1;
        private readonly Vector2[] steps = new Vector2[16];

        /// <summary>The folder of jobs, marks, name card and menu, for review tools. Null before the interface is bound.</summary>
        internal Rossi.UI.OrderField Orders => hud?.Field;
        /// <summary>The whole desk with its papers. For review tools.</summary>
        internal Rossi.UI.CommandBoard Board => hud;
        /// <summary>Set by a review tool that plays the mouse itself.</summary>
        internal bool Rehearsed { get; set; }
        /// <summary>Mouse position in screen pixels.</summary>
        internal Vector2 PointerAt { get; private set; }
        /// <summary>What the mouse points at. Empty over panels and while a box is drawn.</summary>
        internal Target Hovered { get; private set; }
        /// <summary>Whether the mouse is over a panel.</summary>
        internal bool OverPanel { get; private set; }
        /// <summary>Whether the player is drawing a selection box.</summary>
        internal bool Boxing { get; private set; }
        /// <summary>Selection box in screen pixels.</summary>
        internal Rect Box => Span(pressedAt, PointerAt);

        private static Rect Span(Vector2 a, Vector2 b) => Rect.MinMaxRect(Min(a.x, b.x), Min(a.y, b.y), Max(a.x, b.x), Max(a.y, b.y));
        private bool Ours(int member) => member < selected.Length;

        // The interface covers the street, so nothing is hovered and nothing stays half pressed.
        private void ForgetPointer()
        {
            pressed = Boxing = false;
            Hovered = default;
            Pointed = -1;
            Disarm();
        }

        // ---------------------------------------------------------------- mouse
        /// <summary>Follow the mouse. Returns what kind of surface lies under it.</summary>
        internal Surface HoverAt(Vector2 at)
        {
            PointerAt = at;
            var surface = hud.Under(at, out _);
            OverPanel = surface == Surface.Panel;
            Pointed = -1;
            if (OverPanel || Boxing) { Hovered = default; return surface; }
            var target = TargetAt(at);
            if (OnMap && target.Is(Aim.Address)) Pointed = target.Who;
            bool person = target.Is(Aim.Person) || target.Is(Aim.Resident), before = Hovered.Is(Aim.Person) || Hovered.Is(Aim.Resident);
            if (person || !before || Time.unscaledTime - hoveredAt > Linger)
            {
                Hovered = target;
                hoveredAt = Time.unscaledTime;
            }
            return surface;
        }

        /// <summary>The left button went down on the street.</summary>
        internal void Press(Vector2 at)
        {
            PointerAt = pressedAt = at;
            pressed = true;
            Boxing = false;
            // A click beside the open menu only closes it, unless it lands on somebody else.
            var next = TargetAt(at);
            swallowed = hud.Field.MenuOpen && (!next.Any || next.Aim == Aim.Address);
            hud.Field.CloseMenu();
        }

        /// <summary>The mouse moves while the left button is down. After a few pixels the press becomes a box.</summary>
        internal void Drag(Vector2 at)
        {
            PointerAt = at;
            if (!pressed || Boxing || Aiming || Vector2.Distance(at, pressedAt) < Screen.height * BoxStart) return;
            Boxing = true;
            Hovered = default;
        }

        /// <summary>The left button came up: a box selects, anything else is a click.</summary>
        internal void Release(Vector2 at, bool shift)
        {
            if (!pressed) return;
            PointerAt = at;
            bool boxed = Boxing, ignore = swallowed;
            pressed = Boxing = swallowed = false;
            if (boxed) SelectBox(Span(pressedAt, at), shift);
            else if (!ignore) Click(at, shift);
        }

        private void Click(Vector2 at, bool shift)
        {
            var target = TargetAt(at);
            if (target.Is(Aim.Person) && Ours(target.Who)) { Pick(target.Who, shift); return; }
            if (Aiming) { Send(target, shift); return; }
            if (!target.Is(Aim.Person) && !target.Is(Aim.Resident) && PickCar(at) is var car && car >= 0) { hud.ShowCar(car); return; }
            if (!target.Any) { if (!shift) ClearSelection(); return; }
            if (target.Aim == Aim.Address) { hud.Field.CloseBar(); Choose(target.Who); }
            else Ask(target, at);
        }

        // A click on one of our own people, on the street or on a portrait.
        private void Pick(int member, bool shift)
        {
            bool alone = selected[member] && SelectedCount == 1;
            if (Aiming && ArmedJob == JobKind.Protect && !alone) { Send(new Target(Aim.Person, member), shift); return; }
            bool twice = clicked == member && Time.unscaledTime - clickedAt < DoubleClick;
            clicked = member;
            clickedAt = twice ? -1 : Time.unscaledTime;
            if (twice) { Select(member, false); Visit(member); return; }
            Select(member, shift && !chained);
            chained = false;
        }

        /// <summary>The right button: cancel what is armed, or ask what to do with whatever lies there, or walk.</summary>
        internal void Secondary(Vector2 at)
        {
            PointerAt = at;
            hud.Field.CloseMenu();
            if (Aiming) { Disarm(); return; }
            var target = TargetAt(at);
            bool self = target.Is(Aim.Person) && Ours(target.Who) && selected[target.Who];
            if (target.Any && !self && Sim.Jobs != null) { Ask(target, at); return; }
            if (SelectedCount > 0 && OnGround(lens.ScreenPointToRay(at), out var ground)) March(ground);
        }

        // ---------------------------------------------------------------- portraits
        /// <summary>A click on a portrait selects the soldier and shows the jobs. A double click glides the camera there.</summary>
        internal void Portrait(int member, bool shift)
        {
            bool aiming = Aiming, again = !shift && !aiming && selected[member] && SelectedCount == 1;
            hud.Field.CloseMenu();
            // A second click on the same portrait puts the soldier and the picker away. A fast one is a double click.
            if (again && !(clicked == member && Time.unscaledTime - clickedAt < DoubleClick))
            {
                (clicked, clickedAt) = (member, Time.unscaledTime);
                ClearSelection();
                return;
            }
            Pick(member, shift);
            if (!aiming && Sim.Jobs != null && SelectedCount > 0 && !hud.JobsOpen) hud.Field.OpenBar();
        }

        /// <summary>A portrait was dropped on the map: on a target it asks what to do, on a street it is a walking order.</summary>
        internal void DropOn(int member, Vector2 at)
        {
            if (hud.Under(at, out _) == Surface.Panel) return;
            var target = TargetAt(at);
            if (target.Is(new Target(Aim.Person, member))) return;
            if (!selected[member]) Select(member, false);
            if (Aiming) Send(target, false);
            else if (target.Any) Ask(target, at);
            else if (OnGround(lens.ScreenPointToRay(at), out var ground)) March(ground);
        }

        /// <summary>Glide to a soldier. This is the only way of selecting somebody that moves the camera.</summary>
        internal void Visit(int member)
        {
            bool high = OnMap || desiredDistance > PortraitView * 1.8f;
            var at = Feet(member);
            LookAt(new Vector3(at.x, 0, at.z));
            if (!high) return;
            desiredDistance = PortraitView;
            flying = true;
        }

        // ---------------------------------------------------------------- walking
        /// <summary>Send the selected soldiers to a point in a loose group, so nobody stands on somebody else.</summary>
        internal void March(Vector3 goal)
        {
            int count = 0;
            for (int i = 0; i < selected.Length && count < steps.Length; i++)
            {
                if (!selected[i] || Sim.Crew[i].Condition != Condition.Active) continue;
                var place = FreeStep(goal, count);
                if (!Sim.Assign(i, Order.Move, -1, place)) continue;
                steps[count++] = new Vector2(place.X, place.Z);
                hud.Field.Footprint(new Vector3(place.X, Pavement(place.X, place.Z), place.Z));
            }
            Notify(count == 0 ? "Nobody in this group can walk right now." : count == 1 ? "On the way." : "The group is on the way.");
        }

        // The first soldier takes the point itself. The others stand around it, a step and a half apart.
        private Point FreeStep(Vector3 goal, int taken)
        {
            const float Golden = 2.4f;              // radians, the angle at which sunflower seeds never line up
            var best = OnPavement(goal);
            float widest = -1;
            for (int seed = taken; seed < taken + 60; seed++)
            {
                var offset = new Vector3(Cos(seed * Golden), 0, Sin(seed * Golden)) * (StepApart * Sqrt(seed));
                var place = OnPavement(goal + offset);
                float room = Room(place, taken);
                if (room > StepApart * .72f) return place;
                if (room <= widest) continue;
                widest = room;                      // walls push places together, so remember the one with the most room
                best = place;
            }
            return best;
        }

        // Metres to the closest soldier of the group who already has a place.
        private float Room(Point place, int taken)
        {
            float room = float.MaxValue;
            for (int k = 0; k < taken; k++) room = Min(room, Vector2.Distance(new Vector2(place.X, place.Z), steps[k]));
            return room;
        }
    }
}
