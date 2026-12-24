using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>The one card that names the person under the mouse, and the chip at the mouse while a job is armed.</summary>
    internal sealed class NameCard
    {
        private const float Cadence = .25f;         // seconds between text updates of the same person
        private const float Gap = 14;               // panel pixels between a body and its card

        private readonly LittleItaly game;
        private readonly Acquaintance people;
        private readonly JobCatalog catalog;
        private readonly Room room;
        private readonly VisualElement layer, card, warning, chip;
        private readonly Label name, role, state, story, chipTitle, chipText;
        private Target shown, aimed;
        private float updateAt, chipAt;
        private Vector2 size = new(250, 90), chipSize = new(220, 44);

        /// <summary>Whether the card is on the screen.</summary>
        internal bool Visible => card.style.display == DisplayStyle.Flex;
        /// <summary>First line of the card.</summary>
        internal string Title => name.text;
        /// <summary>Text of the chip at the mouse.</summary>
        internal string Chip => chip.style.display == DisplayStyle.Flex ? chipTitle.text + " " + chipText.text : "";

        internal NameCard(LittleItaly game, VisualElement root, VisualElement layer, Room room, Acquaintance people, JobCatalog catalog)
        {
            this.game = game;
            this.layer = layer;
            this.room = room;
            this.people = people;
            this.catalog = catalog;
            card = root.Q("nameCard"); warning = root.Q("cardWarning"); chip = root.Q("aimChip");
            name = root.Q<Label>("cardName"); role = root.Q<Label>("cardRole"); state = root.Q<Label>("cardState"); story = root.Q<Label>("cardStory");
            chipTitle = root.Q<Label>("chipTitle"); chipText = root.Q<Label>("chipText");
            card.usageHints = chip.usageHints = UsageHints.DynamicTransform;
            card.RegisterCallback<GeometryChangedEvent>(change => { if (change.newRect.width > 1) size = change.newRect.size; });
            chip.RegisterCallback<GeometryChangedEvent>(change => { if (change.newRect.width > 1) chipSize = change.newRect.size; });
        }

        /// <summary>Follow the mouse. Nothing is shown while another job needs the eyes: drawing a box, dragging a portrait or reading a panel.</summary>
        internal void Refresh(bool quiet)
        {
            var target = quiet || game.Boxing || game.OverPanel ? default : game.Hovered;
            Chips(target, !quiet && game.Aiming && !game.OverPanel);
            bool person = !game.Aiming && (target.Is(MafiaSim.Core.Aim.Person) || target.Is(MafiaSim.Core.Aim.Resident));
            Elements.Show(card, person);
            if (!person) { shown = default; return; }
            if (!target.Is(shown) || Time.unscaledTime >= updateAt) Write(target);
            Beside(target);
        }

        private void Write(Target target)
        {
            shown = target;
            updateAt = Time.unscaledTime + Cadence;
            var facts = people.Describe(target);
            name.text = facts.Name;
            role.text = facts.Role;
            state.text = facts.State;
            story.text = facts.Warning ?? "";
            Elements.Show(warning, facts.Warning != null);
        }

        // Next to the shoulder, on the side that has room.
        private void Beside(Target target)
        {
            var body = game.Outline(target, out var pixels) ? Elements.ToPanel(layer, pixels) : new Rect(Elements.ToPanel(layer, game.PointerAt), Vector2.zero);
            var clear = room.Clear();
            if (game.OnMap)
            {
                // On the map a group opens to the right of its portrait, so the card hangs below it and nobody is covered.
                float y = body.yMax + Gap;
                Move(card, body.xMin, y + size.y > clear.yMax ? body.yMin - Gap - size.y : y, size, clear);
                return;
            }
            float x = body.xMax + Gap;
            if (x + size.x > clear.xMax) x = body.xMin - Gap - size.x;
            Move(card, x, body.yMin, size, clear);
        }

        // ---------------------------------------------------------------- the armed job at the mouse
        private void Chips(Target target, bool active)
        {
            Elements.Show(chip, active);
            if (!active) { aimed = default; chipAt = 0; return; }
            if (!target.Is(aimed) || Time.unscaledTime >= chipAt)
            {
                aimed = target;
                chipAt = Time.unscaledTime + Cadence;
                Advise(target);
            }
            var at = Elements.ToPanel(layer, game.PointerAt);
            var clear = room.Whole;
            float x = at.x + 20, y = at.y + 18;
            if (x + chipSize.x > clear.xMax) x = at.x - 12 - chipSize.x;
            if (y + chipSize.y > clear.yMax) y = at.y - 12 - chipSize.y;
            Move(chip, x, y, chipSize, clear);
        }

        private void Advise(Target target)
        {
            string job = catalog.Title(game.ArmedJob);
            var prospect = target.Any ? game.Judge(game.ArmedJob, target) : default;
            bool good = target.Any && prospect.Possible, bad = target.Any && !good;
            chip.EnableInClassList("good", good);
            chip.EnableInClassList("bad", bad);
            chipTitle.text = !target.Any ? job + ": choose a target" : good ? job + ", " + prospect.Odds + "%" : "Not possible";
            chipText.text = !target.Any ? "Right click cancels" : good ? people.Name(target) : people.Name(target) + ". " + JobBoard.Reason(prospect.Obstacle);
        }

        private static void Move(VisualElement element, float x, float y, Vector2 size, Rect clear) =>
            element.style.translate = new Translate(Mathf.Clamp(x, clear.xMin, Mathf.Max(clear.xMin, clear.xMax - size.x)), Mathf.Clamp(y, clear.yMin, Mathf.Max(clear.yMin, clear.yMax - size.y)));
    }
}
