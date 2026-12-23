using System;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Trucks on the street grid of MainCity: right-hand traffic, round the block, never a U-turn.</summary>
public class FreightTests
{
    internal const int Frequency = 20;

    /// <summary>MainCity with the values of Little Italy.asset and the street grid switched on.</summary>
    internal static DistrictSimulation City(bool grid = true, bool crewed = true, int bleedSeconds = 90, int capacity = 14, float speed = 8)
    {
        var rules = new Rules
        {
            Frequency = Frequency, Cycle = 8 * Frequency, WashPercent = 80, HeatDecay = 100, RaidHeat = 100, ReportTicks = 60, DispatchTicks = 50, RaidTicks = 100, SentenceTicks = 550,
            BribeCost = 95, BribeReduction = 40, Bail = 120, Goal = 100000000, Deadline = 100000000, TruckCapacity = capacity, TruckSpeed = speed
        };
        BuildingArchetypeDef Make(Site kind, float x, float z, Goods input, Goods output, int limit, int sale, int risk = 0, int production = 0) =>
            new(kind, kind.ToString(), new Point(x, z), input, output, limit, sale, production, risk, 50);
        const float Line = 8.15f;
        var sites = new[]
        {
            Make(Site.Compound, -Line, -15.65f, Goods.None, Goods.None, 20, 0), Make(Site.Distillery, Line, -15.65f, Goods.Grain, Goods.Liquor, 18, 40, 5, 3),
            Make(Site.Grocery, -Line, 15.65f, Goods.Provisions, Goods.None, 18, 88), Make(Site.Speakeasy, Line, 15.65f, Goods.Liquor, Goods.None, 18, 145, 10),
            Make(Site.Restaurant, -Line, -37.65f, Goods.Provisions, Goods.None, 18, 103), Make(Site.Warehouse, Line, -37.65f, Goods.None, Goods.Provisions, 60, 0, 0, 14),
            Make(Site.Precinct, -Line, 37.65f, Goods.None, Goods.None, 1, 0), Make(Site.Hospital, Line, 37.65f, Goods.None, Goods.None, 1, 0)
        };
        var crew = new CharacterRecord[15];
        for (int i = 0; i < 15; i++) crew[i] = new CharacterRecord { Name = "Test " + i, Nickname = "T" + i, Health = 95, Pace = 4, Loyalty = 80, Destination = -1 };
        var sim = new DistrictSimulation(rules, sites, crew, 2000);
        if (!crewed) { if (grid) sim.EnableStreets(new StreetPlan()); return sim; }
        sim.EnableWar(new WarRules
        {
            Fee = 65, Heat = 12, Duration = 200, Recovery = 100, Required = 3, Names = new[] { "Rossi", "Vitale", "Moretti" }, Aggression = new[] { 0, 0, 0 },
            Tactics = new TacticalRules { Interval = 13, Damage = 17, CoverPercent = 55, PeaceTicks = 900, Gift = 35, Tribute = 60 }
        });
        sim.EnableEmergency(new EmergencyRules
        {
            Phones = new[] { new Point(-5.8f, -22), new Point(5.8f, 22) }, Recruits = new[] { "Sal Greco", "Rita Conti" },
            Tiers = new[] { new CompoundTier(0, 100, 0), new CompoundTier(200, 60, 1), new CompoundTier(500, 30, 2) },
            CallTicks = 4 * Frequency, BleedTicks = bleedSeconds * Frequency, StretcherTicks = 4 * Frequency, ArrestTicks = 3 * Frequency, RecruitTicks = 45 * Frequency,
            HushMoney = 25, ReportHeat = 10, HushHeat = 4, WitnessPace = 3.2f, PatrolSpeed = 10, AmbulanceSpeed = 10, HushReach = 1.5f
        });
        if (grid) sim.EnableStreets(new StreetPlan());
        return sim;
    }

    // Four businesses open from the first minute, nobody fights.
    private static DistrictSimulation Trading(bool grid, int capacity = 14, float speed = 8)
    {
        var sim = City(grid, false, capacity: capacity, speed: speed);
        for (int k = 0; k < 4; k++)
        {
            sim.Assign(k, Order.Operate, k + 1, default);
            sim.Crew[k].Location = sim.Crew[k].Goal;
            sim.Crew[k].Travelling = false;
        }
        return sim;
    }

    private static double Degrees(Point a, Point b) =>
        Math.Abs(Math.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z)) * 180 / Math.PI;

    [Test]
    public void TrucksNeverTurnRoundOnTheSpotAndNeverSlide()
    {
        var sim = Trading(true);
        int trucks = sim.Trucks.Length;
        var heading = new Point[trucks];
        double sharpest = 0, sideways = 0, fastestTurn = 0;
        float jump = 0;
        for (int i = 0; i < 1200 * Frequency; i++)
        {
            sim.Advance(1.0 / Frequency);
            for (int t = 0; t < trucks; t++)
            {
                var motion = sim.Motions[t];
                float metres = motion.Location.Distance(motion.LastLocation);
                double turn = Degrees(motion.LastFacing, motion.Facing);
                jump = Math.Max(jump, metres);
                fastestTurn = Math.Max(fastestTurn, turn);
                if (metres < .001f) Assert.That(turn, Is.LessThan(.5), $"truck {t} turned on the spot after {i / Frequency} s");
                if (metres < .02f) continue;
                var way = new Point(motion.Location.X - motion.LastLocation.X, motion.Location.Z - motion.LastLocation.Z);
                sideways = Math.Max(sideways, Degrees(way, motion.Facing));
                // Stops do not reset the memory: after unloading the truck drives on in the same direction.
                if (heading[t].X != 0 || heading[t].Z != 0) sharpest = Math.Max(sharpest, Degrees(heading[t], way));
                heading[t] = way;
            }
        }
        TestContext.Out.WriteLine($"sharpest change {sharpest:0.0} degrees, turn per tick {fastestTurn:0.0}, slip {sideways:0.0}, longest step {jump:0.00} m");
        Assert.That(sharpest, Is.LessThan(20));
        Assert.That(sideways, Is.LessThan(15), "a truck rolls forward, it does not slide");
        Assert.That(jump, Is.LessThan(.6f), "no truck jumps");
        Assert.That(sim.Trucks.Min(t => t.Trips), Is.GreaterThan(5), "every truck works all evening");
    }

    [Test]
    public void TrucksKeepRightAndStopOnTheSideOfTheBusiness()
    {
        var sim = Trading(true);
        int straight = 0, stops = 0;
        for (int i = 0; i < 900 * Frequency; i++)
        {
            sim.Advance(1.0 / Frequency);
            for (int t = 0; t < sim.Trucks.Length; t++)
            {
                var motion = sim.Motions[t];
                var door = sim.Catalog[sim.Trucks[t].Destination].Door;
                if (sim.Hauls[t] == Haul.Unloading)
                {
                    stops++;
                    Assert.That(Math.Sign(motion.Location.X), Is.EqualTo(Math.Sign(door.X)), "unloads at the kerb of the business");
                    Assert.That(Math.Abs(motion.Location.Z - door.Z), Is.LessThan(7));
                    Assert.That(motion.Location.X * motion.Facing.Z, Is.GreaterThan(0), "arrives in the lane on that side");
                }
                if (Math.Abs(motion.Location.X) > 5.4f || Math.Abs(motion.Facing.Z) < .995f) continue;
                float crossing = Math.Abs(motion.Location.Z) % 53.3f;
                if (crossing < 16 || crossing > 37) continue;               // corners are allowed to cut across
                straight++;
                Assert.That(motion.Location.X * motion.Facing.Z, Is.GreaterThan(-.7f), "nobody drives in the oncoming lane");
            }
        }
        Assert.That(straight, Is.GreaterThan(1000));
        Assert.That(stops, Is.GreaterThan(1000));
    }

    [Test]
    public void LongerTripsFeedTheShopsAsWellAsBefore()
    {
        int[] Run(DistrictSimulation sim, out double stops)
        {
            sim.Advance(60);
            var before = sim.Buildings.Select(b => b.Sales).ToArray();
            int trips = sim.Deliveries;
            sim.Advance(1200);
            stops = (sim.Deliveries - trips) / 20.0;
            return sim.Buildings.Select((b, i) => b.Sales - before[i]).ToArray();
        }
        var old = Run(Trading(false, 4, 5), out double oldStops);
        var now = Run(Trading(true), out double newStops);
        TestContext.Out.WriteLine($"old {oldStops:0.0} stops, {old.Sum() / 20.0:0.0} sales a minute; new {newStops:0.0} stops, {now.Sum() / 20.0:0.0} sales a minute");
        for (int i = 1; i < 5; i++) Assert.That(now[i], Is.GreaterThan(old[i] * .9), $"business {i} must not starve");
    }

    [Test]
    public void AmbushWaitsBesideTheLaneAndTheTruckStandsStill()
    {
        for (int truck = 0; truck < 4; truck++)
        {
            var sim = JobTests.Open(moves: 20);
            sim.EnableStreets(new StreetPlan());
            sim.GiveGun(0, true);
            int owner = sim.Buildings[sim.Trucks[truck].Destination].Owner;
            if (owner <= 0) continue;
            Assert.That(sim.StartAmbush(0, truck), Is.EqualTo(Obstacle.None));
            var spot = sim.Crew[0].Goal;
            Assert.That(Math.Abs(spot.X), Is.LessThan(5.4f), "he waits on Mulberry Street, not inside a house");
            Assert.That(JobTests.Until(sim, () => sim.Trucks[truck].HaltTick > sim.Clock.Ticks, 300), $"loaded truck {truck} passes the robber");
            sim.Advance(.6);
            var stopped = sim.Trucks[truck].Location;
            Assert.That(stopped.Distance(sim.Crew[0].Location), Is.LessThan(8));
            while (sim.Trucks[truck].HaltTick > sim.Clock.Ticks + 1 && sim.Tasks[0].Active)
            {
                sim.Advance(1.0 / JobTests.Frequency);
                Assert.That(sim.Trucks[truck].Location.Distance(stopped), Is.LessThan(.02f), "the truck stands still at gunpoint");
            }
            Assert.That(JobTests.Until(sim, () => !sim.Tasks[0].Active, 30));
            Assert.That(sim.Trucks[truck].Load, Is.Zero);
            Assert.That(sim.Families[0].Dirty, Is.Positive);
            int trips = sim.Trucks[truck].Trips;
            Assert.That(JobTests.Until(sim, () => sim.Trucks[truck].Trips > trips, 400), "the robbed truck goes back to work");
            return;
        }
        Assert.Fail("no rival truck to rob");
    }

    [Test]
    public void VehiclesHardlyEverTouchAndNobodyGetsStuck()
    {
        var sim = City();
        for (int k = 0; k < 4; k++) sim.Buildings[k + 1].InputStock = 0;
        int touching = 0, ticks = 1800 * Frequency;
        var still = new int[sim.Motions.Length];
        int longest = 0;
        for (int i = 0; i < ticks; i++)
        {
            if (i % (90 * Frequency) == 0) sim.Fall(Aim.Resident, i, new Point(i % 3 * 6 - 6, i / 90 % 60 - 30), i % 2 == 0);
            sim.Advance(1.0 / Frequency);
            bool overlap = false;
            for (int a = 0; a < sim.Motions.Length; a++)
            {
                bool driving = a < sim.Trucks.Length ? sim.Hauls[a] is Haul.ToShop or Haul.ToDepot : sim.Ambulance.State is CallState.Returning && a == sim.AmbulanceCar;
                still[a] = driving && sim.Motions[a].Speed < .1f ? still[a] + 1 : 0;
                longest = Math.Max(longest, still[a]);
                for (int b = a + 1; b < sim.Motions.Length; b++) overlap |= sim.Motions[a].Location.Distance(sim.Motions[b].Location) < 1.7f;
            }
            if (overlap) touching++;
        }
        TestContext.Out.WriteLine($"touching {touching * 100.0 / ticks:0.00}% of the time, longest standstill {longest / Frequency} s");
        Assert.That(touching * 100.0 / ticks, Is.LessThan(1));
        Assert.That(longest / Frequency, Is.LessThan(60));
    }

    [Test]
    public void DrivingDoesNotAllocate()
    {
        var sim = City();
        sim.Fall(Aim.Resident, 1, new Point(-2, -20), true);
        sim.Advance(5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        sim.Advance(300);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(2048));
    }
}
