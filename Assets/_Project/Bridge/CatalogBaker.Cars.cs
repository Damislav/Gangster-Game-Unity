using System;
using MafiaSim.Core;
using Rossi.Data;

namespace Rossi.Bridge
{
    public static partial class CatalogBaker
    {
        // Models and the cars every family owns at the start.
        private static CarRules Garage(GameConfigSO config)
        {
            var book = config.garage;
            int Ticks(float seconds) => UnityEngine.Mathf.Max(1, UnityEngine.Mathf.RoundToInt(seconds * config.frequency));
            return new CarRules
            {
                Models = Array.ConvertAll(book.models, c => new CarDef(c.carName, c.price, c.seats, c.health, c.speed, c.pull, c.brake, c.grip, c.flight)),
                Starting = book.starting == null ? null : Array.ConvertAll(book.starting, fleet => Models(book, fleet)),
                Most = book.most, BoardTicks = Ticks(book.boardSeconds), LeaveTicks = Ticks(book.leaveSeconds), HurryTicks = Ticks(book.hurrySeconds),
                WalkLimit = book.walkLimit, JoinReach = book.joinReach, WaitTicks = Ticks(book.waitSeconds),
                FleeTicks = Ticks(book.fleeSeconds), CalmTicks = Ticks(book.calmSeconds), Nerves = book.nerves,
                HitPercent = book.hitPercent, SpeedPercent = book.speedPercent, ShotPercent = book.shotPercent, WoundPercent = book.woundPercent, ReturnPercent = book.returnPercent,
                PostReach = book.postReach, PostRest = UnityEngine.Mathf.RoundToInt(book.postSeconds * config.frequency), ChasePercent = book.chasePercent,
                LimpPercent = book.limpPercent, LimpSpeed = book.limpSpeed, BurnTicks = Ticks(book.burnSeconds), WreckTicks = Ticks(book.wreckSeconds),
                BlastRadius = book.blastRadius, BlastDamage = book.blastDamage, BlastHeat = book.blastHeat,
                RepairPrice = book.repairPrice, HomeRepairTicks = Ticks(book.homeRepairSeconds), HomeReach = book.homeReach, StrandTicks = Ticks(book.strandSeconds),
                RivalTicks = Ticks(book.rivalSeconds), RivalReserve = book.rivalReserve
            };
        }

        // The simulation knows models by their number in the garage. A car that is not for sale there cannot be owned either.
        private static int[] Models(GarageSO book, GarageSO.Fleet fleet)
        {
            if (fleet.cars == null) return Array.Empty<int>();
            return Array.FindAll(Array.ConvertAll(fleet.cars, car => Array.IndexOf(book.models, car)), model => model >= 0);
        }
    }
}
