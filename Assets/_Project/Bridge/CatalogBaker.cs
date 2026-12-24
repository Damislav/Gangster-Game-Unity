using MafiaSim.Core;
using Rossi.Data;

namespace Rossi.Bridge
{
    /// <summary>Builds simulation records without sharing any Unity objects with the engine-free assembly.</summary>
    public static partial class CatalogBaker
    {
        /// <summary>Reads all values once. Scene objects are never accessed by the simulation tick.</summary>
        /// <param name="config">Scenario values from the Inspector.</param>
        /// <param name="fronts">Businesses in stable site order.</param>
        /// <param name="shops">Independent shops. They join the district only when the charter has an underworld catalog.</param>
        /// <param name="phones">Street telephones. Without any, the scenario runs without witnesses and ambulances.</param>
        /// <param name="houses">Building footprints in street metres. Named tenants live in them. Without any there are no civilians to aim at.</param>
        public static DistrictSimulation Open(GameConfigSO config, Front[] fronts, UnityEngine.Transform[] phones = null, ShopFront[] shops = null, UnityEngine.Rect[] houses = null)
        {
            int frequency = config.frequency;
            var rules = new Rules
            {
                Frequency = frequency, Deadline = config.deadline*frequency, Goal = config.target,
                Cycle = config.cycle*frequency, WashPercent = config.washPercent,
                TruckCapacity = config.truckCapacity, TruckSpeed = config.truckSpeed,
                HeatDecay = config.decay, RaidHeat = config.threshold, ReportTicks = config.witness*frequency,
                DispatchTicks = config.dispatch*frequency, RaidTicks = config.raid*frequency,
                SentenceTicks = config.sentence*frequency, Bail = config.bail, BribeCost = config.bribe,
                BribeReduction = config.bribeEffect
            };
            var sites = new BuildingArchetypeDef[fronts.Length];
            int home = -1;
            for (int i=0; i<fronts.Length; i++)
            {
                var asset = fronts[i].recipe;
                var position = fronts[i].door.position;
                if (asset.kind == Site.Compound) home = i;
                sites[i] = new BuildingArchetypeDef(asset.kind,asset.businessName,new Point(position.x,position.z),
                    asset.consumes,asset.produces,asset.capacity,asset.revenue,asset.units,asset.suspicion,asset.washLimit);
            }
            if (home < 0) throw new System.InvalidOperationException("The city needs a Rossi compound.");
            var people = new CharacterRecord[config.crew.Length*3];
            for (int i=0; i<people.Length; i++)
            {
                var person = config.crew[i%config.crew.Length];
                // Rivals share the skills of our crew but not the names, or nobody would know who is shooting at whom.
                int rival = i - config.crew.Length;
                string name = rival >= 0 && rival < config.rivals.Length ? config.rivals[rival] : person.name;
                string nickname = name == person.name ? person.nickname : name.Split(' ')[0];
                var start = sites[home].Door;
                people[i] = new CharacterRecord
                {
                    Name=name, Nickname=nickname, Role=person.role, Traits=person.traits,
                    Abilities=person.abilities, BirthYear=person.born, Loyalty=person.loyalty, Health=person.health,
                    Muscle=Skill(person.muscle), Charm=Skill(person.charm), Nerve=Skill(person.nerve), Pace=person.pace, Location=new Point(start.X,start.Z+(i-config.crew.Length*.5f)*1.12f),
                    Home=home, Destination=-1, Order=Order.Move, ParentIds=System.Array.Empty<int>()
                };
            }
            var simulation = new DistrictSimulation(rules,sites,people,config.startingCash);
            simulation.EnableWar(new WarRules {
                Tactics=new TacticalRules {
                    Interval=UnityEngine.Mathf.Max(1,UnityEngine.Mathf.RoundToInt(frequency*config.shotSeconds)),
                    Velocity=config.muzzleVelocity,Dispersion=config.dispersion,
                    Damage=config.shotDamage,CoverPercent=config.coverReduction,PeaceTicks=config.peaceSeconds*frequency,
                    Tribute=config.tribute,Gift=config.gift,
                    MoveTicks=UnityEngine.Mathf.RoundToInt(config.moveSeconds*frequency),BurstShots=config.burstShots,
                    DashPace=config.dashPace,AdvancePace=config.advancePace,HurtPercent=config.hurtPercent,
                    PunchTicks=UnityEngine.Mathf.Max(1,UnityEngine.Mathf.RoundToInt(config.punchSeconds*frequency)),PunchDamage=config.punchDamage,PunchReach=config.punchReach
                },
                Names=new[]{"Rossi",config.stillFamily,config.diningFamily},
                Aggression=new[]{0,config.stillAggression,config.diningAggression},
                Duration=config.takeoverSeconds*frequency,Recovery=config.recoverySeconds*frequency,
                Fee=config.takeoverFee,Heat=config.takeoverHeat,Required=config.territoryGoal
            });
            if (phones is { Length: > 0 }) simulation.EnableEmergency(Services(config, phones));
            if (config.underworld && shops is { Length: > 0 }) simulation.EnableJobs(Underworld(config, shops));
            if (simulation.Jobs != null && houses is { Length: > 0 }) simulation.EnableResidents(Neighbours(config, sites, houses));
            if (config.economy && simulation.Jobs != null) simulation.EnableEconomy(Goods(config, fronts, shops));
            // The first prototype scene has no shops and no street grid, so nobody could drive there.
            if (config.garage && simulation.Jobs != null) simulation.EnableCars(Garage(config));
            simulation.Clock.SetSpeed(config.initialSpeed);
            return simulation;
        }

        // Profiles saved before skills existed hold zero, which means average.
        private static int Skill(int value) => value < 1 ? 5 : value;

        private static JobRules Underworld(GameConfigSO config, ShopFront[] shops)
        {
            var book = config.underworld;
            int Ticks(float seconds) => UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(seconds * config.frequency));
            var jobs = new JobDef[book.jobs.Length];
            foreach (var job in book.jobs)
                jobs[(int)job.kind] = new JobDef(job.tier, job.skill, Ticks(job.seconds), job.chance, job.heat, job.witness, job.fear, job.price, job.payout,
                    job.closedSeconds > 0 ? Ticks(job.closedSeconds) : 0, job.respect, job.tension, job.needsGun, job.needsBomb, job.needsPetrol);
            return new JobRules
            {
                Jobs = jobs, Managers = book.managers, StartingGuns = book.startingGuns, SmugglerGuns = book.smugglerGuns, RestockTicks = Ticks(book.restockSeconds), PlanTicks = Ticks(book.rivalSeconds),
                Shops = System.Array.ConvertAll(shops, s => new ShopDef(s.shop.kind, s.shop.shopName, string.IsNullOrEmpty(s.shop.trade) ? s.shop.keeper : s.shop.keeper + ", " + s.shop.trade, new Point(s.door.position.x, s.door.position.z), s.shop.nerve, s.shop.fee, s.shop.protector)),
                CollectionCycles = book.collectionCycles, FearDecay = book.fearDecay, ManagerNerve = book.managerNerve, ManagerFee = book.managerFee,
                RansomTicks = Ticks(book.ransomSeconds), HealTicks = Ticks(book.healSeconds), MournTicks = Ticks(book.mournSeconds), BribeTicks = Ticks(book.bribeSeconds),
                FuseTicks = Ticks(book.fuseSeconds), BlastRadius = book.blastRadius, BlastDamage = book.blastDamage, SkillPercent = book.skillPercent,
                PersonRansom = book.personRansom, GrudgeTicks = Ticks(book.grudgeSeconds), KneeTicks = Ticks(book.kneeSeconds), SurpriseTicks = Ticks(book.surpriseSeconds),
                SurrenderPercent = book.surrenderPercent, BeatenHealth = book.beatenHealth, RetreatPercent = book.retreatPercent, RallyReach = book.rallyReach,
                GunReach = book.gunReach, AmbushReach = book.ambushReach, CargoValue = book.cargoValue, CargoGunPercent = book.cargoGunPercent,
                HelperPercent = book.helperPercent, GuardPercent = book.guardPercent, WoundDamage = book.woundDamage, Seed = (uint)UnityEngine.Random.Range(1, int.MaxValue)
            };
        }

        // Names, houses and habits of the civilians. Without an asset the defaults of the class are used.
        private static NeighbourRules Neighbours(GameConfigSO config, BuildingArchetypeDef[] sites, UnityEngine.Rect[] houses)
        {
            var book = config.neighbourhood ? config.neighbourhood : UnityEngine.ScriptableObject.CreateInstance<NeighbourhoodSO>();
            int Ticks(float seconds) => UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(seconds * config.frequency));
            var rules = new NeighbourRules
            {
                Lots = System.Array.ConvertAll(houses, h => new Lot(h.center.x, h.center.y, h.width, h.height)), Businesses = System.Array.ConvertAll(sites, s => s.Door),
                Women = book.women, Men = book.men, Surnames = book.surnames, WomenTrades = book.womenTrades, MenTrades = book.menTrades,
                Staff = System.Array.ConvertAll(book.staff, s => new StaffDef(System.Array.FindIndex(sites, b => b.Kind == s.site), s.trade)),
                Year = book.year, OldestBirth = book.oldestBirth, YoungestBirth = book.youngestBirth, MinTenants = book.tenants.x, MaxTenants = book.tenants.y,
                Avenues = book.avenues, Crosses = book.crossStreets, AvenueZero = book.avenues.Length / 2, CrossZero = book.crossStreets.Length / 2,
                PitchX = book.grid.x, PitchZ = book.grid.y, SmallestFront = book.smallestFront, WalkLine = book.walkLine, Bodies = book.bodies, CentralPercent = book.centralPercent,
                MinPace = book.pace.x, MaxPace = book.pace.y, Flight = book.flight, Limp = book.limp, CrossPercent = book.crossPercent,
                MinStroll = Ticks(book.strollSeconds.x), MaxStroll = Ticks(book.strollSeconds.y), RestTicks = Ticks(book.restSeconds), PanicTicks = Ticks(book.panicSeconds),
                Hearing = book.hearing, Eyesight = book.eyesight, BeatingDamage = book.beatingDamage, DownTicks = Ticks(book.downSeconds), HealTicks = Ticks(book.healSeconds),
                WardTicks = Ticks(book.wardSeconds), Ransom = book.ransom, RansomTicks = Ticks(book.ransomSeconds), RunPercent = book.runPercent, SwingPercent = book.swingPercent,
                SwingDamage = book.swingDamage, TalkReach = book.reach.x, FistReach = book.reach.y, GrabReach = book.reach.z, ShotReach = book.reach.w, KnockTicks = Ticks(book.knockSeconds),
                StartFear = book.startFear, BlindFear = book.blindFear, MurderFear = book.murderFear, GossipPercent = book.gossipPercent, RumourTicks = Ticks(book.rumourSeconds),
                HeatPercent = book.heatPercent, SentencePercent = book.sentencePercent, BailPercent = book.bailPercent, MostCases = book.mostCases,
                SilencePercent = book.silencePercent, SilenceKillPercent = book.silenceKillPercent, Seed = (uint)UnityEngine.Random.Range(1, int.MaxValue)
            };
            // The editor opens the city outside play mode as well, where only an immediate destroy is allowed.
            if (!config.neighbourhood) UnityEngine.Object.DestroyImmediate(book);
            return rules;
        }

        private static EmergencyRules Services(GameConfigSO config, UnityEngine.Transform[] phones)
        {
            int Ticks(float seconds) => UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(seconds * config.frequency));
            return new EmergencyRules
            {
                Phones = System.Array.ConvertAll(phones, p => new Point(p.position.x, p.position.z)), Recruits = config.recruits,
                Tiers = System.Array.ConvertAll(config.compound, c => new CompoundTier(c.cost, c.recoveryPercent, c.extraDecay)),
                CallTicks = Ticks(config.callSeconds), BleedTicks = Ticks(config.bleedSeconds), StretcherTicks = Ticks(config.stretcherSeconds),
                ArrestTicks = Ticks(config.arrestSeconds), RecruitTicks = Ticks(config.recruitSeconds), HushMoney = config.hushMoney, HushHeat = config.hushHeat,
                ReportHeat = config.reportHeat, WitnessPace = config.witnessPace, PatrolSpeed = config.patrolSpeed, AmbulanceSpeed = config.ambulanceSpeed,
                HushReach = config.hushReach, PhoneSafety = config.phoneSafety
            };
        }
    }
}
