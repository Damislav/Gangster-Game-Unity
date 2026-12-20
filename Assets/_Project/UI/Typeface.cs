using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// Period serif fonts taken from the player's operating system. They are drawn as distance fields, so they stay sharp at 4K.
    /// The engine font is the last resort on systems without any of the families.
    /// </summary>
    internal static class Typeface
    {
        private static readonly string[] titles = { "Palatino Linotype", "Book Antiqua", "Georgia", "Times New Roman" };
        private static readonly string[] copy = { "Cambria", "Constantia", "Georgia", "Times New Roman" };
        private const string Mark = " (Rossi)";      // tells our own runtime fonts from the engine's
        private static FontDefinition title, text;

        // Statics survive play mode when domain reload is off, but the font assets they point to do not.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            title = text = default;
            // Unsaved assets outlive play mode. Old copies share the same system font and garble the letter spacing.
            foreach (var old in Resources.FindObjectsOfTypeAll<FontAsset>())
                if (old.name.EndsWith(Mark)) Object.DestroyImmediate(old);
        }

        /// <summary>Give the tree its text font and every "deco" label the title font.</summary>
        internal static void Dress(VisualElement city)
        {
            if (!title.fontAsset && !title.font) title = Find(titles, "Bold");
            if (!text.fontAsset && !text.font) text = Find(copy, "Regular");
            city.style.unityFontDefinition = text;
            city.Query(className: "deco").ForEach(label => label.style.unityFontDefinition = title);
        }

        private static FontDefinition Find(string[] families, string style)
        {
            foreach (string family in families)
            {
                var asset = FontAsset.CreateFontAsset(family, style, 90);
                if (!asset) continue;
                asset.name = family + " " + style + Mark;
                asset.hideFlags = HideFlags.DontSave;
                return FontDefinition.FromSDFFont(asset);
            }
            return FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }
    }
}
