using System;

namespace MafiaSim.Core
{
    /// <summary>Jobs, equipment and protection. Every family uses the same rules and the same commands.</summary>
    public sealed partial class DistrictSimulation
    {
        private const int Remembered = 16;          // finished jobs kept for the street view

        /// <summary>Job tuning, or null in scenarios without jobs. Without jobs every soldier carries a gun.</summary>
        public JobRules Jobs { get; private set; }
        /// <summary>Addresses that jobs can be aimed at. The first entries are the sites of <see cref="Catalog"/>.</summary>
        public Mark[] Marks { get; private set; }
        /// <summary>Equipment in store per family.</summary>
        public Armoury[] Stores { get; private set; }
        /// <summary>Current job per crew member.</summary>
        public JobTask[] Tasks { get; private set; }
        /// <summary>Latest finished jobs, written in a circle.</summary>
        public JobReport[] Reports { get; private set; }
        /// <summary>Number of jobs finished since the start.</summary>
        public int Reported { get; private set; }
        /// <summary>Whether the fight at a site is a raid for loot instead of a takeover.</summary>
        public bool[] Raiding { get; private set; }

        private bool[] armed, fatal;
        private int[] fear;                         // family + mark * 3
        private uint dice;

        // ---------------------------------------------------------------- setup
        /// <summary>Switch on jobs and equipment. Call once, after the war and the street services.</summary>
        public void EnableJobs(JobRules rules)
        {
            if (Jobs != null || War == null || Tactics == null) throw new ArgumentException("Jobs need a tactical family charter.");
            rules.Validate();
            Jobs = rules;
            dice = rules.Seed;
            Marks = new Mark[Catalog.Length + rules.Shops.Length];
            for (int s = 0; s < Catalog.Length; s++)
                Marks[s] = new Mark
                {
                    Kind = MarkKind.Business, Name = Catalog[s].Name, Door = Catalog[s].Door, Nerve = rules.ManagerNerve, Fee = rules.ManagerFee,
                    Keeper = Person(rules.Managers != null && s < rules.Managers.Length ? rules.Managers[s] : "The manager", out string trade), Trade = trade, Protector = -1, Holder = -1, Bomber = -1
                };
            for (int k = 0; k < rules.Shops.Length; k++)
            {
                var shop = rules.Shops[k];
                Marks[Catalog.Length + k] = new Mark
                {
                    Kind = shop.Kind, Name = shop.Name, Keeper = Person(shop.Keeper, out string trade), Trade = trade, Door = shop.Door, Nerve = shop.Nerve, Fee = shop.Fee,
                    Protector = shop.Protector, Holder = -1, Bomber = -1, Stock = shop.Kind == MarkKind.Smuggler ? rules.SmugglerGuns : 0
                };
            }
            fear = new int[Marks.Length * 3];
            // Whoever pays at the start has a reason to, but the fear fades unless somebody comes by.
            for (int m = Catalog.Length; m < Marks.Length; m++)
                if (Marks[m].Protector >= 0) fear[m * 3 + Marks[m].Protector] = Math.Min(100, Marks[m].Nerve + HabitFear);
            Tasks = new JobTask[Crew.Length];
            Reports = new JobReport[Remembered];
            Raiding = new bool[Catalog.Length];
            armed = new bool[Crew.Length];
            fatal = new bool[Crew.Length];
            OpenContracts();
            Stores = new Armoury[Families.Length];
            for (int f = 0; f < Families.Length; f++)
            {
                Stores[f].Guns = rules.StartingGuns[f];
                ArmBest(f);
            }
            if (Emergency != null) Witnesses = NoWitnesses(Marks.Length);
            News = "Guns are scarce. Without one a soldier fights with bare fists.";
        }

        private const int HabitFear = 20;           // fear above the nerve of an address that already pays when the game starts

        // Catalogs write "Alfonso Rizzo, distiller". The trade is optional.
        private static string Person(string text, out string trade)
        {
            int comma = text == null ? -1 : text.IndexOf(',');
            trade = comma < 0 ? null : text.Substring(comma + 1).Trim();
            return comma < 0 ? text : text.Substring(0, comma).Trim();
        }

        // ---------------------------------------------------------------- questions
        /// <summary>Whether a soldier carries a gun.</summary>
        public bool Armed(int member) => Jobs == null || armed[member];
        /// <summary>How much the keeper of an address fears a family, 0 to 100.</summary>
        public int Fear(int mark, int family) => fear[mark * 3 + family];
        /// <summary>Whether an address is wrecked or burnt out.</summary>
        public bool Shut(int mark) => Jobs != null && Marks[mark].ClosedUntil > Clock.Ticks;
        /// <summary>Family that owns the business at an address, or -1 for an independent.</summary>
        public int Holding(int mark) => mark < Catalog.Length ? Buildings[mark].Owner : -1;
        /// <summary>Name of any address.</summary>
        public string PlaceName(int mark) => mark < Catalog.Length ? Catalog[mark].Name : Marks[mark].Name;
        /// <summary>Money a family can spend where nobody asks for receipts.</summary>
        public int Purse(int family) => Families[family].Clean + Families[family].Dirty;
        /// <summary>The smuggler's address, or -1.</summary>
        public int Smuggler => FindMark(MarkKind.Smuggler);
        private bool Contested(int mark) => mark < Catalog.Length && Challenger[mark] >= 0;
        private int FindMark(MarkKind kind)
        {
            for (int i = Marks == null ? 0 : Catalog.Length; Marks != null && i < Marks.Length; i++) if (Marks[i].Kind == kind) return i;
            return -1;
        }

        /// <summary>Fear a keeper must feel before paying this family. Another family's customers need more persuasion.</summary>
        public int FearNeeded(int mark, int family)
        {
            ref var target = ref Marks[mark];
            int need = target.Nerve;
            if (target.QuietUntil > Clock.Ticks) need -= 20;       // a keeper on the payroll wants to stay a friend
            if (target.Protector >= 0 && target.Protector != family) need = Math.Max(need, Math.Min(95, Fear(mark, target.Protector) + 10));
            return Math.Max(5, need);
        }

        // Which jobs make sense at which address, before asking about people or equipment.
        private bool Fits(JobKind kind, int mark)
        {
            if (kind == JobKind.Talk) return true;                                      // everybody has two ears
            if (kind is JobKind.BuyGun or JobKind.BuyBomb or JobKind.BuyPetrol) return Marks[mark].Kind == MarkKind.Smuggler;
            if (kind is JobKind.Protect or JobKind.Ambush) return false;                // these follow a person or a truck
            if (Marks[mark].Kind == MarkKind.Smuggler) return false;
            if (mark >= Catalog.Length) return kind != JobKind.RobArmoury;
            return Catalog[mark].Kind switch
            {
                Site.Precinct => kind is JobKind.Bribe or JobKind.RobArmoury,
                Site.Hospital or Site.Compound => false,
                _ => kind != JobKind.RobArmoury
            };
        }

        /// <summary>First reason why a soldier cannot take a job, or None.</summary>
        public Obstacle Check(int member, JobKind kind, int mark)
        {
            if (Jobs == null || Result != Outcome.Playing || (uint)member >= Crew.Length || (uint)mark >= Marks.Length || Crew[member].Condition != Condition.Active)
                return Obstacle.Unavailable;
            int family = Crew[member].Family;
            if (kind == JobKind.Rescue ? Captive(mark, family) < 0 : !Fits(kind, mark)) return Obstacle.WrongPlace;
            var place = Standing(kind, mark, family);
            if (place != Obstacle.None) return place;
            var job = Jobs.Jobs[(int)kind];
            if (job.Gun && !armed[member] && !GunmanOn(kind, mark, family)) return Obstacle.NeedsGun;
            if (job.Bomb && Stores[family].Bombs < 1) return Obstacle.NeedsBomb;
            if (job.Petrol && Stores[family].Petrol < 1) return Obstacle.NeedsPetrol;
            if (kind == JobKind.BuyGun && Marks[mark].Stock < 1) return Obstacle.SoldOut;
            if (Purse(family) < PriceOf(kind, mark)) return Obstacle.NeedsMoney;
            if (kind == JobKind.Raid && Holding(mark) >= 0 && Crew[member].Stance == Stance.HoldFire) return Obstacle.HoldingFire;
            return job.Tier == JobTier.Supply && Occupied(member, kind, mark, family) ? Obstacle.SomebodyElse : Obstacle.None;
        }

        // The state of the address and of the person behind the counter.
        private Obstacle Standing(JobKind kind, int mark, int family)
        {
            ref var target = ref Marks[mark];
            int owner = Holding(mark);
            if (kind == JobKind.Rescue) return Contested(mark) ? Obstacle.Contested : Obstacle.None;     // a truce does not open a cellar
            if (kind == JobKind.Talk) return target.State is KeeperState.Held or KeeperState.Dead || KeeperAway(mark) ? Obstacle.NobodyThere : Obstacle.None;
            if (owner == family) return Obstacle.OwnBusiness;
            if (owner >= 0 && AtPeace(family, owner) || target.Protector >= 0 && target.Protector != family && AtPeace(family, target.Protector)) return Obstacle.Truce;
            if (kind == JobKind.Torture) 
                return target.State == KeeperState.Held && target.Holder == family && (Residents == null || Residents[keepers[mark]].Place == Whereabouts.Cellar) ? Obstacle.None : Obstacle.NeedsCaptive;
            if (Contested(mark) && !(kind == JobKind.Raid && Challenger[mark] == family)) return Obstacle.Contested;
            if (mark < Catalog.Length && Catalog[mark].Kind == Site.Precinct) return Obstacle.None;
            bool person = kind is JobKind.Threaten or JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap or JobKind.Extort or JobKind.Bribe || kind == JobKind.Kill && Soldier(mark) < 0;
            if (person && (target.State is KeeperState.Held or KeeperState.Dead || KeeperAway(mark))) return Obstacle.NobodyThere;
            bool building = kind is JobKind.Vandalize or JobKind.Raid or JobKind.Torch or JobKind.Bomb or JobKind.Extort;
            if (building && Shut(mark)) return Obstacle.Closed;
            if (kind == JobKind.Extort && target.Protector == family) return Obstacle.AlreadyPays;
            return kind == JobKind.Extort && Fear(mark, family) < FearNeeded(mark, family) ? Obstacle.NotAfraid : Obstacle.None;
        }

        /// <summary>Dollars a job costs at an address. Dirty money is spent first.</summary>
        public int PriceOf(JobKind kind, int mark) =>
            kind == JobKind.Bribe && mark < Catalog.Length && Catalog[mark].Kind == Site.Precinct ? Rules.BribeCost : Jobs.Jobs[(int)kind].Price;

        // A rival soldier on duty at this address, or -1. He is the first target of a killing.
        private int Soldier(int mark)
        {
            int owner = Holding(mark);
            if (owner < 0) return -1;
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Family == owner && Crew[i].Destination == mark && !Crew[i].Travelling && Crew[i].Condition == Condition.Active) return i;
            return -1;
        }

        private bool Same(int member, JobKind kind, int mark, int family) =>
            Tasks[member].Active && Tasks[member].Aim == Aim.Address && Tasks[member].Kind == kind && Tasks[member].Mark == mark && Crew[member].Family == family;

        private bool GunmanOn(JobKind kind, int mark, int family)
        {
            if (kind == JobKind.Raid && Holding(mark) >= 0)         // one gunman leads a raid, the others may bring their fists
            {
                for (int i = 0; i < Crew.Length; i++) if (Crew[i].Family == family && Crew[i].Order == Order.Takeover && Crew[i].Destination == mark && armed[i]) return true;
                return false;
            }
            for (int i = 0; i < Crew.Length; i++) if (Same(i, kind, mark, family) && armed[i]) return true;
            return false;
        }

        private bool Occupied(int member, JobKind kind, int mark, int family)
        {
            for (int i = 0; i < Crew.Length; i++) if (i != member && Same(i, kind, mark, family)) return true;
            return false;
        }

        /// <summary>Chance of success in percent. Skill and helpers raise it, nerve and guards lower it.</summary>
        public int Chance(int member, JobKind kind, int mark, int helpers)
        {
            var job = Jobs.Jobs[(int)kind];
            if (job.Chance >= 100) return 100;
            ref var actor = ref Crew[member];
            int skill = job.Skill == Skill.Muscle ? actor.Muscle : job.Skill == Skill.Charm ? actor.Charm : actor.Nerve;
            int guards = mark < Catalog.Length ? Buildings[mark].Protection : 0;
            int chance = job.Chance + (skill - 5) * Jobs.SkillPercent + helpers * Jobs.HelperPercent - guards * Jobs.GuardPercent - (Marks[mark].Nerve - 40) / 4;
            return Math.Max(5, Math.Min(97, chance));
        }

        // ---------------------------------------------------------------- orders
        /// <summary>Give a soldier a job. Several soldiers with the same job work together.</summary>
        public Obstacle StartJob(int member, JobKind kind, int mark)
        {
            var obstacle = Check(member, kind, mark);
            if (obstacle != Obstacle.None) return obstacle;
            // A raid on a family business is a firefight, so it goes through the street contest.
            if (kind == JobKind.Raid && Holding(mark) >= 0) return Challenge(member, mark, true) ? Obstacle.None : Obstacle.Contested;
            ref var actor = ref Crew[member];
            LeavePost(ref actor);
            DropChase(member);
            actor.Order = Order.Job;
            actor.Destination = -1;
            actor.Goal = Approach(member, kind, mark);
            actor.Travelling = true;
            Tasks[member] = new JobTask { Active = true, Kind = kind, Mark = mark };
            return Obstacle.None;
        }

        /// <summary>Move a gun between the store and a soldier. Nobody swaps weapons in the middle of a fight.</summary>
        public bool GiveGun(int member, bool give)
        {
            if (Jobs == null || Result != Outcome.Playing || (uint)member >= Crew.Length || armed[member] == give || Crew[member].Condition != Condition.Active ||
                Crew[member].Order == Order.Takeover) return false;
            ref var store = ref Stores[Crew[member].Family];
            if (give && store.Guns < 1) return false;
            store.Guns += give ? -1 : 1;
            armed[member] = give;
            return true;
        }

        // Spread guns from the store, strongest soldiers first.
        private void ArmBest(int family)
        {
            while (Stores[family].Guns > 0)
            {
                int pick = -1;
                for (int i = family * PlayerCount; i < (family + 1) * PlayerCount; i++)
                    if (!armed[i] && Crew[i].Condition == Condition.Active && (pick < 0 || Crew[i].Muscle > Crew[pick].Muscle)) pick = i;
                if (pick < 0 || !GiveGun(pick, true)) return;
            }
        }

        // Police keep what they find, and a dead man's gun disappears with the coat.
        private void LoseGun(int member)
        {
            if (Jobs != null) armed[member] = false;
        }

        // Helpers stand beside each other in front of the door. Torture happens at home, behind closed doors.
        private Point Approach(int member, JobKind kind, int mark)
        {
            int mates = 0;
            for (int i = 0; i < Crew.Length; i++) if (i != member && Same(i, kind, mark, Crew[member].Family)) mates++;
            float side = (mates % 2 == 0 ? .5f : -.5f) * (1 + mates);
            var door = kind == JobKind.Torture ? Catalog[Crew[member].Home].Door : Marks[mark].Door;
            return OnMulberry(door) ? new Point(door.X, door.Z + side) : new Point(door.X + side, door.Z);
        }

        // ---------------------------------------------------------------- work
        // Called every tick for a soldier who has arrived at a job.
        private void WorkJob(int member)
        {
            ref var task = ref Tasks[member];
            if (!task.Active) { Crew[member].Order = Order.Move; return; }
            if (task.Aim != Aim.Address) return;                    // people and trucks move, so UpdateContracts follows them
            int now = (int)Clock.Ticks;
            if (task.Started == 0)
            {
                task.Started = now;
                task.Ends = now + Jobs.Jobs[(int)task.Kind].Ticks;
            }
            else if (now >= task.Ends) Perform(member, task.Kind, task.Mark);
        }

        private void Perform(int member, JobKind kind, int mark)
        {
            int family = Crew[member].Family;
            var obstacle = Check(member, kind, mark);
            if (obstacle != Obstacle.None)
            {
                if (family == 0) News = Crew[member].Nickname + " called off the job. Things changed at " + PlaceName(mark) + ".";
                Dismiss(kind, mark, family);
                return;
            }
            var job = Jobs.Jobs[(int)kind];
            int helpers = 0;
            for (int i = 0; i < Crew.Length; i++) if (i != member && Same(i, kind, mark, family) && Tasks[i].Started > 0) helpers++;
            bool success = Roll(Chance(member, kind, mark, helpers));
            if (!(kind == JobKind.Bribe && mark < Catalog.Length && Catalog[mark].Kind == Site.Precinct)) Spend(family, PriceOf(kind, mark));
            AddHeat(family, success ? job.Heat : job.Heat / 2);
            Provoke(family, mark, job.Tension);
            // A keeper on the payroll keeps the neighbours quiet. A bomb raises the alarm when it goes off.
            bool seen = kind != JobKind.Bomb && Marks[mark].QuietUntil <= Clock.Ticks && Roll(job.Witness);
            int keeper = KeeperOf(mark);
            string words = Answer(kind, success, family, Fear(mark, family), keeper);
            Reports[Reported++ % Remembered] = new JobReport { Kind = kind, Mark = mark, Member = member, Success = success, Tick = (int)Clock.Ticks, Words = words };
            Dismiss(kind, mark, family);
            if (success) Succeed(member, family, kind, mark, job);
            else Fail(member, family, kind, mark);
            if (kind == JobKind.Talk && family == 0) News = Marks[mark].Keeper + ": " + words;
            // Last, so the news of a witness is not covered by the news of the job.
            if (seen) Alarm(mark, family, member, kind, keeper, Marks[mark].Door);
        }

        // Everyone on this job is free again.
        private void Dismiss(JobKind kind, int mark, int family)
        {
            for (int i = 0; i < Crew.Length; i++)
            {
                if (!Same(i, kind, mark, family)) continue;
                Tasks[i] = default;
                Crew[i].Order = Order.Move;
                Crew[i].Travelling = false;
                Crew[i].Goal = Crew[i].Location;
            }
        }

        private void Fail(int member, int family, JobKind kind, int mark)
        {
            ref var target = ref Marks[mark];
            if (kind == JobKind.Talk) return;                       // a refused conversation costs nothing
            fear[mark * 3 + family] = Math.Max(0, Fear(mark, family) - 6);
            string who = Crew[member].Nickname;
            if (kind == JobKind.Rescue && Catalog[mark].Kind == Site.Precinct)
            {
                Book(member);
                if (family == 0) News = who + " was caught at the cells and can stay there now.";
                return;
            }
            if (kind == JobKind.RobArmoury)
            {
                Book(member);
                if (family == 0) News = who + " was caught inside the precinct. The gun is gone too.";
                return;
            }
            bool guarded = mark < Catalog.Length && Buildings[mark].Protection > 0;
            if (guarded || Jobs.Jobs[(int)kind].Tier != JobTier.Basic) Hurt(member, Jobs.WoundDamage);
            if (family == 0) News = guarded ? "The guards at " + target.Name + " threw " + who + " out." : target.Keeper + " fought back. " + who + " had to leave.";
        }

        private void Succeed(int member, int family, JobKind kind, int mark, in JobDef job)
        {
            ref var target = ref Marks[mark];
            Families[family].Respect += job.Respect;
            Frighten(mark, family, job.Fear);
            if (kind is JobKind.Threaten or JobKind.BeatUp or JobKind.BreakKnees) FrightenKeeper(mark, family, job.Fear);
            if (job.CloseTicks > 0 && kind != JobKind.Bomb) target.ClosedUntil = (int)Clock.Ticks + job.CloseTicks;
            switch (kind)
            {
                case JobKind.Threaten: Tell(family, mark, target.Keeper + " understood the message.", "Somebody threatened " + target.Keeper + "."); break;
                case JobKind.BeatUp: Injure(ref target); HurtKeeper(mark, KeeperDamage, false); Tell(family, mark, target.Keeper + " took a beating and will think twice.", target.Keeper + " was beaten up."); break;
                case JobKind.Vandalize: Ruin(mark); Tell(family, mark, target.Name + " is full of broken glass.", target.Name + " was smashed up."); break;
                case JobKind.Extort: target.Protector = family; Tell(family, mark, target.Name + " now pays us $" + target.Fee + " for protection.", target.Name + " pays somebody else now."); break;
                case JobKind.Bribe: BuySilence(family, mark); break;
                case JobKind.Raid: Rob(family, mark, job.Payout); break;
                case JobKind.BreakKnees: Injure(ref target); HurtKeeper(mark, KeeperDamage, true); Tell(family, mark, target.Keeper + " will not walk for a while.", target.Keeper + " is in plaster up to the hips."); break;
                case JobKind.Kidnap: Take(member, family, mark); break;
                case JobKind.Kill: Murder(member, family, mark); break;
                case JobKind.Rescue: BreakOut(family, mark); break;
                case JobKind.Bomb: Plant(member, family, mark); break;
                case JobKind.Torch: Burn(family, mark, job.CloseTicks); break;
                case JobKind.Torture: Break(family, mark, job.Payout); break;
                case JobKind.BuyGun: target.Stock--; Stores[family].Guns++; Tell(family, mark, "One pistol, wrapped in newspaper. Give it to somebody you trust.", null); break;
                case JobKind.BuyBomb: Stores[family].Bombs++; Tell(family, mark, "A cigar box with six sticks and a clock. Carry it gently.", null); break;
                case JobKind.BuyPetrol: Stores[family].Petrol++; Tell(family, mark, "Two cans of petrol are in the boot.", null); break;
                case JobKind.RobArmoury: Stores[family].Guns += job.Payout; Tell(family, mark, "Police revolvers! " + job.Payout + " guns are in our store.", null); break;
            }
        }

        // ---------------------------------------------------------------- effects
        private void Injure(ref Mark target)
        {
            target.State = KeeperState.Hurt;
            target.BackTick = (int)Clock.Ticks + Jobs.HealTicks;
        }

        private void BuySilence(int family, int mark)
        {
            if (mark < Catalog.Length && Catalog[mark].Kind == Site.Precinct)
            {
                if (!PayCaptain(family) && family == 0) News = "The captain sees no reason to take money today.";
                return;
            }
            Marks[mark].QuietUntil = (int)Clock.Ticks + Jobs.BribeTicks;
            FrightenKeeper(mark, family, 0);                        // an envelope also buys what the keeper saw
            Tell(family, mark, Marks[mark].Keeper + " is on the payroll and will see nothing.", null);
        }

        private void Rob(int family, int mark, int payout)
        {
            payout += Plunder(mark, family);
            Families[family].Dirty += payout;
            bool crate = mark < Catalog.Length && Catalog[mark].Kind == Site.Warehouse && Roll(45);
            if (crate) Stores[family].Guns++;
            Tell(family, mark, crate ? "The freight office had $" + payout + " and a crated gun." : "We took $" + payout + " from " + Marks[mark].Name + ".", Marks[mark].Name + " was robbed.");
        }

        // Called by the street contest when raiders hold a rival business.
        private void Loot(int site, int family)
        {
            int owner = Buildings[site].Owner;
            int cash = Buildings[site].Till + Jobs.Jobs[(int)JobKind.Raid].Payout + Plunder(site, family);
            Families[family].Dirty += cash;
            Families[family].Respect += Jobs.Jobs[(int)JobKind.Raid].Respect;
            Buildings[site].Till = 0;
            bool gun = owner >= 0 && Stores[owner].Guns > 0;
            if (gun) { Stores[owner].Guns--; Stores[family].Guns++; }
            Marks[site].ClosedUntil = (int)Clock.Ticks + Jobs.Jobs[(int)JobKind.Raid].CloseTicks;
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Family == family && Crew[i].Destination == site)
                    Reports[Reported++ % Remembered] = new JobReport { Kind = JobKind.Raid, Mark = site, Member = i, Success = true, Tick = (int)Clock.Ticks };
            if (family == 0) News = "The raid brought $" + cash + (gun ? " and one of their guns." : ".");
            else if (owner == 0) News = War.Names[family] + " raided " + Catalog[site].Name + " and took $" + cash + ".";
        }

        private void Take(int member, int family, int mark)
        {
            ref var target = ref Marks[mark];
            target.State = KeeperState.Held;
            target.Holder = family;
            target.BackTick = (int)Clock.Ticks + Jobs.RansomTicks;
            if (Residents != null) Seize(keepers[mark], member);
            else SendHome(member);
            Tell(family, mark, target.Keeper + " is in our cellar. The relatives are counting money.", target.Keeper + " has vanished.");
        }

        private void Murder(int member, int family, int mark)
        {
            ref var target = ref Marks[mark];
            int soldier = Soldier(mark);
            if (soldier >= 0)
            {
                string name = Crew[soldier].Nickname;
                Swear(Crew[soldier].Family, member);
                Crew[soldier].Health = 0;
                if (!Collapse(soldier)) Hospital(soldier);
                else
                {
                    fatal[soldier] = true;                  // paramedics cannot help, the body stays for a moment
                    BleedOut[soldier] = (int)Clock.Ticks + Rules.Frequency * 8;
                }
                if (family == 0) News = "The job is done. A " + War.Names[Holding(mark)] + " soldier is dead at " + target.Name + ".";
                else if (Holding(mark) == 0) News = name + " was shot at " + target.Name + ".";
                return;
            }
            string victim = target.Keeper;
            if (Residents != null) Slay(keepers[mark]);             // that very person dies, not only the shop
            MournKeeper(mark);
            // Word travels. Every other keeper on the street hears who did it.
            for (int m = 0; m < Marks.Length; m++) if (m != mark) Frighten(m, family, 8);
            Tell(family, mark, victim + " is dead. The whole street knows who we are.", victim + " was murdered.");
        }

        private void Plant(int member, int family, int mark)
        {
            ref var target = ref Marks[mark];
            Stores[family].Bombs--;
            target.Bomber = family;
            target.FuseTick = (int)Clock.Ticks + Jobs.FuseTicks;
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Family == family && Crew[i].Condition == Condition.Active && Crew[i].Order == Order.Move && Crew[i].Location.Distance(target.Door) < 4)
                    Assign(i, Order.Move, -1, Away(target.Door, i));
            Tell(family, mark, "The clock is ticking at " + target.Name + ". Get clear!", null);
        }

        // Fourteen metres along the same sidewalk, towards the middle of the district.
        private static Point Away(Point door, int member)
        {
            float step = 14 + member % 5;
            return OnMulberry(door) ? new Point(door.X, door.Z + (door.Z > 0 ? -step : step)) : new Point(door.X + (door.X > 0 ? -step : step), door.Z);
        }

        private void Explode(int mark)
        {
            ref var target = ref Marks[mark];
            int family = target.Bomber;
            target.Bomber = -1;
            target.ClosedUntil = (int)Clock.Ticks + Jobs.Jobs[(int)JobKind.Bomb].CloseTicks;
            target.BurningUntil = (int)Clock.Ticks + Rules.Frequency * 20;
            if (mark < Catalog.Length) Buildings[mark].Till = Buildings[mark].InputStock = Buildings[mark].OutputStock = 0;
            Ruin(mark);
            for (int i = 0; i < Crew.Length; i++)
                if (Crew[i].Condition == Condition.Active && RideOf(i) < 0 && Crew[i].Location.Distance(target.Door) < Jobs.BlastRadius) Hurt(i, Jobs.BlastDamage);
            if (target.State == KeeperState.Fine)
            {
                Injure(ref target);
                HurtKeeper(mark, Jobs.BlastDamage, false);
            }
            BlastCars(target.Door, Jobs.BlastRadius, Jobs.BlastDamage, family);
            if (town != null) Scare(target.Door, town.Hearing);
            Alarm(mark, family, -1, JobKind.Bomb, KeeperOf(mark), target.Door);
            Tell(family, mark, target.Name + " blew up. They heard it in Brooklyn.", "A bomb tore through " + target.Name + "!");
        }

        private void Burn(int family, int mark, int ticks)
        {
            ref var target = ref Marks[mark];
            Stores[family].Petrol--;
            target.BurningUntil = (int)Clock.Ticks + Math.Min(ticks, Rules.Frequency * 30);
            if (mark < Catalog.Length) Buildings[mark].InputStock = Buildings[mark].OutputStock = 0;
            Ruin(mark);
            Tell(family, mark, target.Name + " is on fire.", target.Name + " is burning!");
        }

        // A broken man signs anything. The family gets the safe, and the shop if nobody else protects it.
        private void Break(int family, int mark, int payout)
        {
            ref var target = ref Marks[mark];
            Families[family].Dirty += payout;
            Free(ref target, KeeperState.Hurt);
            Unchain(KeeperOf(mark));
            target.Protector = family;
            Tell(family, mark, target.Keeper + " gave up the safe, $" + payout + ", and signed the papers.", target.Keeper + " came back in pieces.");
        }

        private void Free(ref Mark target, KeeperState state)
        {
            target.State = state;
            target.Holder = -1;
            target.BackTick = (int)Clock.Ticks + Jobs.HealTicks;
        }

        private void Hurt(int member, int damage)
        {
            Crew[member].Health = Math.Max(0, Crew[member].Health - damage);
            Fighters[member].HitTick = (int)Clock.Ticks;
            if (Crew[member].Health == 0 && !Collapse(member)) Hospital(member);
        }

        private void Frighten(int mark, int family, int amount)
        {
            int at = mark * 3 + family;
            fear[at] = Math.Min(100, fear[at] + amount);
        }

        private void Provoke(int family, int mark, int tension)
        {
            int owner = Holding(mark) >= 0 ? Holding(mark) : Marks[mark].Protector;
            if (tension == 0 || owner < 0 || owner == family) return;
            ref var pair = ref Pair(family, owner);
            pair.Tension = Math.Min(100, pair.Tension + tension);
            if (pair.Tension >= 90) pair.State = Accord.War;
        }

        // Dirty money goes first. Nobody in this line of work gives receipts.
        private void Spend(int family, int amount)
        {
            int dirty = Math.Min(Families[family].Dirty, amount);
            Families[family].Dirty -= dirty;
            Families[family].Clean -= amount - dirty;
        }

        // The player hears about the family's own jobs and about attacks on addresses that pay us.
        private void Tell(int family, int mark, string done, string suffered)
        {
            if (family == 0) News = done;
            else if (suffered != null && (Holding(mark) == 0 || Marks[mark].Protector == 0)) News = suffered;
        }

        private bool Roll(int percent)
        {
            dice = dice * 1664525 + 1013904223;
            return (dice >> 16) % 100 < percent;
        }

        // ---------------------------------------------------------------- the street over time
        private void UpdateMarks()
        {
            int now = (int)Clock.Ticks;
            for (int m = 0; m < Marks.Length; m++)
            {
                ref var target = ref Marks[m];
                if (target.Bomber >= 0 && now >= target.FuseTick) Explode(m);
                if (target.State == KeeperState.Fine || now < target.BackTick) continue;
                if (target.State == KeeperState.Held)
                {
                    // Nobody pays before the cellar door is closed.
                    if (Residents != null && Residents[keepers[m]].Place != Whereabouts.Cellar) target.BackTick = now + Rules.Frequency;
                    else Ransom(m, ref target);
                }
                else if (target.State == KeeperState.Dead && Residents != null) Inherit(m);
                else target.State = KeeperState.Fine;
            }
            int smuggler = Smuggler;
            if (smuggler >= 0 && now % Jobs.RestockTicks == 0 && Marks[smuggler].Stock < Jobs.SmugglerGuns) Marks[smuggler].Stock++;
        }

        private void Ransom(int mark, ref Mark target)
        {
            int family = target.Holder, sum = Jobs.Jobs[(int)JobKind.Kidnap].Payout;
            Families[family].Dirty += sum;
            Free(ref target, KeeperState.Hurt);
            Unchain(KeeperOf(mark));
            Tell(family, mark, "The ransom came in, $" + sum + ". " + target.Keeper + " is home again.", target.Keeper + " is back. Somebody paid.");
        }

        // Runs once per trade cycle.
        private void CollectProtection()
        {
            bool payday = Clock.Ticks / Rules.Cycle % Jobs.CollectionCycles == 0;
            int income = 0;
            for (int m = 0; m < Marks.Length; m++)
            {
                ref var target = ref Marks[m];
                for (int f = 0; f < 3; f++) fear[m * 3 + f] = Math.Max(0, fear[m * 3 + f] - Jobs.FearDecay);
                int family = target.Protector;
                if (family < 0) continue;
                if (Holding(m) == family) { target.Protector = -1; continue; }
                if (Fear(m, family) < target.Nerve / 2)
                {
                    target.Protector = -1;
                    if (family == 0) News = target.Keeper + " is no longer afraid and stopped paying.";
                    continue;
                }
                if (!payday || Shut(m) || target.State is KeeperState.Dead or KeeperState.Held) continue;
                Families[family].Dirty += target.Fee;
                if (family == 0) income += target.Fee;
            }
            if (income > 0) News = "Protection money came in, $" + income + ".";
        }

        // ---------------------------------------------------------------- rivals
        // One job per planning round, with the same checks, prices and risks as the player.
        private void PlanJobs(int family)
        {
            ArmBest(family);
            // Beaten soldiers see a doctor before they work again.
            for (int i = family * PlayerCount; i < (family + 1) * PlayerCount; i++)
                if (Crew[i].Health * 100 < maxHealth[i] * Jobs.BeatenHealth && foe[i] < 0 && Crew[i].Condition == Condition.Active && Spare(i)) Treat(i);
            int member = Idle(family);
            if (member < 0) return;
            int drive = War.Aggression[family], guns = Stores[family].Guns;
            for (int i = family * PlayerCount; i < (family + 1) * PlayerCount; i++) if (armed[i]) guns++;
            int smuggler = Smuggler;
            if (smuggler >= 0 && guns < 4 && Purse(family) > Jobs.Jobs[(int)JobKind.BuyGun].Price + War.Fee && StartJob(member, JobKind.BuyGun, smuggler) == Obstacle.None) return;
            if (FreeOurOwn(family)) return;
            if (SilenceWitness(family, member)) return;
            if (Families[family].Heat >= Rules.RaidHeat - 10) return;          // lie low
            if (Avenge(family)) return;
            if (drive >= 60 && RobDelivery(family)) return;
            if (drive >= 60 && Strike(member, family, smuggler)) return;
            int target = BestShop(family);
            if (target < 0) return;
            if (StartJob(member, JobKind.Extort, target) == Obstacle.None) return;
            StartJob(member, drive >= 60 ? JobKind.BeatUp : JobKind.Threaten, target);
        }

        // A violent family burns what pays its enemy.
        private bool Strike(int member, int family, int smuggler)
        {
            if (Economy != null) return Starve(member, family, smuggler);
            for (int m = Catalog.Length; m < Marks.Length; m++)
            {
                int enemy = Marks[m].Protector;
                if (enemy < 0 || enemy == family || Relation(family, enemy).State != Accord.War) continue;
                if (StartJob(member, JobKind.Torch, m) == Obstacle.None) return true;
                return smuggler >= 0 && Purse(family) > War.Fee * 2 && StartJob(member, JobKind.BuyPetrol, smuggler) == Obstacle.None ||
                    StartJob(member, JobKind.Vandalize, m) == Obstacle.None;
            }
            return false;
        }

        // With a goods economy the fire goes where it hurts: to the supplier of the enemy's shops.
        private bool Starve(int member, int family, int smuggler)
        {
            int target = BestFire(family);
            if (target < 0) return false;
            if (StartJob(member, JobKind.Torch, target) == Obstacle.None) return true;
            return smuggler >= 0 && Purse(family) > War.Fee * 2 && Stores[family].Petrol < 1 && StartJob(member, JobKind.BuyPetrol, smuggler) == Obstacle.None ||
                StartJob(member, JobKind.Vandalize, target) == Obstacle.None;
        }

        private int Idle(int family, bool gun = false)
        {
            for (int i = (family + 1) * PlayerCount - 1; i >= family * PlayerCount; i--)
                if (Crew[i].Condition == Condition.Active && !Crew[i].Travelling && Chasing(i) < 0 && foe[i] < 0 && (!gun || armed[i]) && Spare(i)) return i;
            return -1;
        }

        // One guard and one operator per business are enough while nobody attacks it.
        private bool Spare(int member)
        {
            int site = Crew[member].Destination;
            if (Leading(member)) return false;
            return Crew[member].Order switch
            {
                Order.Move => true,
                Order.Guard => Challenger[site] < 0 && Buildings[site].Protection > 1,
                Order.Operate => Challenger[site] < 0 && Buildings[site].Staff > 1,
                _ => false
            };
        }

        // The shop closest to giving in. Independents come first, then customers of families without a truce.
        private int BestShop(int family)
        {
            int best = -1, easiest = int.MaxValue;
            for (int m = Catalog.Length; m < Marks.Length; m++)
            {
                if (Marks[m].Kind == MarkKind.Smuggler || Marks[m].Protector == family || Shut(m) || Marks[m].State is KeeperState.Dead or KeeperState.Held) continue;
                if (Marks[m].Protector >= 0 && AtPeace(family, Marks[m].Protector)) continue;
                int work = FearNeeded(m, family) - Fear(m, family) + (int)Marks[m].Door.Distance(Catalog[Crew[family * PlayerCount].Home].Door) / 4 - (Economy == null ? 0 : Appetite(family, m));
                if (work < easiest) { easiest = work; best = m; }
            }
            return best;
        }

        // ---------------------------------------------------------------- walking
        private const float Corner = 7.8f, Walkway = 6.2f;         // metres from a street centre to the house fronts and to the sidewalk

        private static bool OnMulberry(Point p) => Math.Abs(p.X) < Corner;

        // Shops on the cross street are reached round the corner, never through the houses.
        private Point Route(Point from, Point to)
        {
            if (town != null) return GridRoute(from, to);
            bool straight = OnMulberry(from) && OnMulberry(to) || Math.Abs(from.Z) < Corner && Math.Abs(to.Z) < Corner;
            if (straight) return to;
            var side = OnMulberry(from) ? to : from;
            return Last(from, new Point(side.X < 0 ? -Walkway : Walkway, side.Z), to);
        }

        // Standing on the corner of the walkway already: the last steps go straight to a door set back from the street.
        private static Point Last(Point from, Point corner, Point to) => from.Distance(corner) < .05f ? to : corner;
    }
}
