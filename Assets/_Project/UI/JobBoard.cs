using System;
using MafiaSim.Core;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The list of jobs for the selected soldiers against the chosen address, person or truck, from a quiet threat to a bomb.
    /// Every button shows odds, police attention and equipment before the player commits.
    /// </summary>
    internal sealed class JobBoard
    {
        private static readonly string[] columns = JobCatalog.Styles, hints = JobCatalog.Promises;

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly JobSO[] jobs;
        private readonly VisualElement board, fear, need;
        private readonly Label place, keeper, guns, bombs, petrol, money, story;
        private readonly Button[] buttons;
        private readonly Label[] odds, costs;
        private readonly VisualElement[] tiers = new VisualElement[columns.Length];
        private readonly VisualElement mood;
        private int hovered = -1;

        /// <summary>Whether the board is on screen.</summary>
        internal bool Open { get; private set; }

        internal JobBoard(LittleItaly game, VisualElement root, Action refresh, Func<string, Action, Button> on)
        {
            this.game = game;
            sim = game.Sim;
            board = root.Q("jobs");
            place = root.Q<Label>("jobPlace"); keeper = root.Q<Label>("jobKeeper"); story = root.Q<Label>("jobStory");
            guns = root.Q<Label>("storeGuns"); bombs = root.Q<Label>("storeBombs"); petrol = root.Q<Label>("storePetrol"); money = root.Q<Label>("storeMoney");
            mood = board.Q(className: "fear");
            fear = root.Q("fearFill"); need = root.Q("fearNeed");
            on("jobsClose", Toggle);
            if (sim.Jobs == null) return;
            jobs = new JobSO[sim.Jobs.Jobs.Length];
            foreach (var job in game.charter.underworld.jobs) jobs[(int)job.kind] = job;
            buttons = new Button[jobs.Length];
            odds = new Label[jobs.Length];
            costs = new Label[jobs.Length];
            var body = root.Q("jobColumns");
            for (int c = 0; c < columns.Length; c++) body.Add(Column(c, refresh));
        }

        private VisualElement Column(int style, Action refresh)
        {
            var column = tiers[style] = new VisualElement();
            column.AddToClassList("jobColumn");
            column.AddToClassList(JobCatalog.StyleClasses[style]);
            Text(column, columns[style], "jobTier", "deco");
            Text(column, hints[style], "jobHint");
            for (int k = 0; k < jobs.Length; k++) if (jobs[k] && (int)jobs[k].style == style) column.Add(Entry(k, refresh));
            return column;
        }

        private Button Entry(int k, Action refresh)
        {
            var button = buttons[k] = new Button(() => { game.GiveJob((JobKind)k); refresh(); }) { focusable = false };
            button.AddToClassList("job");
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.AddToClassList("icon");
            icon.AddToClassList(jobs[k].icon);
            button.Add(icon);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("jobWords");
            button.Add(words);
            Text(words, jobs[k].title, "jobName");
            costs[k] = Text(words, "", "jobCost");
            odds[k] = Text(button, "", "jobOdds");
            button.RegisterCallback<PointerEnterEvent>(_ => { hovered = k; refresh(); });
            button.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == k) hovered = -1; refresh(); });
            return button;
        }

        private static Label Text(VisualElement parent, string words, params string[] styles)
        {
            var label = new Label(words) { pickingMode = PickingMode.Ignore };
            foreach (string style in styles) label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        internal void Toggle() => Open = !Open && sim.Jobs != null;
        internal void Show() => Open = sim.Jobs != null;
        internal bool Close()
        {
            bool was = Open;
            Open = false;
            return was;
        }

        internal void Refresh()
        {
            Elements.Slide(board, Open);
            if (!Open) return;
            Header();
            for (int c = 0; c < tiers.Length; c++) tiers[c].AddToClassList("hidden");
            for (int k = 0; k < buttons.Length; k++)
            {
                if (buttons[k] == null) continue;
                bool fits = Fits((JobKind)k);
                buttons[k].EnableInClassList("hidden", !fits);
                if (!fits) continue;
                tiers[(int)jobs[k].style].RemoveFromClassList("hidden");
                Fill(k);
            }
            story.text = hovered < 0 ? "Point at a job to read about it. Click a job to send " + game.GroupName + "." : Story(hovered);
        }

        // A person or a truck allows only a few jobs. The others would be noise.
        private bool Fits(JobKind kind)
        {
            if (game.Aim == Aim.Truck) return kind == JobKind.Ambush;
            if (game.Aim == Aim.Resident) return DistrictSimulation.Civil(kind);
            if (game.Aim == Aim.Person) return DistrictSimulation.Personal(kind) && kind == JobKind.Protect == (sim.Crew[game.Who].Family == 0);
            if (kind is JobKind.Protect or JobKind.Ambush) return false;
            return kind != JobKind.Rescue || game.Candidate(kind) is var member && member >= 0 && sim.Check(member, kind, game.Mark) != Obstacle.WrongPlace;
        }

        private void Header()
        {
            ref var store = ref sim.Stores[0];
            guns.text = store.Guns.ToString();
            bombs.text = store.Bombs.ToString();
            petrol.text = store.Petrol.ToString();
            money.text = CommandBoard.Dollars(sim.Purse(0));
            mood.EnableInClassList("hidden", game.Aim != Aim.Address);
            if (game.Aim == Aim.Person) { Soldier(sim.Crew[game.Who]); return; }
            if (game.Aim == Aim.Truck) { Delivery(sim.Trucks[game.Who]); return; }
            if (game.Aim == Aim.Resident) { Civilian(sim.Residents[game.Who]); return; }
            ref var mark = ref sim.Marks[game.Mark];
            place.text = mark.Name;
            keeper.text = Person(mark);
            fear.style.width = Length.Percent(sim.Fear(game.Mark, 0));
            need.style.left = Length.Percent(sim.FearNeeded(game.Mark, 0));
        }

        private void Soldier(in CharacterRecord person)
        {
            place.text = person.Nickname;
            string weapon = sim.Armed(game.Who) ? "carries a gun" : "unarmed";
            keeper.text = sim.War.Names[person.Family] + ", " + weapon + ", health " + person.Health + (person.Destination >= 0 ? ", at " + sim.Catalog[person.Destination].Name : "");
        }

        private void Civilian(in Resident person)
        {
            place.text = person.Name;
            keeper.text = person.Trade + (person.Saw.Any && person.Saw.Family == 0 ? ", a witness against us" : "");
        }

        private void Delivery(in Shipment truck)
        {
            int owner = sim.EarnerOf(truck.Destination);
            place.text = "Delivery for " + sim.PlaceName(truck.Destination);
            keeper.text = (owner < 0 ? "City freight" : sim.War.Names[owner]) + (truck.Load > 0 ? ", " + Acquaintance.Freight(sim, truck) : ", empty");
        }

        private string Person(in Mark mark) => mark.State switch
        {
            KeeperState.Held => mark.Holder == 0 ? mark.Keeper + " is in our cellar" : mark.Keeper + " has disappeared",
            KeeperState.Dead => "Nobody runs this place now",
            KeeperState.Hurt => mark.Keeper + " is in bandages",
            _ => mark.Keeper
        };

        private void Fill(int k)
        {
            int member = game.Candidate((JobKind)k);
            var obstacle = member < 0 ? Obstacle.Unavailable : game.Check(member, (JobKind)k);
            buttons[k].EnableInClassList("blocked", obstacle != Obstacle.None);
            int price = game.Aim == Aim.Address ? sim.PriceOf((JobKind)k, game.Mark) : 0;
            string heat = jobs[k].heat > 0 ? "Heat " + jobs[k].heat : "No heat";
            costs[k].text = obstacle != Obstacle.None ? Short(obstacle) : price > 0 ? heat + ", $" + price : heat + Tools(jobs[k]);
            odds[k].text = member < 0 || obstacle == Obstacle.WrongPlace ? "" : game.Odds(member, (JobKind)k, game.Helpers((JobKind)k)) + "%";
        }

        private static string Tools(JobSO job) => job.needsGun ? ", gun" : job.needsBomb ? ", bomb" : job.needsPetrol ? ", petrol" : "";

        private string Story(int k)
        {
            int member = game.Candidate((JobKind)k);
            var obstacle = member < 0 ? Obstacle.Unavailable : game.Check(member, (JobKind)k);
            string risk = jobs[k].witness == 0 ? " Nobody will notice." : " Chance of a witness " + jobs[k].witness + "%.";
            string what = game.Aim == Aim.Person && !string.IsNullOrEmpty(jobs[k].onPerson) ? jobs[k].onPerson : jobs[k].description;
            return what + (obstacle == Obstacle.None ? risk : " " + Reason(obstacle));
        }

        private static string Short(Obstacle obstacle) => obstacle switch
        {
            Obstacle.NeedsGun => "Needs a gun", Obstacle.NeedsBomb => "Needs a bomb", Obstacle.NeedsPetrol => "Needs petrol", Obstacle.NeedsMoney => "Too expensive",
            Obstacle.SoldOut => "Sold out", Obstacle.NotAfraid => "Not afraid enough", Obstacle.AlreadyPays => "Already pays", Obstacle.NeedsCaptive => "Needs a captive",
            Obstacle.Truce => "Under truce", Obstacle.OwnBusiness => "Our own place", Obstacle.NobodyThere => "Nobody there", Obstacle.Closed => "Closed",
            Obstacle.HoldingFire => "Holding fire", Obstacle.Contested => "Fight at the door", Obstacle.SomebodyElse => "Already on the way", Obstacle.WrongPlace => "Not here", Obstacle.OwnPeople => "One of ours",
            Obstacle.NoCar => "No car", Obstacle.CarTaken => "The car is taken", Obstacle.GarageFull => "No room for a car",
            _ => "Nobody available"
        };

        /// <summary>Full sentence that tells the player how to remove an obstacle.</summary>
        internal static string Reason(Obstacle obstacle) => obstacle switch
        {
            Obstacle.NeedsGun => "Somebody on this job must carry a gun. Buy one from the smuggler or rob the precinct armoury.",
            Obstacle.NeedsBomb => "Buy a bomb from the smuggler first.",
            Obstacle.NeedsPetrol => "Buy petrol from the smuggler first.",
            Obstacle.NeedsMoney => "The family cannot pay for this yet.",
            Obstacle.SoldOut => "The smuggler has no guns left. The next one arrives in a few minutes.",
            Obstacle.NotAfraid => "The keeper is not afraid of us yet. Threaten them, beat them up or smash the place.",
            Obstacle.AlreadyPays => "This keeper already pays us.",
            Obstacle.NeedsCaptive => "Kidnap the keeper first.",
            Obstacle.Truce => "The sit-down agreement protects this address.",
            Obstacle.OwnBusiness => "This is our own business.",
            Obstacle.OwnPeople => "That is one of ours.",
            Obstacle.NobodyThere => "There is nobody to talk to.",
            Obstacle.Closed => "The place is boarded up. Come back later.",
            Obstacle.HoldingFire => "Soldiers who hold fire do not raid. Change the stance first.",
            Obstacle.Contested => "Another fight is going on there.",
            Obstacle.SomebodyElse => "Somebody is already on the way.",
            Obstacle.NoCar => "There is no car to drive.",
            Obstacle.CarTaken => "Somebody else is sitting in that car.",
            Obstacle.GarageFull => "The family has no room for another car.",
            Obstacle.WrongPlace => "This job needs another kind of place. The marked targets fit.",
            _ => "Choose a soldier who is on the street."
        };
    }
}
