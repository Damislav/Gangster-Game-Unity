using System;

namespace MafiaSim.Core
{
    /// <summary>Stable catalog identities for Little Italy.</summary>
    public enum Site { Compound, Grocery, Distillery, Speakeasy, Warehouse, Precinct, Hospital, Restaurant }
    /// <summary>Freight carried by delivery vehicles.</summary>
    public enum Goods { None, Provisions, Grain, Liquor }
    /// <summary>Orders are issued by both human and computer players.</summary>
    public enum Order { Move, Guard, Collect, Operate, Takeover, Job }
    /// <summary>How a soldier responds to a threat.</summary>
    public enum Stance { Defensive, Aggressive, HoldFire }
    /// <summary>Member's availability to receive new orders.</summary>
    public enum Condition { Active, Booked, Recovering, Held }
    /// <summary>Available relationships with a police official.</summary>
    public enum Corruption { Hostile, Neutral, Bribed, Intimidated, Owned }
    /// <summary>Stages of a neighborhood police response.</summary>
    public enum Response { Quiet, Witness, Reported, Dispatched }
    /// <summary>How a job ended.</summary>
    public enum Outcome { Playing, Established, Seized, Deadline, Outmaneuvered }

    /// <summary>Street coordinates in metres, independent of Unity vectors.</summary>
    public readonly struct Point
    {
        public readonly float X, Z;
        /// <summary>Creates a street location.</summary>
        public Point(float x, float z) { X = x; Z = z; }

        /// <summary>Euclidean distance between two street points.</summary>
        public float Distance(Point end)
        {
            float dx = end.X - X, dz = end.Z - Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Advance no farther than the destination.</summary>
        public Point Travel(Point end, float metres)
        {
            float length = Distance(end);
            if (length <= metres) return end;
            float fraction = metres / length;
            return new Point(X + (end.X - X) * fraction, Z + (end.Z - Z) * fraction);
        }
    }

    /// <summary>Immutable definition baked from a building catalog entry.</summary>
    public readonly struct BuildingArchetypeDef
    {
        public readonly Site Kind;
        public readonly Point Door;
        public readonly Goods Input, Output;
        public readonly int StockLimit, Sale, Production, Suspicion, WashLimit;
        public readonly string Name;
        /// <summary>Defines one recipe and the public entrance of a hand-authored site.</summary>
        public BuildingArchetypeDef(Site kind, string name, Point door, Goods input, Goods output,
            int stockLimit, int sale, int production, int suspicion, int washLimit)
        {
            if (stockLimit < 1 || sale < 0 || production < 0 || suspicion < 0 || washLimit < 0)
                throw new ArgumentOutOfRangeException(nameof(stockLimit));
            Kind = kind; Name = name; Door = door; Input = input; Output = output;
            StockLimit = stockLimit; Sale = sale; Production = production;
            Suspicion = suspicion; WashLimit = washLimit;
        }
    }

    /// <summary>Mutable site balances. Till is always uncollected cash.</summary>
    public struct BuildingInstance
    {
        public int Owner, InputStock, OutputStock, Till, Sales, Staff, Protection;
    }

    /// <summary>Single source of a crew member's identity, order, health and family links.</summary>
    public struct CharacterRecord
    {
        public string Name, Nickname, Role, Traits, Abilities;
        public int Family, BirthYear, Generation, Home, Health, Loyalty, Arrests, Destination;
        /// <summary>Job skills from 1 to 10: violence, persuasion and cool blood.</summary>
        public int Muscle, Charm, Nerve;
        public int[] ParentIds;
        public Point Location, Goal;
        public Order Order;
        public Stance Stance;
        public Condition Condition;
        public int ReleaseTick;
        public float Pace;
        public bool Travelling;
    }

    /// <summary>One registered freight trip. Empty cargo means the truck is returning.</summary>
    public struct Shipment
    {
        public int Source, Destination, Load, Trips;
        public Point Location, LoadingBay;
        public Goods Cargo;
        /// <summary>Goods aboard as a number in <see cref="EconomyRules.Goods"/>, or -1. Only with a goods economy. Then Load counts the units, and Source and Destination are addresses.</summary>
        public int Good;
        /// <summary>Tick until which the truck is stopped by an ambush.</summary>
        public int HaltTick;
    }

    /// <summary>One district ledger per family.</summary>
    public struct FamilyLedger
    {
        public int Clean, Dirty, Respect, Turf, Heat, Washed, Confiscated, CompoundTier;
        public int DeadlineTick;
        public Response Police;
        public Corruption Captain;
    }

    /// <summary>Values baked at scenario creation. Times are in simulation ticks.</summary>
    public sealed class Rules
    {
        public int Frequency, Cycle, WashPercent, HeatDecay, RaidHeat, ReportTicks, DispatchTicks,
            RaidTicks, SentenceTicks, BribeCost, BribeReduction, Bail, Goal, Deadline, TruckCapacity;
        public float TruckSpeed;
        /// <summary>Reject invalid economy parameters before simulation starts.</summary>
        public void Validate()
        {
            if (Frequency < 1 || Cycle < 1 || WashPercent < 1 || WashPercent > 100 || HeatDecay < 0 ||
                RaidHeat < 1 || RaidHeat > 100 || ReportTicks < 1 || DispatchTicks < 1 || RaidTicks < 1 ||
                SentenceTicks < 1 || BribeCost < 1 || BribeReduction < 1 || Bail < 1 || Goal < 1 ||
                Deadline < 1 || TruckCapacity < 1 || !(TruckSpeed > 0) || float.IsInfinity(TruckSpeed))
                throw new ArgumentException("Invalid district rule. Check the scenario catalog.");
        }
    }
}
