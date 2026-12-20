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
            Witnesses = new Witness[Catalog.Length];
            Wounds = new Trauma[Crew.Length];
            BleedOut = new int[Crew.Length];
            Deaths = new int[Families.Length];
            chase = new int[Crew.Length];
            for (int i = 0; i < chase.Length; i++) chase[i] = -1;
            int precinct = Find(Site.Precinct);
            Patrol = Garaged(precinct >= 0 ? precinct : Find(Site.Hospital));
            Ambulance = Garaged(Find(Site.Hospital));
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
        }

        private void Services()
        {
            for (int s = 0; s < Witnesses.Length; s++) FollowWitness(s);
            for (int i = 0; i < Crew.Length; i++)
            {
                Pursue(i);
                Bleed(i);
            }
            DrivePatrol();
            DriveAmbulance();
        }

        // ---------------------------------------------------------------- witnesses
        private void HearShots(int site)
        {
            ref var witness = ref Witnesses[site];
            if (witness.State != WitnessState.Free) return;
            var door = Catalog[site].Door;
            Startle(ref witness, site, door, -1);
            if (Buildings[site].Owner == 0 || Challenger[site] == 0) News = "A witness is running for a street telephone. Stop the call!";
        }

        // Somebody saw a job. They recognise the family, so the call names a suspect.
        private void Alarm(int mark, int family)
        {
            if (Emergency == null || Witnesses[mark].State != WitnessState.Free) return;
            Startle(ref Witnesses[mark], mark, Marks[mark].Door, family);
            if (family == 0) News = "Somebody saw us at " + Marks[mark].Name + " and is running for a telephone!";
        }

        // The civilian starts a few doors down, towards the middle of the district.
        private void Startle(ref Witness witness, int mark, Point door, int suspect)
        {
            witness.Location = OnMulberry(door) ? new Point(door.X, door.Z + (door.Z > 0 ? -9 : 9)) : new Point(door.X + (door.X > 0 ? -9 : 9), door.Z);
            witness.Phone = SafePhone(witness.Location, door);
            witness.Site = mark;
            witness.Suspect = suspect;
            witness.State = WitnessState.Running;
        }

        // Nearest telephone outside the danger area. Falls back to the first one if every phone is close to the fight.
        private int SafePhone(Point from, Point danger)
        {
            int best = -1;
            for (int i = 0; i < Emergency.Phones.Length; i++)
            {
                if (danger.Distance(Emergency.Phones[i]) < Emergency.PhoneSafety) continue;
                if (best < 0 || from.Distance(Emergency.Phones[i]) < from.Distance(Emergency.Phones[best])) best = i;
            }
            return Math.Max(0, best);
        }

        private void FollowWitness(int site)
        {
            ref var witness = ref Witnesses[site];
            int now = (int)Clock.Ticks;
            if (witness.State == WitnessState.Running)
            {
                var phone = Emergency.Phones[witness.Phone];
                witness.Location = witness.Location.Travel(Route(witness.Location, phone), Emergency.WitnessPace * Clock.Step);
                if (witness.Location.Distance(phone) > Arrived) return;
                witness.State = WitnessState.Calling;
                witness.ReadyTick = now + Emergency.CallTicks;
            }
            else if (witness.State == WitnessState.Calling && now >= witness.ReadyTick) Report(site, ref witness);
            else if (witness.State is WitnessState.Silenced or WitnessState.Reported && !Contested(site)) witness.State = WitnessState.Free;
        }

        private void Report(int site, ref Witness witness)
        {
            witness.State = WitnessState.Reported;
            // A witness to a job names the family. A witness to a firefight blames both sides.
            int attacker = witness.Suspect >= 0 ? witness.Suspect : Challenger[site], owner = witness.Suspect >= 0 ? -1 : Buildings[site].Owner;
            AddHeat(attacker, Emergency.ReportHeat);
            AddHeat(owner, Emergency.ReportHeat / 2);
            if (Patrol.State is CallState.Idle or CallState.Returning)
            {
                Patrol.State = CallState.Responding;
                Patrol.Target = site;
                Patrol.Suspect = witness.Suspect;
            }
            if (attacker == 0 || owner == 0) News = "The call went through. A patrol car is on its way.";
        }

        private void AddHeat(int family, int amount)
        {
            if (family >= 0) Families[family].Heat = Math.Min(100, Families[family].Heat + amount);
        }

        private void Pursue(int member)
        {
            int site = chase[member];
            if (site < 0) return;
            ref var actor = ref Crew[member];
            ref var witness = ref Witnesses[site];
            if (actor.Condition != Condition.Active || witness.State is not (WitnessState.Running or WitnessState.Calling))
            {
                chase[member] = -1;
                return;
            }
            actor.Goal = witness.Location;
            actor.Travelling = true;
            if (actor.Location.Distance(witness.Location) > Emergency.HushReach) return;
            ref var account = ref Families[actor.Family];
            bool paid = account.Clean >= Emergency.HushMoney;
            if (paid) account.Clean -= Emergency.HushMoney;
            else AddHeat(actor.Family, Emergency.HushHeat);     // threats leave a trace that money would not
            witness.State = WitnessState.Silenced;
            actor.Travelling = false;
            actor.Goal = actor.Location;
            chase[member] = -1;
            if (actor.Family == 0) News = paid ? "The witness took the envelope and saw nothing." : "The witness was scared off. People are talking.";
        }

        // ---------------------------------------------------------------- police
        private void DrivePatrol()
        {
            int now = (int)Clock.Ticks;
            if (Patrol.State == CallState.Idle) return;
            if (Patrol.State == CallState.Working)
            {
                if (now < Patrol.ReadyTick) return;
                BreakUp(Patrol.Target);
                Patrol.State = CallState.Returning;
                Patrol.Target = -1;
                return;
            }
            bool responding = Patrol.State == CallState.Responding;
            if (!DriveTo(ref Patrol, responding ? Kerbside(Patrol.Target) : Patrol.Garage, Emergency.PatrolSpeed)) return;
            Patrol.State = responding ? CallState.Working : CallState.Idle;
            Patrol.ReadyTick = now + Emergency.ArrestTicks;
            if (responding) Patrol.Trips++;
        }

        // Police end the fight and book one attacker. A bribed captain lets everyone walk.
        private void BreakUp(int site)
        {
            if (Patrol.Suspect >= 0 && !Contested(site)) { Question(site, Patrol.Suspect); return; }
            int attacker = site < Catalog.Length ? Challenger[site] : -1;
            if (attacker < 0) return;
            if (Families[attacker].Captain != Corruption.Bribed)
                for (int i = 0; i < Crew.Length; i++)
                {
                    ref var actor = ref Crew[i];
                    if (actor.Family != attacker || actor.Destination != site || actor.Travelling || actor.Condition != Condition.Active) continue;
                    Book(i);
                    break;
                }
            bool ours = attacker == 0 || Buildings[site].Owner == 0;
            Finish(site, false, false);
            if (ours) News = "Police broke up the fight. Check the ledger for arrests.";
        }

        // Officers look around the address and take the first suspect who is still there.
        private void Question(int mark, int family)
        {
            int found = -1;
            for (int i = 0; i < Crew.Length && found < 0; i++)
                if (Crew[i].Family == family && Crew[i].Condition == Condition.Active && Crew[i].Location.Distance(Marks[mark].Door) < SearchReach) found = i;
            bool bribed = Families[family].Captain == Corruption.Bribed;
            string name = found >= 0 ? Crew[found].Nickname : null;
            if (found >= 0 && !bribed) Book(found);
            if (family == 0) News = found < 0 ? "The patrol found nobody at " + Marks[mark].Name + "." : bribed ? "The patrol knows whose envelope it carries, and drove on." : name + " was still at the scene and is under arrest.";
        }

        private void Book(int member)
        {
            LoseGun(member);
            ref var actor = ref Crew[member];
            Release(ref actor);
            DropChase(member);
            actor.Condition = Condition.Booked;
            actor.Arrests++;
            actor.ReleaseTick = (int)Clock.Ticks + Rules.SentenceTicks;
            int jail = Find(Site.Precinct);
            if (jail >= 0) actor.Location = actor.Goal = Catalog[jail].Door;
        }

        // ---------------------------------------------------------------- medicine
        // The wounded stay where they fell. Returns false when the scenario has no ambulance.
        private bool Collapse(int member)
        {
            if (Emergency == null) return false;
            ref var actor = ref Crew[member];
            LeavePost(ref actor);
            Release(ref actor);
            DropChase(member);
            actor.Condition = Condition.Recovering;
            actor.Goal = actor.Location;
            actor.ReleaseTick = int.MaxValue;       // only the ward or a recruiter can set a return time
            Wounds[member] = Trauma.Bleeding;
            BleedOut[member] = (int)Clock.Ticks + Emergency.BleedTicks;
            if (actor.Family == 0) News = "Man down! An ambulance can only come once the shooting stops.";
            return true;
        }

        private void Bleed(int member)
        {
            ref var actor = ref Crew[member];
            if (Wounds[member] is Trauma.Ward or Trauma.Dead && actor.Condition == Condition.Active) Wounds[member] = Trauma.None;
            if (Wounds[member] != Trauma.Bleeding || Clock.Ticks < BleedOut[member]) return;
            if (Ambulance.Target == member)
            {
                // Paramedics already at work keep the patient alive.
                if (Ambulance.State == CallState.Working) return;
                Ambulance.State = CallState.Returning;
                Ambulance.Target = -1;
            }
            Bury(member);
        }

        private void Bury(int member)
        {
            ref var actor = ref Crew[member];
            Deaths[actor.Family]++;
            LoseGun(member);
            if (fatal != null) fatal[member] = false;
            Families[actor.Family].Respect = Math.Max(0, Families[actor.Family].Respect - 1);
            if (actor.Family == 0) News = actor.Nickname + " is gone. A replacement is on the way to the compound.";
            // The slot stays, so every array keyed by crew ID remains valid.
            string name = Emergency.Recruits[hired++ % Emergency.Recruits.Length];
            int space = name.IndexOf(' ');
            actor.Name = name;
            actor.Nickname = space > 0 ? name.Substring(0, space) : name;
            actor.Arrests = 0;
            actor.Loyalty = Math.Max(1, actor.Loyalty * 3 / 4);
            actor.ReleaseTick = (int)Clock.Ticks + Emergency.RecruitTicks;
            Wounds[member] = Trauma.Dead;
        }

        // Called when a patient or recruit becomes available, right before the generic release.
        private void ReportForDuty(int member)
        {
            if (Emergency == null || Wounds[member] != Trauma.Dead) return;
            ref var actor = ref Crew[member];
            actor.Location = actor.Goal = Catalog[actor.Home].Door;
        }

        private void DriveAmbulance()
        {
            int now = (int)Clock.Ticks;
            switch (Ambulance.State)
            {
                case CallState.Idle:
                    Ambulance.Target = Triage();
                    if (Ambulance.Target >= 0) Ambulance.State = CallState.Responding;
                    return;
                case CallState.Responding:
                    if (Unsafe(Crew[Ambulance.Target].Location)) return;        // wait for the shooting to stop
                    if (!DriveTo(ref Ambulance, Beside(Crew[Ambulance.Target].Location), Emergency.AmbulanceSpeed)) return;
                    Ambulance.State = CallState.Working;
                    Ambulance.ReadyTick = now + Emergency.StretcherTicks;
                    return;
                case CallState.Working:
                    if (now < Ambulance.ReadyTick) return;
                    Wounds[Ambulance.Target] = Trauma.Aboard;
                    Ambulance.Trips++;
                    Ambulance.Target = Triage();
                    Ambulance.State = Ambulance.Target >= 0 ? CallState.Responding : CallState.Returning;
                    return;
                default:
                    if (!DriveTo(ref Ambulance, Ambulance.Garage, Emergency.AmbulanceSpeed)) return;
                    Admit();
                    Ambulance.State = CallState.Idle;
                    return;
            }
        }

        // The patient closest to death who can be reached safely goes first.
        private int Triage()
        {
            int pick = -1;
            for (int i = 0; i < Crew.Length; i++)
                if (Wounds[i] == Trauma.Bleeding && (fatal == null || !fatal[i]) && !Unsafe(Crew[i].Location) && (pick < 0 || BleedOut[i] < BleedOut[pick])) pick = i;
            return pick;
        }

        private bool Unsafe(Point at)
        {
            for (int s = 0; s < Catalog.Length; s++)
                if (Challenger[s] >= 0 && Catalog[s].Door.Distance(at) < 12 && Strength(s, true) > 0 && Strength(s, false) > 0) return true;
            return false;
        }

        private void Admit()
        {
            var ward = Catalog[Find(Site.Hospital)].Door;
            for (int i = 0; i < Crew.Length; i++)
            {
                if (Wounds[i] != Trauma.Aboard) continue;
                ref var actor = ref Crew[i];
                Wounds[i] = Trauma.Ward;
                actor.Location = actor.Goal = ward;
                int percent = Emergency.Tiers[Families[actor.Family].CompoundTier - 1].RecoveryPercent;
                actor.ReleaseTick = (int)Clock.Ticks + Math.Max(1, War.Recovery * percent / 100);
            }
        }

        // ---------------------------------------------------------------- driving
        // Street lane beside a body, so the ambulance never parks on the sidewalk.
        private static Point Beside(Point at) => OnMulberry(at) ? new Point(at.X < 0 ? -1.7f : 1.7f, at.Z) : new Point(at.X, at.Z < 0 ? -3.4f : 3.4f);

        private Point Kerbside(int mark) => mark < Catalog.Length ? Curb(mark) : Beside(Marks[mark].Door);

        // Along the avenue first, then across to the kerb lane, like freight trucks.
        private bool DriveTo(ref ServiceCar car, Point goal, float speed)
        {
            Point next = goal;
            if (Math.Abs(goal.Z - car.Location.Z) > Arrived)
                next = OnMulberry(car.Location) ? new Point(car.Location.X, goal.Z) : new Point(goal.X, car.Location.Z);       // leave the cross street first
            car.Location = car.Location.Travel(next, speed * Clock.Step);
            return car.Location.Distance(goal) <= Arrived;
        }
    }
}
