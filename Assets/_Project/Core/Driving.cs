using System;

namespace MafiaSim.Core
{
    /// <summary>Where a truck, the patrol car or the ambulance is on the road, for the street view.</summary>
    public struct Motion
    {
        /// <summary>Middle of the vehicle and the direction of its bonnet, now and one tick earlier.</summary>
        public Point Location, Facing, LastLocation, LastFacing;
        /// <summary>Metres per second.</summary>
        public float Speed;
        /// <summary>Standing at the end of a trip or held up by a robber. Others drive round it.</summary>
        public bool Parked;
        /// <summary>The siren is on. Other drivers make room.</summary>
        public bool Siren;

        internal StreetPath Path, Spare;
        internal Point Goal;
        internal bool Planned;
        internal int Part, Gate, Blocked, Ghost;
        internal float Along, Swerve, Slope;
    }

    /// <summary>
    /// Real driving on the street grid: right-hand lanes, round corners, traffic lights, and cars that stop for each other.
    /// Without a street plan (the first prototype street and the small tests) vehicles use the old straight line.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float Creep = .5f;            // metres per second of the last centimetres
        private const float Probe = 2.5f;           // metres between two looks ahead
        private const float Queue = 1.6f;           // metres kept behind the car in front
        private const float SirenReach = 32;        // metres at which drivers notice a siren
        private const float MostSwerve = 2.4f;      // farther left is the pavement of the other side

        /// <summary>The street grid, or null.</summary>
        public StreetPlan Streets { get; private set; }
        /// <summary>One entry per truck, then the patrol car, then the ambulance. Null without a street grid.</summary>
        public Motion[] Motions { get; private set; }

        private StreetPlanner planner;

        /// <summary>Open the street grid. Call once, after the street services are switched on and before the first tick.</summary>
        public void EnableStreets(StreetPlan plan)
        {
            if (Streets != null || Clock.Ticks > 0) throw new InvalidOperationException("The street grid opens once, before the evening begins.");
            plan.Validate();
            Streets = plan;
            planner = new StreetPlanner(plan);
            Motions = new Motion[Trucks.Length + 2];
            OpenFreight();
            if (Emergency == null) return;
            int precinct = Find(Site.Precinct);
            // Without a precinct the patrol car waits across the street from the hospital.
            Garage(ref Patrol, PatrolCar, precinct >= 0 ? precinct : Find(Site.Hospital), precinct < 0);
            Garage(ref Ambulance, AmbulanceCar, Find(Site.Hospital), false);
        }

        /// <summary>Entry of the patrol car and of the ambulance in <see cref="Motions"/>.</summary>
        public int PatrolCar => Trucks.Length;
        /// <inheritdoc cref="PatrolCar"/>
        public int AmbulanceCar => Trucks.Length + 1;

        // The two service cars have different garages, so the garage tells which car this is.
        private int VehicleOf(in ServiceCar car) => car.Garage.Distance(Ambulance.Garage) < .01f ? AmbulanceCar : PatrolCar;

        private void Garage(ref ServiceCar car, int vehicle, int site, bool across)
        {
            var door = Catalog[site].Door;
            var stop = planner.Beside(door, across, Streets.Kerb);
            stop.Along = StreetPlanner.AlongX(stop.Way) ? door.X : door.Z;
            Park(vehicle, stop);
            car.Location = car.Garage = Motions[vehicle].Location;
        }

        private void Park(int vehicle, in KerbStop stop)
        {
            ref var motion = ref Motions[vehicle];
            motion.Path = new StreetPath();
            motion.Spare = new StreetPath();
            motion.Location = motion.LastLocation = motion.Goal = planner.Place(stop);
            motion.Facing = motion.LastFacing = StreetPlanner.Vector(stop.Way);
            motion.Path.Stand(motion.Location, motion.Facing);
            motion.Parked = true;
        }

        // ---------------------------------------------------------------- traffic lights
        private double LightCycle => 2 * (Streets.Green + Streets.Pause);
        /// <summary>Seconds since the avenues last turned green. Every traffic light of the district follows this clock.</summary>
        public double LightClock => Streets == null ? 0 : Clock.Seconds % LightCycle;

        /// <summary>Whether traffic may enter a crossing, along X or along Z.</summary>
        public bool Green(bool alongX)
        {
            if (Streets == null) return true;
            double start = alongX ? Streets.Green + Streets.Pause : 0, now = LightClock;
            return now >= start && now < start + Streets.Green;
        }

        /// <summary>Whether enough green is left to walk across.</summary>
        public bool SafeToCross(bool alongX)
        {
            if (Streets == null) return true;
            double start = alongX ? Streets.Green + Streets.Pause : 0, now = LightClock;
            return now >= start && now < start + Streets.Green * .45;
        }

        // ---------------------------------------------------------------- trips
        // Used by the patrol car and for every drive back to a garage. Returns true once the car stands at the goal.
        private bool DriveThere(ref ServiceCar car, Point goal, float speed)
        {
            int vehicle = VehicleOf(car);
            ref var motion = ref Motions[vehicle];
            bool home = goal.Distance(car.Garage) < .01f;
            if (!motion.Planned || motion.Goal.Distance(goal) > .05f)
            {
                var stop = planner.Beside(goal, false, home ? Streets.Kerb : Streets.Lane);
                if (home) stop.Along = StreetPlanner.AlongX(stop.Way) ? goal.X : goal.Z;
                else KeepClear(vehicle, ref stop);
                Span<KerbStop> stops = stackalloc KerbStop[] { stop };
                Depart(vehicle, goal, stops);
            }
            motion.Siren = car.State == CallState.Responding;
            bool there = Move(vehicle, speed, false, float.MaxValue);
            car.Location = motion.Location;
            return there || !home && Stuck(motion);
        }

        private void Depart(int vehicle, Point goal, ReadOnlySpan<KerbStop> stops)
        {
            ref var motion = ref Motions[vehicle];
            planner.Plan(motion.Spare, motion.Path, motion.Along, motion.Speed, stops);
            (motion.Path, motion.Spare) = (motion.Spare, motion.Path);
            Start(ref motion, goal);
        }

        private static void Start(ref Motion motion, Point goal)
        {
            motion.Along = 0;
            motion.Part = motion.Gate = motion.Blocked = 0;
            motion.Goal = goal;
            motion.Planned = true;
            motion.Parked = false;
        }

        // Somebody stands where the car wanted to stop. A few metres more on foot are no problem.
        private bool Stuck(in Motion motion) => motion.Blocked > Rules.Frequency * 2 && motion.Path.Length - motion.Along < 16;

        // Stop behind a parked truck instead of inside it.
        private void KeepClear(int vehicle, ref KerbStop stop)
        {
            int sign = StreetPlanner.Sign(stop.Way);
            float spacing = Streets.HalfLength * 2 + 3;
            for (int pass = 0; pass < 3; pass++)
                for (int o = 0; o < Motions.Length; o++)
                {
                    if (o == vehicle || Motions[o].Path == null || !Motions[o].Parked) continue;
                    var at = planner.Place(stop);
                    float dx = Motions[o].Location.X - at.X, dz = Motions[o].Location.Z - at.Z;
                    var way = StreetPlanner.Vector(stop.Way);
                    if (Math.Abs(dx * way.Z - dz * way.X) > Streets.Clearance * .8f || Math.Abs(dx * way.X + dz * way.Z) > spacing - .1f) continue;
                    stop.Along = (StreetPlanner.AlongX(stop.Way) ? Motions[o].Location.X : Motions[o].Location.Z) - sign * spacing;
                }
            planner.Straighten(ref stop);
        }

        // ---------------------------------------------------------------- one tick behind the wheel
        // Drive along the planned path. Returns true when the vehicle stands at its end.
        private bool Move(int vehicle, float cruise, bool halted, float room)
        {
            ref var motion = ref Motions[vehicle];
            var path = motion.Path;
            motion.LastLocation = motion.Location;
            motion.LastFacing = motion.Facing;
            float left = path.Length - motion.Along, step = Clock.Step;
            if (left <= .002f)
            {
                motion.Speed = 0;
                motion.Parked = true;
                return true;
            }
            float haste = motion.Siren ? Streets.Haste : 1, brake = Streets.Brake * haste;
            if (!motion.Siren && SirenNear(motion.Location)) cruise *= .45f;
            float want = halted ? 0 : Math.Min(Math.Min(cruise, Curves(ref motion, cruise, brake, haste)), Math.Max(Creep, Pace(left, brake)));
            float wish = 0;
            want = Math.Min(want, Pace(room, brake));
            want = Math.Min(want, Lights(ref motion, brake));
            float gap = halted ? float.MaxValue : Look(vehicle, cruise, brake, ref wish);
            if (motion.Ghost > 0) motion.Ghost--;
            else want = Math.Min(want, Pace(gap, brake));
            // A robber in front of the radiator is worth full brakes.
            float change = (want > motion.Speed ? Streets.Pull * haste : brake * (halted ? 4 : 1.8f)) * step;
            motion.Speed = want > motion.Speed ? Math.Min(want, motion.Speed + change) : Math.Max(want, motion.Speed - change);
            motion.Parked = halted && motion.Speed < .1f;
            motion.Blocked = motion.Speed < .1f && gap < 2 && !halted ? motion.Blocked + 1 : 0;
            if (motion.Blocked > Rules.Frequency * 9) { motion.Blocked = 0; motion.Ghost = Rules.Frequency * 4; }       // somebody has to go first
            Advance(ref motion, Math.Min(left, motion.Speed * step), left, wish);
            return false;
        }

        // Highest speed from which the driver can still stop within these metres.
        private static float Pace(float metres, float brake) => metres <= 0 ? 0 : metres > 1000 ? float.MaxValue : (float)Math.Sqrt(2 * brake * metres);

        private void Advance(ref Motion motion, float metres, float left, float wish)
        {
            motion.Along += metres;
            motion.Path.Pose(motion.Along, ref motion.Part, out var at, out var way);
            if (metres > 0)
            {
                // The wheel turns gradually, so a lane change is a smooth curve and ends in line with the street.
                if (left < 8) wish = 0;
                float slope = Math.Max(-.3f, Math.Min(.3f, (wish - motion.Swerve) * .3f)), turn = .1f * metres;
                motion.Slope += Math.Max(-turn, Math.Min(turn, slope - motion.Slope));
                motion.Swerve += motion.Slope * metres;
            }
            motion.Location = new Point(at.X + way.Z * motion.Swerve, at.Z - way.X * motion.Swerve);
            float length = (float)Math.Sqrt(1 + motion.Slope * motion.Slope);
            motion.Facing = new Point((way.X + way.Z * motion.Slope) / length, (way.Z - way.X * motion.Slope) / length);
        }

        // Slow down before a corner, not inside it.
        private float Curves(ref Motion motion, float cruise, float brake, float haste)
        {
            var path = motion.Path;
            float want = float.MaxValue, sight = cruise * cruise / (2 * brake) + 2;
            for (int p = path.Find(motion.Along, motion.Part); p < path.Count; p++)
            {
                ref var part = ref path.Parts[p];
                float ahead = Math.Max(0, part.Start - motion.Along);
                if (ahead > sight) break;
                if (part.Curve == 0) continue;
                float corner = Streets.Grip * haste / Math.Abs(part.Curve);
                want = Math.Min(want, (float)Math.Sqrt(corner + 2 * brake * ahead));
            }
            return want;
        }

        private float Lights(ref Motion motion, float brake)
        {
            var path = motion.Path;
            while (motion.Gate < path.GateCount && path.Gates[motion.Gate] < motion.Along - .1f) motion.Gate++;
            if (motion.Siren || motion.Gate >= path.GateCount || Green(path.GateAlongX[motion.Gate])) return float.MaxValue;
            float ahead = path.Gates[motion.Gate] - motion.Along;
            // Too late to stop: drive on while the crossing clears.
            return motion.Speed * motion.Speed / (2 * brake * 1.7f) > ahead + .2f ? float.MaxValue : Pace(ahead, brake);
        }

        private bool SirenNear(Point at)
        {
            for (int o = 0; o < Motions.Length; o++)
                if (Motions[o].Siren && Motions[o].Speed > 1 && Motions[o].Location.Distance(at) < SirenReach) return true;
            return false;
        }

        // ---------------------------------------------------------------- other road users
        // Free metres in front of the bumper. Wish is the side step that leads round parked vehicles and people on the ground.
        private float Look(int vehicle, float cruise, float brake, ref float wish)
        {
            ref var motion = ref Motions[vehicle];
            float sight = Math.Max(15, motion.Speed * motion.Speed / (2 * brake) + 10), gap = float.MaxValue;
            if (!motion.Siren && SirenNear(motion.Location)) wish = .45f;       // towards the kerb
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || other.Location.Distance(motion.Location) > sight + 6) continue;
                if (!Ahead(motion, other.Location, sight, out float metres, out float lateral, out var way)) continue;
                float facing = way.X * other.Facing.X + way.Z * other.Facing.Z;
                float half = Math.Abs(facing) > .6f ? Streets.HalfLength : 1.2f;
                bool slow = other.Parked || motion.Siren && facing > .6f && other.Speed < cruise * .8f;
                if (slow && lateral - Streets.Clearance < 0 && lateral - Streets.Clearance > -MostSwerve) wish = Math.Min(wish, lateral - Streets.Clearance);
                // With the side step there may be enough room already.
                float planned = slow ? Math.Min(wish, 0) : motion.Swerve;
                if (metres <= .5f || Math.Abs(lateral - planned) > Streets.Clearance - .15f && metres > Math.Abs(planned - motion.Swerve) * 2.5f + 2) continue;
                if (Math.Abs(lateral - planned) > Streets.Clearance - .15f && Math.Abs(lateral - motion.Swerve) > Streets.Clearance - .25f) continue;
                bool first = motion.Siren != other.Siren ? motion.Siren : vehicle < o;
                if (!other.Parked && facing < .6f && first) continue;           // the other driver waits
                float follow = facing > .6f ? other.Speed * other.Speed / (2 * brake) : 0;
                gap = Math.Min(gap, metres - half - Streets.HalfLength - Queue + follow);
            }
            AvoidBodies(motion, sight, ref wish);
            return gap;
        }

        // Where something lies along the own path: metres ahead and metres to the right of it.
        private bool Ahead(in Motion motion, Point thing, float sight, out float metres, out float lateral, out Point way)
        {
            int part = motion.Part;
            for (float s = 0; s <= sight; s += Probe)
            {
                motion.Path.Pose(Math.Min(motion.Path.Length, motion.Along + s), ref part, out var at, out way);
                float dx = thing.X - at.X, dz = thing.Z - at.Z, along = dx * way.X + dz * way.Z;
                lateral = dx * way.Z - dz * way.X;
                metres = s + along;
                if (along > Probe * .55f || Math.Abs(lateral) > 6) continue;
                // Vehicles beside or just behind still matter: nobody cuts in before he has passed.
                return s > 0 || along > -Streets.HalfLength * 2.2f;
            }
            metres = lateral = 0;
            way = default;
            return false;
        }

        // Nobody drives over a person on the roadway.
        private void AvoidBodies(in Motion motion, float sight, ref float wish)
        {
            const float Room = 1.7f;
            for (int i = 0; i < Casualties.Length; i++)
            {
                ref var body = ref Casualties[i];
                if (body.Stage is not (CasualtyStage.Lying or CasualtyStage.Loading) || body.Where.Distance(motion.Location) > sight) continue;
                if (!Ahead(motion, body.Where, sight, out _, out float lateral, out _) || Math.Abs(lateral - wish) > Room) continue;
                float left = lateral - Room, right = lateral + Room;
                wish = right < .8f ? right : Math.Max(-MostSwerve, left);
            }
        }
    }
}
