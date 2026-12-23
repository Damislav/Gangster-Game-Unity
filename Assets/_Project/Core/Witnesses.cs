using System;

namespace MafiaSim.Core
{
    /// <summary>People who saw or heard something and run for a telephone.</summary>
    public sealed partial class DistrictSimulation
    {
        private void HearShots(int site)
        {
            ref var witness = ref Witnesses[site];
            var door = Catalog[site].Door;
            if (town != null) Scare(door, town.Hearing);
            if (witness.State != WitnessState.Free) return;
            // Hearing shots is no testimony, but the caller is still a real person if anybody is near.
            int runner = town == null ? -1 : Onlooker(door, -1, -1);
            if (runner < 0 || !SendRunner(runner, site, -1, door)) Startle(ref witness, site, door, -1);
            if (Buildings[site].Owner == 0 || Challenger[site] == 0) News = "A witness is running for a street telephone. Stop the call!";
        }

        // Somebody saw a job. They recognise the family, so the call names a suspect.
        private void Alarm(int mark, int family) => Alarm(mark, family, -1, JobKind.Ambush, -1, Marks[mark].Door);

        // The same with everything the witness could recognise. The victim is no witness of the own misfortune.
        private void Alarm(int mark, int family, int member, JobKind kind, int victim, Point scene)
        {
            if (town != null) { Testify(mark, family, member, kind, victim, scene); return; }
            if (Emergency == null || Witnesses[mark].State != WitnessState.Free) return;
            Startle(ref Witnesses[mark], mark, Marks[mark].Door, family);
            if (family == 0) News = "Somebody saw us at " + Marks[mark].Name + " and is running for a telephone!";
        }

        // Every shot in a street fight frightens people, but one fight makes one new witness per place and half a minute.
        private void HearStreetShot(int member, Point at)
        {
            int mark = MarkNear(at), family = Crew[member].Family;
            if (town == null) { Alarm(mark, family); return; }
            Scare(at, town.Hearing);
            if (shotSeen[mark] > Clock.Ticks) return;
            shotSeen[mark] = (int)Clock.Ticks + Rules.Frequency * Recent;
            Alarm(mark, family, member, Tasks[member].Active && Tasks[member].Aim == Aim.Person ? Tasks[member].Kind : JobKind.Kill, -1, at);
        }

        // The civilian starts a few doors down, towards the middle of the district.
        private void Startle(ref Witness witness, int mark, Point door, int suspect)
        {
            witness.Location = OnMulberry(door) ? new Point(door.X, door.Z + (door.Z > 0 ? -9 : 9)) : new Point(door.X + (door.X > 0 ? -9 : 9), door.Z);
            witness.Phone = SafePhone(witness.Location, door);
            witness.Site = mark;
            witness.Suspect = suspect;
            witness.Resident = -1;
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
                if (witness.Resident >= 0) Residents[witness.Resident].Location = witness.Location;
                if (witness.Location.Distance(phone) > Arrived) return;
                witness.State = WitnessState.Calling;
                witness.ReadyTick = now + Emergency.CallTicks;
            }
            else if (witness.State == WitnessState.Calling && now >= witness.ReadyTick) Report(site, ref witness);
            else if (witness.State is WitnessState.Silenced or WitnessState.Reported && !Contested(site))
            {
                ReleaseWitness(site);
                witness.State = WitnessState.Free;
            }
        }

        private void Report(int site, ref Witness witness)
        {
            witness.State = WitnessState.Reported;
            if (witness.Resident >= 0 && witness.Suspect >= 0 && Residents[witness.Resident].Saw.Family == witness.Suspect) Residents[witness.Resident].Saw.Told = true;
            ReleaseWitness(site);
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
            int person = witness.Resident;
            witness.State = WitnessState.Silenced;
            ReleaseWitness(site);
            Forget(person, actor.Family);
            actor.Travelling = false;
            actor.Goal = actor.Location;
            chase[member] = -1;
            if (actor.Family == 0) News = paid ? "The witness took the envelope and saw nothing." : "The witness was scared off. People are talking.";
        }
    }
}
