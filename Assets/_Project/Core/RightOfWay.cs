using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// What drivers do about each other and about people on the road. Every driver rolls the own car forward in the mind and looks where it would touch something:
    /// that gives the distance to the car in front, the side step round a parked truck and the place to wait. Crossings belong to one stream of traffic at a time.
    /// Whatever happens, no vehicle moves to a place where it would overlap another one.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float Stride = .75f;          // metres between two samples of the way ahead
        private const float SideRoom = .12f;        // metres kept beside other vehicles
        private const float WaitBehind = 6.5f;      // metres kept behind something that will not move, enough to swing out
        private const float WaitBody = 5;           // metres kept from somebody who lies or stands in the lane
        private const float WaitFacing = 7;         // metres kept from somebody who is coming the other way
        private const float Careful = 5.5f;         // metres per second beside a parked vehicle in the other lane
        private const float MostLeft = -2.4f, MostRight = 1.2f, SideStep = .2f;     // side steps a driver tries
        private const float PersonHalf = .32f, BodyHalf = .6f;                      // half the size of a standing and of a lying person
        private const float Roadway = 5.5f;         // metres from the street centre to the kerbstone
        private const float OffRoad = 6.6f;         // metres from the street centre to a safe place on the pavement
        private const int WedgedAfter = 20;         // seconds of trouble before the last way out
        private const int PullAfter = 4;             // seconds a driver waits before pulling somebody out of the way
        private const int KnotAfter = 5;            // seconds after which somebody in a knot backs up
        private const int AskAfter = 7;             // seconds after which the queue behind is asked for room
        private const float MostSwing = 2.6f;       // metres beside the own line that a driver never leaves
        private const float DragPace = .8f;         // metres per second for somebody pulled to the kerb
        private const int Forever = 30;             // seconds after which a standing car counts as an obstacle

        // Somebody who may stand in front of a radiator.
        private struct Passerby
        {
            internal Point At, Pace;                // pace in metres per second
            internal float Half;
            internal int Member, Body;              // soldier and casualty, or -1
        }

        private Passerby[] road;                     // people who can be hit, collected once per tick
        private Point[] roadBefore;                 // place of the same person one tick earlier
        private int[] roadSeen;                     // tick of that place
        private int roadCount, roadTick = -1;
        private int[] nearCars, nearPeople;         // what matters to the driver at the wheel right now
        private float[] nearRoom;                   // side room to each of them
        private int nearCarCount, nearPeopleCount;
        private int struckCar, struckPerson;        // what the last refused step would have run into, or -1
        private bool[] dragged;                     // casualties who are being pulled off the road
        private bool onlyFixed;                     // look through everything that moves

        private struct Touch
        {
            internal float Metres;                  // free metres until the first contact, or MaxValue
            internal int Car, Person;               // what is touched, or -1
            internal float Facing;                  // +1 same direction, -1 coming towards us
            internal float Passed;                  // metres at which the thing to pass lies behind, or MaxValue
            internal readonly bool Free => Car < 0 && Person < 0;
        }

        private void OpenRoad()
        {
            int people = Crew.Length + Casualties.Length + (town?.Bodies ?? 0) + (Marks?.Length ?? Catalog.Length);
            road = new Passerby[people];
            roadBefore = new Point[people];
            roadSeen = Filled(people);
            nearCars = new int[Motions.Length];
            nearPeople = new int[people];
            nearRoom = new float[Motions.Length];
            dragged = new bool[Casualties.Length];
        }

        // ---------------------------------------------------------------- people
        // Everybody who is out in the street, with speed and direction.
        private void WatchRoad()
        {
            int now = (int)Clock.Ticks;
            if (roadTick == now) return;
            roadTick = now;
            roadCount = 0;
            int slot = 0;
            for (int i = 0; i < Crew.Length; i++, slot++)
                if ((Crew[i].Condition == Condition.Active || Crew[i].Condition == Condition.Held && Cellar != null && Cellar[i] < 0) && PhaseOf(i) != RidePhase.Seated) Notice(slot, Crew[i].Location, PersonHalf, i, -1, now);
            for (int k = 0; k < dragged.Length; k++) if (dragged[k]) Drag(k);
            for (int k = 0; k < Casualties.Length; k++, slot++)
                if (Casualties[k].Stage is CasualtyStage.Lying or CasualtyStage.Loading) Notice(slot, Casualties[k].Where, BodyHalf, -1, k, now);
            for (int look = 0; town != null && look < town.Bodies; look++, slot++)
            {
                int r = bodyUser[look];
                if (r >= 0 && Residents[r].Place is Whereabouts.Street or Whereabouts.Fleeing or Whereabouts.Led or Whereabouts.Down) Notice(slot, Residents[r].Location, PersonHalf, -1, -1, now);
            }
            for (int w = 0; Witnesses != null && w < Witnesses.Length; w++, slot++)
                if (Witnesses[w].State == WitnessState.Running && Witnesses[w].Resident < 0) Notice(slot, Witnesses[w].Location, PersonHalf, -1, -1, now);
        }

        private bool OnRoad(Point at) => Math.Abs(at.X - (float)Math.Round(at.X / Streets.PitchX) * Streets.PitchX) < Roadway || Math.Abs(at.Z - (float)Math.Round(at.Z / Streets.PitchZ) * Streets.PitchZ) < Roadway;

        private void Notice(int slot, Point at, float half, int member, int body, int now)
        {
            bool known = roadSeen[slot] == now - 1 && roadBefore[slot].Distance(at) < 1;
            // Somebody who is dragged to the kerb still counts as lying there.
            var pace = known && body < 0 ? new Point((at.X - roadBefore[slot].X) / Clock.Step, (at.Z - roadBefore[slot].Z) / Clock.Step) : default;
            roadBefore[slot] = at;
            roadSeen[slot] = now;
            // Vehicles never leave the road, so whoever is on the pavement does not matter.
            if (!OnRoad(at)) return;
            road[roadCount++] = new Passerby { At = at, Pace = pace, Half = half, Member = member, Body = body };
        }

        // ---------------------------------------------------------------- boxes
        // Whether two boxes on the ground overlap. Half length first, then half width.
        private static bool Overlap(Point a, Point wayA, float lengthA, float widthA, Point b, Point wayB, float lengthB, float widthB)
        {
            float dx = b.X - a.X, dz = b.Z - a.Z, reach = lengthA + widthA + lengthB + widthB;
            if (dx * dx + dz * dz > reach * reach) return false;
            float cos = Math.Abs(wayA.X * wayB.X + wayA.Z * wayB.Z), sin = Math.Abs(wayA.X * wayB.Z - wayA.Z * wayB.X);
            return Math.Abs(dx * wayA.X + dz * wayA.Z) < lengthA + lengthB * cos + widthB * sin && Math.Abs(dx * wayA.Z - dz * wayA.X) < widthA + lengthB * sin + widthB * cos &&
                   Math.Abs(dx * wayB.X + dz * wayB.Z) < lengthB + lengthA * cos + widthA * sin && Math.Abs(dx * wayB.Z - dz * wayB.X) < widthB + lengthA * sin + widthA * cos;
        }

        private bool Overlap(Point at, Point way, in Motion other, float room) =>
            Overlap(at, way, Streets.HalfLength + room, Streets.HalfWidth + room, other.Location, other.Facing, Streets.HalfLength, Streets.HalfWidth);

        private bool Overlap(Point at, Point way, Point person, float half) =>
            Overlap(at, way, Streets.HalfLength, Streets.HalfWidth, person, new Point(0, 1), half, half);

        /// <summary>Whether two vehicles stand inside each other. Tests use it, and it should never be true.</summary>
        internal bool Tangled(int a, int b) => Motions[a].Path != null && Motions[b].Path != null && Overlap(Motions[a].Location, Motions[a].Facing, Motions[b], 0);

        // One step along the path, unless it would lead into somebody. Returns false when the driver had to stop.
        private bool RollOn(int vehicle, float metres, float left, float wish)
        {
            ref var motion = ref Motions[vehicle];
            if (metres == 0) return true;
            var before = motion;
            Advance(ref motion, metres, left, wish);
            if (!Collides(vehicle, before)) return true;
            // Turning the wheel swings the tail into somebody behind. Rolling on straight leads away from there.
            if (struckCar >= 0 && !InFront(before, Motions[struckCar].Location))
            {
                motion = before;
                Advance(ref motion, metres, left, wish, true);
                if (Math.Abs(motion.Swerve) < MostSwing && !Collides(vehicle, before)) return true;
            }
            motion = before;
            motion.Speed = 0;
            return false;
        }

        // Two boxes that already touch may only move apart.
        private bool Collides(int vehicle, in Motion before)
        {
            ref var motion = ref Motions[vehicle];
            struckPerson = -1;
            for (struckCar = 0; struckCar < Motions.Length; struckCar++)
            {
                int o = struckCar;
                if (o == vehicle || Motions[o].Path == null || !Overlap(motion.Location, motion.Facing, Motions[o], .02f) || !Solid(vehicle, o)) continue;
                // Two cars that squeeze past each other with a finger of air between them may go on.
                if (!Overlap(before.Location, before.Facing, Motions[o], .02f) || Overlap(motion.Location, motion.Facing, Motions[o], 0) &&
                    (!Overlap(before.Location, before.Facing, Motions[o], 0) || motion.Location.Distance(Motions[o].Location) < before.Location.Distance(Motions[o].Location))) return true;
            }
            struckCar = -1;
            for (struckPerson = 0; struckPerson < roadCount; struckPerson++)
            {
                var at = road[struckPerson].At;
                if (at.Distance(motion.Location) < 4 && Overlap(motion.Location, motion.Facing, at, .22f) && !Overlap(before.Location, before.Facing, at, .22f)) return true;
            }
            struckPerson = -1;
            return false;
        }

        // ---------------------------------------------------------------- looking ahead
        // A parked car, a wreck, somebody robbed, or a car that has not moved for a long time.
        private bool Fixed(in Motion other) => other.Parked || other.Still > Forever * Rules.Frequency;

        // Somebody who will park within a few metres. Whoever follows too closely could not swing out any more.
        private static bool Parking(in Motion other) => other.Path.Length - other.Along < 22;

        // Free metres in front of the bumper. Wish is the side step that leads round parked vehicles and people.
        private float Look(int vehicle, float cruise, float brake, out float wish)
        {
            ref var motion = ref Motions[vehicle];
            motion.Behind = -1;
            float sight = Math.Max(14, motion.Speed * motion.Speed / (2 * brake) + 10);
            Gather(vehicle, sight + 22);
            wish = 0;
            var ahead = Sweep(vehicle, wish, sight, -1, -1);
            if (ahead.Free)
            {
                motion.Wish = 0;
                if (motion.Fear > .05f && motion.Nerves > 0) wish = Weave(vehicle, wish, sight);
                return float.MaxValue;
            }
            float beyond;
            if (Passable(motion, ahead, cruise) && StepAside(vehicle, ahead, sight, ref wish, out beyond)) return beyond;
            float gap = ahead.Metres - Distance(ahead) + Following(motion, ahead, brake);
            // A car that drives on ahead of us may hide a parked one. Think about that one in time.
            if (ahead.Person < 0 && Math.Abs(Motions[ahead.Car].Speed) >= .5f)
            {
                onlyFixed = true;
                var wall = Sweep(vehicle, motion.Wish, sight, -1, -1);
                onlyFixed = false;
                if (wall.Free) wish = motion.Wish;                  // still beside the parked car, behind somebody who passes it too
                else if (StepAside(vehicle, wall, sight, ref wish, out beyond)) gap = Math.Min(gap, beyond);
                else { gap = Math.Min(gap, wall.Metres - Distance(wall)); wish = motion.Swerve < -.6f ? motion.Swerve : wish; motion.Wish = 0; }
                return gap;
            }
            // Whoever has begun to swing out keeps the line and does not turn back into the obstacle.
            wish = motion.Swerve < -.6f ? motion.Swerve : wish;
            motion.Wish = 0;
            motion.Behind = ahead.Car;
            return gap;
        }

        private float Distance(in Touch touch) => touch.Person >= 0 ? Quick(road[touch.Person].Pace) < .3f ? WaitBody : 1.5f : Fixed(Motions[touch.Car]) || Parking(Motions[touch.Car]) ? WaitBehind : touch.Facing > .5f ? Queue : touch.Facing < -.5f ? WaitFacing : 2;

        // The car in front needs some metres to stop as well.
        private float Following(in Motion motion, in Touch touch, float brake) => touch.Car >= 0 && !Rushing(motion) && touch.Facing > .5f && Motions[touch.Car].Speed > 0 ? Motions[touch.Car].Speed * Motions[touch.Car].Speed / (2 * brake) : 0;

        private bool Passable(in Motion motion, in Touch touch, float cruise)
        {
            if (touch.Person >= 0) return Quick(road[touch.Person].Pace) < .3f || Rushing(motion);
            ref var other = ref Motions[touch.Car];
            return Math.Abs(other.Speed) < .5f || Rushing(motion) && touch.Facing > .5f && other.Speed < cruise * .75f;
        }

        private static float Quick(Point pace) => (float)Math.Sqrt(pace.X * pace.X + pace.Z * pace.Z);

        // How far a driver goes to the side. Nobody overtakes a queue, but a small step past somebody who waits askew is fine.
        private float MostStep(in Motion motion, in Touch touch) =>
            touch.Person >= 0 || Rushing(motion) || Fixed(Motions[touch.Car]) || Parking(Motions[touch.Car]) || Math.Abs(motion.Swerve) > .6f ? -MostLeft : .9f;

        // The smallest side step that leads past the thing in the way.
        private bool StepAside(int vehicle, in Touch blocker, float sight, ref float wish, out float beyond)
        {
            ref var motion = ref Motions[vehicle];
            float range = sight + 12, most = MostStep(motion, blocker);
            if (motion.Wish != 0 && Passes(vehicle, motion.Wish, range, blocker, out beyond)) { wish = motion.Wish; return true; }
            // Counted in whole steps: added up, the widest one would be a hair too wide and never be tried.
            for (int step = 1; step <= (int)(most / SideStep + .5f); step++)
            {
                float side = step * SideStep;
                if (Passes(vehicle, -side, range, blocker, out beyond)) { wish = motion.Wish = -side; return true; }
                if (side <= MostRight && Passes(vehicle, side, range, blocker, out beyond)) { wish = motion.Wish = side; return true; }
            }
            beyond = 0;
            return false;
        }

        private bool Passes(int vehicle, float wish, float range, in Touch blocker, out float beyond)
        {
            ref var motion = ref Motions[vehicle];
            var touch = Sweep(vehicle, wish, range, blocker.Car, blocker.Person);
            beyond = float.MaxValue;
            if (touch.Passed == float.MaxValue || touch.Metres < touch.Passed) return false;
            bool committed = motion.Wish != 0 && Math.Abs(motion.Swerve) > Math.Abs(motion.Wish) * .2f;
            if (Math.Abs(wish) > 1 && !committed && !RoomBefore(vehicle, touch.Passed, blocker.Car >= 0 && !Fixed(Motions[blocker.Car]))) return false;
            if (OverTheMiddle(motion, wish, touch.Passed) && !committed && !Oncoming(vehicle, wish, touch.Passed)) return false;
            if (!touch.Free) beyond = Math.Max(1, touch.Metres - Distance(touch) + Following(motion, touch, BrakeOf(motion)));
            return true;
        }

        // Nobody comes to a stop at a red light while still in the wrong lane. Either the crossing is ours, or the car waits behind the obstacle.
        private bool RoomBefore(int vehicle, float passed, bool moving)
        {
            ref var motion = ref Motions[vehicle];
            if (motion.Gate >= motion.Path.JunctionCount) return true;
            ref var crossing = ref motion.Path.Junctions[motion.Gate];
            // With patience at an end, standing a little askew at the line is better than never getting past.
            if (crossing.Enter - motion.Along > passed + (moving || motion.Late < Rules.Frequency * 4 ? 7 : 1.5f)) return true;
            // Nobody overtakes on a crossing.
            if (moving) return false;
            if (motion.Held == crossing.Node + 1) return true;
            if (!MayEnter(motion, crossing) || !FreeCrossing(vehicle, crossing)) return false;
            motion.Held = crossing.Node + 1;
            return true;
        }

        // Whether this side step uses the other lane. Pulling out from the kerb is a side step as well, but a harmless one.
        private bool OverTheMiddle(in Motion motion, float wish, float passed)
        {
            int part = motion.Part;
            motion.Path.Pose(Math.Min(motion.Along + passed * .5f, motion.Path.Length), ref part, out var at, out var way);
            if (Math.Max(Math.Abs(way.X), Math.Abs(way.Z)) < .9f) return wish < -1.4f;
            bool alongX = Math.Abs(way.X) > Math.Abs(way.Z);
            float right = alongX ? -(at.Z - (float)Math.Round(at.Z / Streets.PitchZ) * Streets.PitchZ) * Math.Sign(way.X) : (at.X - (float)Math.Round(at.X / Streets.PitchX) * Streets.PitchX) * Math.Sign(way.Z);
            return right + wish < Streets.Lane - 1.4f;
        }

        // Whether the other lane stays free long enough.
        private bool Oncoming(int vehicle, float wish, float passed)
        {
            ref var motion = ref Motions[vehicle];
            // On a crossing that is ours nobody else comes the other way.
            if (motion.Held != 0 && motion.Gate < motion.Path.JunctionCount && motion.Along + passed > motion.Path.Junctions[motion.Gate].Enter && motion.Along + passed < motion.Path.Junctions[motion.Gate].Leave + 2) return true;
            float seconds = (passed + 6) / Math.Max(3.5f, motion.Speed);
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || Fixed(other)) continue;
                float ahead = (other.Location.X - motion.Location.X) * motion.Facing.X + (other.Location.Z - motion.Location.Z) * motion.Facing.Z;
                float side = (other.Location.X - motion.Location.X) * motion.Facing.Z - (other.Location.Z - motion.Location.Z) * motion.Facing.X + motion.Swerve;
                float facing = motion.Facing.X * other.Facing.X + motion.Facing.Z * other.Facing.Z;
                if (facing > -.3f || ahead < -2 || Math.Abs(side - wish) > Streets.HalfWidth * 2 + .06f) continue;
                if (ahead < passed + (other.Speed < .3f ? 4.5f : 8) + Streets.HalfLength + Math.Max(0, other.Speed) * seconds) return false;
            }
            return true;
        }

        // A frightened driver does not hold the wheel still, but only where there is room for it.
        private float Weave(int vehicle, float wish, float sight)
        {
            ref var motion = ref Motions[vehicle];
            float shaky = wish + (float)Math.Sin(Clock.Seconds * 2.6 + vehicle) * motion.Nerves * motion.Fear;
            return Sweep(vehicle, shaky, sight, -1, -1).Free ? shaky : wish;
        }

        private void Gather(int vehicle, float reach)
        {
            ref var motion = ref Motions[vehicle];
            nearCarCount = nearPeopleCount = 0;
            for (int o = 0; o < Motions.Length; o++)
            {
                if (o == vehicle || Motions[o].Path == null || Motions[o].Location.Distance(motion.Location) > reach || !Solid(vehicle, o)) continue;
                // Whoever stands closer than usual already must not look like a wall.
                nearRoom[nearCarCount] = Overlap(motion.Location, motion.Facing, Motions[o], SideRoom * 2) ? 0 : SideRoom;
                nearCars[nearCarCount++] = o;
            }
            for (int p = 0; p < roadCount; p++)
                if (road[p].At.Distance(motion.Location) < reach && !Overlap(motion.Location, motion.Facing, road[p].At, road[p].Half + .05f)) nearPeople[nearPeopleCount++] = p;
        }

        // Roll the car forward in the mind. With something to pass, the driver returns to the lane behind it.
        private Touch Sweep(int vehicle, float wish, float sight, int passCar, int passPerson)
        {
            ref var motion = ref Motions[vehicle];
            var touch = new Touch { Metres = float.MaxValue, Passed = float.MaxValue, Car = -1, Person = -1 };
            float swerve = motion.Swerve, slope = motion.Slope, end = Math.Min(sight, motion.Path.Length - motion.Along), pace = Math.Max(3.5f, motion.Speed), safe = 0;
            int part = motion.Part;
            bool tight = Tight(motion);
            for (float s = Stride; s < end + Stride; s += Stride)
            {
                float here = Math.Min(s, end), step = here - safe;
                if (step <= 0) break;
                Steer(ref swerve, ref slope, step, motion.Path.Length - motion.Along - here < Straighten(wish) || touch.Passed < float.MaxValue ? 0 : wish, tight);
                motion.Path.Pose(motion.Along + here, ref part, out var line, out var way);
                Place(line, way, swerve, slope, out var at, out var facing);
                if (Touches(vehicle, at, facing, here / pace, ref touch)) { touch.Metres = safe + step * .5f; return touch; }
                if (touch.Passed == float.MaxValue && (passCar >= 0 || passPerson >= 0) && Behind(at, facing, here / pace, passCar, passPerson)) touch.Passed = here;
                safe = here;
            }
            return touch;
        }

        private bool Behind(Point at, Point facing, float seconds, int car, int person)
        {
            var thing = person >= 0 ? road[person].At : Later(Motions[car], seconds);
            float half = person >= 0 ? road[person].Half : Streets.HalfLength;
            return (thing.X - at.X) * facing.X + (thing.Z - at.Z) * facing.Z < -(Streets.HalfLength + half + .3f);
        }

        private static Point Later(in Motion other, float seconds) => new Point(other.Location.X + other.Facing.X * other.Speed * seconds, other.Location.Z + other.Facing.Z * other.Speed * seconds);

        private bool Touches(int vehicle, Point at, Point facing, float seconds, ref Touch touch)
        {
            bool rushing = Rushing(Motions[vehicle]);
            for (int k = 0; k < nearCarCount; k++)
            {
                ref var other = ref Motions[nearCars[k]];
                if (onlyFixed && !Fixed(other)) continue;
                float same = facing.X * other.Facing.X + facing.Z * other.Facing.Z;
                // The car in front may brake at any moment, so it counts where it is now. Everybody else keeps moving.
                var where = same > .5f && !rushing ? other.Location : Later(other, Math.Min(seconds, 2));
                if (!Overlap(at, facing, Streets.HalfLength, Streets.HalfWidth + nearRoom[k], where, other.Facing, Streets.HalfLength, Streets.HalfWidth)) continue;
                touch.Car = nearCars[k];
                touch.Facing = same;
                return true;
            }
            for (int k = 0; k < nearPeopleCount; k++)
            {
                ref var person = ref road[nearPeople[k]];
                float wait = Math.Min(seconds, 1.2f);
                if (!Overlap(at, facing, person.At, person.Half + .05f) && !Overlap(at, facing, new Point(person.At.X + person.Pace.X * wait, person.At.Z + person.Pace.Z * wait), person.Half + .05f)) continue;
                touch.Person = nearPeople[k];
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- crossings
        // Metres per second at which this driver may approach the next crossing.
        private float Crossing(int vehicle, float brake)
        {
            ref var motion = ref Motions[vehicle];
            var path = motion.Path;
            while (motion.Gate < path.JunctionCount && path.Junctions[motion.Gate].Leave <= motion.Along)
            {
                motion.Gate++;
                motion.Held = 0;
            }
            if (motion.Gate >= path.JunctionCount) { motion.Held = 0; return float.MaxValue; }
            ref var crossing = ref path.Junctions[motion.Gate];
            float ahead = crossing.Enter - motion.Along, stopping = motion.Speed * motion.Speed / (2 * brake);
            if (motion.Held == crossing.Node + 1)
            {
                // The light may change again before the line. Whoever can still stop does.
                if (ahead < .3f || stopping / 1.7f > ahead + .2f || MayEnter(motion, crossing) || Math.Abs(motion.Swerve) > 1) return float.MaxValue;
                motion.Held = 0;
            }
            else if (motion.Held != 0) motion.Held = 0;
            if (ahead > stopping + 8) return float.MaxValue;
            // Whoever only has to pull the tail out of a crossing does not ask for it again. Everybody else waits for exactly that.
            if (ahead < .3f && crossing.Leave - motion.Along < 6)
            {
                motion.Held = crossing.Node + 1;
                return float.MaxValue;
            }
            if (MayEnter(motion, crossing) && FreeCrossing(vehicle, crossing))
            {
                motion.Held = crossing.Node + 1;
                return float.MaxValue;
            }
            return Pace(ahead, brake);
        }

        // Right turns may be taken on red, like any driver of 1931 would. Whoever is inside another vehicle has to get out of it first of all.
        private bool MayEnter(in Motion motion, in Junction crossing) => Rushing(motion) || motion.Ghost > 0 || crossing.Right || Green(StreetPlanner.AlongX(crossing.In)) || Pushed(motion);

        // A siren right behind us: everybody in front of it clears the lane, even at a red light.
        private bool Pushed(in Motion motion)
        {
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (!other.Siren || other.Path == null || other.Facing.X * motion.Facing.X + other.Facing.Z * motion.Facing.Z < .7f) continue;
                float dx = motion.Location.X - other.Location.X, dz = motion.Location.Z - other.Location.Z, ahead = dx * motion.Facing.X + dz * motion.Facing.Z;
                if (ahead > 3 && ahead < 16 && Math.Abs(dx * motion.Facing.Z - dz * motion.Facing.X) < 2) return true;
            }
            return false;
        }

        // Standing behind somebody who only waits for the light is no trouble. Standing behind somebody who is stuck is.
        private bool InTrouble(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            if (motion.Blocked == 0) return false;
            if (motion.Speed >= .1f || motion.Behind < 0) return true;
            ref var other = ref Motions[motion.Behind];
            return other.Path == null || other.Parked || other.Blocked > 0;
        }

        private bool FreeCrossing(int vehicle, in Junction crossing)
        {
            ref var motion = ref Motions[vehicle];
            if (motion.Ghost > 0) return true;
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || other.Gate >= other.Path.JunctionCount) continue;
                ref var theirs = ref other.Path.Junctions[other.Gate];
                if (theirs.Node != crossing.Node) continue;
                if (other.Held == crossing.Node + 1) { if (other.Blocked < Rules.Frequency * 3 && InConflict(crossing, theirs)) return false; }
                // The siren comes first, even before it is there.
                else if (other.Siren && (!motion.Siren || o < vehicle) && (other.Speed > 1 || theirs.Enter - other.Along < 3 && other.Still < Rules.Frequency * 15) && theirs.Enter - other.Along < SirenReach && theirs.In != crossing.In) return false;
            }
            return ExitFree(vehicle, crossing);
        }

        // Two streams that would cut through each other. Same direction is an ordinary queue.
        private static bool InConflict(in Junction a, in Junction b)
        {
            if (a.In == b.In) return false;
            if (a.Out == b.Out) return true;
            if (a.Right || b.Right) return false;
            return a.Left || b.Left || a.In != StreetPlanner.Opposite(b.In);
        }

        // Nobody enters a crossing without room behind it.
        private bool ExitFree(int vehicle, in Junction crossing)
        {
            ref var motion = ref Motions[vehicle];
            for (int look = 0; look < 2; look++)
            {
                int part = motion.Part;
                motion.Path.Pose(crossing.Leave - 3 + look * 5, ref part, out var at, out var way);
                for (int o = 0; o < Motions.Length; o++)
                    if (o != vehicle && Motions[o].Path != null && Math.Abs(Motions[o].Speed) < 1 && !Fixed(Motions[o]) && Overlap(at, way, Motions[o], .5f)) return false;
            }
            return true;
        }

        // Two drivers who both want to leave the kerb must not wait for each other.
        private static bool PullsOut(in Motion other) => other.Along <= 1.5f && !other.Path.Parts[0].Lane;

        // Pulling out from the kerb: traffic in the lane goes first.
        private bool Yields(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            if (motion.Along > 1.5f || motion.Speed > .5f || Rushing(motion) || motion.Path.Count < 2 || motion.Path.Parts[0].Lane) return false;
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || other.Parked || other.Facing.X * motion.Facing.X + other.Facing.Z * motion.Facing.Z < .7f) continue;
                float behind = (motion.Location.X - other.Location.X) * motion.Facing.X + (motion.Location.Z - other.Location.Z) * motion.Facing.Z;
                float side = Math.Abs((motion.Location.X - other.Location.X) * motion.Facing.Z - (motion.Location.Z - other.Location.Z) * motion.Facing.X);
                // Somebody who waits at the red light right beside us or just in front goes first as well.
                if (other.Speed < .5f ? behind > -9 && behind < 5.5f && side < 3.4f && motion.Along < .3f && other.Blocked == 0 && motion.Still < Rules.Frequency * 25 && !PullsOut(other) : behind > -3 && behind < 7 + other.Speed * 2.6f && side < 4.5f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- held up
        // After a while somebody has to do something: ask a soldier to step aside, or back up and try again.
        private void Untangle(int vehicle, bool refused)
        {
            ref var motion = ref Motions[vehicle];
            int second = Rules.Frequency;
            if (motion.Blocked < second) return;
            var ahead = Sweep(vehicle, motion.Wish, 12, -1, -1);
            if (ahead.Free) ahead = Sweep(vehicle, 0, 12, -1, -1);
            if (refused) { ahead = new Touch { Car = struckCar, Person = struckPerson, Passed = float.MaxValue }; if (struckCar >= 0) ahead.Facing = Motions[struckCar].Facing.X * motion.Facing.X + Motions[struckCar].Facing.Z * motion.Facing.Z; }
            if (ahead.Free) return;
            bool person = ahead.Person >= 0, wall = person ? Quick(road[ahead.Person].Pace) < .3f : Fixed(Motions[ahead.Car]);
            if (person && road[ahead.Person].Member >= 0) MakeWay(road[ahead.Person].Member, motion);
            if (person && road[ahead.Person].Body >= 0 && motion.Late > second * PullAfter) DragAside(road[ahead.Person].Body);
            // Somebody who lies beside a parked car closes the gap just as well.
            if (wall && !person && motion.Late > second * PullAfter) ClearTheGap(motion);
            // Close to the goal nobody backs up for a parked car. The last metres are walked.
            if (vehicle >= Trucks.Length && motion.Path.Length - motion.Along < 16) return;
            float room = person ? WaitBody : WaitBehind;
            if (wall && ahead.Metres < room - .5f && motion.Blocked % (second * 3) == 0) motion.Backing = room + 1 - ahead.Metres;
            // Nose to nose: the one with the higher number loses patience first.
            else if (!person && !wall && ahead.Facing >= .3f && Motions[ahead.Car].Blocked > second && motion.Blocked % (second * 5) == second * 2 && InFront(motion, Motions[ahead.Car].Location)) motion.Backing = 4;
            else if (!person && !wall && ahead.Facing < .3f && Motions[ahead.Car].Speed < .3f && motion.Blocked % (second * 20) == second * 5 + (Motions.Length - vehicle) * second / 2) motion.Backing = 7;
        }

        private void ClearTheGap(in Motion motion)
        {
            for (int p = 0; p < roadCount; p++)
            {
                if (road[p].Body < 0) continue;
                float dx = road[p].At.X - motion.Location.X, dz = road[p].At.Z - motion.Location.Z, ahead = dx * motion.Facing.X + dz * motion.Facing.Z;
                if (ahead > 0 && ahead < 14 && Math.Abs(dx * motion.Facing.Z - dz * motion.Facing.X) < 4.5f) DragAside(road[p].Body);
            }
        }

        // Two cars going the same way got wedged side by side. The one a little behind gives in.
        private static bool InFront(in Motion motion, Point other) => (other.X - motion.Location.X) * motion.Facing.X + (other.Z - motion.Location.Z) * motion.Facing.Z > 0;

        // The very last way out of a jam, after all the polite ones: for a few seconds a driver looks through others who are stuck as well.
        // People, parked vehicles and wrecks stay solid. SqueezeCount tells how often.
        private void Squeeze(ref Motion motion)
        {
            int second = Rules.Frequency;
            // It ends beside the other one and never inside, or both would be locked together for good.
            if (motion.Ghost > 1 || motion.Ghost == 1 && !Inside(motion)) { motion.Ghost--; return; }
            if (motion.Ghost > 0) return;
            if (motion.Late < second * WedgedAfter || !InKnot(motion)) return;
            motion.Squeezed = (int)Clock.Ticks;
            motion.Ghost = second * 5;
            motion.Late = motion.Still = 0;
            motion.Backing = motion.Courtesy = 0;       // no time for manners any more
            SqueezeCount++;
        }

        // Everybody in a circle waits for the next one. One after the other tries to back up and lets the rest go first.
        private void Unknot(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            int second = Rules.Frequency;
            if (motion.Late < second * KnotAfter || motion.Speed > .1f || motion.Backing > 0 || Clock.Ticks % second != 0 || Clock.Ticks < motion.Courtesy || !InKnot(motion)) return;
            // Whoever has the most room behind gives way. Equal chances go to the higher number, so that never two of them back up at once.
            float mine = RoomBehind(vehicle);
            if (mine < 1.2f) { if (motion.Late > second * AskAfter) AskBehind(vehicle); return; }
            int next = motion.Behind;
            for (int step = 0; step < Motions.Length && next != vehicle; step++)
            {
                if (Motions[next].Backing > 0 || Clock.Ticks < Motions[next].Courtesy) return;
                float theirs = RoomBehind(next);
                if (Clock.Ticks >= Motions[next].Gave && Clock.Ticks < motion.Gave && theirs >= 1.2f) return;
                if (Clock.Ticks >= Motions[next].Gave == Clock.Ticks >= motion.Gave && (theirs > mine || theirs == mine && next > vehicle)) return;
                next = Motions[next].Behind;
            }
            motion.Backing = mine;
            motion.Courtesy = (int)Clock.Ticks + second * 9;
            motion.Gave = (int)Clock.Ticks + second * 25;
        }

        // No room to back up, because others queue behind. The last one of them makes some.
        private void AskBehind(int vehicle)
        {
            int last = vehicle;
            for (int step = 0; step < 4; step++)
            {
                int follower = Follower(last);
                if (follower < 0 || Motions[follower].Backing > 0 || Motions[follower].Speed > .1f) return;
                float room = RoomBehind(follower);
                last = follower;
                if (room < 1.2f) continue;
                Motions[follower].Backing = Math.Min(room, 5);
                Motions[follower].Courtesy = (int)Clock.Ticks + Rules.Frequency * 9;
                return;
            }
        }

        // Whoever stands right behind this vehicle, or -1.
        private int Follower(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || other.Parked || other.Facing.X * motion.Facing.X + other.Facing.Z * motion.Facing.Z < .5f) continue;
                float dx = motion.Location.X - other.Location.X, dz = motion.Location.Z - other.Location.Z, behind = dx * motion.Facing.X + dz * motion.Facing.Z;
                if (behind > 2 && behind < 8 && Math.Abs(dx * motion.Facing.Z - dz * motion.Facing.X) < 2) return o;
            }
            return -1;
        }

        // Metres this driver could back up now, on the own line and without touching anybody.
        private float RoomBehind(int vehicle)
        {
            const float step = .6f, most = 7.2f;
            var probe = Motions[vehicle];
            float least = LeastAlong(probe), free = 0;
            while (free < most && probe.Along - step >= least)
            {
                Reverse(ref probe, -step);
                for (int o = 0; o < Motions.Length; o++)
                    if (o != vehicle && Motions[o].Path != null && Overlap(probe.Location, probe.Facing, Motions[o], .15f) && !Overlap(Motions[vehicle].Location, Motions[vehicle].Facing, Motions[o], .15f)) return free;
                for (int p = 0; p < roadCount; p++) if (Overlap(probe.Location, probe.Facing, road[p].At, .5f)) return free;
                free += step;
            }
            return free;
        }

        // How far back the line of a trip leads.
        private static float LeastAlong(in Motion motion)
        {
            float least = motion.Path.Parts[0].Curve == 0 ? -7 : -3;
            return motion.Gate > 0 ? Math.Max(least, motion.Path.Junctions[motion.Gate - 1].Leave + 2) : least;
        }

        private static void Reverse(ref Motion motion, float metres)
        {
            motion.Along += metres;
            if (motion.Along < motion.Path.Parts[Math.Min(motion.Part, motion.Path.Count - 1)].Start) motion.Part = 0;
            motion.Path.Pose(motion.Along, ref motion.Part, out var at, out var way);
            motion.Slope *= 1 + .8f * metres;           // the wheel comes straight again
            motion.Swerve += motion.Slope * metres;
            Place(at, way, motion.Swerve, motion.Slope, out motion.Location, out motion.Facing);
        }

        // Everybody waits for somebody, and the last one waits for the first. Only then is there no polite way out.
        // Whoever stands behind a parked car, a body or a red light just needs more patience.
        private bool InKnot(in Motion motion)
        {
            int next = motion.Behind;
            for (int step = 0; step < Motions.Length && next >= 0; step++)
            {
                ref var other = ref Motions[next];
                if (other.Path == null || other.Parked || other.Speed > .1f || other.Ghost > 0) return false;
                if (other.Path == motion.Path) return true;
                next = other.Behind;
            }
            return false;
        }

        // Two cars that went through each other the same way would drive on as one. The one behind lets the other go.
        private bool Trails(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            for (int o = 0; o < Motions.Length; o++)
            {
                ref var other = ref Motions[o];
                if (o == vehicle || other.Path == null || other.Parked || !Merged(motion) && !Merged(other) || !Overlap(motion.Location, motion.Facing, other, .3f)) continue;
                // The one that has to get out drives, the other one stands still for it.
                if (motion.Ghost > 0 != other.Ghost > 0) { if (other.Ghost > 0 && !Halted(other)) return true; continue; }
                if (other.Facing.X * motion.Facing.X + other.Facing.Z * motion.Facing.Z < .7f) continue;
                float ahead = (other.Location.X - motion.Location.X) * motion.Facing.X + (other.Location.Z - motion.Location.Z) * motion.Facing.Z;
                if (ahead > .3f || ahead > -.3f && o < vehicle) return true;
            }
            return false;
        }

        // Whether this vehicle went through somebody within the last minute.
        private bool Merged(in Motion motion) => motion.Squeezed > 0 && Clock.Ticks < motion.Squeezed + Rules.Frequency * 60;

        private bool Inside(in Motion motion)
        {
            for (int o = 0; o < Motions.Length; o++)
                if (Motions[o].Path != null && Motions[o].Path != motion.Path && Motions[o].Location.Distance(motion.Location) < 6 && Overlap(motion.Location, motion.Facing, Motions[o], .05f)) return true;
            return false;
        }

        /// <summary>How often a jam had to be solved by letting two stuck vehicles pass through each other.</summary>
        internal int SqueezeCount { get; private set; }

        // It wanted to drive out of somebody and something else stopped it, a body in the road for example. Then the other one leaves instead.
        private bool Halted(in Motion motion) => motion.Ghost > 0 && motion.Still > Rules.Frequency;

        private bool Solid(int driver, int other) => Motions[driver].Ghost == 0 && !Halted(Motions[other]) || Motions[other].Parked;

        private void BackUp(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            motion.Parked = false;
            motion.Speed = Math.Max(-1.5f, Math.Min(motion.Speed, 0) - Streets.Pull * .6f * Clock.Step);
            float metres = motion.Speed * Clock.Step;
            if (motion.Along + metres < LeastAlong(motion) || !ClearBehind(vehicle)) { StopBacking(ref motion); return; }
            motion.Backing += metres;
            var before = motion;
            Reverse(ref motion, metres);
            if (Collides(vehicle, before)) { motion = before; StopBacking(ref motion); return; }
            if (motion.Backing <= 0) StopBacking(ref motion);
        }

        private static void StopBacking(ref Motion motion)
        {
            motion.Speed = motion.Backing = 0;
            motion.Blocked = 1;
        }

        private bool ClearBehind(int vehicle)
        {
            ref var motion = ref Motions[vehicle];
            var at = new Point(motion.Location.X - motion.Facing.X, motion.Location.Z - motion.Facing.Z);
            for (int o = 0; o < Motions.Length; o++) if (o != vehicle && Motions[o].Path != null && Overlap(at, motion.Facing, Motions[o], .1f) && !Overlap(motion.Location, motion.Facing, Motions[o], .1f)) return false;
            for (int p = 0; p < roadCount; p++) if (Overlap(at, motion.Facing, road[p].At, .5f)) return false;
            return true;
        }

        // An idle soldier in front of a radiator takes a step to the side.
        private void MakeWay(int member, in Motion motion)
        {
            ref var actor = ref Crew[member];
            // Whoever walks is on the way out of here already. Pushing would only hold them up.
            if (actor.Travelling || Foe(member) >= 0 || RideOf(member) >= 0 || actor.Order == Order.Job && Tasks[member].Started > 0) return;
            var aside = Pavement(actor.Location);
            if (actor.Order == Order.Move)
            {
                // Waiting is just as well on the pavement.
                actor.Goal = aside;
                actor.Travelling = true;
                return;
            }
            float dx = aside.X - actor.Location.X, dz = aside.Z - actor.Location.Z, far = (float)Math.Sqrt(dx * dx + dz * dz), metres = Math.Min(far, 1.4f * Clock.Step);
            if (far > .01f) actor.Location = new Point(actor.Location.X + dx / far * metres, actor.Location.Z + dz / far * metres);
        }

        // No way past somebody who lies in the road: the driver pulls them to the kerb, slowly. Once begun, it is done to the end.
        private void DragAside(int body) => dragged[body] = Casualties[body].Stage == CasualtyStage.Lying;

        private void Drag(int body)
        {
            ref var casualty = ref Casualties[body];
            var aside = Pavement(casualty.Where);
            float far = aside.Distance(casualty.Where), share = Math.Min(1, DragPace * Clock.Step / Math.Max(.01f, far));
            if (far < .05f || casualty.Stage != CasualtyStage.Lying) { dragged[body] = false; return; }
            casualty.Where = new Point(casualty.Where.X + (aside.X - casualty.Where.X) * share, casualty.Where.Z + (aside.Z - casualty.Where.Z) * share);
            if (casualty.Kind == Aim.Resident && Residents != null && (uint)casualty.Who < Residents.Length) Residents[casualty.Who].Location = casualty.Where;
            else if (casualty.Kind == Aim.Person && (uint)casualty.Who < Crew.Length) Crew[casualty.Who].Location = casualty.Where;
        }

        // The nearest place beside the road.
        private Point Pavement(Point at)
        {
            float x = at.X - (float)Math.Round(at.X / Streets.PitchX) * Streets.PitchX, z = at.Z - (float)Math.Round(at.Z / Streets.PitchZ) * Streets.PitchZ;
            float offX = Math.Max(0, OffRoad - Math.Abs(x)), offZ = Math.Max(0, OffRoad - Math.Abs(z));
            bool onX = offZ > 0, onZ = offX > 0;
            return new Point(at.X + (onZ ? x < 0 ? -offX : offX : 0), at.Z + (onX ? z < 0 ? -offZ : offZ : 0));
        }
    }
}
