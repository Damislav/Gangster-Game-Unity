using System;
using Rossi.Data;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// One car of a family as a hand-editable prefab: doors, wheels, seats, windows, lamps, springs and damage.
    /// It decides nothing. FamilyCars tells it where the simulation has the car and what happens to it.
    /// </summary>
    public sealed class FamilyCar : MonoBehaviour
    {
        /// <summary>A door that turns on its hinge.</summary>
        [Serializable]
        public struct Door
        {
            [Tooltip("Pivot at the hinge. It turns around its own y axis.")] public Transform hinge;
            [Tooltip("Handle outside.")] public Transform handle;
            [Tooltip("Strap or arm rest inside.")] public Transform strap;
            [Tooltip("Window pane. It slides down when somebody leans out.")] public Transform glass;
            [Tooltip("1 when a positive angle opens the door, otherwise -1.")] public float swing;
        }

        /// <summary>A part that flies off in an explosion.</summary>
        [Serializable]
        public struct Loose
        {
            [Tooltip("The part. The first mesh under it is the one that flies.")] public Transform part;
            [Tooltip("Weight in kilograms."), Min(1)] public float mass;
            [Tooltip("How much of the blast it catches."), Range(0, 2)] public float lift;
        }

        [Header("Moving parts"), SerializeField, Tooltip("Everything that moves on the springs: body, doors, seats and lamps.")] private Transform chassis;
        [SerializeField, Tooltip("Front left, front right, rear left, rear right. Pivots at the hubs.")] private Transform[] wheels;
        [SerializeField, Tooltip("Tyre radius in metres."), Min(.1f)] private float radius = .375f;
        [SerializeField, Tooltip("Distance between the axles in metres."), Min(1)] private float wheelbase = 3;
        [SerializeField, Tooltip("Distance between the bumpers in metres."), Min(1)] private float length = 4.6f;
        [SerializeField, Tooltip("Pivot in the middle of the steering wheel.")] private Transform steering;
        [SerializeField, Tooltip("Direction of the steering column towards the driver, in the space of the steering wheel.")] private Vector3 column = new(0, .656f, -.755f);
        [SerializeField, Tooltip("Radius of the steering wheel in metres."), Min(.05f)] private float rim = .195f;
        [SerializeField, Tooltip("Doors in the order of the seats: front left, front right, rear right, rear left.")] private Door[] doors;
        [SerializeField, Tooltip("Middle of each cushion, on its surface: driver, beside the driver, behind on the right, behind on the left.")] private Transform[] seats;
        [Header("Lamps"), SerializeField, Tooltip("Headlamp cones.")] private Light[] headlamps;
        [SerializeField, Tooltip("Lenses of the headlamps.")] private MeshRenderer[] headLenses;
        [SerializeField, Tooltip("Lenses of the tail lamps.")] private MeshRenderer[] tailLenses;
        [Header("Damage"), SerializeField, Tooltip("Body meshes that are exchanged when the car is damaged, near and far detail.")] private MeshFilter[] body;
        [SerializeField, Tooltip("Dented body per entry above. Empty keeps the sound one.")] private Mesh[] dented;
        [SerializeField, Tooltip("Burned out body per entry above.")] private Mesh[] wrecked;
        [SerializeField, Tooltip("Window panes that can break. Door windows included.")] private Transform[] panes;
        [SerializeField, Tooltip("Parts that fly off when the car explodes.")] private Loose[] loose;
        [Header("Effects"), SerializeField, Tooltip("Thin smoke at the tail pipe.")] private ParticleSystem exhaust;
        [SerializeField, Tooltip("White steam from the radiator.")] private ParticleSystem steam;
        [SerializeField, Tooltip("Black smoke from the engine.")] private ParticleSystem smoke;
        [SerializeField, Tooltip("Flames out of the bonnet.")] private ParticleSystem flames;
        [SerializeField, Tooltip("Small flames on the wreck.")] private ParticleSystem embers;
        [SerializeField, Tooltip("Light of the flames.")] private Light glow;
        [SerializeField, Tooltip("Strength of that light while the car burns."), Min(0)] private float flameLight = 110;
        [SerializeField, Tooltip("Strength of that light on the wreck."), Min(0)] private float emberLight = 30;

        private const float RollCentre = .42f;      // height around which the body leans and dives
        private const float Substep = .02f;         // longest step of the springs, so 8x speed stays calm

        private CarSO model;
        private GarageSO book;
        private MeshRenderer[] renderers;
        private Material[][] paint, burnt;          // every finish and its burned version, one array per renderer
        private Mesh[] sound;
        private Material headLit, tailLit;
        private Vector3[] hubs, paneRest;
        private float[] opened;
        private bool[] broken, held, lowered;
        private float spin, steer, wheelTurn, pitch, pitchPace, roll, rollPace, shake, travelled, flatness;
        private int flat = -1, look = -1, lampState = -1;
        private Collider hull;

        /// <summary>Distance between the bumpers in metres.</summary>
        public float Length => length;
        /// <summary>Distance between the axles in metres.</summary>
        public float Wheelbase => wheelbase;
        /// <summary>Space of the seats. It moves on the springs.</summary>
        public Transform Chassis => chassis;
        /// <summary>Number of seats.</summary>
        public int Seats => seats.Length;
        /// <summary>Parts that can fly off.</summary>
        internal Loose[] Parts => loose;
        internal int Panes => panes.Length;
        /// <summary>Front wheel angle in degrees.</summary>
        internal float Steer => steer;
        internal bool Flat => flat >= 0;

        /// <summary>Everything the authoring tool knows about a new prefab.</summary>
        public struct Fittings
        {
            /// <summary>Moving parts.</summary>
            public Transform chassis, steering;
            /// <summary>Wheels, seats and window panes.</summary>
            public Transform[] wheels, seats, panes;
            /// <summary>Metres.</summary>
            public float wheelbase, length;
            /// <summary>Doors in seat order.</summary>
            public Door[] doors;
            /// <summary>Parts that fly off.</summary>
            public Loose[] loose;
            /// <summary>Lights.</summary>
            public Light[] headlamps;
            /// <summary>Lamp lenses.</summary>
            public MeshRenderer[] headLenses, tailLenses;
            /// <summary>Body and its damaged versions.</summary>
            public MeshFilter[] body;
            /// <inheritdoc cref="body"/>
            public Mesh[] dented, wrecked;
            /// <summary>Effects.</summary>
            public ParticleSystem exhaust, steam, smoke, flames, embers;
            /// <summary>Light of the fire.</summary>
            public Light glow;
        }

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(in Fittings f)
        {
            (chassis, steering, wheels, seats, panes, wheelbase, length) = (f.chassis, f.steering, f.wheels, f.seats, f.panes, f.wheelbase, f.length);
            (doors, loose, headlamps, headLenses, tailLenses) = (f.doors, f.loose, f.headlamps, f.headLenses, f.tailLenses);
            (body, dented, wrecked, exhaust, steam, smoke, flames, embers, glow) = (f.body, f.dented, f.wrecked, f.exhaust, f.steam, f.smoke, f.flames, f.embers, f.glow);
        }

        // ---------------------------------------------------------------- set up
        internal void Open(CarSO car, GarageSO garage)
        {
            (model, book) = (car, garage);
            hull = GetComponent<Collider>();
            renderers = GetComponentsInChildren<MeshRenderer>(true);
            paint = Array.ConvertAll(renderers, r => r.sharedMaterials);
            burnt = Array.ConvertAll(paint, set => Array.ConvertAll(set, _ => book.burnt));
            sound = Array.ConvertAll(body, filter => filter.sharedMesh);
            headLit = headLenses.Length > 0 ? headLenses[0].sharedMaterial : null;
            tailLit = tailLenses.Length > 0 ? tailLenses[0].sharedMaterial : null;
            hubs = Array.ConvertAll(wheels, w => w.localPosition);
            paneRest = Array.ConvertAll(panes, p => p.localPosition);
            opened = new float[doors.Length];
            held = new bool[doors.Length];
            lowered = new bool[doors.Length];
            broken = new bool[panes.Length];
            Renew();
        }

        /// <summary>A car as good as new.</summary>
        internal void Renew()
        {
            Dress(paint);
            Damage(0);
            for (int i = 0; i < panes.Length; i++) { broken[i] = false; panes[i].gameObject.SetActive(true); panes[i].localPosition = paneRest[i]; }
            foreach (var part in loose) part.part.gameObject.SetActive(true);
            for (int d = 0; d < doors.Length; d++) Swing(d, 0);
            for (int w = 0; w < wheels.Length; w++) wheels[w].localPosition = hubs[w];
            pitch = pitchPace = roll = rollPace = shake = flatness = 0;
            flat = lampState = -1;
            hull.enabled = true;
            foreach (var effect in new[] { exhaust, steam, smoke, flames, embers }) if (effect) effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (glow) glow.enabled = false;
            Lamps(false, false);
        }

        private void Dress(Material[][] set)
        {
            for (int i = 0; i < renderers.Length; i++) renderers[i].sharedMaterials = set[i];
        }

        // 0 sound, 1 dented, 2 burned out.
        private void Damage(int state)
        {
            if (look == state) return;
            look = state;
            for (int i = 0; i < body.Length; i++)
            {
                var mesh = state == 0 ? sound[i] : (state == 1 ? dented : wrecked)[i];
                body[i].sharedMesh = mesh ? mesh : sound[i];
            }
        }

        // ---------------------------------------------------------------- driving
        /// <summary>Roll the wheels and move the body on its springs.</summary>
        /// <param name="metres">Way along the bonnet since the last frame. Negative while reversing.</param>
        /// <param name="wheelAngle">Angle of the front wheels in degrees.</param>
        /// <param name="ahead">Acceleration in metres per second squared.</param>
        /// <param name="side">Sideways acceleration, positive in a right-hand bend.</param>
        /// <param name="share">Speed as a share of the calm top speed.</param>
        /// <param name="step">Seconds on the simulation clock.</param>
        internal void Ride(float metres, float wheelAngle, float ahead, float side, float share, float step)
        {
            if (step <= 0) return;
            travelled += metres;
            spin = Mathf.Repeat(spin + metres / radius * Mathf.Rad2Deg, 360);
            steer = Mathf.Lerp(steer, wheelAngle, 1 - Mathf.Exp(-step * 9));
            wheelTurn = steer * book.boarding.steeringRatio;
            if (steering) steering.localRotation = Quaternion.AngleAxis(wheelTurn, column);
            Springs(ahead, side, step);
            float bump = Mathf.PerlinNoise(travelled * 1.9f, .5f) + .5f * Mathf.PerlinNoise(travelled * 5.3f, 7.5f) - .75f;
            shake = Mathf.Lerp(shake, bump * 2 * model.cobbles * Mathf.Clamp01(share), 1 - Mathf.Exp(-step * 30));
            Settle();
            for (int w = 0; w < wheels.Length; w++)
            {
                // A flat tyre sits lower and flaps once per turn.
                float sag = w == flat ? flatness * (.045f + .012f * Mathf.Sin(spin * Mathf.Deg2Rad * 2) * Mathf.Clamp01(share * 4)) : 0;
                wheels[w].localPosition = hubs[w] + Vector3.down * sag;
                wheels[w].localRotation = Quaternion.Euler(0, w < 2 ? steer : 0, w == flat ? flatness * 3 * Mathf.Sin(spin * Mathf.Deg2Rad) : 0) * Quaternion.Euler(spin, 0, 0);
            }
        }

        private void Springs(float ahead, float side, float step)
        {
            float stiff = model.bounce * Mathf.PI * 2, drag = 2 * model.damping * stiff;
            stiff *= stiff;
            float dive = Mathf.Clamp(-ahead * model.pitch, -5, 5), lean = Mathf.Clamp(side * model.roll, -7, 7);
            int count = Mathf.Clamp(Mathf.CeilToInt(step / Substep), 1, 12);
            float dt = Mathf.Min(step / count, Substep);
            for (int k = 0; k < count; k++)
            {
                pitchPace += (stiff * (dive - pitch) - drag * pitchPace) * dt;
                pitch += pitchPace * dt;
                rollPace += (stiff * (lean - roll) - drag * rollPace) * dt;
                roll += rollPace * dt;
            }
        }

        private void Settle()
        {
            float tilt = flat < 0 ? 0 : flatness * 1.1f;
            float x = pitch + (flat < 0 ? 0 : flat < 2 ? tilt : -tilt), z = roll + (flat < 0 ? 0 : flat % 2 == 0 ? tilt : -tilt);
            var turn = Quaternion.Euler(x, 0, z);
            var centre = Vector3.up * RollCentre;
            chassis.SetLocalPositionAndRotation(centre - turn * centre + Vector3.up * (shake - flatness * .012f), turn);
        }

        /// <summary>Where a bullet from a point meets the body.</summary>
        internal bool Struck(Vector3 from, Vector3 to, out RaycastHit hit) => hull.Raycast(new Ray(from, to - from), out hit, 80);

        /// <summary>One wheel's place on the road.</summary>
        internal Vector3 Contact(int wheel) => transform.TransformPoint(new Vector3(hubs[wheel].x, 0, hubs[wheel].z));

        // ---------------------------------------------------------------- doors, seats and windows
        /// <summary>Middle of a cushion in the space of the chassis.</summary>
        internal Vector3 Cushion(int seat) => chassis.InverseTransformPoint(seats[seat].position);

        /// <summary>Open a door by a share of its full angle. It stays there for this frame.</summary>
        internal void Hold(int door, float share)
        {
            if ((uint)door >= doors.Length) return;
            held[door] = true;
            Swing(door, share);
        }

        private void Swing(int door, float share)
        {
            opened[door] = share;
            doors[door].hinge.localRotation = Quaternion.Euler(0, doors[door].swing * share * book.boarding.doorAngle, 0);
        }

        /// <summary>How far a door is open, 0 to 1.</summary>
        internal float Opened(int door) => (uint)door < opened.Length ? opened[door] : 0;
        internal Vector3 Handle(int door) => doors[door].handle.position;
        internal Vector3 Strap(int door) => doors[door].strap.position;

        /// <summary>Doors nobody holds fall shut, unless people have just run for their lives.</summary>
        internal void Release(float step, bool leaveOpen)
        {
            for (int d = 0; d < doors.Length; d++)
            {
                if (!held[d] && !leaveOpen && opened[d] > 0) Swing(d, Mathf.MoveTowards(opened[d], 0, step * 2.5f));
                held[d] = false;
            }
            SlideWindows(step);
        }

        /// <summary>Wind a window down in this frame because somebody shoots out of it.</summary>
        internal void Lower(int door) => lowered[door] = true;

        private void SlideWindows(float step)
        {
            for (int d = 0; d < doors.Length; d++)
            {
                var glass = doors[d].glass;
                int pane = glass ? Array.IndexOf(panes, glass) : -1;
                if (pane < 0 || broken[pane]) { lowered[d] = false; continue; }
                float down = paneRest[pane].y - glass.localPosition.y;
                float goal = Mathf.MoveTowards(down, lowered[d] ? .43f : 0, step * 1.6f);
                if (goal != down) glass.localPosition = paneRest[pane] + Vector3.down * goal;
                lowered[d] = false;
            }
        }

        /// <summary>Where the wrist of a driving hand is and how the hand is turned: the palm lies on the outside of the rim, the fingers reach round it. The angle runs clockwise from the top.</summary>
        internal Vector3 Rim(float degrees, out Quaternion hand)
        {
            // The hands follow the wheel for a quarter turn and then let it slide through, like a real driver.
            var axis = steering.parent.rotation * column;
            var top = Vector3.Cross(axis, steering.parent.right).normalized;
            if (top.y < 0) top = -top;
            // One side of the column points at the driver, whichever way the model was built.
            var away = Vector3.Dot(axis, transform.forward) > 0 ? axis : -axis;
            var outwards = Quaternion.AngleAxis(degrees + Mathf.Clamp(wheelTurn, -40, 40), axis) * top;
            hand = Quaternion.LookRotation(away, outwards);
            return steering.position + outwards * (rim + .03f) - away * .085f;
        }

        // ---------------------------------------------------------------- lamps
        /// <summary>Switch the lamps. Brake lamps need no headlamps.</summary>
        internal void Lamps(bool on, bool brake)
        {
            int state = (on ? 1 : 0) + (brake ? 2 : 0);
            if (state == lampState) return;
            lampState = state;
            foreach (var lamp in headlamps) lamp.enabled = on;
            foreach (var lens in headLenses) lens.sharedMaterial = on ? headLit : book.lampOff;
            foreach (var lens in tailLenses) lens.sharedMaterial = brake ? book.brakeLamp : on ? tailLit : book.lampOff;
        }

        // ---------------------------------------------------------------- damage
        /// <summary>Show the health of the car.</summary>
        /// <param name="percent">Health, 0 to 100.</param>
        /// <param name="running">Somebody drives, so the tail pipe smokes.</param>
        /// <param name="burning">Flames until the explosion.</param>
        /// <param name="step">Seconds on the simulation clock.</param>
        internal void Show(int percent, bool running, bool burning, float step)
        {
            if (look == 2) return;
            Damage(percent < book.dentPercent ? 1 : 0);
            Run(exhaust, running);
            Run(steam, percent < book.steamPercent && percent >= book.smokePercent && !burning);
            Run(smoke, percent < book.smokePercent || burning);
            Run(flames, burning);
            if (percent < book.flatPercent && flat < 0) flat = Mathf.Abs(name.Length + percent) % 4;
            else if (percent >= book.flatPercent) flat = -1;
            flatness = Mathf.MoveTowards(flatness, flat < 0 ? 0 : 1, step * 1.5f);
        }

        // The camera adapts to the day by a factor of several hundred. A fire follows only a part of the way, so it lights the night and not the noon.
        internal const float FireInDaylight = .6f;

        /// <summary>Light of the flames, in the brightness of the evening.</summary>
        internal void Glow(float power, float time)
        {
            if (!glow) return;
            bool lit = flames.isEmitting || embers.isEmitting;
            if (glow.enabled != lit) glow.enabled = lit;
            if (lit) glow.intensity = Mathf.Pow(power, FireInDaylight) * (flames.isEmitting ? flameLight : emberLight) * (.75f + .25f * Mathf.PerlinNoise(time * 8, 1.7f));
        }

        private static void Run(ParticleSystem effect, bool on)
        {
            if (!effect || effect.isEmitting == on) return;
            if (on) effect.Play(true);
            else effect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>A pane is gone. Returns false when it was broken before.</summary>
        internal bool Break(int pane, out Vector3 at)
        {
            at = panes[pane].position;
            if (broken[pane]) return false;
            var mesh = panes[pane].GetComponentInChildren<MeshRenderer>();
            if (mesh) at = mesh.bounds.center;
            broken[pane] = true;
            panes[pane].gameObject.SetActive(false);
            return true;
        }

        /// <summary>The unbroken pane closest to a point, or -1.</summary>
        internal int Nearest(Vector3 point, float reach)
        {
            int best = -1;
            for (int i = 0; i < panes.Length; i++)
            {
                if (broken[i]) continue;
                float d = (panes[i].position - point).magnitude;
                if (d < reach) { reach = d; best = i; }
            }
            return best;
        }

        /// <summary>Only a black shell is left. The loose parts are hidden, because they fly through the street now.</summary>
        internal void Burst()
        {
            Dress(burnt);
            Damage(2);
            for (int i = 0; i < panes.Length; i++) { broken[i] = true; panes[i].gameObject.SetActive(false); }
            foreach (var part in loose) part.part.gameObject.SetActive(false);
            foreach (var lamp in headlamps) lamp.enabled = false;
            lampState = -1;
            Run(exhaust, false); Run(steam, false); Run(smoke, false); Run(flames, false); Run(embers, true);
            hull.enabled = false;                   // flying parts start inside it
            pitch = 1.5f; roll = -2.2f; pitchPace = rollPace = 0;
            // Without wheels the shell lies on its axles.
            chassis.SetLocalPositionAndRotation(new Vector3(0, -.19f, 0), Quaternion.Euler(1.5f, 0, -2.2f));
        }

        /// <summary>Burned finishes for a part that flies away.</summary>
        internal Material[] Burned(MeshRenderer part) => burnt[Array.IndexOf(renderers, part)];
    }
}
