using System;
using System.Collections.Generic;

namespace MafiaSim.Core
{
    /// <summary>One building footprint in street metres. Width runs along X, Depth along Z.</summary>
    public readonly struct Lot
    {
        public readonly float X, Z, Width, Depth;
        /// <summary>Defines one footprint by its centre and size.</summary>
        public Lot(float x, float z, float width, float depth) { X = x; Z = z; Width = width; Depth = depth; }
    }

    /// <summary>A named job at a district business that a tenant fills, for example a waiter at the restaurant.</summary>
    public readonly struct StaffDef
    {
        /// <summary>Address index of the business.</summary>
        public readonly int Site;
        public readonly string Trade;
        /// <summary>Defines one position.</summary>
        public StaffDef(int site, string trade) { Site = site; Trade = trade; }
    }

    /// <summary>Tuning of the named civilians: names, houses, walking and what they remember. Times are in ticks.</summary>
    public sealed class NeighbourRules
    {
        /// <summary>Building footprints. Small ones and the district businesses get no tenants.</summary>
        public Lot[] Lots;
        /// <summary>Doors of the district businesses, so their buildings are not taken for houses.</summary>
        public Point[] Businesses;
        public string[] Women = DefaultWomen, Men = DefaultMen, Surnames = DefaultSurnames, WomenTrades = DefaultWomenTrades, MenTrades = DefaultMenTrades;
        /// <summary>Avenues from west to east and cross streets from south to north. Index <see cref="AvenueZero"/> lies at x = 0.</summary>
        public string[] Avenues = { "Centre Street", "Baxter Street", "Mulberry Street", "Mott Street", "Elizabeth Street" },
            Crosses = { "Canal Street", "Hester Street", "Grand Street", "Broome Street", "Kenmare Street" };
        public int AvenueZero = 2, CrossZero = 2;
        /// <summary>Named employees of the businesses.</summary>
        public StaffDef[] Staff = Array.Empty<StaffDef>();
        /// <summary>Tenants per house.</summary>
        public int MinTenants = 2, MaxTenants = 4;
        /// <summary>Year of the city and the range of birth years.</summary>
        public int Year = 1931, OldestBirth = 1864, YoungestBirth = 1912;
        /// <summary>Different street bodies. Never two people with the same body outdoors.</summary>
        public int Bodies = 30;
        /// <summary>Street grid in metres: pitch of avenues and cross streets, walking line from a street centre, smallest house front.</summary>
        public float PitchX = 44, PitchZ = 53.3f, WalkLine = 6.42f, DoorStep = .6f, SmallestFront = 4, Drift = .16f;
        /// <summary>Blocks from the centre in every direction that people walk.</summary>
        public int Blocks = 2;
        /// <summary>Walking speed range, running speed and the share of speed with a limp, in metres per second.</summary>
        public float MinPace = 1.15f, MaxPace = 1.6f, Flight = 3.7f, Limp = .55f;
        /// <summary>Metres at which people hear gunfire and see a crime.</summary>
        public float Hearing = 26, Eyesight = 34;
        /// <summary>Share of street bodies that stay round Mulberry Street, and chance of crossing at a corner.</summary>
        public int CentralPercent = 67, CrossPercent = 42;
        /// <summary>Ticks of a stroll, of a rest indoors, of a panic and of lying on the pavement after a beating.</summary>
        public int MinStroll = 1600, MaxStroll = 4800, RestTicks = 1200, PanicTicks = 240, DownTicks = 160;
        /// <summary>Ticks of a beaten person's recovery, of a hospital stay, before an unclaimed body is taken away, and of waiting at a closed door.</summary>
        public int HealTicks = 1200, WardTicks = 2400, BodyTicks = 9000, KnockTicks = 900;
        /// <summary>Damage of a beating, and fear everybody starts with.</summary>
        public int BeatingDamage = 55, StartFear = 15;
        /// <summary>Ransom the relatives scrape together, and ticks until they pay.</summary>
        public int Ransom = 60, RansomTicks = 1000;
        /// <summary>Chance that a victim runs at the first blow, chance of a brave one swinging back, and the damage of that swing.</summary>
        public int RunPercent = 45, SwingPercent = 30, SwingDamage = 10;
        /// <summary>Metres from which a soldier talks, hits, grabs or shoots a civilian.</summary>
        public float TalkReach = 1.1f, FistReach = .85f, GrabReach = 1.8f, ShotReach = 5;
        /// <summary>Fear at which a person sees nothing and says nothing, and fear spread by a killing.</summary>
        public int BlindFear = 70, MurderFear = 12;
        /// <summary>Chance per trade cycle that a quiet witness tells the police anyway, and ticks between two rumours from the same person.</summary>
        public int GossipPercent = 3, RumourTicks = 1200;
        /// <summary>Per open case against a family, at most five: slower heat decay, longer sentences and higher bail, in percent.</summary>
        public int HeatPercent = 15, SentencePercent = 15, BailPercent = 20, MostCases = 5;
        /// <summary>Chance per planning round that a rival deals with a witness, and chance that it kills instead of paying or threatening.</summary>
        public int SilencePercent = 20, SilenceKillPercent = 10;
        public uint Seed = 1931;

        /// <summary>Reject values that would break the census or stall people on the street.</summary>
        public void Validate()
        {
            if (Lots == null || Women == null || Women.Length < 8 || Men == null || Men.Length < 8 || Surnames == null || Surnames.Length < 8 || Avenues == null || Avenues.Length == 0 ||
                Crosses == null || Crosses.Length == 0 || MinTenants < 1 || MaxTenants < MinTenants || Bodies < 2 || !(PitchX > 2 * WalkLine) || !(PitchZ > 2 * WalkLine) ||
                Blocks < 1 || !(MinPace > 0) || MaxPace < MinPace || !(Flight > 0) || !(Limp > 0) || MinStroll < 1 || MaxStroll < MinStroll || RestTicks < 1 || DownTicks < 1 ||
                HealTicks < 1 || WardTicks < 1 || BodyTicks < 1 || KnockTicks < 1 || RansomTicks < 1 || YoungestBirth < OldestBirth || MostCases < 0)
                throw new ArgumentException("Invalid neighbourhood. Check the neighbourhood asset.");
        }

        // ---------------------------------------------------------------- default lists, enough for several hundred unique names
        /// <summary>Default first names of women, New York 1931.</summary>
        public static readonly string[] DefaultWomen =
        {
            "Rosa", "Maria", "Giuseppina", "Concetta", "Filomena", "Carmela", "Assunta", "Angelina", "Lucia", "Teresa", "Anna", "Caterina", "Antonietta", "Francesca",
            "Rosaria", "Vincenza", "Grazia", "Nunzia", "Immacolata", "Annunziata", "Elvira", "Pasqualina", "Raffaela", "Serafina", "Agata", "Margherita", "Lina",
            "Bianca", "Elena", "Gemma", "Ida", "Olga", "Pia", "Stella", "Tina", "Vittoria", "Dolly", "Mimi", "Clare", "Bridget", "Mary", "Margaret", "Nora", "Kathleen",
            "Eileen", "Sadie", "Rachel", "Esther", "Sarah", "Rivka", "Leah", "Ruth", "Hannah", "Sophie", "Anna", "Helen", "Agnes", "Irene", "Wanda", "Jadwiga", "Stasia",
            "Frieda", "Gertrude", "Hilda", "Elsie", "Ida", "Lottie", "Mildred", "Dorothy", "Edna", "Florence", "Viola", "Josephine", "Louise", "Adele", "Clara"
        };
        /// <summary>Default first names of men, New York 1931.</summary>
        public static readonly string[] DefaultMen =
        {
            "Giuseppe", "Giovanni", "Antonio", "Salvatore", "Vincenzo", "Francesco", "Luigi", "Pasquale", "Domenico", "Gennaro", "Carmine", "Raffaele", "Angelo",
            "Michele", "Pietro", "Carlo", "Alfonso", "Rocco", "Nicola", "Saverio", "Gaetano", "Filippo", "Bartolomeo", "Ottavio", "Umberto", "Emilio", "Aldo", "Enzo",
            "Livio", "Bruno", "Mario", "Sergio", "Tommaso", "Paolo", "Benito", "Arturo", "Cosimo", "Ignazio", "Leonardo", "Matteo", "Ercole", "Fortunato", "Patrick",
            "Michael", "Thomas", "John", "James", "Dennis", "Cornelius", "Francis", "Eamon", "Morris", "Isidore", "Abraham", "Samuel", "Max", "Benjamin", "Jacob",
            "Herman", "Louis", "Nathan", "Stanislaw", "Kazimierz", "Jozef", "Tadeusz", "Wladyslaw", "Henryk", "Otto", "Wilhelm", "Friedrich", "Karl", "Ernst",
            "Walter", "Harold", "Frank", "Joseph", "Charles", "Albert", "Edward", "George", "Henry", "Arthur"
        };
        /// <summary>Default family names: mostly Italian American, some Irish, Jewish, Polish and German.</summary>
        public static readonly string[] DefaultSurnames =
        {
            "Bianchi", "Rossetti", "Esposito", "Romano", "Colombo", "Ricci", "Marino", "Greco", "Bruno", "Gallo", "Conti", "De Luca", "Mancini", "Costa", "Giordano",
            "Rizzo", "Lombardi", "Moretti", "Barbieri", "Fontana", "Santoro", "Mariani", "Rinaldi", "Caruso", "Ferrara", "Galli", "Martini", "Leone", "Longo",
            "Gentile", "Martinelli", "Vitale", "Serra", "Coppola", "De Santis", "D'Angelo", "Marchetti", "Parisi", "Villa", "Conte", "Ferraro", "Ferri", "Fabbri",
            "Bianco", "Marini", "Grasso", "Valentini", "Messina", "Sala", "De Angelis", "Gatti", "Pellegrini", "Palumbo", "Sanna", "Farina", "Rizzi", "Monti",
            "Cattaneo", "Morelli", "Amato", "Silvestri", "Mazza", "Testa", "Grassi", "Pellegrino", "Carbone", "Giuliani", "Benedetti", "Barone", "Rossini",
            "Caputo", "Orlando", "Basile", "Esposti", "Iannone", "Russo", "Sorrentino", "Napolitano", "Scala", "Guerra", "Palermo", "Cuomo", "Lucchese", "Tedesco",
            "Abate", "Pagano", "Vela", "Fusco", "Cirillo", "Albanese", "Agostini", "Di Stefano", "Ruggiero", "La Rosa", "Messina",
            "O'Brien", "Murphy", "Kelly", "Sullivan", "Doyle", "McCarthy", "Brennan", "Gallagher", "Flanagan", "Moynihan", "Quinn", "Duffy",
            "Cohen", "Levine", "Goldberg", "Shapiro", "Rosen", "Weiss", "Abramowitz", "Katz", "Friedman", "Kaplan", "Marsh",
            "Kowalski", "Nowak", "Wisniewski", "Zielinski", "Kaminski", "Lewandowski", "Schmidt", "Muller", "Becker", "Hoffmann", "Klein", "Wagner", "Krause"
        };
        /// <summary>Default trades of women.</summary>
        public static readonly string[] DefaultWomenTrades =
        {
            "seamstress", "laundress", "housewife", "flower seller", "midwife", "shop girl", "garment worker", "cook", "telephone operator", "dressmaker", "widow", "housewife"
        };
        /// <summary>Default trades of men.</summary>
        public static readonly string[] DefaultMenTrades =
        {
            "dock worker", "iceman", "cobbler", "bricklayer", "pushcart vendor", "carpenter", "plumber", "printer", "waiter", "musician", "tailor's cutter", "rag picker",
            "barrel maker", "night watchman", "truck driver", "stonemason", "baker's hand", "news vendor", "shoeshine man", "retired"
        };
    }

    /// <summary>Turns footprints into numbered houses with a door on the pavement side.</summary>
    internal static class AddressBook
    {
        private const float Reach = 9.5f;           // farthest a facade may stand from the street it faces
        private const float BusinessReach = 2.5f;   // a footprint this close to a business door is the business

        /// <summary>Houses for every footprint that looks like a home.</summary>
        internal static HouseDef[] Address(NeighbourRules rules)
        {
            var list = new List<HouseDef>();
            var names = new HashSet<string>();
            foreach (var lot in rules.Lots)
            {
                if (Math.Min(lot.Width, lot.Depth) < rules.SmallestFront || Business(lot, rules.Businesses)) continue;
                if (!Describe(rules, lot, out string name, out Point door)) continue;
                // Two houses must never share an address.
                string unique = name;
                for (char letter = 'A'; !names.Add(unique) && letter <= 'Z'; letter++) unique = Number(name) + letter + Street(name);
                list.Add(new HouseDef(unique, door));
            }
            return list.ToArray();
        }

        private static bool Business(in Lot lot, Point[] doors)
        {
            if (doors == null) return false;
            foreach (var door in doors)
                if (Math.Abs(door.X - lot.X) < lot.Width / 2 + BusinessReach && Math.Abs(door.Z - lot.Z) < lot.Depth / 2 + BusinessReach) return true;
            return false;
        }

        // A deep lot faces the avenue at its narrow end, a wide one faces the cross street.
        private static bool Describe(NeighbourRules rules, in Lot lot, out string name, out Point door)
        {
            bool avenue = lot.Width >= lot.Depth;
            float across = avenue ? lot.X : lot.Z, along = avenue ? lot.Z : lot.X, pitch = avenue ? rules.PitchX : rules.PitchZ;
            float half = (avenue ? lot.Width : lot.Depth) / 2;
            int street = (int)Math.Round(across / pitch);
            float centre = street * pitch, side = Math.Sign(across - centre);
            if (side == 0) side = 1;
            float facade = across - side * half;
            name = null;
            door = default;
            if (Math.Abs(facade - centre) > Reach) return false;
            float step = facade - side * rules.DoorStep;
            door = avenue ? new Point(step, lot.Z) : new Point(lot.X, step);
            // Numbers grow to the north and to the east, odd on one side and even on the other, four metres a number.
            int number = 2 * Math.Max(1, (int)Math.Floor((along + 160) / 4) + 1) - (side > 0 ? 0 : 1);
            var names = avenue ? rules.Avenues : rules.Crosses;
            int index = street + (avenue ? rules.AvenueZero : rules.CrossZero);
            string road = index >= 0 && index < names.Length ? names[index] : avenue ? (index < 0 ? "West Street" : "Bowery") : (index < 0 ? "Water Street" : "Spring Street");
            name = number + " " + road;
            return true;
        }

        private static string Number(string name) => name.Substring(0, name.IndexOf(' '));
        private static string Street(string name) => name.Substring(name.IndexOf(' '));
    }

    /// <summary>Writes the people of the district once at the start: keepers first, then households, then the staff of the businesses.</summary>
    internal sealed class Census
    {
        private readonly NeighbourRules rules;
        private readonly HashSet<string> taken;
        private readonly List<Resident> people = new List<Resident>();
        private readonly List<string> surnameOf = new List<string>();     // family name per house
        private readonly int[] tenants, room;
        private readonly HouseDef[] houses;
        private uint seed;

        internal Census(NeighbourRules rules, HouseDef[] houses, IEnumerable<string> reserved)
        {
            this.rules = rules;
            this.houses = houses;
            seed = rules.Seed * 2654435761u + 17;
            taken = new HashSet<string>(reserved);
            tenants = new int[houses.Length];
            room = new int[houses.Length];
            for (int h = 0; h < houses.Length; h++)
            {
                room[h] = rules.MinTenants + Draw(rules.MaxTenants - rules.MinTenants + 1);
                surnameOf.Add(null);
            }
        }

        internal int Draw(int count)
        {
            seed = seed * 1664525 + 1013904223;
            return count <= 1 ? 0 : (int)((seed >> 8) % (uint)count);
        }

        /// <summary>One keeper per address, in address order, so the person ID of a first keeper equals the address index.</summary>
        internal void Keepers(string[] keepers, string[] trades, Point[] doors, bool[] business)
        {
            for (int m = 0; m < keepers.Length; m++)
            {
                Split(keepers[m], business[m] ? "manager" : "shopkeeper", trades[m], out string first, out string last, out string trade, out bool woman);
                int house = Nearest(doors[m]);
                if (surnameOf[house] == null) surnameOf[house] = last;
                Add(first + " " + last, trade, woman, house, m);
            }
        }

        /// <summary>Households fill the remaining room of every house.</summary>
        internal void Households()
        {
            for (int h = 0; h < houses.Length; h++)
                while (tenants[h] < room[h])
                {
                    if (surnameOf[h] == null) surnameOf[h] = Pick(rules.Surnames);
                    // Now and then a lodger with another name rents the back room.
                    string last = Draw(100) < 15 ? Pick(rules.Surnames) : surnameOf[h];
                    bool woman = Draw(100) < 46;
                    Add(UniqueName(woman, last), Pick(woman ? rules.WomenTrades : rules.MenTrades), woman, h, -1);
                }
        }

        /// <summary>The nearest tenants without work take the jobs at the businesses.</summary>
        internal void Hire(Point[] doors, int keepers)
        {
            foreach (var post in rules.Staff)
            {
                if (post.Site < 0 || post.Site >= doors.Length) continue;
                int best = -1;
                for (int r = keepers; r < people.Count; r++)
                    if (people[r].Work < 0 && (best < 0 || houses[people[r].Home].Door.Distance(doors[post.Site]) < houses[people[best].Home].Door.Distance(doors[post.Site]))) best = r;
                if (best < 0) return;
                var person = people[best];
                person.Work = post.Site;
                person.Trade = post.Trade;
                people[best] = person;
            }
        }

        /// <summary>Street bodies: dresses for women, and the central bodies for the people who live nearest Mulberry Street.</summary>
        internal Resident[] Dress(Func<int, bool> central)
        {
            int[] next = new int[4];
            for (int r = 0; r < people.Count; r++)
            {
                var person = people[r];
                var door = houses[person.Home].Door;
                bool middle = Math.Abs(door.X) < rules.PitchX && Math.Abs(door.Z) < rules.PitchZ;       // the four blocks round the central crossing
                person.Look = NextLook(person.Woman, middle, ref next[(person.Woman ? 2 : 0) + (middle ? 1 : 0)], central);
                people[r] = person;
            }
            return people.ToArray();
        }

        private int NextLook(bool woman, bool middle, ref int cursor, Func<int, bool> central)
        {
            for (int tries = 0; tries < rules.Bodies * 2; tries++)
            {
                int look = cursor++ % rules.Bodies;
                if (DistrictSimulation.WomanLook(look) == woman && central(look) == middle) return look;
            }
            for (int look = 0; look < rules.Bodies; look++) if (DistrictSimulation.WomanLook(look) == woman) return look;
            return 0;
        }

        internal int Count => people.Count;

        private void Add(string name, string trade, bool woman, int house, int work)
        {
            people.Add(new Resident
            {
                Name = name, Trade = trade, Woman = woman, Home = house, Work = work, BirthYear = rules.OldestBirth + Draw(rules.YoungestBirth - rules.OldestBirth + 1),
                Health = 100, Fear = rules.StartFear, Life = Life.Well, Place = Whereabouts.Indoors, Location = houses[house].Door
            });
            tenants[house]++;
        }

        // Nearest house with room left, or the nearest house at all.
        private int Nearest(Point door)
        {
            int best = -1;
            for (int h = 0; h < houses.Length; h++)
                if (tenants[h] < room[h] && (best < 0 || houses[h].Door.Distance(door) < houses[best].Door.Distance(door))) best = h;
            if (best >= 0) return best;
            for (int h = 0; h < houses.Length; h++) if (best < 0 || houses[h].Door.Distance(door) < houses[best].Door.Distance(door)) best = h;
            return best;
        }

        private string Pick(string[] list) => list[Draw(list.Length)];

        private string UniqueName(bool woman, string last)
        {
            var firsts = woman ? rules.Women : rules.Men;
            for (int tries = 0; tries < 40; tries++)
            {
                string name = Pick(firsts) + " " + last;
                if (taken.Add(name)) return name;
            }
            // A middle initial tells two cousins apart.
            for (char initial = 'A'; ; initial++)
            {
                string name = Pick(firsts) + " " + initial + ". " + last;
                if (taken.Add(name) || initial == 'Z') return name;
            }
        }

        // "The distiller" becomes a real name with that trade. "Mrs. Gallo" gets a first name. "Name, trade" keeps both.
        private void Split(string text, string fallbackTrade, string givenTrade, out string first, out string last, out string trade, out bool woman)
        {
            text = string.IsNullOrWhiteSpace(text) ? "The " + fallbackTrade : text.Trim();
            trade = string.IsNullOrEmpty(givenTrade) ? fallbackTrade : givenTrade;
            int comma = text.IndexOf(',');
            if (comma > 0)
            {
                trade = text.Substring(comma + 1).Trim();
                text = text.Substring(0, comma).Trim();
            }
            string[] words = text.Split(' ');
            woman = words[0] is "Mrs." or "Miss" or "Ms." or "Sister" || Array.IndexOf(rules.Women, words[0]) >= 0;
            if (words[0] == "The")
            {
                trade = text.Substring(4);
                woman = Draw(100) < 30;
                last = Pick(rules.Surnames);
                first = UniqueFirst(woman, last);
                return;
            }
            bool title = words[0].EndsWith(".") || words[0] is "Miss" or "Sister" or "Chef" or "Father" or "Big" or "Little";
            if (title && words.Length > 1)
            {
                last = string.Join(" ", words, 1, words.Length - 1);
                first = UniqueFirst(woman, last);
                return;
            }
            if (words.Length == 1)
            {
                first = words[0];
                last = Pick(rules.Surnames);
                taken.Add(first + " " + last);
                return;
            }
            first = words[0];
            last = string.Join(" ", words, 1, words.Length - 1);
            taken.Add(text);
        }

        private string UniqueFirst(bool woman, string last)
        {
            string name = UniqueName(woman, last);
            return name.Substring(0, name.Length - last.Length - 1);
        }
    }
}
