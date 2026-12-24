using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// What a label over the city stands for: an address pin, a portrait on the map, a truck or an odds chip.
    /// Each label keeps one for its whole life, so asking what lies under the mouse allocates nothing.
    /// </summary>
    internal sealed class TargetSlot
    {
        /// <summary>The thing behind the label. Empty for labels that stand for nothing right now.</summary>
        internal Target Target;

        internal TargetSlot(Target target) { Target = target; }
    }

    /// <summary>Small building blocks shared by everything that floats over the city.</summary>
    internal static class Elements
    {
        /// <summary>Add an empty box with style classes. The mouse ignores it.</summary>
        internal static VisualElement Part(VisualElement parent, params string[] classes)
        {
            var part = new VisualElement { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) part.AddToClassList(name);
            parent.Add(part);
            return part;
        }

        /// <summary>Add a text with style classes. The mouse ignores it.</summary>
        internal static Label Text(VisualElement parent, params string[] classes)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            foreach (string name in classes) label.AddToClassList(name);
            parent.Add(label);
            return label;
        }

        /// <summary>
        /// Add a point without size that can be moved every frame. Its children centre themselves on it through their style,
        /// so nothing has to wait for the layout to know how wide a text is.
        /// </summary>
        internal static VisualElement Anchor(VisualElement parent)
        {
            var anchor = Part(parent, "anchor");
            anchor.usageHints = UsageHints.DynamicTransform;
            anchor.style.display = DisplayStyle.None;
            return anchor;
        }

        /// <summary>Move an anchor, or hide it. Hidden anchors cost nothing.</summary>
        internal static void Place(VisualElement anchor, bool shown, Vector2 at)
        {
            Show(anchor, shown);
            if (shown) anchor.style.translate = new Translate(at.x, at.y);
        }

        /// <summary>Show or hide an element together with everything in it.</summary>
        internal static void Show(VisualElement element, bool shown)
        {
            var wanted = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (element.style.display != wanted) element.style.display = wanted;
        }

        /// <summary>Panel position of a point in the city. False behind the camera.</summary>
        internal static bool Project(Camera lens, VisualElement layer, Vector3 world, out Vector2 point)
        {
            var pixel = lens.WorldToScreenPoint(world);
            point = ToPanel(layer, pixel);
            return pixel.z > 0;
        }

        /// <summary>Panel position of a screen pixel counted from the bottom left.</summary>
        internal static Vector2 ToPanel(VisualElement layer, Vector2 pixel) => RuntimePanelUtils.ScreenToPanel(layer.panel, new Vector2(pixel.x, Screen.height - pixel.y));

        /// <summary>Panel box of a screen box counted from the bottom left.</summary>
        internal static Rect ToPanel(VisualElement layer, Rect pixels)
        {
            Vector2 a = ToPanel(layer, new Vector2(pixels.xMin, pixels.yMax)), b = ToPanel(layer, new Vector2(pixels.xMax, pixels.yMin));
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        /// <summary>Screen box, counted from the bottom left, of a box on the panel.</summary>
        internal static Rect ToScreen(VisualElement layer, Rect box)
        {
            float scale = Screen.width / layer.layout.width;
            return new Rect(box.x * scale, Screen.height - box.yMax * scale, box.width * scale, box.height * scale);
        }

        private const long Leaving = 170;          // milliseconds until a paper that slid away stops taking part in the layout

        /// <summary>
        /// Let a paper or a board slide in or out. The class "open" is what the game wants, the class "away" is what the style moves,
        /// so asking again with the same answer costs nothing and a paper that comes back half way simply turns round.
        /// </summary>
        internal static void Slide(VisualElement element, bool shown)
        {
            if (element.ClassListContains("open") == shown) return;
            element.EnableInClassList("open", shown);
            if (!shown)
            {
                element.AddToClassList("away");
                element.schedule.Execute(() => { if (!element.ClassListContains("open")) Show(element, false); }).ExecuteLater(Leaving);
                return;
            }
            Show(element, true);
            // The style has to be seen once at the start of the way, or the panel would jump to the end.
            element.schedule.Execute(() => { if (element.ClassListContains("open")) element.RemoveFromClassList("away"); });
        }

        /// <summary>Put every sliding paper out of sight without a movement. Used when a document has just been loaded.</summary>
        internal static void Stow(VisualElement city) => city.Query(className: "slide").ForEach(paper =>
        {
            paper.RemoveFromClassList("open");
            paper.AddToClassList("away");
            Show(paper, false);
        });

        /// <summary>Exchange the picture of an icon.</summary>
        internal static void Picture(VisualElement icon, ref string shown, string wanted)
        {
            if (shown == wanted) return;
            if (shown != null) icon.RemoveFromClassList(shown);
            icon.AddToClassList(shown = wanted);
        }
    }
}
