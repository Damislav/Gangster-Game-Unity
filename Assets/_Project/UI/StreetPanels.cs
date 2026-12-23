using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Crew cards on the left and the standing of the three families below them.</summary>
    internal sealed class CrewPanel
    {
        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Button[] cards;
        private readonly Label[] names, roles, standings;
        private readonly VisualElement[] portraits, health, washed, weapons;

        internal CrewPanel(LittleItaly game, VisualElement root, Texture2D[] photos, Color[] colors)
        {
            this.game = game;
            sim = game.Sim;
            int count = sim.PlayerCount;
            cards = new Button[count];
            names = new Label[count];
            roles = new Label[count];
            portraits = new VisualElement[count];
            health = new VisualElement[count];
            weapons = new VisualElement[count];
            var crew = root.Q("crew");
            for (int i = 0; i < count; i++) crew.Add(Card(i, photos[i]));
            int families = sim.Families.Length;
            standings = new Label[families];
            washed = new VisualElement[families];
            var race = root.Q("race");
            for (int f = 0; f < families; f++) race.Add(Family(f, colors[f]));
        }

        private Button Card(int id, Texture2D photo)
        {
            var card = cards[id] = new Button(() => game.Portrait(id, Keyboard.current?.shiftKey.isPressed == true)) { focusable = false };
            card.AddToClassList("soldier");
            portraits[id] = Part(card, "portrait");
            portraits[id].style.backgroundImage = photo;
            var bio = Part(card, "bio");
            names[id] = Text(bio, "name");
            roles[id] = Text(bio, "role");
            health[id] = Part(Part(bio, "gauge"), "level", "green");
            weapons[id] = Part(card, "icon", "gun", "weapon");
            return card;
        }

        private VisualElement Family(int f, Color tint)
        {
            var row = new VisualElement();
            row.AddToClassList("family");
            var line = Part(row, "row", "between");
            Text(line, "familyName").text = sim.War.Names[f];
            line[0].style.color = tint;
            standings[f] = Text(line, "caption");
            washed[f] = Part(Part(row, "gauge"), "level");
            washed[f].style.backgroundColor = tint;
            return row;
        }

        private static VisualElement Part(VisualElement parent, params string[] classes)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) part.AddToClassList(name);
            parent.Add(part);
            return part;
        }

        private static Label Text(VisualElement parent, string style)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(style);
            parent.Add(label);
            return label;
        }

        internal void Refresh()
        {
            for (int i = 0; i < cards.Length; i++)
            {
                var person = sim.Crew[i];
                bool active = person.Condition == Condition.Active;
                cards[i].EnableInClassList("chosen", game.Selected(i));
                cards[i].EnableInClassList("down", !active);
                portraits[i].EnableInClassList("away", !active);
                names[i].text = person.Nickname;
                weapons[i].visible = sim.Jobs != null && sim.Armed(i);
                roles[i].text = active ? Duty(i, person) : Absence(i, person);
                health[i].style.width = Length.Percent(person.Health);
            }
            for (int f = 0; f < standings.Length; f++)
            {
                var family = sim.Families[f];
                standings[f].text = family.Turf + (family.Turf == 1 ? " business, $" : " businesses, $") + family.Washed;
                washed[f].style.width = Length.Percent(Mathf.Min(100, family.Washed * 100f / sim.Rules.Goal));
            }
        }

        private string Duty(int i, in CharacterRecord person)
        {
            if (sim.Chasing(i) >= 0) return "Chasing a witness";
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

    /// <summary>Orders for the selected soldiers.</summary>
    internal sealed class OrderDock
    {
        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Texture2D[] photos;
        private readonly VisualElement face, vigor, operateIcon;
        private readonly Label armText, member, status, operateText, operateKey;
        private readonly Button arm, operate, guard, collect, cover, line, flank;
        private readonly Button[] stances = new Button[3];

        internal OrderDock(LittleItaly game, VisualElement root, Texture2D[] photos, Func<string, Action, Button> on, Action file)
        {
            this.game = game;
            this.photos = photos;
            sim = game.Sim;
            face = root.Q("face"); vigor = root.Q("vigor"); operateIcon = root.Q("operateIcon");
            member = root.Q<Label>("member"); status = root.Q<Label>("status");
            operateText = root.Q<Label>("operateText"); operateKey = root.Q<Label>("operateKey");
            operate = on("operate", () => game.Issue(sim.Buildings[game.Address].Owner > 0 ? Order.Takeover : Order.Operate));
            guard = on("guard", () => game.Issue(Order.Guard));
            collect = on("collect", () => game.Issue(Order.Collect));
            on("talk", game.SitDown);
            cover = on("cover", () => game.Deploy(Formation.Cover));
            line = on("line", () => game.Deploy(Formation.Line));
            flank = on("flank", () => game.Deploy(Formation.Flank));
            on("treat", game.Treat);
            on("battle", game.BattleView);
            on("openFile", file);
            arm = on("arm", game.SwapGun);
            armText = root.Q<Label>("armText");
            arm.style.display = sim.Jobs == null ? DisplayStyle.None : DisplayStyle.Flex;
            stances[(int)Stance.Aggressive] = on("aggressive", () => game.SetStance(Stance.Aggressive));
            stances[(int)Stance.Defensive] = on("defensive", () => game.SetStance(Stance.Defensive));
            stances[(int)Stance.HoldFire] = on("holdfire", () => game.SetStance(Stance.HoldFire));
        }

        internal void Refresh()
        {
            var person = sim.Crew[game.Member];
            var fighter = sim.Fighters[game.Member];
            face.style.backgroundImage = photos[game.Member];
            int group = game.SelectedCount;
            member.text = group > 1 ? person.Nickname + " and " + (group - 1) + " more" : person.Nickname;
            status.text = Post(person);
            vigor.style.width = Length.Percent(person.Health);
            for (int i = 0; i < stances.Length; i++) stances[i].EnableInClassList("chosen", (int)person.Stance == i);
            cover.EnableInClassList("chosen", fighter.Formation == Formation.Cover);
            line.EnableInClassList("chosen", fighter.Formation == Formation.Line);
            flank.EnableInClassList("chosen", fighter.Formation == Formation.Flank);
            bool carries = sim.Armed(game.Member);
            armText.text = carries ? "Return" : "Arm";
            if (sim.Jobs != null) arm.SetEnabled(person.Condition == Condition.Active && person.Order != Order.Takeover && (carries || sim.Stores[0].Guns > 0));
            Business();
        }

        private string Post(in CharacterRecord person)
        {
            if (person.Condition != Condition.Active) return person.Condition == Condition.Booked ? "IN CUSTODY" : person.Condition == Condition.Held ? "PRISONER" : "WOUNDED";
            if (sim.Foe(game.Member) >= 0) return sim.UsesGun(game.Member) ? "GUNFIGHT" : "FIST FIGHT";
            if (person.Travelling) return "ON THE MOVE";
            return !sim.InCover(game.Member) ? person.Role.ToUpperInvariant() : sim.Fighters[game.Member].Slot % 2 == 0 ? "BEHIND A CAR" : "BEHIND CRATES";
        }

        private void Business()
        {
            int owner = sim.Buildings[game.Address].Owner;
            bool trade = sim.Catalog[game.Address].Input != Goods.None, rival = owner > 0, pact = rival && sim.AtPeace(0, owner);
            operateText.text = !rival ? "Operate" : pact ? "Under truce" : sim.Challenger[game.Address] == 0 ? "Reinforce" : "Take, $" + sim.War.Fee;
            operateKey.text = rival ? "T" : "F";
            operateIcon.EnableInClassList("take", rival);
            operateIcon.EnableInClassList("operate", !rival);
            bool here = game.Mark == game.Address;            // independent shops are handled on the job board
            operate.SetEnabled(here && trade && !pact && (owner == 0 || sim.Challenger[game.Address] <= 0));
            guard.SetEnabled(here && owner == 0);
            collect.SetEnabled(here && owner == 0 && trade);
        }
    }

    /// <summary>The street wire in the corner and the alarm for events that need an answer now.</summary>
    internal sealed class StreetNews
    {
        private const int Lines = 4;
        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement alarm, icon;
        private readonly Label title, text, actionText, key;
        private readonly Button action;
        private readonly Label[] hours = new Label[Lines], stories = new Label[Lines];
        private readonly VisualElement[] rows = new VisualElement[Lines];
        private Action respond;
        private string last, wired, symbol;

        internal StreetNews(LittleItaly game, VisualElement root, Func<string, Action, Button> on)
        {
            this.game = game;
            sim = game.Sim;
            alarm = root.Q("alarm"); icon = root.Q("alarmIcon");
            title = root.Q<Label>("alarmTitle"); text = root.Q<Label>("alarmText");
            actionText = root.Q<Label>("alarmActionText"); key = root.Q<Label>("alarmKey");
            action = on("alarmAction", () => respond?.Invoke());
            var lines = root.Q("lines");
            for (int i = 0; i < Lines; i++)
            {
                var row = rows[i] = new VisualElement();
                row.AddToClassList("wire");
                row.EnableInClassList("old", i > 0);
                row.Add(hours[i] = new Label());
                row.Add(stories[i] = new Label());
                hours[i].AddToClassList("hour");
                stories[i].AddToClassList("copy");
                row.style.display = DisplayStyle.None;
                lines.Add(row);
            }
        }

        internal void Refresh(bool street)
        {
            // The wire goes back to the simulation's headline after every order. Only a new headline is printed.
            if (game.Report != last)
            {
                last = game.Report;
                if (last != sim.News || last != wired) Print(last);
                if (last == sim.News) wired = last;
            }
            alarm.EnableInClassList("low", game.OnMap);
            alarm.style.display = street && Urgent() ? DisplayStyle.Flex : DisplayStyle.None;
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
            int minutes = (int)(game.Hour * 60);
            hours[0].text = $"{minutes / 60 % 24:00}:{minutes % 60:00}";
            stories[0].text = story;
            rows[0].style.display = DisplayStyle.Flex;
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

        // Somebody is on his way to one of our people.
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
            if (symbol != image)
            {
                if (symbol != null) icon.RemoveFromClassList(symbol);
                icon.AddToClassList(symbol = image);
            }
            alarm.EnableInClassList("blue", blue);
            title.text = headline;
            text.text = story;
            respond = reply;
            action.style.display = reply == null ? DisplayStyle.None : DisplayStyle.Flex;
            actionText.text = answer;
            key.text = shortcut;
            key.style.display = shortcut == null ? DisplayStyle.None : DisplayStyle.Flex;
            return true;
        }
    }
}
