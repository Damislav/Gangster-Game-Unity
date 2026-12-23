using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// Jobs aimed at a civilian. The soldier follows the real person through the streets or knocks at the door,
    /// and whatever happens stays with that person. Keepers behind their counter are reached through the job at their address.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private const int Recent = 30;              // seconds in which the same person does not report the same place twice
        private const float Slack = 1.5f;           // a job breaks off when the person gets this many times farther than the reach

        // ---------------------------------------------------------------- questions
        /// <summary>First reason why a soldier cannot do a job to a civilian, or None.</summary>
        public Obstacle CheckResident(int member, JobKind kind, int resident)
        {
            if (Residents == null || Jobs == null || Result != Outcome.Playing || (uint)member >= Crew.Length || (uint)resident >= Residents.Length ||
                Crew[member].Condition != Condition.Active) return Obstacle.Unavailable;
            if (!Civil(kind)) return Obstacle.WrongPlace;
            if (AtWork(resident)) return Check(member, kind, affairs[resident].Shop);
            var business = AtTheirBusiness(member, kind, resident);
            if (business != Obstacle.None) return business;
            if (OutOfReach(resident, kind)) return Obstacle.NobodyThere;
            var job = Jobs.Jobs[(int)kind];
            int family = Crew[member].Family;
            if (job.Gun && !armed[member] && !GunmanAt(kind, resident, family)) return Obstacle.NeedsGun;
            if (Purse(family) < job.Price) return Obstacle.NeedsMoney;
            return kind == JobKind.Kidnap && ledBy[member] >= 0 ? Obstacle.SomebodyElse : Obstacle.None;
        }

        // Whose people are they? A truce covers the staff and customers of the other family too.
        private Obstacle AtTheirBusiness(int member, JobKind kind, int r)
        {
            int work = Residents[r].Work, family = Crew[member].Family;
            if (work < 0 || kind == JobKind.Talk) return Obstacle.None;
            if (work < Catalog.Length && Catalog[work].Kind is Site.Precinct or Site.Hospital or Site.Compound) return Obstacle.WrongPlace;
            int owner = Holding(work), protector = Marks[work].Protector;
            if (owner == family) return Obstacle.OwnBusiness;
            return owner >= 0 && AtPeace(family, owner) || protector >= 0 && protector != family && AtPeace(family, protector) ? Obstacle.Truce : Obstacle.None;
        }

        // Dead, locked up, in hospital or already on the ground.
        private bool OutOfReach(int r, JobKind kind)
        {
            ref var person = ref Residents[r];
            return person.Life is Life.Dead or Life.Held || person.Place is Whereabouts.Led or Whereabouts.Cellar or Whereabouts.Ward || person.Place == Whereabouts.Down && kind != JobKind.Kill;
        }

        /// <summary>Chance of success against a civilian in percent.</summary>
        public int ChanceResident(int member, JobKind kind, int resident, int helpers)
        {
            if (Residents == null) return 0;
            if (AtWork(resident)) return Chance(member, kind, affairs[resident].Shop, helpers);
            var job = Jobs.Jobs[(int)kind];
            if (job.Chance >= 100) return 100;
            ref var actor = ref Crew[member];
            int skill = job.Skill == Skill.Muscle ? actor.Muscle : job.Skill == Skill.Charm ? actor.Charm : actor.Nerve;
            return Percent(job.Chance + (skill - 5) * Jobs.SkillPercent + helpers * Jobs.HelperPercent - (affairs[resident].Grit - 40) / 4);
        }

        private bool GunmanAt(JobKind kind, int r, int family)
        {
            for (int i = 0; i < Crew.Length; i++) if (After(i, kind, Aim.Resident, r, family) && armed[i]) return true;
            return false;
        }

        // ---------------------------------------------------------------- orders
        /// <summary>Send a soldier to a civilian. He follows the person wherever it goes.</summary>
        public Obstacle StartJobOnResident(int member, JobKind kind, int resident)
        {
            var obstacle = CheckResident(member, kind, resident);
            if (obstacle != Obstacle.None) return obstacle;
            if (AtWork(resident)) return StartJob(member, kind, affairs[resident].Shop);
            Employ(member, new JobTask { Active = true, Kind = kind, Aim = Aim.Resident, Who = resident }, Residents[resident].Location);
            return Obstacle.None;
        }

        // Every tick for a soldier with a civilian in mind.
        private void Visit(int member)
        {
            ref var task = ref Tasks[member];
            ref var actor = ref Crew[member];
            int r = task.Who, now = (int)Clock.Ticks;
            if (foe[member] >= 0) return;
            if (AtWork(r)) { Redirect(member, task.Kind, affairs[r].Shop); return; }
            if (OutOfReach(r, task.Kind) || AtTheirBusiness(member, task.Kind, r) != Obstacle.None)
            {
                CallOff(member, r, Residents[r].Name + " is out of reach. " + actor.Nickname + " called it off.");
                return;
            }
            if (Residents[r].Place == Whereabouts.Indoors) Keep(r);
            float reach = Reach(task.Kind), metres = actor.Location.Distance(Residents[r].Location);
            if (metres > (task.Started > 0 ? reach * Slack : reach))
            {
                task.Started = task.Ends = 0;
                actor.Goal = Residents[r].Location;
                actor.Travelling = true;
                return;
            }
            actor.Travelling = false;
            actor.Goal = actor.Location;
            if (task.Started > 0)
            {
                if (now >= task.Ends) Conclude(member);
                return;
            }
            if (Residents[r].Place == Whereabouts.Indoors && !StepOut(r, member))
            {
                // Another person with the same face must go in first, so wait at the door for a while.
                if (task.Ends == 0) task.Ends = now + town.KnockTicks;
                else if (now >= task.Ends) CallOff(member, r, Residents[r].Name + " does not open the door.");
                return;
            }
            if (Bolts(member, r, task.Kind)) return;
            task.Started = now;
            task.Ends = now + Jobs.Jobs[(int)task.Kind].Ticks;
            if (Residents[r].Place != Whereabouts.Street) return;
            walkers[r].Gait = Gait.Hold;
            walkers[r].HeldBy = member;
        }

        private float Reach(JobKind kind) => kind switch
        {
            JobKind.BeatUp or JobKind.BreakKnees => town.FistReach,
            JobKind.Kidnap => town.GrabReach,
            JobKind.Kill => town.ShotReach,
            _ => town.TalkReach
        };

        // The person went back behind the counter, so the job goes on there.
        private void Redirect(int member, JobKind kind, int mark)
        {
            Tasks[member] = default;
            Crew[member].Order = Order.Move;
            if (StartJob(member, kind, mark) == Obstacle.None) return;
            Quit(member);
        }

        private void CallOff(int member, int r, string why)
        {
            int family = Crew[member].Family;
            QuitAll(Aim.Resident, r, family);
            if (family == 0) News = why;
        }

        // While the soldier is on the way, whoever shares this face goes in and nobody else with it comes out.
        private void Keep(int r)
        {
            int look = Residents[r].Look;
            kept[look] = (int)Clock.Ticks + 1;
            if (!BodyFree(r)) walkers[bodyUser[look]].Retire = true;
        }

        // A knock at the door. False while another person with the same street body is still outdoors.
        private bool StepOut(int r, int member)
        {
            if (!BodyFree(r)) return false;
            TakeBody(r);
            Residents[r].Place = Whereabouts.Street;
            walkers[r].Gait = Gait.Hold;
            walkers[r].HeldBy = member;
            return true;
        }

        // At the first blow most people run once. Nobody outruns a soldier for long.
        private bool Bolts(int member, int r, JobKind kind)
        {
            if (kind is not (JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap) || affairs[r].Cornered || Residents[r].Place != Whereabouts.Street) return false;
            affairs[r].Cornered = true;
            if (Draw(100) >= town.RunPercent) return false;
            RunFrom(r, Crew[member].Location);
            return true;
        }

        private void RunFrom(int r, Point danger)
        {
            if (Residents[r].Place != Whereabouts.Street) return;
            Rejoin(r);
            Startle(r, danger);
        }

        // ---------------------------------------------------------------- results
        private void Conclude(int member)
        {
            var kind = Tasks[member].Kind;
            int r = Tasks[member].Who, family = Crew[member].Family;
            var obstacle = CheckResident(member, kind, r);
            if (obstacle != Obstacle.None) { CallOff(member, r, Crew[member].Nickname + " called off the job. Things changed."); return; }
            var job = Jobs.Jobs[(int)kind];
            bool success = Roll(ChanceResident(member, kind, r, Mates(member)));
            Spend(family, job.Price);
            AddHeat(family, success ? job.Heat : job.Heat / 2);
            string words = Answer(kind, success, family, Residents[r].Fear, r);
            File(member, kind, r, success, words, Aim.Resident);
            QuitAll(Aim.Resident, r, family);
            affairs[r].Cornered = false;
            var scene = Residents[r].Location;
            if (success) Done(member, family, kind, r, job);
            else Refused(member, family, kind, r);
            if (words != null && family == 0) News = Residents[r].Name + ": " + words;
            // Somebody else may have seen it, even the killing of a witness.
            if (job.Witness > 0 && Roll(job.Witness)) Alarm(MarkNear(scene), family, member, kind, r, scene);
        }

        private void Done(int member, int family, JobKind kind, int r, in JobDef job)
        {
            ref var person = ref Residents[r];
            Families[family].Respect += job.Respect;
            person.Fear = Math.Min(100, person.Fear + job.Fear);
            string name = person.Name, home = HomeOf(r), done = null;
            if (kind is JobKind.Threaten or JobKind.Bribe or JobKind.BeatUp or JobKind.BreakKnees) Forget(r, family);
            switch (kind)
            {
                case JobKind.Bribe: affairs[r].PaidUntil = (int)Clock.Ticks + Jobs.BribeTicks; break;
                case JobKind.BeatUp: Strike(r, town.BeatingDamage, false); done = name + " took a beating and will think twice."; break;
                case JobKind.BreakKnees: Strike(r, town.BeatingDamage, true); done = name + " will not walk for a while."; break;
                case JobKind.Kidnap: Seize(r, member); done = "We have " + name + " from " + home + ". The relatives will pay."; break;
                case JobKind.Kill:
                    Slay(r);
                    for (int m = 0; m < Marks.Length; m++) Frighten(m, family, town.MurderFear);
                    done = name + " from " + home + " is dead.";
                    break;
            }
            if (family == 0 && done != null) News = done;
        }

        // Civilians never shoot. A brave one swings once, then everybody runs.
        private void Refused(int member, int family, JobKind kind, int r)
        {
            if (kind is JobKind.Talk or JobKind.Bribe) return;
            bool violent = kind != JobKind.Threaten;
            bool swings = kind is JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap && affairs[r].Grit >= 100 - town.SwingPercent;
            if (family == 0 && violent) News = Residents[r].Name + (swings ? " hit back and got away." : " got away.");
            if (kind == JobKind.Kill) Scare(Crew[member].Location, town.Hearing);
            if (violent) RunFrom(r, Crew[member].Location);
            if (swings) Hurt(member, town.SwingDamage);
        }

        // What an address job does to the person behind the counter.
        private int KeeperDamage => town == null ? 0 : town.BeatingDamage;

        private void HurtKeeper(int mark, int damage, bool ward)
        {
            if (Residents != null && AtWork(keepers[mark])) Strike(keepers[mark], damage, ward);
        }

        private void FrightenKeeper(int mark, int family, int fear)
        {
            if (Residents == null) return;
            int r = keepers[mark];
            Residents[r].Fear = Math.Min(100, Residents[r].Fear + fear);
            Forget(r, family);
        }

        // ---------------------------------------------------------------- who saw it
        // The closest free passer-by, or a tenant at a window when the street is empty. Family -1 accepts anybody.
        private int Onlooker(Point scene, int victim, int family)
        {
            int best = -1, now = (int)Clock.Ticks;
            float closest = town.Eyesight;
            for (int look = 0; look < bodyUser.Length; look++)
            {
                int r = bodyUser[look];
                if (r < 0 || r == victim || Residents[r].Place != Whereabouts.Street || walkers[r].Gait == Gait.Hold || IsKeeper(r) || !Willing(r, family, now)) continue;
                float metres = Residents[r].Location.Distance(scene);
                if (metres < closest) { closest = metres; best = r; }
            }
            if (best >= 0) return best;
            for (int r = 0; r < Residents.Length; r++)
            {
                if (r == victim || Residents[r].Place != Whereabouts.Indoors || Residents[r].Life != Life.Well || IsKeeper(r) || !Willing(r, family, now)) continue;
                float metres = Residents[r].Location.Distance(scene);
                if (metres < closest) { closest = metres; best = r; }
            }
            return best;
        }

        // Too afraid, on the payroll, or already carrying a story about somebody else.
        private bool Willing(int r, int family, int now) =>
            Residents[r].Fear < town.BlindFear && affairs[r].PaidUntil <= now && (family < 0 || !Residents[r].Saw.Any || Residents[r].Saw.Family == family);

        // Somebody runs for a telephone. Without a free street body the witness stays behind the curtain and keeps the story.
        private bool SendRunner(int r, int mark, int suspect, Point scene)
        {
            if (Emergency == null || Witnesses[mark].State != WitnessState.Free) return false;
            ref var person = ref Residents[r];
            if (person.Place == Whereabouts.Indoors)
            {
                if (!BodyFree(r)) return false;
                TakeBody(r);
            }
            ref var witness = ref Witnesses[mark];
            Startle(ref witness, mark, Marks[mark].Door, suspect);
            witness.Location = person.Location;
            witness.Phone = SafePhone(person.Location, scene);
            witness.Resident = r;
            person.Place = Whereabouts.Fleeing;
            walkers[r].Gait = Gait.Inside;
            walkers[r].Retire = false;
            affairs[r].Call = mark;
            return true;
        }

        // Somebody saw a crime and remembers it, whether the telephone is reached or not.
        private void Testify(int mark, int family, int member, JobKind kind, int victim, Point scene)
        {
            int r = Onlooker(scene, victim, family);
            if (r < 0) return;
            ref var saw = ref Residents[r].Saw;
            bool known = saw.Any && saw.Mark == mark && Clock.Ticks - saw.Tick < Rules.Frequency * Recent;
            if (!known) Remember(r, family, member, kind, mark);
            bool runs = SendRunner(r, mark, family, scene);
            if (family == 0 && (runs || !known))
                News = Residents[r].Name + " from " + HomeOf(r) + (runs ? " saw everything and is running for a telephone!" : " saw everything.");
        }

        // ---------------------------------------------------------------- rivals
        // A rival also prefers witnesses who say nothing. Mostly an envelope or a word, seldom a gun.
        private bool SilenceWitness(int family, int member)
        {
            if (Residents == null || NextWitness(family, -1) < 0 || Draw(100) >= town.SilencePercent) return false;
            int pick = -1;
            for (int r = NextWitness(family, -1); r >= 0; r = NextWitness(family, r))
                if (!OutOfReach(r, JobKind.Bribe) && (pick < 0 || Residents[r].Saw.Told && !Residents[pick].Saw.Told)) pick = r;
            if (pick < 0) return false;
            bool drastic = armed[member] && Residents[pick].Saw.Told && Families[family].Heat < Rules.RaidHeat / 2 && Draw(100) < town.SilenceKillPercent;
            if (drastic && StartJobOnResident(member, JobKind.Kill, pick) == Obstacle.None) return true;
            // A violent family prefers a threat, a careful one an envelope.
            if (War.Aggression[family] >= 60 && StartJobOnResident(member, JobKind.Threaten, pick) == Obstacle.None) return true;
            if (Purse(family) >= Jobs.Jobs[(int)JobKind.Bribe].Price + War.Fee && StartJobOnResident(member, JobKind.Bribe, pick) == Obstacle.None) return true;
            return StartJobOnResident(member, JobKind.Threaten, pick) == Obstacle.None;
        }
    }
}
