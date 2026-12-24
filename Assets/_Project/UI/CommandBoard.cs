using System;
using System.Globalization;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>What lies in the place on the right side of the desk. There is room for one paper only, so nothing can overlap.</summary>
    internal enum Side { None, Address, Cars, News }

    /// <summary>
    /// Connects the UXML document to the simulation. Markers move every frame.
    /// Text refreshes five times per second, or at once after an order.
    /// </summary>
    internal sealed class CommandBoard
    {
        private const float Cadence = .2f;          // seconds between text updates
        private static readonly int[] rates = { 0, 1, 2, 4, 8 };
        // The families in light shades for marks over the city, and as printing ink for words on paper.
        private static readonly Color[] colors = { new(.42f, .74f, .53f), new(.90f, .39f, .31f), new(.43f, .65f, .90f) };
        private static readonly Color[] inks = { new(.12f, .40f, .24f), new(.62f, .14f, .10f), new(.12f, .29f, .53f) };

        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private VisualElement root, city;
        private VisualElement[] streetPanels;
        private Room room;
        private CityPins pins;
        private StreetPlan plan;
        private TerritoryBoard territory;
        private CrewPanel crew;
        private OrderDock dock;
        private AddressCard address;
        private CarCard cars;
        private StreetNews news;
        private Sheets sheets;
        private SitDownTable table;
        private SettingsMenu settings;
        private JobBoard jobs;
        private OrderField field;
        private VisualElement alarmPanel, mapLayer, jobPanel, planPanel, fill, heatFill;
        private Label time, clean, dirty, heat, turf, progress, mapText;
        private Button newsButton, booksButton;
        private readonly Button[] speed = new Button[rates.Length];
        private int version = -1;
        private float refreshAt;
        private bool settingsOpen;
        private Side side;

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
            Elements.Stow(city);
            room = new Room(city);
            time = tree.Q<Label>("time"); clean = tree.Q<Label>("clean"); dirty = tree.Q<Label>("dirty"); heat = tree.Q<Label>("heat");
            turf = tree.Q<Label>("turf"); progress = tree.Q<Label>("progress"); mapText = tree.Q<Label>("mapText");
            fill = tree.Q("fill"); heatFill = tree.Q("heatFill"); planPanel = tree.Q("plan");
            alarmPanel = tree.Q("alarm"); mapLayer = tree.Q("map"); jobPanel = tree.Q("jobs");
            for (int i = 0; i < rates.Length; i++)
            {
                int rate = rates[i];
                speed[i] = On("s" + rate, () => game.Rate(rate));
            }
            Fill(tree, Photos());
            On("openMap", game.ToggleMap).style.display = territory == null ? DisplayStyle.None : DisplayStyle.Flex;
            On("openJobs", ToggleJobs).style.display = sim.Jobs == null ? DisplayStyle.None : DisplayStyle.Flex;
            newsButton = On("openNews", ToggleNews);
            booksButton = On("openBooks", game.ToggleLedger);
            On("openSettings", ToggleSettings).SetEnabled(settings != null);
            tree.Q<Button>("ledgerSettings").SetEnabled(settings != null);
            streetPanels = game.plan ? new[] { mapLayer, tree.Q("crew"), tree.Q("chart") } : new[] { mapLayer, tree.Q("crew") };      // the first prototype scene has no plan
            Typeface.Dress(city);
            Invalidate();
        }

        // Every part of the desk looks after its own piece of the document.
        private void Fill(VisualElement tree, Texture2D[] photos)
        {
            crew = new CrewPanel(game, tree, photos, ShowCars);
            dock = new OrderDock(game, tree, photos, On, ToggleFile, () => ShowCars(game.Member));
            address = new AddressCard(game, tree, inks, On, () => ShowCars(game.Member));
            cars = new CarCard(game, tree, Invalidate, On, Leave);
            news = new StreetNews(game, tree, On, ToggleNews);
            pins = new CityPins(game, mapLayer, colors, room);
            territory = game.territory ? new TerritoryBoard(game, tree, mapLayer, photos, colors, ShowCar) : null;
            plan = game.plan ? new StreetPlan(game, planPanel, colors) : null;
            Elements.Show(tree.Q("chart"), plan != null);
            sheets = new Sheets(game, tree, photos, inks, Invalidate, ToggleSettings, () => ShowCars(game.Member));
            table = new SitDownTable(sim, tree, Invalidate, game.SitDown, game.FaceRival);
            settings = game.graphics ? new SettingsMenu(game.graphics, tree, ToggleSettings) : null;
            jobs = new JobBoard(game, tree, Invalidate, On);
            field = new OrderField(game, tree, territory, pins, room, On, ToggleBoard, Invalidate);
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
        /// <summary>The job folder, the marks over targets, the name card and the menu at the mouse. Null before the document is bound.</summary>
        internal OrderField Field => field;
        /// <summary>The paper on the right side of the desk.</summary>
        internal Side Shown => side;
        /// <summary>Where papers and boards lie right now. For review tools.</summary>
        internal Room Room => room;

        /// <summary>
        /// What lies under a screen position: the street, a label that stands for a target (an address plate, a portrait or a truck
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

        /// <summary>A sheet or menu covers the street, so camera and order keys are ignored.</summary>
        internal bool Covered => settingsOpen || sheets is { File: true } or { Help: true };
        /// <summary>The clock stands still while the player reads or changes settings.</summary>
        internal bool Holding => settingsOpen || sheets is { Help: true };
        /// <summary>Whether the full job board is on the screen.</summary>
        internal bool JobsOpen => jobs != null && jobs.Open;

        /// <summary>Show or hide the job folder of the selected soldiers.</summary>
        internal void ToggleJobs()
        {
            jobs.Close();                           // folder and board share the bottom of the desk
            if (!field.BarOpen && game.SelectedCount == 0) game.SelectNext();         // jobs need somebody to do them
            field.ToggleBar();
            Invalidate();
        }

        /// <summary>Show or hide the full job board, the overview of every job at the chosen target.</summary>
        internal void ToggleBoard()
        {
            jobs.Toggle();
            if (jobs.Open) field.CloseBar();
            Invalidate();
        }

        internal void ShowJobs() { field.CloseBar(); jobs.Show(); Invalidate(); }
        /// <summary>Open the ledger on the page with the goods or with the accounts.</summary>
        internal void Turn(bool goods) { sheets.Turn(goods); Invalidate(); }
        internal void ToggleFile() { sheets.ToggleFile(); Invalidate(); }
        internal void ToggleHelp() { sheets.ToggleHelp(); Invalidate(); }

        internal void ToggleSettings()
        {
            if (settings == null) return;
            settingsOpen = !settingsOpen;
            Invalidate();
        }

        // ---------------------------------------------------------------- the paper on the right
        /// <summary>Lay the card of the chosen address on the desk.</summary>
        internal void ShowAddress() => Lay(Side.Address);

        /// <summary>Lay out the cars of the family, with one of them marked.</summary>
        internal void ShowCar(int car)
        {
            if (sim.Cars == null) return;
            cars.Mark(car);
            Lay(Side.Cars);
        }

        /// <summary>Lay out the cars of the family for a soldier who needs one.</summary>
        internal void ShowCars(int member)
        {
            if (sim.Cars == null) return;
            sheets.Dismiss();
            cars.For(member);
            Lay(Side.Cars);
        }

        /// <summary>Open or fold the newspaper with everything that happened.</summary>
        internal void ToggleNews()
        {
            if (side == Side.News) Leave();
            else Lay(Side.News);
        }

        /// <summary>Clear the right side of the desk. Returns false when it was empty.</summary>
        internal bool CloseSide()
        {
            bool open = side != Side.None;
            Lay(Side.None);
            return open;
        }

        private void Lay(Side paper) { side = paper; Invalidate(); }

        // The card of a chosen address lies below the other papers and comes back when they are put away.
        private void Leave() => Lay(game.Picked ? Side.Address : Side.None);

        /// <summary>Close the front screen. Returns false when the street is already clear.</summary>
        internal bool Back()
        {
            bool closed = settingsOpen || sheets.Dismiss() || jobs.Close() || field.Back() || CloseSide();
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
            bool street = !game.Talking && !settingsOpen, open = street && !game.Books;
            room.Measure();
            field.Follow(open);
            if (street)
            {
                territory?.Refresh(Time.unscaledDeltaTime);
                pins.Refresh(territory, Time.unscaledDeltaTime);
                if (!game.OnMap) plan?.Refresh();
            }
            if (settingsOpen) settings.Measure();
            if (Time.unscaledTime < refreshAt) return;
            refreshAt = Time.unscaledTime + Cadence;
            Rewrite(street, open);
        }

        // Everything that is read. A few times per second is enough.
        private void Rewrite(bool street, bool open)
        {
            foreach (var panel in streetPanels) Elements.Show(panel, street);
            settings?.Show(settingsOpen);
            table.Refresh(game.Talking && !settingsOpen);
            sheets.Refresh(game.Books && !settingsOpen);
            game.Muster();
            TopBar();
            if (!open) jobs.Close();
            if (side == Side.Address && !game.Picked) side = Side.None;
            bool free = open && !Covered;
            news.Refresh(free, side == Side.News);
            address.Refresh(free && side == Side.Address);
            cars.Refresh(free && side == Side.Cars);
            jobs.Refresh();
            field.Rewrite(free);
            // On the map the job board lies where the order board is, so it covers as little ground as possible.
            dock.Refresh(free && game.SelectedCount > 0 && !game.Aiming && !(game.OnMap && jobs.Open), !field.BarOpen && !jobs.Open);
            if (!street) return;
            crew.Refresh();
            pins.Recolour();
            territory?.Recolour();
            plan?.Recolour();
            jobPanel.EnableInClassList("onMap", game.OnMap);
            alarmPanel.EnableInClassList("aside", field.ListOpen && !game.OnMap);
            mapLayer.EnableInClassList("aiming", game.Aiming);
            // The big map replaces the small one, and the standing of the families takes its frame.
            Elements.Show(planPanel, !game.OnMap);
            mapText.text = game.OnMap ? "Back to the street" : "Map of the families";
        }

        /// <summary>Money written the American way on every computer, whatever language it speaks.</summary>
        internal static string Dollars(int amount) => "$" + amount.ToString("N0", CultureInfo.InvariantCulture);

        private void TopBar()
        {
            var family = sim.Ledger;
            int minutes = (int)(game.Hour * 60);
            time.text = $"{minutes / 60 % 24:00}:{minutes % 60:00}";
            clean.text = Dollars(family.Clean);
            dirty.text = Dollars(family.Dirty);
            turf.text = family.Turf + " of " + sim.War.Required;
            heat.text = family.Heat + "%";
            heatFill.style.width = Length.Percent(family.Heat);
            for (int i = 0; i < speed.Length; i++) speed[i].EnableInClassList("chosen", sim.Clock.Speed == rates[i]);
            newsButton.EnableInClassList("chosen", side == Side.News);
            booksButton.EnableInClassList("chosen", game.Books);
            progress.text = $"${family.Washed} of ${sim.Rules.Goal}";
            fill.style.width = Length.Percent(Mathf.Min(100, family.Washed * 100f / sim.Rules.Goal));
        }
    }
}
