using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Knows which parts of the screen are taken by papers and boards right now. Everything that floats over the city asks here
    /// first, so no label ever lies under a panel and no menu covers another paper.
    /// </summary>
    internal sealed class Room
    {
        private const float Strip = 62;             // panel units below the top strip where the street begins
        private const float Left = 218, Margin = 14;        // right edge of the street plan with some air, and air at the other edges
        private static readonly string[] names =
        {
            "top", "crest", "crew", "chart", "site", "cars", "history", "clipping", "alarm", "dock", "jobBar", "context", "aimStrip", "jobs", "witnessList", "help", "dossier", "modal"
        };
        private const int Side = 4, Desk = 9;       // where the papers on the right and the boards at the bottom start in the list above
        private const int Sides = 3, Boards = 5;

        private readonly VisualElement city;
        private readonly VisualElement[] panels = new VisualElement[names.Length];
        private readonly Rect[] boxes = new Rect[names.Length];
        private readonly bool[] shown = new bool[names.Length];

        internal Room(VisualElement city)
        {
            this.city = city;
            for (int i = 0; i < names.Length; i++) panels[i] = city.Q(names[i]);
        }

        /// <summary>Look at the panels once per frame. Allocates nothing.</summary>
        internal void Measure()
        {
            for (int i = 0; i < panels.Length; i++)
            {
                boxes[i] = panels[i].worldBound;
                shown[i] = panels[i].resolvedStyle.display != DisplayStyle.None && boxes[i].width > 1 && boxes[i].height > 1;
            }
        }

        /// <summary>Whether a box on the panel would touch a paper or a board.</summary>
        internal bool Taken(Rect box)
        {
            for (int i = 0; i < boxes.Length; i++) if (shown[i] && boxes[i].Overlaps(box)) return true;
            return false;
        }

        /// <summary>Whether a point lies on a paper or a board.</summary>
        internal bool Taken(Vector2 at) => Taken(new Rect(at.x - 1, at.y - 1, 2, 2));

        /// <summary>The street between the papers: right of the photographs, left of the open card and above the order board.</summary>
        internal Rect Clear()
        {
            float right = city.layout.width - Margin, bottom = city.layout.height - Margin;
            for (int i = Side; i < Side + Sides; i++) if (shown[i]) right = Mathf.Min(right, boxes[i].xMin - Margin);
            for (int i = Desk; i < Desk + Boards; i++) if (shown[i]) bottom = Mathf.Min(bottom, boxes[i].yMin - 8);
            return Rect.MinMaxRect(Left, Strip, right, bottom);
        }

        /// <summary>Two papers that cover each other or a paper that leaves the screen, or null when the desk is tidy. For review tools.</summary>
        internal string Clash()
        {
            Measure();
            var screen = new Rect(-1, -1, city.layout.width + 2, city.layout.height + 2);
            for (int a = 0; a < boxes.Length; a++)
            {
                if (!shown[a]) continue;
                if (!screen.Contains(boxes[a].min) || !screen.Contains(boxes[a].max)) return names[a] + " leaves the screen";
                for (int b = a + 1; b < boxes.Length; b++)
                    if (shown[b] && !(a == 0 && b == 1) && boxes[a].Overlaps(boxes[b])) return names[a] + " and " + names[b] + " overlap";      // the medallion sits on the strip
            }
            return null;
        }

        /// <summary>Labels that lie under a paper or on each other, or null. For review tools.</summary>
        internal string Buried()
        {
            Measure();
            var plates = city.Query(className: "plate").Where(plate => plate.visible && plate.resolvedStyle.display != DisplayStyle.None).ToList();
            for (int a = 0; a < plates.Count; a++)
            {
                if (Taken(plates[a].worldBound)) return Words(plates[a]) + " lies under a paper";
                for (int b = a + 1; b < plates.Count; b++)
                    if (plates[a].worldBound.Overlaps(plates[b].worldBound)) return Words(plates[a]) + " and " + Words(plates[b]) + " overlap";
            }
            return null;
        }

        private static string Words(VisualElement plate) => plate.Q<Label>(className: "place")?.text ?? "a plate";

        /// <summary>The whole panel below the top strip.</summary>
        internal Rect Whole => Rect.MinMaxRect(8, Strip - 12, city.layout.width - 8, city.layout.height - 8);
    }
}
