using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// Civilians walking the sidewalks. Each one walks round a block from corner to corner, crosses at the corners,
    /// goes home or to work and comes out again. The simulation owns these positions, so a job always finds the real person.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float Reached = .02f;         // metres at which a walker counts as arrived
        private const int DispatchEvery = 4;        // ticks between two people stepping out of a door

        private enum Gait : byte { Inside, Walk, Wait, Cross, Approach, Enter, Leave, Hold }

        // One walker stands near one corner of one block. Every move leads to a neighbouring corner or to a door.
        private struct Walker
        {
            internal int BlockX, BlockZ, SideX, SideZ;
            internal Gait Gait;
            internal bool AlongX, Joining, Retire;  // crossing direction, still walking onto the sidewalk, asked to go in at the next corner
            internal float Pace, Drift;
            internal Point Goal;
            internal int Errand;                    // doorway to walk to, or -1
            internal int Inside;                    // doorway the person last went through
            internal int Until, Panic, Next;        // end of the stroll, end of a panic, earliest time out again
            internal int HeldBy;                    // soldier who keeps the person standing, or -1
        }

        // A street door with the block side it opens to. Houses first, then the addresses.
        private struct Doorway
        {
            internal int BlockX, BlockZ, Side;      // side 0 west, 1 east, 2 south, 3 north
            internal Point Door;
        }

        private Walker[] walkers;
        private Doorway[] doorways;
        private int[] bodyUser;                     // civilian outdoors with each street body, or -1
        private int[] lookStart, lookPeople;        // civilians per street body, packed
        private int[] kept;                         // tick until which a street body waits for the person a soldier is about to visit
        private int lowBlock, highBlock, dispatchCursor;

        // ---------------------------------------------------------------- setup
        private void OpenStreets()
        {
            int count = Residents.Length;
            lowBlock = -town.Blocks;
            highBlock = town.Blocks - 1;
            doorways = new Doorway[Houses.Length + Marks.Length];
            for (int h = 0; h < Houses.Length; h++) doorways[h] = Locate(Houses[h].Door);
            for (int m = 0; m < Marks.Length; m++) doorways[Houses.Length + m] = Locate(Marks[m].Door);
            walkers = new Walker[count];
            for (int r = 0; r < count; r++)
                walkers[r] = new Walker
                {
                    Pace = town.MinPace + (town.MaxPace - town.MinPace) * Draw(1000) / 1000f, Drift = town.Drift * (Draw(2001) - 1000) / 1000f,
                    Errand = -1, HeldBy = -1, Inside = Residents[r].Home
                };
            bodyUser = Filled(town.Bodies);
            kept = new int[town.Bodies];
            lookStart = new int[town.Bodies + 1];
            lookPeople = new int[count];
            for (int r = 0; r < count; r++) lookStart[Residents[r].Look + 1]++;
            for (int s = 0; s < town.Bodies; s++) lookStart[s + 1] += lookStart[s];
            var fill = (int[])lookStart.Clone();
            for (int r = 0; r < count; r++) lookPeople[fill[Residents[r].Look]++] = r;
        }

        // The block and side a door opens to.
        private Doorway Locate(Point door)
        {
            int bx = (int)Math.Floor(door.X / town.PitchX), bz = (int)Math.Floor(door.Z / town.PitchZ);
            float west = door.X - bx * town.PitchX, east = (bx + 1) * town.PitchX - door.X, south = door.Z - bz * town.PitchZ, north = (bz + 1) * town.PitchZ - door.Z;
            int side = 0;
            float least = west;
            if (east < least) { least = east; side = 1; }
            if (south < least) { least = south; side = 2; }
            if (north < least) side = 3;
            return new Doorway { BlockX = Math.Max(lowBlock, Math.Min(highBlock, bx)), BlockZ = Math.Max(lowBlock, Math.Min(highBlock, bz)), Side = side, Door = door };
        }

        // Indoors at home, or behind the counter for a keeper.
        private void Settle(int r)
        {
            ref var person = ref Residents[r];
            ref var walker = ref walkers[r];
            LeaveBody(r);
            walker.Inside = IsKeeper(r) ? AddressDoorway(affairs[r].Shop) : person.Home;
            walker.Gait = Gait.Inside;
            walker.Errand = -1;
            walker.Retire = false;
            walker.Next = (int)Clock.Ticks + Draw(town.RestTicks);
            person.Place = Whereabouts.Indoors;
            person.Location = doorways[walker.Inside].Door;
        }

        // At the start the street is already busy: people stand somewhere along their sidewalk.
        private void FillStreets()
        {
            int limit = Math.Min(StreetLimit, town.Bodies);
            for (int look = 0; look < limit; look++)
            {
                int r = Candidate(look, false);
                if (r < 0) continue;
                ComeOut(r);
                ref var walker = ref walkers[r];
                var from = CornerAt(walker.BlockX, walker.BlockZ, walker.SideX, -walker.SideZ, walker.Drift);
                var to = CornerAt(walker.BlockX, walker.BlockZ, walker.SideX, walker.SideZ, walker.Drift);
                float share = Draw(1000) / 1000f;
                Residents[r].Location = new Point(from.X + (to.X - from.X) * share, from.Z + (to.Z - from.Z) * share);
                walker.Gait = Gait.Walk;
                walker.Goal = to;
            }
        }

        // ---------------------------------------------------------------- bodies
        private bool BodyFree(int r) => bodyUser[Residents[r].Look] < 0 || bodyUser[Residents[r].Look] == r;
        private void TakeBody(int r) => bodyUser[Residents[r].Look] = r;
        private void LeaveBody(int r)
        {
            if (bodyUser != null && bodyUser[Residents[r].Look] == r) bodyUser[Residents[r].Look] = -1;
        }

        // ---------------------------------------------------------------- every tick
        private void WalkStreets()
        {
            int limit = Math.Max(0, Math.Min(StreetLimit, town.Bodies));
            for (int look = 0; look < town.Bodies; look++)
            {
                int r = bodyUser[look];
                if (r < 0) continue;
                // Somebody else carried the person off, for example on a stretcher.
                if (Residents[r].Place is Whereabouts.Indoors or Whereabouts.Cellar or Whereabouts.Ward) bodyUser[look] = -1;
                else Step(r, look >= limit);
            }
            if (Clock.Ticks % DispatchEvery == 0) Dispatch(limit);
        }

        // One free street body gets a person from indoors.
        private void Dispatch(int limit)
        {
            for (int i = 0; i < limit; i++)
            {
                int look = (dispatchCursor + i) % limit;
                if (bodyUser[look] >= 0 || kept[look] >= Clock.Ticks) continue;
                dispatchCursor = look + 1;
                int r = Candidate(look, true);
                if (r >= 0) ComeOut(r);
                return;
            }
        }

        // Somebody with this body who is at home, well and rested.
        private int Candidate(int look, bool rested)
        {
            int first = lookStart[look], count = lookStart[look + 1] - first;
            if (count == 0) return -1;
            int start = Draw(count), now = (int)Clock.Ticks;
            for (int i = 0; i < count; i++)
            {
                int r = lookPeople[first + (start + i) % count];
                if (Residents[r].Place == Whereabouts.Indoors && Residents[r].Life == Life.Well && !IsKeeper(r) && (!rested || now >= walkers[r].Next)) return r;
            }
            return -1;
        }

        private void ComeOut(int r)
        {
            ref var walker = ref walkers[r];
            var door = doorways[walker.Inside];
            walker.BlockX = door.BlockX;
            walker.BlockZ = door.BlockZ;
            walker.SideX = door.Side == 0 ? -1 : door.Side == 1 ? 1 : Draw(2) == 0 ? -1 : 1;
            walker.SideZ = door.Side == 2 ? -1 : door.Side == 3 ? 1 : Draw(2) == 0 ? -1 : 1;
            walker.Goal = Spot(door, walker.Drift);
            walker.Gait = Gait.Leave;
            walker.Errand = -1;
            walker.Retire = walker.Joining = false;
            walker.Panic = 0;
            walker.Until = (int)Clock.Ticks + town.MinStroll + Draw(town.MaxStroll - town.MinStroll + 1);
            Residents[r].Place = Whereabouts.Street;
            Residents[r].Location = door.Door;
            TakeBody(r);
        }

        private void Step(int r, bool over)
        {
            ref var person = ref Residents[r];
            ref var walker = ref walkers[r];
            if (person.Place != Whereabouts.Street) return;
            if (walker.Gait == Gait.Hold)
            {
                if (StillHeld(r)) return;
                Rejoin(r);
            }
            int now = (int)Clock.Ticks;
            if (walker.Gait == Gait.Wait)
            {
                if (now < walker.Panic) CancelCrossing(ref walker);                 // nobody waits for a green light under fire
                else if (MayGo(walker.AlongX)) walker.Gait = Gait.Cross;
                else return;
            }
            float pace = now < walker.Panic ? town.Flight : person.Life == Life.Hurt ? walker.Pace * town.Limp : walker.Pace;
            person.Location = person.Location.Travel(walker.Goal, pace * Clock.Step);
            if (person.Location.Distance(walker.Goal) > Reached) return;
            Arrive(r, over);
        }

        private bool StillHeld(int r)
        {
            int member = walkers[r].HeldBy;
            return member >= 0 && Tasks[member].Active && Tasks[member].Aim == Aim.Resident && Tasks[member].Who == r;
        }

        private bool MayGo(bool alongX) => MayCross != null ? MayCross(alongX) : Streets == null || SafeToCross(alongX);

        private void Arrive(int r, bool over)
        {
            ref var walker = ref walkers[r];
            switch (walker.Gait)
            {
                case Gait.Leave:
                    walker.Goal = CornerAt(walker);
                    walker.Gait = Gait.Walk;
                    return;
                case Gait.Approach:
                    walker.Goal = doorways[walker.Errand].Door;
                    walker.Gait = Gait.Enter;
                    return;
                case Gait.Enter:
                    GoIn(r, walker.Errand);
                    return;
            }
            if (walker.Joining)
            {
                walker.Joining = false;
                walker.Goal = CornerAt(walker);
                walker.Gait = Gait.Walk;
                return;
            }
            // Fewer bodies on the street now, or somebody else needs this face: in at the corner.
            if (over || walker.Retire) { GoIn(r, IsKeeper(r) ? AddressDoorway(affairs[r].Shop) : Residents[r].Home); return; }
            Choose(r);
        }

        private void GoIn(int r, int doorway)
        {
            ref var walker = ref walkers[r];
            ref var person = ref Residents[r];
            // An heir walking to the shop stays there.
            if (doorway < 0) doorway = person.Home;
            walker.Inside = doorway;
            walker.Gait = Gait.Inside;
            walker.Errand = -1;
            walker.Retire = false;
            walker.Next = (int)Clock.Ticks + town.RestTicks / 2 + Draw(town.RestTicks + 1);
            person.Place = Whereabouts.Indoors;
            person.Location = doorways[doorway].Door;
            LeaveBody(r);
        }

        // At a corner: walk home or to work when the stroll is over, otherwise carry on round the block or cross.
        private void Choose(int r)
        {
            ref var walker = ref walkers[r];
            int now = (int)Clock.Ticks;
            bool panic = now < walker.Panic;
            if (walker.Errand < 0 && now >= walker.Until) walker.Errand = NextDoor(r);
            if (walker.Errand >= 0) { Head(ref walker, panic); return; }
            walker.AlongX = Draw(2) == 0;
            walker.Gait = Gait.Walk;
            bool central = Central(Residents[r].Look);
            int low = central ? -1 : lowBlock, high = central ? 0 : highBlock;
            if (!panic && Draw(100) < town.CrossPercent)
            {
                int next = walker.AlongX ? walker.BlockX + walker.SideX : walker.BlockZ + walker.SideZ;
                if (next >= low && next <= high) { CrossOver(ref walker, walker.AlongX, true); return; }
            }
            // Avenues are the long sides, so turning into one is the more likely choice.
            if (Draw(100) < 60) walker.SideZ = -walker.SideZ;
            else walker.SideX = -walker.SideX;
            walker.Goal = CornerAt(walker);
        }

        // Employees go to work after a walk at home and home after work. Everybody else goes home.
        private int NextDoor(int r)
        {
            ref var person = ref Residents[r];
            if (IsKeeper(r)) return AddressDoorway(affairs[r].Shop);
            return person.Work >= 0 && walkers[r].Inside == person.Home ? AddressDoorway(person.Work) : person.Home;
        }

        // One corner closer to the door of the errand.
        private void Head(ref Walker walker, bool panic)
        {
            var door = doorways[walker.Errand];
            walker.Gait = Gait.Walk;
            if (walker.BlockX == door.BlockX && walker.BlockZ == door.BlockZ)
            {
                bool beside = door.Side == 0 ? walker.SideX < 0 : door.Side == 1 ? walker.SideX > 0 : door.Side == 2 ? walker.SideZ < 0 : walker.SideZ > 0;
                if (beside) { walker.Goal = Spot(door, walker.Drift); walker.Gait = Gait.Approach; return; }
                if (door.Side <= 1) walker.SideX = -walker.SideX;
                else walker.SideZ = -walker.SideZ;
                walker.Goal = CornerAt(walker);
                return;
            }
            int dx = Math.Sign(door.BlockX - walker.BlockX), dz = Math.Sign(door.BlockZ - walker.BlockZ);
            if (dx != 0 && walker.SideX == dx) { CrossOver(ref walker, true, !panic); return; }
            if (dz != 0 && walker.SideZ == dz) { CrossOver(ref walker, false, !panic); return; }
            if (dx != 0) walker.SideX = dx;
            else walker.SideZ = dz;
            walker.Goal = CornerAt(walker);
        }

        private void CrossOver(ref Walker walker, bool alongX, bool wait)
        {
            if (alongX) { walker.BlockX += walker.SideX; walker.SideX = -walker.SideX; }
            else { walker.BlockZ += walker.SideZ; walker.SideZ = -walker.SideZ; }
            walker.AlongX = alongX;
            walker.Goal = CornerAt(walker);
            walker.Gait = wait ? Gait.Wait : Gait.Cross;
        }

        // Back to the corner the person is standing on.
        private void CancelCrossing(ref Walker walker)
        {
            if (walker.AlongX) { walker.BlockX += walker.SideX; walker.SideX = -walker.SideX; }
            else { walker.BlockZ += walker.SideZ; walker.SideZ = -walker.SideZ; }
            walker.Goal = CornerAt(walker);
            walker.Gait = Gait.Walk;
        }

        // ---------------------------------------------------------------- geometry
        private Point CornerAt(in Walker walker) => CornerAt(walker.BlockX, walker.BlockZ, walker.SideX, walker.SideZ, walker.Drift);

        private Point CornerAt(int blockX, int blockZ, int sideX, int sideZ, float drift) =>
            new Point((blockX + .5f) * town.PitchX + sideX * (town.PitchX / 2 - town.WalkLine - drift), (blockZ + .5f) * town.PitchZ + sideZ * (town.PitchZ / 2 - town.WalkLine - drift));

        // Where the walking line passes a door.
        private Point Spot(in Doorway door, float drift)
        {
            var low = CornerAt(door.BlockX, door.BlockZ, -1, -1, drift);
            var high = CornerAt(door.BlockX, door.BlockZ, 1, 1, drift);
            float x = Math.Max(low.X, Math.Min(high.X, door.Door.X)), z = Math.Max(low.Z, Math.Min(high.Z, door.Door.Z));
            return door.Side switch { 0 => new Point(low.X, z), 1 => new Point(high.X, z), 2 => new Point(x, low.Z), _ => new Point(x, high.Z) };
        }

        // Back onto the sidewalk from wherever the person stands: after a fright, a telephone call or a beating.
        private void Rejoin(int r)
        {
            ref var walker = ref walkers[r];
            var at = Residents[r].Location;
            walker.BlockX = Math.Max(lowBlock, Math.Min(highBlock, (int)Math.Floor(at.X / town.PitchX)));
            walker.BlockZ = Math.Max(lowBlock, Math.Min(highBlock, (int)Math.Floor(at.Z / town.PitchZ)));
            var low = CornerAt(walker.BlockX, walker.BlockZ, -1, -1, walker.Drift);
            var high = CornerAt(walker.BlockX, walker.BlockZ, 1, 1, walker.Drift);
            float x = Math.Max(low.X, Math.Min(high.X, at.X)), z = Math.Max(low.Z, Math.Min(high.Z, at.Z));
            // Inside the block: step out to the nearest sidewalk.
            if (x > low.X && x < high.X && z > low.Z && z < high.Z)
            {
                float west = x - low.X, east = high.X - x, south = z - low.Z, north = high.Z - z;
                float least = Math.Min(Math.Min(west, east), Math.Min(south, north));
                if (least == west) x = low.X;
                else if (least == east) x = high.X;
                else if (least == south) z = low.Z;
                else z = high.Z;
            }
            walker.SideX = x - low.X < high.X - x ? -1 : 1;
            walker.SideZ = z - low.Z < high.Z - z ? -1 : 1;
            walker.Goal = new Point(x, z);
            walker.Joining = true;
            walker.Gait = Gait.Walk;
            walker.HeldBy = -1;
            walker.Until = Math.Max(walker.Until, (int)Clock.Ticks + town.MinStroll / 2);
        }

        /// <summary>Panic everybody outdoors within reach of a blast, a shot or a killing. They run home.</summary>
        public void Scare(Point from, float reach)
        {
            if (town == null) return;
            for (int look = 0; look < town.Bodies; look++)
            {
                int r = bodyUser[look];
                if (r >= 0 && Residents[r].Place == Whereabouts.Street && Residents[r].Location.Distance(from) < reach) Startle(r, from);
            }
        }

        private void Startle(int r, Point from)
        {
            ref var walker = ref walkers[r];
            if (walker.Gait is Gait.Hold or Gait.Cross or Gait.Inside) return;
            walker.Panic = (int)Clock.Ticks + town.PanicTicks;
            if (walker.Errand < 0) walker.Errand = Residents[r].Home;
            if (walker.Gait == Gait.Wait) { CancelCrossing(ref walker); return; }
            var at = Residents[r].Location;
            // Run to whichever end of this sidewalk is further from the danger.
            bool towards = (walker.Goal.X - at.X) * (from.X - at.X) + (walker.Goal.Z - at.Z) * (from.Z - at.Z) > 0;
            if (!towards) return;
            if (walker.Gait == Gait.Walk && !walker.Joining)
            {
                if (Math.Abs(walker.Goal.X - at.X) > Math.Abs(walker.Goal.Z - at.Z)) walker.SideX = -walker.SideX;
                else walker.SideZ = -walker.SideZ;
            }
            walker.Gait = Gait.Walk;
            walker.Joining = false;
            walker.Goal = CornerAt(walker);
        }

        // ---------------------------------------------------------------- the grid for soldiers and witnesses
        // Along avenues and cross streets, turning at the corners, never through the houses.
        private Point GridRoute(Point from, Point to)
        {
            int fromAvenue = Avenue(from), toAvenue = Avenue(to), fromCross = Cross(from), toCross = Cross(to);
            if (fromAvenue != NoStreet && fromAvenue == toAvenue || fromCross != NoStreet && fromCross == toCross) return to;
            Point turn;
            if (fromAvenue != NoStreet && toCross != NoStreet) turn = OnAvenue(fromAvenue, to.X, to.Z);
            else if (fromCross != NoStreet && toAvenue != NoStreet) turn = OnAvenue(toAvenue, from.X, from.Z);
            else if (fromAvenue != NoStreet && toAvenue != NoStreet) turn = OnAvenue(fromAvenue, to.X, OnCross(NearestCross(from.Z), from.X, from.Z).Z);
            else if (fromCross != NoStreet && toCross != NoStreet) turn = OnCross(fromCross, OnAvenue(NearestAvenue(from.X), from.X, from.Z).X, to.Z);
            else if (fromAvenue != NoStreet) turn = OnAvenue(fromAvenue, to.X, to.Z);
            else if (fromCross != NoStreet) turn = OnCross(fromCross, to.X, to.Z);
            else if (toAvenue != NoStreet) turn = OnAvenue(toAvenue, from.X, from.Z);
            else if (toCross != NoStreet) turn = OnCross(toCross, from.X, from.Z);
            else return to;
            return Last(from, turn, to);
        }

        private const int NoStreet = int.MinValue;
        private int NearestAvenue(float x) => (int)Math.Round(x / town.PitchX);
        private int NearestCross(float z) => (int)Math.Round(z / town.PitchZ);
        private int Avenue(Point p) => Math.Abs(p.X - NearestAvenue(p.X) * town.PitchX) < Corner ? NearestAvenue(p.X) : NoStreet;
        private int Cross(Point p) => Math.Abs(p.Z - NearestCross(p.Z) * town.PitchZ) < Corner ? NearestCross(p.Z) : NoStreet;

        // A point on the walkway of an avenue, on the side of the given x.
        private Point OnAvenue(int avenue, float sideX, float z)
        {
            float centre = avenue * town.PitchX;
            return new Point(centre + (sideX < centre ? -Walkway : Walkway), z);
        }

        private Point OnCross(int cross, float x, float sideZ)
        {
            float centre = cross * town.PitchZ;
            return new Point(x, centre + (sideZ < centre ? -Walkway : Walkway));
        }
    }
}
