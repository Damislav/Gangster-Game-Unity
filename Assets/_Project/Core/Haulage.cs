using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// Delivery trucks in a district with a goods economy. Every truck looks for the neediest customer, loads at the right supplier,
    /// makes a round with the rest of the load and stays at the kerb while nobody needs anything. Routes are planned when it leaves.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float KerbLength = 5.6f;      // metres of kerb one standing vehicle needs
        private const float QueueLength = 8.6f;     // metres before the kerb where a second truck waits, still straight in its lane
        private const int Patience = 2;             // seconds a driver waits for a free kerb before unloading in the lane

        private int[] cargoPlan, unitPlan;          // goods and units an empty truck is going to pick up
        private int[] kerbWait;                     // ticks a truck has been waiting for a free kerb
        private int[] roundTrips;                   // number of the current trip, so a robber notices a new route
        private bool[] prepaid;                     // the first loads were paid for in the afternoon
        private int[] watched;                      // trip each robber is waiting for

        /// <summary>Truck that brings these goods to an address right now, or -1.</summary>
        public int TruckFor(int mark, int good)
        {
            for (int t = 0; Economy != null && t < Trucks.Length; t++)
                if (Trucks[t].Load > 0 && Trucks[t].Good == good && Trucks[t].Destination == mark && hauls != null) return t;
            return -1;
        }

        /// <summary>Family that is hurt when somebody robs this truck, or -1.</summary>
        public int TruckOwner(int truck)
        {
            if (Economy == null) return Buildings[Trucks[truck].Destination].Owner;
            int buyer = EarnerOf(Trucks[truck].Destination);
            return buyer >= 0 ? buyer : EarnerOf(Trucks[truck].Source);
        }

        private Point DoorOf(int mark) => mark < Catalog.Length ? Catalog[mark].Door : Marks[mark].Door;

        // ---------------------------------------------------------------- setup
        private void OpenHaulage()
        {
            int n = Trucks.Length;
            hauls = new Haul[n];
            haulEnds = new int[n];
            cargoPlan = Filled(n);
            unitPlan = new int[n];
            kerbWait = new int[n];
            roundTrips = new int[n];
            watched = new int[Crew.Length];
            prepaid = new bool[n];
            for (int t = 0; t < n; t++) hauls[t] = Haul.Waiting;
            for (int t = 0; t < n; t++) FirstRound(t);
        }

        // The evening's first loads are already on their way, at different distances so nobody starts inside another truck.
        private void FirstRound(int t)
        {
            ref var truck = ref Trucks[t];
            int depot = truck.Source;
            if (FindErrand(t, depot, out int source, out int customer, out int good) || FindErrand(t, -1, out source, out customer, out good))
            {
                Park(t, KerbAt(source, true));
                TakeAboard(t, source, customer, good, Streets.FirstLoad);
                prepaid[t] = true;
                SetOut(t, customer, false, Haul.ToShop);
                ref var motion = ref Motions[t];
                Advance(ref motion, Math.Max(0, motion.Path.Length - Rules.TruckSpeed * (8 + 4 * t)), motion.Path.Length, 0);
                motion.LastLocation = motion.Location;
                motion.LastFacing = motion.Facing;
            }
            else
            {
                var stop = KerbAt(depot, true);
                stop.Along -= StreetPlanner.Sign(stop.Way) * QueueLength * t;
                Park(t, stop);
                truck.Destination = depot;
            }
            truck.Location = truck.LoadingBay = Motions[t].Location;
        }

        // An address that buys and sells has two places at its kerb, so a delivery and a pick-up fit beside each other.
        private KerbStop KerbAt(int mark, bool loading)
        {
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[mark]];
            var door = DoorOf(mark);
            bool depot = mark < Catalog.Length && Catalog[mark].Kind == Site.Warehouse, both = trade.Needs.Length > 0 && trade.Makes.Length > 0;
            // The freight depot has a free kerb. Everywhere else cars are parked, so trucks stop beside them.
            var stop = planner.Beside(door, false, depot ? Streets.Kerb : Streets.Berth);
            float shift = depot ? Bay : !both ? 0 : loading ? Dock : -Unload;
            stop.Along = (StreetPlanner.AlongX(stop.Way) ? door.X : door.Z) + StreetPlanner.Sign(stop.Way) * shift;
            planner.Straighten(ref stop);
            return stop;
        }

        // ---------------------------------------------------------------- one tick of a truck
        private void Haulage(int t)
        {
            if (Streets == null) return;                    // without a street grid the hand carts do all the work
            ref var truck = ref Trucks[t];
            int now = (int)Clock.Ticks;
            bool second = (now + t * 5) % Rules.Frequency == 0;
            switch (hauls[t])
            {
                case Haul.ToShop:
                    if (truck.Load == 0 && truck.HaltTick <= now && second && NextErrand(t)) break;     // robbed, so there is nothing to deliver
                    if (AtKerb(t, now)) Begin(t, Haul.Unloading, now);
                    break;
                case Haul.ToDepot:
                    if (AtKerb(t, now)) Begin(t, Haul.Loading, now);
                    break;
                case Haul.Unloading:
                    Hold(t);
                    if (now >= haulEnds[t]) HandOver(t);
                    break;
                case Haul.Loading:
                    Hold(t);
                    if (now >= haulEnds[t]) PickUp(t);
                    break;
                default:
                    Hold(t);
                    if (second) NextErrand(t);
                    break;
            }
            truck.Location = Motions[t].Location;
        }

        // At the kerb, or as close to it as other vehicles allow.
        private bool AtKerb(int t, int now)
        {
            float room = KerbRoom(t);
            if (Move(t, Rules.TruckSpeed, Trucks[t].HaltTick > now, room)) { kerbWait[t] = 0; return true; }
            ref var motion = ref Motions[t];
            bool blocked = room < 4 && motion.Speed < .1f && Trucks[t].HaltTick <= now || Stuck(motion);
            kerbWait[t] = blocked ? kerbWait[t] + 1 : 0;
            if (kerbWait[t] < Patience * Rules.Frequency) return false;
            kerbWait[t] = 0;
            return true;
        }

        // Metres to the place where a truck has to wait while something stands at its kerb.
        private float KerbRoom(int t)
        {
            ref var motion = ref Motions[t];
            float left = motion.Path.Length - motion.Along;
            if (left > 45) return float.MaxValue;
            var end = motion.Path.Parts[motion.Path.Count - 1];
            end.Pose(end.Length, out var at, out var way);
            for (int o = 0; o < Motions.Length; o++)
            {
                if (o == t || Motions[o].Path == null || !Motions[o].Parked) continue;
                float dx = Motions[o].Location.X - at.X, dz = Motions[o].Location.Z - at.Z;
                if (Math.Abs(dx * way.X + dz * way.Z) < KerbLength && Math.Abs(dx * way.Z - dz * way.X) < Streets.Clearance * .8f) return left - QueueLength;
            }
            return float.MaxValue;
        }

        private void SetOut(int t, int mark, bool loading, Haul haul)
        {
            var stop = KerbAt(mark, loading);
            Span<KerbStop> one = stackalloc KerbStop[1];
            one[0] = stop;
            Depart(t, planner.Place(stop), one);
            Motions[t].Slope = 0;                           // a small side step left over from the last stop fades on the way
            hauls[t] = haul;
            kerbWait[t] = 0;
            roundTrips[t]++;
        }

        // ---------------------------------------------------------------- loading and unloading
        private void HandOver(int t)
        {
            ref var truck = ref Trucks[t];
            if (truck.Load > 0 && !Shut(truck.Destination))
            {
                int drop = Math.Min(truck.Load, Room(truck.Destination, truck.Good));
                stock[Slot(truck.Destination, truck.Good)] += drop;
                truck.Load -= drop;
                if (drop > 0)
                {
                    carts[Slot(truck.Destination, truck.Good)] = 0;
                    if (!prepaid[t]) Settle(truck.Destination, truck.Source, truck.Good, drop);
                    truck.Trips++;
                    Deliveries++;
                }
            }
            if (truck.Load > 0 && NextStop(t)) return;
            BringBack(ref truck);
            prepaid[t] = false;
            if (!NextErrand(t)) hauls[t] = Haul.Waiting;
        }

        // The rest of the load goes to the next customer of the same supplier.
        private bool NextStop(int t)
        {
            ref var truck = ref Trucks[t];
            int next = -1;
            float urgent = float.MaxValue;
            for (int m = 0; m < Marks.Length; m++)
            {
                if (m == truck.Destination || !Wants(t, m, truck.Good, out float ticks) || ticks >= urgent || !Sells(truck.Source, m)) continue;
                int better = BestSupplier(m, truck.Good, 1);
                if (better >= 0 && better != truck.Source) continue;
                urgent = ticks;
                next = m;
            }
            if (next < 0) return false;
            truck.Destination = next;
            SetOut(t, next, false, Haul.ToShop);
            return true;
        }

        // Nobody wants the rest, so it goes back on the supplier's shelves.
        private void BringBack(ref Shipment truck)
        {
            if (truck.Load > 0)
            {
                int back = Shut(truck.Source) ? 0 : Math.Min(truck.Load, Room(truck.Source, truck.Good));
                stock[Slot(truck.Source, truck.Good)] += back;
                Flows[truck.Good].Lost += truck.Load - back;
            }
            Empty(ref truck);
        }

        private static void Empty(ref Shipment truck)
        {
            truck.Load = 0;
            truck.Good = -1;
            truck.Cargo = Goods.None;
        }

        private void PickUp(int t)
        {
            int here = Trucks[t].Source;
            cargoPlan[t] = -1;
            // Things change on the way. The neediest customer of this supplier counts now, not when the truck set out.
            if (FindErrand(t, here, out int source, out int customer, out int good) && TakeAboard(t, source, customer, good, Rules.TruckCapacity)) SetOut(t, customer, false, Haul.ToShop);
            else if (!NextErrand(t)) hauls[t] = Haul.Waiting;
        }

        // Load what this customer and its neighbours can use, so the truck does not drive goods round in circles.
        private bool TakeAboard(int t, int source, int customer, int good, int most)
        {
            int demand = Math.Max(0, Shortage(customer, good));
            for (int m = 0; m < Marks.Length && demand < most; m++)
                if (m != customer && Wants(t, m, good, out _) && BestSupplier(m, good, 1) == source) demand += Shortage(m, good);
            ref var truck = ref Trucks[t];
            truck.Source = source;
            truck.Destination = customer;
            int take = Math.Min(Math.Min(most, Rules.TruckCapacity), Math.Min(demand, stock[Slot(source, good)]));
            if (take < 1) return false;
            stock[Slot(source, good)] -= take;
            truck.Load = take;
            truck.Good = good;
            truck.Cargo = Economy.Goods[good].Illegal ? Goods.Liquor : Goods.Provisions;     // for readers that know only the older kinds
            return true;
        }

        // ---------------------------------------------------------------- who needs what most
        private bool NextErrand(int t)
        {
            if (!FindErrand(t, -1, out int source, out int customer, out int good)) return false;
            ref var truck = ref Trucks[t];
            Empty(ref truck);
            prepaid[t] = false;
            bool standing = hauls[t] is Haul.Unloading or Haul.Waiting or Haul.Loading, here = standing && StandsAt(t, source);
            truck.Source = source;
            truck.Destination = customer;
            cargoPlan[t] = good;
            unitPlan[t] = Math.Min(Rules.TruckCapacity, Shortage(customer, good));
            // The truck that brought grain to the still takes the barrels with it.
            if (here) Begin(t, Haul.Loading, (int)Clock.Ticks);
            else SetOut(t, source, true, Haul.ToDepot);
            return true;
        }

        private bool StandsAt(int t, int mark)
        {
            var at = Motions[t].Location;
            return planner.Place(KerbAt(mark, true)).Distance(at) < 1 || planner.Place(KerbAt(mark, false)).Distance(at) < 1;
        }

        // The customer whose shelves are empty first and whose supplier has enough in store.
        private bool FindErrand(int t, int only, out int source, out int customer, out int good)
        {
            source = customer = good = -1;
            float urgent = float.MaxValue;
            for (int m = 0; m < Marks.Length; m++)
            {
                if (Economy.TradeOf[m] < 0) continue;
                foreach (var need in Economy.Trades[Economy.TradeOf[m]].Needs)
                {
                    if (!Wants(t, m, need.Good, out float ticks) || ticks >= urgent) continue;
                    int supplier = BestSupplier(m, need.Good, Lot(m));
                    if (supplier < 0 || only >= 0 && supplier != only) continue;
                    (urgent, source, customer, good) = (ticks, supplier, m, need.Good);
                }
            }
            return customer >= 0;
        }

        // The smallest delivery worth a trip.
        private int Lot(int mark) => Math.Max(1, Math.Min(Shelf(mark), Rules.TruckCapacity) / 4);

        // Whether a truck should come at all, and how soon the shelves are empty.
        private bool Wants(int t, int mark, int good, out float ticks)
        {
            ticks = 0;
            if (Economy.TradeOf[mark] < 0 || Shut(mark) || !Needs(mark, good) || Shortage(mark, good) < Lot(mark) || Served(t, mark)) return false;
            ref readonly var trade = ref Economy.Trades[Economy.TradeOf[mark]];
            ticks = (float)stock[Slot(mark, good)] / UnitsOf(trade.Needs, good) * trade.Ticks;
            if (Holding(mark) < 0) ticks += Rules.Frequency * 25;           // businesses of the families work faster and wait less
            else if (Unmanned(mark)) ticks += Rules.Frequency * 60;
            return true;
        }

        // Two trucks never go to the same door at once.
        private bool Served(int t, int mark)
        {
            for (int o = 0; o < Trucks.Length; o++) if (o != t && hauls[o] != Haul.Waiting && Trucks[o].Destination == mark && (Trucks[o].Load > 0 || cargoPlan[o] >= 0)) return true;
            return false;
        }

        // Units that other trucks are on their way to collect.
        private int Promised(int source, int good)
        {
            int units = 0;
            for (int o = 0; hauls != null && o < Trucks.Length; o++) if (hauls[o] is Haul.ToDepot or Haul.Loading && Trucks[o].Source == source && cargoPlan[o] == good) units += unitPlan[o];
            return units;
        }

        // ---------------------------------------------------------------- ambush
        // Beside the lane the truck really uses, ahead of it, and where the robber arrives first.
        private Point RoadBlock(int member, int t)
        {
            ref var motion = ref Motions[t];
            var from = Crew[member].Location;
            var path = motion.Path;
            float best = float.MaxValue, last = path.Length - QueueLength;
            int part = path.Find(motion.Along, 0), tail = part;
            path.Pose(Math.Max(motion.Along, last), ref tail, out var end, out var ahead);
            var pick = new Point(end.X + ahead.Z * LookoutSide, end.Z - ahead.X * LookoutSide);
            for (float along = motion.Along + 6; along < last; along += LookoutStep)
            {
                path.Pose(along, ref part, out var at, out var way);
                if (path.Parts[part].Curve != 0 || !path.Parts[part].Lane) continue;
                for (float side = LookoutSide; side >= 1.3f; side -= .6f)
                {
                    var spot = new Point(at.X + way.Z * side, at.Z - way.X * side);
                    if (Blocked(spot)) continue;
                    float walk = from.Distance(spot), late = walk / Math.Max(1, Crew[member].Pace) - (along - motion.Along) / (Rules.TruckSpeed * .7f);
                    float cost = walk + (late > 0 ? 100 + late * 4 : 0) + (LookoutSide - side) * 4;
                    if (cost < best) { best = cost; pick = spot; }
                    break;
                }
            }
            return pick;
        }

        // A new trip is a new street. The robber moves along, and lets a truck go that now works for friends.
        private bool Watch(int member)
        {
            ref var task = ref Tasks[member];
            if (Streets == null || task.Started > 0 || watched[member] == roundTrips[task.Who]) return true;
            watched[member] = roundTrips[task.Who];
            if (Trucks[task.Who].Load == 0) return true;                    // empty trucks pass
            if (CheckTruck(member, task.Who) is Obstacle.OwnBusiness or Obstacle.Truce)
            {
                if (Crew[member].Family == 0) News = Crew[member].Nickname + " let the truck pass. It works for friends now.";
                QuitAll(Aim.Truck, task.Who, Crew[member].Family);
                return false;
            }
            Crew[member].Goal = RoadBlock(member, task.Who);
            Crew[member].Travelling = true;
            return true;
        }

        // The truck a rival family would rather have in its own yard, or -1.
        private int Prey(int family, int member)
        {
            int best = -1, most = -1;
            for (int t = 0; t < Trucks.Length; t++)
            {
                int owner = TruckOwner(t);
                if (owner < 0 || owner == family || Relation(family, owner).State != Accord.War || CheckTruck(member, t) != Obstacle.None) continue;
                if (Economy == null) return t;
                int worth = Trucks[t].Load * Economy.Goods[Trucks[t].Good].Price;
                for (int s = 0; s < Catalog.Length; s++) if (Buildings[s].Owner == family && TradeOf(s) >= 0 && Needs(s, Trucks[t].Good)) worth *= 2;
                if (worth > most) { most = worth; best = t; }
            }
            return best;
        }
    }
}
