using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>What people answer to a job, in a short bubble over their head. One bubble per person, a few at once.</summary>
    internal sealed class SpeechBubbles
    {
        private const int Bubbles = 6;
        private const float Highest = 118;                      // panel height that keeps a bubble below the top bar
        private const float Base = 2.5f, PerLetter = .05f;     // seconds a bubble stays: long sentences need longer

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly VisualElement layer;
        private readonly VisualElement[] bubbles = new VisualElement[Bubbles];
        private readonly Label[] lines = new Label[Bubbles];
        private readonly Target[] speakers = new Target[Bubbles];
        private readonly float[] until = new float[Bubbles];
        private int heard;

        /// <summary>For review tools: how many bubbles are on the screen.</summary>
        internal int Speaking
        {
            get
            {
                int count = 0;
                for (int b = 0; b < Bubbles; b++) if (until[b] > Time.unscaledTime) count++;
                return count;
            }
        }

        internal SpeechBubbles(LittleItaly game, VisualElement layer)
        {
            this.game = game;
            this.layer = layer;
            sim = game.Sim;
            heard = sim.Jobs == null ? 0 : sim.Reported;            // old answers are not repeated
            for (int b = 0; b < Bubbles; b++)
            {
                bubbles[b] = Elements.Anchor(layer);
                var bubble = Elements.Part(bubbles[b], "bubble");
                lines[b] = Elements.Text(bubble, "bubbleText");
                Elements.Part(bubbles[b], "bubbleTail");
            }
        }

        /// <summary>Let somebody say something. A review tool may call this directly.</summary>
        internal void Say(Target speaker, string words)
        {
            int slot = 0;
            for (int b = 0; b < Bubbles; b++)
            {
                if (speakers[b].Is(speaker)) { slot = b; break; }     // the same person replaces the last sentence
                if (until[b] < until[slot]) slot = b;
            }
            speakers[slot] = speaker;
            lines[slot].text = words;
            until[slot] = Time.unscaledTime + Base + PerLetter * words.Length;
        }

        internal void Refresh(bool street)
        {
            Listen();
            for (int b = 0; b < Bubbles; b++) Follow(b, street && !game.OnMap);
        }

        // New answers in the job reports. The ring keeps the last sixteen, which is plenty between two frames.
        private void Listen()
        {
            if (sim.Jobs == null) return;
            for (; heard < sim.Reported; heard++)
            {
                ref var report = ref sim.Reports[heard % sim.Reports.Length];
                if (string.IsNullOrEmpty(report.Words)) continue;
                Say(report.Aim == Aim.Address ? new Target(Aim.Address, report.Mark) : new Target(report.Aim, report.Who), report.Words);
            }
        }

        private void Follow(int b, bool shown)
        {
            shown &= until[b] > Time.unscaledTime && speakers[b].Any && game.Known(speakers[b]);
            if (!shown) { Elements.Show(bubbles[b], false); return; }
            var target = speakers[b];
            Vector2 at;
            if (game.Outline(target, out var body))
            {
                var area = Elements.ToPanel(layer, body);
                at = new Vector2(area.center.x, area.yMin - 26);         // above the name plate and the odds
            }
            else if (!Elements.Project(game.lens, layer, game.Anchor(target), out at)) { Elements.Show(bubbles[b], false); return; }
            // Close to the camera the head is above the screen. The words still have to be readable.
            at.y = Mathf.Max(at.y, Highest);
            Elements.Place(bubbles[b], true, at);
        }
    }
}
