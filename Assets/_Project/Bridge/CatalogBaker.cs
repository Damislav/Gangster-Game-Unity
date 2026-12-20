using MafiaSim.Core;
using Rossi.Data;

namespace Rossi.Bridge
{
    /// <summary>Builds simulation records without sharing any Unity objects with the engine-free assembly.</summary>
    public static class CatalogBaker
    {
        /// <summary>Reads all values once. Scene objects are never accessed by the simulation tick.</summary>
        /// <param name="config">Scenario values from the Inspector.</param>
        /// <param name="fronts">Businesses in stable site order.</param>
        /// <param name="shops">Independent shops. They join the district only when the charter has an underworld catalog.</param>
        /// <param name="phones">Street telephones. Without any, the scenario runs without witnesses and ambulances.</param>
        public static DistrictSimulation Open(GameConfigSO config, Front[] fronts, UnityEngine.Transform[] phones = null, ShopFront[] shops = null)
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
                var start = sites[home].Door;
                people[i] = new CharacterRecord
                {
                    Name=person.name, Nickname=person.nickname, Role=person.role, Traits=person.traits,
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
                    Tribute=config.tribute,Gift=config.gift
                },
                Names=new[]{"Rossi",config.stillFamily,config.diningFamily},
                Aggression=new[]{0,config.stillAggression,config.diningAggression},
                Duration=config.takeoverSeconds*frequency,Recovery=config.recoverySeconds*frequency,
                Fee=config.takeoverFee,Heat=config.takeoverHeat,Required=config.territoryGoal
            });
            if (phones is { Length: > 0 }) simulation.EnableEmergency(Services(config, phones));
            if (config.underworld && shops is { Length: > 0 }) simulation.EnableJobs(Underworld(config, shops));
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
                Shops = System.Array.ConvertAll(shops, s => new ShopDef(s.shop.kind, s.shop.shopName, s.shop.keeper, new Point(s.door.position.x, s.door.position.z), s.shop.nerve, s.shop.fee)),
                CollectionCycles = book.collectionCycles, FearDecay = book.fearDecay, ManagerNerve = book.managerNerve, ManagerFee = book.managerFee,
                RansomTicks = Ticks(book.ransomSeconds), HealTicks = Ticks(book.healSeconds), MournTicks = Ticks(book.mournSeconds), BribeTicks = Ticks(book.bribeSeconds),
                FuseTicks = Ticks(book.fuseSeconds), BlastRadius = book.blastRadius, BlastDamage = book.blastDamage, SkillPercent = book.skillPercent,
                HelperPercent = book.helperPercent, GuardPercent = book.guardPercent, WoundDamage = book.woundDamage, Seed = (uint)UnityEngine.Random.Range(1, int.MaxValue)
            };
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
