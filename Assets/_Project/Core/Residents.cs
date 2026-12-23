using System;
using System.Collections.Generic;

namespace MafiaSim.Core
{
    /// <summary>Health and freedom of a civilian.</summary>
    public enum Life { Well, Hurt, Held, Dead }
    /// <summary>Where a civilian is right now.</summary>
    public enum Whereabouts { Indoors, Street, Fleeing, Down, Led, Cellar, Ward }

    /// <summary>One house with tenants.</summary>
    public readonly struct HouseDef
    {
        /// <summary>Postal address, for example "14 Mulberry Street".</summary>
        public readonly string Name;
        /// <summary>Street door.</summary>
        public readonly Point Door;
        /// <summary>Defines one house.</summary>
        public HouseDef(string name, Point door) { Name = name; Door = door; }
    }

    /// <summary>What a civilian saw a family do. It stays in memory until the person is silenced, bought or dead.</summary>
    public struct Testimony
    {
        /// <summary>False when this person saw nothing.</summary>
        public bool Any;
        /// <summary>Family that was recognised.</summary>
        public int Family;
        /// <summary>Soldier who was recognised, or -1.</summary>
        public int Member;
        /// <summary>What happened.</summary>
        public JobKind Kind;
        /// <summary>Nearest address of the crime, and the tick it happened.</summary>
        public int Mark, Tick;
        /// <summary>The police already have the story.</summary>
        public bool Told;
    }

    /// <summary>One named civilian. The same person walks the street, runs a shop, sees a crime and can be killed for it.</summary>
    public struct Resident
    {
        /// <summary>Full name and trade, for example "Rosa Bianchi" and "seamstress".</summary>
        public string Name, Trade;
        /// <summary>Whether the person wears a dress on the street.</summary>
        public bool Woman;
        /// <summary>Year of birth.</summary>
        public int BirthYear;
        /// <summary>House index, and the address this person works at or -1.</summary>
        public int Home, Work;
        /// <summary>Health and freedom.</summary>
        public Life Life;
        /// <summary>Where the person is.</summary>
        public Whereabouts Place;
        /// <summary>Position while outdoors, and the door of the building while indoors.</summary>
        public Point Location;
        /// <summary>Respect for violence from 0 to 100.</summary>
        public int Fear;
        /// <summary>Current health from 0 to 100.</summary>
        public int Health;
        /// <summary>Street body of this person. Two people with the same body are never outdoors together, so a face always belongs to one name.</summary>
        public int Look;
        /// <summary>The crime this person remembers.</summary>
        public Testimony Saw;
    }

    /// <summary>Named civilians of the district: who they are, where they live, what happens to them and what they remember.</summary>
    public sealed partial class DistrictSimulation
    {
        // Private record of a civilian that the view does not need.
        private struct Affairs
        {
            internal int Grit;                      // courage from 0 to 100
            internal int HealAt, DownUntil, PaidUntil, RumourAt, FreeAt;
            internal int Holder, Captor;            // family and soldier holding the person captive, or -1
            internal int Call;                      // address whose witness this person plays, or -1
            internal int Shop;                      // address this person runs or ran, or -1
            internal bool Ward, Cornered;           // waiting for the ambulance, already tried to run from this visit
        }

        private NeighbourRules town;
        private Affairs[] affairs;
        private int[] keepers;                      // civilian who runs each address
        private int[] ledBy;                        // civilian a soldier leads to the cellar, or -1
        private int[] shotSeen;                     // tick until which gunfire at an address makes no new witness
        private int careCursor;
        private uint lots;                          // the civilians' own dice, so job dice stay as they were

        /// <summary>Houses with tenants, or null without civilians.</summary>
        public HouseDef[] Houses { get; private set; }
        /// <summary>Every civilian by a stable ID, or null without civilians. Nobody is ever removed from the list.</summary>
        public Resident[] Residents { get; private set; }
        /// <summary>Most civilians outdoors at once, also the number of different street bodies. Set by the graphics options.</summary>
        public int StreetLimit { get; set; } = 30;
        /// <summary>Asked before a civilian steps on a crossing. True means walk along X. Without it the traffic lights decide, or everybody may cross.</summary>
        public Func<bool, bool> MayCross { get; set; }
        /// <summary>Civilians killed since the start.</summary>
        public int CivilianDeaths { get; private set; }

        /// <summary>Whether a job can be aimed at a civilian.</summary>
        public static bool Civil(JobKind kind) => kind is JobKind.Talk or JobKind.Threaten or JobKind.Bribe or JobKind.BeatUp or JobKind.BreakKnees or JobKind.Kidnap or JobKind.Kill;
        /// <summary>Whether a street body wears a dress. The view and the census agree on this.</summary>
        public static bool WomanLook(int look) => look % 5 is 1 or 3;

        // ---------------------------------------------------------------- setup
        /// <summary>Give every house its tenants and every address a named keeper. Call once, after <see cref="EnableJobs"/>.</summary>
        public void EnableResidents(NeighbourRules rules)
        {
            if (Residents != null || Jobs == null) throw new ArgumentException("Civilians need the job catalog.");
            rules.Validate();
            town = rules;
            lots = rules.Seed;
            var houses = AddressBook.Address(rules);
            if (houses.Length == 0) throw new ArgumentException("The neighbourhood has no houses.");
            // Houses nearest the middle of Mulberry Street come first.
            var distance = new float[houses.Length];
            for (int h = 0; h < houses.Length; h++) distance[h] = Math.Abs(houses[h].Door.X) + Math.Abs(houses[h].Door.Z) * .5f;
            Array.Sort(distance, houses);
            Houses = houses;
            Residents = Count(rules, houses);
            Hand();
            OpenStreets();
            for (int r = 0; r < Residents.Length; r++) Settle(r);
            FillStreets();
        }

        // The census itself: keepers first, then households and staff, then street bodies.
        private Resident[] Count(NeighbourRules rules, HouseDef[] houses)
        {
            var reserved = new List<string>();
            foreach (var person in Crew) reserved.Add(person.Name);
            if (Emergency != null) reserved.AddRange(Emergency.Recruits);
            var census = new Census(rules, houses, reserved);
            var names = new string[Marks.Length];
            var trades = new string[Marks.Length];
            var doors = new Point[Marks.Length];
            var business = new bool[Marks.Length];
            for (int m = 0; m < Marks.Length; m++)
            {
                names[m] = Marks[m].Keeper;
                trades[m] = Marks[m].Trade;
                doors[m] = Marks[m].Door;
                business[m] = m < Catalog.Length;
            }
            census.Keepers(names, trades, doors, business);
            census.Households();
            census.Hire(doors, Marks.Length);
            return census.Dress(Central);
        }

        // Every address knows its keeper, and every civilian has a private record.
        private void Hand()
        {
            int count = Residents.Length;
            affairs = new Affairs[count];
            for (int r = 0; r < count; r++)
                affairs[r] = new Affairs { Grit = Draw(100), Holder = -1, Captor = -1, Call = -1, Shop = r < Marks.Length ? r : -1 };
            keepers = new int[Marks.Length];
            for (int m = 0; m < Marks.Length; m++)
            {
                keepers[m] = m;
                Marks[m].Keeper = Residents[m].Name;
                Marks[m].Trade = Residents[m].Trade;
            }
            ledBy = Filled(Crew.Length);
            shotSeen = new int[Marks.Length];
        }

        // A share of the street bodies stays round Mulberry Street, spread evenly over the body numbers.
        private bool Central(int look) => (look + 1) * town.CentralPercent / 100 > look * town.CentralPercent / 100;

        private int Draw(int count)
        {
            lots = lots * 1664525 + 1013904223;
            return count <= 1 ? 0 : (int)((lots >> 8) % (uint)count);
        }

        // ---------------------------------------------------------------- questions
        /// <summary>Number of different street bodies, or 0 without civilians.</summary>
        public int BodyCount => town == null ? 0 : town.Bodies;
        /// <summary>Civilian who runs an address today, or -1.</summary>
        public int KeeperOf(int mark) => keepers == null || (uint)mark >= keepers.Length ? -1 : keepers[mark];
        /// <summary>Whether this civilian once ran an address and no longer does.</summary>
        public bool WasKeeper(int resident) => affairs != null && affairs[resident].Shop >= 0 && keepers[affairs[resident].Shop] != resident;
        /// <summary>Postal address of a civilian's home.</summary>
        public string HomeOf(int resident) => Houses == null ? null : Houses[Residents[resident].Home].Name;
        /// <summary>Age in years in the current year of the city.</summary>
        public int Age(int resident) => town == null ? 0 : town.Year - Residents[resident].BirthYear;

        /// <summary>Soldier working on this civilian right now, or -1.</summary>
        public int VisitorOf(int resident)
        {
            if (Residents == null) return -1;
            for (int i = 0; i < Crew.Length; i++)
            {
                ref var task = ref Tasks[i];
                if (!task.Active || task.Started == 0) continue;
                if (task.Aim == Aim.Resident && task.Who == resident || task.Aim == Aim.Address && keepers[task.Mark] == resident && AtWork(resident)) return i;
            }
            return -1;
        }

        private bool IsKeeper(int r) => affairs[r].Shop >= 0 && keepers[affairs[r].Shop] == r;
        private int AddressDoorway(int mark) => Houses.Length + mark;

        // Behind the counter, where jobs at the address reach this person.
        private bool AtWork(int r) =>
            IsKeeper(r) && Residents[r].Life is Life.Well or Life.Hurt && Residents[r].Place == Whereabouts.Indoors && walkers[r].Inside == AddressDoorway(affairs[r].Shop);

        // Nobody stands behind the counter: the keeper ran for a telephone, lies in hospital or sits in a cellar.
        private bool KeeperAway(int mark) => Residents != null && !AtWork(keepers[mark]);

        // ---------------------------------------------------------------- every tick
        private void LiveOn()
        {
            LeadCivilians();
            WalkStreets();
            // Everybody is looked after once a second, a slice per tick, so 8x speed stays cheap.
            int slice = Residents.Length / Rules.Frequency + 1;
            for (int i = 0; i < slice; i++)
            {
                CareFor(careCursor);
                careCursor = (careCursor + 1) % Residents.Length;
            }
        }

        private void CareFor(int r)
        {
            ref var person = ref Residents[r];
            ref var record = ref affairs[r];
            int now = (int)Clock.Ticks;
            if (person.Place == Whereabouts.Down)
            {
                if (now < record.DownUntil) return;
                // Nobody came for the body or the patient: neighbours carry the person away.
                if (person.Life == Life.Dead || record.Ward) CarryOff(r);
                else StandUp(r);
                return;
            }
            if (person.Place == Whereabouts.Cellar && now >= record.FreeAt && !IsKeeper(r)) BuyBack(r);
            else if (person.Place == Whereabouts.Ward && person.Life == Life.Hurt && now >= record.HealAt) Discharge(r);
            else if (person.Life == Life.Hurt && person.Place != Whereabouts.Ward && now >= record.HealAt)
            {
                person.Life = Life.Well;
                person.Health = 100;
            }
        }

        // Once per trade cycle: fear fades, and a quiet witness may still tell the police.
        private void Gossip()
        {
            int now = (int)Clock.Ticks;
            for (int r = 0; r < Residents.Length; r++)
            {
                ref var person = ref Residents[r];
                if (person.Fear > town.StartFear) person.Fear = Math.Max(town.StartFear, person.Fear - Jobs.FearDecay);
                if (!Remembers(r, person.Saw.Family) || person.Saw.Told || person.Fear >= town.BlindFear || affairs[r].PaidUntil > now || Draw(100) >= town.GossipPercent) continue;
                person.Saw.Told = true;
                int family = person.Saw.Family;
                AddHeat(family, Emergency == null ? 5 : Emergency.ReportHeat / 2);
                if (family == 0) News = person.Name + " from " + HomeOf(r) + " told the police what happened.";
            }
        }

        // ---------------------------------------------------------------- hurt, dead and carried off
        // A beating, broken knees or a blast. A keeper beaten behind the counter stays there.
        private void Strike(int r, int damage, bool ward)
        {
            ref var person = ref Residents[r];
            if (person.Life is Life.Dead or Life.Held) return;
            person.Health = Math.Max(1, person.Health - damage);
            person.Life = Life.Hurt;
            affairs[r].HealAt = (int)Clock.Ticks + (ward ? town.WardTicks : town.HealTicks);
            if (AtWork(r) && !ward) return;
            StopCall(r);
            affairs[r].Ward = ward;
            Lay(r, ward && Emergency != null ? town.BodyTicks : town.DownTicks);
            if (ward) Fall(Aim.Resident, r, person.Location, false);
        }

        // Murder. The person is gone for ever, the body lies where it fell until it is carried away.
        private void Slay(int r)
        {
            ref var person = ref Residents[r];
            if (person.Life == Life.Dead) return;
            StopCall(r);
            bool keeper = IsKeeper(r);
            person.Life = Life.Dead;
            person.Health = 0;
            person.Saw = default;                   // dead men tell no tales
            Lay(r, town.BodyTicks);
            Fall(Aim.Resident, r, person.Location, true);
            CivilianDeaths++;
            if (keeper) MournKeeper(affairs[r].Shop);
            Scare(person.Location, town.Hearing);
        }

        private void Lay(int r, int ticks)
        {
            ref var person = ref Residents[r];
            if (person.Place == Whereabouts.Indoors && !IsKeeper(r)) TakeBody(r);
            person.Place = Whereabouts.Down;
            walkers[r].Gait = Gait.Inside;
            affairs[r].DownUntil = (int)Clock.Ticks + ticks;
        }

        // The keeper's shop mourns. Another named person takes it over afterwards.
        private void MournKeeper(int mark)
        {
            ref var target = ref Marks[mark];
            if (target.State == KeeperState.Dead) return;
            target.State = KeeperState.Dead;
            target.BackTick = target.ClosedUntil = (int)Clock.Ticks + Jobs.MournTicks;
            target.Protector = -1;
            target.Holder = -1;
        }

        // Called by the ambulance when the stretcher lifts somebody, or by the neighbours when it never came.
        private void CarryOff(int resident)
        {
            ref var person = ref Residents[resident];
            if (person.Place != Whereabouts.Down) return;
            LeaveBody(resident);
            person.Place = Whereabouts.Ward;
            int hospital = Find(Site.Hospital);
            if (hospital >= 0) person.Location = Catalog[hospital].Door;
            if (person.Life != Life.Dead) affairs[resident].HealAt = (int)Clock.Ticks + town.WardTicks;
        }

        // Up again after a beating, limping home.
        private void StandUp(int r)
        {
            ref var person = ref Residents[r];
            if (IsKeeper(r) && Residents[r].Location.Distance(Marks[affairs[r].Shop].Door) < 2) { GoBehindCounter(r); return; }
            person.Place = Whereabouts.Street;
            Rejoin(r);
            walkers[r].Errand = person.Home;
        }

        private void Discharge(int r)
        {
            ref var person = ref Residents[r];
            person.Life = Life.Well;
            person.Health = 100;
            if (IsKeeper(r)) { GoBehindCounter(r); return; }
            Settle(r);
        }

        private void GoBehindCounter(int r)
        {
            LeaveBody(r);
            Residents[r].Place = Whereabouts.Indoors;
            walkers[r].Gait = Gait.Inside;
            walkers[r].Inside = AddressDoorway(affairs[r].Shop);
            Residents[r].Location = Marks[affairs[r].Shop].Door;
        }

        // After the funeral a relative, an employee or a tenant of the same house takes over.
        private void Inherit(int mark)
        {
            int dead = keepers[mark], best = -1, bestClaim = int.MinValue;
            string family = Surname(Residents[dead].Name);
            for (int r = 0; r < Residents.Length; r++)
            {
                ref var person = ref Residents[r];
                if (r == dead || person.Life != Life.Well || IsKeeper(r) || person.Place is not (Whereabouts.Indoors or Whereabouts.Street)) continue;
                int claim = (person.Home == Residents[dead].Home ? 8 : 0) + (person.Work == mark ? 6 : 0) + (Surname(person.Name) == family ? 12 : 0) +
                    (person.Place == Whereabouts.Indoors ? 2 : 0) - (int)(Houses[person.Home].Door.Distance(Marks[mark].Door) / 20);
                if (claim > bestClaim) { bestClaim = claim; best = r; }
            }
            Marks[mark].State = KeeperState.Fine;
            if (best < 0) return;
            keepers[mark] = best;
            ref var heir = ref Residents[best];
            affairs[best].Shop = mark;
            heir.Work = mark;
            heir.Trade = Marks[mark].Trade ?? Residents[dead].Trade;
            Marks[mark].Keeper = heir.Name;
            if (heir.Place == Whereabouts.Indoors) GoBehindCounter(best);
            else walkers[best].Errand = AddressDoorway(mark);
            if (Holding(mark) == 0 || Marks[mark].Protector == 0 || mark >= Catalog.Length) News = heir.Name + " took over " + PlaceName(mark) + " after the funeral.";
        }

        private static string Surname(string name) => name.Substring(name.LastIndexOf(' ') + 1);

        // ---------------------------------------------------------------- captives
        // The person walks in front of the soldier to the family's cellar.
        private void Seize(int r, int member)
        {
            ref var person = ref Residents[r];
            ref var record = ref affairs[r];
            StopCall(r);
            if (person.Place == Whereabouts.Indoors && !IsKeeper(r)) TakeBody(r);
            person.Life = Life.Held;
            person.Place = Whereabouts.Led;
            walkers[r].Gait = Gait.Inside;
            record.Holder = Crew[member].Family;
            record.Captor = member;
            record.FreeAt = (int)Clock.Ticks + town.RansomTicks;
            ledBy[member] = r;
            SendHome(member);
        }

        private void LeadCivilians()
        {
            for (int member = 0; member < Crew.Length; member++)
            {
                int r = ledBy[member];
                if (r < 0) continue;
                ref var person = ref Residents[r];
                if (person.Place != Whereabouts.Led) { ledBy[member] = -1; continue; }
                if (Crew[member].Condition != Condition.Active) { ledBy[member] = -1; Escape(r); continue; }
                float metres = person.Location.Distance(Crew[member].Location);
                if (metres > .9f) person.Location = person.Location.Travel(Crew[member].Location, Math.Min(metres - .9f, Tactics.DashPace * Clock.Step));
                var cellar = Catalog[Crew[member].Home].Door;
                if (Crew[member].Location.Distance(cellar) > 2) continue;
                person.Place = Whereabouts.Cellar;
                person.Location = cellar;
                LeaveBody(r);
                ledBy[member] = -1;
            }
        }

        // The captor fell or was arrested. The captive runs and will tell everybody.
        private void Escape(int r)
        {
            ref var record = ref affairs[r];
            int holder = record.Holder;
            if (holder >= 0) Remember(r, holder, record.Captor, JobKind.Kidnap, MarkNear(Residents[r].Location));
            Residents[r].Life = Life.Hurt;
            record.HealAt = (int)Clock.Ticks + town.HealTicks;
            record.Holder = record.Captor = -1;
            if (IsKeeper(r))
            {
                int mark = record.Shop;
                if (Marks[mark].State == KeeperState.Held) Free(ref Marks[mark], KeeperState.Hurt);
                GoBehindCounter(r);
                return;
            }
            Residents[r].Place = Whereabouts.Street;
            Rejoin(r);
            walkers[r].Errand = Residents[r].Home;
            walkers[r].Panic = (int)Clock.Ticks + town.PanicTicks;
            if (holder == 0) News = Residents[r].Name + " got away. Expect the police to hear about it.";
        }

        // The relatives scrape the money together and the person comes home.
        private void BuyBack(int r)
        {
            int family = affairs[r].Holder;
            if (family >= 0) Families[family].Dirty += town.Ransom;
            Unchain(r);
            if (family == 0) News = "The relatives paid $" + town.Ransom + ". " + Residents[r].Name + " is home again.";
        }

        // Back from the cellar: hurt, frightened and the same person as before.
        private void Unchain(int r)
        {
            if (r < 0 || Residents == null || Residents[r].Life != Life.Held) return;
            ref var person = ref Residents[r];
            person.Life = Life.Hurt;
            person.Fear = Math.Min(100, person.Fear + 30);
            affairs[r].HealAt = (int)Clock.Ticks + town.HealTicks;
            affairs[r].Holder = affairs[r].Captor = -1;
            LeaveBody(r);
            if (IsKeeper(r)) GoBehindCounter(r);
            else Settle(r);
        }

        // ---------------------------------------------------------------- what people remember
        /// <summary>Civilians whose story can still hurt this family: alive, free and remembering.</summary>
        public int WitnessesAgainst(int family)
        {
            int count = 0;
            for (int r = 0; Residents != null && r < Residents.Length; r++) if (Remembers(r, family)) count++;
            return count;
        }

        /// <summary>Witnesses whose story already reached the police and keeps the case open.</summary>
        public int CasesAgainst(int family)
        {
            int count = 0;
            for (int r = 0; Residents != null && r < Residents.Length; r++) if (Remembers(r, family) && Residents[r].Saw.Told) count++;
            return count;
        }

        /// <summary>Next civilian after the given one who remembers a crime of this family, or -1. Start with -1.</summary>
        public int NextWitness(int family, int after)
        {
            for (int r = Math.Max(0, after + 1); Residents != null && r < Residents.Length; r++) if (Remembers(r, family)) return r;
            return -1;
        }

        /// <summary>Bail for a booked soldier. Open cases make it dearer.</summary>
        public int BailFor(int member) => Rules.Bail * (100 + Burden(Crew[member].Family, town == null ? 0 : town.BailPercent)) / 100;

        // A captive's story waits until the cellar door opens again.
        private bool Remembers(int r, int family) =>
            family >= 0 && Residents[r].Saw.Any && Residents[r].Saw.Family == family && Residents[r].Life is Life.Well or Life.Hurt;

        private int Burden(int family, int percent) => town == null || family < 0 ? 0 : Math.Min(town.MostCases, CasesAgainst(family)) * percent;

        // Heat lost per trade cycle. Every open case keeps the police interested a little longer.
        private int Cooling(int family)
        {
            int decay = Rules.HeatDecay + CompoundDecay(family);
            if (town == null || decay <= 0) return decay;
            // Fractions add up over the cycles, so the first witness counts as well.
            long cycle = Clock.Ticks / Rules.Cycle, slow = 100 + Burden(family, town.HeatPercent);
            return (int)((cycle + 1) * decay * 100 / slow - cycle * decay * 100 / slow);
        }

        private int Sentence(int family) => Rules.SentenceTicks * (100 + Burden(family, town == null ? 0 : town.SentencePercent)) / 100;

        private void Remember(int r, int family, int member, JobKind kind, int mark)
        {
            Residents[r].Saw = new Testimony { Any = true, Family = family, Member = member, Kind = kind, Mark = mark, Tick = (int)Clock.Ticks };
        }

        // Bought, frightened or hushed: the story against this family is gone.
        private void Forget(int r, int family)
        {
            if (r < 0 || Residents == null || !Residents[r].Saw.Any || Residents[r].Saw.Family != family) return;
            Residents[r].Saw = default;
            StopCall(r);
            if (family == 0) News = Residents[r].Name + " will not testify.";
        }

        // The person can no longer reach the telephone.
        private void StopCall(int r)
        {
            int site = affairs[r].Call;
            if (site < 0) return;
            affairs[r].Call = -1;
            ref var witness = ref Witnesses[site];
            if (witness.Resident != r) return;
            witness.Resident = -1;
            if (witness.State is WitnessState.Running or WitnessState.Calling) witness.State = WitnessState.Silenced;
        }

        // The witness reported or was hushed and walks on.
        private void ReleaseWitness(int site)
        {
            int r = Witnesses[site].Resident;
            Witnesses[site].Resident = -1;
            if (r < 0 || Residents == null) return;
            affairs[r].Call = -1;
            if (Residents[r].Place != Whereabouts.Fleeing) return;
            Residents[r].Place = Whereabouts.Street;
            Rejoin(r);
            walkers[r].Errand = Residents[r].Home;
        }
    }
}
