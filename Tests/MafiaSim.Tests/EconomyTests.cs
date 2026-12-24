using System;
using System.Collections.Generic;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Goods, trades, trucks and theft in MainCity, with the values of the assets in Data.</summary>
public class EconomyTests
{
    internal const int Frequency = 20;
    private const int Grain = 0, Provisions = 1, Moonshine = 2, Tobacco = 3, Cloth = 4, Coal = 5;
    private const int Still = 1, Grocery = 2, Speakeasy = 3, Trattoria = 4, Depot = 5;
    private const int Bakery = 10, Smuggler = 11, FirstHouse = 16, CoalYard = FirstHouse + 9, Casino = FirstHouse + 17;

    private static readonly GoodDef[] goods =
    {
        new("Grain", "sack", 5, false), new("Provisions", "crate", 10, false), new("Moonshine", "barrel", 28, true), new("Tobacco", "case", 12, false), new("Cloth", "bale", 9, false), new("Coal", "sack", 4, false)
    };

    private static GoodAmount[] Of(params int[] pairs) => Enumerable.Range(0, pairs.Length / 2).Select(i => new GoodAmount(pairs[i * 2], pairs[i * 2 + 1])).ToArray();
    private static TradeDef Trade(string name, GoodAmount[] needs, GoodAmount[] makes, int capacity, double seconds, int income, int heat = 0, int wash = 0, bool illegal = false) =>
        new(name, needs, makes, (int)(seconds * Frequency), capacity, income, heat, wash, illegal);

    // The same numbers as EconomyKit.
    private static readonly TradeDef[] trades =
    {
        Trade("Freight depot", Of(), Of(Grain, 4, Provisions, 5, Tobacco, 1, Cloth, 1), 60, 8, 0),
        Trade("Distillery", Of(Grain, 1, Coal, 1), Of(Moonshine, 3), 18, 8, 0, 5, 0, true),
        Trade("Speakeasy", Of(Moonshine, 1), Of(), 18, 8, 145, 10, 0, true),
        Trade("Grocery", Of(Provisions, 1), Of(), 18, 8, 88, 0, 60),
        Trade("Restaurant", Of(Provisions, 1), Of(), 18, 8, 103, 0, 74),
        Trade("Saloon", Of(Moonshine, 1), Of(), 8, 20, 40, 3, 0, true),
        Trade("Casino", Of(Moonshine, 1, Tobacco, 1), Of(), 8, 20, 220, 6, 0, true),
        Trade("Pool hall", Of(Tobacco, 1), Of(), 8, 30, 30),
        Trade("Corner grocery", Of(Provisions, 1), Of(), 8, 30, 26, 0, 12),
        Trade("Bakery", Of(Grain, 1), Of(Provisions, 2), 12, 30, 18),
        Trade("Butcher", Of(Provisions, 1), Of(), 8, 35, 32),
        Trade("Cafe", Of(Provisions, 1), Of(), 8, 35, 20),
        Trade("Dairy", Of(Grain, 1), Of(Provisions, 2), 12, 30, 14),
        Trade("Drugstore", Of(Moonshine, 1), Of(), 6, 60, 45),
        Trade("Hardware", Of(Coal, 1), Of(), 6, 45, 22),
        Trade("Tailor", Of(Cloth, 1), Of(), 6, 40, 30),
        Trade("Hat shop", Of(Cloth, 1), Of(), 6, 40, 24),
        Trade("Shoe repair", Of(Cloth, 1), Of(), 6, 60, 12),
        Trade("Button factory", Of(Coal, 1), Of(Cloth, 2), 12, 40, 10),
        Trade("Laundry", Of(Coal, 1), Of(), 8, 35, 16),
        Trade("Coal yard", Of(), Of(Coal, 3), 30, 12, 0),
        Trade("Printing", Of(Coal, 1), Of(), 6, 45, 26),
        Trade("Cinema", Of(Provisions, 1), Of(), 8, 40, 48),
        Trade("Garage", Of(Coal, 1), Of(), 6, 50, 30),
        Trade("Warehouse", Of(), Of(Tobacco, 2, Cloth, 2), 24, 20, 0),
        Trade("Barber", Of(Tobacco, 1), Of(), 6, 45, 14),
        Trade("Tobacconist", Of(Tobacco, 1), Of(), 8, 40, 20),
        Trade("Undertaker", Of(Cloth, 1), Of(), 6, 60, 40),
        Trade("Pawnshop", Of(), Of(), 1, 40, 24)
    };

    private static readonly (string name, string trade, float x, float z, int nerve, int fee, int family)[] street =
    {
        ("Tailor", "Tailor", -6.53f, 26.65f, 45, 20, -1), ("Barber", "Barber", 6.53f, 26.65f, 35, 16, -1), ("Bakery", "Bakery", -6.53f, -26.65f, 50, 22, -1), ("Cigars", "Tobacconist", 6.53f, -26.65f, 70, 0, -1),
        ("Butcher", "Butcher", -22, 6.53f, 65, 26, -1), ("Pharmacy", "Drugstore", 22, 6.53f, 40, 22, -1), ("Hardware", "Hardware", -22, -6.53f, 55, 20, -1), ("Cafe", "Cafe", 22, -6.53f, 30, 15, -1),
        ("Baxter 60", "Saloon", -37.47f, -41.5f, 40, 8, 2), ("Baxter 64", "Laundry", -37.47f, -34.1f, 28, 7, 2), ("Baxter 68", null, -37.47f, -26.7f, 45, 8, 2), ("Baxter 72", "Printing", -37.47f, -19.3f, 38, 9, -1),
        ("Baxter 76", "Corner grocery", -37.47f, -11.9f, 32, 7, 0), ("Baxter 86", null, -37.47f, 11.9f, 36, 8, 0), ("Baxter 90", "Pool hall", -37.47f, 19.3f, 58, 11, -1), ("Baxter 94", null, -37.47f, 26.7f, 30, 7, -1),
        ("Baxter 98", "Pawnshop", -37.47f, 34.1f, 62, 13, -1), ("Baxter 102", "Coal yard", -37.47f, 41.5f, 48, 8, -1),
        ("Mott 59", "Saloon", 37.47f, -41.5f, 44, 8, -1), ("Mott 63", "Undertaker", 37.47f, -34.1f, 66, 11, -1), ("Mott 67", null, 37.47f, -26.7f, 42, 8, 1), ("Mott 71", "Button factory", 37.47f, -19.3f, 34, 9, 1),
        ("Mott 75", "Drugstore", 37.47f, -11.9f, 38, 8, 1), ("Mott 85", "Shoe repair", 37.47f, 11.9f, 35, 8, -1), ("Mott 89", null, 37.47f, 19.3f, 33, 7, -1), ("Mott 93", "Casino", 37.47f, 26.7f, 55, 10, -1),
        ("Mott 97", "Cinema", 37.47f, 34.1f, 24, 6, -1), ("Mott 101", null, 37.47f, 41.5f, 46, 8, -1),
        ("Hester 70", "Garage", -22, -46.77f, 50, 9, -1), ("Hester 92", "Hat shop", 22, -46.77f, 30, 8, -1), ("Broome 69", "Dairy", -22, 46.77f, 28, 7, -1), ("Broome 91", "Warehouse", 22, 46.77f, 37, 8, -1)
    };

    // House fronts on every avenue and cross street. Without them soldiers would walk through the houses.
    private static Lot[] Footprints()
    {
        var lots = new List<Lot>();
        for (int bx = -2; bx < 2; bx++)
            for (int bz = -2; bz < 2; bz++)
            {
                float west = bx * 44f, south = bz * 53.3f;
                for (float z = south + 11.85f; z < south + 42.15f; z += 7.4f)
                {
                    lots.Add(new Lot(west + 13.65f, z, 11, 7.4f));
                    lots.Add(new Lot(west + 30.35f, z, 11, 7.4f));
                }
                lots.Add(new Lot(west + 22, south + 13.65f, 5.7f, 11));
                lots.Add(new Lot(west + 22, south + 39.65f, 5.7f, 11));
            }
        return lots.ToArray();
    }

    internal static EconomyRules Book()
    {
        var sites = new[] { null, "Distillery", "Grocery", "Speakeasy", "Restaurant", "Freight depot", null, null };
        return new EconomyRules { Goods = goods, Trades = trades, TradeOf = sites.Concat(street.Select(s => s.trade)).Select(n => n == null ? -1 : Array.FindIndex(trades, t => t.Name == n)).ToArray() };
    }

    /// <summary>MainCity as CatalogBaker opens it. A long evening has a goal and a deadline nobody reaches.</summary>
    internal static DistrictSimulation City(int still = 0, int dining = 0, bool endless = true, uint seed = 1931, bool grid = true, bool economy = true, int cash = 300, int guns = 2, int chance = -1, params int[] ours)
    {
        var rules = new Rules
        {
            Frequency = Frequency, Cycle = 8 * Frequency, WashPercent = 80, HeatDecay = 3, RaidHeat = 65, ReportTicks = 120, DispatchTicks = 100, RaidTicks = 200, SentenceTicks = 1100,
            BribeCost = 95, BribeReduction = 40, Bail = 120, Goal = endless ? int.MaxValue : 550, Deadline = endless ? int.MaxValue : 600 * Frequency, TruckCapacity = 14, TruckSpeed = 8
        };
        BuildingArchetypeDef Make(Site kind, float x, float z, Goods input, Goods output, int limit, int sale, int risk = 0, int production = 0, int wash = 0) => new(kind, kind.ToString(), new Point(x, z), input, output, limit, sale, production, risk, wash);
        const float Line = 6.53f;
        var sites = new[]
        {
            Make(Site.Compound, -Line, -15.65f, Goods.None, Goods.None, 18, 0), Make(Site.Distillery, Line, -15.65f, Goods.Grain, Goods.Liquor, 18, 40, 5, 3), Make(Site.Grocery, -Line, 15.65f, Goods.Provisions, Goods.None, 18, 88, wash: 60),
            Make(Site.Speakeasy, Line, 15.65f, Goods.Liquor, Goods.None, 18, 145, 10), Make(Site.Restaurant, -Line, -37.65f, Goods.Provisions, Goods.None, 18, 103, wash: 74), Make(Site.Warehouse, Line, -37.65f, Goods.None, Goods.Provisions, 60, 0, 0, 14),
            Make(Site.Precinct, -Line, 37.65f, Goods.None, Goods.None, 18, 0), Make(Site.Hospital, Line, 37.65f, Goods.None, Goods.None, 18, 0)
        };
        int[,] talents = { { 6, 8, 8 }, { 5, 4, 6 }, { 3, 9, 6 }, { 6, 6, 7 }, { 9, 3, 8 } };
        var crew = new CharacterRecord[15];
        for (int i = 0; i < 15; i++) crew[i] = new CharacterRecord { Name = "Test " + i, Nickname = "T" + i, Health = 100, Pace = 3.45f + i % 5 * .17f, Loyalty = 89, Destination = -1, Muscle = talents[i % 5, 0], Charm = talents[i % 5, 1], Nerve = talents[i % 5, 2] };
        var sim = new DistrictSimulation(rules, sites, crew, cash);
        sim.EnableWar(new WarRules
        {
            Fee = 65, Heat = 12, Duration = 320, Recovery = 700, Required = 3, Names = new[] { "Rossi", "Vitale", "Moretti" }, Aggression = new[] { 0, still, dining },
            Tactics = new TacticalRules { Interval = 27, MoveTicks = 64, PunchTicks = 15, Damage = 17, CoverPercent = 55, PeaceTicks = 1800, Gift = 35, Tribute = 60, DashPace = 4.4f, AdvancePace = 1.5f, PunchReach = 1.25f }
        });
        sim.EnableEmergency(new EmergencyRules
        {
            Phones = new[] { new Point(-5.8f, -22), new Point(5.8f, 22) }, Recruits = new[] { "Sal Greco", "Rita Conti", "Carmine Russo", "Pia Lombardi", "Gino Ferraro", "Dante Marino" },
            Tiers = new[] { new CompoundTier(0, 100, 0), new CompoundTier(220, 60, 1), new CompoundTier(480, 35, 2) },
            CallTicks = 4 * Frequency, BleedTicks = 90 * Frequency, StretcherTicks = 4 * Frequency, ArrestTicks = 3 * Frequency, RecruitTicks = 45 * Frequency,
            HushMoney = 25, ReportHeat = 14, HushHeat = 5, WitnessPace = 2.6f, PatrolSpeed = 10, AmbulanceSpeed = 10, HushReach = 1.5f, PhoneSafety = 10
        });
        JobDef Job(JobTier tier, Skill skill, int odds, double seconds, int heat, int witness, int fear = 0, int price = 0, int payout = 0, int closed = 0, int respect = 0, int tension = 0, bool gun = false, bool bomb = false, bool petrol = false) =>
            new(tier, skill, (int)(seconds * Frequency), chance < 0 || tier == JobTier.Supply ? odds : chance, heat, chance < 0 ? witness : 0, fear, price, payout, closed * Frequency, respect, tension, gun, bomb, petrol);
        sim.EnableJobs(new JobRules
        {
            Jobs = new[]
            {
                Job(JobTier.Basic, Skill.Charm, 88, 4, 2, 10, fear: 22, respect: 1, tension: 3), Job(JobTier.Basic, Skill.Muscle, 80, 6, 5, 30, fear: 34, respect: 1, tension: 6), Job(JobTier.Basic, Skill.Muscle, 88, 6, 6, 45, fear: 30, closed: 20, respect: 1, tension: 8),
                Job(JobTier.Basic, Skill.Charm, 92, 5, 3, 10, respect: 2, tension: 10), Job(JobTier.Basic, Skill.Charm, 100, 3, 0, 0, price: 30), Job(JobTier.Serious, Skill.Nerve, 72, 8, 14, 70, fear: 25, payout: 70, closed: 25, respect: 3, tension: 15, gun: true),
                Job(JobTier.Serious, Skill.Muscle, 78, 7, 12, 55, fear: 50, respect: 2, tension: 12), Job(JobTier.Serious, Skill.Nerve, 66, 8, 16, 60, fear: 45, payout: 110, respect: 3, tension: 18, gun: true), Job(JobTier.Extreme, Skill.Nerve, 70, 4, 24, 85, fear: 70, respect: 5, tension: 35, gun: true),
                Job(JobTier.Extreme, Skill.Nerve, 82, 6, 30, 100, fear: 60, closed: 75, respect: 5, tension: 40, bomb: true), Job(JobTier.Extreme, Skill.Nerve, 80, 8, 26, 90, fear: 55, closed: 55, respect: 4, tension: 30, petrol: true), Job(JobTier.Extreme, Skill.Muscle, 85, 12, 28, 15, fear: 60, payout: 140, respect: 2, tension: 25),
                Job(JobTier.Supply, Skill.Charm, 100, 4, 1, 0, price: 240), Job(JobTier.Supply, Skill.Charm, 100, 4, 2, 0, price: 140), Job(JobTier.Supply, Skill.Charm, 100, 3, 0, 0, price: 25), Job(JobTier.Supply, Skill.Nerve, 45, 10, 30, 0, payout: 2, respect: 6),
                Job(JobTier.Serious, Skill.Nerve, 62, 7, 18, 60, respect: 4, tension: 15, gun: true), Job(JobTier.Basic, Skill.Muscle, 100, 1, 0, 0), Job(JobTier.Serious, Skill.Nerve, 74, 4, 12, 45, respect: 2, tension: 14, gun: true), Job(JobTier.Basic, Skill.Charm, 75, 4, 0, 0)
            },
            Shops = street.Select((s, i) => new ShopDef(s.name == "Cigars" ? MarkKind.Smuggler : i < 8 ? MarkKind.Shop : MarkKind.Tenement, s.name, "Keeper " + s.name + ", keeper", new Point(s.x, s.z), s.nerve, s.fee, ours.Contains(sites.Length + i) ? 0 : s.family)).ToArray(),
            StartingGuns = new[] { guns, 3, 2 }, SmugglerGuns = 2, RestockTicks = 3000, PlanTicks = 180, ManagerFee = 14, CargoValue = 7, RansomTicks = 500, HealTicks = 600, MournTicks = 1600, Seed = seed
        });
        sim.EnableResidents(new NeighbourRules { Lots = Footprints(), Businesses = sim.Catalog.Select(c => c.Door).ToArray(), Seed = seed });
        if (economy) sim.EnableEconomy(Book());
        if (grid) sim.EnableStreets(new StreetPlan());
        return sim;
    }

    /// <summary>Put a soldier behind the counter at once.</summary>
    internal static void Post(DistrictSimulation sim, int member, int site, Order order = Order.Operate)
    {
        Assert.That(sim.Assign(member, order, site, default));
        sim.Crew[member].Location = sim.Crew[member].Goal;
        sim.Crew[member].Travelling = false;
    }

    private static void Step(DistrictSimulation sim) => sim.Advance(1.0 / Frequency);
    private static bool Until(DistrictSimulation sim, Func<bool> done, int seconds)
    {
        for (int i = 0; i < seconds * Frequency; i++) { if (done()) return true; Step(sim); }
        return done();
    }

    private static void Quiet(DistrictSimulation sim)
    {
        for (int i = sim.PlayerCount; i < sim.Crew.Length; i++) { sim.Crew[i].Condition = Condition.Booked; sim.Crew[i].ReleaseTick = int.MaxValue; }
    }

    // Rivals stay at home, and all four businesses and their operators are ours.
    private static DistrictSimulation Ours(bool grid = true, int chance = -1, int cash = 300)
    {
        var sim = City(grid: grid, chance: chance, cash: cash);
        Quiet(sim);
        for (int s = Still; s <= Trattoria; s++) { sim.Buildings[s].Owner = 0; Post(sim, s - 1, s); }
        sim.Ledger.Turf = 4; sim.Families[1].Turf = sim.Families[2].Turf = 0;
        return sim;
    }

    private static int Units(DistrictSimulation sim, int good) => Enumerable.Range(0, sim.Marks.Length).Sum(m => sim.Stock(m, good)) + sim.Trucks.Where(t => t.Load > 0 && t.Good == good).Sum(t => t.Load);
    private static long Money(DistrictSimulation sim) => sim.Families.Sum(f => (long)f.Clean + f.Dirty) + sim.Buildings.Sum(b => (long)b.Till);
    private static void War(DistrictSimulation sim, int a, int b) => sim.Negotiate(a, b, Accord.War);

    [Test]
    public void EveryBusinessWorksMostOfTheEvening()
    {
        var sim = Ours();
        var work = new int[sim.Marks.Length];
        int ticks = 1200 * Frequency, waiting = 0;
        for (int i = 0; i < ticks; i++)
        {
            sim.Ledger.Heat = 0;
            Step(sim);
            for (int m = 0; m < work.Length; m++) if (sim.StateOf(m) == TradeState.Working) work[m]++;
            waiting += sim.Hauls.Count(h => h == Haul.Waiting);
        }
        TestContext.Out.WriteLine(string.Join(", ", Enumerable.Range(0, work.Length).Where(m => sim.TradeOf(m) >= 0).Select(m => sim.PlaceName(m) + " " + work[m] * 100 / ticks + "%")) + $"; {sim.Deliveries} deliveries in 20 minutes, trucks idle {waiting * 25 / ticks}%");
        for (int m = 0; m < work.Length; m++) if (sim.TradeOf(m) >= 0) Assert.That(work[m] * 100 / ticks, Is.GreaterThan(65), sim.PlaceName(m));
        Assert.That(sim.Trucks.Min(t => t.Trips), Is.GreaterThan(8), "every truck works");
        Assert.That(sim.Deliveries, Is.GreaterThan(50));
    }

    [Test]
    public void HouseWithoutABusinessHasNoTrade()
    {
        var sim = City();
        int flats = FirstHouse + 2;
        Assert.That(sim.TradeOf(flats), Is.EqualTo(-1));
        Assert.That(sim.StateOf(flats), Is.EqualTo(TradeState.None));
        Assert.That(sim.Stock(flats, Coal), Is.Zero);
        Assert.That(sim.SupplierOf(flats, Coal), Is.EqualTo(-1));
        Assert.That(sim.IncomePerMinute(Speakeasy), Is.EqualTo(145 * 60 / 8));
    }

    [Test]
    public void SaleNeedsAnOperatorAndGoods()
    {
        var sim = City();
        Quiet(sim);
        sim.Advance(1);
        Assert.That(sim.StateOf(Speakeasy), Is.EqualTo(TradeState.NoStaff));
        Post(sim, 0, Speakeasy);
        sim.Advance(1);
        Assert.That(sim.StateOf(Speakeasy), Is.EqualTo(TradeState.NoGoods), "the first truck is still on its way");
        Assert.That(sim.Missing(Speakeasy), Is.EqualTo(Moonshine));
        Assert.That(Until(sim, () => sim.StateOf(Speakeasy) == TradeState.Working, 45), "the first truck brings barrels");
        sim.Advance(1);
        Assert.That(sim.WorkDone(Speakeasy), Is.InRange(.05f, .3f));
        sim.Advance(8);
        Assert.That(sim.Buildings[Speakeasy].Till, Is.EqualTo(145));
        Assert.That(sim.DirtyTill(Speakeasy));
        Assert.That(sim.DirtyTill(Grocery), Is.False);
    }

    // Everybody fights everybody, suppliers blow up, and still nothing appears, disappears or gets stuck.
    [Test]
    public void LongWarKeepsTheBooksRight([Values(3u, 17u, 1931u)] uint seed)
    {
        var sim = City(80, 60, true, seed, cash: 900);
        var start = goods.Select((g, k) => Units(sim, k)).ToArray();
        var still = new int[4];
        int longest = 0, dead = 0, longestDead = 0;
        var bombs = new Random((int)seed);
        var boss = new Boss(false, (int)seed);
        for (int i = 0; i < 90 * 60 * Frequency; i++)                         // ninety minutes, nine full evenings
        {
            if (i % Frequency == 0) boss.Play(sim, i / Frequency);
            if (i % (200 * Frequency) == 0)
            {
                int target = new[] { Still, Depot, CoalYard, FirstHouse + 23, Bakery }[bombs.Next(5)];
                sim.Marks[target].Bomber = bombs.Next(3);
                sim.Marks[target].FuseTick = (int)sim.Clock.Ticks + 5;
            }
            if (sim.Ledger.Heat > 90) sim.Ledger.Heat = 50;                 // the test wants a long evening
            Step(sim);
            Assert.That(sim.Result, Is.EqualTo(Outcome.Playing));
            for (int m = 0; m < sim.Marks.Length; m++)
            {
                if (sim.TradeOf(m) < 0) continue;
                int capacity = trades[sim.TradeOf(m)].Capacity;
                for (int g = 0; g < goods.Length; g++) if ((uint)sim.Stock(m, g) > capacity) Assert.Fail(sim.PlaceName(m) + " holds " + sim.Stock(m, g) + " " + goods[g].Name);
            }
            for (int g = 0; g < goods.Length; g++)
            {
                var flow = sim.Flows[g];
                int right = start[g] + flow.Made + flow.Imported - flow.Used - flow.Lost;
                if (Units(sim, g) != right) Assert.Fail($"{Units(sim, g)} {goods[g].Name} instead of {right} after {i} ticks");
            }
            foreach (var family in sim.Families) if (family.Clean < 0 || family.Dirty < 0) Assert.Fail("negative money");
            foreach (var shop in sim.Buildings) if (shop.Till < 0) Assert.Fail("negative till");
            for (int t = 0; t < 4; t++)
            {
                bool driving = sim.Hauls[t] is Haul.ToShop or Haul.ToDepot && sim.Trucks[t].HaltTick <= sim.Clock.Ticks;
                still[t] = driving && Math.Abs(sim.Motions[t].Speed) < .1f ? still[t] + 1 : 0;
                longest = Math.Max(longest, still[t]);
            }
            int working = Enumerable.Range(0, sim.Marks.Length).Count(m => sim.StateOf(m) == TradeState.Working);
            dead = working < 8 ? dead + 1 : 0;
            longestDead = Math.Max(longestDead, dead);
        }
        TestContext.Out.WriteLine($"standstill {longest / Frequency} s, {sim.Deliveries} deliveries, " + string.Join(", ", goods.Select((g, k) => $"{g.Name} made {sim.Flows[k].Made} imported {sim.Flows[k].Imported} used {sim.Flows[k].Used} lost {sim.Flows[k].Lost}")) + "; families " + string.Join(" | ", sim.Families.Select((f, k) => $"clean {f.Clean} dirty {f.Dirty} washed {f.Washed} turf {f.Turf} goods {sim.TradeProfit(k)}")) + $"; jobs {sim.Reported}");
        Assert.That(longest / Frequency, Is.LessThan(75), "no truck is stuck");
        Assert.That(longestDead / Frequency, Is.LessThan(60), "the district never dies");
        Assert.That(sim.Deliveries, Is.GreaterThan(150));
    }

    [Test]
    public void MoneyComesOnlyFromGuestsAndCustomers()
    {
        var sim = Ours();
        for (int m = 0; m < sim.Marks.Length; m++) sim.Marks[m].Protector = -1;
        long before = Money(sim);
        sim.Ledger.Dirty = 3000; before += 3000;
        for (int i = 0; i < 900 * Frequency; i++)
        {
            sim.Ledger.Heat = 0;
            Step(sim);
            var books = sim.Books;
            Assert.That(Money(sim), Is.EqualTo(before + books.Guests + books.Sold - books.Bought - books.WashLoss));
        }
        Assert.That(sim.Books.Guests, Is.Positive);
        Assert.That(sim.Books.Sold, Is.Positive, "saloons and drugstores buy our barrels");
        Assert.That(sim.TradeProfit(0), Is.EqualTo(sim.Books.Sold));
        Assert.That(sim.Books.Bought, Is.Positive, "grain and provisions cost money");
    }

    [Test]
    public void ProtectedCasinoBuysFromOurStillAndEnemiesGetNothing()
    {
        var sim = City();
        Quiet(sim);
        Assert.That(sim.SupplierOf(Speakeasy, Moonshine), Is.EqualTo(Still), "neutral families trade");
        Assert.That(sim.CostOf(Speakeasy, Moonshine), Is.EqualTo(21));
        War(sim, 0, 1);
        Assert.That(sim.SupplierOf(Speakeasy, Moonshine), Is.EqualTo(-1), "Vitale does not sell to an enemy");
        Assert.That(sim.CostOf(Speakeasy, Moonshine), Is.EqualTo(28), "the wholesaler takes the full price");
        Assert.That(sim.SupplierOf(Casino, Moonshine), Is.EqualTo(Still));
        sim.Marks[Casino].Protector = 0;
        Assert.That(sim.SupplierOf(Casino, Moonshine), Is.EqualTo(-1), "our customers are enemies too");
        sim.Buildings[Still].Owner = 0;
        Assert.That(sim.SupplierOf(Casino, Moonshine), Is.EqualTo(Still));
        Assert.That(sim.CostOf(Speakeasy, Moonshine), Is.Zero, "own barrels are free");
        var list = new int[40];
        int count = sim.Customers(Still, list);
        Assert.That(list.Take(count), Does.Contain(Casino).And.Contain(Speakeasy));
        Assert.That(sim.CustomerOf(Still, Moonshine, 0), Is.EqualTo(Speakeasy));
        Assert.That(sim.CustomerOf(Still, Moonshine, 40), Is.EqualTo(-1));
        sim.Marks[Depot].Protector = 0;
        Assert.That(sim.EarnerOf(Depot), Is.Zero, "the freight depot can be extorted as well");
        Assert.That(sim.CostOf(Grocery, Provisions), Is.Zero);
    }

    [Test]
    public void OurStillEarnsOnEveryBarrel()
    {
        var sim = Ours();
        int till = 0;
        for (int i = 0; i < 400 * Frequency; i++) { sim.Ledger.Heat = 0; Step(sim); till = Math.Max(till, sim.Buildings[Still].Till); }
        Assert.That(sim.TradeProfit(0), Is.GreaterThan(200));
        Assert.That(till, Is.GreaterThan(100), "the money waits in the till of the still");
        Assert.That(sim.DirtyTill(Still));
    }

    [Test]
    public void BombAtTheStillStarvesItsCustomersUntilItReopens([Values(120, 200)] int second)
    {
        (int sales, int dry) Evening(bool bomb)
        {
            var sim = Ours();
            for (int i = 0; i < second * Frequency; i++) { sim.Ledger.Heat = 0; Step(sim); }
            int before = sim.Buildings[Speakeasy].Sales, dry = 0;
            if (bomb) { sim.Marks[Still].Bomber = 1; sim.Marks[Still].FuseTick = (int)sim.Clock.Ticks + 1; }
            for (int i = 0; i < 240 * Frequency; i++)
            {
                sim.Ledger.Heat = 0; sim.Crew[Still - 1].Health = 100;
                Step(sim);
                if (bomb && i > 2 && i < 70 * Frequency) Assert.That(sim.StateOf(Still), Is.EqualTo(TradeState.Closed));
                if (sim.StateOf(Speakeasy) == TradeState.NoGoods && sim.Missing(Speakeasy) == Moonshine) dry++;
            }
            if (bomb) Assert.That(sim.StateOf(Still), Is.Not.EqualTo(TradeState.Closed), "the still opens again");
            return (sim.Buildings[Speakeasy].Sales - before, dry / Frequency);
        }
        var calm = Evening(false);
        var ruined = Evening(true);
        TestContext.Out.WriteLine($"four minutes from second {second}: {calm.sales} sales and {calm.dry} s dry, after a bomb {ruined.sales} sales and {ruined.dry} s dry");
        Assert.That(ruined.sales, Is.LessThan(calm.sales * 2 / 3));
        Assert.That(ruined.dry, Is.GreaterThan(calm.dry + 30));
        Assert.That(ruined.sales, Is.Positive);
    }

    [Test]
    public void DestroyedSuppliersNeverEndTheTrade()
    {
        var sim = Ours();
        foreach (int m in new[] { Still, Depot, CoalYard, FirstHouse + 23, Bakery, FirstHouse + 22 }) { sim.Marks[m].ClosedUntil = int.MaxValue; }
        int before = sim.Buildings[Grocery].Sales;
        for (int i = 0; i < 600 * Frequency; i++) { sim.Ledger.Heat = 0; Step(sim); }
        Assert.That(sim.Buildings[Grocery].Sales - before, Is.GreaterThan(5), "the wholesaler keeps it alive");
        Assert.That(sim.Buildings[Grocery].Sales - before, Is.LessThan(40), "but badly");
        Assert.That(sim.Flows[Provisions].Imported, Is.Positive);
        foreach (int m in new[] { Still, Depot, CoalYard }) sim.Marks[m].ClosedUntil = 0;
        int trips = sim.Deliveries;
        Assert.That(Until(sim, () => { sim.Ledger.Heat = 0; return sim.Deliveries > trips + 6; }, 400), "the trucks go back to work");
    }

    [Test]
    public void KidnappedKeeperClosesTheCounter()
    {
        var sim = City();
        Quiet(sim);
        sim.Marks[CoalYard].State = KeeperState.Held;
        sim.Marks[CoalYard].BackTick = int.MaxValue;
        sim.Advance(1);
        Assert.That(sim.StateOf(CoalYard), Is.EqualTo(TradeState.NoStaff));
    }

    [Test]
    public void HijackedGoodsGoToOurStoreRoomAndTheRestIsSold()
    {
        var sim = City(chance: 100);
        Quiet(sim);
        sim.Buildings[Grocery].Owner = 2;                           // the crates on this truck are for Moretti now
        int truck = Array.FindIndex(sim.Trucks, t => t.Good == Provisions && t.Load > 0 && t.Destination is Grocery or Trattoria);
        Assert.That(truck, Is.GreaterThanOrEqualTo(0));
        sim.Buildings[Speakeasy].Owner = 2;
        sim.Buildings[Trattoria].Owner = 2;
        sim.Buildings[Grocery].Owner = sim.Trucks[truck].Destination == Grocery ? 2 : 0;
        Assert.That(sim.TruckOwner(truck), Is.EqualTo(2));
        for (int i = 0; i < 5; i++) sim.GiveGun(i, true);
        var way = sim.Motions[truck];
        sim.Crew[0].Location = new Point(way.Location.X + way.Facing.X * 14, way.Location.Z + way.Facing.Z * 14);
        int load = sim.Trucks[truck].Load, dirty = sim.Ledger.Dirty;
        Assert.That(sim.StartAmbush(0, truck), Is.EqualTo(Obstacle.None));
        int kept = sim.Stock(Grocery, Provisions);
        Assert.That(Until(sim, () => sim.Reported > 0, 300), "the robber gets a truck, this one or its next trip");
        TestContext.Out.WriteLine(load + " aboard, " + sim.News);
        Assert.That(sim.Reports[0].Success);
        Assert.That(sim.Trucks[truck].Load, Is.Zero);
        Assert.That(sim.Ledger.Dirty > dirty || sim.Stock(Grocery, Provisions) > kept);
        int trips = sim.Trucks[truck].Trips;
        Assert.That(Until(sim, () => sim.Trucks[truck].Trips > trips, 400), "the robbed truck goes back to work");
    }

    [Test]
    public void RobberFollowsATruckToItsNextStreet()
    {
        int robbed = 0, tried = 0;
        for (int truck = 0; truck < 4; truck++)
            for (uint seed = 1; seed < 5; seed++)
            {
                var sim = City(seed: seed, chance: 100);
                Quiet(sim);
                sim.GiveGun(0, true);
                sim.Advance(10 * seed + 15);
                if (!Until(sim, () => sim.CheckTruck(0, truck) == Obstacle.None, 200)) continue;
                tried++;
                Assert.That(sim.StartAmbush(0, truck), Is.EqualTo(Obstacle.None));
                bool Off(Point p, float pitch, bool x) { float v = x ? p.X : p.Z; return Math.Abs(v - pitch * MathF.Round(v / pitch)) < 7.8f; }
                Assert.That(Off(sim.Crew[0].Goal, 44, true) || Off(sim.Crew[0].Goal, 53.3f, false), "he waits in a street, not inside a house");
                if (Until(sim, () => sim.Reported > 0, 400)) robbed++;
            }
        TestContext.Out.WriteLine($"{robbed} of {tried} trucks robbed");
        Assert.That(tried, Is.GreaterThan(8));
        Assert.That(robbed, Is.GreaterThan(tried / 2));
    }

    [Test]
    public void TrucksNeverTurnRoundAndStopAtTheRightKerb()
    {
        var sim = Ours();
        var heading = new Point[4];
        double sharpest = 0;
        float jump = 0;
        int stops = 0, behind = 0;
        var before = sim.Hauls.ToArray();
        static double Degrees(Point a, Point b) => Math.Abs(Math.Atan2(a.X * b.Z - a.Z * b.X, a.X * b.X + a.Z * b.Z)) * 180 / Math.PI;
        for (int i = 0; i < 1800 * Frequency; i++)
        {
            sim.Ledger.Heat = 0;
            Step(sim);
            for (int t = 0; t < 4; t++)
            {
                var motion = sim.Motions[t];
                float metres = motion.Location.Distance(motion.LastLocation);
                jump = Math.Max(jump, metres);
                if (metres < .001f) Assert.That(Degrees(motion.LastFacing, motion.Facing), Is.LessThan(.5), "nobody turns on the spot");
                if (metres > .02f && motion.Speed > 0)
                {
                    var way = new Point(motion.Location.X - motion.LastLocation.X, motion.Location.Z - motion.LastLocation.Z);
                    if (heading[t].X != 0 || heading[t].Z != 0) sharpest = Math.Max(sharpest, Degrees(heading[t], way));
                    heading[t] = way;
                }
                if (sim.Hauls[t] == Haul.Unloading && before[t] == Haul.ToShop && sim.Trucks[t].Load > 0)
                {
                    var door = sim.Marks[sim.Trucks[t].Destination].Door;
                    float off = motion.Location.Distance(door);
                    stops++;
                    if (off > 11) behind++;
                    Assert.That(off, Is.LessThan(24), "unloads near the door of " + sim.PlaceName(sim.Trucks[t].Destination));
                    // The door is on the right-hand side of the driver.
                    Assert.That((door.X - motion.Location.X) * motion.Facing.Z - (door.Z - motion.Location.Z) * motion.Facing.X, Is.Positive);
                }
                before[t] = sim.Hauls[t];
            }
        }
        TestContext.Out.WriteLine($"sharpest {sharpest:0.0} degrees, longest step {jump:0.00} m, {stops} stops, {behind} behind another vehicle");
        Assert.That(sharpest, Is.LessThan(25));
        Assert.That(jump, Is.LessThan(.6f));
        Assert.That(stops, Is.GreaterThan(60));
        Assert.That(behind, Is.LessThan(stops / 5));
    }

    [Test]
    public void TradeDoesNotAllocate()
    {
        var sim = Ours();
        sim.Advance(20);
        long before = GC.GetAllocatedBytesForCurrentThread();
        sim.Advance(300);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.LessThan(4096), "only a few sentences of news");
    }

    [Test]
    public void WithoutStreetsHandCartsKeepTheDistrictAlive()
    {
        var sim = Ours(false);
        for (int i = 0; i < 300 * Frequency; i++) { sim.Ledger.Heat = 0; Step(sim); }
        Assert.That(sim.Deliveries, Is.Zero);
        Assert.That(sim.Buildings[Grocery].Sales, Is.GreaterThan(5));
        Assert.That(sim.CartDue(Grocery, Provisions), Is.InRange(-1, 60));
    }

    [Test]
    public void RivalsBurnWhatFeedsTheirEnemy()
    {
        const int dairy = FirstHouse + 22;                      // under our protection it feeds two of our shops
        int first = 0, wars = 0, wrong = 0;
        for (uint seed = 1; seed <= 12; seed++)
        {
            var sim = City(90, 25, true, seed, cash: 0, ours: dairy);
            sim.Families[1].Clean = 3000;
            War(sim, 0, 1);
            int seen = 0;
            bool any = false;
            for (int i = 0; i < 300 * Frequency; i++)
            {
                sim.Families[1].Heat = 0;
                Step(sim);
                for (; seen < sim.Reported; seen++)
                {
                    var report = sim.Reports[seen % sim.Reports.Length];
                    if (report.Kind is not (JobKind.Torch or JobKind.Vandalize) || report.Aim != Aim.Address || sim.Crew[report.Member].Family != 1) continue;
                    int earner = sim.EarnerOf(report.Mark);
                    if (earner == 1 || earner >= 0 && sim.Relation(1, earner).State != Accord.War) wrong++;
                    if (any) continue;
                    any = true;
                    wars++;
                    if (report.Mark == dairy) first++;
                }
            }
        }
        TestContext.Out.WriteLine($"the first fire was at the supplier in {first} of {wars} wars, {wrong} at somebody who is no enemy");
        Assert.That(wars, Is.GreaterThan(8));
        Assert.That(first, Is.GreaterThanOrEqualTo(wars * 3 / 4));
        Assert.That(wrong, Is.Zero);
    }

    // One evening of a scripted boss. Every evening differs in the first attack, its target and the size of the party.
    // With one fixed plan all evenings hang on the same first fight, and a small change elsewhere turns 94 wins into 13.
    private sealed class Boss
    {
        internal bool Careful;
        internal int First, Wish, Party;

        internal Boss(bool careful, int evening)
        {
            var dice = new Random(evening * 31 + 7);
            Careful = careful;
            First = careful ? dice.Next(60, 200) : dice.Next(25, 120);
            Wish = dice.Next(2) == 0 ? Still : Trattoria;
            Party = careful ? dice.Next(3, 6) : dice.Next(2, 5);
        }

        private static bool Free(DistrictSimulation sim, int i) => sim.Crew[i].Condition == Condition.Active && !sim.Crew[i].Travelling && sim.Foe(i) < 0 && !sim.Tasks[i].Active;

        /// <summary>Run the shops, defend them, collect, bribe the captain and take the wanted business with the whole party.</summary>
        internal void Play(DistrictSimulation sim, int second)
        {
            if (sim.Ledger.Heat > 55) sim.Bribe();
            int posts = Staff(sim), health = Careful ? 75 : 50, target = sim.Buildings[Wish].Owner == 0 ? Still + Trattoria - Wish : Wish;
            int threatened = Enumerable.Range(0, sim.Catalog.Length).FirstOrDefault(s => sim.Buildings[s].Owner == 0 && sim.Challenger[s] > 0);
            bool strike = second >= First && threatened == 0 && sim.Ledger.Heat <= 45 && sim.Ledger.Turf < 3 && sim.Ledger.Clean >= 65 &&
                          sim.Crew.Take(sim.PlayerCount).Count(m => m.Condition == Condition.Active && m.Health > health) >= Party;
            for (int i = sim.PlayerCount - 1, sent = 0; i >= 0; i--)
            {
                if (!Free(sim, i) || sim.Crew[i].Order == Order.Takeover) continue;
                if (threatened > 0 && i > 0) { sim.Assign(i, Order.Guard, threatened, default); continue; }
                if (strike && sent < Party && sim.Crew[i].Health > health)
                {
                    sim.Crew[i].Stance = Stance.Aggressive;
                    if (sim.Assign(i, Order.Takeover, target, default)) sent++;
                    continue;
                }
                if (i < posts) continue;
                int rich = Enumerable.Range(0, sim.Catalog.Length).Where(s => sim.Buildings[s].Owner == 0).OrderByDescending(s => sim.Buildings[s].Till).First();
                if (sim.Buildings[rich].Till > 60 && i == sim.PlayerCount - 1) sim.Assign(i, Order.Collect, rich, default);
                else if (Careful && !sim.Armed(i) && sim.Ledger.Clean > 400) sim.StartJob(i, JobKind.BuyGun, Smuggler);
            }
        }

        // The first soldiers keep the shops open.
        private static int Staff(DistrictSimulation sim)
        {
            int posts = 0;
            for (int s = 1; s < sim.Catalog.Length && posts < sim.PlayerCount; s++)
            {
                if (sim.Buildings[s].Owner != 0 || sim.Catalog[s].Input == Goods.None) continue;
                int worker = posts++;
                if (Free(sim, worker) && (sim.Crew[worker].Order != Order.Operate || sim.Crew[worker].Destination != s) && sim.Crew[worker].Order != Order.Takeover) sim.Assign(worker, Order.Operate, s, default);
            }
            return posts;
        }
    }

    /// <summary>How hard is an evening? Run it by hand after a change to prices, traffic or fights: it prints and never fails.</summary>
    [Test, Explicit]
    public void Compare()
    {
        const int evenings = 200;
        foreach (var (goods, cars) in new[] { (false, 0), (true, 0), (true, 1) })
            foreach (string player in new[] { "nobody", "hasty", "careful" })
            {
                var ends = new Outcome[evenings];
                System.Threading.Tasks.Parallel.For(0, evenings, k =>
                {
                    var sim = City(80, 25, false, (uint)(k + 1) * 7919, cars == 0, goods);
                    if (cars > 0) { sim.EnableCars(CarTests.Garage(cars)); sim.EnableStreets(new StreetPlan()); }
                    var boss = new Boss(player == "careful", k);
                    for (int second = 0; second < 620 && sim.Result == Outcome.Playing; second++) { if (player != "nobody") boss.Play(sim, second); sim.Advance(1); }
                    ends[k] = sim.Result;
                });
                TestContext.Out.WriteLine($"goods {goods}, cars {cars}, player {player}: " + string.Join(", ", ends.GroupBy(e => e).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count() * 100 / evenings} %")));
            }
    }
}
