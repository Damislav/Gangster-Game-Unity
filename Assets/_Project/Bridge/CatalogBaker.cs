using MafiaSim.Core;
using Rossi.Data;

namespace Rossi.Bridge
{
    /// <summary>Builds simulation records without sharing any Unity objects with the engine-free assembly.</summary>
    public static class CatalogBaker
    {
        /// <summary>Reads all values once. Scene objects are never accessed by the simulation tick.</summary>
        public static DistrictSimulation Open(GameConfigSO config, Front[] fronts)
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
                    Pace=person.pace, Location=new Point(start.X,start.Z+(i-config.crew.Length*.5f)*1.12f),
                    Home=home, Destination=-1, Order=Order.Move, ParentIds=System.Array.Empty<int>()
                };
            }
            var simulation = new DistrictSimulation(rules,sites,people,config.startingCash);
            simulation.EnableWar(new WarRules {
                Names=new[]{"Rossi",config.stillFamily,config.diningFamily},
                Aggression=new[]{0,config.stillAggression,config.diningAggression},
                Duration=config.takeoverSeconds*frequency,Recovery=config.recoverySeconds*frequency,
                Fee=config.takeoverFee,Heat=config.takeoverHeat,Required=config.territoryGoal
            });
            simulation.Clock.SetSpeed(config.initialSpeed);
            return simulation;
        }
    }
}
