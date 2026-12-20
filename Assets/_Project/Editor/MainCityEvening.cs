using System.IO;
using System.Linq;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static Rossi.Editor.CityKit;

namespace Rossi.Editor
{
    /// <summary>Light rig, volume profile and evening schedule for the MainCity scene.</summary>
    public static partial class MainCityAuthor
    {
        private const string FilmPath = Root + "Art/Lighting/Evening air.asset";
        private const string SchedulePath = Root + "Data/Evening.asset";

        private static void Evening(LittleItaly director)
        {
            var rig = Node("Daylight", null, Vector3.zero);
            var sun = director.sunset;
            sun.transform.SetParent(rig, true);
            sun.useColorTemperature = false;
            sun.shadows = LightShadows.Soft;
            var sunData = sun.GetComponent<HDAdditionalLightData>();
            sunData.angularDiameter = 1.1f;
            sunData.volumetricDimmer = 1.2f;
            sunData.SetShadowResolutionOverride(true);
            sunData.SetShadowResolution(4096);
            var moon = Moon(rig);
            foreach (var old in Object.FindObjectsByType<Volume>()) Object.DestroyImmediate(old.gameObject);
            var volume = Node("Evening air", rig, Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = Film();
            var reflections = Reflections(rig);
            var lamps = Object.FindObjectsByType<Light>().Where(l => l.name is "Lamp light" or "Shopfront light").ToArray();
            var daylight = rig.gameObject.AddComponent<Daylight>();
            daylight.Wire(Schedule(), sun, moon, volume, lamps);
            daylight.Wire(reflections);
            director.daylight = daylight;
            var lens = director.lens.GetComponent<HDAdditionalCameraData>();
            lens.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            lens.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
            var graphics = new GameObject("Graphics settings").AddComponent<GraphicsSettingsManager>();
            graphics.Wire(GraphicsPresets.Open(), lens, volume, new[] { sunData, moon.GetComponent<HDAdditionalLightData>() });
            director.graphics = graphics;
        }

        // One probe per stretch of street. X, Z, width and length of each influence box in metres.
        private static readonly Vector4[] reflectedStreets =
        {
            new(0, -40, 26, 30), new(0, -13, 26, 30), new(0, 13, 26, 30), new(0, 40, 26, 30), new(-33, 0, 44, 26), new(33, 0, 44, 26), new(-34, -53.3f, 46, 26), new(34, -53.3f, 46, 26),
            new(-44, 27, 26, 54), new(44, 27, 26, 54), new(-44, -27, 26, 54), new(44, -27, 26, 54),
            // The small boxes win where they overlap. This one gives the rest of the district house fronts instead of open sky.
            new(44, -13, 900, 900)
        };

        private static StreetReflections Reflections(Transform rig)
        {
            var parent = Node("Street reflections", rig, Vector3.zero);
            var probes = reflectedStreets.Select(box => Probe(parent, box)).ToArray();
            var reflections = parent.gameObject.AddComponent<StreetReflections>();
            reflections.Wire(probes);
            return reflections;
        }

        private static HDProbe Probe(Transform parent, Vector4 box)
        {
            var node = Node("Reflection probe", parent, new Vector3(box.x, 2.6f, box.y));
            node.gameObject.AddComponent<ReflectionProbe>();
            var probe = node.gameObject.AddComponent<HDAdditionalReflectionData>();
            probe.mode = ProbeSettings.Mode.Realtime;
            probe.realtimeMode = ProbeSettings.RealtimeMode.OnDemand;
            probe.timeSlicing = true;
            var reach = probe.influenceVolume;
            reach.shape = InfluenceShape.Box;
            reach.boxSize = new Vector3(box.z, 30, box.w);
            reach.boxBlendDistancePositive = reach.boxBlendDistanceNegative = Vector3.one * 3.5f;
            ref var settings = ref probe.settingsRaw;
            settings.cubeResolution.useOverride = true;
            settings.cubeResolution.@override = CubeReflectionResolution.CubeReflectionResolution256;
            settings.cameraSettings.frustum.farClipPlaneRaw = 420;
            return probe;
        }

        private static Light Moon(Transform rig)
        {
            var node = Node("Moon", rig, Vector3.zero);
            var data = node.gameObject.AddHDLight(LightType.Directional);
            var moon = node.GetComponent<Light>();
            node.rotation = Quaternion.Euler(52, 38, 0);
            moon.useColorTemperature = false;
            moon.color = new Color(.70f, .80f, 1f);
            moon.shadows = LightShadows.None;
            data.volumetricDimmer = .5f;
            data.SetShadowResolutionOverride(true);
            data.SetShadowResolution(2048);
            return moon;
        }

        /// <summary>Shared look: physically based sky, volumetric fog, screen-space light and a restrained film grade.</summary>
        private static VolumeProfile Film()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilmPath));
            AssetDatabase.DeleteAsset(FilmPath);
            var film = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(film, FilmPath);
            T Add<T>() where T : VolumeComponent
            {
                var part = film.Add<T>(false);
                part.name = typeof(T).Name;
                AssetDatabase.AddObjectToAsset(part, film);
                return part;
            }
            var air = Add<VisualEnvironment>();
            air.skyType.Override((int)SkyType.PhysicallyBased);
            air.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var sky = Add<PhysicallyBasedSky>();
            sky.aerosolDensity.Override(.018f);
            sky.exposure.Override(2);
            sky.colorSaturation.Override(.72f);       // keeps shade neutral, so brick and paint hold their colour
            sky.groundTint.Override(new Color(.13f, .11f, .10f));
            sky.updateMode.Override(EnvironmentUpdateMode.OnChanged);
            var fog = Add<Fog>();
            fog.enabled.Override(true);
            fog.enableVolumetricFog.Override(true);
            fog.colorMode.Override(FogColorMode.SkyColor);
            fog.meanFreePath.Override(260);
            fog.baseHeight.Override(4);
            fog.maximumHeight.Override(70);
            fog.maxFogDistance.Override(2200);
            fog.depthExtent.Override(110);
            fog.albedo.Override(new Color(.95f, .92f, .88f));
            fog.anisotropy.Override(.55f);
            fog.tint.Override(Color.white);
            var shadows = Add<HDShadowSettings>();
            shadows.maxShadowDistance.Override(230);
            shadows.cascadeShadowSplitCount.Override(4);
            shadows.cascadeShadowSplit0.Override(.07f);
            shadows.cascadeShadowSplit1.Override(.18f);
            shadows.cascadeShadowSplit2.Override(.45f);
            var contact = Add<ContactShadows>();
            contact.enable.Override(true);
            contact.length.Override(.12f);
            var lensBlur = Add<DepthOfField>();          // ranges follow the camera at run time
            lensBlur.focusMode.Override(DepthOfFieldMode.Manual);
            lensBlur.nearFocusStart.Override(0);
            lensBlur.nearFocusEnd.Override(1);
            lensBlur.farFocusStart.Override(60);
            lensBlur.farFocusEnd.Override(600);
            lensBlur.active = false;
            var occlusion = Add<ScreenSpaceAmbientOcclusion>();
            occlusion.intensity.Override(1.15f);
            occlusion.radius.Override(1.6f);
            occlusion.directLightingStrength.Override(.15f);
            var reflection = Add<ScreenSpaceReflection>();
            reflection.enabled.Override(true);
            var bounce = Add<GlobalIllumination>();
            bounce.enable.Override(true);
            var exposure = Add<Exposure>();
            exposure.mode.Override(ExposureMode.Fixed);
            exposure.fixedExposure.Override(6.5f);
            var bloom = Add<Bloom>();
            bloom.intensity.Override(.22f);
            bloom.scatter.Override(.68f);
            bloom.threshold.Override(0);
            Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var color = Add<ColorAdjustments>();
            color.contrast.Override(8);
            color.saturation.Override(0);
            Add<WhiteBalance>().temperature.Override(0);
            var split = Add<SplitToning>();
            split.shadows.Override(new Color(.46f, .50f, .55f));
            split.highlights.Override(new Color(.55f, .51f, .46f));
            split.balance.Override(-10);
            // Only people and cars smear a little. A strategy camera that blurs while it pans is tiring to read.
            var smear = Add<MotionBlur>();
            smear.intensity.Override(.2f);
            smear.cameraMotionBlur.Override(false);
            smear.maximumVelocity.Override(40);
            Add<Vignette>().intensity.Override(.24f);
            Add<FilmGrain>().intensity.Override(.16f);
            EditorUtility.SetDirty(film);
            return film;
        }

        private static DaylightKey Key(float hour, float height, float heading, float lux, Color tint, float moon, float boost, float ev, float fog, Color haze, float rain, float lamps,
            float saturation, float warmth) => new()
        {
            hour = hour, sunHeight = height, sunHeading = heading, sunLux = lux, sunTint = tint, moonLux = moon, skyBoost = boost, exposure = ev, fogDistance = fog, fogTint = haze,
            rain = rain, lamps = lamps, saturation = saturation, warmth = warmth
        };

        /// <summary>Create the evening schedule once. Later edits in the Inspector are kept.</summary>
        private static DaylightSO Schedule()
        {
            var plan = AssetDatabase.LoadAssetAtPath<DaylightSO>(SchedulePath);
            if (plan) return plan;
            plan = ScriptableObject.CreateInstance<DaylightSO>();
            Color sunk = new(1, .40f, .22f);
            plan.moments = new[]
            {
                Key(18.0f, 21, 206, 5600, new Color(1, .97f, .92f), 0, 2.2f, 6.6f, 620, new Color(1, .97f, .94f), 0, .25f, 2, 0),
                Key(19.2f, 12, 211, 4600, new Color(1, .94f, .88f), 0, 2.6f, 6.15f, 480, new Color(1, .95f, .90f), 0, .50f, 2, 0),
                // The sun dims out before it touches the horizon. At the horizon itself the sky model turns everything red.
                Key(19.9f, 8, 215, 2300, new Color(1, .95f, .92f), 0, 3.0f, 5.2f, 360, new Color(1, .90f, .88f), 0, .85f, 0, -3),
                Key(20.25f, 5, 216, 0, new Color(1, .95f, .92f), .8f, 4.0f, 4.0f, 330, new Color(.92f, .90f, .95f), 0, .95f, -2, -4),
                Key(20.6f, -4, 217, 0, sunk, 1.6f, 4.6f, 3.3f, 300, new Color(.90f, .90f, .98f), 0, 1, -4, -4),
                Key(21.3f, -8, 219, 0, sunk, 2.6f, 5.4f, 2.5f, 260, new Color(.86f, .91f, 1), .25f, 1, -8, -6),
                Key(24.0f, -12, 222, 0, sunk, 2.8f, 5.4f, 2.4f, 190, new Color(.84f, .89f, 1), .9f, 1, -12, -8)
            };
            AssetDatabase.CreateAsset(plan, SchedulePath);
            return plan;
        }
    }
}
