using System;

namespace MafiaSim.Core
{
    /// <summary>Every job a soldier can be given. The order matches the job catalog.</summary>
    public enum JobKind
    {
        Threaten, BeatUp, Vandalize, Extort, Bribe,
        Raid, BreakKnees, Kidnap,
        Kill, Bomb, Torch, Torture,
        BuyGun, BuyBomb, BuyPetrol, RobArmoury
    }

    /// <summary>How dangerous a job is. Supply jobs obtain equipment.</summary>
    public enum JobTier { Basic, Serious, Extreme, Supply }
    /// <summary>The trait that helps with a job.</summary>
    public enum Skill { Muscle, Charm, Nerve }
    /// <summary>What kind of address a job is aimed at.</summary>
    public enum MarkKind { Business, Shop, Smuggler }
    /// <summary>Condition of the person who runs an address.</summary>
    public enum KeeperState { Fine, Hurt, Held, Dead }

    /// <summary>Why a job cannot start. The interface turns this into a sentence.</summary>
    public enum Obstacle
    {
        None, Unavailable, WrongPlace, OwnBusiness, Truce, NobodyThere, Closed, AlreadyPays, NotAfraid, NeedsCaptive,
        NeedsGun, NeedsBomb, NeedsPetrol, NeedsMoney, SoldOut, HoldingFire, Contested, SomebodyElse
    }

    /// <summary>Tuning of one job. Times are in ticks and chances in percent.</summary>
    public readonly struct JobDef
    {
        public readonly JobTier Tier;
        public readonly Skill Skill;
        public readonly int Ticks, Chance, Heat, Witness, Fear, Price, Payout, CloseTicks, Respect, Tension;
        public readonly bool Gun, Bomb, Petrol;

        /// <summary>Defines one job.</summary>
        public JobDef(JobTier tier, Skill skill, int ticks, int chance, int heat, int witness, int fear, int price = 0, int payout = 0,
            int closeTicks = 0, int respect = 0, int tension = 0, bool gun = false, bool bomb = false, bool petrol = false)
        {
            if (ticks < 1 || chance < 0 || heat < 0 || witness < 0 || price < 0 || payout < 0 || closeTicks < 0)
                throw new ArgumentOutOfRangeException(nameof(ticks), "Invalid job. Check the job catalog.");
            Tier = tier; Skill = skill; Ticks = ticks; Chance = chance; Heat = heat; Witness = witness; Fear = fear; Price = price; Payout = payout;
            CloseTicks = closeTicks; Respect = respect; Tension = tension; Gun = gun; Bomb = bomb; Petrol = petrol;
        }
    }

    /// <summary>An independent address: a shop that can pay protection, or the smuggler's back room.</summary>
    public readonly struct ShopDef
    {
        public readonly MarkKind Kind;
        public readonly string Name, Keeper;
        public readonly Point Door;
        /// <summary>Fear the keeper can take before giving in, 0 to 100.</summary>
        public readonly int Nerve;
        /// <summary>Protection money paid on every collection day.</summary>
        public readonly int Fee;

        /// <summary>Defines one independent address.</summary>
        public ShopDef(MarkKind kind, string name, string keeper, Point door, int nerve, int fee)
        {
            Kind = kind; Name = name; Keeper = keeper; Door = door; Nerve = nerve; Fee = fee;
        }
    }

    /// <summary>Values of the underworld, shared by every family.</summary>
    public sealed class JobRules
    {
        /// <summary>One entry per <see cref="JobKind"/>, in the same order.</summary>
        public JobDef[] Jobs;
        /// <summary>Independent addresses.</summary>
        public ShopDef[] Shops;
        /// <summary>Managers of the district businesses, in site order.</summary>
        public string[] Managers;
        /// <summary>Weapons per family at the start.</summary>
        public int[] StartingGuns;
        /// <summary>Guns the smuggler has for sale, and the most he ever keeps.</summary>
        public int SmugglerGuns = 3;
        /// <summary>Ticks between two job decisions of a rival family.</summary>
        public int PlanTicks = 180;
        public int RestockTicks = 2400, CollectionCycles = 5, FearDecay = 1, RansomTicks = 500, MournTicks = 1400, HealTicks = 600, FuseTicks = 100,
            BribeTicks = 2400, ManagerNerve = 55, ManagerFee = 16, SkillPercent = 4, HelperPercent = 12, GuardPercent = 18, WoundDamage = 35, BlastDamage = 70;
        public float BlastRadius = 7;
        public uint Seed = 1931;

        /// <summary>Reject a catalog that could stall the simulation.</summary>
        public void Validate()
        {
            if (Jobs == null || Jobs.Length != Enum.GetValues(typeof(JobKind)).Length || Shops == null || StartingGuns == null || StartingGuns.Length != 3 ||
                RestockTicks < 1 || PlanTicks < 1 || CollectionCycles < 1 || RansomTicks < 1 || MournTicks < 1 || HealTicks < 1 || FuseTicks < 1 || SmugglerGuns < 0)
                throw new ArgumentException("Invalid underworld rules. Check the job catalog.");
        }
    }

    /// <summary>Equipment a family has in store. Guns in a soldier's hands are not counted here.</summary>
    public struct Armoury
    {
        public int Guns, Bombs, Petrol;
    }

    /// <summary>One address that jobs can be aimed at. The first marks are the district businesses, in site order.</summary>
    public struct Mark
    {
        public MarkKind Kind;
        public string Name, Keeper;
        public Point Door;
        public KeeperState State;
        /// <summary>Family that receives protection money, or -1.</summary>
        public int Protector;
        /// <summary>Family that holds the keeper captive, or -1.</summary>
        public int Holder;
        /// <summary>Family whose bomb is ticking here, or -1.</summary>
        public int Bomber;
        public int Nerve, Fee, BackTick, ClosedUntil, BurningUntil, QuietUntil, FuseTick, Stock;
    }

    /// <summary>A soldier's current job.</summary>
    public struct JobTask
    {
        public bool Active;
        public JobKind Kind;
        public int Mark, Started, Ends;
    }

    /// <summary>Result of a finished job, kept for the street view.</summary>
    public struct JobReport
    {
        public JobKind Kind;
        public int Mark, Member, Tick;
        public bool Success;
    }
}
