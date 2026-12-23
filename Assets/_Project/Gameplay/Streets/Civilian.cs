using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Where a shopkeeper stands while somebody comes to the door, or nowhere.</summary>
    internal readonly struct Porch
    {
        internal readonly bool Open;
        internal readonly Vector3 At;
        internal readonly Quaternion Facing;
        internal Porch(Vector3 at, Quaternion facing) { Open = true; At = at; Facing = facing; }
        internal static Porch None => default;
    }

    /// <summary>
    /// One civilian body and the named person who wears it right now. Turns the simulation record into walking, standing, cowering,
    /// telephoning, falling and lying. The record is the only truth: this class never decides where anybody goes.
    /// </summary>
    internal sealed class Civilian
    {
        private enum Mode { Hidden, Walking, Leaving, Fallen }

        // Atelier looks of men and of women. Body slots map onto them, so the same slot always wears the same face and cloth.
        private static readonly int[] men = { 0, 1, 3, 4, 5, 6, 8, 9, 11, 13, 14 }, women = { 2, 7, 10, 12 };
        private const float Height = 1.8f;          // feet to hat, for picking
        private const float Girth = .26f;           // half the width of a body, for picking
        private const float Back = .13f;            // depth from the spine to the back of the coat, so a body on its back touches the ground
        private const float Doorway = 1.9f;         // people closer than this to a house front come out of it or go into it
        private const float Stride = 1.3f;          // metres per second through a doorway
        private const float Catch = 1.6f;           // metres per second at which a drawn body makes up a small jump of its record
        private const float Phone = .45f;           // distance from the telephone while talking into it
        private const float Drop = 3.4f, Rise = .6f;    // how fast a beaten person goes down and gets up, in stages per second

        internal readonly Pedestrian Body;
        /// <summary>Body slot, the same number as Resident.Look.</summary>
        internal readonly int Look;
        /// <summary>Address of a shopkeeper body, or -1 for a crowd body.</summary>
        internal readonly int Mark;
        /// <summary>Resident who wears this body, or -1.</summary>
        internal int Person = -1;

        private readonly LittleItaly city;
        private Mode mode;
        private Vector3 from, to, offset, inward, feet, headward, rest;
        private Quaternion upright, restTurn;
        private double fromTime, toTime;
        private float fall, still, carry, standoff;
        private float low, sinking;                 // 0 on the feet, 1 on the knees, 2 on the ground, and where the blows want the body
        private bool rising, pooled;
        private int blows, lastVisitor = -1;

        /// <summary>Atelier look for a body slot. Slots whose rest after division by five is 1 or 3 are women.</summary>
        internal static int Dress(int look)
        {
            int rest = look % 5, block = look / 5;
            if (rest == 1 || rest == 3) return women[(block * 2 + (rest == 3 ? 1 : 0)) % women.Length];
            return men[(block * 3 + rest / 2) % men.Length];
        }

        /// <summary>Whether an atelier look is a woman's.</summary>
        internal static bool Female(int atelier) => System.Array.IndexOf(women, atelier) >= 0;

        internal Civilian(Transform parent, LittleItaly city, int look, int mark, Workshop art, Wardrobe wardrobe, int atelier = -1)
        {
            this.city = city;
            Look = look;
            Mark = mark;
            int dress = atelier >= 0 ? atelier : Dress(look);
            Body = new Pedestrian(parent, city.charter, 60 + look + (mark + 1) * 61, art, wardrobe, dress);
            Body.Skirt = Female(dress);
            Body.Root.gameObject.SetActive(false);
        }

        /// <summary>Whether the body is on the screen.</summary>
        internal bool Shown => mode != Mode.Hidden;
        /// <summary>Whether the body lies on the ground or on a stretcher.</summary>
        internal bool Lying => mode == Mode.Fallen;
        internal Vector3 Position => Body.Root.position;

        /// <summary>Feet of a standing body, middle of a lying one.</summary>
        internal Vector3 Anchor
        {
            get
            {
                var root = Body.Root;
                if (mode != Mode.Fallen) return root.position;
                var middle = root.position + root.up * .9f;
                middle.y = root.position.y;
                return middle;
            }
        }

        /// <summary>Ground point under the chest and the flat direction to the head of a body on the ground.</summary>
        internal bool TryBody(StreetView view, out Vector3 chest, out Vector3 head)
        {
            chest = default;
            head = default;
            if (mode != Mode.Fallen) return false;
            head = headward;
            chest = feet + headward * 1.2f;
            chest.y = view.Plan.Ground(chest);
            return true;
        }

        /// <summary>Distance of the pointer outside the body in pixels, zero or less on the body, and the depth for the nearest one.</summary>
        internal float Reach(Camera lens, Vector2 pointer, out float depth)
        {
            depth = float.MaxValue;
            if (mode == Mode.Hidden) return float.MaxValue;
            var root = Body.Root;
            var sa = lens.WorldToScreenPoint(root.position + root.up * .05f);
            var sb = lens.WorldToScreenPoint(root.position + root.up * Height);
            if (sa.z < .3f || sb.z < .3f) return float.MaxValue;
            depth = (sa.z + sb.z) * .5f;
            // A body is a capsule on the screen: the segment from feet to hat, as wide as the shoulders at that distance.
            float perMetre = lens.pixelHeight / (2 * Mathf.Tan(lens.fieldOfView * .5f * Mathf.Deg2Rad) * depth);
            Vector2 a = sa, b = sb, line = b - a;
            float along = line.sqrMagnitude > 1 ? Mathf.Clamp01(Vector2.Dot(pointer - a, line) / line.sqrMagnitude) : 0;
            return Vector2.Distance(pointer, a + line * along) - Girth * perMetre;
        }

        /// <summary>Put the body away at once.</summary>
        internal void Hide()
        {
            mode = Mode.Hidden;
            Body.Reset();
            Body.Root.gameObject.SetActive(false);
            lastVisitor = -1;
        }

        /// <summary>Show one frame of this person.</summary>
        /// <param name="visitor">Soldier working on the person right now, or -1.</param>
        /// <param name="porch">Shopkeepers step out of the door while somebody visits.</param>
        /// <param name="near">Cloth moves only on people close to the camera.</param>
        internal void Draw(StreetView view, in Resident person, int visitor, in Porch porch, bool near)
        {
            bool outdoors = person.Place is Whereabouts.Street or Whereabouts.Fleeing or Whereabouts.Led;
            bool down = person.Place == Whereabouts.Down;
            if (visitor >= 0) lastVisitor = visitor;
            if (mode == Mode.Fallen)
            {
                if (Lie(view, person, down, near)) return;
                if (mode == Mode.Hidden) return;
            }
            else if (down)
            {
                if (mode == Mode.Hidden) Appear(view, Flat(person.Location), false);
                Fall(view);
                Lie(view, person, true, near);
                return;
            }
            if (!outdoors && !porch.Open)
            {
                if (low > .02f && mode == Mode.Walking) { GetUp(view, near); return; }
                Leave(view, near);
                return;
            }
            var goal = outdoors ? Flat(person.Location) : porch.At;
            if (mode == Mode.Hidden) Appear(view, goal, true);
            else if (mode == Mode.Leaving) mode = Mode.Walking;       // changed the mind in the doorway
            Walk(view, person, goal, visitor, porch, near);
        }

        // The job is over, but nobody walks home on his knees.
        private void GetUp(StreetView view, bool near)
        {
            sinking = 0;
            Body.Act = low < .5f ? Gesture.Ribs : Gesture.Rest;
            Sink(view);
            Body.Animate(Vector3.zero, view, near);
        }

        private void Sink(StreetView view)
        {
            low = Mathf.MoveTowards(low, sinking, (sinking > low ? Drop : Rise) * view.SimStep);
            Body.Sink(low);
        }

        private static Vector3 Flat(Point p) => new(p.X, 0, p.Z);

        // ---------------------------------------------------------------- walking
        private void Appear(StreetView view, Vector3 goal, bool doorway)
        {
            mode = Mode.Walking;
            Body.Reset();
            rising = pooled = false;
            carry = standoff = low = sinking = 0;
            blows = 0;
            from = to = goal;
            fromTime = toTime = view.Stamp;
            offset = Vector3.zero;
            float wall = view.Plan.ToWall(goal);
            inward = view.Plan.Inward(goal);
            // Somebody near a house front at this moment has just stepped out of it. The first metre is walked inside the wall.
            if (doorway && wall < Doorway && view.Stamp > 1) offset = inward * (wall + .5f);
            var at = goal + offset;
            at.y = view.Plan.Ground(goal);
            var facing = offset.sqrMagnitude > 0 ? Quaternion.LookRotation(-inward) : Quaternion.Euler(0, (Look * 137) % 360, 0);
            Body.Root.SetPositionAndRotation(at, facing);
            Body.Root.gameObject.SetActive(true);
        }

        private void Walk(StreetView view, in Resident person, Vector3 goal, int visitor, in Porch porch, bool near)
        {
            Sample(view, goal);
            float alpha = toTime > fromTime ? Mathf.Clamp01((float)((view.Shown - fromTime) / (toTime - fromTime))) : 1;
            offset = Vector3.MoveTowards(offset, Vector3.zero, Catch * view.SimStep);
            bool calling = person.Place == Whereabouts.Fleeing && Calling(view.Sim);
            standoff = Mathf.MoveTowards(standoff, calling ? Phone : 0, view.SimStep);
            var root = Body.Root;
            var before = root.position;
            var next = Vector3.Lerp(from, to, alpha) + offset - root.forward * standoff;
            // The kerb is one step. Inside a doorway the floor stays at sidewalk height.
            float ground = view.Plan.ToWall(next) < .2f ? view.Plan.kerbHeight : view.Plan.Ground(next);
            next.y = Mathf.MoveTowards(before.y, ground, Mathf.Max(view.SimStep, view.Step) * 1.1f);
            if (low > .02f)
            {
                // Down on the ground: the body stays, and catches up with its record once it is on its feet.
                offset += new Vector3(before.x - next.x, 0, before.z - next.z);
                next = new Vector3(before.x, next.y, before.z);
            }
            root.position = next;
            var moved = next - before;
            moved.y = 0;
            Turn(view, moved, visitor, porch, calling);
            Act(view, person, visitor, calling);
            Sink(view);
            Body.Animate(moved, view, near);
        }

        // New simulation ticks arrive twenty times per second. The body moves along the line between the last two.
        private void Sample(StreetView view, Vector3 goal)
        {
            if (view.Stamp <= toTime) return;
            float plausible = (float)(view.Stamp - toTime) * 7 + .3f;
            if ((goal - to).sqrMagnitude > plausible * plausible)
            {
                // A small jump is walked off. A large one is a cut, for example when a game is loaded.
                var drawn = Body.Root.position;
                drawn.y = 0;
                offset = (goal - drawn).sqrMagnitude < 64 ? drawn - goal : Vector3.zero;
                from = goal;
                fromTime = view.Stamp;
            }
            else
            {
                from = to;
                fromTime = toTime;
            }
            to = goal;
            toTime = view.Stamp;
        }

        private void Turn(StreetView view, Vector3 moved, int visitor, in Porch porch, bool calling)
        {
            var root = Body.Root;
            Vector3 look = default;
            if (visitor >= 0) look = city.models[visitor].position - root.position;
            else if (calling) look = root.forward;                  // keeps facing the telephone it walked to
            else if (moved.sqrMagnitude > .04f * view.SimStep * view.SimStep) look = moved;
            else if (porch.Open) look = porch.Facing * Vector3.forward;
            look.y = 0;
            if (look.sqrMagnitude < .0001f || low > .02f && visitor < 0) return;
            // On the ground the side is turned to the attacker, so the boot finds the ribs and not the hat.
            if (visitor >= 0 && low > 1) look = Quaternion.Euler(0, 80 * (low - 1), 0) * look;
            float rate = 360 * Mathf.Max(view.SimStep, view.Step);
            root.rotation = Quaternion.RotateTowards(root.rotation, Quaternion.LookRotation(look), rate);
        }

        private bool Calling(DistrictSimulation sim)
        {
            var witnesses = sim.Witnesses;
            if (witnesses == null) return false;
            for (int s = 0; s < witnesses.Length; s++)
                if (witnesses[s].Resident == Person) return witnesses[s].State == WitnessState.Calling;
            return false;
        }

        // Into the house: a few steps behind the wall line, then the body is gone.
        private void Leave(StreetView view, bool near)
        {
            if (mode == Mode.Hidden) return;
            var root = Body.Root;
            if (mode != Mode.Leaving)
            {
                mode = Mode.Leaving;
                inward = view.Plan.Inward(root.position);
                if (view.Plan.ToWall(root.position) > Doorway + .4f) { Hide(); return; }
            }
            var before = root.position;
            root.position = before + inward * (Stride * view.SimStep);
            float rate = 360 * Mathf.Max(view.SimStep, view.Step);
            root.rotation = Quaternion.RotateTowards(root.rotation, Quaternion.LookRotation(inward), rate);
            Body.Act = Gesture.Rest;
            Body.Animate(root.position - before, view, near);
            if (view.Plan.ToWall(root.position) < -.55f) Hide();
        }

        // ---------------------------------------------------------------- acting
        private void Act(StreetView view, in Resident person, int visitor, bool calling)
        {
            var gesture = Gesture.Rest;
            float worn = 0;
            sinking = 0;
            if (visitor >= 0 && view.Sim.Jobs != null)
            {
                ref var task = ref view.Sim.Tasks[visitor];
                float done = Progress(view.Sim, task);
                switch (task.Kind)
                {
                    case JobKind.Talk: gesture = StreetView.SoldierSpeaks(view.Sim.Clock.Seconds, visitor) ? Gesture.Rest : Gesture.Talk; break;
                    case JobKind.Threaten: case JobKind.Extort: gesture = Gesture.Cower; break;
                    case JobKind.Bribe:
                        gesture = done > .45f && done < .8f ? Gesture.Give : StreetView.SoldierSpeaks(view.Sim.Clock.Seconds, visitor) ? Gesture.Rest : Gesture.Talk;
                        break;
                    case JobKind.BeatUp: case JobKind.BreakKnees: gesture = Beaten(view, visitor); worn = done * .5f; break;
                    case JobKind.Kidnap: case JobKind.Kill: case JobKind.Raid:
                        gesture = view.Sim.Armed(visitor) ? Gesture.Surrender : Gesture.Cower;
                        break;
                    default: gesture = Gesture.Talk; break;
                }
            }
            else if (person.Place == Whereabouts.Led) gesture = Gesture.Surrender;
            else if (calling) gesture = Gesture.Phone;
            else if (person.Life == Life.Hurt) gesture = Gesture.Ribs;
            Body.Act = gesture;
            Body.Worn = worn;
        }

        /// <summary>Share of a started job that is over, 0 to 1.</summary>
        internal static float Progress(DistrictSimulation sim, in JobTask task)
        {
            if (task.Started <= 0 || task.Ends <= task.Started) return 0;
            return Mathf.Clamp01((float)(sim.Clock.Ticks - task.Started) / (task.Ends - task.Started));
        }

        // Every blow is heard and felt, and some draw blood. The attacker reads the same moment, so fist and head meet.
        private Gesture Beaten(StreetView view, int visitor)
        {
            if (!Beating.Of(view.Sim, city.charter.motion, visitor, view.Shown, out var moment)) return Gesture.Cower;
            sinking = (int)moment.Stage;
            if (blows != moment.Landed)
            {
                blows = moment.Landed;
                if (blows > 0) Struck(view, visitor);
            }
            return low < .4f ? Gesture.Cower : Gesture.Rest;
        }

        private void Struck(StreetView view, int visitor)
        {
            var root = Body.Root;
            var way = root.position - city.models[visitor].position;
            way.y = 0;
            // Straight blows push back, hooks turn the body to the side.
            way = way.normalized + root.right * (Beating.Hook(blows - 1) ? .8f : 0);
            Body.Reel(way.normalized * (low > 1.2f ? .45f : 1));
            var hit = root.position + Vector3.up * Mathf.Lerp(1.5f, .3f, low * .5f);
            city.Thud(hit);
            if (blows % 2 == 0 && city.blood) city.blood.Splash(hit, way);
        }

        // ---------------------------------------------------------------- falling and lying
        // The body falls away from whoever hurt it, but never into a wall or across a kerb.
        private void Fall(StreetView view)
        {
            var root = Body.Root;
            mode = Mode.Fallen;
            // Whoever already lies on the ground does not stand up to fall.
            fall = low > .7f ? .75f : 0;
            low = sinking = still = carry = 0;
            rising = pooled = false;
            feet = root.position;
            upright = root.rotation;
            var away = -root.forward;
            if (lastVisitor >= 0) away = root.position - city.models[lastVisitor].position;
            else
            {
                int nearest = Nearest(root.position);
                if (nearest >= 0) away = root.position - city.models[nearest].position;
            }
            headward = view.Plan.Headward(feet, away);
            Body.Act = Gesture.Rest;
            Body.Worn = 0;
        }

        private int Nearest(Vector3 at)
        {
            int best = -1;
            float closest = 100;
            for (int i = 0; i < city.models.Length; i++)
            {
                if (!city.models[i].gameObject.activeInHierarchy) continue;
                float d = (city.models[i].position - at).sqrMagnitude;
                if (d < closest) { closest = d; best = i; }
            }
            return best;
        }

        // Returns false when the person is up again or carried away, so the caller goes on.
        private bool Lie(StreetView view, in Resident person, bool down, bool near)
        {
            if (city.medics && city.medics.TryCarry(Aim.Resident, Person, out var bed, out var turn))
            {
                Carry(view, bed, turn);
                return true;
            }
            if (carry > 0) { Hide(); return false; }                // the stretcher is in the ambulance
            if (!down && person.Place is Whereabouts.Street or Whereabouts.Fleeing or Whereabouts.Led)
            {
                if (!rising) fall = Mathf.Min(fall, 1);             // skip the time spent lying still
                rising = true;
            }
            else if (!down) { Hide(); return false; }
            Topple(view, person);
            if (rising && fall <= 0)
            {
                // Back on the feet: walk on from here.
                mode = Mode.Walking;
                Body.Limp(0, 0, 0);
                from = to = Flat(person.Location);
                fromTime = toTime = view.Stamp;
                var drawn = Body.Root.position;
                drawn.y = 0;
                offset = drawn - to;
                return false;
            }
            Body.Animate(Vector3.zero, view, near && still < 3);
            return true;
        }

        private void Topple(StreetView view, in Resident person)
        {
            float step = Mathf.Max(view.Step, view.SimStep * .5f);
            fall = Mathf.Clamp(fall + (rising ? -step * .8f : step), 0, 3);
            // Knees go first, the body turns over the feet with growing speed, and the limbs settle on the ground.
            float buckle = Mathf.SmoothStep(0, 1, fall / .35f);
            float turn = Mathf.Clamp01((fall - .2f) / .6f);
            turn *= turn;
            float lie = Mathf.SmoothStep(0, 1, (fall - .45f) / .5f);
            Body.Limp(buckle * (1 - lie), lie, 0);
            var flat = Quaternion.LookRotation(Vector3.up, headward);
            var root = Body.Root;
            float ground = view.Plan.Ground(feet);
            var at = feet;
            at.y = Mathf.Lerp(ground, ground + Back, turn) + .03f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((fall - .8f) / .25f));
            root.SetPositionAndRotation(at, Quaternion.Slerp(upright, flat, turn));
            if (turn >= 1 && !pooled && !rising)
            {
                pooled = true;
                if (person.Life == Life.Dead && city.blood && TryBody(view, out var chest, out _)) city.blood.Pool(chest);
            }
            // A dead body that has come to rest keeps its pose without costing a frame.
            if (fall >= 3 && person.Life == Life.Dead) still += view.Step;
            Body.Still = still > 3;
        }

        // On the stretcher: arms along the body, eased from the place on the ground.
        private void Carry(StreetView view, Vector3 bed, Quaternion turn)
        {
            var root = Body.Root;
            if (carry <= 0)
            {
                rest = root.position;
                restTurn = root.rotation;
                Body.Still = false;
            }
            carry = Mathf.Min(1, carry + view.Step / .45f);
            float share = Mathf.SmoothStep(0, 1, carry);
            var sky = turn * Vector3.up;
            var head = turn * Vector3.forward;
            var target = bed + sky * Back - head * .95f;
            root.SetPositionAndRotation(Vector3.Lerp(rest, target, share), Quaternion.Slerp(restTurn, Quaternion.LookRotation(sky, head), share));
            Body.Limp(0, 1, share);
            Body.Animate(Vector3.zero, view, false);
        }
    }
}
