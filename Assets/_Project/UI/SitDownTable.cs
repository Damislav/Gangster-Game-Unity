using System;
using MafiaSim.Core;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Diplomacy screen at the trattoria table.</summary>
    internal sealed class SitDownTable
    {
        private readonly DistrictSimulation sim;
        private readonly VisualElement panel, tension;
        private readonly Label relation, strain, response, other, giftText, peaceText, allyText;
        private readonly Button first, second, gift, peace, ally, war;
        private readonly Action<int> seat;          // tells the scene which rival to show
        private int rival = 1;
        private string reply;

        internal SitDownTable(DistrictSimulation sim, VisualElement root, Action refresh, Action leave, Action<int> seat)
        {
            this.sim = sim;
            this.seat = seat;
            Button On(string name, Action action)
            {
                var button = root.Q<Button>(name);
                button.focusable = false;
                button.clicked += action;
                button.clicked += refresh;
                return button;
            }
            panel = root.Q("talks"); tension = root.Q("tension");
            relation = root.Q<Label>("relation"); strain = root.Q<Label>("strain"); response = root.Q<Label>("response"); other = root.Q<Label>("other");
            giftText = root.Q<Label>("giftText"); peaceText = root.Q<Label>("peaceText"); allyText = root.Q<Label>("allyText");
            first = On("first", () => Face(1));
            second = On("second", () => Face(2));
            first.text = sim.War.Names[1];
            second.text = sim.War.Names[2];
            gift = On("gift", () => reply = sim.OfferGift(0, rival) ? "A thoughtful gesture. Now we can talk." : "Give us time.");
            peace = On("peace", () => Propose(Accord.Truce));
            ally = On("ally", () => Propose(Accord.Alliance));
            war = On("war", () => Propose(Accord.War));
            On("leave", leave);
            seat(rival);
        }

        private void Face(int family)
        {
            rival = family;
            seat(family);
            reply = null;
        }

        private void Propose(Accord deal) => reply = !sim.Negotiate(0, rival, deal) ? "We cannot accept those terms."
            : deal == Accord.War ? "Then we settle this on the street." : "Agreed. Our crews will stand down.";

        internal void Refresh(bool open)
        {
            panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (!open)
            {
                reply = null;
                return;
            }
            var tie = sim.Relation(0, rival);
            bool pact = sim.AtPeace(0, rival);
            int price = sim.Price(0, rival), cash = sim.Ledger.Clean, seconds = sim.Tactics.PeaceTicks / sim.Rules.Frequency;
            first.EnableInClassList("chosen", rival == 1);
            second.EnableInClassList("chosen", rival == 2);
            relation.text = tie.State + (pact ? ", " + (tie.Until - sim.Clock.Ticks) / sim.Rules.Frequency + "s left" : "");
            strain.text = "Tension " + tie.Tension;
            tension.style.width = Length.Percent(tie.Tension);
            response.text = reply ?? Mood(pact, tie.Tension);
            giftText.text = "$" + sim.Tactics.Gift + ", tension down 30";
            peaceText.text = "$" + price + " for " + seconds + "s";
            allyText.text = "$" + price + " for " + seconds * 2 + "s";
            gift.SetEnabled(!pact && tie.Tension > 0 && cash >= sim.Tactics.Gift && sim.Clock.Ticks >= tie.NextGift);
            peace.SetEnabled(!pact && cash >= price && tie.Tension <= 80);
            ally.SetEnabled(!pact && cash >= price && tie.Tension <= 20);
            war.SetEnabled(!pact && tie.State != Accord.War);
            other.text = sim.War.Names[1] + " and " + sim.War.Names[2] + " with each other: " + sim.Relation(1, 2).State;
        }

        private static string Mood(bool pact, int tension) => pact ? "We keep our word until the agreement runs out."
            : tension > 80 ? "Too much bad blood. Send a gift before we discuss peace."
            : tension > 20 ? "We can discuss a truce. An alliance needs more trust than this."
            : "We can work together. Point our guns at the other family.";
    }
}
