using System;

namespace MafiaSim.Core
{
    /// <summary>What a delivery truck is doing.</summary>
    public enum Haul { ToShop, Unloading, Waiting, ToDepot, Loading }

    /// <summary>
    /// Delivery trucks between the depot and the businesses. On the street grid every truck drives a fixed loop:
    /// from the depot to the kerb of its business in the lane of that side of the street, and on round the block back to the depot.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const float Unload = 5.5f;          // metres before the door where a business that also ships goods receives its own
        private const float Dock = 4.05f;           // metres past the door where such a business loads, so two trucks fit at one kerb
        private const float Bay = 1.6f;             // metres past the door of a depot, so the pull-in after the corner stays gentle

        private StreetPath[] outbound, homebound;   // depot to business, and business back to the depot
        private int[] haulOf;                       // truck serving each recipient, or -1
        private Haul[] hauls;
        private int[] haulEnds;
        private KerbStop[] docks;                   // loading place of each truck

        /// <summary>What each truck is doing. Null without a street grid.</summary>
        public Haul[] Hauls => hauls;

        private void OpenFreight()
        {
            if (Economy != null) { OpenHaulage(); return; }
            int n = Trucks.Length;
            outbound = new StreetPath[n];
            homebound = new StreetPath[n];
            hauls = new Haul[n];
            haulEnds = new int[n];
            docks = new KerbStop[n];
            haulOf = new int[Catalog.Length];
            for (int s = 0; s < haulOf.Length; s++) haulOf[s] = -1;
            for (int t = 0; t < n; t++) PlanLoop(t);
            for (int t = 0; t < n; t++) FirstTrip(t);
        }

        // Both halves of the loop are planned once, so no truck ever plans while it drives.
        private void PlanLoop(int t)
        {
            ref var truck = ref Trucks[t];
            haulOf[truck.Destination] = t;
            var dock = docks[t] = Stop(truck.Source, true);
            var drop = Stop(truck.Destination, false);
            Park(t, dock);
            ref var motion = ref Motions[t];
            Span<KerbStop> one = stackalloc KerbStop[1];
            one[0] = drop;
            outbound[t] = new StreetPath();
            planner.Plan(outbound[t], motion.Path, 0, 0, one);
            var standing = new StreetPath();
            standing.Stand(planner.Place(drop), StreetPlanner.Vector(drop.Way));
            one[0] = dock;
            homebound[t] = new StreetPath();
            planner.Plan(homebound[t], standing, 0, 0, one);
            truck.LoadingBay = motion.Location;
        }

        // The kerb in front of an address, in the lane of its own side of the street.
        private KerbStop Stop(int site, bool loading)
        {
            var door = Catalog[site].Door;
            bool shipsGoods = false, receives = Catalog[site].Input != Goods.None;
            for (int t = 0; t < Trucks.Length; t++) shipsGoods |= Trucks[t].Source == site;
            // Depots have a free kerb. Businesses have the cover car at the kerb, so trucks stop beside it.
            var stop = planner.Beside(door, false, receives ? Streets.Berth : Streets.Kerb);
            int sign = StreetPlanner.Sign(stop.Way);
            float shift = !shipsGoods || !receives ? loading ? Bay : 0 : loading ? Dock : -Unload;
            stop.Along = (StreetPlanner.AlongX(stop.Way) ? door.X : door.Z) + sign * shift;
            return stop;
        }

        // The evening's first loads are already on their way, at different distances so nobody starts inside another truck.
        private void FirstTrip(int t)
        {
            ref var truck = ref Trucks[t];
            ref var motion = ref Motions[t];
            var path = outbound[t];
            motion.Path = path;
            Start(ref motion, planner.Place(Stop(truck.Destination, false)));
            // Loaded in the afternoon, before the evening's books open, so shops do not wait a whole loop for their first goods.
            truck.Load = Math.Min(Streets.FirstLoad, Rules.TruckCapacity);
            truck.Cargo = truck.Load > 0 ? Catalog[truck.Destination].Input : Goods.None;
            float lead = Rules.TruckSpeed * (8 + 4 * t);
            Advance(ref motion, Math.Max(0, path.Length - lead), path.Length, 0);
            motion.LastLocation = motion.Location;
            motion.LastFacing = motion.Facing;
            truck.Location = motion.Location;
            hauls[t] = Haul.ToShop;
        }

        private void Drive(ref Shipment truck)
        {
            if (Streets == null) { Shuttle(ref truck); return; }
            int t = haulOf[truck.Destination], now = (int)Clock.Ticks;
            bool halted = truck.HaltTick > now;
            switch (hauls[t])
            {
                case Haul.ToShop:
                    if (Move(t, Rules.TruckSpeed, halted, float.MaxValue)) Begin(t, Haul.Unloading, now);
                    break;
                case Haul.ToDepot:
                    if (Move(t, Rules.TruckSpeed, halted, DockRoom(t))) Begin(t, Haul.Loading, now);
                    break;
                case Haul.Unloading:
                    Hold(t);
                    if (now >= haulEnds[t]) Deliver(ref truck, t);
                    break;
                case Haul.Waiting:
                    Hold(t);
                    if (NeedsGoods(truck)) Leave(t, homebound[t], Haul.ToDepot);
                    break;
                default:
                    Hold(t);
                    if (now >= haulEnds[t]) Load(ref truck, t);
                    break;
            }
            truck.Location = Motions[t].Location;
        }

        private void Begin(int t, Haul haul, int now)
        {
            hauls[t] = haul;
            haulEnds[t] = now + (int)(Streets.Handling * Rules.Frequency);
        }

        // A standing truck keeps its pose. The view still needs the pose of the previous tick.
        private void Hold(int t)
        {
            ref var motion = ref Motions[t];
            motion.LastLocation = motion.Location;
            motion.LastFacing = motion.Facing;
            motion.Speed = 0;
            motion.Parked = true;
        }

        private void Leave(int t, StreetPath path, Haul haul)
        {
            ref var motion = ref Motions[t];
            motion.Path = path;
            var end = path.Parts[path.Count - 1];
            end.Pose(end.Length, out var goal, out _);
            Start(ref motion, goal);
            motion.Slope = 0;                       // a small side step left over from the last stop fades on the way
            hauls[t] = haul;
        }

        // Whatever fits goes into the store room. The rest stays aboard for the next visit, so a full truck never waits for room.
        private void Deliver(ref Shipment truck, int t)
        {
            ref var recipient = ref Buildings[truck.Destination];
            int drop = Math.Min(truck.Load, Math.Max(0, Catalog[truck.Destination].StockLimit - recipient.InputStock));
            recipient.InputStock += drop;
            truck.Load -= drop;
            if (drop > 0)
            {
                truck.Trips++;
                Deliveries++;
            }
            if (truck.Load == 0) truck.Cargo = Goods.None;
            hauls[t] = Haul.Waiting;
        }

        // A loop round the block is long, so the truck sets off again as soon as a quarter load fits: by the time it is back,
        // the shop has sold that much more.
        private bool NeedsGoods(in Shipment truck)
        {
            int limit = Catalog[truck.Destination].StockLimit, room = limit - Buildings[truck.Destination].InputStock;
            return room > 0 && room >= Math.Min(limit, Rules.TruckCapacity) / 4;
        }

        // The truck is filled up at the depot. It waits at the dock only while the depot has nothing and the truck is empty.
        private void Load(ref Shipment truck, int t)
        {
            ref var source = ref Buildings[truck.Source];
            int take = Math.Max(0, Math.Min(Rules.TruckCapacity - truck.Load, source.OutputStock));
            if (truck.Load + take == 0) return;     // wait at the dock for the next batch
            source.OutputStock -= take;
            truck.Load += take;
            truck.Cargo = Catalog[truck.Destination].Input;
            Leave(t, outbound[t], Haul.ToShop);
        }

        // Several trucks share a depot. A second one waits in the lane until the dock is free.
        private float DockRoom(int t)
        {
            var dock = planner.Place(docks[t]);
            for (int o = 0; o < Trucks.Length; o++)
                if (o != t && Trucks[o].Source == Trucks[t].Source && hauls[o] == Haul.Loading && Motions[o].Location.Distance(dock) < 1)
                    return Motions[t].Path.Length - Motions[t].Along - Streets.HalfLength * 2 - 2.5f;
            return float.MaxValue;
        }

        // Prototype street without a grid: straight along the avenue to the business and back.
        private void Shuttle(ref Shipment truck)
        {
            ref var source = ref Buildings[truck.Source];
            ref var recipient = ref Buildings[truck.Destination];
            if (truck.HaltTick > Clock.Ticks) return;       // somebody stands in front of the radiator with a gun
            var depot = truck.LoadingBay;
            var shop = Curb(truck.Destination);
            bool outbound = truck.Load != 0;
            Point next = outbound ? shop : depot;
            // Each lane runs along the avenue. Trucks cross to the unloading bay only at the destination.
            if (Math.Abs(next.Z - truck.Location.Z) > .001f) next = new Point(truck.Location.X, next.Z);
            truck.Location = truck.Location.Travel(next, Rules.TruckSpeed * Clock.Step);
            if (truck.Location.Distance(outbound ? shop : depot) > .001f) return;
            if (outbound)
            {
                recipient.InputStock += truck.Load;
                truck.Load = 0;
                truck.Cargo = Goods.None;
                truck.Trips++;
                Deliveries++;
                return;
            }
            int room = Catalog[truck.Destination].StockLimit - recipient.InputStock;
            truck.Load = Math.Min(room, Math.Min(source.OutputStock, Rules.TruckCapacity));
            if (truck.Load == 0) return;
            source.OutputStock -= truck.Load;
            truck.Cargo = Catalog[truck.Destination].Input;
        }

        // ---------------------------------------------------------------- ambush
        /// <summary>First reason why a soldier cannot stop a delivery, or None.</summary>
        public Obstacle CheckTruck(int member, int truck)
        {
            if (Jobs == null || Result != Outcome.Playing || (uint)member >= Crew.Length || (uint)truck >= Trucks.Length || Crew[member].Condition != Condition.Active)
                return Obstacle.Unavailable;
            int family = Crew[member].Family, owner = TruckOwner(truck);
            if (Economy != null)
            {
                if (Trucks[truck].Load == 0) return Obstacle.Unavailable;
                int seller = EarnerOf(Trucks[truck].Source);            // robbing our own barrels makes no sense
                if (seller == family) return Obstacle.OwnBusiness;
                if (seller >= 0 && AtPeace(family, seller)) return Obstacle.Truce;
            }
            if (owner == family) return Obstacle.OwnBusiness;
            if (owner >= 0 && AtPeace(family, owner)) return Obstacle.Truce;
            if (!Jobs.Jobs[(int)JobKind.Ambush].Gun || armed[member]) return Obstacle.None;
            for (int i = 0; i < Crew.Length; i++) if (After(i, JobKind.Ambush, Aim.Truck, truck, family) && armed[i]) return Obstacle.None;
            return Obstacle.NeedsGun;
        }

        /// <summary>Chance of stopping a delivery in percent.</summary>
        public int ChanceTruck(int member, int helpers) =>
            Percent(Jobs.Jobs[(int)JobKind.Ambush].Chance + (Crew[member].Nerve - 5) * Jobs.SkillPercent + helpers * Jobs.HelperPercent);

        /// <summary>Send a soldier to wait for a delivery truck on its way.</summary>
        public Obstacle StartAmbush(int member, int truck)
        {
            var obstacle = CheckTruck(member, truck);
            if (obstacle != Obstacle.None) return obstacle;
            Employ(member, new JobTask { Active = true, Kind = JobKind.Ambush, Aim = Aim.Truck, Who = truck }, Streets == null ? Roadside(member, truck) : Economy != null ? RoadBlock(member, truck) : Lookout(member, truck));
            if (watched != null) watched[member] = roundTrips[truck];
            return Obstacle.None;
        }

        // Prototype street: beside the lane, at the part of the route closest to him but not at either end.
        private Point Roadside(int member, int truck)
        {
            ref var cargo = ref Trucks[truck];
            float bay = cargo.LoadingBay.Z, shop = DoorOf(cargo.Destination).Z, low = Math.Min(bay, shop) + 5, high = Math.Max(bay, shop) - 5;
            float z = low > high ? (bay + shop) / 2 : Math.Max(low, Math.Min(high, Crew[member].Location.Z + member % PlayerCount));
            return new Point(cargo.LoadingBay.X + (cargo.LoadingBay.X < 0 ? -1.9f : 1.9f), z);
        }

        private const float LookoutStep = 2;        // metres between two places considered along the route
        private const float LookoutSide = 1.9f;     // metres from the middle of the lane to the robber
        private const float MissedLoop = 60;        // metres of walking a robber would rather spend than wait a whole loop

        /// <summary>
        /// Where a robber waits for a loaded truck: on the pavement side of the lane the truck really uses on Mulberry Street,
        /// on its way from the depot to the business, close to him and away from both ends and from crates and cars.
        /// </summary>
        private Point Lookout(int member, int truck)
        {
            var path = outbound[truck];
            var from = Crew[member].Location;
            bool loaded = hauls[truck] == Haul.ToShop && Trucks[truck].Load > 0;
            float passed = loaded ? Motions[truck].Along : -1, best = float.MaxValue;
            var pick = Roadside(member, truck);
            int part = 0;
            for (float along = 8; along < path.Length - 10; along += LookoutStep)
            {
                path.Pose(along, ref part, out var at, out var way);
                if (path.Parts[part].Curve != 0 || !path.Parts[part].Lane || Math.Abs(at.X) > 3) continue;     // Mulberry Street only
                for (float side = LookoutSide; side >= 1.3f; side -= .6f)
                {
                    var spot = new Point(at.X + way.Z * side, at.Z - way.X * side);
                    if (Blocked(spot)) continue;
                    float cost = from.Distance(spot) + (along < passed ? MissedLoop : 0) + (LookoutSide - side) * 4 + member % PlayerCount;
                    if (cost < best) { best = cost; pick = spot; }
                    break;
                }
            }
            return pick;
        }

        private bool Blocked(Point spot)
        {
            for (int s = 0; Obstacles != null && s < Obstacles.Length; s++)
                if (InsideBarrier(spot, s)) return true;
            return false;
        }

        private void Wait(int member)
        {
            ref var task = ref Tasks[member];
            ref var actor = ref Crew[member];
            ref var truck = ref Trucks[task.Who];
            if (Economy != null && !Watch(member) || actor.Travelling) return;
            int now = (int)Clock.Ticks, family = actor.Family;
            if (task.Started == 0)
            {
                if (truck.Load == 0 || truck.Location.Distance(actor.Location) > Jobs.AmbushReach) return;
                var job = Jobs.Jobs[(int)JobKind.Ambush];
                task.Started = now;
                task.Ends = now + job.Ticks;
                truck.HaltTick = Math.Max(truck.HaltTick, task.Ends + 1);
                return;
            }
            if (now >= task.Ends) Hijack(member, task.Who, family);
        }

        private void Hijack(int member, int id, int family)
        {
            ref var truck = ref Trucks[id];
            var job = Jobs.Jobs[(int)JobKind.Ambush];
            int owner = TruckOwner(id);
            bool success = truck.Load > 0 && Roll(ChanceTruck(member, Mates(member)));
            AddHeat(family, success ? job.Heat : job.Heat / 2);
            Strain(family, owner, job.Tension);
            if (Economy != null && EarnerOf(truck.Source) != owner) Strain(family, EarnerOf(truck.Source), job.Tension);
            if (Roll(job.Witness)) Alarm(MarkNear(truck.Location), family);
            File(member, JobKind.Ambush, id, success);
            QuitAll(Aim.Truck, id, family);
            truck.HaltTick = 0;
            if (!success)
            {
                Hurt(member, Jobs.WoundDamage);
                if (family == 0) News = "The driver stepped on it. " + Crew[member].Nickname + " did not get out of the way in time.";
                return;
            }
            int units = truck.Load, kept = 0, good = truck.Good, cash = Economy == null ? units * Jobs.CargoValue : Stash(family, good, units, -1, out kept);
            bool gun = Roll(Jobs.CargoGunPercent);
            if (gun) Stores[family].Guns++;
            Families[family].Dirty += cash;
            Families[family].Respect += job.Respect;
            Empty(ref truck);
            if (owner >= 0) Swear(owner, member);
            if (Economy != null)
            {
                string what = Economy.Goods[good].Name.ToLowerInvariant();
                TellPeople(family, owner, "The truck is ours: " + units + " " + what + (kept == 0 ? " sold for $" + cash : cash == 0 ? " for our store room" : ", " + kept + " for our store room and $" + cash + " for the rest") +
                    (gun ? ", and a gun under the crates." : "."), War.Names[family] + " robbed the " + what + " on the way to " + PlaceName(truck.Destination) + "!");
                return;
            }
            TellPeople(family, owner, "The truck is ours: $" + cash + (gun ? " of goods, and a gun under the crates." : " of goods."), War.Names[family] + " robbed our delivery for " + Catalog[truck.Destination].Name + "!");
        }
    }
}
