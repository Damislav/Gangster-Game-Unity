using System;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;
using static JobTests;

/// <summary>Movement in firefights, fists, and jobs aimed at people and trucks.</summary>
public class StreetFightTests
{
    private const int Vitale = 8;               // a rival without a gun and without a post

    // Puts one rival alone on an empty part of the street.
    private static DistrictSimulation Alone(int person = Vitale, int moves = 20, int chance = 100, int guns = 1)
    {
        var sim = Open(moves: moves, chance: chance, guns: guns);
        foreach (ref var soldier in sim.Crew.AsSpan(5, 10))
        {
            soldier.Location = soldier.Goal = new Point(6, 48);
            soldier.Stance = Stance.HoldFire;
        }
        sim.Crew[person].Location = sim.Crew[person].Goal = new Point(0, 2);
        sim.Crew[person].Order = Order.Move;
        sim.Crew[person].Destination = -1;
        for (int i = 0; i < 5; i++) sim.Crew[i].Location = sim.Crew[i].Goal = new Point(-3 + i, -8);
        return sim;
    }

    [Test]
    public void FightersChangeTheirPositionDuringAFirefight()
    {
        var sim = Open(moves: 20, guns: 5);
        int still = sim.Find(Site.Distillery);
        foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Health = 100000;      // nobody falls, so the fight goes on
        for (int i = 0; i < 4; i++)
        {
            sim.Crew[i].Stance = i % 2 == 0 ? Stance.Aggressive : Stance.Defensive;
            sim.Assign(i, Order.Takeover, still, default);
        }
        Assert.That(Until(sim, () => sim.Strength(still, true) > 0, 30));
        bool dashed = false, walked = false, ducked = false;
        float most = 0;
        var start = sim.Crew[0].Location;
        for (int t = 0; t < 40 * Frequency; t++)
        {
            sim.Advance(1.0 / Frequency);
            for (int i = 0; i < 15; i++)
            {
                dashed |= sim.Fighters[i].Feet == Footwork.Dash;
                walked |= sim.Fighters[i].Feet == Footwork.Advance;
                ducked |= sim.Ducked(i);
            }
            most = Math.Max(most, start.Distance(sim.Crew[0].Location));
            foreach (var barrier in sim.Obstacles[still])
                for (int i = 0; i < 4; i++) Assert.That(barrier.Contains(sim.Crew[i].Location, -.05f), Is.False, "nobody stands inside a car or a crate");
        }
        Assert.That(dashed, "somebody runs to other cover");
        Assert.That(walked, "somebody steps out and shoots");
        Assert.That(ducked, "somebody hides between two bursts");
        Assert.That(most, Is.GreaterThan(2));
    }

    [Test]
    public void BurstsKeepTheAverageRateOfFire()
    {
        int Shots(int moves)
        {
            var sim = Open(moves: moves, guns: 5);
            int still = sim.Find(Site.Distillery);
            foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Health = 100000;
            sim.Assign(0, Order.Takeover, still, default);
            Until(sim, () => sim.Strength(still, true) > 0, 30);
            sim.Advance(60);
            return sim.Fighters[0].Shots;
        }
        Assert.That(Shots(20), Is.InRange(Shots(0) * 65 / 100, Shots(0) * 120 / 100));
    }

    [Test]
    public void NobodyWalksThroughParkedCars()
    {
        var random = new Random(7);
        var sim = Open(moves: 20);
        for (int trip = 0; trip < 400; trip++)
        {
            Point Free()
            {
                while (true)
                {
                    var p = new Point((float)random.NextDouble() * 14 - 7, (float)random.NextDouble() * 80 - 40);
                    if (!sim.Obstacles.Any(site => site != null && site.Any(b => b.Contains(p, .45f)))) return p;
                }
            }
            sim = trip % 20 == 0 ? Open(moves: 20) : sim;        // the night would end before the last trip
            var goal = Free();
            sim.Crew[2].Location = Free();
            sim.Assign(2, Order.Move, -1, goal);
            int ticks = 0;
            while (sim.Crew[2].Travelling && ticks++ < 900)
            {
                sim.Advance(1.0 / Frequency);
                foreach (var site in sim.Obstacles)
                    if (site != null) foreach (var b in site) Assert.That(b.Contains(sim.Crew[2].Location, .1f), Is.False, "trip " + trip);
            }
            Assert.That(sim.Crew[2].Travelling, Is.False, "trip " + trip + " never arrived");
        }
    }

    [Test]
    public void BeatingAManIsAFistFightHeCanWin()
    {
        var sim = Alone();
        Assert.That(sim.StartJobOn(1, JobKind.BeatUp, Vitale), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.Foe(1) == Vitale, 20));
        Assert.That(Until(sim, () => sim.Foe(Vitale) == 1, 5), "he fights back");
        Assert.That(Until(sim, () => !sim.Tasks[1].Active, 60));
        Assert.That(sim.Fighters[1].Punches, Is.Positive);
        Assert.That(sim.Fighters[Vitale].Punches, Is.Positive);
        Assert.That(sim.Fighters[1].Shots + sim.Fighters[Vitale].Shots, Is.Zero);
        Assert.That(sim.Crew[Vitale].Health, Is.LessThan(95));
        Assert.That(sim.Reports.Count(r => r.Aim == Aim.Person), Is.EqualTo(1));
    }

    [Test]
    public void ArmedHunterKillsFromADistance()
    {
        var sim = Alone();
        sim.Crew[0].Health = 1000;
        Assert.That(sim.StartJobOn(1, JobKind.Kill, Vitale), Is.EqualTo(Obstacle.NeedsGun));
        Assert.That(sim.StartJobOn(0, JobKind.Kill, Vitale), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.Fighters[0].Shots > 0, 20));
        Assert.That(sim.Crew[0].Location.Distance(sim.Crew[Vitale].Location), Is.GreaterThan(3));
        Assert.That(Until(sim, () => sim.Deaths[1] == 1, 90));
        Assert.That(sim.Grudge[1], Is.EqualTo(0), "the family knows who did it");
        Assert.That(sim.Marked(0));
    }

    [Test]
    public void HunterFollowsAMovingTargetAndHeCanRunAway()
    {
        var sim = Alone();
        sim.Crew[Vitale].Pace = 6;
        sim.Assign(Vitale, Order.Move, -1, new Point(0, 40));
        sim.StartJobOn(1, JobKind.BeatUp, Vitale);
        sim.Advance(5);
        Assert.That(sim.Foe(1), Is.EqualTo(-1), "he is faster");
        Assert.That(sim.Crew[1].Location.Z, Is.GreaterThan(5), "but the hunter keeps following");
        Assert.That(Until(sim, () => sim.Foe(1) == Vitale, 30), "and catches him once he stops");
    }

    [Test]
    public void FriendsComeToHelp()
    {
        var sim = Alone();
        sim.Crew[9].Location = sim.Crew[9].Goal = new Point(3, 5);
        sim.Crew[9].Order = Order.Move;
        sim.Crew[9].Destination = -1;
        sim.Crew[9].Stance = Stance.Defensive;
        int alone = Alone().ChancePerson(1, JobKind.BeatUp, Vitale, 0);
        Assert.That(sim.ChancePerson(1, JobKind.BeatUp, Vitale, 0), Is.LessThan(alone));
        sim.StartJobOn(1, JobKind.BeatUp, Vitale);
        Assert.That(Until(sim, () => sim.Foe(9) == 1, 20));
    }

    [Test]
    public void BodyguardDefendsHisMan()
    {
        var sim = Alone();
        Assert.That(sim.StartJobOn(0, JobKind.Protect, 1), Is.EqualTo(Obstacle.None));
        Assert.That(sim.StartJobOn(0, JobKind.Protect, Vitale), Is.EqualTo(Obstacle.WrongPlace));
        sim.Assign(1, Order.Move, -1, new Point(-2, 0));
        sim.Advance(6);
        Assert.That(sim.Crew[0].Location.Distance(sim.Crew[1].Location), Is.LessThan(3), "he stays close");
        Assert.That(sim.StartJobOn(Vitale, JobKind.BeatUp, 1), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.Foe(0) == Vitale, 20));
    }

    [Test]
    public void PrisonerIsLedHomeAndFreedByHisFriends()
    {
        var sim = Alone(person: 5);
        Assert.That(sim.Armed(5));
        sim.Crew[5].Health = 45;
        sim.Crew[1].Location = sim.Crew[1].Goal = new Point(1, 30);
        // Vitale takes one of ours first, then we come for him.
        sim.StartJobOn(5, JobKind.Kidnap, 1);
        sim.Crew[1].Health = 10;
        Assert.That(Until(sim, () => sim.Crew[1].Condition != Condition.Active, 40));
        if (sim.Crew[1].Condition != Condition.Held) Assert.Inconclusive("he fell before he could be taken");
        Assert.That(sim.Armed(1), Is.False);
        int still = sim.Find(Site.Distillery);
        Assert.That(sim.Check(0, JobKind.Rescue, still), Is.EqualTo(Obstacle.WrongPlace), "he is still on the way");
        Assert.That(Until(sim, () => sim.Cellar[1] == still, 60));
        Assert.That(sim.Check(0, JobKind.Rescue, still), Is.EqualTo(Obstacle.None));
        int before = sim.Families[0].Clean + sim.Families[0].Dirty;
        Assert.That(Until(sim, () => sim.Crew[1].Condition == Condition.Active, 80), "or the ransom sets him free");
        Assert.That(sim.Families[0].Clean + sim.Families[0].Dirty, Is.LessThan(before));
    }

    [Test]
    public void RescueOpensTheCells()
    {
        var sim = Alone();
        int jail = sim.Find(Site.Precinct);
        Assert.That(sim.Check(0, JobKind.Rescue, jail), Is.EqualTo(Obstacle.WrongPlace));
        sim.Crew[2].Condition = Condition.Booked;
        sim.Crew[2].ReleaseTick = int.MaxValue;
        Do(sim, 0, JobKind.Rescue, jail);
        Assert.That(sim.Crew[2].Condition, Is.EqualTo(Condition.Active));
    }

    [Test]
    public void AmbushStopsTheTruckAndTakesTheLoad()
    {
        var sim = Open(moves: 20);
        sim.GiveGun(0, true);
        int truck = Array.FindIndex(sim.Trucks, t => sim.Buildings[t.Destination].Owner > 0);
        Assert.That(truck, Is.GreaterThanOrEqualTo(0));
        Assert.That(sim.StartAmbush(1, truck), Is.EqualTo(Obstacle.NeedsGun));
        Assert.That(sim.StartAmbush(0, truck), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.Trucks[truck].HaltTick > 0, 200), "a loaded truck passes sooner or later");
        Assert.That(Until(sim, () => !sim.Tasks[0].Active, 30));
        Assert.That(sim.Trucks[truck].Load, Is.Zero);
        Assert.That(sim.Families[0].Dirty, Is.Positive);
        Assert.That(sim.Grudge[sim.Buildings[sim.Trucks[truck].Destination].Owner], Is.EqualTo(0));
    }

    [Test]
    public void RivalsComeForTheirOwnPrisoner()
    {
        var sim = Alone();
        sim.Crew[Vitale].Health = 45;
        sim.StartJobOn(0, JobKind.Kidnap, Vitale);
        Assert.That(Until(sim, () => sim.Cellar[Vitale] >= 0, 60), "he ends in our cellar");
        sim.Crew[Vitale].ReleaseTick = int.MaxValue;                // nobody pays a ransom this time
        bool came = Until(sim, () => sim.Tasks.Skip(5).Any(t => t.Active && t.Kind == JobKind.Rescue), 120);
        Assert.That(came, "his family sends somebody with a gun");
        Assert.That(Until(sim, () => sim.Crew[Vitale].Condition != Condition.Held, 120));
    }

    [Test]
    public void ViolentRivalsRobDeliveriesOfTheirEnemies()
    {
        bool robbed = false;
        for (uint seed = 1; seed <= 6 && !robbed; seed++)
        {
            var sim = Open(moves: 20, aggression: 80, seed: seed);
            int grocery = sim.Find(Site.Grocery);
            sim.Negotiate(0, 1, Accord.War);
            sim.Assign(1, Order.Operate, grocery, default);
            robbed = Until(sim, () => sim.Reports.Any(r => r.Kind == JobKind.Ambush && r.Member >= 5), 400);
        }
        Assert.That(robbed, "a truck is worth a gun and an hour");
    }

    [Test]
    public void TruceProtectsPeopleToo()
    {
        var sim = Alone();
        Assert.That(sim.Negotiate(0, 1, Accord.Truce));
        Assert.That(sim.StartJobOn(0, JobKind.Kill, Vitale), Is.EqualTo(Obstacle.Truce));
        Assert.That(sim.StartJobOn(0, JobKind.BeatUp, 2), Is.EqualTo(Obstacle.OwnPeople));
    }

    [Test]
    public void WholeNightsStayConsistentAndFightsEnd()
    {
        int revenge = 0, punches = 0, held = 0, ambushes = 0, rescues = 0, longest = 0;
        for (uint seed = 1; seed <= 12; seed++)
        {
            var sim = Open(chance: 70, witness: 40, aggression: 80, seconds: 600, seed: seed, moves: 30);
            var busy = new int[sim.Catalog.Length];
            var brawl = new int[15];
            int guns = 0;
            for (int t = 0; t < 600 * Frequency && sim.Result == Outcome.Playing; t++)
            {
                // The player's side only hunts, so every kind of street fight happens.
                if (t % 300 == 0) sim.StartJobOn(1 + t / 300 % 4, t % 600 == 0 ? JobKind.BeatUp : JobKind.BreakKnees, 5 + t / 300 % 10);
                sim.Advance(1.0 / Frequency);
                for (int s = 0; s < busy.Length; s++)
                {
                    busy[s] = sim.Challenger[s] >= 0 && sim.Strength(s, true) > 0 ? busy[s] + 1 : 0;
                    longest = Math.Max(longest, busy[s]);
                }
                for (int i = 0; i < 15; i++)
                {
                    ref var a = ref sim.Crew[i];
                    Assert.That(a.Health, Is.InRange(0, 95));
                    Assert.That(Math.Abs(a.Location.X) < 7.9f || Math.Abs(a.Location.Z) < 7.9f, "nobody fights inside a house: " + a.Location.X + ", " + a.Location.Z);
                    brawl[i] = sim.Foe(i) >= 0 ? brawl[i] + 1 : 0;
                    Assert.That(brawl[i], Is.LessThan(120 * Frequency), "a street fight must end");
                    if (a.Condition == Condition.Held) held++;
                    if (i >= 5 && sim.Tasks[i].Active && sim.Tasks[i].Aim == Aim.Person && sim.Crew[sim.Tasks[i].Who].Family == 0) revenge++;
                    if (sim.Tasks[i].Active && sim.Tasks[i].Kind == JobKind.Ambush) ambushes++;
                    if (sim.Tasks[i].Active && sim.Tasks[i].Kind == JobKind.Rescue) rescues++;
                }
            }
            guns += sim.Fighters.Sum(f => f.Shots);
            punches += sim.Fighters.Sum(f => f.Punches);
        }
        TestContext.Out.WriteLine($"revenge {revenge} held {held} ambush {ambushes} rescue {rescues} punches {punches} longest {longest / Frequency}s");
        Assert.That(revenge, Is.Positive, "rivals take revenge");
        Assert.That(punches, Is.Positive);
        Assert.That(longest, Is.LessThan(150 * Frequency), "a firefight must end");
    }

    [Test]
    public void OddsMatchWhatHappensOnTheStreet()
    {
        // The estimate on the job board must be honest, so compare it with many real fights.
        int worst = 0;
        foreach (var (kind, member, helpers) in new[] { (JobKind.BeatUp, 1, 0), (JobKind.BeatUp, 0, 0), (JobKind.BeatUp, 1, 1), (JobKind.Kill, 0, 0), (JobKind.BreakKnees, 1, 0), (JobKind.Kidnap, 0, 0) })
        {
            int won = 0, promised = 0;
            const int Nights = 60;
            for (int n = 0; n < Nights; n++)
            {
                var sim = Alone();
                sim.Crew[Vitale].Stance = Stance.Defensive;
                sim.Advance(n * .13);
                promised = sim.ChancePerson(member, kind, Vitale, helpers);
                sim.StartJobOn(member, kind, Vitale);
                if (helpers > 0) sim.StartJobOn(2, kind, Vitale);
                Until(sim, () => sim.Reports.Any(r => r.Aim == Aim.Person) || sim.Crew[member].Condition != Condition.Active, 90);
                if (sim.Reports.Any(r => r.Aim == Aim.Person && r.Success)) won++;
            }
            TestContext.Out.WriteLine($"{kind} by {member} with {helpers}: promised {promised}%, won {won * 100 / Nights}%");
            worst = Math.Max(worst, Math.Abs(won * 100 / Nights - promised));
        }
        Assert.That(worst, Is.LessThanOrEqualTo(20), "the odds are honest");
    }

    [Test]
    public void StreetFightsDoNotAllocate()
    {
        var sim = Alone();
        foreach (ref var soldier in sim.Crew.AsSpan()) soldier.Health = 100000;
        sim.StartJobOn(1, JobKind.BeatUp, Vitale);
        sim.StartJobOn(0, JobKind.Kill, Vitale);
        sim.Advance(8);
        Assert.That(sim.Foe(Vitale), Is.GreaterThanOrEqualTo(0));
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 40; i++) sim.Advance(1.0 / Frequency);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(512));
    }
}
