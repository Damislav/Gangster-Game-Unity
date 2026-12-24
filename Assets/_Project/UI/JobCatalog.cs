using MafiaSim.Core;
using Rossi.Data;
using Rossi.Gameplay;

namespace Rossi.UI
{
    /// <summary>Names, icons and short explanations of the jobs, for the job bar, the menu at the mouse and the target marks.</summary>
    internal sealed class JobCatalog
    {
        /// <summary>Jobs in the order the player reads them: from a word to a bomb, then the shopping.</summary>
        internal static readonly JobKind[] Order =
        {
            JobKind.Talk, JobKind.Threaten, JobKind.Extort, JobKind.Bribe, JobKind.BeatUp, JobKind.Vandalize, JobKind.Protect,
            JobKind.Raid, JobKind.BreakKnees, JobKind.Kidnap, JobKind.Ambush, JobKind.Rescue,
            JobKind.Kill, JobKind.Torch, JobKind.Bomb, JobKind.Torture,
            JobKind.BuyGun, JobKind.BuyBomb, JobKind.BuyPetrol, JobKind.RobArmoury
        };

        /// <summary>Names of the four categories, a short promise for each, their icon and their style class.</summary>
        internal static readonly string[] Styles = { "Legal", "Non violent", "Mild violent", "Extreme" },
            Promises = { "Nothing to hide", "Words, favours and money", "Fists, bats and broken glass", "Guns, fire and captives" },
            StyleIcons = { "talk", "cash", "fist", "skull" }, StyleClasses = { "legal", "nonviolent", "mildviolent", "extreme" };

        private readonly JobSO[] entries;
        private readonly DistrictSimulation sim;

        internal JobCatalog(LittleItaly game)
        {
            sim = game.Sim;
            if (sim.Jobs == null) return;
            entries = new JobSO[sim.Jobs.Jobs.Length];
            foreach (var job in game.charter.underworld.jobs) if (job && (int)job.kind < entries.Length) entries[(int)job.kind] = job;
        }

        private JobSO Entry(JobKind kind) => entries != null && (int)kind < entries.Length ? entries[(int)kind] : null;

        /// <summary>Category in the picker.</summary>
        internal JobStyle Style(JobKind kind) => Entry(kind) ? Entry(kind).style : JobStyle.Legal;
        internal string Title(JobKind kind) => Entry(kind) ? Entry(kind).title : kind.ToString();
        internal string Icon(JobKind kind) => Entry(kind) && !string.IsNullOrEmpty(Entry(kind).icon) ? Entry(kind).icon : "talk";

        /// <summary>Name that fits under an icon.</summary>
        internal string Label(JobKind kind) => kind switch
        {
            JobKind.Vandalize => "Smash up", JobKind.BuyGun => "Buy gun", JobKind.BuyBomb => "Buy bomb", JobKind.BuyPetrol => "Buy petrol", JobKind.RobArmoury => "Armoury",
            _ => Title(kind)
        };

        /// <summary>What a job costs: police attention, money and equipment.</summary>
        internal string Price(JobKind kind)
        {
            var job = sim.Jobs.Jobs[(int)kind];
            string heat = job.Heat > 0 ? "Heat " + job.Heat : "No heat";
            return heat + (job.Price > 0 ? ", $" + job.Price : "") + (job.Gun ? ", gun" : job.Bomb ? ", bomb" : job.Petrol ? ", petrol" : "");
        }

        /// <summary>The costs, with the chance that somebody sees it.</summary>
        internal string Risk(JobKind kind)
        {
            int witness = sim.Jobs.Jobs[(int)kind].Witness;
            return Price(kind) + (witness > 0 ? ", witness " + witness + "%" : "");
        }

        /// <summary>What happens, in one or two sentences.</summary>
        internal string Story(JobKind kind) => Entry(kind) ? Entry(kind).description : kind == JobKind.Talk ? "A friendly word. People tell what they have heard." : "";

        /// <summary>The obstacle in two words, for a button.</summary>
        internal static string Short(Obstacle obstacle) => obstacle switch
        {
            Obstacle.NeedsGun => "No gun", Obstacle.NeedsBomb => "No bomb", Obstacle.NeedsPetrol => "No petrol", Obstacle.NeedsMoney => "No money",
            Obstacle.SoldOut => "Sold out", Obstacle.NotAfraid => "No fear yet", Obstacle.NeedsCaptive => "No captive", Obstacle.HoldingFire => "Holding fire",
            Obstacle.Truce => "Truce", Obstacle.AlreadyPays => "Pays us", Obstacle.Closed => "Closed", Obstacle.Contested => "Fight there", Obstacle.SomebodyElse => "On the way",
            Obstacle.Unavailable => "Nobody free", Obstacle.OwnBusiness => "Ours", Obstacle.OwnPeople => "Ours",
            Obstacle.NoCar => "No car", Obstacle.CarTaken => "Car is taken", Obstacle.GarageFull => "No room",
            _ => "No target"
        };
    }
}
