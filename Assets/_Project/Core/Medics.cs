using System;

namespace MafiaSim.Core
{
    /// <summary>Stage of a person who went down in the street.</summary>
    public enum CasualtyStage { None, Lying, Loading, Collected }

    /// <summary>Somebody on the ground: a soldier or a civilian, bleeding or dead.</summary>
    public struct Casualty
    {
        public CasualtyStage Stage;
        /// <summary>Person for a soldier, Resident for a civilian.</summary>
        public Aim Kind;
        public int Who;
        public bool Dead;
        public Point Where;
        /// <summary>Tick of the fall, and the tick the body was lifted. The chalk outline appears at the second one.</summary>
        public int Fell, Lifted;
        /// <summary>Tick at which a passer-by gets through to St. Agnes. The ambulance does not know before.</summary>
        public int Called;
        /// <summary>Planned ticks of the stretcher: the bearers reach the body, lift it, and close the doors behind it.</summary>
        public int Reached, Raised, Stowed;
        /// <summary>Ticks the bearers need from the rear doors to the body.</summary>
        public int Walk;
        /// <summary>Rear doors of the ambulance while the bearers work.</summary>
        public Point Doors;
    }

    /// <summary>Timing of the ambulance call and of the stretcher bearers.</summary>
    [Serializable]
    public sealed class MedicRules
    {
        /// <summary>Seconds until somebody reaches a telephone, plus up to this many seconds more.</summary>
        public float CallSeconds = 10, CallSpread = 5;
        /// <summary>Walking speed of the bearers with an empty stretcher, in metres per second. They are slower with a load.</summary>
        public float BearerPace = 1.8f;
        /// <summary>Metres from a fight at which the ambulance waits for the shooting to stop.</summary>
        public float StandOff = 26;
        /// <summary>Living patients the ambulance carries before it drives back to St. Agnes.</summary>
        public int Seats = 2;
        /// <summary>Seconds after which a body nobody comes for is taken away anyway, so nothing waits for ever.</summary>
        public float Forgotten = 240;

        /// <summary>Reject values that could stall the ambulance.</summary>
        public void Validate()
        {
            if (!(CallSeconds >= 0) || !(CallSpread >= 0) || !(BearerPace > 0) || !(StandOff >= 0) || Seats < 1 || !(Forgotten > 0))
                throw new ArgumentException("Invalid medic rules.");
        }
    }

    /// <summary>The wounded, the dead and the ambulance.</summary>
    public sealed partial class DistrictSimulation
    {
        private const int Remains = 32;             // people on the ground and chalk outlines kept at the same time
        private const float DangerReach = 14;       // metres around a street fight where nobody gets out of an ambulance
        private const float AroundCar = 2;          // extra metres for the bearers when the car stands between them and the body

        /// <summary>The way back with a loaded stretcher takes this many times longer.</summary>
        public const float CarryShare = 1.3f;

        /// <summary>People on the ground and the outlines they left, written in a circle.</summary>
        public Casualty[] Casualties { get; } = new Casualty[Remains];
        /// <summary>Call and stretcher timing. Replace it before the first tick to tune it.</summary>
        public MedicRules Care { get; set; } = new MedicRules();

        private int written;                        // next slot of the circle
        private int civiliansAboard;                // hurt civilians on this trip of the ambulance

        /// <summary>Casualty entry of a soldier or civilian who is still on the street, or -1.</summary>
        public int CasualtyOf(Aim kind, int who)
        {
            for (int i = 0; i < Casualties.Length; i++)
                if (Casualties[i].Kind == kind && Casualties[i].Who == who && Casualties[i].Stage is CasualtyStage.Lying or CasualtyStage.Loading) return i;
            return -1;
        }

        /// <summary>Whether a soldier lies in the street or is carried to the ambulance, alive or dead.</summary>
        public bool OnStretcherOrGround(int member) => CasualtyOf(Aim.Person, member) >= 0;

        /// <summary>A dead soldier still lying in the street. The name and the slot stay until the ambulance has been.</summary>
        public bool DeadInStreet(int member) => Wounds != null && Wounds[member] == Trauma.Dead && OnStretcherOrGround(member);

        // A civilian or a soldier went down. The ambulance is called for both, and the body stays until it comes.
        internal void Fall(Aim kind, int who, Point where, bool dead)
        {
            int known = CasualtyOf(kind, who);
            if (known >= 0)
            {
                Casualties[known].Dead |= dead;
                return;
            }
            int now = (int)Clock.Ticks, slot = FreeSlot();
            float delay = Care.CallSeconds + Care.CallSpread * (Noise(who * 31 + (int)kind * 7 + now) + 1) * .5f;
            Casualties[slot] = new Casualty { Stage = CasualtyStage.Lying, Kind = kind, Who = who, Dead = dead, Where = where, Fell = now, Called = now + (int)(delay * Rules.Frequency) };
            if (Emergency == null) Casualties[slot].Stage = CasualtyStage.None;       // no ambulance in this scenario: the neighbours look after it
        }

        // Oldest finished entry, or the oldest body when the street is full of them.
        private int FreeSlot()
        {
            for (int k = 0; k < Casualties.Length; k++)
            {
                int slot = (written + k) % Casualties.Length;
                if (Casualties[slot].Stage is CasualtyStage.None or CasualtyStage.Collected) { written = slot + 1; return slot; }
            }
            int oldest = 0;
            for (int i = 1; i < Casualties.Length; i++) if (Casualties[i].Stage == CasualtyStage.Lying && Casualties[i].Fell < Casualties[oldest].Fell) oldest = i;
            Collect(oldest, false);
            return oldest;
        }

        // The wounded stay where they fell. Returns false when the scenario has no ambulance.
        internal bool Collapse(int member)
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
            Fall(Aim.Person, member, actor.Location, false);
            if (actor.Family == 0) News = "Man down! Somebody is running to telephone St. Agnes.";
            return true;
        }

        private void Bleed(int member)
        {
            ref var actor = ref Crew[member];
            if (Wounds[member] is Trauma.Ward or Trauma.Dead && actor.Condition == Condition.Active) Wounds[member] = Trauma.None;
            if (Wounds[member] != Trauma.Bleeding || Clock.Ticks < BleedOut[member]) return;
            int body = CasualtyOf(Aim.Person, member);
            if (body >= 0 && Casualties[body].Stage == CasualtyStage.Loading) return;     // bearers at work keep the patient alive
            Bury(member);
        }

        // The soldier is dead. The body stays in the street, under the same name, until the ambulance takes it.
        private void Bury(int member)
        {
            ref var actor = ref Crew[member];
            Deaths[actor.Family]++;
            LoseGun(member);
            if (fatal != null) fatal[member] = false;
            Families[actor.Family].Respect = Math.Max(0, Families[actor.Family].Respect - 1);
            if (actor.Family == 0) News = actor.Nickname + " is dead.";
            actor.ReleaseTick = int.MaxValue;
            Wounds[member] = Trauma.Dead;
            int body = CasualtyOf(Aim.Person, member);
            if (body >= 0) Casualties[body].Dead = true;
            else Enlist(member);                    // the body is gone already
        }

        // Only now the family hires somebody new. The slot stays, so every array keyed by crew ID remains valid.
        private void Enlist(int member)
        {
            ref var actor = ref Crew[member];
            string name = Emergency.Recruits[hired++ % Emergency.Recruits.Length];
            int space = name.IndexOf(' ');
            if (actor.Family == 0) News = actor.Nickname + " has been taken away. A replacement is on the way to the compound.";
            actor.Name = name;
            actor.Nickname = space > 0 ? name.Substring(0, space) : name;
            actor.Arrests = 0;
            actor.Loyalty = Math.Max(1, actor.Loyalty * 3 / 4);
            actor.ReleaseTick = (int)Clock.Ticks + Emergency.RecruitTicks;
        }

        // Called when a patient or recruit becomes available, right before the generic release.
        private void ReportForDuty(int member)
        {
            if (Emergency == null || Wounds[member] != Trauma.Dead) return;
            ref var actor = ref Crew[member];
            actor.Location = actor.Goal = Catalog[actor.Home].Door;
        }

        // ---------------------------------------------------------------- the ambulance
        private void DriveAmbulance()
        {
            Tend();
            int now = (int)Clock.Ticks;
            switch (Ambulance.State)
            {
                case CallState.Idle:
                    Ambulance.Target = Triage();
                    if (Ambulance.Target >= 0) Ambulance.State = CallState.Responding;
                    return;
                case CallState.Responding:
                    Respond(now);
                    return;
                case CallState.Working:
                    Stretcher(now);
                    return;
                default:
                    if (Living() == 0 && (Ambulance.Target = Triage()) >= 0) { Ambulance.State = CallState.Responding; return; }
                    if (!Home()) return;
                    Admit();
                    Ambulance.State = CallState.Idle;
                    return;
            }
        }

        private void Respond(int now)
        {
            ref var body = ref Casualties[Ambulance.Target];
            // Somebody more urgent, or the patient is gone: think again once a second.
            if (body.Stage != CasualtyStage.Lying || now % Rules.Frequency == 0)
            {
                int better = Triage();
                if (body.Stage != CasualtyStage.Lying || better >= 0 && Urgency(better) < Urgency(Ambulance.Target)) Ambulance.Target = better;
                if (Ambulance.Target < 0) { Ambulance.State = CallState.Returning; return; }
            }
            ref var patient = ref Casualties[Ambulance.Target];
            bool shooting = Unsafe(patient.Where);
            if (!Reach(patient.Where, shooting) || shooting) return;
            Ambulance.State = CallState.Working;
            if (Streets != null) Motions[AmbulanceCar].Siren = false;
            patient.Stage = CasualtyStage.Loading;
            Plan(ref patient, now);
            Ambulance.ReadyTick = patient.Stowed;
        }

        // The bearers open the doors, walk over, lift, and carry the stretcher back. All of it is planned now, so the view can play it at any speed.
        private void Plan(ref Casualty patient, int now)
        {
            var back = Streets != null ? Motions[AmbulanceCar].Facing : new Point(0, 1);
            float rear = Streets != null ? Streets.HalfLength + .4f : 2.9f;
            patient.Doors = new Point(Ambulance.Location.X - back.X * rear, Ambulance.Location.Z - back.Z * rear);
            // A body in front of the bonnet means a walk along the side of the car.
            bool ahead = (patient.Where.X - Ambulance.Location.X) * back.X + (patient.Where.Z - Ambulance.Location.Z) * back.Z > 0;
            float metres = patient.Doors.Distance(patient.Where) + (ahead ? AroundCar : 0);
            float walk = patient.Walk = (int)(Math.Max(1, metres / Care.BearerPace) * Rules.Frequency);
            float handling = Emergency.StretcherTicks;
            patient.Reached = now + (int)(handling * .25f + walk);
            patient.Raised = patient.Reached + (int)(handling * .35f);
            patient.Stowed = patient.Raised + (int)(walk * CarryShare + handling * .4f);
        }

        private void Stretcher(int now)
        {
            ref var patient = ref Casualties[Ambulance.Target];
            if (patient.Lifted == 0 && now >= patient.Raised) patient.Lifted = now;
            if (now < patient.Stowed) return;
            if (patient.Kind == Aim.Resident && !patient.Dead) civiliansAboard++;
            Collect(Ambulance.Target, true);
            Ambulance.Trips++;
            Ambulance.Target = Living() < Care.Seats ? Triage() : -1;
            Ambulance.State = Ambulance.Target >= 0 ? CallState.Responding : CallState.Returning;
        }

        // The body leaves the street. A soldier is aboard or dead, a civilian goes to the ward or the morgue of St. Agnes.
        private void Collect(int slot, bool lifted)
        {
            ref var body = ref Casualties[slot];
            body.Stage = CasualtyStage.Collected;
            if (lifted && body.Lifted == 0) body.Lifted = (int)Clock.Ticks;
            if (!lifted) body.Lifted = 0;           // nobody saw a stretcher, so nobody drew an outline
            if (body.Kind == Aim.Person)
            {
                if (Wounds[body.Who] == Trauma.Dead) Enlist(body.Who);
                else if (Wounds[body.Who] == Trauma.Bleeding) Wounds[body.Who] = Trauma.Aboard;
                return;
            }
            if (Residents != null && (uint)body.Who < Residents.Length) CarryOff(body.Who);
        }

        // Living patients in the back of the car.
        private int Living()
        {
            int count = civiliansAboard;
            for (int i = 0; i < Wounds.Length; i++) if (Wounds[i] == Trauma.Aboard) count++;
            return count;
        }

        // Who needs the ambulance most: the bleeding before the dead, and people it can reach before people behind a fight.
        private int Triage()
        {
            int pick = -1;
            long best = long.MaxValue;
            for (int i = 0; i < Casualties.Length; i++)
            {
                if (Casualties[i].Stage != CasualtyStage.Lying || Casualties[i].Called > Clock.Ticks) continue;
                long urgency = Urgency(i);
                if (urgency < best) { best = urgency; pick = i; }
            }
            return pick;
        }

        private long Urgency(int slot)
        {
            ref var body = ref Casualties[slot];
            bool dying = !body.Dead && (body.Kind != Aim.Person || fatal == null || !fatal[body.Who]);
            long rank = (Unsafe(body.Where) ? 2 : 0) + (dying ? 0 : 1);
            long when = !dying ? body.Fell : body.Kind == Aim.Person && Wounds != null ? BleedOut[body.Who] : body.Fell + (Emergency?.BleedTicks ?? 0);
            return rank * 100_000_000L + when;
        }

        // Every tick: civilians who got up and left are no casualties any more, and forgotten bodies are taken away.
        private void Tend()
        {
            int now = (int)Clock.Ticks, forgotten = (int)(Care.Forgotten * Rules.Frequency);
            for (int i = 0; i < Casualties.Length; i++)
            {
                ref var body = ref Casualties[i];
                if (body.Stage != CasualtyStage.Lying) continue;
                if (body.Kind == Aim.Resident && Residents != null && (uint)body.Who < Residents.Length)
                {
                    ref var person = ref Residents[body.Who];
                    if (person.Place != Whereabouts.Down) { body.Stage = CasualtyStage.None; continue; }     // walked home or carried off by neighbours
                    body.Dead |= person.Life == Life.Dead;
                }
                if (now - body.Fell > forgotten && !(Ambulance.Target == i && Ambulance.State is CallState.Responding)) Collect(i, true);
            }
        }

        private bool Unsafe(Point at)
        {
            for (int s = 0; s < Catalog.Length; s++)
                if (Challenger[s] >= 0 && Catalog[s].Door.Distance(at) < 12 && Strength(s, true) > 0 && Strength(s, false) > 0) return true;
            for (int i = 0; foe != null && i < Crew.Length; i++)
                if (foe[i] >= 0 && Crew[i].Condition == Condition.Active && Crew[i].Location.Distance(at) < DangerReach) return true;
            return false;
        }

        // ---------------------------------------------------------------- driving the ambulance
        // Drive to a body. While shots are fired the driver waits a little way off. Returns true beside the body.
        private bool Reach(Point body, bool shooting)
        {
            if (Streets == null) return shooting || DriveTo(ref Ambulance, Beside(body), Emergency.AmbulanceSpeed);
            ref var motion = ref Motions[AmbulanceCar];
            if (!motion.Planned || motion.Goal.Distance(body) > .05f || Spoiled(AmbulanceCar)) Route(body);
            motion.Siren = true;
            float room = shooting ? motion.Path.Length - motion.Along - Care.StandOff : float.MaxValue;
            bool there = Move(AmbulanceCar, Emergency.AmbulanceSpeed, false, room) || Stuck(motion) && (motion.Location.Distance(body) < 11 || motion.Late > Rules.Frequency * 10) && Halt(ref motion);
            // The siren is for the way there. Waiting for the shooting to stop, or parked beside the body, it is quiet.
            motion.Siren = !there && !(shooting && motion.Speed < .1f);
            Ambulance.Location = motion.Location;
            return there;
        }

        // Stop just past the body, so the rear doors open beside it, or just before it when it lies in the lane.
        private void Route(Point body)
        {
            Span<KerbStop> stops = stackalloc KerbStop[2];
            for (int k = 0; k < 2; k++)
            {
                var stop = planner.Beside(body, k == 1, Streets.Berth);
                var lane = planner.Place(stop);
                var way = StreetPlanner.Vector(stop.Way);
                float side = Math.Abs((body.X - lane.X) * way.Z - (body.Z - lane.Z) * way.X);
                stop.Along += StreetPlanner.Sign(stop.Way) * (side > Streets.Clearance ? Streets.HalfLength + 1.5f : -(Streets.HalfLength + 4));
                stop.Detour = k * 6;
                KeepClear(AmbulanceCar, ref stop);
                stops[k] = stop;
            }
            Depart(AmbulanceCar, body, stops);
        }

        private bool Home()
        {
            if (Streets == null) return DriveTo(ref Ambulance, Ambulance.Garage, Emergency.AmbulanceSpeed);
            bool alive = Living() > 0;
            Motions[AmbulanceCar].Siren = alive;
            ref var motion = ref Motions[AmbulanceCar];
            if (!motion.Planned || motion.Goal.Distance(Ambulance.Garage) > .05f)
            {
                var stop = planner.Beside(Ambulance.Garage, false, Streets.Kerb);
                stop.Along = StreetPlanner.AlongX(stop.Way) ? Ambulance.Garage.X : Ambulance.Garage.Z;
                Span<KerbStop> stops = stackalloc KerbStop[] { stop };
                Depart(AmbulanceCar, Ambulance.Garage, stops);
            }
            bool there = Move(AmbulanceCar, Emergency.AmbulanceSpeed, false, float.MaxValue);
            motion.Siren = alive;
            Ambulance.Location = motion.Location;
            return there;
        }

        private void Admit()
        {
            civiliansAboard = 0;
            var ward = Catalog[Find(Site.Hospital)].Door;
            for (int i = 0; i < Crew.Length; i++)
            {
                if (Wounds[i] != Trauma.Aboard) continue;
                ref var actor = ref Crew[i];
                Wounds[i] = Trauma.Ward;
                actor.Location = actor.Goal = ward;
                int percent = Emergency.Tiers[Families[actor.Family].CompoundTier - 1].RecoveryPercent;
                actor.ReleaseTick = (int)Clock.Ticks + Math.Max(1, War.Recovery * percent / 100);
                if (crippled == null || !crippled[i]) continue;
                crippled[i] = false;
                actor.ReleaseTick += Jobs.KneeTicks;
            }
        }
    }
}
