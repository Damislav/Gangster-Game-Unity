using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// Jobs aimed at people and trucks instead of addresses: hunting a rival soldier, guarding a friend, taking somebody prisoner,
    /// freeing him and stopping a delivery. A hunted soldier is not a number. He turns around and fights, and his friends help him.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private int[] foe;                          // opponent in a street fight per soldier, or -1
        private int[] captor;                       // soldier who leads a prisoner away, or -1
        private bool[] crippled;                    // broken knees take longer to heal

        /// <summary>Site whose cellar holds each soldier, or -1.</summary>
        public int[] Cellar { get; private set; }
        /// <summary>Enemy soldier each family wants dead, or -1. Set by violence against its people.</summary>
        public int[] Grudge { get; private set; }
        private int[] grudgeEnds;

        private void OpenContracts()
        {
            foe = Filled(Crew.Length);
            captor = Filled(Crew.Length);
            Cellar = Filled(Crew.Length);
            crippled = new bool[Crew.Length];
            Grudge = Filled(Families.Length);
            grudgeEnds = new int[Families.Length];
        }

        private static int[] Filled(int length)
        {
            var list = new int[length];
            for (int i = 0; i < length; i++) list[i] = -1;
            return list;
        }

        /// <summary>Opponent of a soldier in a street fight, or -1.</summary>
        public int Foe(int member) => foe == null ? -1 : foe[member];
        /// <summary>Whether a soldier fights with his gun right now. Nobody shoots a man he wants alive.</summary>
        public bool UsesGun(int member) => Armed(member) &&
            !(Foe(member) >= 0 && Tasks[member].Active && Tasks[member].Aim == Aim.Person && Tasks[member].Kind is JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap);
        /// <summary>Whether a soldier takes part in a fight, at a business or in the street.</summary>
        public bool Fighting(int member) => Foe(member) >= 0 || War != null && Tactics != null && InStand(member) && Crew[member].Stance != Stance.HoldFire && Crew[member].Condition == Condition.Active;
        /// <summary>Whether a family has sworn revenge on this soldier.</summary>
        public bool Marked(int member)
        {
            for (int f = 0; Grudge != null && f < Grudge.Length; f++) if (Grudge[f] == member) return true;
            return false;
        }

        // ---------------------------------------------------------------- questions
        /// <summary>Whether a job can be aimed at a person.</summary>
        public static bool Personal(JobKind kind) => kind is JobKind.Threaten or JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap or JobKind.Kill or JobKind.Protect or JobKind.Talk;

        /// <summary>First reason why a soldier cannot do a job to a person, or None.</summary>
        public Obstacle CheckPerson(int member, JobKind kind, int person)
        {
            if (Jobs == null || Result != Outcome.Playing || (uint)member >= Crew.Length || (uint)person >= Crew.Length || Crew[member].Condition != Condition.Active)
                return Obstacle.Unavailable;
            if (!Personal(kind)) return Obstacle.WrongPlace;
            int family = Crew[member].Family, other = Crew[person].Family;
            if (kind == JobKind.Protect) return other != family || member == person ? Obstacle.WrongPlace : Crew[person].Condition == Condition.Active ? Obstacle.None : Obstacle.NobodyThere;
            if (other == family) return Obstacle.OwnPeople;
            if (kind != JobKind.Talk && AtPeace(family, other)) return Obstacle.Truce;           // enemies in a truce may still talk
            if (Crew[person].Condition != Condition.Active) return Obstacle.NobodyThere;
            if (InStand(person)) return Obstacle.Contested;
            return Jobs.Jobs[(int)kind].Gun && !armed[member] && !GunmanAfter(kind, person, family) ? Obstacle.NeedsGun : Obstacle.None;
        }

        /// <summary>
        /// Chance of success against a person in percent. Threats are decided by a roll. Violence is decided by a fight,
        /// so this is an estimate from health, muscle, guns and friends nearby.
        /// </summary>
        public int ChancePerson(int member, JobKind kind, int person, int helpers)
        {
            var job = Jobs.Jobs[(int)kind];
            if (kind == JobKind.Protect) return 100;
            ref var actor = ref Crew[member];
            ref var target = ref Crew[person];
            if (kind == JobKind.Talk) return Percent(job.Chance + (actor.Charm - 5) * Jobs.SkillPercent + helpers * Jobs.HelperPercent - target.Loyalty / 4);
            if (kind == JobKind.Threaten) return Percent(job.Chance + (actor.Nerve - target.Nerve) * Jobs.SkillPercent + helpers * Jobs.HelperPercent - Friends(person) * Jobs.GuardPercent / 2);
            // Both sides try to finish the other first. The one who needs less time usually wins, and the first blows are free.
            bool shooting = kind == JobKind.Kill && armed[member];
            double ours = Hurting(member, shooting), theirs = Hurting(person, armed[person]);
            // A man without a gun must first run through the fire.
            double free = Jobs.SurpriseTicks + (shooting && !armed[person] ? Jobs.GunReach / Tactics.DashPace * Rules.Frequency : 0);
            double toBreak = target.Health - maxHealth[person] * GivesUpAt(kind) / 100.0 - ours * free;
            double toStand = actor.Health - (actor.Stance == Stance.Aggressive ? 0 : maxHealth[member] * Jobs.RetreatPercent / 100.0);
            double ratio = ours * Math.Pow(1 + helpers, 1.7) * Math.Max(1, toStand) / (theirs * Math.Pow(1 + Friends(person), 1.7) * Math.Max(4, toBreak));
            double odds = Math.Pow(ratio, 3);
            int chance = (int)(100 * odds / (1 + odds));
            bool handsUp = kind == JobKind.Kidnap && armed[member] && !armed[person] && Friends(person) == 0;
            return Percent(handsUp ? Jobs.SurrenderPercent + chance * (100 - Jobs.SurrenderPercent) / 100 : chance);
        }

        // Health in percent at which the victim has had enough.
        private int GivesUpAt(JobKind kind) => kind switch { JobKind.BeatUp => Jobs.BeatenHealth, JobKind.Kidnap => Jobs.BeatenHealth * 4 / 5, JobKind.BreakKnees => Jobs.BeatenHealth * 3 / 5, _ => 0 };

        // Expected damage per tick with a gun or with fists.
        private double Hurting(int member, bool gun) => gun ? Tactics.Damage * .8 / Tactics.Interval :
            (Tactics.PunchDamage + Crew[member].Muscle / 2) * (.64 + (Crew[member].Muscle - 5) * .05) / Tactics.PunchTicks;

        private static int Percent(int value) => Math.Max(5, Math.Min(97, value));

        // Men of the same family who are close enough to help.
        private int Friends(int person)
        {
            int count = 0;
            for (int i = 0; i < Crew.Length; i++) if (i != person && Crew[i].Family == Crew[person].Family && Helps(i, person)) count++;
            return count;
        }

        private bool Helps(int friend, int person) => RideOf(friend) < 0 && RideOf(person) < 0 &&
            Crew[friend].Condition == Condition.Active && Crew[friend].Stance != Stance.HoldFire && Crew[friend].Order is Order.Guard or Order.Move && !InStand(friend) &&
            Crew[friend].Location.Distance(Crew[person].Location) < Jobs.RallyReach;

        // Busy with a fight for a business.
        private bool InStand(int member) => Crew[member].Destination >= 0 && Contested(Crew[member].Destination) && !Crew[member].Travelling;

        private bool After(int member, JobKind kind, Aim aim, int who, int family) =>
            Tasks[member].Active && Tasks[member].Aim == aim && Tasks[member].Kind == kind && Tasks[member].Who == who && Crew[member].Family == family;

        private bool GunmanAfter(JobKind kind, int person, int family)
        {
            for (int i = 0; i < Crew.Length; i++) if (After(i, kind, Aim.Person, person, family) && armed[i]) return true;
            return false;
        }

        // ---------------------------------------------------------------- orders
        /// <summary>Send a soldier after a rival, or to guard a friend. He follows the target wherever it goes.</summary>
        public Obstacle StartJobOn(int member, JobKind kind, int person)
        {
            var obstacle = CheckPerson(member, kind, person);
            if (obstacle != Obstacle.None) return obstacle;
            bool first = true;
            for (int i = 0; i < Crew.Length; i++) if (After(i, kind, Aim.Person, person, Crew[member].Family)) first = false;
            Employ(member, new JobTask { Active = true, Kind = kind, Aim = Aim.Person, Who = person }, Crew[person].Location);
            if (first && Crew[person].Family == 0 && Crew[member].Family > 0) News = War.Names[Crew[member].Family] + " men are coming for " + Crew[person].Nickname + "!";
            return Obstacle.None;
        }

        private void Employ(int member, in JobTask task, Point goal)
        {
            ref var actor = ref Crew[member];
            LeavePost(ref actor);
            DropChase(member);
            actor.Order = Order.Job;
            actor.Destination = -1;
            actor.Goal = goal;
            actor.Travelling = true;
            Tasks[member] = task;
        }

        private void Quit(int member)
        {
            foe[member] = -1;
            Calm(member);
            if (Crew[member].Order != Order.Job) return;
            Tasks[member] = default;
            Crew[member].Order = Order.Move;
            Crew[member].Travelling = false;
            Crew[member].Goal = Crew[member].Location;
        }

        // Everybody who went after this person or truck is free again.
        private void QuitAll(Aim aim, int who, int family)
        {
            for (int i = 0; i < Crew.Length; i++)
                if (Tasks[i].Active && Tasks[i].Aim == aim && Tasks[i].Who == who && Crew[i].Family == family && Tasks[i].Kind != JobKind.Protect) Quit(i);
        }

        // ---------------------------------------------------------------- every tick
        private void UpdateContracts()
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                if (Crew[i].Condition == Condition.Held) Lead(i);
                if (!Tasks[i].Active || Crew[i].Condition != Condition.Active) continue;
                if (Tasks[i].Aim == Aim.Person) Follow(i);
                else if (Tasks[i].Aim == Aim.Truck) Wait(i);
                else if (Tasks[i].Aim == Aim.Resident && RideOf(i) >= 0) Head(i, Residents[Tasks[i].Who].Location);
                else if (Tasks[i].Aim == Aim.Resident) Visit(i);
            }
            StreetFights();
            for (int f = 0; f < Families.Length; f++)
                if (Grudge[f] >= 0 && (Clock.Ticks >= grudgeEnds[f] || AtPeace(f, Crew[Grudge[f]].Family))) Grudge[f] = -1;
        }

        // In a car a soldier can only tell the driver where the target is now. Everything else waits for the street.
        private void Head(int member, Point goal)
        {
            Crew[member].Goal = goal;
            Crew[member].Travelling = true;
        }

        private void Follow(int member)
        {
            ref var task = ref Tasks[member];
            ref var actor = ref Crew[member];
            int person = task.Who;
            if (task.Kind == JobKind.Protect) { Shadow(member, person); return; }
            int family = actor.Family;
            if (foe[member] >= 0) return;                                  // the fight decides from here
            if (Crew[person].Condition != Condition.Active || task.Kind != JobKind.Talk && AtPeace(family, Crew[person].Family))
            {
                if (family == 0) News = Crew[person].Nickname + " is out of reach. " + actor.Nickname + " called it off.";
                QuitAll(Aim.Person, person, family);
                return;
            }
            if (InStand(person)) return;                                   // wait until the fight at the door is over
            if (RideOf(person) >= 0) { Chase(member, person); return; }
            if (RideOf(member) >= 0) { Head(member, Crew[person].Location); return; }
            float reach = task.Kind == JobKind.Kill && armed[member] ? Jobs.GunReach : task.Kind is JobKind.Threaten or JobKind.Talk ? 1.6f : Tactics.PunchReach * 1.4f;
            bool close = actor.Location.Distance(Crew[person].Location) <= reach;
            if (task.Kind == JobKind.Threaten && (close || task.Started > 0)) { Menace(member, person); return; }
            if (task.Kind == JobKind.Talk && (close || task.Started > 0)) { Chat(member, person); return; }
            actor.Goal = Crew[person].Location;
            actor.Travelling = !close;
            if (close) Attack(member, person);
        }

        // A bodyguard stays two steps behind and throws himself at whoever attacks.
        private void Shadow(int member, int person)
        {
            ref var actor = ref Crew[member];
            if (Crew[person].Condition != Condition.Active) { Quit(member); return; }
            if (foe[member] >= 0) return;
            if (RideOf(member) >= 0) { Head(member, Crew[person].Location); return; }
            for (int i = 0; i < Crew.Length; i++)
                if (foe[i] == person && Crew[i].Condition == Condition.Active) { Confront(member, i, 0); return; }
            var at = Crew[person].Location;
            float metres = actor.Location.Distance(at);
            if (metres < 1.7f || metres < 2.6f && !actor.Travelling) { actor.Travelling = false; actor.Goal = actor.Location; return; }
            actor.Goal = at;
            actor.Travelling = true;
        }

        // A quiet word. A frightened man leaves his post and goes home.
        private void Menace(int member, int person)
        {
            ref var task = ref Tasks[member];
            int now = (int)Clock.Ticks, family = Crew[member].Family;
            Crew[member].Travelling = false;
            Crew[member].Goal = Crew[member].Location;
            if (task.Started == 0) { Begin(member, person); return; }
            if (now < task.Ends) return;
            bool success = Roll(ChancePerson(member, JobKind.Threaten, person, Mates(member)));
            File(member, JobKind.Threaten, person, success);
            QuitAll(Aim.Person, person, family);
            if (success)
            {
                Families[family].Respect += Jobs.Jobs[(int)JobKind.Threaten].Respect;
                SendHome(person);
                if (family == 0) News = Crew[person].Nickname + " turned pale and walked off the job.";
                else if (Crew[person].Family == 0) News = "Somebody scared " + Crew[person].Nickname + " off the street.";
            }
            else
            {
                if (family == 0) News = Crew[person].Nickname + " laughed, and then swung.";
                Confront(person, member, 0);
                Confront(member, person, Jobs.SurpriseTicks);
            }
        }

        // Heat, witnesses and bad blood start with the first blow, once per group.
        private void Begin(int member, int person)
        {
            ref var task = ref Tasks[member];
            int now = (int)Clock.Ticks, family = Crew[member].Family;
            var job = Jobs.Jobs[(int)task.Kind];
            bool known = false;
            for (int i = 0; i < Crew.Length; i++) if (i != member && After(i, task.Kind, Aim.Person, person, family) && Tasks[i].Started > 0) known = true;
            task.Started = now;
            task.Ends = now + job.Ticks;
            if (known) return;
            AddHeat(family, job.Heat);
            Strain(family, Crew[person].Family, job.Tension);
            if (Roll(job.Witness)) Alarm(MarkNear(Crew[person].Location), family, member, task.Kind, -1, Crew[person].Location);
        }

        private void Attack(int member, int person)
        {
            // Whoever shot at the car already has made the noise.
            if (Cars == null || Tasks[member].Started == 0) Begin(member, person);
            // An unarmed man who looks into a barrel usually raises his hands.
            if (Tasks[member].Kind == JobKind.Kidnap && armed[member] && !armed[person] && Friends(person) == 0 && Roll(Jobs.SurrenderPercent))
            {
                Succeeded(member, person);
                return;
            }
            Confront(member, person, 0);
            if (foe[person] < 0) Confront(person, member, Jobs.SurpriseTicks);
            for (int i = 0; i < Crew.Length; i++)
                if (i != person && Crew[i].Family == Crew[person].Family && foe[i] < 0 && Helps(i, person)) Confront(i, member, Jobs.SurpriseTicks * 3 / 2);
        }

        private void Confront(int member, int rival, int delay)
        {
            if (RideOf(member) >= 0) return;                               // nobody fights on foot with a door in the way
            foe[member] = rival;
            ref var fighter = ref Fighters[member];
            Calm(member);
            int ready = (int)Clock.Ticks + delay;
            fighter.NextShot = Math.Max(fighter.NextShot, ready);
            fighter.NextPunch = Math.Max(fighter.NextPunch, ready);
        }

        // ---------------------------------------------------------------- the fight
        private void StreetFights()
        {
            bool fighting = false;
            for (int i = 0; i < Crew.Length; i++)
            {
                int rival = foe[i];
                if (rival < 0) continue;
                if (!StillFighting(i, rival)) { Part(i); continue; }
                fighting = true;
                if (UsesGun(i)) Gunfight(i, rival);
                else Brawl(i, rival);                                    // every tick, so a man who steps back is followed between blows
            }
            if (!fighting) return;
            ApplyHits();
            for (int i = 0; i < Crew.Length; i++) if (foe[i] >= 0 && Tasks[i].Active && Tasks[i].Aim == Aim.Person) Judge(i);
        }

        private bool StillFighting(int member, int rival) =>
            Crew[member].Condition == Condition.Active && Crew[rival].Condition == Condition.Active && !AtPeace(Crew[member].Family, Crew[rival].Family) &&
            !InStand(member) && RideOf(rival) < 0 && Crew[member].Location.Distance(Crew[rival].Location) < 26;

        // The opponent is gone. Hunters keep the job, everybody else returns to the post.
        private void Part(int member)
        {
            int rival = foe[member];
            foe[member] = -1;
            Calm(member);
            ref var actor = ref Crew[member];
            if (actor.Condition != Condition.Active) return;
            // Another attacker may still be on him.
            for (int i = 0; i < Crew.Length; i++)
                if (i != rival && foe[i] == member && Crew[i].Condition == Condition.Active) { Confront(member, i, 0); return; }
            bool hunter = Tasks[member].Active && Tasks[member].Aim == Aim.Person && Tasks[member].Kind != JobKind.Protect;
            if (hunter && Tasks[member].Who == rival && Crew[rival].Condition != Condition.Active) { Quit(member); return; }
            if (!hunter) actor.Travelling = actor.Location.Distance(actor.Goal) > .01f;
        }

        private void Gunfight(int member, int rival)
        {
            ref var fighter = ref Fighters[member];
            int now = (int)Clock.Ticks;
            var at = Crew[member].Location;
            var enemy = Crew[rival].Location;
            fighter.Aim = enemy;
            if (at.Distance(enemy) > Jobs.GunReach + 1)
            {
                fighter.Feet = Footwork.Dash;
                Step(member, enemy, Tactics.DashPace);
                return;
            }
            if (fighter.Feet == Footwork.Dash) fighter.Feet = Footwork.Hold;
            if (fighter.Feet == Footwork.Advance && Step(member, fighter.Post, Tactics.AdvancePace)) fighter.Feet = Footwork.Hold;
            if (now < fighter.NextShot) return;
            fighter.Shots++;
            fighter.LastShot = now;
            fighter.NextShot = now + NextShotDelay(member, Tactics.Interval);
            Shoot(-1, member, rival);
            HearStreetShot(member, at);
            // Nobody stands still in front of a gun: a step to the side after every burst.
            if (fighter.Burst == 0 && Maneuvers && OpenGround(member, enemy, -1, out var spot)) Go(member, spot, Footwork.Advance);
        }

        // Decide whether the hunter got what he came for, or has had enough.
        private void Judge(int member)
        {
            int person = Tasks[member].Who;
            if (foe[member] != person || Tasks[member].Kind is JobKind.Protect or JobKind.Threaten or JobKind.Talk) return;
            int limit = GivesUpAt(Tasks[member].Kind);
            if (Crew[person].Condition is Condition.Booked or Condition.Held) { Quit(member); return; }
            if (Crew[person].Condition != Condition.Active || Crew[person].Health * 100 <= maxHealth[person] * limit) { Succeeded(member, person); return; }
            if (Crew[member].Stance == Stance.Aggressive || Crew[member].Health * 100 > maxHealth[member] * Jobs.RetreatPercent) return;
            int family = Crew[member].Family;
            File(member, Tasks[member].Kind, person, false);
            if (family == 0) News = Crew[member].Nickname + " had to run. " + Crew[person].Nickname + " was too strong.";
            else if (Crew[person].Family == 0) News = Crew[person].Nickname + " drove off a " + War.Names[family] + " attacker.";
            Quit(member);
            SendHome(member);
        }

        private void Succeeded(int member, int person)
        {
            var kind = Tasks[member].Kind;
            int family = Crew[member].Family, other = Crew[person].Family;
            string who = Crew[person].Nickname;
            File(member, kind, person, true);
            Families[family].Respect += Jobs.Jobs[(int)kind].Respect;
            Swear(other, member);
            QuitAll(Aim.Person, person, family);
            for (int i = 0; i < Crew.Length; i++) if (foe[i] == person) foe[i] = -1;
            foe[person] = -1;
            Calm(person);
            switch (kind)
            {
                case JobKind.BeatUp:
                    if (Crew[person].Condition == Condition.Active) SendHome(person);
                    TellPeople(family, other, who + " crawled home and will remember " + Crew[member].Nickname + ".", who + " was beaten up in the street!");
                    break;
                case JobKind.BreakKnees:
                    crippled[person] = true;
                    Crew[person].Health = 0;
                    if (Crew[person].Condition == Condition.Active && !Collapse(person)) Hospital(person);
                    TellPeople(family, other, who + " will not walk for a long time.", "They broke " + who + "'s knees!");
                    break;
                case JobKind.Kidnap:
                    if (Crew[person].Condition != Condition.Active)
                    {
                        TellPeople(family, other, who + " is on the ground. Nobody pays for a man in that state.", who + " fought off a kidnapping and is badly hurt!");
                        break;
                    }
                    Abduct(member, person);
                    TellPeople(family, other, "We have " + who + ". Get home before anybody notices.", who + " was taken! Open the cellar or wait for the ransom note.");
                    break;
            }
        }

        // A hunter with a killing in mind stands behind this hit.
        private bool Hunted(int victim)
        {
            for (int i = 0; Tasks != null && i < Crew.Length; i++)
                if (Tasks[i].Active && Tasks[i].Aim == Aim.Person && Tasks[i].Kind == JobKind.Kill && Tasks[i].Who == victim && foe[i] == victim) return true;
            return false;
        }

        // Called after the collapse of a murdered soldier.
        private void Finished(int victim)
        {
            fatal[victim] = true;
            BleedOut[victim] = (int)Clock.Ticks + Rules.Frequency * 8;
            for (int i = 0; i < Crew.Length; i++)
            {
                if (!Tasks[i].Active || Tasks[i].Aim != Aim.Person || Tasks[i].Kind != JobKind.Kill || Tasks[i].Who != victim) continue;
                string name = Crew[victim].Nickname;
                int family = Crew[i].Family, other = Crew[victim].Family;
                Succeeded(i, victim);
                for (int m = 0; m < Marks.Length; m++) Frighten(m, family, 4);
                TellPeople(family, other, name + " is dead. The whole street saw whose men they were.", name + " was murdered by " + War.Names[family] + "!");
                return;
            }
        }

        private void SendHome(int member) => Assign(member, Order.Move, -1, Catalog[Crew[member].Home].Door);

        private int Mates(int member)
        {
            int count = 0;
            ref var task = ref Tasks[member];
            for (int i = 0; i < Crew.Length; i++)
                if (i != member && After(i, task.Kind, task.Aim, task.Who, Crew[member].Family) && Crew[i].Location.Distance(Crew[member].Location) < 6) count++;
            return count;
        }

        // The player hears about the family's own work and about attacks on our people.
        private void TellPeople(int family, int other, string done, string suffered)
        {
            if (family == 0) News = done;
            else if (other == 0) News = suffered;
        }

        private void File(int member, JobKind kind, int who, bool success, string words = null, Aim aim = Aim.Person) =>
            Reports[Reported++ % Remembered] = new JobReport
            {
                Kind = kind, Aim = kind == JobKind.Ambush ? Aim.Truck : aim, Who = who, Words = words, Mark = MarkNear(Crew[member].Location), Member = member, Success = success, Tick = (int)Clock.Ticks
            };

        private int MarkNear(Point at)
        {
            int best = 0;
            for (int m = 1; m < Marks.Length; m++) if (Marks[m].Door.Distance(at) < Marks[best].Door.Distance(at)) best = m;
            return best;
        }

        private void Strain(int family, int other, int tension)
        {
            if (tension == 0 || other < 0 || other == family) return;
            ref var pair = ref Pair(family, other);
            pair.Tension = Math.Min(100, pair.Tension + tension);
            if (pair.Tension >= 90) pair.State = Accord.War;
        }

        // Families remember faces.
        private void Swear(int family, int enemy)
        {
            Grudge[family] = enemy;
            grudgeEnds[family] = (int)Clock.Ticks + Jobs.GrudgeTicks;
        }

        // ---------------------------------------------------------------- prisoners
        private void Abduct(int member, int person)
        {
            LeavePost(ref Crew[person]);
            Release(ref Crew[person]);
            DropChase(person);
            if (armed[person]) { armed[person] = false; Stores[Crew[member].Family].Guns++; }    // his gun is ours now
            Crew[person].Condition = Condition.Held;
            Crew[person].ReleaseTick = (int)Clock.Ticks + Jobs.RansomTicks;
            captor[person] = member;
            Cellar[person] = -1;
            SendHome(member);
        }

        // The prisoner walks in front of a gun until the captor reaches home. Then the cellar door closes.
        private void Lead(int prisoner)
        {
            ref var actor = ref Crew[prisoner];
            if (Cellar[prisoner] < 0)
            {
                int guard = captor[prisoner];
                if (Crew[guard].Condition != Condition.Active)
                {
                    if (actor.Family == 0) News = actor.Nickname + " got away in the confusion!";
                    SetFree(prisoner);
                    return;
                }
                float metres = actor.Location.Distance(Crew[guard].Location);
                if (metres > .9f) actor.Location = actor.Location.Travel(Around(actor.Location, Crew[guard].Location), Math.Min(metres - .9f, Tactics.DashPace * Clock.Step));
                actor.Goal = actor.Location;
                int home = Crew[guard].Home;
                if (Crew[guard].Location.Distance(Catalog[home].Door) > 2) return;
                Cellar[prisoner] = home;
                actor.Location = actor.Goal = Catalog[home].Door;
                return;
            }
            if (Clock.Ticks < actor.ReleaseTick) return;
            int captors = Crew[captor[prisoner]].Family, sum = Math.Min(Purse(actor.Family), Jobs.PersonRansom);
            Spend(actor.Family, sum);
            Families[captors].Dirty += sum;
            if (actor.Family == 0) News = "We paid $" + sum + ". " + actor.Nickname + " is free again.";
            else if (captors == 0) News = War.Names[actor.Family] + " paid $" + sum + " for " + actor.Nickname + ".";
            SetFree(prisoner);
        }

        // A man with a prisoner in front of him has no time for anything else.
        private bool Leading(int member)
        {
            if (ledBy != null && ledBy[member] >= 0) return true;
            for (int i = 0; i < Crew.Length; i++) if (Crew[i].Condition == Condition.Held && Cellar[i] < 0 && captor[i] == member) return true;
            return false;
        }

        private void SetFree(int member)
        {
            Release(ref Crew[member]);
            Crew[member].Goal = Crew[member].Location;
            captor[member] = Cellar[member] = -1;
        }

        // First friend locked up at this address, or -1.
        private int Captive(int mark, int family)
        {
            if (mark >= Catalog.Length) return -1;
            bool jail = Catalog[mark].Kind == Site.Precinct;
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Family == family && (jail ? Crew[i].Condition == Condition.Booked : Crew[i].Condition == Condition.Held && Cellar[i] == mark)) return i;
            return -1;
        }

        private void BreakOut(int family, int mark)
        {
            int count = 0;
            for (int i = Captive(mark, family); i >= 0; i = Captive(mark, family)) { SetFree(i); count++; }
            if (family == 0) News = count > 1 ? "All of our people are out!" : "Our prisoner is out. Get off the street before anybody counts the cells.";
        }

        // ---------------------------------------------------------------- rivals
        // Revenge comes before business. A violent family sends a gun, a careful one sends fists.
        private bool Avenge(int family)
        {
            int enemy = Grudge[family];
            if (enemy < 0 || Crew[enemy].Condition != Condition.Active) return false;
            int leader = Gunman(family);
            if (leader < 0) leader = Idle(family);
            if (leader < 0) return false;
            var kind = !armed[leader] ? JobKind.BeatUp : War.Aggression[family] < 60 ? JobKind.BeatUp : Roll(35) ? JobKind.Kidnap : JobKind.Kill;
            if (StartJobOn(leader, kind, enemy) != Obstacle.None) return false;
            int helper = Idle(family);
            if (helper >= 0) StartJobOn(helper, kind, enemy);
            return true;
        }

        // A free soldier with a gun. The man behind the counter lends his when nobody threatens the shop.
        private int Gunman(int family)
        {
            int member = Idle(family, true);
            if (member >= 0) return member;
            member = Idle(family);
            for (int i = family * PlayerCount; member >= 0 && i < (family + 1) * PlayerCount; i++)
                if (armed[i] && Crew[i].Order == Order.Operate && !Contested(Crew[i].Destination) && foe[i] < 0 && GiveGun(i, false) && GiveGun(member, true)) return member;
            return -1;
        }

        // Nobody leaves a brother in a cell when there is a gun to spare.
        private bool FreeOurOwn(int family)
        {
            int leader = Gunman(family);
            if (leader < 0) return false;
            for (int s = 0; s < Catalog.Length; s++)
                if (Catalog[s].Kind != Site.Precinct && Captive(s, family) >= 0 && StartJob(leader, JobKind.Rescue, s) == Obstacle.None) return true;
            return false;
        }

        private bool RobDelivery(int family)
        {
            if (!Roll(30)) return false;
            int leader = Gunman(family);
            if (leader < 0) return false;
            int t = Prey(family, leader);
            return t >= 0 && StartAmbush(leader, t) == Obstacle.None;
        }
    }
}
