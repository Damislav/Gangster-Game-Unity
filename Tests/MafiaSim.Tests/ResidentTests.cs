using System;
using System.Collections.Generic;
using System.Linq;
using MafiaSim.Core;
using NUnit.Framework;

/// <summary>Named civilians: where they live and walk, what jobs do to them and what they remember.</summary>
public class ResidentTests
{
    private const int Frequency = JobTests.Frequency, Tailor = JobTests.Tailor;

    // Sixteen blocks with house fronts on both avenues and both cross streets, like MainCity.
    private static Lot[] Footprints()
    {
        var lots = new List<Lot>();
        for (int bx = -2; bx < 2; bx++)
            for (int bz = -2; bz < 2; bz++)
            {
                float west = bx * 44f, south = bz * 53.3f;
                for (float z = south + 8.15f + 3.7f; z < south + 53.3f - 8.15f - 3; z += 7.4f)
                {
                    lots.Add(new Lot(west + 8.15f + 5.5f, z, 11, 7.4f));
                    lots.Add(new Lot(west + 44 - 8.15f - 5.5f, z, 11, 7.4f));
                }
                lots.Add(new Lot(west + 22, south + 8.15f + 5.5f, 5.7f, 11));
                lots.Add(new Lot(west + 22, south + 53.3f - 8.15f - 5.5f, 5.7f, 11));
                lots.Add(new Lot(west + 22, south + 26, 3, 3));                       // a shed in the yard
            }
        return lots.ToArray();
    }

    private static DistrictSimulation Open(int chance = 100, int witness = 0, int guns = 5, uint seed = 1931, int aggression = 0, int seconds = 900, Action<NeighbourRules> tune = null)
    {
        var sim = JobTests.Open(chance, witness, guns, 2000, true, aggression, seconds, seed);
        var rules = new NeighbourRules { Lots = Footprints(), Businesses = sim.Catalog.Select(c => c.Door).ToArray(), Seed = seed, RunPercent = 0, GossipPercent = 0, SilencePercent = 0,
            Staff = new[] { new StaffDef(4, "waiter"), new StaffDef(3, "barman") } };
        tune?.Invoke(rules);
        sim.EnableResidents(rules);
        return sim;
    }

    private static bool Until(DistrictSimulation sim, Func<bool> done, int seconds) => JobTests.Until(sim, done, seconds);
    private static bool Outdoors(in Resident r) => r.Place is Whereabouts.Street or Whereabouts.Fleeing or Whereabouts.Down or Whereabouts.Led;
    private static int Stroller(DistrictSimulation sim) => Enumerable.Range(0, sim.Residents.Length).First(r => sim.Residents[r].Place == Whereabouts.Street && sim.Residents[r].Work < 0 && Math.Abs(sim.Residents[r].Location.X) < 20);

    private static void Do(DistrictSimulation sim, int member, JobKind kind, int resident, int seconds = 90)
    {
        Assert.That(sim.StartJobOnResident(member, kind, resident), Is.EqualTo(Obstacle.None), kind + " should start");
        Assert.That(Until(sim, () => !sim.Tasks[member].Active, seconds), kind + " should finish");
    }

    private static JobReport Last(DistrictSimulation sim, int member = 1) => sim.Reports.Where(r => r.Tick > 0 && r.Member == member).OrderBy(r => r.Tick).Last();

    [Test]
    public void EverybodyHasAUniqueNameAHomeAndATrade()
    {
        var sim = Open();
        Assert.That(sim.Residents.Length, Is.GreaterThan(300));
        Assert.That(sim.Residents.Select(r => r.Name).Concat(sim.Crew.Select(c => c.Name)).Distinct().Count(), Is.EqualTo(sim.Residents.Length + sim.Crew.Length));
        Assert.That(sim.Houses.Select(h => h.Name).Distinct().Count(), Is.EqualTo(sim.Houses.Length));
        Assert.That(sim.Houses.Any(h => h.Name.EndsWith("Mulberry Street")));
        for (int r = 0; r < sim.Residents.Length; r++)
        {
            Assert.That(sim.Residents[r].Name.Split(' ').Length, Is.GreaterThan(1));
            Assert.That(sim.Residents[r].Name, Does.Not.StartWith("The ").And.Not.Contain("Mr"));
            Assert.That(sim.Residents[r].Trade, Is.Not.Empty);
            Assert.That(sim.HomeOf(r), Is.Not.Empty);
            Assert.That(sim.Age(r), Is.InRange(18, 70));
            if (r >= sim.Marks.Length) Assert.That(DistrictSimulation.WomanLook(sim.Residents[r].Look), Is.EqualTo(sim.Residents[r].Woman));
        }
        for (int m = 0; m < sim.Marks.Length; m++) Assert.That(sim.Marks[m].Keeper, Is.EqualTo(sim.Residents[sim.KeeperOf(m)].Name));
        Assert.That(sim.Residents.Any(r => r.Trade == "waiter" && r.Work == 4));
        TestContext.Out.WriteLine(sim.Houses.Length + " houses, " + sim.Residents.Length + " people. " + string.Join(", ", sim.Residents.Take(14).Select((r, i) => r.Name + " (" + r.Trade + ", " + sim.HomeOf(i) + ")")));
    }

    [Test]
    public void ProductionCatalogNamesKeepTheirTrade()
    {
        var sim = JobTests.Open();
        sim.Marks[1].Keeper = "Alfonso Rizzo";
        sim.Marks[1].Trade = "distiller";
        sim.EnableResidents(new NeighbourRules { Lots = Footprints() });
        Assert.That(sim.Residents[sim.KeeperOf(1)].Name, Is.EqualTo("Alfonso Rizzo"));
        Assert.That(sim.Residents[sim.KeeperOf(1)].Trade, Is.EqualTo("distiller"));
    }

    [Test]
    public void PeopleKeepToSidewalksAndCrossings()
    {
        var sim = Open(seconds: 5000);
        int central = 0, seen = 0, wentIn = 0;
        var before = sim.Residents.Select(r => r.Place).ToArray();
        for (int t = 0; t < 12000; t++)
        {
            sim.Advance(1.0 / Frequency);
            for (int r = 0; r < sim.Residents.Length; r++)
            {
                var person = sim.Residents[r];
                if (before[r] == Whereabouts.Street && person.Place == Whereabouts.Indoors) wentIn++;
                before[r] = person.Place;
                if (person.Place != Whereabouts.Street) continue;
                float x = Math.Abs(person.Location.X - 44 * MathF.Round(person.Location.X / 44)), z = Math.Abs(person.Location.Z - 53.3f * MathF.Round(person.Location.Z / 53.3f));
                bool sidewalk = x is > 5.7f and < 7.7f || z is > 5.7f and < 7.7f;       // telephones stand near the kerb
                Assert.That(sidewalk, person.Name + " walks at " + person.Location.X + ", " + person.Location.Z);
                seen++;
                if (Math.Abs(person.Location.X) < 45 && Math.Abs(person.Location.Z) < 54) central++;
            }
        }
        Assert.That(wentIn, Is.GreaterThan(40), "people go home and to work");
        TestContext.Out.WriteLine("outdoors on average " + seen / 12000f + ", central share " + 100 * central / seen + "%, went in " + wentIn);
        Assert.That(100 * central / seen, Is.InRange(60, 85));
        Assert.That(seen / 12000f, Is.InRange(24, 30));
    }

    [Test]
    public void OneBodyOutdoorsAtATimeAndFewerPeopleWhenAsked()
    {
        var sim = Open(chance: 60, witness: 60, aggression: 80, seconds: 3000, tune: r => { r.SilencePercent = 40; r.GossipPercent = 5; });
        for (int t = 0; t < 12000; t++)
        {
            sim.Advance(1.0 / Frequency);
            var looks = new HashSet<int>();
            for (int r = 0; r < sim.Residents.Length; r++)
                if (sim.KeeperOf(Math.Max(0, sim.Residents[r].Work)) != r && !sim.WasKeeper(r) && Outdoors(sim.Residents[r])) Assert.That(looks.Add(sim.Residents[r].Look), "two people wear body " + sim.Residents[r].Look);
        }
        sim.StreetLimit = 8;
        Assert.That(Until(sim, () => sim.Residents.Count(r => r.Place == Whereabouts.Street) <= 8, 150));
    }

    [Test]
    public void ClosedCrossingStopsPeopleAtTheCorner()
    {
        var sim = Open();
        sim.MayCross = _ => false;
        Until(sim, () => false, 60);
        for (int t = 0; t < 600; t++)
        {
            sim.Advance(1.0 / Frequency);
            foreach (var person in sim.Residents)
                if (person.Place == Whereabouts.Street) Assert.That(Math.Min(Math.Abs(person.Location.X - 44 * MathF.Round(person.Location.X / 44)), Math.Abs(person.Location.Z - 53.3f * MathF.Round(person.Location.Z / 53.3f))), Is.GreaterThan(6));
        }
    }

    [Test]
    public void KillingTheKeeperKillsThatPersonAndAnotherTakesOver()
    {
        foreach (bool byAddress in new[] { true, false })
        {
            var sim = Open();
            int keeper = sim.KeeperOf(Tailor);
            string name = sim.Residents[keeper].Name;
            if (byAddress) JobTests.Do(sim, 0, JobKind.Kill, Tailor);
            else Do(sim, 0, JobKind.Kill, keeper);
            Assert.That(sim.Residents[keeper].Life, Is.EqualTo(Life.Dead));
            Assert.That(sim.Marks[Tailor].State, Is.EqualTo(KeeperState.Dead));
            Assert.That(sim.CasualtyOf(Aim.Resident, keeper), Is.GreaterThanOrEqualTo(0), "the body waits for the ambulance");
            Assert.That(sim.CivilianDeaths, Is.EqualTo(1));
            Assert.That(sim.CheckResident(1, JobKind.Talk, keeper), Is.EqualTo(Obstacle.NobodyThere));
            Assert.That(Until(sim, () => sim.KeeperOf(Tailor) != keeper, 200));
            int heir = sim.KeeperOf(Tailor);
            Assert.That(sim.Marks[Tailor].Keeper, Is.EqualTo(sim.Residents[heir].Name).And.Not.EqualTo(name));
            Assert.That(sim.WasKeeper(keeper));
            Assert.That(Until(sim, () => sim.Check(1, JobKind.Threaten, Tailor) == Obstacle.None, 200), "the heir opens the shop");
            Until(sim, () => false, 200);
            Assert.That(sim.Residents[keeper].Life, Is.EqualTo(Life.Dead));
            Assert.That(sim.Residents[keeper].Name, Is.EqualTo(name));
        }
    }

    [Test]
    public void KidnappedKeeperIsTheSamePersonAndComesHome()
    {
        var sim = Open();
        int keeper = sim.KeeperOf(Tailor);
        JobTests.Do(sim, 0, JobKind.Kidnap, Tailor);
        Assert.That(sim.Residents[keeper].Place, Is.EqualTo(Whereabouts.Led));
        Assert.That(sim.Check(1, JobKind.Torture, Tailor), Is.EqualTo(Obstacle.NeedsCaptive), "still on the way");
        Assert.That(Until(sim, () => sim.Residents[keeper].Place == Whereabouts.Cellar, 60));
        Assert.That(sim.Check(1, JobKind.Torture, Tailor), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => sim.Marks[Tailor].State != KeeperState.Held, 200));
        Assert.That(sim.KeeperOf(Tailor), Is.EqualTo(keeper));
        Assert.That(sim.Residents[keeper].Place, Is.EqualTo(Whereabouts.Indoors));
        Assert.That(sim.Residents[keeper].Location.Distance(sim.Marks[Tailor].Door), Is.LessThan(.1f));
    }

    [Test]
    public void KidnappedPasserByBringsASmallRansom()
    {
        var sim = Open();
        int person = Stroller(sim);
        string name = sim.Residents[person].Name;
        Do(sim, 0, JobKind.Kidnap, person);
        Assert.That(sim.Residents[person].Life, Is.EqualTo(Life.Held));
        Assert.That(sim.CheckResident(1, JobKind.Kill, person), Is.EqualTo(Obstacle.NobodyThere));
        Assert.That(Until(sim, () => sim.Residents[person].Place == Whereabouts.Cellar, 120));
        int dirty = sim.Families[0].Dirty;
        Assert.That(Until(sim, () => sim.Residents[person].Life != Life.Held, 200));
        Assert.That(sim.Families[0].Dirty - dirty, Is.EqualTo(60));
        Assert.That(sim.Residents[person].Name, Is.EqualTo(name));
        Assert.That(sim.Residents[person].Place, Is.EqualTo(Whereabouts.Indoors));
    }

    [Test]
    public void SoldierReachesPeopleOnTheStreetAndBehindTheirDoors()
    {
        var sim = Open(seconds: 3000);
        int reached = 0;
        for (int i = 0; i < 40; i++)
        {
            int person = sim.Marks.Length + i * 7;
            if (sim.CheckResident(1, JobKind.Threaten, person) != Obstacle.None) continue;
            Do(sim, 1, JobKind.Threaten, person, 240);
            Assert.That(Last(sim).Aim, Is.EqualTo(Aim.Resident));
            Assert.That(Last(sim).Who, Is.EqualTo(person));
            Assert.That(Last(sim).Words, Is.Not.Empty);
            reached++;
        }
        Assert.That(reached, Is.GreaterThan(30));
    }

    [Test]
    public void BeatenPersonLimpsHomeAndHeals()
    {
        var sim = Open();
        int person = Stroller(sim);
        Do(sim, 1, JobKind.BeatUp, person);
        Assert.That(sim.Residents[person].Place, Is.EqualTo(Whereabouts.Down));
        Assert.That(sim.Residents[person].Life, Is.EqualTo(Life.Hurt));
        Assert.That(Until(sim, () => sim.Residents[person].Place == Whereabouts.Street, 60), "up again");
        Assert.That(Until(sim, () => sim.Residents[person].Life == Life.Well, 300));
    }

    [Test]
    public void BrokenKneesEndInTheWard()
    {
        var sim = Open();
        int person = Stroller(sim);
        Do(sim, 1, JobKind.BreakKnees, person);
        Assert.That(sim.CasualtyOf(Aim.Resident, person), Is.GreaterThanOrEqualTo(0));
        Assert.That(Until(sim, () => sim.Residents[person].Place == Whereabouts.Ward, 200), "the ambulance comes");
        Assert.That(Until(sim, () => sim.Residents[person].Place == Whereabouts.Indoors && sim.Residents[person].Life == Life.Well, 400));
    }

    // Commit one crime with a certain witness and let the call go through.
    private static int Witnessed(DistrictSimulation sim, int member = 1)
    {
        JobTests.Do(sim, member, JobKind.BeatUp, Tailor);
        int witness = sim.NextWitness(0, -1);
        Assert.That(witness, Is.GreaterThanOrEqualTo(0));
        return witness;
    }

    [Test]
    public void WitnessTellsThePoliceAndRemembers()
    {
        var sim = Open(witness: 100, seconds: 3000);
        int normal = sim.BailFor(1), witness = Witnessed(sim);
        Assert.That(sim.Residents[witness].Saw.Kind, Is.EqualTo(JobKind.BeatUp));
        Assert.That(sim.Residents[witness].Saw.Member, Is.EqualTo(1));
        Assert.That(sim.Residents[witness].Saw.Mark, Is.EqualTo(Tailor));
        Assert.That(sim.Residents[witness].Place, Is.EqualTo(Whereabouts.Fleeing));
        Assert.That(sim.News, Does.Contain(sim.Residents[witness].Name).And.Contain(sim.HomeOf(witness)));
        Assert.That(Until(sim, () => sim.Residents[witness].Saw.Told, 90), "the telephone is reached");
        Until(sim, () => false, 1200);
        Assert.That(sim.WitnessesAgainst(0), Is.EqualTo(1), "nobody forgets");
        Assert.That(sim.CasesAgainst(0), Is.EqualTo(1));
        Assert.That(sim.BailFor(1), Is.GreaterThan(normal));
    }

    [Test]
    public void OpenCaseKeepsTheHeatUp()
    {
        int Cooled(bool silence)
        {
            var sim = Open(witness: 100, seconds: 3000);
            int witness = Witnessed(sim);
            Until(sim, () => sim.Residents[witness].Saw.Told, 90);
            if (silence) sim.Residents[witness].Saw = default;
            sim.Families[0].Heat = 60;
            Until(sim, () => false, 80);
            return sim.Families[0].Heat;
        }
        Assert.That(Cooled(false), Is.GreaterThan(Cooled(true)));
    }

    [TestCase(JobKind.Kill), TestCase(JobKind.Bribe), TestCase(JobKind.Threaten)]
    public void TestimonyEndsByDeathMoneyOrFear(JobKind kind)
    {
        var sim = Open(seconds: 3000);
        int person = Stroller(sim);
        sim.Residents[person].Saw = new Testimony { Any = true, Family = 0, Member = 1, Kind = JobKind.BeatUp, Mark = Tailor, Told = true };
        Assert.That(sim.CasesAgainst(0), Is.EqualTo(1));
        Do(sim, 0, kind, person, 200);
        Assert.That(sim.CasesAgainst(0), Is.Zero);
        Assert.That(sim.NextWitness(0, -1), Is.EqualTo(-1));
    }

    [Test]
    public void HushedWitnessForgets()
    {
        var sim = Open(witness: 100);
        int witness = Witnessed(sim);
        Assert.That(sim.Intercept(1, Tailor));
        Assert.That(Until(sim, () => sim.Witnesses[Tailor].State == WitnessState.Free, 90));
        if (!sim.Residents[witness].Saw.Told) Assert.That(sim.WitnessesAgainst(0), Is.Zero);
    }

    [Test]
    public void KilledWitnessNeverReachesTheTelephone()
    {
        var sim = Open(witness: 100);
        int witness = Witnessed(sim);
        sim.Crew[0].Location = sim.Residents[witness].Location;
        Do(sim, 0, JobKind.Kill, witness);
        Assert.That(sim.Residents[witness].Life, Is.EqualTo(Life.Dead));
        Assert.That(sim.CasesAgainst(0), Is.Zero);
        int second = sim.NextWitness(0, -1);
        Assert.That(second, Is.GreaterThanOrEqualTo(0).And.Not.EqualTo(witness), "somebody saw that too");
        Assert.That(sim.Residents[second].Saw.Kind, Is.EqualTo(JobKind.Kill));
    }

    [Test]
    public void TalkGivesWordsEverywhere()
    {
        var sim = Open(seconds: 3000);
        int heat = sim.Families[0].Heat;
        for (int i = 0; i < 12; i++)
        {
            JobTests.Do(sim, 1, JobKind.Talk, i % sim.Marks.Length);
            Assert.That(Last(sim).Words, Is.Not.Empty.And.Length.LessThan(70));
            TestContext.Out.WriteLine(Last(sim).Words);
            int person = Stroller(sim);
            Do(sim, 1, JobKind.Talk, person, 200);
            Assert.That(Last(sim).Words, Is.Not.Empty.And.Length.LessThan(70));
            TestContext.Out.WriteLine(Last(sim).Words);
        }
        int rival = Enumerable.Range(5, 10).First(i => sim.CheckPerson(1, JobKind.Talk, i) == Obstacle.None);
        Assert.That(sim.StartJobOn(1, JobKind.Talk, rival), Is.EqualTo(Obstacle.None));
        Assert.That(Until(sim, () => !sim.Tasks[1].Active, 120));
        Assert.That(Last(sim).Words, Is.Not.Empty);
        Assert.That(sim.Foe(1), Is.EqualTo(-1), "talking starts no fight");
        Assert.That(sim.Families[0].Heat, Is.EqualTo(heat));
    }

    [Test]
    public void BlockedJobsSayWhy()
    {
        var sim = Open(guns: 0);
        int person = Stroller(sim);
        Assert.That(sim.CheckResident(0, JobKind.Kill, person), Is.EqualTo(Obstacle.NeedsGun));
        Assert.That(sim.CheckResident(0, JobKind.Torch, person), Is.EqualTo(Obstacle.WrongPlace));
        sim.Families[0].Clean = sim.Families[0].Dirty = 0;
        Assert.That(sim.CheckResident(0, JobKind.Bribe, person), Is.EqualTo(Obstacle.NeedsMoney));
        Assert.That(sim.CheckResident(0, JobKind.Threaten, person), Is.EqualTo(Obstacle.None));
        Assert.That(sim.StartJobOnResident(0, JobKind.BeatUp, sim.KeeperOf(Tailor)), Is.EqualTo(Obstacle.None));
        Assert.That(sim.Tasks[0].Aim, Is.EqualTo(Aim.Address), "a keeper is reached at the counter");
        Assert.That(sim.Tasks[0].Mark, Is.EqualTo(Tailor));
    }

    [Test]
    public void ScaredPeopleRunHome()
    {
        var sim = Open();
        int person = Stroller(sim);
        var at = sim.Residents[person].Location;
        sim.Scare(at, 26);
        sim.Advance(1);
        Assert.That(sim.Residents[person].Location.Distance(at), Is.GreaterThan(1.7f).Or.LessThan(.01f), "running, or halfway over a crossing");
    }

    [Test]
    public void WalkingAllocatesNothing()
    {
        var sim = Open(seconds: 100000);
        sim.Clock.SetSpeed(8);
        for (int i = 0; i < 400; i++) sim.Advance(.1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) sim.Advance(.1);
        long used = GC.GetAllocatedBytesForCurrentThread() - before;
        TestContext.Out.WriteLine(used + " bytes in 16000 ticks");
        Assert.That(used, Is.LessThan(20000), "only sentences for the news");
    }

    [Test]
    public void SameSeedSameCity()
    {
        string Story(uint seed)
        {
            var sim = Open(chance: 60, witness: 50, seed: seed, aggression: 80, seconds: 2000, tune: r => r.SilencePercent = 30);
            for (int i = 0; i < 6000; i++) sim.Advance(1.0 / Frequency);
            return string.Join("|", sim.Residents.Select(r => r.Name + r.Location.X + r.Location.Z + r.Place + r.Life + r.Saw.Any)) + sim.Reported + sim.News;
        }
        Assert.That(Story(7), Is.EqualTo(Story(7)));
        Assert.That(Story(7), Is.Not.EqualTo(Story(8)));
    }

    [Test]
    public void LongWarsKeepTheNeighbourhoodAlive()
    {
        int deaths = 0, minutes = 0, told = 0, longest = 0, jobs = 0;
        var kinds = new int[20];
        for (uint seed = 1; seed <= 12; seed++)
        {
            int speed = new[] { 1, 2, 4, 8 }[seed % 4];
            var sim = Open(chance: 70, witness: 50, guns: 2, seed: seed, aggression: 90, seconds: 2400, tune: r => { r.SilencePercent = 20; r.GossipPercent = 3; r.RunPercent = 45; });
            sim.Clock.SetSpeed(speed);
            var busy = new int[sim.Crew.Length];
            int read = 0;
            while (sim.Result == Outcome.Playing && sim.Clock.Ticks < 23000)
            {
                sim.Advance(.1);
                for (; read < sim.Reported; read++) if (sim.Reports[read % 16].Aim == Aim.Resident) kinds[(int)sim.Reports[read % 16].Kind]++; else jobs++;
                for (int i = 0; i < sim.Crew.Length; i++)
                {
                    busy[i] = sim.Tasks[i].Active && sim.Tasks[i].Aim == Aim.Resident ? busy[i] + speed : 0;
                    longest = Math.Max(longest, busy[i]);
                }
            }
            Assert.That(sim.Residents.All(r => r.Fear is >= 0 and <= 100 && r.Health is >= 0 and <= 100 && !float.IsNaN(r.Location.X)));
            Assert.That(sim.Residents.Count(r => r.Life == Life.Held), Is.LessThan(6), "captives come home");
            Assert.That(sim.Residents.Count(r => r.Life == Life.Dead), Is.EqualTo(sim.CivilianDeaths));
            deaths += sim.CivilianDeaths;
            minutes += (int)(sim.Clock.Ticks / Frequency / 60);
            told += sim.CasesAgainst(0) + sim.CasesAgainst(1) + sim.CasesAgainst(2);
        }
        int before = 0;
        for (uint seed = 1; seed <= 12; seed++)
        {
            var sim = JobTests.Open(70, 50, 2, 2000, true, 90, 2400, seed);
            while (sim.Result == Outcome.Playing && sim.Clock.Ticks < 23000) sim.Advance(.1);
            before += sim.Reported;
        }
        TestContext.Out.WriteLine(before + " jobs in the same wars without civilians");
        TestContext.Out.WriteLine(deaths + " civilian deaths in " + minutes + " minutes of 12 wars, " + told + " open cases at the end, on civilians: " + string.Join(", ", kinds.Select((n, k) => (JobKind)k + " " + n).Where(t => !t.EndsWith(" 0"))) + ", other jobs " + jobs + ", longest hunt " + longest / Frequency + " s");
        Assert.That(deaths, Is.LessThan(minutes / 10 + 1), "the street is no slaughterhouse");
        Assert.That(longest, Is.LessThan(400 * Frequency), "nobody hunts for ever");
    }
}
