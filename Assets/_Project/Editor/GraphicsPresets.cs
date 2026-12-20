using Rossi.Data;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>Creates the graphics preset asset once. Later edits in the Inspector are kept.</summary>
    internal static class GraphicsPresets
    {
        private const string Asset = CityKit.Root + "Data/Graphics settings.asset";

        internal static GraphicsSettingsSO Open()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GraphicsSettingsSO>(Asset);
            if (catalog) return catalog;
            catalog = ScriptableObject.CreateInstance<GraphicsSettingsSO>();
            catalog.presets = new[]
            {
                Make("Medium", RenderScale.Performance, Tier.Off, Tier.Low, Tier.Low, Tier.Low, Tier.Low, 130, .8f, TextureSize.Half, .5f, .5f, 8, 24),
                Make("High", RenderScale.Balanced, Tier.Low, Tier.Medium, Tier.Medium, Tier.Low, Tier.Medium, 180, 1, TextureSize.Full, .8f, .8f, 12, 48),
                Make("Ultra", RenderScale.Quality, Tier.Medium, Tier.High, Tier.High, Tier.Medium, Tier.High, 230, 1.2f, TextureSize.Ultra, 1, 1, 15, 80),
                Make("Cinematic", RenderScale.Native, Tier.High, Tier.High, Tier.High, Tier.High, Tier.High, 320, 2, TextureSize.Ultra, 1, 1, 20, 128)
            };
            AssetDatabase.CreateAsset(catalog, Asset);
            return catalog;
        }

        private static GraphicsPreset Make(string name, RenderScale scale, Tier bounce, Tier reflections, Tier occlusion, Tier fog, Tier shadows, float distance, float detail,
            TextureSize textures, float traffic, float people, int ragdolls, int blood) => new()
        {
            name = name,
            choices = new GraphicsChoices
            {
                window = WindowMode.Borderless, vsync = true, upscaler = Upscaler.DLSS, scale = scale, edges = EdgeSmoothing.TAA,
                bounceLight = bounce, reflections = reflections, occlusion = occlusion, fog = fog, shadows = shadows, shadowDistance = distance,
                softShadows = true, detail = detail, anisotropic = true, textures = textures, traffic = traffic, pedestrians = people, ragdolls = ragdolls,
                bloodMarks = blood, bloodSeconds = 180, gore = Gore.High, grain = .16f, bloom = .22f, depthOfField = true
            }
        };
    }
}
