using System;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Jobs, equipment, protection money and their consequences.</summary>
public class JobTests
{
    internal const int Frequency = 10, Tailor = 8, Baker = 9, Smuggler = 10;

    // Chances and witnesses default to certain outcomes, so each test controls its own risk.
    internal static DistrictSimulation Open(int chance = 100, int witness = 0, int guns = 1, int cash = 2000, bool services = true, int aggression = 0, int seconds = 900, uint seed = 1931, int moves = 0, ShopDef[] extra = null)
    {
        var rules = new Rules
        {
            Frequency = Frequency, Cycle = 80, WashPercent = 80, HeatDecay = 3, RaidHeat = 65, ReportTicks = 60, DispatchTicks = 50, RaidTicks = 100, SentenceTicks = 550,
            BribeCost = 95, BribeReduction = 40, Bail = 120, Goal = 1000000, Deadline = seconds * Frequency, TruckCapacity = 4, TruckSpeed = 5
        };
        BuildingArchetypeDef Make(Site kind, float x, float z, Goods input, int sale, int risk = 0, int production = 0) =>
            new(kind, kind.ToString(), new Point(x, z), input, kind == Site.Distillery ? Goods.Liquor : Goods.None, 50, sale, production, risk, risk > 0 ? 0 : 50);
        var sites = new[]
        {
            Make(Site.Compound, -6.5f, -15.6f, Goods.None, 0), Make(Site.Distillery, 6.5f, -15.6f, Goods.Grain, 40, 5, 3), Make(Site.Grocery, -6.5f, 15.6f, Goods.Provisions, 88),
            Make(Site.Speakeasy, 6.5f, 15.6f, Goods.Liquor, 145, 10), Make(Site.Restaurant, -6.5f, -37.6f, Goods.Provisions, 103), Make(Site.Warehouse, 6.5f, -37.6f, Goods.None, 0, 0, 10),
            Make(Site.Precinct, -6.5f, 37.6f, Goods.None, 0), Make(Site.Hospital, 6.5f, 37.6f, Goods.None, 0)
        };
        var crew = new CharacterRecord[15];
        for (int i = 0; i < 15; i++)
            crew[i] = new CharacterRecord { Name = "Test " + i, Nickname = "T" + i, Health = 95, Pace = 4, Loyalty = 80, Destination = -1, Home = 0, Muscle = i % 5 == 0 ? 9 : 5, Charm = 5, Nerve = 5 };
        var sim = new DistrictSimulation(rules, sites, crew, cash);
        sim.EnableWar(new WarRules
        {
            Fee = 65, Heat = 12, Duration = 200, Recovery = 100, Required = 3, Names = new[] { "Rossi", "Vitale", "Moretti" }, Aggression = new[] { 0, aggression, aggression / 3 },
            Tactics = new TacticalRules { MoveTicks = moves, PunchTicks = 8, Interval = 13, Damage = 17, CoverPercent = 55, PeaceTicks = 900, Gift = 35, Tribute = 60 }
        });
        if (services)
            sim.EnableEmergency(new EmergencyRules
            {
                Phones = new[] { new Point(-5.8f, -22), new Point(5.8f, 22) }, Recruits = new[] { "Sal Greco", "Rita Conti" },
                Tiers = new[] { new CompoundTier(0, 100, 0), new CompoundTier(200, 60, 1) },
                CallTicks = 30, BleedTicks = 600, StretcherTicks = 40, ArrestTicks = 30, RecruitTicks = 100, HushMoney = 25, ReportHeat = 10, HushHeat = 4,
                WitnessPace = 3.2f, PatrolSpeed = 10, AmbulanceSpeed = 11, HushReach = 1.5f, PhoneSafety = 10
            });
        JobDef Job(JobTier tier, int heat, int fear, int price = 0, int payout = 0, int close = 0, bool gun = false, bool bomb = false, bool petrol = false) =>
            new(tier, Skill.Muscle, 20, tier == JobTier.Supply ? 100 : chance, heat, witness, fear, price, payout, close, 1, 10, gun, bomb, petrol);
        sim.EnableJobs(new JobRules
        {
            Jobs = new[]
            {
                Job(JobTier.Basic, 2, 25), Job(JobTier.Basic, 5, 35), Job(JobTier.Basic, 6, 30, close: 200), Job(JobTier.Basic, 3, 0), Job(JobTier.Basic, 0, 0, 40),
                Job(JobTier.Serious, 14, 25, payout: 80, close: 200, gun: true), Job(JobTier.Serious, 12, 50), Job(JobTier.Serious, 16, 45, payout: 120, gun: true),
                Job(JobTier.Extreme, 24, 70, gun: true), Job(JobTier.Extreme, 30, 60, close: 600, bomb: true), Job(JobTier.Extreme, 26, 55, close: 400, petrol: true), Job(JobTier.Extreme, 28, 60, payout: 150),
                Job(JobTier.Supply, 1, 0, 150), Job(JobTier.Supply, 2, 0, 90), Job(JobTier.Supply, 0, 0, 15), new(JobTier.Supply, Skill.Nerve, 40, chance, 30, 0, 0, payout: 2),
                Job(JobTier.Serious, 18, 0, gun: true), Job(JobTier.Basic, 0, 0), Job(JobTier.Serious, 12, 0, gun: true), Job(JobTier.Basic, 0, 0)
            },
            Shops = new[]
            {
                new ShopDef(MarkKind.Shop, "Tailor", "Mr. Conti", new Point(-6.5f, 26.6f), 45, 20), new ShopDef(MarkKind.Shop, "Bakery", "Mrs. Gallo", new Point(22, 6.5f), 30, 15),
                new ShopDef(MarkKind.Smuggler, "Cigar store", "Lefty", new Point(6.5f, 26.6f), 60, 0)
            }.Concat(extra ?? Array.Empty<ShopDef>()).ToArray(),
            StartingGuns = new[] { guns, 2, 2 }, SmugglerGuns = 2
        });
        return sim;
    }

    internal static bool Until(DistrictSimulation sim, Func<bool> done, int seconds)
    {
        for (int i = 0; i < seconds * Frequency; i++)
        {
            if (done()) return true;
            sim.Advance(1.0 / Frequency);
        }
        return done();
    }

    internal static void Do(DistrictSimulation sim, int member, JobKind kind, int mark)
    {
        Assert.That(sim.StartJob(member, kind, mark), Is.EqualTo(Obstacle.None), kind + " should start");
        Assert.That(Until(sim, () => !sim.Tasks[member].Active, 60), kind + " should finish");
    }

    [Test]
    public void FrightenedShopPaysProtectionOnCollectionDay()
    {
        var sim = Open();
        Assert.That(sim.StartJob(1, JobKind.Extort, Tailor), Is.EqualTo(Obstacle.NotAfraid));
        Do(sim, 1, JobKind.Threaten, Tailor);
        Do(sim, 1, JobKind.BeatUp, Tailor);
        Do(sim, 1, JobKind.Extort, Tailor);
        Assert.That(sim.Marks[Tailor].Protector, Is.EqualTo(0));
        Assert.That(sim.StartJob(1, JobKind.Extort, Tailor), Is.EqualTo(Obstacle.AlreadyPays));
        Assert.That(Until(sim, () => sim.Families[0].Dirty == 20, 60), "the fee should arrive as dirty money");
    }

    [Test]
    public void TenementsCanPayFromTheStartAndFollowTheShopRules()
    {
        const int Ours = 11, Theirs = 12;          // after the three shops
        var sim = Open(extra: new[]
        {
            new ShopDef(MarkKind.Tenement, "Corner House", "Filomena Longo", new Point(-30.4f, 20), 52, 7, protector: 0),
            new ShopDef(MarkKind.Tenement, "Hester Flats", "Mr. Russo", new Point(30.4f, -20), 40, 6, protector: 1)
        });
        Assert.That(sim.Marks[Ours].Kind, Is.EqualTo(MarkKind.Tenement));
        Assert.That(sim.Marks[Ours].Protector, Is.EqualTo(0));
        Assert.That(sim.Fear(Ours, 0), Is.GreaterThan(sim.Marks[Ours].Nerve), "a house that already pays starts afraid of its family");
        Assert.That(sim.StartJob(1, JobKind.Extort, Ours), Is.EqualTo(Obstacle.AlreadyPays));
        Assert.That(sim.Marks[Theirs].Protector, Is.EqualTo(1));
        Assert.That(sim.StartJob(1, JobKind.Extort, Theirs), Is.EqualTo(Obstacle.NotAfraid), "a house that pays Vitale is not taken with a word");
        Assert.That(Until(sim, () => sim.Families[0].Dirty >= 7, 60), "the protection money of the house arrives on collection day");
    }

    [Test]
    public void ForgottenShopStopsPaying()
    {
        var sim = Open();
        Do(sim, 1, JobKind.Threaten, Tailor);
        Do(sim, 1, JobKind.BeatUp, Tailor);
        Do(sim, 1, JobKind.Extort, Tailor);
        Assert.That(Until(sim, () => sim.Marks[Tailor].Protector != 0, 600), "fear fades when nobody visits");
    }

    [Test]
    public void ViolentJobsNeedTheirEquipment()
    {
        var sim = Open(guns: 1);
        Assert.That(sim.Armed(0), "the strongest soldier takes the only gun");
        Assert.That(sim.StartJob(1, JobKind.Kill, Tailor), Is.EqualTo(Obstacle.NeedsGun));
        Assert.That(sim.StartJob(1, JobKind.Bomb, Tailor), Is.EqualTo(Obstacle.NeedsBomb));
        Assert.That(sim.StartJob(1, JobKind.Torch, Tailor), Is.EqualTo(Obstacle.NeedsPetrol));
        Assert.That(sim.StartJob(0, JobKind.Kill, Tailor), Is.EqualTo(Obstacle.None));
        Assert.That(sim.StartJob(1, JobKind.Kill, Tailor), Is.EqualTo(Obstacle.None), "a helper does not need his own gun");
    }

    [Test]
    public void UnarmedSoldiersFightForABusinessWithTheirFists()
    {
        var sim = Open(moves: 20);
        int still = sim.Find(Site.Distillery);
        foreach (ref var soldier in sim.Crew.AsSpan(5, 5)) soldier.Health = 20;
        sim.GiveGun(0, false);
        for (int i = 0; i < 5; i++)
        {
            Assert.That(sim.Armed(i), Is.False);
            Assert.That(sim.Assign(i, Order.Takeover, still, default));
        }
        Assert.That(Until(sim, () => sim.Challenger[still] < 0, 90), "the fight must end");
        Assert.That(sim.Fighters.Take(5).Sum(f => f.Punches), Is.Positive);
        Assert.That(sim.Fighters.Take(5).Sum(f => f.Shots), Is.Zero, "nobody shoots without a gun");
    }

    [Test]
    public void GunsComeFromTheSmugglerAndRunOut()
    {
        var sim = Open();
        Assert.That(sim.StartJob(1, JobKind.BuyGun, Tailor), Is.EqualTo(Obstacle.WrongPlace));
        sim.Families[0].Dirty = 100;
        int clean = sim.Families[0].Clean;
        Do(sim, 1, JobKind.BuyGun, Smuggler);
        Assert.That(sim.Families[0].Dirty, Is.EqualTo(0), "dirty money is spent first");
        Assert.That(sim.Families[0].Clean, Is.EqualTo(clean - 50));
        Assert.That(sim.Stores[0].Guns, Is.EqualTo(1));
        Assert.That(sim.GiveGun(1, true) && sim.Armed(1));
        Do(sim, 2, JobKind.BuyGun, Smuggler);
        Assert.That(sim.StartJob(2, JobKind.BuyGun, Smuggler), Is.EqualTo(Obstacle.SoldOut));
    }

    [Test]
    public void BrokeFamilyBuysNothing()
    {
        var sim = Open(cash: 100);
        Assert.That(sim.StartJob(1, JobKind.BuyGun, Smuggler), Is.EqualTo(Obstacle.NeedsMoney));
        Assert.That(sim.StartJob(1, JobKind.BuyPetrol, Smuggler), Is.EqualTo(Obstacle.None));
    }

    [Test]
    public void BombDestroysStockAndHurtsWhoeverStaysBehind()
    {
        var sim = Open();
        int still = sim.Find(Site.Distillery);
        Do(sim, 1, JobKind.BuyBomb, Smuggler);
        Do(sim, 1, JobKind.Bomb, still);
        Assert.That(sim.Marks[still].Bomber, Is.EqualTo(0));
        int victim = Array.FindIndex(sim.Crew, c => c.Family == 1 && c.Destination == still);
        int health = sim.Crew[victim].Health;
        Assert.That(Until(sim, () => sim.Marks[still].Bomber < 0, 20));
        Assert.That(sim.Shut(still) && sim.Buildings[still].OutputStock == 0);
        Assert.That(sim.Crew[victim].Health, Is.LessThan(health));
        Assert.That(sim.Crew[1].Health, Is.EqualTo(95), "the bomber walked clear");
        Assert.That(sim.Witnesses[still].State, Is.Not.EqualTo(WitnessState.Free), "nobody misses an explosion");
        Assert.That(sim.Stores[0].Bombs, Is.Zero);
    }

    [Test]
    public void CaptiveBringsRansomOrTalksUnderTorture()
    {
        var sim = Open();
        Assert.That(sim.StartJob(0, JobKind.Torture, Tailor), Is.EqualTo(Obstacle.NeedsCaptive));
        Do(sim, 0, JobKind.Kidnap, Tailor);
        Assert.That(sim.Marks[Tailor].Holder, Is.EqualTo(0));
        Assert.That(sim.StartJob(1, JobKind.Threaten, Tailor), Is.EqualTo(Obstacle.NobodyThere));
        Do(sim, 0, JobKind.Torture, Tailor);
        Assert.That(sim.Families[0].Dirty, Is.GreaterThanOrEqualTo(150));
        Assert.That(sim.Marks[Tailor].Protector, Is.EqualTo(0));
        Do(sim, 0, JobKind.Kidnap, Baker);
        int dirty = sim.Families[0].Dirty;
        Assert.That(Until(sim, () => sim.Marks[Baker].Holder < 0, 60));
        Assert.That(sim.Families[0].Dirty, Is.GreaterThanOrEqualTo(dirty + 120));
    }

    [Test]
    public void KillingAGuardRemovesHimAndHisGun()
    {
        var sim = Open();
        int still = sim.Find(Site.Distillery);
        foreach (ref var soldier in sim.Crew.AsSpan(5, 5)) if (soldier.Destination != still) soldier.Stance = Stance.HoldFire;
        int deaths = sim.Deaths[1];
        Do(sim, 0, JobKind.Kill, still);
        Assert.That(Until(sim, () => sim.Deaths[1] == deaths + 1, 15));
        Assert.That(sim.Buildings[still].Owner, Is.EqualTo(1), "a killing is not a takeover");
    }

    [Test]
    public void MurderScaresTheWholeStreet()
    {
        var sim = Open();
        Do(sim, 0, JobKind.Kill, Tailor);
        Assert.That(sim.Marks[Tailor].State, Is.EqualTo(KeeperState.Dead));
        Assert.That(sim.Fear(Baker, 0), Is.GreaterThan(0));
        Assert.That(Until(sim, () => sim.Marks[Tailor].State == KeeperState.Fine, 200), "somebody takes over the shop");
    }

    [Test]
    public void RaidTakesMoneyAndAGunButNotTheBusiness()
    {
        var sim = Open();
        int cafe = sim.Find(Site.Restaurant);
        sim.Stores[2].Guns = 1;
        foreach (ref var soldier in sim.Crew.AsSpan(10, 5)) soldier.Health = 1;
        sim.Crew[0].Health = 100000;
        Assert.That(sim.StartJob(1, JobKind.Raid, cafe), Is.EqualTo(Obstacle.NeedsGun), "a raid needs one gunman");
        Assert.That(sim.StartJob(0, JobKind.Raid, cafe), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Raiding[cafe]);
        Assert.That(sim.Check(1, JobKind.Raid, cafe), Is.EqualTo(Obstacle.None), "helpers may come with their fists");
        Assert.That(Until(sim, () => sim.Challenger[cafe] < 0, 120));
        Assert.That(sim.Buildings[cafe].Owner, Is.EqualTo(2));
        Assert.That(sim.Families[0].Dirty, Is.GreaterThanOrEqualTo(80));
        Assert.That(sim.Stores[0].Guns, Is.EqualTo(1));
        Assert.That(sim.Shut(cafe) && !sim.Raiding[cafe]);
    }

    [Test]
    public void WitnessedJobBringsPolicePatrolForWhoeverLingers()
    {
        var sim = Open(witness: 100);
        Do(sim, 0, JobKind.BreakKnees, Tailor);
        Assert.That(sim.Witnesses[Tailor].State, Is.EqualTo(WitnessState.Running));
        Assert.That(sim.Witnesses[Tailor].Suspect, Is.EqualTo(0));
        Assert.That(Until(sim, () => sim.Crew[0].Condition == Condition.Booked, 90));
        Assert.That(sim.Armed(0), Is.False, "police keep the gun");
        sim = Open(witness: 100);
        Do(sim, 0, JobKind.BreakKnees, Tailor);
        sim.Assign(0, Order.Move, -1, new Point(-6, -15));
        Assert.That(Until(sim, () => sim.Patrol.Trips == 1 && sim.Patrol.State == CallState.Idle, 120));
        Assert.That(sim.Crew[0].Condition, Is.EqualTo(Condition.Active), "a soldier who leaves in time stays free");
    }

    [Test]
    public void WitnessToAJobCanBePaidOff()
    {
        var sim = Open(witness: 100);
        Do(sim, 0, JobKind.Vandalize, Tailor);
        Assert.That(sim.Intercept(0, Tailor));
        Assert.That(Until(sim, () => sim.Witnesses[Tailor].State is WitnessState.Silenced or WitnessState.Free, 20));
        Assert.That(sim.Patrol.Trips, Is.Zero);
    }

    [Test]
    public void BribedKeeperKeepsTheStreetQuiet()
    {
        var sim = Open(witness: 100);
        sim.Families[0].Heat = 0;
        Do(sim, 1, JobKind.Bribe, Tailor);
        Assert.That(Until(sim, () => sim.Witnesses[Tailor].State == WitnessState.Free, 120));
        Do(sim, 1, JobKind.Vandalize, Tailor);
        Assert.That(sim.Witnesses[Tailor].State, Is.EqualTo(WitnessState.Free));
        Assert.That(sim.FearNeeded(Tailor, 0), Is.EqualTo(25));
    }

    [Test]
    public void FailedArmouryRobberyEndsInACell()
    {
        var sim = Open(chance: 1);
        Assert.That(sim.Chance(1, JobKind.RobArmoury, sim.Find(Site.Precinct), 0), Is.LessThanOrEqualTo(10));
        Do(sim, 0, JobKind.RobArmoury, sim.Find(Site.Precinct));
        Assert.That(sim.Crew[0].Condition, Is.EqualTo(Condition.Booked));
        Assert.That(sim.Armed(0), Is.False);
    }

    [Test]
    public void TierDecidesHeat()
    {
        int Heat(JobKind kind, int mark)
        {
            var sim = Open(guns: 5);
            sim.Stores[0].Bombs = sim.Stores[0].Petrol = 1;
            Do(sim, 0, kind, mark);
            return sim.Families[0].Heat;
        }
        Assert.That(Heat(JobKind.Threaten, Tailor), Is.LessThan(Heat(JobKind.BreakKnees, Tailor)));
        Assert.That(Heat(JobKind.BreakKnees, Tailor), Is.LessThan(Heat(JobKind.Kill, Tailor)));
        Assert.That(Heat(JobKind.Kill, Tailor), Is.LessThanOrEqualTo(Heat(JobKind.Bomb, Tailor)));
    }

    [Test]
    public void SkillAndHelpersRaiseTheOdds()
    {
        var sim = Open(chance: 50);
        Assert.That(sim.Chance(0, JobKind.BeatUp, Tailor, 0), Is.GreaterThan(sim.Chance(1, JobKind.BeatUp, Tailor, 0)));
        Assert.That(sim.Chance(1, JobKind.BeatUp, Tailor, 2), Is.GreaterThan(sim.Chance(1, JobKind.BeatUp, Tailor, 0)));
    }

    [Test]
    public void CrossStreetIsReachedRoundTheCorner()
    {
        var sim = Open();
        Assert.That(sim.StartJob(1, JobKind.Threaten, Baker), Is.EqualTo(Obstacle.None));
        while (sim.Tasks[1].Active)
        {
            sim.Advance(1.0 / Frequency);
            var at = sim.Crew[1].Location;
            Assert.That(Math.Abs(at.X) < 7.9f || Math.Abs(at.Z) < 7.9f, "nobody walks through a house");
        }
        Assert.That(sim.Fear(Baker, 0), Is.GreaterThan(0));
    }

    [Test]
    public void NewOrderCancelsTheJob()
    {
        var sim = Open();
        sim.StartJob(1, JobKind.Threaten, Tailor);
        sim.Assign(1, Order.Move, -1, new Point(0, 0));
        Assert.That(sim.Tasks[1].Active, Is.False);
        sim.Advance(20);
        Assert.That(sim.Fear(Tailor, 0), Is.Zero);
    }

    [Test]
    public void TruceProtectsCustomersOfTheOtherFamily()
    {
        var sim = Open();
        sim.Marks[Tailor].Protector = 1;
        Assert.That(sim.Negotiate(0, 1, Accord.Truce));
        Assert.That(sim.StartJob(1, JobKind.Vandalize, Tailor), Is.EqualTo(Obstacle.Truce));
        Assert.That(sim.StartJob(1, JobKind.Vandalize, sim.Find(Site.Distillery)), Is.EqualTo(Obstacle.Truce));
    }

    [Test]
    public void RivalsWorkTheStreetUnderTheSameRules()
    {
        bool extorted = false, worked = false;
        for (uint seed = 1; seed <= 6; seed++)
        {
            var sim = Open(chance: 75, witness: 40, aggression: 80, seconds: 600, seed: seed);
            for (int i = 0; i < 600 * Frequency && sim.Result == Outcome.Playing; i++)
            {
                sim.Advance(1.0 / Frequency);
                for (int f = 0; f < 3; f++)
                {
                    Assert.That(sim.Families[f].Clean, Is.GreaterThanOrEqualTo(0));
                    Assert.That(sim.Families[f].Dirty, Is.GreaterThanOrEqualTo(0));
                    Assert.That(sim.Stores[f].Guns, Is.GreaterThanOrEqualTo(0));
                }
                for (int m = Tailor; m < sim.Marks.Length; m++) extorted |= sim.Marks[m].Protector > 0;
                for (int m = 5; m < 15; m++) worked |= sim.Tasks[m].Active;
            }
        }
        Assert.That(worked && extorted, "rivals should take jobs and win customers");
    }

    [Test]
    public void SameSeedGivesTheSameNight()
    {
        string Night()
        {
            var sim = Open(chance: 60, witness: 50, aggression: 80, seconds: 400);
            sim.StartJob(0, JobKind.BreakKnees, Tailor);
            for (int i = 0; i < 4000; i++) sim.Advance(1.0 / Frequency);
            return string.Join(",", sim.Families.Select(f => f.Clean + "/" + f.Dirty + "/" + f.Heat + "/" + f.Respect)) + sim.Reported;
        }
        Assert.That(Night(), Is.EqualTo(Night()));
    }

    [Test]
    public void QuietStreetDoesNotAllocate()
    {
        var sim = Open(aggression: 80);
        for (int i = 0; i < 50; i++) sim.Advance(1.0 / Frequency);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++) sim.Advance(1.0 / Frequency);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(512));
    }
}
