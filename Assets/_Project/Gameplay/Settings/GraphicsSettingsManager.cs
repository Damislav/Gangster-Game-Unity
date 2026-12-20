using System;
using System.IO;
using Rossi.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Applies the player's graphics choices to the camera, the film volume and Unity's quality settings,
    /// and keeps them in a small JSON file. City systems read <see cref="Current"/> for density and gore.
    /// </summary>
    public sealed class GraphicsSettingsManager : MonoBehaviour
    {
        [Header("Presets"), SerializeField, Tooltip("Presets and budgets.")] private GraphicsSettingsSO catalog;
        [Header("Scene"), SerializeField, Tooltip("Game camera.")] private HDAdditionalCameraData lens;
        [SerializeField, Tooltip("Global film volume.")] private Volume film;
        [SerializeField, Tooltip("Directional lights with shadows.")] private HDAdditionalLightData[] skyLights;

        private const string FileName = "graphics.json";
        private static float renderPercent = 100;       // read by the render pipeline through a static callback
        private GraphicsChoices current;
        private DepthOfField focus;
        private float savedLodBias;
        private int savedVsync, savedMipmaps, savedCap;
        private AnisotropicFiltering savedFiltering;

        /// <summary>Choices in use right now.</summary>
        public GraphicsChoices Current => current;
        /// <summary>Presets offered by the menu.</summary>
        public GraphicsSettingsSO Catalog => catalog;
        /// <summary>Raised after choices change, so pools can resize.</summary>
        public event Action Changed;

        private static string SavePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(GraphicsSettingsSO presets, HDAdditionalCameraData camera, Volume volume, HDAdditionalLightData[] lights)
        {
            catalog = presets; lens = camera; film = volume; skyLights = lights;
        }

        private void Awake()
        {
            RememberProjectQuality();
            DynamicResolutionHandler.SetDynamicResScaler(() => renderPercent, DynamicResScalePolicyType.ReturnsPercentage);
            Apply(Load(), false);
        }

        private void OnDestroy() => RestoreProjectQuality();

        /// <summary>Use a preset from the catalog, but keep the player's display choices.</summary>
        public void UsePreset(int index)
        {
            var next = catalog.presets[Mathf.Clamp(index, 0, catalog.presets.Length - 1)].choices;
            next.window = current.window; next.width = current.width; next.height = current.height;
            next.vsync = current.vsync; next.frameCap = current.frameCap; next.hdr = current.hdr;
            next.brightness = current.brightness;
            Apply(next, true);
        }

        /// <summary>Whether the current choices match a preset, apart from display and brightness.</summary>
        public bool Uses(int index)
        {
            var preset = catalog.presets[index].choices;
            preset.window = current.window; preset.width = current.width; preset.height = current.height;
            preset.vsync = current.vsync; preset.frameCap = current.frameCap; preset.hdr = current.hdr;
            preset.brightness = current.brightness;
            return preset.Equals(current);
        }

        /// <summary>Focus the lens on a distance. Zero strength keeps the whole street sharp.</summary>
        public void Focus(float metres, float strength)
        {
            if (!focus && !film.profile.TryGet(out focus)) return;
            strength *= current.depthOfField ? catalog.lensBlur : 0;
            bool blur = strength > .02f;
            if (focus.active != blur) focus.active = blur;
            if (!blur) return;
            focus.nearFocusStart.value = 0;
            focus.nearFocusEnd.value = metres * .42f * strength;
            focus.farFocusStart.value = metres * 1.2f;
            focus.farFocusEnd.value = metres * Mathf.Lerp(16, 3, strength);
        }

        /// <summary>Apply choices to the running game and optionally save them.</summary>
        public void Apply(GraphicsChoices next, bool save)
        {
            current = next;
            ApplyDisplay();
            ApplyCamera();
            ApplyFilm(film.profile);
            ApplyGeometry();
            if (save) File.WriteAllText(SavePath, JsonUtility.ToJson(current, true));
            Changed?.Invoke();
        }

        private GraphicsChoices Load()
        {
            var fallback = catalog.presets[Mathf.Clamp(catalog.firstLaunch, 0, catalog.presets.Length - 1)].choices;
            if (!File.Exists(SavePath)) return fallback;
            try
            {
                // Starting from the preset gives any setting added after the file was saved a sensible value.
                object merged = fallback;
                JsonUtility.FromJsonOverwrite(File.ReadAllText(SavePath), merged);
                return (GraphicsChoices)merged;
            }
            catch (Exception problem) when (problem is ArgumentException or IOException)
            {
                Debug.LogWarning("Graphics settings could not be read. Using the default preset. " + problem.Message);
                return fallback;
            }
        }

        private void ApplyDisplay()
        {
            QualitySettings.vSyncCount = current.vsync ? 1 : 0;
            Application.targetFrameRate = current.frameCap > 0 ? current.frameCap : -1;
            if (HDROutputSettings.main.available && HDROutputSettings.main.active != current.hdr)
                HDROutputSettings.main.RequestHDRModeChange(current.hdr);
            if (Application.isEditor) return;           // the Game view owns its own size
            var desktop = Screen.currentResolution;
            int width = current.width > 0 ? current.width : desktop.width;
            int height = current.height > 0 ? current.height : desktop.height;
            Screen.SetResolution(width, height, current.window switch
            {
                WindowMode.Exclusive => FullScreenMode.ExclusiveFullScreen,
                WindowMode.Windowed => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow
            });
        }

        private void ApplyCamera()
        {
            bool upscale = current.upscaler != Upscaler.Off;
            renderPercent = catalog.renderScale[(int)current.scale];
            lens.allowDynamicResolution = upscale;
            lens.allowDeepLearningSuperSampling = current.upscaler == Upscaler.DLSS;
            lens.allowFidelityFX2SuperResolution = current.upscaler == Upscaler.FSR;
            // Upscalers need the same camera jitter as temporal smoothing.
            lens.antialiasing = upscale ? HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing : current.edges switch
            {
                EdgeSmoothing.Off => HDAdditionalCameraData.AntialiasingMode.None,
                EdgeSmoothing.FXAA => HDAdditionalCameraData.AntialiasingMode.FastApproximateAntialiasing,
                EdgeSmoothing.SMAA => HDAdditionalCameraData.AntialiasingMode.SubpixelMorphologicalAntiAliasing,
                _ => HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing
            };
            // HDRP takes its detail distance from the camera, not from QualitySettings.lodBias.
            lens.customRenderingSettings = true;
            ref var frame = ref lens.renderingPathCustomFrameSettings;
            frame.lodBiasMode = LODBiasMode.OverrideQualitySettings;
            frame.lodBias = current.detail;
            lens.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.LODBiasMode] = true;
            lens.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.LODBias] = true;
        }

        private void ApplyFilm(VolumeProfile look)
        {
            if (look.TryGet(out GlobalIllumination bounce))
            {
                bounce.enable.Override(current.bounceLight != Tier.Off);
                bounce.quality.levelAndOverride = (Level(current.bounceLight), false);
                bounce.fullResolutionSS.Override(current.bounceLight == Tier.High);
            }
            if (look.TryGet(out ScreenSpaceReflection reflection))
            {
                reflection.enabled.Override(current.reflections != Tier.Off);
                reflection.quality.levelAndOverride = (Level(current.reflections), false);
            }
            if (look.TryGet(out ScreenSpaceAmbientOcclusion occlusion))
            {
                occlusion.active = current.occlusion != Tier.Off;
                occlusion.quality.levelAndOverride = (Level(current.occlusion), false);
            }
            if (look.TryGet(out Fog air))
            {
                air.enableVolumetricFog.Override(current.fog != Tier.Off);
                air.quality.levelAndOverride = (Level(current.fog), false);
            }
            if (look.TryGet(out HDShadowSettings shadow)) shadow.maxShadowDistance.Override(current.shadows == Tier.Off ? 0 : current.shadowDistance);
            if (look.TryGet(out ContactShadows contact)) contact.enable.Override(current.shadows >= Tier.Medium);
            if (look.TryGet(out FilmGrain grain)) grain.intensity.Override(current.grain);
            if (look.TryGet(out Bloom bloom)) bloom.intensity.Override(current.bloom);
            if (look.TryGet(out MotionBlur blur)) blur.active = current.motionBlur;
            if (look.TryGet(out ColorAdjustments grade)) grade.postExposure.Override(current.brightness);
            foreach (var light in skyLights)
            {
                light.SetShadowResolution(catalog.shadowMap[(int)current.shadows]);
                light.softnessScale = current.softShadows ? 1 : 0;
            }
        }

        private void ApplyGeometry()
        {
            QualitySettings.anisotropicFiltering = current.anisotropic ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Disable;
            QualitySettings.globalTextureMipmapLimit = current.textures switch { TextureSize.Quarter => 2, TextureSize.Half => 1, _ => 0 };
        }

        private static int Level(Tier tier) => Mathf.Max(0, (int)tier - 1);

        // Quality settings belong to the project, so leaving play mode must not keep the player's values.
        private void RememberProjectQuality()
        {
            savedLodBias = QualitySettings.lodBias;
            savedVsync = QualitySettings.vSyncCount;
            savedMipmaps = QualitySettings.globalTextureMipmapLimit;
            savedFiltering = QualitySettings.anisotropicFiltering;
            savedCap = Application.targetFrameRate;
        }

        private void RestoreProjectQuality()
        {
            QualitySettings.lodBias = savedLodBias;
            QualitySettings.vSyncCount = savedVsync;
            QualitySettings.globalTextureMipmapLimit = savedMipmaps;
            QualitySettings.anisotropicFiltering = savedFiltering;
            Application.targetFrameRate = savedCap;
        }
    }
}
