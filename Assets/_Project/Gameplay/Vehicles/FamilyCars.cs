using Breakwater;
using MafiaSim.Core;
using Rossi.Data;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Shows the cars of the families and the people in them. The simulation decides where a car is, who sits in it and what happens
    /// to it. This view smooths the pose between two ticks, moves the springs, the doors and the bodies, and shows the damage.
    /// </summary>
    public sealed class FamilyCars : MonoBehaviour
    {
        [SerializeField, Tooltip("Largest steering angle of the front wheels in degrees."), Range(10, 45)] private float steeringLimit = 34;
        [SerializeField, Tooltip("Metres a car moves toward the middle of the street to pass an ambient car."), Range(0, 1.6f)] private float passing = 1.35f;
        [Header("Sound"), SerializeField, Tooltip("Loudness of an engine close by."), Range(0, 1)] private float engine = .34f;
        [SerializeField, Tooltip("Loudness of squealing tyres."), Range(0, 1)] private float squeal = .30f;

        private const int Engines = 3;              // engines that can be heard at the same time
        private const float SkidStep = .42f;        // metres between two pieces of a tyre mark
        private const float AimSeconds = 1.4f;      // a gunman stays in the window this long after a shot

        // What the screen shows of one place in the garage.
        private struct Shown
        {
            internal FamilyCar Car;
            internal CarSO Model;
            internal int Kind, Family, Blast;       // which prefab stands here, and the explosion already shown
            internal bool Placed, Wrecked;
            internal Vector3 At;
            internal float Yaw, Pace, Bend, Ahead, Side, Shift, Marked, Screech;
        }

        // What the screen shows of one soldier.
        private struct Rider
        {
            internal int Car, Seat, Shots;
            internal bool Aboard;
            internal float Fear, Lean;
            internal double ShotAt;
            internal Vector3 Start;                 // where the walk to the door ended
            internal Boarding.Place Place;
            internal RidePose Pose;
            internal Vector3 Root;
            internal Quaternion Heading;
        }

        /// <summary>Scripted cars for the review tools. In a game this is null and the simulation is shown.</summary>
        internal sealed class Rehearsal
        {
            internal struct Seat { internal int Car, Index; internal RidePhase Phase; internal float Share; internal Vector3 Door; }
            internal CarRecord[] Cars;
            internal Vector3[] At;
            internal float[] Yaw;
            internal bool[] Flee;
            internal Seat[] Seats;
            internal CarHit[] Hits = new CarHit[64];
            internal int HitCount;
        }

        private LittleItaly city;
        private DistrictSimulation sim;
        private GarageSO book;
        private CarEffects effects;
        private Shown[] shown = System.Array.Empty<Shown>();
        private Rider[] riders;
        private FamilyCar[][] spare;                // cars that were towed away, by model and family, ready for the next owner
        private AudioSource[] engines;
        private AudioSource tyres;
        private Rehearsal script;
        private int hitsSeen, families;

        /// <summary>Scripted cars for review pictures. Null returns to the simulation.</summary>
        internal Rehearsal Script
        {
            get => script;
            set
            {
                script = value;
                Clear();
                if (value != null) shown = new Shown[value.Cars.Length];
                else if (sim?.Cars != null) shown = new Shown[sim.Cars.Length];
                for (int c = 0; c < shown.Length; c++) shown[c].Kind = -1;
            }
        }

        /// <summary>Use another garage than the one of the charter. Only for review tools, before the simulation knows cars.</summary>
        internal void Borrow(GarageSO garage)
        {
            if (book != garage) Furnish(garage);
        }

        // Called from the city's Start.
        internal void Open(LittleItaly director)
        {
            city = director;
            sim = city.Sim;
            families = sim.Families.Length;
            riders = new Rider[sim.Crew.Length];
            for (int i = 0; i < riders.Length; i++) riders[i].Car = -1;
            if (sim.Cars == null || !city.charter.garage) return;
            Furnish(city.charter.garage);
            Script = null;
            hitsSeen = sim.CarHitCount;
        }

        private void Furnish(GarageSO garage)
        {
            book = garage;
            effects = new CarEffects(city, book, transform);
            spare = new FamilyCar[book.models.Length * families][];
            for (int i = 0; i < spare.Length; i++) spare[i] = new FamilyCar[4];
            if (engines != null) return;
            engines = new AudioSource[Engines];
            for (int i = 0; i < Engines; i++) engines[i] = city.Sound.Motor("Engine " + i, Soundstage.Cue.Engine);
            tyres = city.Sound.Motor("Tyres", Soundstage.Cue.Skid);
        }

        // ---------------------------------------------------------------- the simulation, or the script of a review
        private ref readonly CarRecord Record(int c)
        {
            if (script != null) return ref script.Cars[c];
            return ref sim.Cars[c];
        }

        private bool Fleeing(int c) => script != null ? script.Flee[c] : sim.Fleeing(c);
        private int Percent(int c) => Mathf.Clamp(Record(c).Health * 100 / Mathf.Max(1, shown[c].Model.health), 0, 100);

        // The pose between the last two ticks, at the moment that is on screen.
        private void Pose(int c, out Vector3 at, out float yaw)
        {
            if (script != null) { at = script.At[c]; yaw = script.Yaw[c]; return; }
            ref readonly var motion = ref sim.CarMotion(c);
            var view = city.View;
            float share = Mathf.Clamp01(1 - (float)((view.Stamp - view.Shown) / sim.Clock.Step));
            at = Vector3.Lerp(new Vector3(motion.LastLocation.X, 0, motion.LastLocation.Z), new Vector3(motion.Location.X, 0, motion.Location.Z), share);
            float from = Mathf.Atan2(motion.LastFacing.X, motion.LastFacing.Z) * Mathf.Rad2Deg, to = Mathf.Atan2(motion.Facing.X, motion.Facing.Z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(from, to, share);
        }

        // Where a soldier is with a car. Share runs from 0 to 1 while getting in or out.
        private bool Seat(int i, out int car, out int seat, out RidePhase phase, out float share, out Vector3 door)
        {
            if (script != null)
            {
                ref var s = ref script.Seats[i];
                (car, seat, phase, share, door) = (s.Car, s.Index, s.Phase, s.Share, s.Door);
                return car >= 0 && phase != RidePhase.OnFoot;
            }
            car = seat = -1; phase = RidePhase.OnFoot; share = 1; door = default;
            if (sim.Cars == null) return false;
            car = sim.RideOf(i); seat = sim.SeatOf(i); phase = sim.PhaseOf(i);
            var at = sim.Crew[i].Location;
            door = new Vector3(at.X, 0, at.Z);
            if (car < 0 || seat < 0 || phase == RidePhase.OnFoot) return false;
            double now = city.View.Shown / sim.Clock.Step;
            int since = sim.RideSince(i), until = sim.RideUntil(i);
            if (phase == RidePhase.Seated && now >= until) return true;
            // The screen is up to one tick behind, so the last moment of getting in belongs to the first tick of sitting.
            if (phase == RidePhase.Seated) phase = RidePhase.GettingIn;
            share = until > since ? Mathf.Clamp01((float)((now - since) / (until - since))) : 1;
            return true;
        }

        // ---------------------------------------------------------------- before the people are drawn
        /// <summary>Put every car in its place, move wheels and springs, and work out how everybody in and beside a car sits or stands.</summary>
        internal void Place()
        {
            if (book == null || shown.Length == 0) return;
            float step = city.View.SimStep;
            for (int c = 0; c < shown.Length; c++) Drive(c, step);
            for (int i = 0; i < riders.Length; i++) Board(i, step);
            for (int c = 0; c < shown.Length; c++)
                if (shown[c].Car && !shown[c].Wrecked) shown[c].Car.Release(step, Record(c).State == CarState.Burning);
        }

        private void Drive(int c, float step)
        {
            ref var s = ref shown[c];
            ref readonly var record = ref Record(c);
            if (s.Car && (record.Family < 0 || record.Model != s.Kind || record.Family != s.Family)) Tow(ref s);
            if (record.Family < 0) return;
            if (!s.Car) Deliver(ref s, record);
            if (!s.Car) return;
            Pose(c, out var at, out float yaw);
            bool jump = !s.Placed || (at - s.At).sqrMagnitude > 64;
            var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float metres = jump ? 0 : Vector3.Dot(at - s.At, forward), turned = jump ? 0 : Mathf.DeltaAngle(s.Yaw, yaw);
            (s.Placed, s.At, s.Yaw) = (true, at, yaw);
            float slope = Pass(ref s, at, forward, metres);
            s.Car.transform.SetPositionAndRotation(at - Vector3.Cross(Vector3.up, forward) * s.Shift, Quaternion.Euler(0, yaw - slope, 0));
            if (s.Wrecked || step <= 0) return;
            float pace = metres / step, bend = pace * turned * Mathf.Deg2Rad / step;
            // Positions are straight lines between ticks, so speed changes in steps. The filter turns them into a push.
            float soft = 1 - Mathf.Exp(-step * 7);
            s.Ahead = jump ? 0 : Mathf.Clamp((pace - s.Pace) * 7, -9, 9);
            s.Pace = jump ? 0 : Mathf.Lerp(s.Pace, pace, soft);
            s.Bend = Mathf.Lerp(s.Bend, bend, soft);
            s.Side = Mathf.Clamp(s.Bend, -9, 9);
            float steering = Mathf.Abs(metres) > .002f ? Mathf.Atan(s.Car.Wheelbase * turned * Mathf.Deg2Rad / metres) * Mathf.Rad2Deg : s.Car.Steer;
            s.Car.Ride(metres, Mathf.Clamp(steering, -steeringLimit, steeringLimit), s.Ahead, s.Side, Mathf.Abs(s.Pace) / s.Model.speed, step);
            Rub(ref s, c, metres, forward);
        }

        // Ambient cars are unknown to the simulation, so the view goes round them like every service vehicle does.
        private float Pass(ref Shown s, Vector3 at, Vector3 forward, float metres)
        {
            float before = s.Shift, way = Mathf.Abs(metres);
            s.Shift = Mathf.MoveTowards(before, city.traffic && metres > 0 && city.traffic.InFront(at, forward) ? passing : 0, way * .22f);
            return way > .001f ? Mathf.Atan((s.Shift - before) / metres) * Mathf.Rad2Deg : 0;
        }

        // Rubber on the road: under hard braking and in a bend that is taken too fast.
        private void Rub(ref Shown s, int c, float metres, Vector3 forward)
        {
            float grip = Mathf.Max(Mathf.Abs(s.Side), -s.Ahead * Mathf.Sign(s.Pace)), limit = book.squeal * (Fleeing(c) ? .75f : 1);
            bool slides = grip > limit && Mathf.Abs(s.Pace) > 2.5f;
            s.Screech = Mathf.MoveTowards(s.Screech, slides ? Mathf.Clamp01((grip - limit) / 2 + .4f) : 0, city.View.Step * 5);
            s.Marked += Mathf.Abs(metres);
            if (!slides || s.Marked < SkidStep) return;
            s.Marked = 0;
            effects.Skid(s.Car.Contact(2), forward);
            effects.Skid(s.Car.Contact(3), forward);
        }

        // ---------------------------------------------------------------- garage
        private void Deliver(ref Shown s, in CarRecord record)
        {
            if ((uint)record.Model >= book.models.Length) return;
            var model = book.models[record.Model];
            var shelf = spare[record.Model * families + record.Family];
            FamilyCar car = null;
            for (int k = 0; k < shelf.Length && !car; k++) if (shelf[k]) { car = shelf[k]; shelf[k] = null; }
            if (!car)
            {
                var prefab = model.For(record.Family);
                if (!prefab) return;
                car = Instantiate(prefab, transform).GetComponent<FamilyCar>();
                car.Open(model, book);
                city.Watch(car.transform);
            }
            else car.Renew();
            car.gameObject.SetActive(true);
            // A wreck that is already there is shown as a wreck, without a second explosion.
            s = new Shown { Car = car, Model = model, Kind = record.Model, Family = record.Family, Blast = record.BlastTick };
        }

        private void Tow(ref Shown s)
        {
            effects.Mend(s.Car);
            s.Car.gameObject.SetActive(false);
            var shelf = spare[s.Kind * families + s.Family];
            int free = -1;
            for (int k = 0; k < shelf.Length; k++) if (!shelf[k]) free = k;
            if (free >= 0) shelf[free] = s.Car;
            else Destroy(s.Car.gameObject);
            s = new Shown { Kind = -1 };
        }

        private void Clear()
        {
            for (int c = 0; c < shown.Length; c++) if (shown[c].Car) Tow(ref shown[c]);
            shown = System.Array.Empty<Shown>();
            for (int i = 0; riders != null && i < riders.Length; i++) riders[i] = new Rider { Car = -1 };
            hitsSeen = 0;
        }

        // ---------------------------------------------------------------- people
        /// <summary>Whether a soldier is in a car, getting in or getting out.</summary>
        internal bool Aboard(int member) => riders != null && riders[member].Aboard;

        /// <summary>The car somebody is in or beside, or null.</summary>
        internal Transform CarOf(int member) => Aboard(member) ? shown[riders[member].Car].Car.transform : null;

        /// <summary>Street position and body of a soldier in or beside a car.</summary>
        internal bool TryRider(int member, out Vector3 root, out Quaternion heading, out RidePose pose)
        {
            root = default; heading = default; pose = default;
            if (!Aboard(member)) return false;
            (root, heading, pose) = (riders[member].Root, riders[member].Heading, riders[member].Pose);
            return true;
        }

        /// <summary>Hide everybody whose car is hidden, because the camera is in it. Nobody floats above the street without a car.</summary>
        internal void Veil()
        {
            for (int i = 0; riders != null && i < riders.Length; i++) city.Veil(i, CarOf(i));
        }

        private void Board(int i, float step)
        {
            ref var r = ref riders[i];
            bool there = Seat(i, out int car, out int seat, out var phase, out float share, out var door) && car < shown.Length && shown[car].Car && !shown[car].Wrecked && seat < shown[car].Car.Seats;
            if (!there) { r.Aboard = false; r.Car = -1; return; }
            var body = shown[car].Car;
            if (!r.Aboard || r.Car != car || r.Seat != seat)
            {
                r = new Rider { Car = car, Seat = seat, Aboard = true, Start = city.models[i].position, Shots = sim.Fighters[i].Shots, ShotAt = -100 };
                if ((r.Start - door).sqrMagnitude > 4) r.Start = door;
            }
            if (phase != RidePhase.Seated || r.Place.Car == null) r.Place = Way(body, seat, phase == RidePhase.Seated ? body.Chassis.TransformPoint(body.Cushion(seat)) : door);
            bool enters = phase == RidePhase.GettingIn;
            if (phase == RidePhase.Seated) { SitDown(i, ref r, car, step); return; }
            Move(ref r, body, share, enters, !enters && Record(car).State == CarState.Burning, enters ? r.Start : door);
        }

        // The door beside the place where the soldier stands. Normally that is the own one.
        private static Boarding.Place Way(FamilyCar car, int seat, Vector3 stand)
        {
            var own = car.Cushion(seat);
            float side = car.transform.InverseTransformPoint(stand).x < 0 ? -1 : 1;
            var entry = own;
            entry.x = side * Mathf.Abs(own.x);
            int door = seat < 2 ? side < 0 ? 0 : 1 : side > 0 ? 2 : 3;
            return new Boarding.Place { Car = car, Entry = entry, Own = own, Side = side, Door = door, Driver = seat == 0, Rear = seat > 1 };
        }

        private void Move(ref Rider r, FamilyCar car, float share, bool enters, bool hurry, Vector3 street)
        {
            var poses = book.boarding;
            float edge = poses.blend, stop = hurry ? poses.hurryStop : 0;
            // Beside the car the body still walks with its clip. The rest of the time belongs to the key poses.
            float walk = enters ? 1 - Mathf.Clamp01(share / edge) : Mathf.Clamp01((share - 1 + edge) / edge);
            float part = enters ? Mathf.Clamp01((share - edge) / (1 - edge)) : 1 - Mathf.Clamp01(share / (1 - edge));
            float time = Mathf.Lerp(stop, 1, part);
            car.Hold(r.Place.Door, hurry ? 1 : Boarding.DoorAt(poses, r.Place.Door, time));
            r.Pose = Boarding.Enter(poses, r.Place, time);
            Boarding.ToStreet(car.Chassis, ref r.Pose);
            Stand(ref r, car);
            if (walk <= 0) return;
            street.y = r.Root.y;
            r.Root = Vector3.Lerp(r.Root, street, walk);
            r.Pose.Weight = 1 - Mathf.SmoothStep(0, 1, walk * 1.6f);
        }

        private void SitDown(int i, ref Rider r, int car, float step)
        {
            var poses = book.boarding;
            var body = shown[car].Car;
            ref var gun = ref sim.Fighters[i];
            if (gun.Shots != r.Shots) { r.Shots = gun.Shots; r.ShotAt = city.View.Shown; }
            bool shoots = r.Seat > 0 && city.View.Shown - r.ShotAt < AimSeconds;
            r.Fear = Mathf.MoveTowards(r.Fear, Fleeing(car) && !shoots ? 1 : 0, step * 2.2f);
            r.Lean = Mathf.MoveTowards(r.Lean, shoots ? 1 : 0, step * 5);
            r.Pose = Boarding.Sit(poses, r.Place, r.Seat == 0 ? poses.driver : poses.passenger);
            // The driver has to see the road, so only the passengers go down.
            float fear = Mathf.SmoothStep(0, 1, r.Fear) * (r.Seat == 0 ? .3f : 1);
            if (fear > 0)
            {
                var ducked = Boarding.Sit(poses, r.Place, poses.ducked);
                if (r.Seat == 0) (ducked.LeftHand, ducked.RightHand) = (r.Pose.LeftHand, r.Pose.RightHand);
                r.Pose = Boarding.Mix(r.Pose, ducked, fear);
            }
            if (r.Lean > 0)
            {
                var target = body.Chassis.InverseTransformPoint(new Vector3(gun.Aim.X, 1.2f, gun.Aim.Z));
                Boarding.LeanOut(poses, r.Place, Mathf.SmoothStep(0, 1, r.Lean), target, ref r.Pose);
                body.Lower(r.Seat);
            }
            Boarding.ToStreet(body.Chassis, ref r.Pose);
            Stand(ref r, body);
        }

        // The model stands on the ground below the body. Rings, pins and clicks use that place.
        private static void Stand(ref Rider r, FamilyCar car)
        {
            var at = r.Pose.Body;
            at.y = LittleItaly.Pavement(at.x, at.z) * Mathf.InverseLerp(.75f, 1.1f, Mathf.Abs(car.Chassis.InverseTransformPoint(at).x));
            r.Root = at;
            var ahead = r.Pose.Soles * Vector3.forward;
            ahead.y = 0;
            r.Heading = Quaternion.LookRotation(ahead);
        }

        // ---------------------------------------------------------------- after the people are drawn
        /// <summary>Lamps, damage, fire, explosions and sound.</summary>
        internal void Draw(float dt, bool dusk)
        {
            if (book == null || shown.Length == 0) return;
            for (int c = 0; c < shown.Length; c++) if (shown[c].Car) Show(c, dusk);
            Bullets();
            effects.Draw(dt);
            Listen(Time.unscaledDeltaTime);
        }

        private void Show(int c, bool dusk)
        {
            ref var s = ref shown[c];
            ref readonly var record = ref Record(c);
            s.Car.Glow(city.LampPower, Time.time);
            if (record.State == CarState.Wreck)
            {
                if (s.Wrecked) return;
                s.Wrecked = true;
                if (record.BlastTick != s.Blast) effects.Explode(s.Car, s.Model, s.Car.transform.forward * s.Pace);
                else s.Car.Burst();
                s.Blast = record.BlastTick;
                return;
            }
            bool running = record.State is CarState.Driving or CarState.Boarding || record.State == CarState.Leaving && record.Driver >= 0;
            s.Car.Lamps(running && dusk, running && (s.Ahead < -.8f && s.Pace > .3f || Mathf.Abs(s.Pace) < .1f));
            s.Car.Show(Percent(c), running, record.State == CarState.Burning, city.View.SimStep);
        }

        private void Bullets()
        {
            int count = script != null ? script.HitCount : sim.CarHitCount;
            var ring = script != null ? script.Hits : sim.CarHits;
            hitsSeen = Mathf.Max(hitsSeen, count - ring.Length);
            for (; hitsSeen < count; hitsSeen++) Bullet(ring[hitsSeen % ring.Length]);
        }

        private void Bullet(in CarHit hit)
        {
            if ((uint)hit.Car >= shown.Length || !shown[hit.Car].Car || shown[hit.Car].Wrecked) return;
            var car = shown[hit.Car].Car;
            var from = new Vector3(hit.From.X, 1.4f, hit.From.Z);
            var to = car.Chassis.TransformPoint(new Vector3(0, Random.Range(.6f, 1.45f), Random.Range(-.4f, .4f) * car.Length));
            if (!car.Struck(from, to, out var point)) return;
            effects.Hit(car, point.point, point.normal);
            if (Random.Range(0, 100) >= book.glassPercent) return;
            int pane = car.Nearest(point.point, 1.3f);
            if (pane >= 0) effects.Shatter(car, pane);
        }

        // ---------------------------------------------------------------- traffic and sound
        /// <summary>Report the cars as obstacles and claim the road ahead of them, like the trucks and the police do.</summary>
        internal void Announce(RoadUsers users)
        {
            for (int c = 0; c < shown.Length; c++)
            {
                if (!shown[c].Car) continue;
                var body = shown[c].Car.transform;
                users.Add(body.position, shown[c].Car.Length * .5f);
                if (shown[c].Pace < 1.5f) continue;
                if (city.traffic) city.traffic.Meet(body.position, body.forward);
                float reach = Fleeing(c) ? 16 : 9;
                for (float ahead = 4; ahead <= reach; ahead += 4) users.Claim(body.position + body.forward * ahead, body.forward, 1.2f);
            }
        }

        // The nearest running cars get the few engine voices.
        private void Listen(float dt)
        {
            var ear = city.lens.transform.position;
            bool time = sim.Clock.Speed > 0;
            float after = -1;
            for (int k = 0; k < Engines; k++)
            {
                int pick = -1;
                float best = 70 * 70;
                for (int c = 0; c < shown.Length; c++)
                {
                    if (!shown[c].Car || shown[c].Wrecked || Record(c).State is not (CarState.Driving or CarState.Boarding)) continue;
                    float d = (shown[c].At - ear).sqrMagnitude + c * .001f;
                    if (d > after && d < best) { best = d; pick = c; }
                }
                float share = pick < 0 ? 0 : Mathf.Abs(shown[pick].Pace) / shown[pick].Model.speed;
                city.Sound.Drone(engines[k], pick < 0 ? engines[k].transform.position : shown[pick].At + Vector3.up, pick >= 0 && time ? engine * (.45f + .55f * Mathf.Clamp01(share)) : 0,
                    pick < 0 ? 1 : shown[pick].Model.voice * (.62f + .62f * share), dt);
                after = pick < 0 ? float.MaxValue : best;
            }
            int loudest = 0;
            for (int c = 1; c < shown.Length; c++) if (shown[c].Screech > shown[loudest].Screech) loudest = c;
            float cry = time ? shown[loudest].Screech : 0;
            city.Sound.Drone(tyres, shown[loudest].At, squeal * cry, .9f + .2f * cry, dt);
        }
    }
}
