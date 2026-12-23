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

        // The text engine remembers fonts by object. Replacing them between two play sessions garbles the letter spacing, and so do
        // two copies of the same font. So the pair from the last session is kept. A code reload only forgets which fonts they were:
        // they are found again by name, and any further copies go.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Application.quitting -= Keep;
            Application.quitting += Keep;
            if (!Whole(title)) title = Survivor(" Bold" + Mark);
            if (!Whole(text)) text = Survivor(" Regular" + Mark);
            foreach (var old in Resources.FindObjectsOfTypeAll<FontAsset>())
                if (old.name.EndsWith(Mark) && old != title.fontAsset && old != text.fontAsset) Object.DestroyImmediate(old);
        }

        private static FontDefinition Survivor(string ending)
        {
            foreach (var old in Resources.FindObjectsOfTypeAll<FontAsset>())
                if (old.name.EndsWith(ending) && old.material && old.atlasTexture) return FontDefinition.FromSDFFont(old);
            return default;
        }

        // A font without its material or letter texture is worse than none.
        private static bool Whole(FontDefinition font) => font.font || font.fontAsset && font.fontAsset.material && font.fontAsset.atlasTexture;

        // Unity clears unprotected objects together with the scene. Big texts may have added more textures since the start.
        private static void Keep()
        {
            Protect(title.fontAsset);
            Protect(text.fontAsset);
        }

        private static void Protect(FontAsset font)
        {
            if (!font) return;
            font.hideFlags = HideFlags.DontSave;
            if (font.material) font.material.hideFlags = HideFlags.DontSave;
            foreach (var letters in font.atlasTextures) if (letters) letters.hideFlags = HideFlags.DontSave;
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
                Protect(asset);
                return FontDefinition.FromSDFFont(asset);
            }
            return FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }
    }
}
