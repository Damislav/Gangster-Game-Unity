using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>
    /// The three voices of the interface: Rossi Deco, the poster letters drawn for this game (Tools/Fonts/rossi_deco.py), for names,
    /// headings and figures, a newspaper serif for sentences, and a typewriter for whatever was typed on a card.
    /// The last two come from the player's operating system. All are drawn as distance fields, so they stay sharp at 4K.
    /// The engine font is the last resort on systems without any of the families.
    /// </summary>
    internal static class Typeface
    {
        private const string Poster = "Fonts/RossiDeco";
        private static readonly string[] copy = { "Georgia", "Cambria", "Constantia", "Times New Roman" };
        private static readonly string[] machine = { "Courier New", "Consolas", "Lucida Console" };
        private const string Mark = " (Rossi)";      // tells our own runtime fonts from the engine's
        private const string Deco = " Deco" + Mark, Text = " Text" + Mark, Typed = " Typed" + Mark;
        private const int Points = 90, Padding = 9, Sheet = 1024;       // size of the drawn letters, room round each for the soft edge, and size of the letter texture
        private static FontDefinition title, text, typed;

        // The text engine remembers fonts by object. Replacing them between two play sessions garbles the letter spacing, and so do
        // two copies of the same font. So the fonts of the last session are kept. A code reload only forgets which fonts they were:
        // they are found again by name, and any further copies go.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Application.quitting -= Keep;
            Application.quitting += Keep;
            if (!Whole(title)) title = Survivor(Deco);
            if (!Whole(text)) text = Survivor(Text);
            if (!Whole(typed)) typed = Survivor(Typed);
            foreach (var old in Resources.FindObjectsOfTypeAll<FontAsset>())
                if (old.name.EndsWith(Mark) && old != title.fontAsset && old != text.fontAsset && old != typed.fontAsset) Object.DestroyImmediate(old);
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
            Protect(typed.fontAsset);
        }

        private static void Protect(FontAsset font)
        {
            if (!font) return;
            font.hideFlags = HideFlags.DontSave;
            if (font.material) font.material.hideFlags = HideFlags.DontSave;
            foreach (var letters in font.atlasTextures) if (letters) letters.hideFlags = HideFlags.DontSave;
        }

        /// <summary>Give the tree its text font, every "deco" label the poster letters and every "typed" label the typewriter.</summary>
        internal static void Dress(VisualElement city)
        {
            if (!Whole(text)) text = System(copy, "Regular", Text);
            if (!Whole(typed)) typed = System(machine, "Bold", Typed);
            if (!Whole(title)) title = Drawn();
            city.style.unityFontDefinition = text;
            city.Query(className: "deco").ForEach(label => label.style.unityFontDefinition = title);
            city.Query(className: "typed").ForEach(label => label.style.unityFontDefinition = typed);
        }

        // Letters the poster font does not have are borrowed from the text font.
        private static FontDefinition Drawn()
        {
            var file = Resources.Load<Font>(Poster);
            var asset = file ? FontAsset.CreateFontAsset(file, Points, Padding, GlyphRenderMode.SDFAA, Sheet, Sheet) : null;
            if (!asset) return text;
            if (text.fontAsset) asset.fallbackFontAssetTable = new List<FontAsset> { text.fontAsset };
            asset.name = file.name + Deco;
            Protect(asset);
            return FontDefinition.FromSDFFont(asset);
        }

        private static FontDefinition System(string[] families, string style, string ending)
        {
            foreach (string family in families)
            {
                var asset = FontAsset.CreateFontAsset(family, style, Points);
                if (!asset) continue;
                asset.name = family + ending;
                Protect(asset);
                return FontDefinition.FromSDFFont(asset);
            }
            return FontDefinition.FromFont(Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        }
    }
}
