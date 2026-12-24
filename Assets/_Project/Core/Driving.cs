using System;

namespace MafiaSim.Core
{
    /// <summary>Where a truck, the patrol car or the ambulance is on the road, for the street view.</summary>
    public struct Motion
    {
        /// <summary>Middle of the vehicle and the direction of its bonnet, now and one tick earlier.</summary>
        public Point Location, Facing, LastLocation, LastFacing;
        /// <summary>Metres per second. Negative while the driver backs up.</summary>
        public float Speed;
        /// <summary>Standing at the end of a trip or held up by a robber. Others drive round it.</summary>
        public bool Parked;
        /// <summary>The siren is on. Other drivers make room.</summary>
        public bool Siren;

        internal StreetPath Path, Spare;
        internal Point Goal;
        internal bool Planned;
        internal int Part, Gate;                // part of the path, and the next crossing on it
        internal int Held;                      // crossing reserved for this vehicle plus one, or zero
        internal int Blocked, Still;            // ticks held up by somebody, and ticks without moving at all
        internal float Along, Swerve, Slope, Wish;
        internal int Behind;                    // vehicle the driver waits behind, or -1

        internal int Courtesy, Gave;            // the driver backed up and lets the others go first until this tick, and gives way again only after the second one
        internal int Squeezed;                  // tick of the last squeeze
        internal int Late, Ghost;               // ticks of trouble since the last four metres of progress, and ticks left of the very last way out
        internal Point LateAt;                  // place where that began. A new plan or a few metres back and forth do not count as progress
        internal float Freed;                   // metres since the last standstill
        internal float Backing;                 // metres the driver still wants to back up
        internal float Pull, Brake, Grip;       // zero means the values of the street plan
        internal float Fear;                    // 0 calm, 1 fleeing: how much of the extra haste is used
        internal float Flight, Nerves;          // extra haste of a fleeing driver, and metres of weaving
    }

    /// <summary>
    /// Real driving on the street grid: right-hand lanes, round corners, traffic lights, and cars that stop for each other.
    /// Without a street plan (the first prototype street and the small tests) vehicles use the old straight line.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float Creep = .5f;            // metres per second of the last centimetres
        private const float Queue = 1.6f;           // metres kept behind the car in front
        private const float SirenReach = 32;        // metres at which drivers notice a siren

        /// <summary>The street grid, or null.</summary>
        public StreetPlan Streets { get; private set; }
        /// <summary>One entry per truck, then the patrol car, the ambulance and every place for a family car. Null without a street grid.</summary>
        public Motion[] Motions { get; private set; }

        private StreetPlanner planner;

        /// <summary>Open the street grid. Call once, after the street services are switched on and before the first tick.</summary>
        public void EnableStreets(StreetPlan plan)
        {
            if (Streets != null || Clock.Ticks > 0) throw new InvalidOperationException("The street grid opens once, before the evening begins.");
            plan.Validate();
            Streets = plan;
            planner = new StreetPlanner(plan);
            Motions = new Motion[Trucks.Length + 2 + (Cars?.Length ?? 0)];
            OpenRoad();
            OpenFreight();
            OpenServices();
            if (Cars != null) OpenGarages();
        }

        private void OpenServices()
        {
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
            motion.Along = motion.Speed = motion.Swerve = motion.Slope = motion.Wish = motion.Backing = 0;
            motion.Part = motion.Held = 0;
            motion.Planned = false;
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
            if (!motion.Planned || motion.Goal.Distance(goal) > .05f || !home && Spoiled(vehicle))
            {
                var stop = planner.Beside(goal, false, home ? Streets.Kerb : Streets.Berth);
                if (home) stop.Along = StreetPlanner.AlongX(stop.Way) ? goal.X : goal.Z;
                else KeepClear(vehicle, ref stop);
                Span<KerbStop> stops = stackalloc KerbStop[] { stop };
                Depart(vehicle, goal, stops);
            }
            motion.Siren = car.State == CallState.Responding;
            bool there = Move(vehicle, speed, false, float.MaxValue);
            car.Location = motion.Location;
            if (!there && !home && Stuck(motion)) there = Halt(ref motion);
            return there;
        }

        private int Depart(int vehicle, Point goal, ReadOnlySpan<KerbStop> stops)
        {
            ref var motion = ref Motions[vehicle];
            bool giveUp = PullingInto(vehicle);
            int pick = planner.Plan(motion.Spare, motion.Path, motion.Along, motion.Speed, stops, giveUp);
            (motion.Path, motion.Spare) = (motion.Spare, motion.Path);
            if (giveUp)
            {
                // The new line runs along the street. The car stands askew to it, exactly as it stood before.
                int part = 0;
                motion.Path.Pose(0, ref part, out _, out var way);
                float cos = motion.Facing.X * way.X + motion.Facing.Z * way.Z, sin = motion.Facing.X * way.Z - motion.Facing.Z * way.X;
                motion.Slope = sin / Math.Max(.5f, cos);
            }
            Start(ref motion, goal);
            return pick;
        }

        // On the last metres to a kerb place that somebody else has taken.
        private bool PullingInto(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            var path = motion.Path;
            if (path.Count == 0 || path.Length - motion.Along < .5f || motion.Along < 0) return false;
            for (int p = path.Find(motion.Along, 0); p < path.Count; p++) if (path.Parts[p].Lane) return false;
            int part = 0;
            path.Pose(path.Length, ref part, out var at, out var way);
            return Taken(vehicle, at, way);
        }

        private static void Start(ref Motion motion, Point goal)
        {
            motion.Along = motion.Backing = 0;
            motion.Part = motion.Gate = 0;
            // Whoever plans again in the middle of a jam still stands in it.
            if (motion.Parked || motion.Speed > .1f) motion.Blocked = 0;
            motion.Goal = goal;
            motion.Planned = true;
            motion.Parked = false;
        }

        // Somebody stands where the car wanted to stop. A few metres more on foot are no problem.
        private bool Stuck(in Motion motion) => motion.Blocked > Rules.Frequency * 2 && motion.Path.Length - motion.Along < 16 && !OnCrossing(motion.Location) && !(motion.Ghost > 0 && Inside(motion));

        // Nobody leaves a car in the middle of a crossing.
        private bool OnCrossing(Point at) =>
            Math.Abs(at.X - (float)Math.Round(at.X / Streets.PitchX) * Streets.PitchX) < Streets.StopLine && Math.Abs(at.Z - (float)Math.Round(at.Z / Streets.PitchZ) * Streets.PitchZ) < Streets.StopLine;

        // The rest of the way is done on foot. Others drive round the car from now on.
        private static bool Halt(ref Motion motion)
        {
            motion.Speed = 0;
            motion.LastLocation = motion.Location;
            motion.LastFacing = motion.Facing;
            return motion.Parked = true;
        }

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
            // Between a parked car and the crossing there may be no room left. Then the car stays in the lane beside it.
            if (Taken(vehicle, planner.Place(stop), StreetPlanner.Vector(stop.Way))) stop.Side = Streets.Lane;
        }

        // Somebody has parked where this trip was going to end. Asked once a second.
        private bool Spoiled(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            if ((Clock.Ticks + vehicle) % Rules.Frequency != 0 || motion.Path.Length - motion.Along > 60) return false;
            int part = motion.Part;
            motion.Path.Pose(motion.Path.Length, ref part, out var at, out var way);
            return at.Distance(motion.Location) > 1 && Taken(vehicle, at, way);
        }

        private bool Taken(int vehicle, Point at, Point way)
        {
            for (int o = 0; o < Motions.Length; o++)
                if (o != vehicle && Motions[o].Path != null && Motions[o].Parked && Overlap(at, way, Motions[o], .1f)) return true;
            return false;
        }

        // ---------------------------------------------------------------- one tick behind the wheel
        private float HasteOf(in Motion motion) => motion.Siren ? Streets.Haste : 1 + Math.Max(0, motion.Flight - 1) * motion.Fear;
        private float BrakeOf(in Motion motion) => (motion.Brake > 0 ? motion.Brake : Streets.Brake) * HasteOf(motion);
        // Red lights and slow cars in front stop nobody with a siren or with bullets in the boot.
        private static bool Rushing(in Motion motion) => motion.Siren || motion.Fear > .5f;

        // Drive along the planned path. Returns true when the vehicle stands at its end.
        private bool Move(int vehicle, float cruise, bool halted, float room)
        {
            ref var motion = ref Motions[vehicle];
            motion.LastLocation = motion.Location;
            motion.LastFacing = motion.Facing;
            float left = motion.Path.Length - motion.Along;
            if (left <= .002f)
            {
                motion.Speed = 0;
                motion.Held = 0;
                return motion.Parked = true;
            }
            WatchRoad();
            motion.Still = Math.Abs(motion.Speed) < .05f ? motion.Still + 1 : 0;
            if (halted) motion.Backing = 0;
            if (motion.Backing > 0) { BackUp(vehicle); return false; }
            float haste = HasteOf(motion), brake = BrakeOf(motion), wish = 0;
            if (!motion.Siren && SirenNear(motion.Location)) cruise *= .45f;
            float want = halted ? 0 : Math.Min(Math.Min(cruise, Curves(ref motion, cruise, brake, haste)), Math.Max(Creep, Pace(left, brake)));
            want = Math.Min(want, Pace(room, brake));
            // Whoever still waits at the kerb does not claim the crossing.
            if (!halted && Yields(vehicle)) want = motion.Held = 0;
            else want = Math.Min(want, Crossing(vehicle, brake));
            float gap = halted ? float.MaxValue : Look(vehicle, cruise, brake, out wish);
            want = Math.Min(want, Pace(gap, brake));
            if (Clock.Ticks < motion.Courtesy) want = 0;
            if (!halted && wish < -1 && !Rushing(motion)) want = Math.Min(want, Careful);
            if (Trails(vehicle)) want = Math.Min(want, motion.Speed > 1 ? 1 : 0);
            // A robber in front of the radiator is worth full brakes.
            float change = (want > motion.Speed ? (motion.Pull > 0 ? motion.Pull : Streets.Pull) * haste : brake * (halted ? 4 : 1.8f)) * Clock.Step;
            motion.Speed = want > motion.Speed ? Math.Min(want, motion.Speed + change) : Math.Max(want, motion.Speed - change);
            bool free = RollOn(vehicle, Math.Min(left, motion.Speed * Clock.Step), left, wish);
            if (!free && struckCar >= 0) motion.Behind = struckCar;
            motion.Parked = halted && motion.Speed < .1f;
            // A few centimetres forward do not end a hold-up.
            motion.Freed = motion.Speed < .1f ? 0 : motion.Freed + motion.Speed * Clock.Step;
            if (halted || motion.Freed > 1 || motion.Speed < .1f && gap > .5f && free) motion.Blocked = 0;
            else if (motion.Blocked > 0 || motion.Speed < .1f) motion.Blocked++;
            if (motion.Location.Distance(motion.LateAt) > 7) { motion.LateAt = motion.Location; motion.Late = 0; }
            if (InTrouble(vehicle)) motion.Late++;
            Unknot(vehicle);
            Squeeze(ref motion);
            if (motion.Blocked > 0 && motion.Speed < .1f) Untangle(vehicle, !free);
            return false;
        }

        // Highest speed from which the driver can still stop within these metres.
        private static float Pace(float metres, float brake) => metres <= 0 ? 0 : metres > 1000 ? float.MaxValue : (float)Math.Sqrt(2 * brake * metres);

        private void Advance(ref Motion motion, float metres, float left, float wish, bool wheelStill = false)
        {
            motion.Along += metres;
            motion.Path.Pose(motion.Along, ref motion.Part, out var at, out var way);
            // The wheel turns gradually, so a lane change is a smooth curve and ends in line with the street.
            if (wheelStill) motion.Swerve += motion.Slope * metres;
            else if (metres > 0) Steer(ref motion.Swerve, ref motion.Slope, metres, left < Straighten(wish) ? 0 : wish, Tight(motion));
            Place(at, way, motion.Swerve, motion.Slope, out motion.Location, out motion.Facing);
        }

        // Metres before the end of a trip in which the car returns to its line. Beside a parked truck there may be less room.
        private static float Straighten(float wish) => wish < -1 ? 3 : 8;

        // At walking speed the wheel can be turned much further.
        private static bool Tight(in Motion motion) => motion.Speed < 3.5f;

        private static void Steer(ref float swerve, ref float slope, float metres, float wish, bool tight)
        {
            float most = tight ? .45f : .3f, target = Math.Max(-most, Math.Min(most, (wish - swerve) * most)), turn = (tight ? .15f : .1f) * metres;
            slope += Math.Max(-turn, Math.Min(turn, target - slope));
            swerve += slope * metres;
        }

        // Position and direction of a vehicle beside its planned line.
        private static void Place(Point at, Point way, float swerve, float slope, out Point location, out Point facing)
        {
            location = new Point(at.X + way.Z * swerve, at.Z - way.X * swerve);
            float length = (float)Math.Sqrt(1 + slope * slope);
            facing = new Point((way.X + way.Z * slope) / length, (way.Z - way.X * slope) / length);
        }

        // Slow down before a corner, not inside it.
        private float Curves(ref Motion motion, float cruise, float brake, float haste)
        {
            var path = motion.Path;
            float want = float.MaxValue, sight = cruise * cruise / (2 * brake) + 2, grip = (motion.Grip > 0 ? motion.Grip : Streets.Grip) * haste;
            for (int p = path.Find(motion.Along, Math.Min(motion.Part, path.Count - 1)); p < path.Count; p++)
            {
                ref var part = ref path.Parts[p];
                float ahead = Math.Max(0, part.Start - motion.Along);
                if (ahead > sight) break;
                if (part.Curve == 0) continue;
                want = Math.Min(want, (float)Math.Sqrt(grip / Math.Abs(part.Curve) + 2 * brake * ahead));
            }
            return want;
        }

        private bool SirenNear(Point at)
        {
            for (int o = 0; o < Motions.Length; o++)
                if (Motions[o].Siren && Motions[o].Speed > 1 && Motions[o].Location.Distance(at) < SirenReach) return true;
            return false;
        }
    }
}
