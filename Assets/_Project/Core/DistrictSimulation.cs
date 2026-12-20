using System;

namespace MafiaSim.Core
{
    /// <summary>Fixed-step economy and street orders for one Little Italy block.</summary>
    public sealed partial class DistrictSimulation
    {
        public readonly SimClock Clock;
        public readonly BuildingArchetypeDef[] Catalog;
        public readonly BuildingInstance[] Buildings;
        public readonly CharacterRecord[] Crew;
        public readonly Shipment[] Trucks;
        public readonly Rules Rules;
        public FamilyLedger[] Families = new FamilyLedger[1];
        /// <summary>Rossi account, retained for the single-family charter.</summary>
        public ref FamilyLedger Ledger => ref Families[0];
        /// <summary>Latest outcome of the district charter.</summary>
        public Outcome Result { get; private set; }
        /// <summary>Last street event. Text comes from a fixed set of messages.</summary>
        public string News { get; private set; }
        /// <summary>Current completed deliveries.</summary>
        public int Deliveries { get; private set; }
        private readonly Action tick;

        /// <summary>Constructs a new family with a private copy of each mutable record.</summary>
        public DistrictSimulation(Rules rules, BuildingArchetypeDef[] sites, CharacterRecord[] people, int clean)
        {
            rules.Validate();
            if (clean < 0 || sites.Length == 0 || people.Length == 0) throw new ArgumentException("Empty charter");
            Rules = rules;
            Clock = new SimClock(rules.Frequency);
            tick = Tick;
            Catalog = (BuildingArchetypeDef[])sites.Clone();
            Buildings = new BuildingInstance[sites.Length];
            Crew = (CharacterRecord[])people.Clone();
            Ledger = new FamilyLedger { Clean = clean, CompoundTier = 1, Captain = Corruption.Neutral };
            int trips = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                var kind = Catalog[i].Kind;
                Buildings[i].Owner = kind == Site.Hospital || kind == Site.Precinct ? -1 : 0;
                if (Buildings[i].Owner >= 0) Ledger.Turf++;
                if (Catalog[i].Input != Goods.None) trips++;
            }
            Trucks = new Shipment[trips];
            int route = 0;
            for (int i = 0; i < Catalog.Length; i++)
            {
                Goods goods = Catalog[i].Input;
                if (goods == Goods.None) continue;
                int depot = Find(goods == Goods.Liquor ? Site.Distillery : Site.Warehouse);
                if (depot < 0 || depot == i) throw new ArgumentException("No valid supplier");
                int bay=0;
                for(int j=0;j<route;j++)if(Trucks[j].Source==depot)bay++;
                var loading=Curb(depot);
                var origin=new Point(loading.X,loading.Z-bay*5.2f);
                Trucks[route++] = new Shipment { Source = depot, Destination = i, Location = origin, LoadingBay=origin };
            }
            News = "Open the still and the club. Collect the take, then wash it at a shop.";
        }

        /// <summary>Returns the first site matching a district service.</summary>
        public int Find(Site kind)
        {
            for (int i = 0; i < Catalog.Length; i++) if (Catalog[i].Kind == kind) return i;
            return -1;
        }

        /// <summary>Feeds wall time to the one simulation clock.</summary>
        public void Advance(double seconds)
        {
            if (Result == Outcome.Playing) Clock.Advance(seconds, tick);
        }

        /// <summary>Orders can be queued while paused, but never execute until the next tick.</summary>
        public bool Assign(int member, Order job, int site, Point location)
        {
            if (Result != Outcome.Playing || (uint)member >= Crew.Length || Crew[member].Condition != Condition.Active)
                return false;
            if (job == Order.Job) return false;                     // jobs have their own checks in StartJob
            if (job == Order.Takeover) return Challenge(member,site);
            if (job != Order.Move && ((uint)site >= Catalog.Length || Buildings[site].Owner != Crew[member].Family))
                return false;
            if (job == Order.Operate && Catalog[site].Input == Goods.None) return false;
            ref var actor = ref Crew[member];
            actor.Order = job;
            actor.Destination = job == Order.Move ? -1 : site;
            actor.Goal = job == Order.Move ? location : Catalog[site].Door;
            actor.Travelling = true;
            DropChase(member);
            if(Tactics!=null && job==Order.Guard)Deploy(member);
            return true;
        }

        /// <summary>Pay to stop an investigation before a raid arrives.</summary>
        public bool Bribe() => PayCaptain(0);
        private bool PayCaptain(int family)
        {
            ref var Ledger=ref Families[family];
            if (Result != Outcome.Playing || (Jobs == null ? Ledger.Clean : Purse(family)) < Rules.BribeCost || Ledger.Heat == 0) return false;
            if (Jobs == null) Ledger.Clean -= Rules.BribeCost;
            else Spend(family, Rules.BribeCost);               // the captain does not ask where the envelope comes from
            Ledger.Heat = Math.Max(0, Ledger.Heat - Rules.BribeReduction);
            Ledger.Captain = Corruption.Bribed;
            Ledger.Police = Response.Quiet;
            if(family==0) News = "The captain buried the report. Attention reduced.";
            return true;
        }

        /// <summary>Pay bail for one booked crew member.</summary>
        public bool PostBail(int member)
        {
            if (Result != Outcome.Playing || (uint)member >= Crew.Length ||
                Crew[member].Condition != Condition.Booked) return false;
            ref var Ledger=ref Families[Crew[member].Family];
            if(Ledger.Clean<Rules.Bail)return false;
            Ledger.Clean -= Rules.Bail;
            Release(ref Crew[member]);
            News = "Bail posted. Your soldier is back on the street.";
            return true;
        }

        private void Tick()
        {
            if(Tactics!=null)Diplomacy();
            if(War!=null) PlanFamilies();
            for (int i = 0; i < Buildings.Length; i++)
            {
                Buildings[i].Staff = 0;
                Buildings[i].Protection = 0;
            }
            for (int i = 0; i < Crew.Length; i++)
            {
                if(Crew[i].Condition==Condition.Recovering && Clock.Ticks>=Crew[i].ReleaseTick)
                {
                    Crew[i].Health=maxHealth[i];
                    ReportForDuty(i);
                }
                Work(i);
            }
            if(War!=null) ResolveBlocks();
            if(Jobs!=null) UpdateMarks();
            if(Emergency!=null) Services();
            for (int i = 0; i < Trucks.Length; i++) Drive(ref Trucks[i]);
            if (Clock.Ticks % Rules.Cycle == 0)
            {
                for(int f=0;f<Families.Length;f++)
                    Families[f].Heat=Math.Max(0,Families[f].Heat-Rules.HeatDecay-CompoundDecay(f));
                for (int i = 0; i < Catalog.Length; i++) Trade(i);
                if(Jobs!=null) CollectProtection();
            }
            for(int f=0;f<Families.Length;f++) Police(f);
            if (Wins(0)) Result = Outcome.Established;
            else if(War!=null&&(Wins(1)||Wins(2))) Result=Outcome.Outmaneuvered;
            else if (Ledger.Heat >= 100) Result = Outcome.Seized;
            else if (Clock.Ticks >= Rules.Deadline) Result = Outcome.Deadline;
            if (Result != Outcome.Playing) Clock.SetSpeed(0);
        }

        private void Work(int member)
        {
            ref var actor=ref Crew[member];
            if (actor.Condition != Condition.Active)
            {
                if (Clock.Ticks >= actor.ReleaseTick) Release(ref actor);
                return;
            }
            if (actor.Travelling)
            {
                actor.Location = actor.Location.Travel(Route(actor.Location, actor.Goal), actor.Pace * Clock.Step);
                if (actor.Location.Distance(actor.Goal) > .001f) return;
                actor.Travelling = false;
            }
            if (actor.Order == Order.Job) { WorkJob(member); return; }
            if (actor.Order == Order.Move || actor.Order==Order.Takeover) return;
            ref var Ledger=ref Families[actor.Family];
            ref var shop = ref Buildings[actor.Destination];
            if (actor.Order == Order.Guard) shop.Protection++;
            if (actor.Order == Order.Operate) shop.Staff++;
            if (actor.Order != Order.Collect) return;
            if (shop.Till > 0)
            {
                if (Catalog[actor.Destination].Suspicion > 0) Ledger.Dirty += shop.Till;
                else Ledger.Clean += shop.Till;
                Ledger.Respect++;
                if(actor.Family==0)News = "Collection complete. The money is in the family ledger.";
                shop.Till = 0;
            }
            else if(actor.Family==0)News = "Empty till. Assign an operator and check incoming goods.";
            actor.Order = Order.Guard;
            if(Tactics!=null)Deploy(member);
        }

        private Point Curb(int id)
        {
            Point door = Catalog[id].Door;
            return new Point(door.X * .26f, door.Z);
        }

        private void Drive(ref Shipment truck)
        {
            ref var source = ref Buildings[truck.Source];
            ref var recipient = ref Buildings[truck.Destination];
            var depot = truck.LoadingBay;
            var shop = Curb(truck.Destination);
            bool outbound = truck.Load != 0;
            Point next = outbound ? shop : depot;
            // Each lane runs along the avenue. Trucks cross to the unloading bay only at the destination.
            if (Math.Abs(next.Z - truck.Location.Z) > .001f) next = new Point(truck.Location.X, next.Z);
            truck.Location = truck.Location.Travel(next, Rules.TruckSpeed * Clock.Step);
            if (truck.Location.Distance(outbound ? shop : depot) > .001f) return;
            if (outbound)
            {
                recipient.InputStock += truck.Load;
                truck.Load = 0;
                truck.Cargo = Goods.None;
                truck.Trips++;
                Deliveries++;
                return;
            }
            int room = Catalog[truck.Destination].StockLimit - recipient.InputStock;
            // A single assigned truck per recipient guarantees that no two loads reserve the same space.
            truck.Load = Math.Min(room, Math.Min(source.OutputStock, Rules.TruckCapacity));
            if (truck.Load == 0) return;
            source.OutputStock -= truck.Load;
            truck.Cargo = Catalog[truck.Destination].Input;
        }

        private void Trade(int i)
        {
            if (Shut(i)) return;                        // nobody trades in a wrecked shop
            var def = Catalog[i];
            ref var shop = ref Buildings[i];
            if (def.Kind == Site.Warehouse)
            {
                shop.OutputStock = Math.Min(def.StockLimit, shop.OutputStock + def.Production);
                return;
            }
            if (shop.InputStock == 0 || shop.Staff == 0 || shop.OutputStock + def.Production > def.StockLimit) return;
            ref var Ledger=ref Families[shop.Owner];
            shop.InputStock--;
            shop.Sales++;
            shop.OutputStock += def.Production;
            if (def.Suspicion > 0)
            {
                shop.Till += def.Sale;
                Ledger.Heat = Math.Min(100, Ledger.Heat + def.Suspicion / (shop.Protection + 1));
                return;
            }
            // Only completed legal sales can conceal an illegal take.
            int revenue = def.Sale * (100 - Ledger.Heat) / 100;
            shop.Till += revenue;
            int wash = Math.Min(Ledger.Dirty, Math.Min(def.WashLimit, revenue));
            if (wash <= 0) return;
            int cleaned = wash * Rules.WashPercent / 100;
            Ledger.Dirty -= wash;
            Ledger.Clean += cleaned;
            Ledger.Washed += cleaned;
        }

        private void Police(int family)
        {
            ref var Ledger=ref Families[family];
            int now = (int)Clock.Ticks;
            if (Ledger.Police == Response.Quiet)
            {
                if (Ledger.Heat < Rules.RaidHeat) return;
                Ledger.Police = Response.Witness;
                Ledger.DeadlineTick = now + Rules.ReportTicks;
                Ledger.Captain = Corruption.Neutral;
                if(family==0)News = "A witness is running to the telephone.";
                return;
            }
            if (now < Ledger.DeadlineTick) return;
            if (Ledger.Police == Response.Witness)
            {
                Ledger.Police = Response.Reported;
                Ledger.DeadlineTick = now + Rules.DispatchTicks;
                if(family==0)News = "A report reached the precinct. Bribe the captain or stand down.";
            }
            else if (Ledger.Police == Response.Reported)
            {
                Ledger.Police = Response.Dispatched;
                Ledger.DeadlineTick = now + Rules.RaidTicks;
                if(family==0)News = "Police en route. Pull the operator from your illegal business.";
            }
            else
            {
                int target = Find(Site.Speakeasy);
                if(target<0 || Buildings[target].Owner!=family)target=Find(Site.Distillery);
                if (target >= 0 && Buildings[target].Owner==family)
                {
                    Ledger.Confiscated += Buildings[target].Till;
                    Buildings[target].Till = 0;
                    for (int i = 0; i < Crew.Length; i++)
                    {
                        ref var actor = ref Crew[i];
                        if (actor.Family!=family || actor.Condition != Condition.Active || actor.Travelling || actor.Destination != target ||
                            actor.Order != Order.Operate) continue;
                        actor.Condition = Condition.Booked;
                        LoseGun(i);
                        actor.Arrests++;
                        actor.ReleaseTick = now + Rules.SentenceTicks;
                        actor.Order = Order.Move;
                        actor.Destination = -1;
                        int jail = Find(Site.Precinct);
                        if (jail >= 0) actor.Location = actor.Goal = Catalog[jail].Door;
                    }
                }
                Ledger.Heat /= 2;
                Ledger.Police = Response.Quiet;
                if(family==0)News = "Police finished their search. Check arrests and bail in the ledger.";
            }
        }

        private static void Release(ref CharacterRecord actor)
        {
            actor.Condition = Condition.Active;
            actor.Order = Order.Move;
            actor.Destination = -1;
            actor.Travelling = false;
        }
    }
}
