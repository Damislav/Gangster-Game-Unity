using System;
using System.Collections.Generic;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Family cars: keys, trips, parking, traffic, bullets and fire. The city is the one of the economy tests.</summary>
public class CarTests
{
    private const int Frequency = 20;
    private static readonly Point Far = new(-6.6f, 70), Close = new(-6.6f, -5);

    internal static CarRules Garage(int cars = 2) => new()
    {
        Models = new[] { new CarDef("Sedan", 400, 4, 220, 9.5f, 1.9f, 3, 2.7f, 1.7f), new CarDef("Runabout", 250, 2, 160, 10.5f, 2.3f, 3.2f, 2.9f, 1.8f) },
        Starting = Enumerable.Range(0, 3).Select(_ => Enumerable.Range(0, cars).Select(k => k % 2).ToArray()).ToArray()
    };

    internal static DistrictSimulation City(int cars = 2, bool quiet = true, int still = 0, int dining = 0, uint seed = 1931, CarRules rules = null, int cash = 300)
    {
        // The garage has to open before the streets, because the streets count all vehicles.
        var sim = EconomyTests.City(still, dining, seed: seed, grid: false, cash: cash);
        sim.EnableCars(rules ?? Garage(cars));
        sim.EnableStreets(new StreetPlan());
        if (quiet) for (int i = sim.PlayerCount; i < sim.Crew.Length; i++) { sim.Crew[i].Condition = Condition.Booked; sim.Crew[i].ReleaseTick = int.MaxValue; }
        for (int i = 0; i < sim.Crew.Length; i++) sim.Crew[i].Location = sim.Crew[i].Goal = sim.Catalog[sim.Crew[i].Home].Door;
        return sim;
    }

    private static void Step(DistrictSimulation sim) { sim.Ledger.Heat = 0; sim.Advance(1.0 / Frequency); }
    private static bool Until(DistrictSimulation sim, Func<bool> done, int seconds, Action each = null)
    {
        for (int i = 0; i < seconds * Frequency; i++) { if (done()) return true; Step(sim); each?.Invoke(); }
        return done();
    }
    private static Point At(DistrictSimulation sim, int car) => sim.CarMotion(car).Location;

    // Drive with everybody until the car is on the road.
    private static DistrictSimulation OnTheRoad(out int car, int cars = 2, CarRules rules = null)
    {
        var sim = City(cars, rules: rules);
        car = 0;
        Assert.That(sim.AssignCar(0, 0), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Assign(0, Order.Move, -1, Far));
        Assert.That(Until(sim, () => sim.Cars[0].State == CarState.Driving && sim.CarMotion(0).Speed > 4, 60));
        return sim;
    }

    private static void NoOverlap(DistrictSimulation sim)
    {
        for (int a = 0; a < sim.Motions.Length; a++)
            for (int b = a + 1; b < sim.Motions.Length; b++)
                if (sim.Tangled(a, b)) Assert.Fail($"vehicles {a} and {b} overlap at {sim.Motions[a].Location.X:0.0}, {sim.Motions[a].Location.Z:0.0} at second {sim.Clock.Ticks / Frequency}");
    }

    [Test]
    public void CarsStartAtFreeKerbsNearTheHouse()
    {
        var sim = City(3);
        Assert.That(sim.Cars.Count(c => c.Family >= 0), Is.EqualTo(9));
        Assert.That(sim.Motions.Length, Is.EqualTo(sim.Trucks.Length + 2 + 9));
        for (int c = 0; c < 9; c++)
        {
            Assert.That(sim.Cars[c].State, Is.EqualTo(CarState.Parked));
            var home = sim.Catalog[sim.Crew[sim.Cars[c].Family * sim.PlayerCount].Home].Door;
            Assert.That(At(sim, c).Distance(home), Is.LessThan(60));
            foreach (var group in sim.Obstacles.Where(o => o != null)) foreach (var barrier in group)
                Assert.That(Math.Abs(barrier.Centre.X - At(sim, c).X) > barrier.Size.X / 2 + .95f || Math.Abs(barrier.Centre.Z - At(sim, c).Z) > barrier.Size.Z / 2 + 2.5f, "a family car stands inside a cover car");
        }
        for (int a = 0; a < sim.Motions.Length; a++) for (int b = a + 1; b < sim.Motions.Length; b++) if (b >= sim.CarVehicle(0)) Assert.That(sim.Motions[a].Location.Distance(sim.Motions[b].Location), Is.GreaterThan(6));
        NoOverlap(sim);
    }

    [Test]
    public void KeysFollowTheRules()
    {
        var sim = City();
        Assert.That(sim.CheckCar(0, 2), Is.EqualTo(Obstacle.NoCar));
        Assert.That(sim.CheckCar(0, 3), Is.EqualTo(Obstacle.WrongPlace));
        Assert.That(sim.AssignCar(0, 0), Is.EqualTo(Obstacle.None));
        Assert.That(sim.AssignCar(1, 0), Is.EqualTo(Obstacle.None), "a parked car changes hands");
        Assert.That(sim.CarOf(0), Is.EqualTo(-1));
        Assert.That(sim.AssignCar(1, 1), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Cars[0].Keeper, Is.EqualTo(-1), "one key per soldier");
        Assert.That(sim.CarOf(1), Is.EqualTo(1));
        sim.AssignCar(1, -1);
        Assert.That(sim.CarOf(1), Is.EqualTo(-1));
    }

    [Test]
    public void FarErrandsUseTheCarInTheRightOrderAndShortOnesDoNot()
    {
        var sim = City();
        sim.AssignCar(0, 0);
        sim.Assign(0, Order.Move, -1, Close);
        Assert.That(Until(sim, () => !sim.Crew[0].Travelling, 30, () => Assert.That(sim.RideOf(0), Is.EqualTo(-1))), "a short way is walked");
        sim.Assign(0, Order.Move, -1, Far);
        var phases = new List<string>();
        var before = sim.Crew[0].Location;
        float jump = 0;
        bool there = Until(sim, () => !sim.Crew[0].Travelling && sim.RideOf(0) < 0, 150, () =>
        {
            string now = sim.RideOf(0) < 0 ? sim.WalkingToCar(0) >= 0 ? "to car" : "walk" : sim.PhaseOf(0) + " " + sim.Cars[0].State;
            if (phases.Count == 0 || phases[^1] != now) phases.Add(now);
            jump = Math.Max(jump, before.Distance(sim.Crew[0].Location));
            before = sim.Crew[0].Location;
        });
        Assert.That(there, string.Join(", ", phases));
        Assert.That(string.Join(", ", phases), Is.EqualTo("to car, GettingIn Boarding, Seated Driving, GettingOut Leaving, walk"));
        Assert.That(jump, Is.LessThan(1.6f), "nobody teleports");
        Assert.That(sim.Crew[0].Location.Distance(Far), Is.LessThan(.1f));
        Assert.That(At(sim, 0).Distance(Far), Is.LessThan(40));
        Assert.That(sim.Cars[0].State, Is.EqualTo(CarState.Parked));
    }

    [Test]
    public void NobodyWalksThroughACar()
    {
        var sim = City();
        sim.AssignCar(0, 0);
        sim.Assign(0, Order.Move, -1, Far);
        Until(sim, () => sim.RideOf(0) >= 0, 60, () =>
        {
            var m = sim.CarMotion(0); var p = sim.Crew[0].Location;
            float dx = p.X - m.Location.X, dz = p.Z - m.Location.Z;
            Assert.That(Math.Abs(dx * m.Facing.X + dz * m.Facing.Z) > 2.5f || Math.Abs(dx * m.Facing.Z - dz * m.Facing.X) > .95f, "the driver walks through the car");
        });
        Assert.That(sim.SeatOf(0), Is.EqualTo(0));
    }

    [Test]
    public void MatesOnTheSameErrandRideAlong()
    {
        var sim = City();
        sim.AssignCar(0, 0);
        for (int i = 0; i < 3; i++) sim.Assign(i, Order.Move, -1, new Point(Far.X, Far.Z + i));
        sim.Assign(3, Order.Move, -1, new Point(6.6f, -90));
        Assert.That(Until(sim, () => sim.Cars[0].State == CarState.Driving, 60));
        Assert.That(Enumerable.Range(0, 4).Select(sim.RideOf), Is.EqualTo(new[] { 0, 0, 0, -1 }));
        Assert.That(Enumerable.Range(0, 3).Select(sim.SeatOf).Distinct().Count(), Is.EqualTo(3));
        Until(sim, () => sim.CarMotion(0).Speed > 5, 30);
        for (int i = 0; i < 3; i++) Assert.That(sim.Crew[i].Location.Distance(At(sim, 0)), Is.LessThan(.01f), "riders are where the car is");
        Assert.That(Until(sim, () => Enumerable.Range(0, 3).All(i => !sim.Crew[i].Travelling && sim.RideOf(i) < 0), 150));
    }

    [Test]
    public void OrdersMayChangeOnTheRoad()
    {
        var sim = OnTheRoad(out int car);
        double sharpest = 0;
        void Watch()
        {
            var m = sim.CarMotion(car);
            sharpest = Math.Max(sharpest, Math.Acos(Math.Clamp(m.Facing.X * m.LastFacing.X + m.Facing.Z * m.LastFacing.Z, -1, 1)) * 180 / Math.PI);
            Assert.That(m.Location.Distance(m.LastLocation), Is.LessThan(1.2f), "the car jumps");
        }
        for (int s = 0; s < 3 * Frequency; s++) { Step(sim); Watch(); }
        sim.Assign(0, Order.Move, -1, new Point(6.6f, -70));
        for (int s = 0; s < 4 * Frequency; s++) { Step(sim); Watch(); }
        Assert.That(sim.RideOf(0), Is.EqualTo(0));
        sim.Assign(0, Order.Move, -1, new Point(50, 15));
        Assert.That(Until(sim, () => sim.RideOf(0) < 0 && !sim.Crew[0].Travelling, 200, Watch));
        Assert.That(sim.Crew[0].Location.Distance(new Point(50, 15)), Is.LessThan(.1f));
        Assert.That(sharpest, Is.LessThan(12), "nobody turns round on the spot");
    }

    [Test]
    public void CancelledTripEndsAtTheNextFreeKerb()
    {
        var sim = OnTheRoad(out int car);
        sim.Assign(0, Order.Move, -1, sim.Crew[0].Location);
        Assert.That(Until(sim, () => sim.Cars[car].State == CarState.Parked && sim.RideOf(0) < 0, 90));
        Assert.That(sim.CarMotion(car).Speed, Is.EqualTo(0));
    }

    [Test]
    public void CalmDriversWaitAtRedAndFrightenedOnesDoNot()
    {
        int calm = 0, afraid = 0;
        foreach (bool shot in new[] { false, true })
        {
            var sim = City(2);
            sim.AssignCar(0, 0);
            int red = 0;
            for (int trip = 0; trip < 8; trip++)
            {
                sim.Assign(0, Order.Move, -1, trip % 2 == 0 ? new Point(-50, 70) : new Point(50, -70));
                bool inside = false;
                Until(sim, () => !sim.Crew[0].Travelling && sim.RideOf(0) < 0, 150, () =>
                {
                    if (shot && sim.Cars[0].State == CarState.Driving) sim.Cars[0].FleeUntil = (int)sim.Clock.Ticks + 20;
                    var m = sim.CarMotion(0);
                    float x = m.Location.X - MathF.Round(m.Location.X / 44) * 44, z = m.Location.Z - MathF.Round(m.Location.Z / 53.3f) * 53.3f;
                    bool now = Math.Abs(x) < 5 && Math.Abs(z) < 5.4f;
                    // Straight on or left over a light that has been red for a while. Turning right on red is legal.
                    if (now && !inside && m.Speed > 1 && !sim.Green(Math.Abs(m.Facing.X) > .9f) && Math.Max(Math.Abs(m.Facing.X), Math.Abs(m.Facing.Z)) > .97f && sim.LightClock % 13.5 > 2 && sim.LightClock % 13.5 < 10) red++;
                    inside = now;
                });
            }
            if (shot) afraid = red; else calm = red;
        }
        Assert.That(calm, Is.EqualTo(0));
        Assert.That(afraid, Is.GreaterThan(0));
    }

    [Test]
    public void DriverUnderFireIsFasterAndCalmsDown()
    {
        float Top(bool shot)
        {
            var sim = OnTheRoad(out int car);
            float top = 0;
            for (int i = 0; i < 20 * Frequency && sim.Cars[car].State == CarState.Driving; i++) { if (shot) sim.Cars[car].FleeUntil = (int)sim.Clock.Ticks + 10; Step(sim); top = Math.Max(top, sim.CarMotion(car).Speed); }
            return top;
        }
        float calm = Top(false), afraid = Top(true);
        TestContext.Out.WriteLine($"calm {calm:0.0} m/s, under fire {afraid:0.0} m/s");
        Assert.That(calm, Is.LessThanOrEqualTo(9.6f));
        Assert.That(afraid, Is.GreaterThan(calm * 1.2f));
    }

    [Test]
    public void HunterShootsAtTheCarAndTheDriverFlees()
    {
        var sim = City(2, rules: Garage());
        int hunter = sim.PlayerCount;
        sim.AssignCar(0, 0);
        sim.Crew[hunter].Condition = Condition.Active;
        for (int i = 0; i < sim.Crew.Length; i++) if (sim.Armed(i) && sim.Crew[i].Family == 1) hunter = i;
        sim.Crew[hunter].Condition = Condition.Active;
        Assert.That(sim.Armed(hunter));
        sim.Assign(0, Order.Move, -1, Far);
        Assert.That(Until(sim, () => sim.Cars[0].State == CarState.Boarding, 60));
        // Across the street, whichever way the car stands.
        var way = sim.CarMotion(0).Facing;
        sim.Crew[hunter].Location = new Point(At(sim, 0).X - way.Z * 10.85f, At(sim, 0).Z + way.X * 10.85f);
        Assert.That(sim.StartJobOn(hunter, JobKind.Kill, 0), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.CarHitCount > 1, 20));
        Assert.That(sim.Fleeing(0));
        Assert.That(sim.CarHealth(0), Is.LessThan(100));
        Assert.That(sim.CarHits[0].Shooter, Is.EqualTo(hunter));
        Assert.That(sim.Foe(0), Is.EqualTo(-1), "nobody fights on foot from a seat");
    }

    // One armed rival, everybody else of the rivals is away.
    private static int Gunman(DistrictSimulation sim)
    {
        int gunman = Array.FindIndex(sim.Crew, c => c.Family == 1 && sim.Armed(Array.IndexOf(sim.Crew, c)));
        Assert.That(gunman, Is.GreaterThanOrEqualTo(sim.PlayerCount));
        sim.Crew[gunman].Condition = Condition.Active;
        sim.Crew[gunman].Order = Order.Guard;
        return gunman;
    }

    [TestCase(Accord.War, Stance.Defensive, 200f, true)]
    [TestCase(Accord.Neutral, Stance.Defensive, 200f, false)]
    [TestCase(Accord.War, Stance.HoldFire, 200f, false)]
    [TestCase(Accord.War, Stance.Defensive, 0f, false)]
    public void GuardsShootAtEnemyCarsOnlyInAWar(Accord accord, Stance stance, float reach, bool shoots)
    {
        var rules = Garage();
        rules.PostReach = reach;                            // every place counts as a post, or none
        rules.PostRest = 0;
        var sim = City(rules: rules);
        int guard = Gunman(sim);
        if (accord == Accord.War) sim.Negotiate(0, 1, Accord.War);
        sim.Crew[guard].Stance = stance;
        sim.AssignCar(0, 0);
        sim.Assign(0, Order.Move, -1, Far);
        Assert.That(Until(sim, () => sim.Cars[0].State == CarState.Boarding, 60));
        var way = sim.CarMotion(0).Facing;
        var post = new Point(At(sim, 0).X - way.Z * 7, At(sim, 0).Z + way.X * 7);
        bool shot = Until(sim, () => sim.Fleeing(0), 20, () => { sim.Crew[guard].Location = sim.Crew[guard].Goal = post; sim.Crew[guard].Travelling = false; });
        Assert.That(shot, Is.EqualTo(shoots));
        Assert.That(sim.Fighters[guard].Shots > 0, Is.EqualTo(shoots));
    }

    [Test]
    public void AfterAShootingTheGuardsRest()
    {
        var rules = Garage();
        rules.PostReach = 200;
        var sim = City(rules: rules);
        int guard = Gunman(sim), last = -1, incidents = 0;
        sim.Negotiate(0, 1, Accord.War);
        sim.AssignCar(0, 0);
        bool away = true;
        for (int t = 0; t < 1200 * Frequency; t++)
        {
            if (!sim.Crew[0].Travelling && sim.RideOf(0) < 0) { sim.Assign(0, Order.Move, -1, away ? Far : new Point(-6.6f, -30)); away = !away; }
            // The guard is beside the car all the time and still has to wait.
            sim.Crew[guard].Location = sim.Crew[guard].Goal = new Point(At(sim, 0).X + 7, At(sim, 0).Z);
            sim.Crew[guard].Travelling = false;
            sim.Crew[0].Health = 100;
            sim.Cars[0].Health = 100;
            Step(sim);
            if (sim.Fleeing(0)) { if (last < 0 || t - last > 60 * Frequency) incidents++; last = t; }
        }
        TestContext.Out.WriteLine($"{incidents} shootings in 20 minutes");
        Assert.That(incidents, Is.InRange(1, 5));
    }

    [Test]
    public void AnAttackOnACarIsAimedAtTheDriverAndWorksFromAnotherCar()
    {
        var sim = City(rules: Garage());
        int hunter = Gunman(sim), mine = Array.FindIndex(sim.Cars, c => c.Family == 1);
        Assert.That(sim.StartJobOnCar(hunter, JobKind.Kill, 0), Is.EqualTo(Obstacle.NobodyThere), "nobody has the keys yet");
        sim.AssignCar(0, 0);
        Assert.That(sim.AssignCar(hunter, mine), Is.EqualTo(Obstacle.None));
        sim.Assign(0, Order.Move, -1, Far);
        Assert.That(Until(sim, () => sim.Cars[0].State == CarState.Driving, 60));
        Assert.That(sim.StartJobOnCar(hunter, JobKind.Kill, 0), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Tasks[hunter].Who, Is.EqualTo(0));
        bool there = false;
        Assert.That(Until(sim, () => sim.RideOf(hunter) >= 0 && sim.Fighters[hunter].Shots > 0, 900, () =>
        {
            sim.Crew[0].Health = 100;
            if (!sim.Crew[0].Travelling && sim.RideOf(0) < 0) { sim.Assign(0, Order.Move, -1, there ? Far : new Point(-6.6f, -60)); there = !there; }
        }), "somebody in the own car shoots at the other one");
    }

    [Test]
    public void BurningCarIsLeftExplodesAndIsTowedAway()
    {
        var sim = OnTheRoad(out int car);
        sim.BlastCars(At(sim, car), 5, 10000, 1);
        Assert.That(sim.Cars[car].State, Is.EqualTo(CarState.Burning));
        int blast = sim.Cars[car].BlastTick;
        Assert.That(Until(sim, () => sim.RideOf(0) < 0, 4), "everybody jumps out in time");
        Assert.That(sim.Clock.Ticks, Is.LessThan(blast));
        Assert.That(Until(sim, () => sim.Cars[car].State == CarState.Wreck, 10));
        Assert.That(sim.CarOf(0), Is.EqualTo(-1));
        Assert.That(sim.CheckCar(0, car), Is.EqualTo(Obstacle.NoCar));
        Assert.That(sim.Families[1].Heat, Is.GreaterThan(0));
        Assert.That(Until(sim, () => sim.Cars[car].Family < 0, 90), "the wreck is towed away");
        Assert.That(sim.CheckBuyCar(0, 0), Is.Not.EqualTo(Obstacle.GarageFull));
    }

    [Test]
    public void BuyingAndRepairCostMoney()
    {
        var sim = City(2, cash: 700);
        Assert.That(sim.BuyCar(0, 0), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Purse(0), Is.EqualTo(300));
        Assert.That(sim.CheckBuyCar(0, 0), Is.EqualTo(Obstacle.GarageFull));
        Assert.That(sim.CheckBuyCar(1, 0), Is.EqualTo(Obstacle.NeedsMoney).Or.EqualTo(Obstacle.None));
        NoOverlap(sim);
        int near = Enumerable.Range(0, 3).First(c => sim.CheckRepair(c) != Obstacle.WrongPlace);
        Assert.That(sim.CheckRepair(near), Is.EqualTo(Obstacle.Unavailable));
        sim.Cars[near].Health -= 50;
        Assert.That(sim.Repair(near), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Purse(0), Is.EqualTo(200));
        Assert.That(sim.CarHealth(near), Is.EqualTo(100));
    }

    [Test]
    public void ArrestedSoldierLosesTheKeysAndTheCarStays()
    {
        var sim = City();
        sim.AssignCar(0, 0);
        var at = At(sim, 0);
        sim.Crew[0].Condition = Condition.Booked;
        sim.Crew[0].ReleaseTick = int.MaxValue;
        Step(sim);
        Assert.That(sim.Cars[0].Keeper, Is.EqualTo(-1));
        Assert.That(At(sim, 0).Distance(at), Is.EqualTo(0));
    }

    [Test]
    public void RivalsBuyAndDriveCarsByTheSameRulesAndRidersStayWithTheirCar()
    {
        var sim = City(2, false, 80, 60, 1931, cash: 900);
        for (int i = 0; i < 2; i++) sim.AssignCar(i, i);
        int rides = 0;
        long most = 0;
        for (int t = 0; t < 2400 * Frequency; t++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            sim.Advance(1.0 / Frequency);
            if (t > 1200) most += GC.GetAllocatedBytesForCurrentThread() - before;
            for (int i = 0; i < sim.Crew.Length; i++)
            {
                int car = sim.RideOf(i);
                if (car < 0) continue;
                if (i >= sim.PlayerCount) rides++;
                Assert.That(sim.Crew[i].Condition, Is.EqualTo(Condition.Active), "only healthy people sit in a car");
                Assert.That(sim.Foe(i), Is.EqualTo(-1), "nobody fights on foot from a seat");
                Assert.That(sim.Cars[car].Family, Is.EqualTo(sim.Crew[i].Family));
                if (sim.PhaseOf(i) == RidePhase.Seated) Assert.That(sim.Crew[i].Location.Distance(At(sim, car)), Is.LessThan(.01f));
            }
        }
        Assert.That(rides, Is.GreaterThan(1000), "rivals drive as well");
        Assert.That(most / (2400.0 * Frequency), Is.LessThan(32), "bytes per tick, news texts included");
    }

    [Test]
    public void EightTimesSpeedGivesTheSameEvening()
    {
        string Evening(int steps)
        {
            var sim = City(3, false, 60, 60);
            for (int i = 0; i < 3; i++) { sim.AssignCar(i, i); sim.Assign(i, Order.Move, -1, new Point(50 - i * 50, 70)); }
            for (int i = 0; i < 300 * Frequency / steps; i++) sim.Advance(steps / (double)Frequency);
            return string.Join(";", sim.Motions.Select(m => $"{m.Location.X:R},{m.Location.Z:R}")) + sim.CarHitCount + sim.Clock.Ticks;
        }
        Assert.That(Evening(8), Is.EqualTo(Evening(1)));
    }

    [Test]
    public void EverybodyOnTheRoadAtOnceWithoutTouchingOrJams([Values(5u, 1931u)] uint seed)
    {
        var sim = City(3, false, 55, 55, seed);
        var dice = new Random((int)seed);
        var still = new int[sim.Motions.Length];
        int longest = 0, trips = 0, touching = 0, worst = 0;
        for (int i = 0; i < 3; i++) sim.AssignCar(i, i);
        for (int t = 0; t < 1800 * Frequency; t++)
        {
            for (int i = 0; i < 3; i++)
                if (sim.Crew[i].Condition == Condition.Active && !sim.Crew[i].Travelling && sim.RideOf(i) < 0 && t % 100 == i * 30)
                {
                    int car = Array.FindIndex(sim.Cars, c => c.Family == 0 && c.Keeper < 0 && c.State == CarState.Parked);
                    if (sim.CarOf(i) < 0 && car >= 0) sim.AssignCar(i, car);
                    if (sim.Assign(i, Order.Move, -1, new Point(dice.Next(-2, 3) * 44 + 6.6f, dice.Next(-90, 90)))) trips++;
                }
            if (t % 1800 == 900) sim.Fall(Aim.Resident, t % 50, new Point(t / 1800 % 3 * 6 - 6, t / 90 % 60 - 30), true);
            Step(sim);
            for (int a = 0; a < sim.Motions.Length; a++)
            {
                for (int b = a + 1; b < sim.Motions.Length; b++) if (sim.Tangled(a, b)) touching++;
                bool robbed = a < sim.Trucks.Length && (sim.Trucks[a].HaltTick > sim.Clock.Ticks || sim.Hauls[a] is not (Haul.ToShop or Haul.ToDepot));
                bool idle = a >= sim.CarVehicle(0) ? sim.Cars[a - sim.CarVehicle(0)].State != CarState.Driving : sim.Motions[a].Parked || robbed;
                still[a] = !idle && Math.Abs(sim.Motions[a].Speed) < .1f ? still[a] + 1 : 0;
                if (still[a] > longest) { longest = still[a]; worst = a; }
            }
        }
        TestContext.Out.WriteLine($"{trips} player trips, longest standstill {longest / Frequency} s of vehicle {worst}, touching {touching} vehicle ticks, squeezes {sim.SqueezeCount}, hits {sim.CarHitCount}, deliveries {sim.Deliveries}, own cars left {sim.Cars.Count(c => c.Family == 0)}");
        Assert.That(trips, Is.GreaterThan(20));
        Assert.That(longest / Frequency, Is.LessThan(75), "no permanent jam");
        Assert.That(touching, Is.LessThanOrEqualTo(sim.SqueezeCount * 5 * Frequency), "only the documented last way out of a jam lets vehicles touch");
        Assert.That(sim.SqueezeCount, Is.LessThan(3));
    }

    // Evenings that once ended in a jam or with vehicles inside each other: a taken kerb place, a tail against a parked car, a place too close behind another one.
    [TestCase(264u, 1500)]
    [TestCase(856u, 1250)]
    [TestCase(2188u, 300)]
    [TestCase(486u, 1100)]
    [TestCase(893u, 800)]
    [TestCase(2299u, 900)]
    [TestCase(12079u, 250)]
    public void EveningsThatOnceJammedStayFluent(uint seed, int seconds)
    {
        bool war = seed is 486u or 893u or 2299u or 12079u;
        var sim = war ? City(2, false, 80, 60, seed, cash: 900) : City(3, false, 55, 55, seed);
        var dice = new Random((int)seed);
        var still = new int[sim.Motions.Length];
        int longest = 0, touching = 0, run = 0;
        for (int i = 0; i < (war ? 2 : 3); i++) sim.AssignCar(i, i);
        for (int t = 0; t < seconds * Frequency; t++)
        {
            for (int i = 0; i < 3; i++)
                if (war && t % 600 == 0) sim.StartJobOn(i, JobKind.Kill, 5 + (t / 600 + i) % 10);
                else if (!war && t % 100 == i * 30 && sim.Crew[i].Condition == Condition.Active && !sim.Crew[i].Travelling && sim.RideOf(i) < 0)
                {
                    int car = Array.FindIndex(sim.Cars, c => c.Family == 0 && c.Keeper < 0 && c.State == CarState.Parked);
                    if (sim.CarOf(i) < 0 && car >= 0) sim.AssignCar(i, car);
                    sim.Assign(i, Order.Move, -1, new Point(dice.Next(-2, 3) * 44 + 6.6f, dice.Next(-90, 90)));
                }
            if (t % 1800 == 900) sim.Fall(Aim.Resident, t % 50, new Point(t / 1800 % 3 * 6 - 6, t / 90 % 60 - 30), true);
            if (!war) sim.Ledger.Heat = 0;
            long before = sim.Clock.Ticks;
            sim.Advance(1.0 / Frequency);
            if (sim.Clock.Ticks == before) break;           // the war is over
            bool touch = false;
            for (int a = 0; a < sim.Motions.Length; a++)
            {
                for (int b = a + 1; b < sim.Motions.Length; b++) touch |= sim.Tangled(a, b);
                bool robbed = a < sim.Trucks.Length && (sim.Trucks[a].HaltTick > sim.Clock.Ticks || sim.Hauls[a] is not (Haul.ToShop or Haul.ToDepot));
                bool idle = a >= sim.CarVehicle(0) ? sim.Cars[a - sim.CarVehicle(0)].State != CarState.Driving : sim.Motions[a].Parked || robbed;
                still[a] = !idle && Math.Abs(sim.Motions[a].Speed) < .1f ? still[a] + 1 : 0;
                longest = Math.Max(longest, still[a]);
            }
            run = touch ? run + 1 : 0;
            touching = Math.Max(touching, run);
        }
        TestContext.Out.WriteLine($"seed {seed}: longest standstill {longest / Frequency} s, longest overlap {touching / (float)Frequency:0.0} s, squeezes {sim.SqueezeCount}, second {sim.Clock.Ticks / Frequency}");
        Assert.That(longest / Frequency, Is.LessThan(75), "no permanent jam");
        Assert.That(touching, Is.LessThanOrEqualTo(5 * Frequency), "nobody drives inside another vehicle for longer than a moment");
        Assert.That(sim.SqueezeCount, Is.LessThan(3));
    }
}
