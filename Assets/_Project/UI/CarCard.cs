using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The key board of the family: every car with its condition and its keeper, keys to give or take back, repairs at the house,
    /// and the cars the garage has for sale. Whatever is not possible says why.
    /// </summary>
    internal sealed class CarCard
    {
        private sealed class Row
        {
            internal VisualElement Box, Line, Health;
            internal Label Name, State, Why;
            internal Button Keys, Second;
        }

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Action invalidate;
        private readonly VisualElement panel;
        private readonly Label target, note;
        private readonly Row[] owned, sale;
        private int member = -1, marked = -1;

        internal CarCard(LittleItaly game, VisualElement root, Action invalidate, Func<string, Action, Button> on, Action close)
        {
            this.game = game;
            this.invalidate = invalidate;
            sim = game.Sim;
            panel = root.Q("cars");
            target = root.Q<Label>("carsFor");
            note = root.Q<Label>("carNote");
            on("closeCars", close);
            // Without a garage in the scene the card stays empty and nobody can open it.
            owned = new Row[sim.Cars == null ? 0 : sim.CarBook.Most];
            sale = new Row[sim.Cars == null ? 0 : sim.CarBook.Models.Length];
            for (int i = 0; i < owned.Length; i++) owned[i] = Car(root.Q("carRows"), i);
            for (int i = 0; i < sale.Length; i++) sale[i] = Model(root.Q("saleRows"), i);
        }

        /// <summary>Show the keys for a soldier.</summary>
        internal void For(int soldier) { member = soldier; marked = sim.CarOf(soldier); }

        /// <summary>Show one car, for example after a click on it in the street. The keys go to whoever is selected.</summary>
        internal void Mark(int car)
        {
            marked = car;
            member = game.SelectedCount > 0 ? game.Member : Mathf.Max(sim.Cars[car].Keeper, -1);
        }

        // ---------------------------------------------------------------- building blocks
        private Row Blank(VisualElement list)
        {
            var row = new Row { Box = Elements.Part(list, "carRow") };
            var line = row.Line = Elements.Part(row.Box, "row");
            Elements.Part(line, "icon", "car");
            var words = Elements.Part(line, "grow");
            row.Name = Elements.Text(words, "carName", "deco");
            row.State = Elements.Text(words, "carState");
            row.Health = Elements.Part(Elements.Part(words, "gauge"), "level");
            return row;
        }

        private Button Press(VisualElement parent, Action act)
        {
            var button = new Button(() => { act(); invalidate(); }) { focusable = false };
            parent.Add(button);
            return button;
        }

        private Row Car(VisualElement list, int place)
        {
            var row = Blank(list);
            var buttons = Elements.Part(row.Box, "row");
            row.Keys = Press(buttons, () => Hand(place));
            row.Second = Press(buttons, () => Mend(place));
            row.Why = Elements.Text(row.Box, "carWhy");
            return row;
        }

        private Row Model(VisualElement list, int model)
        {
            var row = Blank(list);
            Elements.Show(row.Health.parent, false);
            row.Keys = Press(row.Line, () => Buy(model));
            row.Why = Elements.Text(row.Box, "carWhy");
            return row;
        }

        // ---------------------------------------------------------------- orders
        private void Hand(int car)
        {
            bool take = sim.Cars[car].Keeper == member || member < 0;
            int soldier = take ? sim.Cars[car].Keeper : member;
            if (soldier < 0) return;
            var answer = sim.AssignCar(soldier, take ? -1 : car);
            string name = sim.Crew[soldier].Nickname;
            game.Notify(answer != Obstacle.None ? Refusal(answer) : take ? name + " returned the keys." : name + " has the keys now. Long ways are driven.");
        }

        private void Mend(int car)
        {
            var answer = sim.Repair(car);
            game.Notify(answer == Obstacle.None ? "The car is as good as new." : MendRefusal(answer));
        }

        private void Buy(int model)
        {
            var answer = sim.BuyCar(0, model);
            game.Notify(answer == Obstacle.None ? sim.News : Refusal(answer));
        }

        // ---------------------------------------------------------------- refresh
        internal void Refresh(bool shown)
        {
            Elements.Slide(panel, shown && sim.Cars != null);
            if (!shown || sim.Cars == null) return;
            if (member >= 0 && sim.Crew[member].Condition != Condition.Active) member = -1;
            if (game.SelectedCount > 0 && member >= 0) member = game.Member;       // the card follows the selection
            target.text = member < 0 ? "Choose somebody to give keys to" : "Keys for " + sim.Crew[member].Nickname;
            int count = 0;
            for (int c = 0; c < owned.Length; c++) if (Owned(c)) count++;
            for (int m = 0; m < sale.Length; m++) Sale(m);
            Elements.Show(note, count == 0);
            note.text = "The family has no car yet.";
        }

        private bool Owned(int c)
        {
            var row = owned[c];
            ref var car = ref sim.Cars[c];
            bool ours = car.Family == 0;
            Elements.Show(row.Box, ours);
            if (!ours) return false;
            row.Box.EnableInClassList("chosen", c == marked);
            int health = sim.CarHealth(c);
            row.Name.text = sim.CarBook.Models[car.Model].Name;
            row.State.text = State(c, car, health);
            row.Health.style.width = Length.Percent(health);
            row.Health.EnableInClassList("red", health < 35);
            bool wreck = car.State is CarState.Burning or CarState.Wreck, mine = member >= 0 && car.Keeper == member;
            Elements.Show(row.Keys, !wreck && (member >= 0 || car.Keeper >= 0));
            row.Keys.text = mine || member < 0 ? "Take the keys back" : "Give to " + sim.Crew[member].Nickname;
            var hand = member >= 0 && !mine ? sim.CheckCar(member, c) : Obstacle.None;
            row.Keys.SetEnabled(hand == Obstacle.None);
            bool damaged = !wreck && health < 100;
            var mend = damaged ? sim.CheckRepair(c) : Obstacle.None;
            Elements.Show(row.Second, damaged);
            row.Second.text = "Repair, $" + sim.RepairCost(c);
            row.Second.SetEnabled(mend == Obstacle.None);
            string why = hand != Obstacle.None ? Refusal(hand) : mend != Obstacle.None ? MendRefusal(mend) : null;
            Elements.Show(row.Why, why != null && !wreck);
            row.Why.text = why;
            return true;
        }

        private string State(int c, in CarRecord car, int health)
        {
            if (car.State == CarState.Burning) return "On fire. Everybody out!";
            if (car.State == CarState.Wreck) return "Burned out. The tow truck will fetch it.";
            string keeper = car.Keeper < 0 ? "Nobody has the keys" : sim.Crew[car.Keeper].Nickname + " has the keys";
            int riders = sim.Riders(c);
            string where = sim.Fleeing(c) ? "under fire" : car.State != CarState.Parked ? riders > 1 ? "on the road, " + riders + " inside" : "on the road" : "at the kerb";
            return keeper + ", " + where + ". Condition " + health + "%";
        }

        private void Sale(int m)
        {
            var row = sale[m];
            var model = sim.CarBook.Models[m];
            row.Name.text = model.Name + ", $" + model.Price;
            row.State.text = model.Seats + " seats, " + Mathf.RoundToInt(model.Speed * 2.237f) + " mph in town";
            var answer = sim.CheckBuyCar(0, m);
            row.Keys.text = "Buy";
            row.Keys.SetEnabled(answer == Obstacle.None);
            Elements.Show(row.Why, answer != Obstacle.None);
            row.Why.text = answer == Obstacle.None ? "" : Refusal(answer);
        }

        private static string Refusal(Obstacle obstacle) => obstacle switch
        {
            Obstacle.CarTaken => "Somebody else is sitting in it.",
            Obstacle.GarageFull => "The family has no room for another car.",
            Obstacle.NeedsMoney => "The family cannot pay for it yet.",
            Obstacle.NoCar => "There is no car to drive.",
            Obstacle.WrongPlace => "It belongs to another family.",
            _ => "Nobody is free to take the keys."
        };

        private static string MendRefusal(Obstacle obstacle) => obstacle switch
        {
            Obstacle.CarTaken => "Repairs have to wait until everybody is out.",
            Obstacle.WrongPlace => "Repairs are made at our house. Drive it home first.",
            Obstacle.NeedsMoney => "The family cannot pay for the repair yet.",
            Obstacle.NoCar => "Nothing can save this one.",
            _ => "There is nothing to repair."
        };
    }
}
