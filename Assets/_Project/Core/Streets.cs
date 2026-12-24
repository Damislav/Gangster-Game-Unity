using System;

namespace MafiaSim.Core
{
    /// <summary>Compass heading on the street grid. The order is clockwise, so one step further is a right turn.</summary>
    public enum Compass { North, East, South, West }

    /// <summary>
    /// The street grid and how people drive on it. Distances are in metres, times in seconds.
    /// Avenues run along Z at every <see cref="PitchX"/>, cross streets run along X at every <see cref="PitchZ"/>. Traffic keeps to the right.
    /// </summary>
    [Serializable]
    public sealed class StreetPlan
    {
        /// <summary>Distance between avenue centres and between cross street centres.</summary>
        public float PitchX = 44, PitchZ = 53.3f;
        /// <summary>Streets on each side of the centre that trucks, police and medics may use.</summary>
        public int Reach = 2;
        /// <summary>Distance from the street centre to the driving lane, to a stop beside parked cars and to a stop at the free kerb.</summary>
        public float Lane = 1.8f, Berth = 3.9f, Kerb = 4.25f;
        /// <summary>Distance from the middle of a crossing to the stop line.</summary>
        public float StopLine = 8.6f;
        /// <summary>Radius of the driven curve.</summary>
        public float RightTurn = 5.6f, LeftTurn = 8;
        /// <summary>Pulling away and braking in metres per second squared, and the sideways pull a driver accepts in a curve.</summary>
        public float Pull = 1.9f, Brake = 2.8f, Grip = 2.7f;
        /// <summary>A driver with a siren pulls away, brakes and corners this much harder.</summary>
        public float Haste = 1.8f;
        /// <summary>Half the length and half the width of a vehicle, and the side distance between two vehicles that pass each other.</summary>
        public float HalfLength = 2.5f, HalfWidth = .95f, Clearance = 2;
        /// <summary>Traffic lights: green per direction, and the pause with every lamp red.</summary>
        public float Green = 11, Pause = 2.5f;
        /// <summary>Loading at the depot and unloading at the shop.</summary>
        public float Handling = 3;
        /// <summary>Cargo units already on the road when the evening begins.</summary>
        public int FirstLoad = 12;

        /// <summary>Reject a plan that could strand a vehicle.</summary>
        public void Validate()
        {
            if (!(PitchX > 30) || !(PitchZ > 30) || Reach < 1 || Reach > 8 || !(Lane > 0) || !(Pull > 0) || !(Brake > 0) || !(Grip > 0) || !(Haste >= 1) || !(RightTurn > 1) || !(LeftTurn > 1) ||
                !(Green > 1) || !(Pause >= 0) || !(Handling >= 0) || FirstLoad < 0 || !(Clearance > 1) || !(HalfLength > .5f) || !(HalfWidth > .3f) || HalfWidth > 1.2f)
                throw new ArgumentException("Invalid street plan.");
        }
    }

    /// <summary>One straight or evenly curved part of a driven path.</summary>
    internal struct Stretch
    {
        internal Point From, Way;
        internal float Start, Length;
        /// <summary>Curvature in 1/metres. Positive turns right, zero is straight.</summary>
        internal float Curve;
        /// <summary>A straight part in the middle of the driving lane, where a new plan may begin.</summary>
        internal bool Lane;

        internal void Pose(float along, out Point at, out Point way)
        {
            if (Curve == 0)
            {
                at = new Point(From.X + Way.X * along, From.Z + Way.Z * along);
                way = Way;
                return;
            }
            double heading = Math.Atan2(Way.X, Way.Z), end = heading + Curve * along;
            at = new Point(From.X + (float)((Math.Cos(heading) - Math.Cos(end)) / Curve), From.Z + (float)((Math.Sin(end) - Math.Sin(heading)) / Curve));
            way = new Point((float)Math.Sin(end), (float)Math.Cos(end));
        }
    }

    /// <summary>The part of a path that leads over one crossing.</summary>
    internal struct Junction
    {
        /// <summary>Number of the crossing on the grid.</summary>
        internal int Node;
        /// <summary>Metres along the path: middle of the vehicle with the bumper at the stop line, and with the tail clear of the crossing.</summary>
        internal float Enter, Leave;
        internal Compass In, Out;

        internal readonly bool Right => ((int)In + 1) % 4 == (int)Out;
        internal readonly bool Left => ((int)In + 3) % 4 == (int)Out;
    }

    /// <summary>A driven line with round corners. The arrays are allocated once and filled again for every trip.</summary>
    internal sealed class StreetPath
    {
        private const int Corners = 48;
        private readonly Point[] corner = new Point[Corners];
        private readonly float[] radius = new float[Corners];
        private readonly bool[] lane = new bool[Corners];
        private int corners;

        internal readonly Stretch[] Parts = new Stretch[Corners * 2];
        internal int Count;
        internal float Length;
        /// <summary>Every crossing on the way.</summary>
        internal readonly Junction[] Junctions = new Junction[Corners];
        internal int JunctionCount;

        internal void Clear()
        {
            corners = Count = JunctionCount = 0;
            Length = 0;
        }

        /// <summary>Add a corner point. Lane tells whether the line towards the next point is the middle of the driving lane.</summary>
        internal void To(Point at, float round, bool inLane)
        {
            corner[corners] = at;
            radius[corners] = round;
            lane[corners++] = inLane;
        }

        /// <summary>Keep a part of an older path at the beginning.</summary>
        internal void Keep(in Stretch part, float from, float length)
        {
            if (length < .001f) return;
            var copy = part;
            part.Pose(from, out copy.From, out copy.Way);
            copy.Length = length;
            Append(copy);
        }

        /// <summary>A path for a vehicle that stands still.</summary>
        internal void Stand(Point at, Point way)
        {
            Clear();
            Append(new Stretch { From = at, Way = way, Length = .001f });
        }

        private void Append(Stretch part)
        {
            part.Start = Length;
            Length += part.Length;
            Parts[Count++] = part;
        }

        /// <summary>Turn the corner points into straight parts and arcs.</summary>
        internal void Close()
        {
            var from = corner[0];
            for (int i = 1; i < corners; i++)
            {
                var way = Way(from, corner[i], out float length);
                float cut = 0, round = 0, turn = 0;
                if (i + 1 < corners)
                {
                    var next = Way(corner[i], corner[i + 1], out float after);
                    turn = (float)Math.Atan2(way.Z * next.X - way.X * next.Z, way.X * next.X + way.Z * next.Z);
                    float half = (float)Math.Tan(Math.Abs(turn) / 2);
                    // The following corner needs its own share of the line between them.
                    float room = after - Math.Min(after * .6f, i + 2 < corners ? Cut(i + 1) : 0);
                    cut = half < .0005f ? 0 : Math.Min(radius[i] * half, Math.Min(length * .98f, room * .98f));
                    round = cut > 0 ? cut / half : 0;
                }
                if (length - cut > .0005f) Append(new Stretch { From = from, Way = way, Length = length - cut, Lane = lane[i - 1] });
                from = corner[i];
                if (cut <= 0) continue;
                var arc = new Stretch { From = new Point(corner[i].X - way.X * cut, corner[i].Z - way.Z * cut), Way = way, Length = round * Math.Abs(turn), Curve = Math.Sign(turn) / round };
                Append(arc);
                arc.Pose(arc.Length, out from, out _);
            }
        }

        // Metres of straight line a round corner replaces on each side.
        private float Cut(int i)
        {
            var way = Way(corner[i - 1], corner[i], out _);
            var next = Way(corner[i], corner[i + 1], out _);
            double turn = Math.Atan2(way.Z * next.X - way.X * next.Z, way.X * next.X + way.Z * next.Z);
            return radius[i] * (float)Math.Tan(Math.Abs(turn) / 2);
        }

        private static Point Way(Point from, Point to, out float length)
        {
            length = Math.Max(.0001f, from.Distance(to));
            return new Point((to.X - from.X) / length, (to.Z - from.Z) / length);
        }

        /// <summary>Part that contains a distance. The search starts at the last known part, because cars only drive forward.</summary>
        internal int Find(float along, int from)
        {
            while (from + 1 < Count && along >= Parts[from + 1].Start) from++;
            return from;
        }

        internal void Pose(float along, ref int part, out Point at, out Point way)
        {
            part = Find(along, part);
            Parts[part].Pose(Math.Min(along, Length) - Parts[part].Start, out at, out way);
        }
    }

    /// <summary>A place where a vehicle can stop: beside the kerb on the right-hand side of one direction.</summary>
    internal struct KerbStop
    {
        internal Compass Way;
        /// <summary>Avenue or cross street, counted from the centre.</summary>
        internal int Street;
        /// <summary>Position along the street, and the distance from its centre.</summary>
        internal float Along, Side;
        /// <summary>Metres added when the planner compares it with other stops.</summary>
        internal float Detour;
    }

    /// <summary>Finds the shortest legal drive on the grid. Nobody turns round in the street: straight on, right or left only.</summary>
    internal sealed class StreetPlanner
    {
        private const float StraightCost = 4, RightCost = 6, LeftCost = 14;     // metres a driver would pay to avoid the crossing
        private const float Runway = 9;                                         // metres before a crossing in which a turn can still be prepared
        private const float Settle = 1.5f;                                      // straight metres at the end of a pull-in

        private readonly StreetPlan plan;
        private readonly int side;
        private readonly float[] cost;
        private readonly int[] previous;
        private readonly bool[] done;
        private readonly int[] chain = new int[64];

        internal StreetPlanner(StreetPlan plan)
        {
            this.plan = plan;
            side = plan.Reach * 2 + 1;
            cost = new float[side * side * 4];
            previous = new int[cost.Length];
            done = new bool[cost.Length];
        }

        internal static Compass Opposite(Compass way) => (Compass)(((int)way + 2) % 4);
        internal static bool AlongX(Compass way) => way is Compass.East or Compass.West;
        /// <summary>+1 when the coordinate grows in this direction, otherwise -1.</summary>
        internal static int Sign(Compass way) => way is Compass.North or Compass.East ? 1 : -1;
        internal static Point Vector(Compass way) => AlongX(way) ? new Point(Sign(way), 0) : new Point(0, Sign(way));
        internal static Compass Heading(Point way) => Math.Abs(way.X) > Math.Abs(way.Z) ? way.X > 0 ? Compass.East : Compass.West : way.Z > 0 ? Compass.North : Compass.South;

        private float Pitch(Compass way) => AlongX(way) ? plan.PitchX : plan.PitchZ;
        private float Across(Compass way) => AlongX(way) ? plan.PitchZ : plan.PitchX;
        private static float Along(Compass way, Point at) => AlongX(way) ? at.X : at.Z;
        // Right of north is +X, right of east is -Z.
        private static int RightSign(Compass way) => way is Compass.North or Compass.West ? 1 : -1;
        private Point Place(Compass way, int street, float along, float lateral)
        {
            float across = street * Across(way) + RightSign(way) * lateral;
            return AlongX(way) ? new Point(along, across) : new Point(across, along);
        }

        /// <summary>World position of a stop.</summary>
        internal Point Place(in KerbStop stop) => Place(stop.Way, stop.Street, stop.Along, stop.Side);

        private int Street(Compass way, Point at) => Limit((int)Math.Round((AlongX(way) ? at.Z : at.X) / Across(way)));
        private int Limit(int street) => Math.Max(-plan.Reach, Math.Min(plan.Reach, street));
        private int Node(int avenue, int street, Compass way) => ((avenue + plan.Reach) * side + street + plan.Reach) * 4 + (int)way;

        /// <summary>The stop closest to a point, on the side of the street chosen by the caller.</summary>
        internal KerbStop Beside(Point at, bool otherSide, float lateral)
        {
            int avenue = Limit((int)Math.Round(at.X / plan.PitchX)), street = Limit((int)Math.Round(at.Z / plan.PitchZ));
            float offAvenue = at.X - avenue * plan.PitchX, offStreet = at.Z - street * plan.PitchZ;
            bool onAvenue = Math.Abs(offAvenue) <= Math.Abs(offStreet);
            var way = onAvenue ? offAvenue >= 0 ? Compass.North : Compass.South : offStreet >= 0 ? Compass.West : Compass.East;
            if (otherSide) way = Opposite(way);
            var stop = new KerbStop { Way = way, Street = onAvenue ? avenue : street, Along = onAvenue ? at.Z : at.X, Side = lateral };
            Straighten(ref stop);
            return stop;
        }

        /// <summary>Keep a stop inside its block, away from crossings and corners.</summary>
        internal void Straighten(ref KerbStop stop)
        {
            float pitch = Pitch(stop.Way), clear = plan.StopLine + plan.HalfLength + .4f;
            int block = Block(stop);
            stop.Along = Math.Max(block * pitch + clear, Math.Min((block + 1) * pitch - clear, stop.Along));
        }

        private int Block(in KerbStop stop) => Math.Max(-plan.Reach, Math.Min(plan.Reach - 1, (int)Math.Floor(stop.Along / Pitch(stop.Way))));

        /// <summary>
        /// Fill a path to the best of several stops. The old path keeps its next metres, so a driver who changes plans finishes the corner first.
        /// Returns the chosen stop. Giving up means that the old kerb place is gone: the car pulls out again from where it is.
        /// </summary>
        internal int Plan(StreetPath path, StreetPath old, float along, float speed, ReadOnlySpan<KerbStop> stops, bool giveUp = false)
        {
            path.Clear();
            Point at;
            Compass way;
            if (giveUp) { int part = 0; old.Pose(along, ref part, out at, out var facing); way = Heading(facing); }
            else Continue(path, old, along, speed, out at, out way);
            int street = Street(way, at), sign = Sign(way);
            float pitch = Pitch(way), here = Along(way, at);
            int next = (int)(sign > 0 ? Math.Ceiling((here + Runway) / pitch) : Math.Floor((here - Runway) / pitch));
            next = Limit(next);
            Search(way, street, next, Math.Abs(next * pitch - here));
            // A car at the kerb first needs room to pull out, and every car needs room to brake.
            float braking = (OnLane(at, way, street) ? speed * speed / (2 * plan.Brake) : Runway) + Runway, best = float.MaxValue;
            int pick = 0, last = -1;
            for (int k = 0; k < stops.Length; k++)
            {
                ref readonly var stop = ref stops[k];
                float ahead = (stop.Along - here) * sign;
                bool direct = stop.Way == way && stop.Street == street && ahead > braking && (next * pitch - stop.Along) * sign > 0;
                if (direct && ahead + stop.Detour < best) { best = ahead + stop.Detour; pick = k; last = -1; }
                int block = Block(stop), from = Sign(stop.Way) > 0 ? block : block + 1;
                float rest = Math.Abs(stop.Along - from * Pitch(stop.Way)) + stop.Detour;
                for (int d = 0; d < 4; d++)
                {
                    if ((Compass)d == Opposite(stop.Way)) continue;
                    int node = AlongX(stop.Way) ? Node(from, stop.Street, (Compass)d) : Node(stop.Street, from, (Compass)d);
                    float total = cost[node] + Turn((Compass)d, stop.Way) + rest;
                    if (cost[node] == float.MaxValue || total >= best) continue;
                    best = total; pick = k; last = node;
                }
            }
            Draw(path, at, way, street, stops[pick], last);
            FindJunctions(path);
            return pick;
        }

        // The first metres of the new trip: the rest of a corner or of a pull-out, until the car is straight in its lane.
        private void Continue(StreetPath path, StreetPath old, float along, float speed, out Point at, out Compass way)
        {
            // Whoever can no longer stop at the line finishes the crossing as planned.
            float runway = plan.StopLine + plan.HalfLength + .5f + Math.Max(0, speed) * speed / (2 * plan.Brake);
            int part = old.Find(along, 0);
            float from = along - old.Parts[part].Start;
            for (; part < old.Count; part++, from = 0)
            {
                ref var piece = ref old.Parts[part];
                float left = piece.Length - from;
                if (piece.Lane)
                {
                    way = Heading(piece.Way);
                    piece.Pose(from, out at, out _);
                    float pitch = Pitch(way), here = Along(way, at) * Sign(way);
                    float crossing = (float)Math.Ceiling(here / pitch) * pitch - here;
                    if (crossing >= runway || left > crossing + 1)
                    {
                        // Too close to prepare a turn: drive across first.
                        float carry = crossing >= runway ? 0 : crossing + 1;
                        path.Keep(piece, from, carry);
                        piece.Pose(from + carry, out at, out _);
                        return;
                    }
                }
                path.Keep(piece, from, left);
            }
            ref var end = ref old.Parts[old.Count - 1];
            end.Pose(end.Length, out at, out var facing);
            way = Heading(facing);
        }

        private static float Turn(Compass from, Compass to) => from == to ? StraightCost : (Compass)(((int)from + 1) % 4) == to ? RightCost : LeftCost;

        // Shortest way to every crossing and every direction of arrival.
        private void Search(Compass way, int street, int next, float metres)
        {
            for (int k = 0; k < cost.Length; k++) { cost[k] = float.MaxValue; previous[k] = -1; done[k] = false; }
            cost[AlongX(way) ? Node(next, street, way) : Node(street, next, way)] = metres;
            for (int round = 0; round < cost.Length; round++)
            {
                int near = -1;
                for (int k = 0; k < cost.Length; k++) if (!done[k] && cost[k] < float.MaxValue && (near < 0 || cost[k] < cost[near])) near = k;
                if (near < 0) return;
                done[near] = true;
                int avenue = near / 4 / side - plan.Reach, cross = near / 4 % side - plan.Reach;
                var arrived = (Compass)(near % 4);
                for (int d = 0; d < 4; d++)
                {
                    var leave = (Compass)d;
                    if (leave == Opposite(arrived)) continue;
                    int a = avenue + (AlongX(leave) ? Sign(leave) : 0), c = cross + (AlongX(leave) ? 0 : Sign(leave));
                    if (Math.Abs(a) > plan.Reach || Math.Abs(c) > plan.Reach) continue;
                    int node = Node(a, c, leave);
                    float total = cost[near] + Turn(arrived, leave) + Pitch(leave);
                    if (total >= cost[node]) continue;
                    cost[node] = total;
                    previous[node] = near;
                }
            }
        }

        private void Draw(StreetPath path, Point at, Compass way, int street, in KerbStop stop, int last)
        {
            int length = 0;
            for (int node = last; node >= 0; node = previous[node]) chain[length++] = node;
            path.To(at, 0, OnLane(at, way, street));
            PullOut(path, at, way, street);
            for (int k = length - 1; k >= 0; k--)
            {
                int avenue = chain[k] / 4 / side - plan.Reach, cross = chain[k] / 4 % side - plan.Reach;
                var leave = k > 0 ? (Compass)(chain[k - 1] % 4) : stop.Way;
                int nextStreet = AlongX(leave) ? cross : avenue;
                bool right = (Compass)(((int)way + 1) % 4) == leave;
                if (leave != way)
                {
                    float other = nextStreet * Across(leave) + RightSign(leave) * plan.Lane;
                    path.To(Place(way, street, other, plan.Lane), right ? plan.RightTurn : plan.LeftTurn, true);
                }
                way = leave;
                street = nextStreet;
            }
            PullIn(path, stop);
            path.Close();
        }

        private bool OnLane(Point at, Compass way, int street) => Place(way, street, Along(way, at), plan.Lane).Distance(at) < .03f;

        private float Shift(float metres) => Math.Max(6, Math.Abs(metres) * 2.7f);

        private void PullOut(StreetPath path, Point at, Compass way, int street)
        {
            if (OnLane(at, way, street)) return;
            float here = Along(way, at), off = Place(way, street, here, plan.Lane).Distance(at);
            int sign = Sign(way);
            var step = Vector(way);
            path.To(new Point(at.X + step.X * 1.2f, at.Z + step.Z * 1.2f), 10, false);
            path.To(Place(way, street, here + sign * (1.2f + Shift(off)), plan.Lane), 10, true);
        }

        private void PullIn(StreetPath path, in KerbStop stop)
        {
            float off = stop.Side - plan.Lane;
            int sign = Sign(stop.Way);
            if (Math.Abs(off) > .03f)
            {
                path.To(Place(stop.Way, stop.Street, stop.Along - sign * (Settle + Shift(off)), plan.Lane), 10, false);
                path.To(Place(stop.Way, stop.Street, stop.Along - sign * Settle, stop.Side), 10, false);
            }
            path.To(Place(stop), 0, false);
        }

        // Walk along the finished path once and note where it enters and leaves every crossing.
        private void FindJunctions(StreetPath path)
        {
            const float Stride = .5f;
            float line = plan.StopLine + plan.HalfLength, clear = plan.StopLine + 1, before = float.MaxValue;
            bool inside = false;
            int part = 0;
            for (float s = 0; s < path.Length + Stride; s += Stride)
            {
                path.Pose(Math.Min(s, path.Length), ref part, out var at, out var way);
                int avenue = Limit((int)Math.Round(at.X / plan.PitchX)), cross = Limit((int)Math.Round(at.Z / plan.PitchZ));
                float metres = Math.Max(Math.Abs(at.X - avenue * plan.PitchX), Math.Abs(at.Z - cross * plan.PitchZ));
                if (!inside && metres < line && metres < before && path.JunctionCount < path.Junctions.Length)
                {
                    inside = true;
                    path.Junctions[path.JunctionCount] = new Junction { Node = Node(avenue, cross, 0) / 4, Enter = Math.Max(0, s - (line - metres)), In = Heading(way) };
                }
                else if (inside && metres > clear && metres > before)
                {
                    inside = false;
                    ref var crossing = ref path.Junctions[path.JunctionCount++];
                    crossing.Leave = s;
                    crossing.Out = Heading(way);
                }
                before = metres;
            }
        }
    }
}
