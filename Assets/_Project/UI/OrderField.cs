using System;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Everything that turns a soldier, a job and a target into an order: the folder of jobs at the bottom, the marks over possible targets,
    /// the name card under the mouse, the menu at the mouse, speech bubbles and the list of witnesses.
    /// </summary>
    internal sealed class OrderField
    {
        private readonly LittleItaly game;
        private readonly TerritoryBoard territory;
        private readonly JobBar bar;
        private readonly NameCard card;
        private readonly TargetMenu menu;
        private readonly TargetMarks marks;
        private readonly CrewMarks crew;
        private readonly SpeechBubbles speech;
        private readonly WitnessList witnesses;

        /// <summary>Names, icons and costs of the jobs.</summary>
        internal JobCatalog Catalog { get; }
        /// <summary>Whether the job bar or the armed job is at the bottom of the screen.</summary>
        internal bool BarOpen => bar.Open;
        /// <summary>Whether the menu at the mouse is open.</summary>
        internal bool MenuOpen => menu.Open;
        /// <summary>Whether the list of witnesses hangs under the top bar.</summary>
        internal bool ListOpen => witnesses.Open;
        /// <summary>For review tools: the name card, the menu, the marks and the witness list.</summary>
        internal NameCard Card => card;
        internal TargetMenu Menu => menu;
        internal TargetMarks Marks => marks;
        internal WitnessList Witnesses => witnesses;
        internal SpeechBubbles Speech => speech;

        internal OrderField(LittleItaly game, VisualElement root, TerritoryBoard territory, CityPins pins, Room room, Func<string, Action, Button> on, Action overview, Action invalidate)
        {
            this.game = game;
            this.territory = territory;
            var layer = root.Q("marks");
            Catalog = new JobCatalog(game);
            var people = new Acquaintance(game);
            bar = new JobBar(game, root, Catalog, on, overview, invalidate);
            card = new NameCard(game, root, layer, room, people, Catalog);
            menu = new TargetMenu(game, root, layer, room, people, Catalog, invalidate);
            marks = new TargetMarks(game, layer, room, territory, pins, people);
            crew = new CrewMarks(game, layer);
            speech = new SpeechBubbles(game, layer);
            witnesses = new WitnessList(game, root, people, on);
        }

        // ---------------------------------------------------------------- orders from the game
        internal void OpenBar() => bar.Show();
        internal void CloseBar() => bar.Close();

        internal void ToggleBar()
        {
            if (bar.Open) bar.Close();
            else bar.Show();
        }

        internal void OpenMenu(Target target, Vector2 screen) => menu.Show(target, screen, false);

        /// <summary>Open the menu for a witness. It stays while the camera travels, even when the person is not in sight yet.</summary>
        internal void OpenMenuPinned(Target target, Vector2 screen) => menu.Show(target, screen, true);

        internal void CloseMenu() => menu.Close();
        internal void Confirm(Vector3 at, string text) => crew.Confirm(at, text);
        internal void Footprint(Vector3 at) => crew.Footprint(at);
        internal string Title(JobKind kind) => Catalog.Title(kind);

        /// <summary>Screen box of a soldier's portrait on the map.</summary>
        internal bool TokenBox(int member, out Rect box)
        {
            box = default;
            return territory != null && territory.TokenBox(member, out box);
        }

        /// <summary>Close the front part. Order: menu, armed job, job picker with the selection and the building card, witness list. False when none was open.</summary>
        internal bool Back()
        {
            if (menu.Open) { menu.Close(); return true; }
            if (game.Aiming) { game.Disarm(); return true; }
            if (bar.Open || game.SelectedCount > 0 || game.Picked) { game.ClearSelection(); return true; }
            if (!witnesses.Open) return false;
            witnesses.Close();
            return true;
        }

        // ---------------------------------------------------------------- refresh
        /// <summary>Every frame: everything that follows the city or the mouse.</summary>
        internal void Follow(bool street)
        {
            bar.Advance();
            marks.Refresh(street);
            crew.Refresh(street);
            speech.Refresh(street);
            menu.Follow(street);
            card.Refresh(!street || menu.Open || territory != null && territory.Dragging);
        }

        /// <summary>A few times per second: the text of the bar, the menu and the witness list.</summary>
        internal void Rewrite(bool street)
        {
            bar.Refresh(street);
            menu.Rewrite();
            witnesses.Refresh(street);
            if (!street) menu.Close();
        }
    }
}
