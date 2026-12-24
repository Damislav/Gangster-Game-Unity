using MafiaSim.Core;
using Rossi.Gameplay;

namespace Rossi.UI
{
    /// <summary>What the family knows about whatever the mouse points at, in up to four short lines.</summary>
    internal struct Facts
    {
        internal string Name, Role, State, Warning;
    }

    /// <summary>Turns soldiers, civilians, trucks and addresses into words for the name card and the menu.</summary>
    internal sealed class Acquaintance
    {
        private const int Terrified = 60, Afraid = 25;      // fear from 0 to 100

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;

        internal Acquaintance(LittleItaly game)
        {
            this.game = game;
            sim = game.Sim;
        }

        /// <summary>Short name for a sentence.</summary>
        internal string Name(Target target) => target.Aim switch
        {
            Aim.Person => sim.Crew[target.Who].Nickname,
            Aim.Resident => sim.Residents[target.Who].Name,
            Aim.Truck => "the delivery for " + sim.PlaceName(sim.Trucks[target.Who].Destination),
            _ => sim.PlaceName(target.Who)
        };

        internal Facts Describe(Target target) => target.Aim switch
        {
            Aim.Person => Soldier(target.Who),
            Aim.Resident => Civilian(target.Who),
            Aim.Truck => Delivery(sim.Trucks[target.Who]),
            _ => Place(target.Who)
        };

        // ---------------------------------------------------------------- soldiers
        private Facts Soldier(int i)
        {
            ref var person = ref sim.Crew[i];
            bool ours = person.Family == 0;
            return new Facts
            {
                Name = person.Name,
                Role = person.Role + (ours ? ", one of ours" : ", " + sim.War.Names[person.Family] + " family"),
                State = Health(i, person) + (sim.RideOf(i) >= 0 ? ", in the " + sim.CarBook.Models[sim.Cars[sim.RideOf(i)].Model].Name : "") + (sim.Jobs != null ? sim.Armed(i) ? ". Carries a gun" : ". Unarmed" : ""),
                Warning = ours ? Enemies(i) : Revenge(i, person.Family)
            };
        }

        private string Health(int i, in CharacterRecord person)
        {
            if (person.Condition == Condition.Held) return "Prisoner";
            if (person.Condition == Condition.Booked) return "In custody";
            if (sim.DeadInStreet(i)) return "Dead";
            if (person.Condition == Condition.Recovering) return sim.Emergency != null && sim.Wounds[i] == Trauma.Dead ? "New recruit, on the way" : "Badly wounded";
            if (sim.Foe(i) >= 0) return "Fighting " + sim.Crew[sim.Foe(i)].Nickname + ", health " + person.Health;
            return person.Health >= 85 ? "Healthy" : person.Health >= 50 ? "Hurt, health " + person.Health : "Badly hurt, health " + person.Health;
        }

        private string Enemies(int i)
        {
            for (int f = 1; sim.Grudge != null && f < sim.Grudge.Length; f++) if (sim.Grudge[f] == i) return "The " + sim.War.Names[f] + " family wants revenge";
            return null;
        }

        private string Revenge(int i, int family)
        {
            if (sim.Jobs == null) return null;
            ref var task = ref sim.Tasks[i];
            if (task.Active && task.Aim == Aim.Person && task.Who < sim.PlayerCount) return "Is coming for " + sim.Crew[task.Who].Nickname;
            int enemy = sim.Grudge[family];
            return enemy >= 0 && enemy < sim.PlayerCount ? "Wants revenge on " + sim.Crew[enemy].Nickname : null;
        }

        // ---------------------------------------------------------------- civilians
        private Facts Civilian(int r)
        {
            ref var person = ref sim.Residents[r];
            return new Facts
            {
                Name = person.Name,
                Role = person.Trade + (person.Work >= 0 ? ", " + sim.PlaceName(person.Work) : "") + ", age " + sim.Age(r),
                State = Mood(person) + ". " + Whereabouts(r, person),
                Warning = Testimony(person)
            };
        }

        private static string Mood(in Resident person) => person.Life switch
        {
            Life.Dead => "Dead", Life.Held => "Held prisoner", Life.Hurt => "Hurt",
            _ => person.Place == MafiaSim.Core.Whereabouts.Fleeing ? "Running away" : person.Fear >= Terrified ? "Terrified of us" : person.Fear >= Afraid ? "Afraid of us" : "Calm"
        };

        private string Whereabouts(int r, in Resident person)
        {
            if (person.Place != MafiaSim.Core.Whereabouts.Indoors) return "Lives at " + sim.HomeOf(r);
            bool working = person.Work >= 0 && person.Location.Distance(sim.Marks[person.Work].Door) < 1;
            return working ? "At work at " + sim.PlaceName(person.Work) : "At home at " + sim.HomeOf(r);
        }

        private string Testimony(in Resident person)
        {
            if (!person.Saw.Any || person.Saw.Family != 0 || person.Life == Life.Dead) return null;
            return "Witness against us. " + Story(person.Saw);
        }

        /// <summary>What a witness saw, and whether the police know.</summary>
        internal string Story(in Testimony saw)
        {
            string who = saw.Member >= 0 && saw.Member < sim.PlayerCount ? sim.Crew[saw.Member].Nickname : "our people";
            string where = saw.Mark >= 0 && saw.Mark < sim.Marks.Length ? " at " + sim.PlaceName(saw.Mark) : "";
            return "Saw " + who + where + (saw.Told ? " and told the police" : "");
        }

        // ---------------------------------------------------------------- trucks and addresses
        /// <summary>What a truck carries, in the words of the goods economy when it is on.</summary>
        internal static string Freight(DistrictSimulation sim, in Shipment truck)
        {
            if (sim.Economy == null || truck.Good < 0) return truck.Load + (truck.Load == 1 ? " load of " : " loads of ") + truck.Cargo.ToString().ToLowerInvariant();
            var good = sim.Economy.Goods[truck.Good];
            return truck.Load + " " + good.Unit + (truck.Load == 1 ? " of " : "s of ") + good.Name.ToLowerInvariant();
        }

        private Facts Delivery(in Shipment truck)
        {
            int owner = sim.EarnerOf(truck.Destination);
            return new Facts
            {
                Name = "Delivery for " + sim.PlaceName(truck.Destination),
                Role = owner < 0 ? "City freight" : sim.War.Names[owner] + " family",
                State = truck.Load > 0 ? Freight(sim, truck) : "Empty"
            };
        }

        private Facts Place(int m)
        {
            ref var mark = ref sim.Marks[m];
            int owner = sim.Holding(m), keeper = sim.KeeperOf(m);
            string person = keeper >= 0 ? sim.Residents[keeper].Name : mark.Keeper;
            bool business = m < sim.Catalog.Length;
            return new Facts
            {
                Name = sim.PlaceName(m),
                Role = business ? owner < 0 ? "City service" : sim.War.Names[owner] + " family" : mark.Kind == MarkKind.Smuggler ? "Guns under the counter" :
                    mark.Protector < 0 ? "Pays nobody" : "Pays " + sim.War.Names[mark.Protector],
                State = mark.State switch
                {
                    KeeperState.Dead => "Nobody runs this place now",
                    KeeperState.Held => person + (mark.Holder == 0 ? " is in our cellar" : " has disappeared"),
                    KeeperState.Hurt => person + " is in bandages",
                    _ => person + (owner == 0 ? "" : ", fear " + sim.Fear(m, 0) + " of " + sim.FearNeeded(m, 0))
                },
                Warning = game.Sim.Shut(m) ? "Boarded up" : null
            };
        }
    }
}
