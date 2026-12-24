using System;

namespace MafiaSim.Core
{
    /// <summary>
    /// What people answer to a soldier. A sentence is chosen or built once when a job ends, never per tick,
    /// and it is always the one who was spoken to who says it.
    /// </summary>
    public sealed partial class DistrictSimulation
    {
        private static readonly string[] refusals = { "I didn't see nothing. I don't know nothing.", "Please. I have a family.", "Not here. They have ears everywhere." };
        private static readonly string[] brushOffs = { "Get lost. I got nothing to say.", "I'm busy. Try the priest.", "I don't talk to gangsters." };
        private static readonly string[] greetings = { "You're all right. Come by for coffee.", "Quiet week, thank God.", "My cousin says you people keep your word." };
        private static readonly string[] frightened = { "All right, all right! Whatever you say.", "I never saw you. I swear on my mother.", "Don't hurt nobody. I understand." };
        private static readonly string[] defiant = { "You don't scare me. Get out.", "I buried two brothers. Try me.", "Go bark somewhere else." };
        private static readonly string[] bought = { "For this? I never saw you.", "My eyes are bad these days. Very bad.", "What a generous stranger." };
        private static readonly string[] honest = { "Keep your money. I'm no rat.", "Not for that price.", "Put it away before somebody sees." };

        // The answer to a word, a threat or an envelope. Null for silent jobs. Speaker is a civilian, or -1.
        private string Answer(JobKind kind, bool success, int family, int fear, int speaker) => kind switch
        {
            JobKind.Talk => success ? Rumour(family, fear, speaker) : Say(brushOffs),
            JobKind.Threaten => Say(success ? frightened : defiant),
            JobKind.Bribe => Say(success ? bought : honest),
            _ => null
        };

        // Never touches the job dice, so talking cannot change the luck of the next job.
        private int Whim(int count) => town != null ? Draw(count) : (int)((Clock.Ticks / 7 + Reported) % count);
        private string Say(string[] lines) => lines[Whim(lines.Length)];

        // Something useful for the family that asks: a witness, a rival's plan, the smuggler's stock or a delivery.
        private string Rumour(int family, int fear, int speaker)
        {
            if (fear >= (town == null ? 70 : town.BlindFear)) return Say(refusals);
            if (speaker >= 0)
            {
                // Nobody has fresh news every minute.
                if (affairs[speaker].RumourAt > Clock.Ticks) return Say(greetings);
                affairs[speaker].RumourAt = (int)Clock.Ticks + town.RumourTicks;
            }
            int first = Whim(4);
            for (int i = 0; i < 4; i++)
            {
                string news = ((first + i) % 4) switch { 0 => AboutWitness(family, speaker), 1 => AboutRival(family), 2 => AboutGuns(), _ => AboutTruck() };
                if (news != null) return news;
            }
            return Say(greetings);
        }

        private string AboutWitness(int family, int speaker)
        {
            int r = NextWitness(family, -1);
            if (r >= 0 && r == speaker) r = NextWitness(family, r);
            return r < 0 ? null : Residents[r].Name + " saw you. Lives at " + HomeOf(r) + ".";
        }

        private string AboutRival(int family)
        {
            int other = (family + 1 + Whim(2)) % 3;
            for (int i = other * PlayerCount; i < (other + 1) * PlayerCount; i++)
                if (Tasks[i].Active && Tasks[i].Aim == Aim.Address && Crew[i].Condition == Condition.Active) return "The " + War.Names[other] + " boys are after " + PlaceName(Tasks[i].Mark) + ".";
            for (int s = 0; s < Catalog.Length; s++)
                if (Buildings[s].Owner == other && Catalog[s].Kind != Site.Compound)
                    return "The " + War.Names[other] + " family keeps " + (Buildings[s].Protection == 0 ? "no guard" : Buildings[s].Protection == 1 ? "one guard" : Buildings[s].Protection + " guards") + " at " + Catalog[s].Name + ".";
            return null;
        }

        private string AboutGuns()
        {
            int smuggler = Smuggler;
            if (smuggler < 0) return null;
            int stock = Marks[smuggler].Stock;
            return Marks[smuggler].Keeper + (stock == 0 ? " is out of guns. Wait a little." : stock == 1 ? " has one gun left." : " has " + stock + " guns under the counter.");
        }

        private string AboutTruck()
        {
            if (Trucks.Length == 0) return null;
            ref var truck = ref Trucks[Whim(Trucks.Length)];
            if (Economy != null)
                return truck.Load == 0 ? null : "A truck with " + Economy.Goods[truck.Good].Name.ToLowerInvariant() + " goes to " + PlaceName(truck.Destination) + ".";
            return "The " + Catalog[truck.Destination].Input.ToString().ToLowerInvariant() + " truck goes to " + Catalog[truck.Destination].Name + ".";
        }

        // ---------------------------------------------------------------- talking to a rival soldier
        // Two soldiers on a corner. No heat, no witnesses and no fight, only words.
        private void Chat(int member, int person)
        {
            ref var task = ref Tasks[member];
            int now = (int)Clock.Ticks, family = Crew[member].Family;
            Crew[member].Travelling = false;
            Crew[member].Goal = Crew[member].Location;
            if (task.Started == 0)
            {
                task.Started = now;
                task.Ends = now + Jobs.Jobs[(int)JobKind.Talk].Ticks;
                return;
            }
            if (now < task.Ends) return;
            bool success = Roll(ChancePerson(member, JobKind.Talk, person, Mates(member)));
            string words = success ? Rumour(family, 0, -1) : Say(brushOffs);
            File(member, JobKind.Talk, person, success, words);
            QuitAll(Aim.Person, person, family);
            if (family == 0) News = Crew[person].Nickname + ": " + words;
        }
    }
}
