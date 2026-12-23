using System;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Witness, patrol, ambulance and compound rules on a small version of Mulberry Street.</summary>
public class EmergencyTests
{
    private const int Frequency = 10;

    private static DistrictSimulation Open(int hush = 25, int bleedSeconds = 60, int clean = 2000, int deadlineSeconds = 900)
    {
        var rules = new Rules
        {
            Frequency = Frequency, Cycle = 80, WashPercent = 80, HeatDecay = 3, RaidHeat = 65, ReportTicks = 60, DispatchTicks = 50, RaidTicks = 100, SentenceTicks = 550,
            BribeCost = 95, BribeReduction = 40, Bail = 120, Goal = 1000000, Deadline = deadlineSeconds * Frequency, TruckCapacity = 4, TruckSpeed = 5
        };
        BuildingArchetypeDef Make(Site kind, float x, float z, Goods input, int sale, int risk = 0, int production = 0) =>
            new(kind, kind.ToString(), new Point(x, z), input, kind == Site.Distillery ? Goods.Liquor : Goods.None, 50, sale, production, risk, 50);
        var sites = new[]
        {
            Make(Site.Compound, -6.5f, -15.6f, Goods.None, 0), Make(Site.Distillery, 6.5f, -15.6f, Goods.Grain, 40, 5, 3), Make(Site.Grocery, -6.5f, 15.6f, Goods.Provisions, 88),
            Make(Site.Speakeasy, 6.5f, 15.6f, Goods.Liquor, 145, 10), Make(Site.Restaurant, -6.5f, -37.6f, Goods.Provisions, 103), Make(Site.Warehouse, 6.5f, -37.6f, Goods.None, 0, 0, 10),
            Make(Site.Precinct, -6.5f, 37.6f, Goods.None, 0), Make(Site.Hospital, 6.5f, 37.6f, Goods.None, 0)
        };
        var crew = new CharacterRecord[15];
        for (int i = 0; i < 15; i++) crew[i] = new CharacterRecord { Name = "Test " + i, Nickname = "T" + i, Health = 95, Pace = 4, Loyalty = 80, Destination = -1 };
        var sim = new DistrictSimulation(rules, sites, crew, clean);
        sim.EnableWar(new WarRules
        {
            Fee = 65, Heat = 12, Duration = 200, Recovery = 100, Required = 3, Names = new[] { "Rossi", "Vitale", "Moretti" }, Aggression = new[] { 0, 0, 0 },
            Tactics = new TacticalRules { Interval = 13, Damage = 17, CoverPercent = 55, PeaceTicks = 900, Gift = 35, Tribute = 60 }
        });
        sim.EnableEmergency(new EmergencyRules
        {
            Phones = new[] { new Point(-5.8f, -22), new Point(5.8f, 22) }, Recruits = new[] { "Sal Greco", "Rita Conti" },
            Tiers = new[] { new CompoundTier(0, 100, 0), new CompoundTier(200, 60, 1), new CompoundTier(500, 30, 2) },
            CallTicks = 30, BleedTicks = bleedSeconds * Frequency, StretcherTicks = 40, ArrestTicks = 30, RecruitTicks = 100, HushMoney = hush, ReportHeat = 10, HushHeat = 4,
            WitnessPace = 3.2f, PatrolSpeed = 10, AmbulanceSpeed = 11, HushReach = 1.5f
        });
        return sim;
    }

    private static bool Until(DistrictSimulation sim, Func<bool> done, int seconds)
    {
        for (int i = 0; i < seconds * sim.Rules.Frequency; i++)
        {
            if (done()) return true;
            sim.Advance(1.0 / sim.Rules.Frequency);
        }
        return done();
    }

    private static int Fight(DistrictSimulation sim, int soldiers = 3)
    {
        int site = sim.Find(Site.Distillery);
        for (int i = 0; i < soldiers; i++) Assert.That(sim.Assign(i, Order.Takeover, site, default));
        Assert.That(Until(sim, () => sim.Witnesses[site].State == WitnessState.Running, 30), "gunfire should raise a witness");
        return site;
    }

    [Test]
    public void UnstoppedWitnessBringsAPatrolThatEndsTheFight()
    {
        var sim = Open();
        foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Health = 100000;        // keep both sides standing until police arrive
        int site = Fight(sim);
        int heat = sim.Families[0].Heat;
        Assert.That(Until(sim, () => sim.Witnesses[site].State == WitnessState.Reported, 30));
        Assert.That(sim.Families[0].Heat, Is.GreaterThan(heat));
        Assert.That(sim.Patrol.State, Is.EqualTo(CallState.Responding));
        Assert.That(Until(sim, () => sim.Challenger[site] < 0, 60), "police should end the contest");
        Assert.That(sim.Crew.Count(c => c.Condition == Condition.Booked), Is.EqualTo(1));
        Assert.That(Until(sim, () => sim.Patrol.State == CallState.Idle, 60), "the patrol should return to its garage");
        Assert.That(sim.Witnesses[site].State, Is.EqualTo(WitnessState.Free));
    }

    [Test]
    public void InterceptedWitnessNeverReports()
    {
        var sim = Open();
        foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Health = 100000;
        int site = sim.Find(Site.Distillery);
        sim.Crew[4].Location = new Point(6.4f, -8);
        sim.Crew[4].Goal = sim.Crew[4].Location;
        Fight(sim);
        int clean = sim.Families[0].Clean;
        Assert.That(sim.Intercept(4, site));
        Assert.That(Until(sim, () => sim.Witnesses[site].State == WitnessState.Silenced, 10));
        Assert.That(sim.Families[0].Clean, Is.EqualTo(clean - 25));
        Assert.That(sim.Chasing(4), Is.EqualTo(-1));
        sim.Advance(10);
        Assert.That(sim.Patrol.State, Is.EqualTo(CallState.Idle));
    }

    [Test]
    public void NewOrderCancelsTheChase()
    {
        var sim = Open();
        int site = Fight(sim);
        Assert.That(sim.Intercept(4, site));
        Assert.That(sim.Assign(4, Order.Move, -1, new Point(0, 0)));
        Assert.That(sim.Chasing(4), Is.EqualTo(-1));
    }

    [Test]
    public void AmbulanceWaitsForCeasefireThenSavesThePatient()
    {
        var sim = Open(bleedSeconds: 300);
        int site = Fight(sim);
        Assert.That(Until(sim, () => sim.Wounds.Any(w => w == Trauma.Bleeding), 60));
        int patient = Array.IndexOf(sim.Wounds, Trauma.Bleeding);
        var fell = sim.Crew[patient].Location;
        Assert.That(Until(sim, () =>
        {
            bool shooting = sim.Challenger[site] >= 0 && sim.Strength(site, true) > 0 && sim.Strength(site, false) > 0;
            if (shooting) Assert.That(sim.Ambulance.State, Is.Not.EqualTo(CallState.Working), "paramedics must not work in a firefight");
            return sim.Wounds[patient] == Trauma.Ward;
        }, 200));
        Assert.That(sim.Crew[patient].Location.Distance(fell), Is.GreaterThan(1));
        Assert.That(Until(sim, () => sim.Crew[patient].Condition == Condition.Active, 30));
        Assert.That(sim.Crew[patient].Health, Is.GreaterThan(0));
        Assert.That(sim.Deaths.Sum(), Is.EqualTo(0));
    }

    [Test]
    public void DeadSoldierLiesInTheStreetUntilCollectedAndIsReplacedOnce()
    {
        var sim = Open(bleedSeconds: 1);
        Fight(sim);
        Assert.That(Until(sim, () => sim.Wounds.Any(w => w == Trauma.Dead), 60));
        int slot = Array.IndexOf(sim.Wounds, Trauma.Dead);
        string name = sim.Crew[slot].Name;
        var fell = sim.Crew[slot].Location;
        Assert.That(name, Does.StartWith("Test"));
        Assert.That(sim.DeadInStreet(slot));
        int body = sim.CasualtyOf(Aim.Person, slot);
        Assert.That(Until(sim, () =>
        {
            if (sim.Casualties[body].Stage == CasualtyStage.Collected) return true;
            Assert.That(sim.Crew[slot].Name, Is.EqualTo(name), "no recruit takes the slot while the body is still there");
            Assert.That(sim.Crew[slot].Location.Distance(fell), Is.LessThan(.01f));
            Assert.That(sim.Crew[slot].Condition, Is.EqualTo(Condition.Recovering));
            return false;
        }, 200));
        Assert.That(sim.Casualties[body].Lifted, Is.Positive, "a dead body leaves an outline");
        Assert.That(sim.DeadInStreet(slot), Is.False);
        Assert.That(sim.Crew[slot].Name, Is.AnyOf("Sal Greco", "Rita Conti"));
        int ready = sim.Crew[slot].ReleaseTick - (int)sim.Clock.Ticks;
        Assert.That(ready, Is.InRange(95, 100), "the recruit timer starts at the pick-up");
        Assert.That(Until(sim, () => sim.Crew[slot].Condition == Condition.Active, 20));
        Assert.That(sim.Crew[slot].Health, Is.EqualTo(95));
        sim.Advance(.2);
        Assert.That(sim.Wounds[slot], Is.EqualTo(Trauma.None));
    }

    // ---------------------------------------------------------------- the ambulance on the real street grid
    private static readonly Point[] Spots =
    {
        new(-1.5f, -20), new(6.2f, -30), new(-6.2f, 5), new(2, 25), new(-6.2f, -45), new(6.2f, 15.65f), new(20, 6.2f), new(-20, -6.2f)
    };

    private static double Seconds(int ticks) => ticks / (double)FreightTests.Frequency;

    [Test]
    public void AmbulanceNeverComesAtOnce()
    {
        for (int i = 0; i < Spots.Length; i++)
        {
            var sim = FreightTests.City();
            var garage = sim.Ambulance.Location;
            sim.Advance(i * 3);
            int start = (int)sim.Clock.Ticks;
            sim.Fall(Aim.Resident, i, Spots[i], true);
            while (sim.Ambulance.State == CallState.Idle && sim.Clock.Ticks < start + 40 * FreightTests.Frequency) sim.Advance(.05);
            Assert.That(Seconds((int)sim.Clock.Ticks - start), Is.InRange(9.9, 18), "a passer-by has to find a telephone first");
            Assert.That(sim.Ambulance.Location.Distance(garage), Is.LessThan(1), "it starts from St. Agnes");
        }
    }

    [Test]
    public void DeadBodyIsLiftedWithinTheTimeWindowAndTheOutlineStays()
    {
        double sum = 0;
        for (int i = 0; i < Spots.Length; i++)
        {
            var sim = FreightTests.City();
            sim.Advance(i * 4);
            sim.Fall(Aim.Resident, i, Spots[i], true);
            int slot = sim.CasualtyOf(Aim.Resident, i);
            float nearest = float.MaxValue;
            for (int t = 0; t < 120 * FreightTests.Frequency && sim.Casualties[slot].Stage != CasualtyStage.Collected; t++)
            {
                sim.Advance(1.0 / FreightTests.Frequency);
                if (sim.Casualties[slot].Stage == CasualtyStage.Loading) nearest = Math.Min(nearest, sim.Ambulance.Location.Distance(Spots[i]));
            }
            var body = sim.Casualties[slot];
            Assert.That(body.Stage, Is.EqualTo(CasualtyStage.Collected));
            double seconds = Seconds(body.Lifted - body.Fell);
            sum += seconds;
            TestContext.Out.WriteLine($"({Spots[i].X:0},{Spots[i].Z:0}) call {Seconds(body.Called - body.Fell):0.0} s, lifted after {seconds:0.0} s, doors {body.Doors.Distance(body.Where):0.0} m, car {nearest:0.0} m");
            Assert.That(seconds, Is.InRange(22, 60));
            Assert.That(nearest, Is.InRange(1.5f, 12));
            sim.Advance(60);
            Assert.That(sim.Casualties[slot].Lifted, Is.EqualTo(body.Lifted), "the outline outlives the pick-up");
            Assert.That(sim.Casualties[slot].Where.Distance(Spots[i]), Is.LessThan(.01f));
            Assert.That(Until(sim, () => sim.Ambulance.State == CallState.Idle, 300), "the ambulance comes home");
        }
        Assert.That(sum / Spots.Length, Is.InRange(25, 45));
    }

    [Test]
    public void HurtCivilianIsCollectedBeforeTheDeadAndLeavesNoOutline()
    {
        var sim = FreightTests.City();
        sim.Fall(Aim.Resident, 1, new Point(2, 0), true);
        sim.Fall(Aim.Resident, 2, new Point(6.2f, -30), false);
        int dead = sim.CasualtyOf(Aim.Resident, 1), hurt = sim.CasualtyOf(Aim.Resident, 2);
        Assert.That(Until(sim, () => sim.Casualties[hurt].Stage == CasualtyStage.Collected && sim.Casualties[dead].Stage == CasualtyStage.Collected, 400));
        Assert.That(sim.Casualties[hurt].Lifted, Is.LessThan(sim.Casualties[dead].Lifted), "the living come first");
        Assert.That(sim.Casualties[hurt].Dead, Is.False);       // the view draws outlines for the dead only
    }

    [Test]
    public void BleedingSoldierIsSavedWhereverHeFalls()
    {
        double longest = 0;
        for (int i = 0; i < Spots.Length; i++)
        {
            var sim = FreightTests.City();
            sim.Advance(i * 5);
            foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Stance = Stance.HoldFire;
            sim.Crew[1].Location = Spots[i];
            sim.Crew[1].Health = 0;
            int start = (int)sim.Clock.Ticks;
            Assert.That(sim.Collapse(1));
            Assert.That(Until(sim, () => sim.Wounds[1] is Trauma.Aboard or Trauma.Dead, 200));
            longest = Math.Max(longest, Seconds((int)sim.Clock.Ticks - start));
            Assert.That(sim.Wounds[1], Is.EqualTo(Trauma.Aboard), $"bled to death at {Spots[i].X}, {Spots[i].Z}");
            Assert.That(Until(sim, () => sim.Wounds[1] == Trauma.Ward, 200));
            Assert.That(sim.Deaths.Sum(), Is.Zero);
        }
        TestContext.Out.WriteLine($"longest rescue {longest:0.0} s");
    }

    [Test]
    public void ManyBodiesNeverBlockTheAmbulance()
    {
        var sim = FreightTests.City();
        for (int i = 0; i < 60; i++) sim.Fall(Aim.Resident, i, Spots[i % Spots.Length], i % 3 > 0);
        Assert.That(Until(sim, () => sim.Casualties.All(c => c.Stage is CasualtyStage.None or CasualtyStage.Collected), 1500), "nobody waits for ever");
        Assert.That(Until(sim, () => sim.Ambulance.State == CallState.Idle, 300));
    }

    [Test]
    public void AmbulanceAndPatrolDriveLikeEverybodyElse()
    {
        var sim = FreightTests.City();
        int first = sim.PatrolCar;
        var heading = new Point[2];
        double sharpest = 0;
        for (int i = 0; i < 900 * FreightTests.Frequency; i++)
        {
            if (i % (100 * FreightTests.Frequency) == 0) sim.Fall(Aim.Resident, i, Spots[i / 2000 % Spots.Length], true);
            sim.Advance(1.0 / FreightTests.Frequency);
            for (int c = 0; c < 2; c++)
            {
                var motion = sim.Motions[first + c];
                if (motion.Location.Distance(motion.LastLocation) < .02f) continue;
                var way = new Point(motion.Location.X - motion.LastLocation.X, motion.Location.Z - motion.LastLocation.Z);
                if (heading[c].X != 0 || heading[c].Z != 0)
                    sharpest = Math.Max(sharpest, Math.Abs(Math.Atan2(way.X * heading[c].Z - way.Z * heading[c].X, way.X * heading[c].X + way.Z * heading[c].Z)) * 180 / Math.PI);
                heading[c] = way;
            }
        }
        TestContext.Out.WriteLine($"sharpest change {sharpest:0.0} degrees, trips {sim.Ambulance.Trips}");
        Assert.That(sharpest, Is.LessThan(25));
        Assert.That(sim.Ambulance.Trips, Is.GreaterThan(5));
    }

    [Test]
    public void CompoundUpgradesCostCleanMoneyAndStopAtTheTopTier()
    {
        var sim = Open(clean: 750);
        Assert.That(sim.UpgradeCompound(0));
        Assert.That(sim.Ledger.Clean, Is.EqualTo(550));
        Assert.That(sim.UpgradeCompound(0));
        Assert.That(sim.Ledger.Clean, Is.EqualTo(50));
        Assert.That(sim.Ledger.CompoundTier, Is.EqualTo(3));
        sim.Ledger.Clean = 9999;
        Assert.That(sim.UpgradeCompound(0), Is.False);
        Assert.That(sim.Ledger.Clean, Is.EqualTo(9999));
    }

    /// <summary>Hours of constant fighting must never strand a soldier, a car or a witness.</summary>
    [TestCase(80, 25), TestCase(100, 100), TestCase(10, 95)]
    public void LongWarNeverStallsAService(int first, int second)
    {
        var sim = Open(deadlineSeconds: 14400);
        sim.War.Aggression[1] = first;
        sim.War.Aggression[2] = second;
        var away = new int[15];
        int patrolBusy = 0, ambulanceBusy = 0;
        for (int second10 = 0; second10 < 14000 && sim.Result == Outcome.Playing; second10++)
        {
            sim.Advance(1);
            // A player who keeps the peace with the captain and stays in the fight.
            if (sim.Ledger.Heat > 60) { sim.Ledger.Clean += 95; sim.Bribe(); }
            for (int i = 0; i < 15; i++)
            {
                away[i] = sim.Crew[i].Condition == Condition.Active ? 0 : away[i] + 1;
                Assert.That(away[i], Is.LessThan(400), $"soldier {i} was never released");
                Assert.That(sim.Crew[i].Health, Is.InRange(0, 95));
            }
            patrolBusy = sim.Patrol.State == CallState.Idle ? 0 : patrolBusy + 1;
            ambulanceBusy = sim.Ambulance.State == CallState.Idle ? 0 : ambulanceBusy + 1;
            Assert.That(patrolBusy, Is.LessThan(300), "the patrol car never came home");
            Assert.That(ambulanceBusy, Is.LessThan(600), "the ambulance never came home");
            foreach (var family in sim.Families)
            {
                Assert.That(family.Clean, Is.GreaterThanOrEqualTo(0));
                Assert.That(family.Dirty, Is.GreaterThanOrEqualTo(0));
                Assert.That(family.Heat, Is.InRange(0, 100));
            }
        }
        Assert.That(sim.Ambulance.Trips, Is.GreaterThan(0), "a long war should need the ambulance");
    }

    [Test]
    public void ServicesDoNotAllocatePerTick()
    {
        var sim = Open(deadlineSeconds: 14400);
        Fight(sim);
        sim.Advance(60);
        long before = GC.GetAllocatedBytesForCurrentThread();
        sim.Advance(20);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(2048));
    }
}
