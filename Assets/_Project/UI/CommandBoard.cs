using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Connects the UXML document to the simulation. Markers move every frame.
    /// Text refreshes five times per second, or at once after an order.
    /// </summary>
    internal sealed class CommandBoard
    {
        private const float Cadence = .2f;          // seconds between text updates
        private static readonly int[] rates = { 0, 1, 2, 4, 8 };
        private static readonly Color[] colors = { new(.51f, .84f, .68f), new(.95f, .47f, .39f), new(.48f, .72f, .95f) };

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private VisualElement root, city;
        private VisualElement[] streetPanels;
        private CityPins pins;
        private StreetPlan plan;
        private TerritoryBoard territory;
        private Label mapText;
        private CrewPanel crew;
        private OrderDock dock;
        private AddressCard address;
        private StreetNews news;
        private Sheets sheets;
        private SitDownTable table;
        private SettingsMenu settings;
        private JobBoard jobs;
        private OrderField field;
        private VisualElement dockPanel, alarmPanel, mapLayer;
        private Label time, clean, dirty, heat, respect, turf, task, progress, band;
        private VisualElement fill, heatFill;
        private readonly Button[] speed = new Button[rates.Length];
        private int version = -1;
        private float refreshAt;
        private bool settingsOpen;

        internal CommandBoard(LittleItaly game)
        {
            this.game = game;
            sim = game.Sim;
        }

        /// <summary>Connect a freshly loaded document. Runs again when the UXML changes in the Editor.</summary>
        internal void Bind(VisualElement tree, int nextVersion)
        {
            if (version == nextVersion && root == tree) return;
            root = tree;
            version = nextVersion;
            city = tree.Q("city");
            time = tree.Q<Label>("time"); clean = tree.Q<Label>("clean"); dirty = tree.Q<Label>("dirty"); heat = tree.Q<Label>("heat");
            respect = tree.Q<Label>("respect"); turf = tree.Q<Label>("turf"); task = tree.Q<Label>("task"); progress = tree.Q<Label>("progress"); band = tree.Q<Label>("band");
            fill = tree.Q("fill"); heatFill = tree.Q("heatFill");
            for (int i = 0; i < rates.Length; i++)
            {
                int rate = rates[i];
                speed[i] = On("s" + rate, () => game.Rate(rate));
            }
            var photos = Photos();
            crew = new CrewPanel(game, tree, photos, colors);
            dock = new OrderDock(game, tree, photos, On, ToggleFile);
            address = new AddressCard(game, tree, colors, On);
            news = new StreetNews(game, tree, On);
            pins = new CityPins(game, tree.Q("map"), colors);
            territory = game.territory ? new TerritoryBoard(game, tree, tree.Q("map"), photos, colors) : null;
            On("openMap", game.ToggleMap).style.display = territory == null ? DisplayStyle.None : DisplayStyle.Flex;
            mapText = tree.Q<Label>("mapText");
            plan = game.plan ? new StreetPlan(game, tree.Q("plan"), colors) : null;
            tree.Q("chart").style.display = plan == null ? DisplayStyle.None : DisplayStyle.Flex;
            sheets = new Sheets(game, tree, photos, Invalidate, ToggleSettings);
            table = new SitDownTable(sim, tree, Invalidate, game.SitDown, game.FaceRival);
            settings = game.graphics ? new SettingsMenu(game.graphics, tree, ToggleSettings) : null;
            jobs = new JobBoard(game, tree, Invalidate, On);
            field = new OrderField(game, tree, photos, territory, On, ToggleBoard, Invalidate);
            dockPanel = tree.Q("dock"); alarmPanel = tree.Q("alarm"); mapLayer = tree.Q("map");
            On("openJobs", ToggleJobs).style.display = sim.Jobs == null ? DisplayStyle.None : DisplayStyle.Flex;
            On("openBooks", game.ToggleLedger);
            On("openSettings", ToggleSettings).SetEnabled(settings != null);
            tree.Q<Button>("ledgerSettings").SetEnabled(settings != null);
            streetPanels = new[] { tree.Q("map"), tree.Q("left"), tree.Q("right"), tree.Q("feed"), tree.Q("dock") };
            Typeface.Dress(city);
            Invalidate();
        }

        private Button On(string name, Action action)
        {
            var button = root.Q<Button>(name);
            button.focusable = false;               // Space and Enter belong to the game, not to the last clicked button
            button.clicked += action;
            button.clicked += Invalidate;
            return button;
        }

        private Texture2D[] Photos()
        {
            var photos = new Texture2D[sim.PlayerCount];
            for (int i = 0; i < photos.Length; i++)
            {
                int look = i < game.charter.appearances.Length ? Mathf.Clamp(game.charter.appearances[i], 0, 14) : i % 15;
                var photo = Resources.Load<Texture2D>($"Portraits/Crew{look:00}");
                photos[i] = photo ? photo : game.charter.crew[i].portrait;
            }
            return photos;
        }

        // ---------------------------------------------------------------- input
        /// <summary>The job bar, the marks over targets, the name card and the menu at the mouse. Null before the document is bound.</summary>
        internal OrderField Field => field;

        /// <summary>
        /// What lies under a screen position: the street, a label that stands for a target (an address pin, a portrait or a truck
        /// on the map, the odds of a target) or a panel that keeps the click for itself.
        /// </summary>
        internal Surface Under(Vector2 screen, out Target target)
        {
            target = default;
            if (root?.panel == null) return Surface.Panel;
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y)));
            if (hit == null || hit == city || !city.Contains(hit)) return Surface.Street;
            for (var element = hit; element != null && element != city; element = element.parent)
            {
                if (element.userData is not TargetSlot slot) continue;
                target = slot.Target;
                return target.Any ? Surface.Label : Surface.Street;
            }
            return Surface.Panel;
        }

        /// <summary>Whether a panel is under the mouse, so the click must not reach the street.</summary>
        internal bool OverUI(Vector2 screen)
        {
            if (root?.panel == null) return true;
            var hit = root.panel.Pick(RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y)));
            return hit != null && hit != city && city.Contains(hit);
        }

        /// <summary>A sheet or menu covers the street, so camera and order keys are ignored.</summary>
        internal bool Covered => settingsOpen || sheets is { File: true } or { Help: true };
        /// <summary>The clock stands still while the player reads or changes settings.</summary>
        internal bool Holding => settingsOpen || sheets is { Help: true };
        /// <summary>Whether the full job board is on the screen.</summary>
        internal bool JobsOpen => jobs != null && jobs.Open;
        /// <summary>Show or hide the job bar of the selected soldiers.</summary>
        internal void ToggleJobs()
        {
            if (!field.BarOpen && game.SelectedCount == 0) game.SelectNext();         // jobs need somebody to do them
            field.ToggleBar();
            Invalidate();
        }
        /// <summary>Show or hide the full job board, the overview of every job at the chosen target.</summary>
        internal void ToggleBoard() { jobs.Toggle(); Invalidate(); }
        internal void ShowJobs() { jobs.Show(); Invalidate(); }
        internal void ToggleFile() { sheets.ToggleFile(); Invalidate(); }
        internal void ToggleHelp() { sheets.ToggleHelp(); Invalidate(); }

        internal void ToggleSettings()
        {
            if (settings == null) return;
            settingsOpen = !settingsOpen;
            Invalidate();
        }

        /// <summary>Close the front screen. Returns false when the street is already clear.</summary>
        internal bool Back()
        {
            bool closed = settingsOpen || sheets.Dismiss() || jobs.Close() || field.Back();
            settingsOpen = false;
            Invalidate();
            return closed;
        }

        /// <summary>Why a job was refused, in one sentence.</summary>
        internal static string Reason(Obstacle obstacle) => JobBoard.Reason(obstacle);

        /// <summary>Refresh the text on the next frame.</summary>
        internal void Invalidate() => refreshAt = 0;

        // ---------------------------------------------------------------- refresh
        internal void Refresh()
        {
            if (root?.panel == null) return;
            bool street = !game.Talking && !settingsOpen;
            field.Follow(street && !game.Books);
            if (street)
            {
                pins.Refresh();
                territory?.Refresh(Time.unscaledDeltaTime);
                if (!game.OnMap) plan?.Refresh();
            }
            if (settingsOpen) settings.Measure();
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + Cadence;
            foreach (var panel in streetPanels) panel.style.display = street ? DisplayStyle.Flex : DisplayStyle.None;
            settings?.Show(settingsOpen);
            table.Refresh(game.Talking && !settingsOpen);
            sheets.Refresh(game.Books && !settingsOpen);
            TopBar();
            news.Refresh(street && !game.Books);
            if (!street || game.Books) jobs.Close();
            jobs.Refresh();
            field.Rewrite(street && !game.Books);
            if (!street) return;
            crew.Refresh();
            dock.Refresh();
            address.Refresh();
            pins.Recolour();
            territory?.Recolour();
            plan?.Recolour();
            // The job bar and the armed job take the place of the orders. On the map the job board does too, so it covers as little ground as possible.
            if (game.SelectedCount == 0 || field.BarOpen || game.Aiming || game.OnMap && jobs.Open) dockPanel.style.display = DisplayStyle.None;
            root.Q("jobs").EnableInClassList("onMap", game.OnMap);
            alarmPanel.EnableInClassList("aside", field.ListOpen && !game.OnMap);
            mapLayer.EnableInClassList("aiming", game.Aiming);
            // The big map replaces the small one.
            root.Q("plan").style.display = game.OnMap ? DisplayStyle.None : DisplayStyle.Flex;
            mapText.text = game.OnMap ? "Back to the street" : "God mode";
        }

        private void TopBar()
        {
            var family = sim.Ledger;
            int minutes = (int)(game.Hour * 60);
            time.text = $"{minutes / 60 % 24:00}:{minutes % 60:00}";
            clean.text = $"${family.Clean:N0}";
            dirty.text = $"${family.Dirty:N0}";
            respect.text = family.Respect.ToString();
            turf.text = family.Turf + " of " + sim.War.Required;
            heat.text = family.Heat + "%";
            heatFill.style.width = Length.Percent(family.Heat);
            for (int i = 0; i < speed.Length; i++) speed[i].EnableInClassList("chosen", sim.Clock.Speed == rates[i]);
            progress.text = $"${family.Washed} of ${sim.Rules.Goal}";
            fill.style.width = Length.Percent(Mathf.Min(100, family.Washed * 100f / sim.Rules.Goal));
            task.text = Advice(family);
            band.text = game.Band + (sim.Clock.Speed == 0 ? ", PAUSED" : "");
        }

        private int Customers()
        {
            int count = 0;
            for (int m = 0; m < sim.Marks.Length; m++) if (sim.Marks[m].Protector == 0) count++;
            return count;
        }

        private string Advice(FamilyLedger family)
        {
            if (sim.Clock.Speed == 0) return sim.Jobs == null ? "Choose soldiers and an address, then give an order. Space starts the clock." : "Click a portrait, a job, then a target. Or right-click anybody. Space starts the clock.";
            if (family.Police != Response.Quiet) return "The precinct is planning a raid. Pay the captain from the ledger.";
            if (sim.Challenger[game.Address] >= 0 && sim.Strength(game.Address, true) > 0) return "Steel stops rounds and timber slows them. Flank to open an angle.";
            if (sim.Jobs != null && Customers() == 0) return "Frighten the small shops until they pay protection. Guns come from the cigar store.";
            if (family.Dirty > 0) return "Run a grocery or a restaurant to wash the take.";
            return family.Turf < sim.War.Required ? "Take more businesses, collect the tills and wash the money." : "Hold the street and keep the money moving.";
        }
    }
}
