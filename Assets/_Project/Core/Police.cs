using System;

namespace MafiaSim.Core
{
    /// <summary>The patrol car, questions at the scene and arrests.</summary>
    public sealed partial class DistrictSimulation
    {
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
                if (Crew[i].Family == family && Crew[i].Condition == Condition.Active && RideOf(i) < 0 && Crew[i].Location.Distance(Marks[mark].Door) < SearchReach) found = i;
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
            actor.ReleaseTick = (int)Clock.Ticks + Sentence(actor.Family);
            int jail = Find(Site.Precinct);
            if (jail >= 0) actor.Location = actor.Goal = Catalog[jail].Door;
        }
    }
}
