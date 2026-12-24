using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// Trips with the family cars. Nobody orders a trip: whoever has the keys and a long way to go walks to the car, gets in, drives, parks and walks the rest,
    /// and mates with the same errand come along. While somebody sits in a car, the place of that soldier is the place of the car.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float DoorSide = 1.27f, FrontDoor = .8f, RearDoor = -1.13f;   // where people stand to get in, seen from the middle of the car. The front doors open at their front edge, so people stand beside the windscreen
        private const float SameErrand = 14;        // metres between two goals that still count as the same errand
        private const float NewCourse = 8;          // metres a goal may wander before the driver thinks again
        private const float ParkingRoom = 8.5f;     // metres from the middle of one parked car to the next
        private const int SlipAfter = 8;            // seconds of trouble after which people walk between jammed vehicles
        private const float LoadingRoom = 8.5f;     // the same in front of a place where trucks unload
        private const float SwingRoom = 12;         // and behind it
        private const int Replan = 30, LookForSpot = 20, MostTries = 4;             // ticks between two thoughts of a driver, and attempts to find a place

        // A soldier and a car.
        private struct Ride
        {
            internal int Car, Seat, Heading;        // car the soldier is in, the seat, and the car the soldier walks to
            internal int Since, Until;
            internal RidePhase Phase;
            internal bool Down, Murdered;           // too badly hurt to go on, and whether that was the plan
            internal bool Rested;                   // the last metres to this goal are walked
            internal Point Rest;
        }

        // A car and its errand.
        private struct Trip
        {
            internal int Shooter, Blame;            // who shot last, and the family behind the damage
            internal Point Goal, Spot;              // place to go and the chosen kerb
            internal bool Set, PullOver, Drop;      // on the way, nobody wants to drive on, somebody wants to get out
            internal bool Kerb;                     // stands at a kerb and not in the middle of the road
            internal int WaitUntil, PlanTick, Tries;
        }

        private Ride[] rides;
        private Trip[] trips;
        private KerbStop[] kerbs = Array.Empty<KerbStop>();
        private Point[] kerbPlaces = Array.Empty<Point>();

        private static Ride OnFoot() => new Ride { Car = -1, Seat = -1, Heading = -1 };
        private static Trip NoTrip() => new Trip { Shooter = -1, Blame = -1 };

        private void OpenTrips()
        {
            rides = new Ride[Crew.Length];
            for (int i = 0; i < rides.Length; i++) rides[i] = OnFoot();
            trips = new Trip[Cars.Length];
            ambushes = new Ambush[Families.Length];
            // Not every family loses its patience in the first minute.
            for (int f = 0; f < ambushes.Length; f++) ambushes[f].Next = (int)(CarBook.PostRest * (Noise(f + 3) + 1) * .5f);
            for (int c = 0; c < trips.Length; c++) trips[c] = NoTrip();
        }

        // ---------------------------------------------------------------- places at the kerb
        // Every place where a family car may stand: away from crossings, garages, loading bays and vehicles that never move.
        private void ListKerbs()
        {
            const float step = 1.5f;
            float corner = Streets.StopLine + Streets.HalfLength + 1.5f;
            var list = new System.Collections.Generic.List<KerbStop>();
            for (int way = 0; way < 4; way++)
                for (int street = -Streets.Reach; street <= Streets.Reach; street++)
                    for (int block = -Streets.Reach; block < Streets.Reach; block++)
                    {
                        float pitch = StreetPlanner.AlongX((Compass)way) ? Streets.PitchX : Streets.PitchZ;
                        for (float along = block * pitch + corner; along <= (block + 1) * pitch - corner; along += step)
                        {
                            var stop = new KerbStop { Way = (Compass)way, Street = street, Along = along, Side = Streets.Kerb };
                            if (OpenKerb(planner.Place(stop), StreetPlanner.AlongX(stop.Way))) list.Add(stop);
                        }
                    }
            kerbs = list.ToArray();
            kerbPlaces = new Point[kerbs.Length];
            for (int k = 0; k < kerbs.Length; k++) kerbPlaces[k] = planner.Place(kerbs[k]);
        }

        private bool OpenKerb(Point at, bool alongX)
        {
            foreach (var other in CarBook.Standing) if (Beside(at, alongX, other, ParkingRoom)) return false;
            for (int v = 0; v < Trucks.Length + 2; v++) if (Motions[v].Path != null && Beside(at, alongX, Motions[v].Location, ParkingRoom + 1)) return false;
            float halfX = alongX ? Streets.HalfLength : Streets.HalfWidth, halfZ = alongX ? Streets.HalfWidth : Streets.HalfLength;
            for (int s = 0; Obstacles != null && s < Obstacles.Length; s++)
                for (int k = 0; Obstacles[s] != null && k < Obstacles[s].Length; k++)
                    if (Math.Abs(Obstacles[s][k].Centre.X - at.X) < Obstacles[s][k].Size.X * .5f + halfX + .3f && Math.Abs(Obstacles[s][k].Centre.Z - at.Z) < Obstacles[s][k].Size.Z * .5f + halfZ + .8f) return false;
            for (int m = 0; m < (Marks?.Length ?? Catalog.Length); m++)
            {
                if (!Delivered(m)) continue;
                if (Economy == null || m >= Economy.TradeOf.Length || Economy.TradeOf[m] < 0) { if (Blocks(at, alongX, planner.Beside(DoorOf(m), false, Streets.Berth))) return false; }
                else if (Blocks(at, alongX, KerbAt(m, true)) || Blocks(at, alongX, KerbAt(m, false))) return false;
            }
            return true;
        }

        // A truck swings in from the lane, so it needs more room behind its place than in front of it.
        private bool Blocks(Point at, bool alongX, in KerbStop bay)
        {
            var place = planner.Place(bay);
            float ahead = (alongX ? at.X - place.X : at.Z - place.Z) * StreetPlanner.Sign(bay.Way);
            return Beside(at, alongX, place, ahead > 0 ? LoadingRoom : SwingRoom);
        }

        // Whether something stands at the same kerb, too close to swing in and out.
        private static bool Beside(Point at, bool alongX, Point other, float room)
        {
            float dx = Math.Abs(other.X - at.X), dz = Math.Abs(other.Z - at.Z);
            return (alongX ? dz : dx) < 2.6f && (alongX ? dx : dz) < room;
        }

        // Trucks need the place in front of these doors.
        private bool Delivered(int mark) => mark < Catalog.Length && (Catalog[mark].Input != Goods.None || Catalog[mark].Output != Goods.None) || Economy != null && mark < Economy.TradeOf.Length && Economy.TradeOf[mark] >= 0;

        // Whether a car could stand here now.
        private bool FreeKerb(Point at, int car)
        {
            int own = CarVehicle(car);
            for (int o = 0; o < Motions.Length; o++)
                if (o != own && Motions[o].Path != null && (Motions[o].Parked || Motions[o].Still > Rules.Frequency * 5) && (Motions[o].Location.Distance(at) < ParkingRoom - 1.5f || InTheSwing(at, Motions[o].Location))) return false;
            for (int c = 0; c < trips.Length; c++)
                if (c != car && Cars[c].Family >= 0 && trips[c].Set && trips[c].Spot.Distance(at) < ParkingRoom) return false;
            for (int s = 0; s < Catalog.Length; s++) if (Contested(s) && Catalog[s].Door.Distance(at) < SameErrand) return false;
            return true;
        }

        // Whether something at the same kerb stands right behind this place. A car swings in from the lane and would cut its corner.
        private bool InTheSwing(Point at, Point other)
        {
            float offX = at.X - (float)Math.Round(at.X / Streets.PitchX) * Streets.PitchX, offZ = at.Z - (float)Math.Round(at.Z / Streets.PitchZ) * Streets.PitchZ;
            bool avenue = Math.Abs(offX) < Math.Abs(offZ);
            // Everybody drives on the right, so the side of the street tells the direction.
            float behind = avenue ? (at.Z - other.Z) * Math.Sign(offX) : (other.X - at.X) * Math.Sign(offZ), beside = avenue ? Math.Abs(at.X - other.X) : Math.Abs(at.Z - other.Z);
            return beside < 2.2f && behind > 0 && behind < SwingRoom;
        }

        // Whether a car that is brought here does not land in front of somebody who drives past.
        private bool Vacant(Point at, int car)
        {
            for (int o = 0; o < Motions.Length; o++)
                if (o != CarVehicle(car) && Motions[o].Path != null && Motions[o].Location.Distance(at) < ParkingRoom + Math.Abs(Motions[o].Speed)) return false;
            return true;
        }

        private static float Walk(Point a, Point b) => Math.Abs(a.X - b.X) + Math.Abs(a.Z - b.Z);

        private bool NearestKerb(Point near, int car, out KerbStop stop)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int k = 0; k < kerbs.Length; k++)
            {
                float walk = Walk(kerbPlaces[k], near);
                if (walk < least && FreeKerb(kerbPlaces[k], car) && Vacant(kerbPlaces[k], car)) { least = walk; best = k; }
            }
            stop = best < 0 ? default : kerbs[best];
            return best >= 0;
        }

        // The few best places near a goal. A short walk is worth more than a short drive.
        private int PickKerbs(Point goal, int car, Span<KerbStop> stops)
        {
            Span<float> walks = stackalloc float[stops.Length];
            int count = 0;
            for (int k = 0; k < kerbs.Length; k++)
            {
                float walk = Walk(kerbPlaces[k], goal);
                if (count == stops.Length && walk >= walks[count - 1]) continue;
                int twin = -1;
                for (int n = 0; n < count; n++) if (stops[n].Way == kerbs[k].Way && stops[n].Street == kerbs[k].Street && Math.Abs(stops[n].Along - kerbs[k].Along) < 7) twin = n;
                if (twin >= 0 && walks[twin] <= walk || !FreeKerb(kerbPlaces[k], car)) continue;
                int at = twin >= 0 ? twin : count < stops.Length ? count++ : count - 1;
                for (; at > 0 && walks[at - 1] > walk; at--) { walks[at] = walks[at - 1]; stops[at] = stops[at - 1]; }
                walks[at] = walk;
                stops[at] = kerbs[k];
            }
            for (int n = 0; n < count; n++) stops[n].Detour = (walks[n] - walks[0]) * 3;
            return count;
        }

        // A new course. The planner keeps the next metres of the old one, so nobody swerves or turns round.
        private bool SetCourse(int car, Point goal)
        {
            Span<KerbStop> stops = stackalloc KerbStop[4];
            int count = PickKerbs(goal, car, stops);
            ref var trip = ref trips[car];
            trip.PlanTick = (int)Clock.Ticks;
            if (count == 0) return false;
            int vehicle = CarVehicle(car);
            int pick = Depart(vehicle, goal, stops.Slice(0, count));
            trip.Goal = goal;
            trip.Spot = planner.Place(stops[pick]);
            trip.Set = true;
            trip.Kerb = false;
            return true;
        }

        // ---------------------------------------------------------------- doors
        /// <summary>Place beside the door of a seat, where a soldier stands to get in and after getting out.</summary>
        public Point SeatDoor(int car, int seat)
        {
            ref var motion = ref Motions[CarVehicle(car)];
            float side = seat is 1 or 2 ? DoorSide : -DoorSide, along = seat < 2 ? FrontDoor : RearDoor;
            return new Point(motion.Location.X + motion.Facing.X * along + motion.Facing.Z * side, motion.Location.Z + motion.Facing.Z * along - motion.Facing.X * side);
        }

        // Nobody walks through a standing vehicle: round the bonnet or round the boot, whichever is shorter.
        private Point RoundVehicles(Point from, Point to)
        {
            for (int v = 0; v < Motions.Length; v++)
            {
                ref var motion = ref Motions[v];
                // In a jam nobody dances between two radiators for ever: whoever is on foot slips through.
                if (motion.Path == null || Math.Abs(motion.Speed) > .1f || motion.Location.Distance(from) > 9 || !motion.Parked && motion.Late > Rules.Frequency * SlipAfter) continue;
                float dx = from.X - motion.Location.X, dz = from.Z - motion.Location.Z, ex = to.X - motion.Location.X, ez = to.Z - motion.Location.Z;
                float a0 = dx * motion.Facing.X + dz * motion.Facing.Z, s0 = dx * motion.Facing.Z - dz * motion.Facing.X;
                float a1 = ex * motion.Facing.X + ez * motion.Facing.Z, s1 = ex * motion.Facing.Z - ez * motion.Facing.X;
                float length = Streets.HalfLength + .1f, width = Streets.HalfWidth + .1f;
                if (!CutsBox(a0, s0, a1, s1, length, width)) continue;
                float outA = length + .5f, outS = width + .3f, near = s0 < 0 ? -outS : outS, far = s1 < 0 ? -outS : outS;
                float front = Far(a0, s0, outA, near) + Math.Abs(far - near) + Far(outA, far, a1, s1), back = Far(a0, s0, -outA, near) + Math.Abs(far - near) + Far(-outA, far, a1, s1);
                float end = front <= back ? outA : -outA;
                // First along the own side to the corner, then across in front of it.
                bool atCorner = Math.Abs(a0) > length + .3f && Math.Sign(a0) == Math.Sign(end);
                float along = end, side = atCorner ? far : near;
                return new Point(motion.Location.X + motion.Facing.X * along + motion.Facing.Z * side, motion.Location.Z + motion.Facing.Z * along - motion.Facing.X * side);
            }
            return to;
        }

        private static float Far(float a, float s, float b, float t) => (float)Math.Sqrt((a - b) * (a - b) + (s - t) * (s - t));

        // Whether a straight walk crosses a box around zero.
        private static bool CutsBox(float a0, float s0, float a1, float s1, float length, float width)
        {
            float enter = 0, leave = 1;
            return Cuts(a0, a1 - a0, length, ref enter, ref leave) && Cuts(s0, s1 - s0, width, ref enter, ref leave) && leave - enter > .001f;
        }

        private static bool Cuts(float from, float step, float half, ref float enter, ref float leave)
        {
            if (Math.Abs(step) < .0001f) return Math.Abs(from) < half;
            float a = (-half - from) / step, b = (half - from) / step;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter < leave;
        }

        // ---------------------------------------------------------------- the soldier
        // Called every tick for a soldier who could walk. Returns true while the car decides where the soldier is.
        private bool Riding(int member)
        {
            ref var ride = ref rides[member];
            if (ride.Car >= 0) return true;
            if (Streets == null) return false;
            ref var actor = ref Crew[member];
            if (ride.Rested && (!actor.Travelling || ride.Rest.Distance(actor.Goal) > CarBook.WalkLimit)) ride.Rested = false;
            if (ride.Heading >= 0 && !StillWanted(member)) ride.Heading = ride.Seat = -1;
            if (ride.Heading < 0 && !ChooseCar(member)) return false;
            var door = SeatDoor(ride.Heading, ride.Seat);
            if (actor.Location.Distance(door) < .12f)
            {
                // A passenger lets the driver get in first.
                if (ride.Seat == 0 || Cars[ride.Heading].Driver >= 0) GetIn(member);
                return true;
            }
            actor.Location = actor.Location.Travel(Around(actor.Location, Route(actor.Location, door)), actor.Pace * Clock.Step);
            return true;
        }

        private bool StillWanted(int member)
        {
            ref var ride = ref rides[member];
            int car = ride.Heading;
            if (!Drivable(car) || Leading(member)) return false;
            if (ride.Seat == 0) return Cars[car].Keeper == member && Cars[car].State == CarState.Parked && Crew[member].Travelling && Walk(Motions[CarVehicle(car)].Location, Crew[member].Goal) > CarBook.WalkLimit * .6f;
            int driver = DriverOf(car);
            return driver >= 0 && Cars[car].State is CarState.Parked or CarState.Boarding && Together(member, driver);
        }

        // Who drives this car, or is about to.
        private int DriverOf(int car)
        {
            if (Cars[car].Driver >= 0) return Cars[car].Driver;
            int keeper = Cars[car].Keeper;
            return keeper >= 0 && rides[keeper].Heading == car && rides[keeper].Seat == 0 ? keeper : -1;
        }

        private bool Bodyguard(int member, int person) => Tasks != null && Tasks[member].Active && Tasks[member].Aim == Aim.Person && Tasks[member].Kind == JobKind.Protect && Tasks[member].Who == person;

        // Two soldiers on the same errand.
        private bool Together(int member, int driver)
        {
            if (member == driver || Bodyguard(member, driver)) return true;
            ref var a = ref Crew[member];
            ref var b = ref Crew[driver];
            if (!a.Travelling || !b.Travelling || a.Family != b.Family) return false;
            if (a.Destination >= 0 && a.Destination == b.Destination || a.Goal.Distance(b.Goal) < SameErrand) return true;
            return a.Order == Order.Job && b.Order == Order.Job && Tasks[member].Aim == Tasks[driver].Aim && Tasks[member].Who == Tasks[driver].Who && Tasks[member].Kind == Tasks[driver].Kind;
        }

        private bool ChooseCar(int member)
        {
            ref var ride = ref rides[member];
            ref var actor = ref Crew[member];
            bool guarding = Tasks != null && Tasks[member].Active && Tasks[member].Kind == JobKind.Protect;
            float walk = Walk(actor.Location, actor.Goal);
            if (!guarding && (!actor.Travelling || ride.Rested || walk <= CarBook.WalkLimit)) return false;
            if (Leading(member)) return false;
            int own = CarOf(member);
            if (own >= 0 && actor.Travelling && !ride.Rested && walk > CarBook.WalkLimit && Drivable(own) && Cars[own].State == CarState.Parked)
            {
                var at = Motions[CarVehicle(own)].Location;
                if (Walk(actor.Location, at) < walk * .8f && Walk(at, actor.Goal) > CarBook.WalkLimit * .6f)
                {
                    ride.Heading = own;
                    ride.Seat = 0;
                    return true;
                }
            }
            for (int c = actor.Family * CarBook.Most; c < (actor.Family + 1) * CarBook.Most; c++)
            {
                if (!Drivable(c) || Cars[c].State is not (CarState.Parked or CarState.Boarding)) continue;
                int driver = DriverOf(c);
                if (driver < 0 || driver == member || !Together(member, driver)) continue;
                // Close to the car, or walking there side by side with the driver.
                if (Motions[CarVehicle(c)].Location.Distance(actor.Location) > CarBook.JoinReach && (Cars[c].Driver >= 0 || Crew[driver].Location.Distance(actor.Location) > CarBook.JoinReach)) continue;
                int seat = FreeSeat(c);
                if (seat < 0) continue;
                ride.Heading = c;
                ride.Seat = seat;
                return true;
            }
            return false;
        }

        private int FreeSeat(int car)
        {
            for (int seat = 1; seat < CarBook.Models[Cars[car].Model].Seats; seat++)
            {
                bool free = true;
                for (int i = 0; i < rides.Length; i++) free &= rides[i].Seat != seat || rides[i].Car != car && rides[i].Heading != car;
                if (free) return seat;
            }
            return -1;
        }

        private void GetIn(int member)
        {
            ref var ride = ref rides[member];
            int now = (int)Clock.Ticks, car = ride.Heading;
            ref var record = ref Cars[car];
            ride.Car = car;
            ride.Heading = -1;
            ride.Phase = RidePhase.GettingIn;
            ride.Since = now;
            ride.Until = now + CarBook.BoardTicks;
            if (ride.Seat != 0) return;
            record.Driver = member;
            record.State = CarState.Boarding;
            record.Since = now;
            record.Until = ride.Until;
            trips[car].WaitUntil = ride.Until + CarBook.WaitTicks;
            trips[car].PullOver = trips[car].Drop = false;
            trips[car].Tries = 0;
        }

        private void GetOut(int member, int ticks)
        {
            ref var ride = ref rides[member];
            int now = (int)Clock.Ticks;
            ride.Phase = RidePhase.GettingOut;
            ride.Since = now;
            ride.Until = now + ticks;
            Crew[member].Location = SeatDoor(ride.Car, ride.Seat);
        }

        // Both feet on the street. The rest of the way is walked.
        private void StepOut(int member)
        {
            var ride = rides[member];
            int car = ride.Car;
            ref var actor = ref Crew[member];
            if (Cars[car].Driver == member) Cars[car].Driver = -1;
            actor.Location = SeatDoor(car, ride.Seat);
            rides[member] = OnFoot();
            rides[member].Since = ride.Since;
            rides[member].Until = ride.Until;
            if (ride.Down)
            {
                actor.Health = 0;
                if (!Collapse(member)) Hospital(member);
                else if (ride.Murdered) Finished(member);
                return;
            }
            rides[member].Rested = true;
            if (!actor.Travelling && actor.Order == Order.Move)
            {
                // Nothing to do: wait on the pavement and not beside the traffic.
                actor.Goal = Pavement(actor.Location);
                if (Cars[car].State == CarState.Burning) actor.Goal = new Point(actor.Goal.X + Motions[CarVehicle(car)].Facing.X * (CarBook.BlastRadius + 3), actor.Goal.Z + Motions[CarVehicle(car)].Facing.Z * (CarBook.BlastRadius + 3));
                actor.Travelling = true;
            }
            rides[member].Rest = actor.Goal;
        }

        // Somebody disappears from a car without opening the door: arrested, or carried to the hospital.
        private void Unseat(int member)
        {
            int car = rides[member].Car;
            if (car >= 0 && Cars[car].Driver == member) Cars[car].Driver = -1;
            rides[member] = OnFoot();
        }

        // ---------------------------------------------------------------- the car
        // Every tick, after everybody has walked.
        private void DriveCars()
        {
            if (Streets == null) return;
            int now = (int)Clock.Ticks;
            for (int i = 0; i < rides.Length; i++)
            {
                ref var ride = ref rides[i];
                if (Crew[i].Condition != Condition.Active || Foe(i) >= 0) ride.Heading = -1;
                if (ride.Car < 0) continue;
                if (Crew[i].Condition != Condition.Active) Unseat(i);
                else if (ride.Phase == RidePhase.GettingIn && now >= ride.Until) ride.Phase = RidePhase.Seated;
                else if (ride.Phase == RidePhase.GettingOut && now >= ride.Until) StepOut(i);
            }
            for (int c = 0; c < Cars.Length; c++)
            {
                if (Cars[c].Family < 0) continue;
                Keys(c);
                Temper(c);
                switch (Cars[c].State)
                {
                    case CarState.Parked: Rest(c); break;
                    case CarState.Boarding: Board(c); break;
                    case CarState.Driving: Drive(c); break;
                    case CarState.Leaving: Empty(c); break;
                    case CarState.Burning: Burn(c); break;
                    default: Stand(c); if (now >= Cars[c].Until) TowAway(c); break;
                }
            }
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car >= 0 && rides[i].Phase == RidePhase.Seated) Crew[i].Location = Motions[CarVehicle(rides[i].Car)].Location;
            CarFights();
            for (int f = 1; f < Families.Length; f++) if ((now + f * Rules.Frequency) % CarBook.RivalTicks == 0) RunGarage(f);
        }

        // Whoever is dead or in a cell has no use for keys.
        private void Keys(int car)
        {
            int keeper = Cars[car].Keeper;
            if (keeper >= 0 && (Crew[keeper].Condition == Condition.Booked || Wounds != null && Wounds[keeper] == Trauma.Dead)) Cars[car].Keeper = -1;
        }

        // Fear comes at once and fades slowly.
        private void Temper(int car)
        {
            ref var motion = ref Motions[CarVehicle(car)];
            motion.Fear = Cars[car].Driver >= 0 && Fleeing(car) ? Math.Min(1, motion.Fear + .1f) : Math.Max(0, motion.Fear - 1f / CarBook.CalmTicks);
        }

        private void Stand(int car)
        {
            ref var motion = ref Motions[CarVehicle(car)];
            Halt(ref motion);
            motion.Held = 0;
        }

        private void Rest(int car)
        {
            Stand(car);
            int now = (int)Clock.Ticks;
            ref var record = ref Cars[car];
            if (trips[car].Kerb && AtHouse(car) && (now - record.Since) % CarBook.HomeRepairTicks == CarBook.HomeRepairTicks - 1) record.Health = Math.Min(CarBook.Models[record.Model].Health, record.Health + 1);
            // Left in the middle of the road: somebody brings it home when nobody comes back.
            if (trips[car].Kerb || now - record.Since < CarBook.StrandTicks || !NearestKerb(HouseDoor(record.Family), car, out var stop)) return;
            Park(CarVehicle(car), stop);
            trips[car].Kerb = true;
            record.Since = now;
        }

        private void Board(int car)
        {
            Stand(car);
            int driver = Cars[car].Driver, now = (int)Clock.Ticks;
            if (driver < 0) { Everybody(car, CarBook.LeaveTicks); return; }
            if (rides[driver].Phase != RidePhase.Seated) return;
            bool waiting = false;
            for (int i = 0; i < rides.Length; i++) waiting |= rides[i].Car == car && rides[i].Phase == RidePhase.GettingIn || rides[i].Heading == car && now < trips[car].WaitUntil;
            if (waiting && Crew[driver].Travelling) return;
            for (int i = 0; i < rides.Length; i++) if (rides[i].Heading == car) rides[i].Heading = -1;
            if (!Crew[driver].Travelling || !SetCourse(car, Crew[driver].Goal)) { Everybody(car, CarBook.LeaveTicks); return; }
            Cars[car].State = CarState.Driving;
            Cars[car].Since = now;
            Cars[car].Until = 0;
        }

        private void Drive(int car)
        {
            ref var record = ref Cars[car];
            ref var trip = ref trips[car];
            int vehicle = CarVehicle(car), driver = record.Driver, now = (int)Clock.Ticks;
            ref var motion = ref Motions[vehicle];
            if (driver < 0 || rides[driver].Down)
            {
                // Nobody at the wheel: the car rolls to a stop, and somebody else takes over.
                Move(vehicle, 0, true, float.MaxValue);
                if (motion.Speed < .1f) PassTheWheel(car);
                return;
            }
            Steering(car, driver, now);
            var model = CarBook.Models[record.Model];
            float limp = CarHealth(car) < CarBook.LimpPercent ? CarBook.LimpSpeed : 1;
            bool there = Move(vehicle, model.Speed * limp * (1 + (model.Flight - 1) * motion.Fear), false, float.MaxValue);
            if (there) { trip.Kerb = true; Arrive(car); return; }
            if (motion.Late > Rules.Frequency * 30 && OnCrossing(motion.Location) && now >= trip.PlanTick + Rules.Frequency * 10) { SetCourse(car, trip.Goal); return; }
            if (!Stuck(motion) || now < trip.PlanTick + Replan * 2) return;
            if (++trip.Tries < MostTries && SetCourse(car, trip.Goal)) return;
            Arrive(car);
        }

        // Where to? The driver thinks about it only now and then, and only when something has changed.
        private void Steering(int car, int driver, int now)
        {
            ref var trip = ref trips[car];
            if (now < trip.PlanTick + Replan) return;
            var here = Motions[CarVehicle(car)].Location;
            if (!Crew[driver].Travelling)
            {
                if (!trip.PullOver && SetCourse(car, here)) trip.PullOver = true;
                return;
            }
            if (trip.PullOver)
            {
                if (SetCourse(car, Crew[driver].Goal)) trip.PullOver = trip.Drop = false;
                return;
            }
            if (!trip.Drop && SomebodyWantsOut(car, driver))
            {
                if (SetCourse(car, here)) trip.Drop = true;
                return;
            }
            if (!trip.Drop && Crew[driver].Goal.Distance(trip.Goal) > NewCourse) { SetCourse(car, Crew[driver].Goal); return; }
            if ((now + car) % LookForSpot == 0 && !FreeKerb(trip.Spot, car)) SetCourse(car, trip.Goal);
        }

        private bool SomebodyWantsOut(int car, int driver)
        {
            for (int i = 0; i < rides.Length; i++) if (i != driver && rides[i].Car == car && !Together(i, driver)) return true;
            return false;
        }

        // The car stands. Whoever has reached the goal gets out, and after a short stop for one passenger the others stay.
        private void Arrive(int car)
        {
            int driver = Cars[car].Driver;
            bool onlySome = trips[car].Drop && !trips[car].PullOver && driver >= 0 && Crew[driver].Travelling;
            if (!onlySome) { Everybody(car, CarBook.LeaveTicks); return; }
            Leave(car, CarBook.LeaveTicks);
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car && rides[i].Phase == RidePhase.Seated && (rides[i].Down || !Together(i, driver))) GetOut(i, CarBook.LeaveTicks);
        }

        private void Leave(int car, int ticks)
        {
            Stand(car);
            trips[car].Set = false;
            Cars[car].State = CarState.Leaving;
            Cars[car].Since = (int)Clock.Ticks;
            Cars[car].Until = Cars[car].Since + ticks;
        }

        private void Everybody(int car, int ticks)
        {
            Leave(car, ticks);
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car && rides[i].Phase != RidePhase.GettingOut) GetOut(i, ticks);
        }

        private void Empty(int car)
        {
            Stand(car);
            for (int i = 0; i < rides.Length; i++) if (rides[i].Car == car && rides[i].Phase == RidePhase.GettingOut) return;
            int driver = Cars[car].Driver;
            if (driver >= 0 && trips[car].Drop)
            {
                trips[car].Drop = false;
                if (!Crew[driver].Travelling || !SetCourse(car, Crew[driver].Goal)) { Everybody(car, CarBook.LeaveTicks); return; }
                Cars[car].State = CarState.Driving;
                Cars[car].Since = (int)Clock.Ticks;
                Cars[car].Until = 0;
                return;
            }
            Cars[car].State = CarState.Parked;
            Cars[car].Since = (int)Clock.Ticks;
            Cars[car].Until = 0;
            Cars[car].Driver = -1;
        }

        // The driver cannot go on. A passenger drives on, the hurt one is laid down beside the car.
        private void PassTheWheel(int car)
        {
            int old = Cars[car].Driver, next = -1;
            if (old >= 0) StepOut(old);
            for (int i = 0; i < rides.Length && next < 0; i++) if (rides[i].Car == car && rides[i].Phase == RidePhase.Seated && !rides[i].Down && Crew[i].Condition == Condition.Active) next = i;
            trips[car].Kerb = false;
            if (next < 0) { Everybody(car, CarBook.LeaveTicks); return; }
            rides[next].Seat = 0;
            Cars[car].Driver = next;
            var goal = Crew[next].Travelling ? Crew[next].Goal : Motions[CarVehicle(car)].Location;
            if (!SetCourse(car, goal)) Everybody(car, CarBook.LeaveTicks);
        }
    }
}
