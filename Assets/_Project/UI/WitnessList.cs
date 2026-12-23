using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The living witnesses against the family, behind a small tab beside the heat in the top bar.
    /// A click on a name flies to the person or the house and opens the menu there.
    /// </summary>
    internal sealed class WitnessList
    {
        private const int Rows = 8;

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly Acquaintance people;
        private readonly VisualElement tab, list;
        private readonly Label count, more;
        private readonly Button[] rows = new Button[Rows];
        private readonly Label[] names = new Label[Rows], places = new Label[Rows];
        private readonly int[] shown = new int[Rows];
        private int total = -1;

        /// <summary>Whether the list hangs under the top bar.</summary>
        internal bool Open { get; private set; }
        /// <summary>Number of living witnesses against the family.</summary>
        internal int Count => Math.Max(0, total);

        internal WitnessList(LittleItaly game, VisualElement root, Acquaintance people, Func<string, Action, Button> on)
        {
            this.game = game;
            this.people = people;
            sim = game.Sim;
            tab = on("witnessTab", Toggle);
            list = root.Q("witnessList");
            count = root.Q<Label>("witnessCount");
            more = root.Q<Label>("witnessMore");
            var body = root.Q("witnessRows");
            for (int r = 0; r < Rows; r++)
            {
                int row = r;
                rows[r] = new Button(() => Find(row)) { focusable = false };
                rows[r].AddToClassList("witnessRow");
                Elements.Part(rows[r], "icon", "witness");
                var words = Elements.Part(rows[r], "grow");
                names[r] = Elements.Text(words, "witnessName");
                places[r] = Elements.Text(words, "witnessPlace");
                body.Add(rows[r]);
            }
            Elements.Show(tab, false);
            Elements.Show(list, false);
        }

        /// <summary>Open or close the list.</summary>
        internal void Toggle() => Open = !Open && total > 0;
        internal void Close() => Open = false;

        private void Find(int row)
        {
            Open = false;
            game.FindWitness(shown[row]);
        }

        /// <summary>Count the witnesses and write the first few. A few times per second is enough: memories do not change fast.</summary>
        internal void Refresh(bool street)
        {
            int found = 0;
            for (int r = sim.Residents == null ? -1 : sim.NextWitness(0, -1); r >= 0; r = sim.NextWitness(0, r))
            {
                if (found < Rows) Write(found, r);
                found++;
            }
            if (found != total) count.text = found.ToString();
            total = found;
            if (found == 0) Open = false;
            Elements.Show(tab, street && found > 0);
            Elements.Show(list, street && Open);
            if (Open) list.style.left = tab.layout.x;           // the list hangs under its tab, wherever the top bar puts it
            for (int r = 0; r < Rows; r++) Elements.Show(rows[r], r < found);
            more.text = found > Rows ? "And " + (found - Rows) + " more. Every one of them can testify." : "Witnesses remember until they die. Click a name to find them.";
        }

        private void Write(int row, int resident)
        {
            shown[row] = resident;
            ref var person = ref sim.Residents[resident];
            names[row].text = person.Name + (person.Saw.Told ? ", told the police" : "");
            places[row].text = people.Describe(new Target(Aim.Resident, resident)).State;
        }
    }
}
