using System;

namespace MafiaSim.Core
{
    /// <summary>What a civilian who heard gunfire is doing.</summary>
    public enum WitnessState { Free, Running, Calling, Silenced, Reported }
    /// <summary>Stage of one street service trip.</summary>
    public enum CallState { Idle, Responding, Working, Returning }
    /// <summary>Medical stage of a soldier with no health left.</summary>
    public enum Trauma { None, Bleeding, Aboard, Ward, Dead }

    /// <summary>One improvement level of a family compound.</summary>
    public readonly struct CompoundTier
    {
        /// <summary>Clean dollars paid for the upgrade.</summary>
        public readonly int Cost;
        /// <summary>Hospital time as a percentage of the base time.</summary>
        public readonly int RecoveryPercent;
        /// <summary>Extra police attention lost per trade cycle.</summary>
        public readonly int ExtraDecay;
        /// <summary>Defines one compound level.</summary>
        public CompoundTier(int cost, int recoveryPercent, int extraDecay)
        {
            Cost = cost; RecoveryPercent = recoveryPercent; ExtraDecay = extraDecay;
        }
    }

    /// <summary>Tuning for witnesses, patrols, ambulances and compounds. Times are in ticks, speeds in metres per second.</summary>
    public sealed class EmergencyRules
    {
        /// <summary>Street telephones a witness can reach.</summary>
        public Point[] Phones;
        /// <summary>Names for soldiers hired after a death.</summary>
        public string[] Recruits;
        /// <summary>Compound levels. Index 0 is the starting level.</summary>
        public CompoundTier[] Tiers;
        public int CallTicks, BleedTicks, StretcherTicks, ArrestTicks, RecruitTicks, HushMoney, ReportHeat, HushHeat;
        public float WitnessPace, PatrolSpeed, AmbulanceSpeed, HushReach;
        /// <summary>Witnesses avoid telephones closer than this to the shooting, in metres.</summary>
        public float PhoneSafety;

        /// <summary>Reject values that could stall a service before the scenario starts.</summary>
        public void Validate()
        {
            if (Phones == null || Phones.Length == 0 || Recruits == null || Recruits.Length == 0 || Tiers == null || Tiers.Length == 0 ||
                CallTicks < 1 || BleedTicks < 1 || StretcherTicks < 1 || ArrestTicks < 1 || RecruitTicks < 1 || HushMoney < 0 || ReportHeat < 0 || HushHeat < 0 ||
                !(WitnessPace > 0) || !(PatrolSpeed > 0) || !(AmbulanceSpeed > 0) || !(HushReach > 0))
                throw new ArgumentException("Invalid emergency rules. Check the scenario catalog.");
        }
    }

    /// <summary>A civilian between hearing the first shot and telephoning the precinct.</summary>
    public struct Witness
    {
        public WitnessState State;
        public Point Location;
        public int Site, Phone, ReadyTick;
        /// <summary>Family seen doing a job, or -1 when the witness only heard a firefight.</summary>
        public int Suspect;
        /// <summary>The civilian who plays this part, or -1 in scenarios without named civilians.</summary>
        public int Resident;
    }

    /// <summary>One patrol car or ambulance with its current task.</summary>
    public struct ServiceCar
    {
        public CallState State;
        public Point Location, Garage;
        /// <summary>Site of a police call, or crew index of a patient. Negative is none.</summary>
        public int Target;
        public int ReadyTick, Trips;
        /// <summary>Family the officers are looking for, or -1.</summary>
        public int Suspect;
    }

    /// <summary>Witness, police and medical response. Every family is subject to the same rules.</summary>
    public sealed partial class DistrictSimulation
    {
        private const float SearchReach = 12;       // metres around an address where officers look for suspects
        private const float Arrived = .05f;         // metres at which a street service counts as arrived

        /// <summary>Emergency tuning, or null in scenarios without street services.</summary>
        public EmergencyRules Emergency { get; private set; }
        /// <summary>One possible witness per address.</summary>
        public Witness[] Witnesses { get; private set; }
        /// <summary>Precinct patrol car.</summary>
        public ServiceCar Patrol;
        /// <summary>St. Agnes ambulance.</summary>
        public ServiceCar Ambulance;
        /// <summary>Medical stage per crew member.</summary>
        public Trauma[] Wounds { get; private set; }
        /// <summary>Tick at which an untreated soldier dies.</summary>
        public int[] BleedOut { get; private set; }
        /// <summary>Permanent losses per family.</summary>
        public int[] Deaths { get; private set; }

        private int[] chase;                        // witness pursued by each soldier, or -1
        private int hired;

        /// <summary>Switch on street services. Call once after <see cref="EnableWar"/>.</summary>
        public void EnableEmergency(EmergencyRules rules)
        {
            if (Emergency != null || War == null || Tactics == null) throw new ArgumentException("Street services need a tactical family charter.");
            rules.Validate();
            if (Find(Site.Hospital) < 0) throw new ArgumentException("Street services need a hospital.");
            Emergency = rules;
            Witnesses = NoWitnesses(Catalog.Length);
            Wounds = new Trauma[Crew.Length];
            BleedOut = new int[Crew.Length];
            Deaths = new int[Families.Length];
            chase = new int[Crew.Length];
            for (int i = 0; i < chase.Length; i++) chase[i] = -1;
            int precinct = Find(Site.Precinct);
            Patrol = Garaged(precinct >= 0 ? precinct : Find(Site.Hospital));
            Ambulance = Garaged(Find(Site.Hospital));
        }

        private static Witness[] NoWitnesses(int count)
        {
            var list = new Witness[count];
            for (int i = 0; i < count; i++) list[i].Resident = -1;
            return list;
        }

        private ServiceCar Garaged(int site) => new ServiceCar { Garage = Curb(site), Location = Curb(site), Target = -1 };

        /// <summary>Improve a family's compound by one level.</summary>
        public bool UpgradeCompound(int family)
        {
            if (Emergency == null || Result != Outcome.Playing || (uint)family >= Families.Length) return false;
            ref var account = ref Families[family];
            if (account.CompoundTier >= Emergency.Tiers.Length) return false;
            int cost = Emergency.Tiers[account.CompoundTier].Cost;
            if (account.Clean < cost) return false;
            account.Clean -= cost;
            account.CompoundTier++;
            account.Respect += account.CompoundTier;
            if (family == 0) News = account.CompoundTier == 2 ? "The compound has walls, a gatehouse and its own infirmary." : "The estate is finished. The whole city takes notice.";
            return true;
        }

        /// <summary>Send a soldier after the witness of a site. Other orders cancel the chase.</summary>
        public bool Intercept(int member, int site)
        {
            if (Emergency == null || (uint)site >= Witnesses.Length || Witnesses[site].State is not (WitnessState.Running or WitnessState.Calling)) return false;
            if (!Assign(member, Order.Move, -1, Witnesses[site].Location)) return false;
            chase[member] = site;
            return true;
        }

        /// <summary>Site whose witness a soldier is chasing, or -1.</summary>
        public int Chasing(int member) => chase == null ? -1 : chase[member];

        // Better compounds keep more of the family's business behind walls.
        private int CompoundDecay(int family) => Emergency == null ? 0 : Emergency.Tiers[Families[family].CompoundTier - 1].ExtraDecay;

        // A new order always ends the previous task.
        private void DropChase(int member)
        {
            if (chase != null) chase[member] = -1;
            if (Tasks != null) Tasks[member] = default;
            if (foe == null) return;
            foe[member] = -1;
            Calm(member);
        }

        private void Services()
        {
            for (int s = 0; s < Witnesses.Length; s++) FollowWitness(s);
            for (int i = 0; i < Crew.Length; i++)
            {
                if (RideOf(i) >= 0 && chase[i] >= 0 && Witnesses[chase[i]].State is WitnessState.Running or WitnessState.Calling) Head(i, Witnesses[chase[i]].Location);
                else Pursue(i);
                Bleed(i);
            }
            DrivePatrol();
            DriveAmbulance();
        }

        // ---------------------------------------------------------------- driving
        // Street lane beside a body, so the ambulance never parks on the sidewalk.
        private static Point Beside(Point at) => OnMulberry(at) ? new Point(at.X < 0 ? -1.7f : 1.7f, at.Z) : new Point(at.X, at.Z < 0 ? -3.4f : 3.4f);

        private Point Kerbside(int mark) => mark < Catalog.Length ? Curb(mark) : Beside(Marks[mark].Door);

        // Along the avenue first, then across to the kerb lane, like freight trucks.
        private bool DriveTo(ref ServiceCar car, Point goal, float speed)
        {
            if (Streets != null) return DriveThere(ref car, goal, speed);      // the street grid knows lanes, turns and lights
            Point next = goal;
            if (Math.Abs(goal.Z - car.Location.Z) > Arrived)
                next = OnMulberry(car.Location) ? new Point(car.Location.X, goal.Z) : new Point(goal.X, car.Location.Z);       // leave the cross street first
            car.Location = car.Location.Travel(next, speed * Clock.Step);
            return car.Location.Distance(goal) <= Arrived;
        }
    }
}
