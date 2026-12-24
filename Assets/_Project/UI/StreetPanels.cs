using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Photographs of the crew at the left edge: name, a thin line of health, and marks for a gun and a car.
    /// What somebody is doing is written beside the photograph under the mouse, and stays there while somebody is in trouble.
    /// </summary>
    internal sealed class CrewPanel
    {
        private const int Weak = 40;                // health below which the line turns red

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Button[] cards;
        private readonly Label[] names, notes;
        private readonly VisualElement[] health, weapons, keys;

        internal CrewPanel(LittleItaly game, VisualElement root, Texture2D[] photos, Action<int> cars)
        {
            this.game = game;
            sim = game.Sim;
            int count = sim.PlayerCount;
            cards = new Button[count];
            names = new Label[count];
            notes = new Label[count];
            health = new VisualElement[count];
            weapons = new VisualElement[count];
            keys = new VisualElement[count];
            var crew = root.Q("crew");
            for (int i = 0; i < count; i++) crew.Add(Card(i, photos[i], cars));
        }

        private Button Card(int id, Texture2D photo, Action<int> cars)
        {
            var card = cards[id] = new Button(() => game.Portrait(id, Keyboard.current?.shiftKey.isPressed == true)) { focusable = false };
            card.AddToClassList("soldier");
            Elements.Part(card, "portrait").style.backgroundImage = photo;
            names[id] = Elements.Text(card, "name", "deco");
            health[id] = Elements.Part(Elements.Part(card, "gauge"), "level");
            var marks = Elements.Part(card, "soldierMarks");
            weapons[id] = Elements.Part(marks, "soldierMark");
            Elements.Part(weapons[id], "icon", "gun");
            keys[id] = Elements.Part(marks, "soldierMark", "press");
            Elements.Part(keys[id], "icon", "car");
            keys[id].pickingMode = PickingMode.Position;
            // The mark is a small button of its own, so the photograph under it must not take the click.
            keys[id].RegisterCallback<PointerDownEvent>(press => press.StopPropagation());
            keys[id].RegisterCallback<PointerUpEvent>(release => { release.StopPropagation(); cars(id); });
            notes[id] = Elements.Text(Elements.Part(card, "soldierNote"));
            return card;
        }

        internal void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var person = sim.Crew[i];
                bool active = person.Condition == Condition.Active;
                cards[i].EnableInClassList("chosen", game.Selected(i));
                cards[i].EnableInClassList("down", !active);
                cards[i].EnableInClassList("trouble", !active);
                names[i].text = person.Nickname;
                notes[i].text = active ? Duty(i, person) : Absence(i, person);
                health[i].style.width = Length.Percent(person.Health);
                health[i].EnableInClassList("weak", person.Health < Weak);
                Elements.Show(weapons[i], sim.Jobs != null && sim.Armed(i));
                Elements.Show(keys[i], sim.Cars != null);
                keys[i].EnableInClassList("faint", sim.Cars == null || sim.CarOf(i) < 0 && sim.RideOf(i) < 0);
            }
        }

        private string Duty(int i, in CharacterRecord person)
        {
            if (sim.Chasing(i) >= 0) return "Chasing a witness";
            if (sim.RideOf(i) >= 0) return sim.Fleeing(sim.RideOf(i)) ? "Driving for their life" : sim.Cars[sim.RideOf(i)].Driver == i ? "At the wheel" : "Riding along";
            if (sim.WalkingToCar(i) >= 0) return "Walking to the car";
            if (sim.Foe(i) >= 0) return (sim.UsesGun(i) ? "Shooting at " : "Fighting ") + sim.Crew[sim.Foe(i)].Nickname;
            if (person.Order == Order.Job) return Job(sim.Tasks[i]);
            if (person.Destination < 0) return person.Travelling ? "On the move" : person.Role;
            string place = sim.Catalog[person.Destination].Name;
            return person.Travelling ? "On the way to " + place : person.Order switch
            {
                Order.Guard => "Guarding " + place, Order.Collect => "Collecting at " + place, Order.Operate => "Running " + place, _ => "Fighting at " + place
            };
        }

        private string Job(in JobTask task)
        {
            foreach (var job in game.charter.underworld.jobs)
                if (job.kind == task.Kind) return task.Kind == JobKind.Protect ? "Guarding " + sim.Crew[task.Who].Nickname : task.Started > 0 ? job.progress : job.title + ", " + Target(task);
            return "On a job";
        }

        private string Target(in JobTask task) => task.Aim switch
        {
            Aim.Person => sim.Crew[task.Who].Nickname, Aim.Resident => sim.Residents[task.Who].Name, Aim.Truck => "a delivery", _ => sim.PlaceName(task.Mark)
        };

        private string Absence(int i, in CharacterRecord person)
        {
            if (person.Condition == Condition.Held) return sim.Cellar[i] < 0 ? "Taken prisoner!" : "In a cellar, " + Seconds(person.ReleaseTick) + "s to ransom";
            if (sim.Emergency != null && sim.Wounds[i] == Trauma.Bleeding) return "Bleeding, " + Seconds(sim.BleedOut[i]) + "s left";
            if (sim.Emergency != null && sim.Wounds[i] == Trauma.Aboard) return "In the ambulance";
            if (sim.DeadInStreet(i)) return "Dead, waiting for the ambulance";      // nobody replaces the dead before the body is gone
            string wait = Seconds(person.ReleaseTick) + "s";
            if (person.Condition == Condition.Booked) return "Booked, " + wait;
            return (sim.Emergency != null && sim.Wounds[i] == Trauma.Dead ? "Arrives in " : "Hospital, ") + wait;
        }

        private int Seconds(int tick) => Mathf.Max(0, (int)((tick - sim.Clock.Ticks + sim.Rules.Frequency - 1) / sim.Rules.Frequency));
    }

    /// <summary>
    /// The order board for the selected soldiers. Jobs is the main button. Orders that need a fight or a chosen business lie
    /// on a small board above it and are only there while they make sense.
    /// </summary>
    internal sealed class OrderDock
    {
        private const float FightNear = 25;         // metres to a fight at which combat orders come up

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Texture2D[] photos;
        private readonly VisualElement board, context, face, vigor, operateIcon;
        private readonly Label armText, carText, member, status, operateText, operateKey;
        private readonly Button jobs, arm, car, operate, guard, collect, talk, cover, line, flank, treat, battle;
        private readonly Button[] stances = new Button[3];

        internal OrderDock(LittleItaly game, VisualElement root, Texture2D[] photos, Func<string, Action, Button> on, Action file, Action cars)
        {
            this.game = game;
            this.photos = photos;
            sim = game.Sim;
            board = root.Q("dock"); context = root.Q("context"); jobs = root.Q<Button>("openJobs");
            face = root.Q("face"); vigor = root.Q("vigor"); operateIcon = root.Q("operateIcon");
            member = root.Q<Label>("member"); status = root.Q<Label>("status");
            operateText = root.Q<Label>("operateText"); operateKey = root.Q<Label>("operateKey");
            operate = on("operate", () => game.Issue(sim.Buildings[game.Address].Owner > 0 ? Order.Takeover : Order.Operate));
            guard = on("guard", () => game.Issue(Order.Guard));
            collect = on("collect", () => game.Issue(Order.Collect));
            talk = on("talk", game.SitDown);
            cover = on("cover", () => game.Deploy(Formation.Cover));
            line = on("line", () => game.Deploy(Formation.Line));
            flank = on("flank", () => game.Deploy(Formation.Flank));
            treat = on("treat", game.Treat);
            battle = on("battle", game.BattleView);
            on("openFile", file);
            on("barClose", game.ClearSelection);
            arm = on("arm", game.SwapGun);
            armText = root.Q<Label>("armText");
            car = on("openCars", cars);
            carText = root.Q<Label>("carText");
            Elements.Show(arm, sim.Jobs != null);
            stances[(int)Stance.Aggressive] = on("aggressive", () => game.SetStance(Stance.Aggressive));
            stances[(int)Stance.Defensive] = on("defensive", () => game.SetStance(Stance.Defensive));
            stances[(int)Stance.HoldFire] = on("holdfire", () => game.SetStance(Stance.HoldFire));
        }

        /// <summary>Write the board. The small one above it waits while the folder of jobs is open.</summary>
        internal void Refresh(bool shown, bool room)
        {
            Elements.Slide(board, shown);
            if (!shown) { Elements.Slide(context, false); return; }
            var person = sim.Crew[game.Member];
            face.style.backgroundImage = photos[game.Member];
            member.text = game.SelectedCount > 1 ? person.Nickname + " and " + (game.SelectedCount - 1) + " more" : person.Nickname;
            status.text = Post(person);
            vigor.style.width = Length.Percent(person.Health);
            jobs.EnableInClassList("chosen", !room);
            for (int i = 0; i < stances.Length; i++) stances[i].EnableInClassList("chosen", (int)person.Stance == i);
            bool carries = sim.Armed(game.Member);
            armText.text = carries ? "Return" : "Arm";
            if (sim.Jobs != null) arm.SetEnabled(person.Condition == Condition.Active && person.Order != Order.Takeover && (carries || sim.Stores[0].Guns > 0));
            Elements.Show(car, sim.Cars != null);
            carText.text = sim.CarOf(game.Member) >= 0 ? "Keys" : "Car";
            Context(room);
        }

        private string Post(in CharacterRecord person)
        {
            if (person.Condition != Condition.Active) return person.Condition == Condition.Booked ? "In custody" : person.Condition == Condition.Held ? "Prisoner" : "Wounded";
            if (sim.Foe(game.Member) >= 0) return sim.UsesGun(game.Member) ? "In a gunfight" : "In a fist fight";
            if (sim.RideOf(game.Member) >= 0) return "In the " + sim.CarBook.Models[sim.Cars[sim.RideOf(game.Member)].Model].Name;
            if (person.Travelling) return "On the move";
            return !sim.InCover(game.Member) ? person.Role : sim.Fighters[game.Member].Slot % 2 == 0 ? "Behind a car" : "Behind crates";
        }

        // ---------------------------------------------------------------- orders that need a reason
        private void Context(bool room)
        {
            bool fight = Fight(), hurt = Hurt(), business = !fight && Business();
            Elements.Slide(context, room && (fight || hurt || business));
            Elements.Show(cover, fight);
            Elements.Show(line, fight);
            Elements.Show(flank, fight);
            Elements.Show(battle, fight);
            Elements.Show(treat, hurt);
            if (!business)
            {
                Elements.Show(operate, false);
                Elements.Show(guard, false);
                Elements.Show(collect, false);
                Elements.Show(talk, false);
            }
            var formation = sim.Fighters[game.Member].Formation;
            cover.EnableInClassList("chosen", formation == Formation.Cover);
            line.EnableInClassList("chosen", formation == Formation.Line);
            flank.EnableInClassList("chosen", formation == Formation.Flank);
        }

        private bool Hurt()
        {
            for (int i = 0; i < sim.PlayerCount; i++)
                if (game.Selected(i) && sim.Crew[i].Condition == Condition.Active && sim.Crew[i].Health < 60) return true;
            return false;
        }

        // Somebody of the group is fighting, or a fight is going on round the corner.
        private bool Fight()
        {
            for (int i = 0; i < sim.PlayerCount; i++)
            {
                if (!game.Selected(i) || sim.Crew[i].Condition != Condition.Active) continue;
                for (int j = 0; j < sim.Crew.Length; j++)
                    if (sim.Crew[j].Condition == Condition.Active && sim.Fighting(j) && sim.Crew[j].Location.Distance(sim.Crew[i].Location) < FightNear) return true;
            }
            return false;
        }

        // The chosen address is a business: run it, take it, guard it or empty the till.
        private bool Business()
        {
            if (!game.Picked || game.Aim != Aim.Address || game.Mark != game.Address || sim.Catalog[game.Address].Input == Goods.None) return false;
            int owner = sim.Buildings[game.Address].Owner;
            if (owner < 0) return false;
            bool rival = owner > 0, pact = rival && sim.AtPeace(0, owner);
            operateText.text = !rival ? "Run it" : pact ? "Under truce" : sim.Challenger[game.Address] == 0 ? "Reinforce" : "Take it, $" + sim.War.Fee;
            operateKey.text = rival ? "T" : "F";
            operateIcon.EnableInClassList("take", rival);
            operateIcon.EnableInClassList("operate", !rival);
            operate.SetEnabled(!pact && (owner == 0 || sim.Challenger[game.Address] <= 0));
            Elements.Show(operate, true);
            Elements.Show(guard, !rival);
            Elements.Show(collect, !rival);
            Elements.Show(talk, rival);
            return true;
        }
    }

    /// <summary>
    /// News of the street. The latest line comes as a clipping from the evening paper and leaves again, the paper itself
    /// keeps the evening. A telegram arrives when something needs an answer now.
    /// </summary>
    internal sealed class StreetNews
    {
        private const int Lines = 12;
        private const float Reading = 7;            // seconds a clipping stays

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement alarm, icon, clipping, paper;
        private readonly Label title, text, hour, actionText, key, clipHour, clipText;
        private readonly Button action;
        private readonly Label[] hours = new Label[Lines], stories = new Label[Lines];
        private readonly VisualElement[] rows = new VisualElement[Lines];
        private Action respond;
        private string last, wired, symbol;
        private float clipUntil;

        internal StreetNews(LittleItaly game, VisualElement root, Func<string, Action, Button> on, Action open)
        {
            this.game = game;
            sim = game.Sim;
            alarm = root.Q("alarm"); icon = root.Q("alarmIcon"); paper = root.Q("history");
            title = root.Q<Label>("alarmTitle"); text = root.Q<Label>("alarmText"); hour = root.Q<Label>("alarmHour");
            actionText = root.Q<Label>("alarmActionText"); key = root.Q<Label>("alarmKey");
            clipHour = root.Q<Label>("clipHour"); clipText = root.Q<Label>("clipText");
            action = on("alarmAction", () => respond?.Invoke());
            clipping = on("clipping", open);
            on("closeNews", open);
            var lines = root.Q("lines");
            for (int i = 0; i < Lines; i++)
            {
                rows[i] = Elements.Part(lines, "wire");
                hours[i] = Elements.Text(rows[i], "hour", "deco");
                stories[i] = Elements.Text(rows[i], "copy");
                Elements.Show(rows[i], false);
            }
        }

        internal void Refresh(bool street, bool reading)
        {
            // The wire goes back to the simulation's headline after every order. Only a new headline is printed.
            if (game.Report != last)
            {
                last = game.Report;
                if (last != sim.News || last != wired) Print(last);
                if (last == sim.News) wired = last;
            }
            bool urgent = street && Urgent();
            alarm.EnableInClassList("low", game.OnMap);
            Elements.Slide(alarm, urgent);
            Elements.Slide(paper, street && reading);
            // On the map the telegram lies where the clipping would be.
            Elements.Slide(clipping, street && !reading && !(urgent && game.OnMap) && Time.unscaledTime < clipUntil);
        }

        private void Print(string story)
        {
            if (string.IsNullOrEmpty(story) || story == stories[0].text) return;
            for (int i = Lines - 1; i > 0; i--)
            {
                hours[i].text = hours[i - 1].text;
                stories[i].text = stories[i - 1].text;
                rows[i].style.display = rows[i - 1].style.display;
            }
            hours[0].text = clipHour.text = Now();
            stories[0].text = clipText.text = story;
            Elements.Show(rows[0], true);
            clipUntil = Time.unscaledTime + Reading;
        }

        private string Now()
        {
            int minutes = (int)(game.Hour * 60);
            return $"{minutes / 60 % 24:00}:{minutes % 60:00}";
        }

        // The most urgent event wins. A witness can still be stopped, so that comes first.
        private bool Urgent()
        {
            if (sim.Result != Outcome.Playing) return false;
            for (int s = 0; sim.Emergency != null && s < sim.Witnesses.Length; s++)
            {
                var witness = sim.Witnesses[s];
                if (witness.State is not (WitnessState.Running or WitnessState.Calling) || !Ours(s)) continue;
                string place = sim.PlaceName(s);
                return Raise("phone", false, witness.State == WitnessState.Calling ? "A witness is on the telephone" : "A witness is running",
                    (witness.Suspect == 0 ? "They can describe our people at " : "They saw what happened at ") + place + ". " + Distance(witness) + " m from the telephone.", "Stop them", "R", game.Intercept);
            }
            for (int s = 0; s < sim.Catalog.Length; s++)
                if (sim.Buildings[s].Owner == 0 && sim.Challenger[s] > 0)
                {
                    int site = s;
                    return Raise("guard", false, sim.Catalog[s].Name + " is under attack", sim.War.Names[sim.Challenger[s]] + " soldiers are at the door.", "Defend", "G", () => game.Defend(site));
                }
            if (Hunted() || Prisoner()) return true;
            if (sim.Emergency != null && sim.Patrol.State is CallState.Responding or CallState.Working && sim.Patrol.Target >= 0 && Ours(sim.Patrol.Target))
                return Raise("police", true, sim.Patrol.State == CallState.Working ? "Police are on the scene" : "A patrol car is on its way",
                    sim.Patrol.Suspect == 0 ? "Get our people away from " + sim.PlaceName(sim.Patrol.Target) + " before they are seen." :
                        "Officers will end the fight at " + sim.PlaceName(sim.Patrol.Target) + " and book one attacker.", null, null, null);
            if (sim.Ledger.Police != Response.Quiet)
                return Raise("police", true, "The precinct is planning a raid", "The captain can make the report disappear.", "Open ledger", "L", game.ToggleLedger);
            return false;
        }

        // Somebody is on the way to one of our people.
        private bool Hunted()
        {
            for (int i = sim.PlayerCount; sim.Jobs != null && i < sim.Crew.Length; i++)
            {
                ref var task = ref sim.Tasks[i];
                if (!task.Active || task.Aim != Aim.Person || task.Who >= sim.PlayerCount || sim.Crew[i].Condition != Condition.Active) continue;
                int victim = task.Who;
                string name = sim.Crew[victim].Nickname;
                return Raise("skull", false, sim.War.Names[sim.Crew[i].Family] + " is after " + name, task.Kind switch
                {
                    JobKind.Kill => "They want " + name + " dead.", JobKind.Kidnap => "They want to take " + name + " away.", _ => "They want to teach " + name + " a lesson."
                } + " Send friends, or get off the street.", "Go there", null, () => { game.Select(victim, false); game.Land(game.models[victim].position, 24); });
            }
            return false;
        }

        private bool Prisoner()
        {
            for (int i = 0; sim.Jobs != null && i < sim.PlayerCount; i++)
            {
                if (sim.Crew[i].Condition != Condition.Held || sim.Cellar[i] < 0) continue;
                int cellar = sim.Cellar[i];
                return Raise("unlock", false, sim.Crew[i].Nickname + " is a prisoner", "Locked in the cellar of " + sim.Catalog[cellar].Name + ". The family pays the ransom when time runs out.",
                    "Break in", null, () => game.Offer(-1, -1, cellar));
            }
            return false;
        }

        private bool Ours(int site) => sim.Witnesses[site].Suspect == 0 || (site < sim.Catalog.Length ? sim.Challenger[site] == 0 || sim.Buildings[site].Owner == 0 : sim.Marks[site].Protector == 0);
        private int Distance(in Witness witness) => Mathf.CeilToInt(witness.Location.Distance(sim.Emergency.Phones[witness.Phone]));

        private bool Raise(string image, bool blue, string headline, string story, string answer, string shortcut, Action reply)
        {
            Elements.Picture(icon, ref symbol, image);
            if (title.text != headline) hour.text = Now();          // the hour of the telegram, not of the clock on the wall
            alarm.EnableInClassList("blue", blue);
            title.text = headline;
            text.text = story;
            respond = reply;
            Elements.Show(action, reply != null);
            actionText.text = answer;
            key.text = shortcut;
            Elements.Show(key, shortcut != null);
            return true;
        }
    }
}
