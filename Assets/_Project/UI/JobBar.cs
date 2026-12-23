using System;
using MafiaSim.Core;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The job picker of the selected soldiers: four categories from legal to extreme, and the jobs of the open one as cards.
    /// A category opens as soon as the mouse is over it, so an order still takes three clicks: soldier, job, target.
    /// A click on a job arms it, and the bar shrinks to a strip that names the armed job, so the city is free for choosing the target.
    /// </summary>
    internal sealed class JobBar
    {
        private const string Welcome = "Pick a job, then click a place, a person or a truck. A click on the empty street puts all this away.";
        private const float Scolding = 4;           // seconds a refusal stays readable

        private readonly LittleItaly game;
        private readonly Action invalidate;
        private readonly DistrictSimulation sim;
        private readonly JobCatalog catalog;
        private readonly Texture2D[] photos;
        private readonly VisualElement bar, strip, face, stripIcon;
        private readonly Label name, hint, facts, story, stripTitle, stripWho, stripState, guns, bombs, petrol, money;
        private readonly Button[] buttons;
        private readonly Label[] notes;
        private readonly int[] possible;
        private readonly Obstacle[] reasons;
        private readonly Button[] tabs = new Button[JobCatalog.Styles.Length];
        private int open = (int)JobStyle.NonViolent;        // the category stays open for the next order
        private int hovered = -1, refused = -1, cursor, group = -1;
        private float refusedUntil;
        private string symbol;

        /// <summary>Whether the jobs or the armed job are at the bottom of the screen.</summary>
        internal bool Open { get; private set; }

        internal JobBar(LittleItaly game, VisualElement root, JobCatalog catalog, Texture2D[] photos, Func<string, Action, Button> on, Action overview, Action invalidate)
        {
            this.game = game;
            this.catalog = catalog;
            this.photos = photos;
            this.invalidate = invalidate;
            sim = game.Sim;
            bar = root.Q("jobBar"); strip = root.Q("aimStrip"); face = root.Q("barFace"); stripIcon = root.Q("stripIcon");
            name = root.Q<Label>("barName"); hint = root.Q<Label>("barHint"); facts = root.Q<Label>("barFacts"); story = root.Q<Label>("barStory");
            guns = root.Q<Label>("barGuns"); bombs = root.Q<Label>("barBombs"); petrol = root.Q<Label>("barPetrol"); money = root.Q<Label>("barMoney");
            stripTitle = root.Q<Label>("stripTitle"); stripWho = root.Q<Label>("stripWho"); stripState = root.Q<Label>("stripState");
            on("barClose", game.ClearSelection);
            on("barBoard", overview);
            on("stripCancel", game.Disarm);
            int count = sim.Jobs?.Jobs.Length ?? 0;
            buttons = new Button[count];
            notes = new Label[count];
            possible = new int[count];
            reasons = new Obstacle[count];
            if (count == 0) return;
            var row = root.Q("barStyles");
            for (int t = 0; t < tabs.Length; t++) row.Add(Tab(t));
            var cards = root.Q("barCards");
            foreach (var kind in JobCatalog.Order) if ((int)kind < count) cards.Add(Card(kind));
            Turn(open);
        }

        private Button Tab(int style)
        {
            var tab = tabs[style] = new Button(() => Turn(style)) { focusable = false, name = "style" + (JobStyle)style };
            tab.AddToClassList("style");
            tab.AddToClassList(JobCatalog.StyleClasses[style]);
            Elements.Part(tab, "icon", JobCatalog.StyleIcons[style]);
            var words = Elements.Part(tab, "styleWords");
            Elements.Text(words, "styleName", "deco").text = JobCatalog.Styles[style];
            Elements.Text(words, "stylePromise").text = JobCatalog.Promises[style];
            tab.RegisterCallback<PointerEnterEvent>(_ => Turn(style));
            return tab;
        }

        private Button Card(JobKind kind)
        {
            int k = (int)kind;
            var card = buttons[k] = new Button(() => Choose(kind)) { focusable = false, name = "job" + kind };
            card.AddToClassList("card");
            card.AddToClassList(JobCatalog.StyleClasses[(int)catalog.Style(kind)]);
            Elements.Part(Elements.Part(card, "medal"), "icon", catalog.Icon(kind));
            Elements.Text(card, "cardLabel").text = catalog.Label(kind);
            notes[k] = Elements.Text(card, "cardNote");
            card.RegisterCallback<PointerEnterEvent>(_ => { hovered = k; invalidate(); });
            card.RegisterCallback<PointerLeaveEvent>(_ => { if (hovered == k) hovered = -1; invalidate(); });
            return card;
        }

        /// <summary>Show the jobs of one category.</summary>
        internal void Turn(int style)
        {
            open = style;
            for (int t = 0; t < tabs.Length; t++) tabs[t].EnableInClassList("open", t == style);
            for (int k = 0; k < buttons.Length; k++) if (buttons[k] != null) Elements.Show(buttons[k], (int)catalog.Style((JobKind)k) == style);
            hovered = -1;
            invalidate();
        }

        // ---------------------------------------------------------------- state
        internal void Show()
        {
            if (sim.Jobs == null) return;
            Open = true;
            refused = -1;
            group = -1;                             // ask every job again
        }

        internal void Close()
        {
            Open = false;
            hovered = refused = -1;
            game.Disarm();
        }

        /// <summary>Arm a job, or explain in red why nobody in this group can do it anywhere.</summary>
        internal bool Choose(JobKind kind)
        {
            if ((int)catalog.Style(kind) != open) Turn((int)catalog.Style(kind));
            bool armed = game.Arm(kind);
            refused = armed ? -1 : (int)kind;
            refusedUntil = Time.unscaledTime + Scolding;
            if (!armed) possible[(int)kind] = game.Targets.Verdict(kind, out reasons[(int)kind]);
            invalidate();
            return armed;
        }

        // ---------------------------------------------------------------- refresh
        /// <summary>Ask one job per frame where it can be done. The whole bar is up to date three times per second.</summary>
        internal void Advance()
        {
            if (!Open || game.Aiming || buttons.Length == 0) return;
            int now = Group();
            if (now != group)
            {
                group = now;
                for (int k = 0; k < buttons.Length; k++) Ask(k);
                return;
            }
            Ask(cursor = (cursor + 1) % buttons.Length);
        }

        private void Ask(int k) => possible[k] = game.Targets.Verdict((JobKind)k, out reasons[k]);

        private int Group()
        {
            int bits = 0;
            for (int i = 0; i < sim.PlayerCount; i++) if (game.Selected(i)) bits |= 1 << i;
            return bits;
        }

        internal void Refresh(bool street)
        {
            if (Open && !game.Aiming && game.SelectedCount == 0) Close();        // nobody left to send
            bool jobs = street && Open && !game.Aiming, aiming = street && game.Aiming;
            Elements.Show(bar, jobs);
            Elements.Show(strip, aiming);
            if (aiming) Strip();
            if (!jobs) return;
            face.style.backgroundImage = photos[game.Member];
            name.text = game.GroupName;
            ref var store = ref sim.Stores[0];
            guns.text = store.Guns.ToString();
            bombs.text = store.Bombs.ToString();
            petrol.text = store.Petrol.ToString();
            money.text = "$" + sim.Purse(0).ToString("N0");
            hint.text = sim.Crew[game.Member].Condition != Condition.Active ? "Not available" : sim.Armed(game.Member) ? "Carries a gun" : "Unarmed";
            for (int k = 0; k < buttons.Length; k++)
            {
                if (buttons[k] == null || (int)catalog.Style((JobKind)k) != open) continue;
                bool blocked = possible[k] == 0;
                buttons[k].EnableInClassList("blocked", blocked);
                notes[k].text = blocked ? JobCatalog.Short(reasons[k]) : sim.Jobs.Jobs[k].Price > 0 ? "$" + sim.Jobs.Jobs[k].Price : sim.Jobs.Jobs[k].Heat > 0 ? "Heat " + sim.Jobs.Jobs[k].Heat : "No heat";
            }
            Explain();
        }

        // The middle of the bar explains the job under the mouse, or the one that was just refused.
        private void Explain()
        {
            if (refused >= 0 && Time.unscaledTime > refusedUntil) refused = -1;
            int k = refused >= 0 ? refused : hovered;
            bool blocked = k >= 0 && possible[k] == 0;
            facts.EnableInClassList("bad", blocked);
            if (k < 0)
            {
                facts.text = "WHAT SHOULD " + sim.Crew[game.Member].Nickname.ToUpperInvariant() + " DO?";
                story.text = Welcome;
                return;
            }
            var kind = (JobKind)k;
            string title = catalog.Title(kind);
            facts.text = blocked ? title + " is not possible now" : title + ", " + catalog.Risk(kind) + ", " + possible[k] + (possible[k] == 1 ? " target" : " targets");
            story.text = blocked ? JobBoard.Reason(reasons[k]) : catalog.Story(kind);
        }

        private void Strip()
        {
            string icon = catalog.Icon(game.ArmedJob);
            if (symbol != icon)
            {
                if (symbol != null) stripIcon.RemoveFromClassList(symbol);
                stripIcon.AddToClassList(symbol = icon);
            }
            stripTitle.text = catalog.Title(game.ArmedJob);
            stripWho.text = game.GroupName + ", " + catalog.Risk(game.ArmedJob);
            int count = 0;
            for (int i = 0; i < game.Targets.Count; i++) if (game.Targets.Prospect(i).Possible) count++;
            bool none = count == 0;
            stripState.EnableInClassList("bad", none);
            if (none)
            {
                game.Targets.Verdict(game.ArmedJob, out var reason);
                stripState.text = JobBoard.Reason(reason);
            }
            else stripState.text = "Click one of " + count + (count == 1 ? " marked target." : " marked targets.") + " Shift keeps the job ready for more.";
        }
    }
}
