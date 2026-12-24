using Rossi.Data;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Drives sun, moon, exposure, fog and street lamps from one editable schedule.
    /// The simulation clock supplies the hour, so light and gameplay can never drift apart.
    /// </summary>
    public sealed class Daylight : MonoBehaviour
    {
        [Header("Schedule"), SerializeField, Tooltip("Moments of the evening.")] private DaylightSO schedule;
        [Header("Scene"), SerializeField, Tooltip("Directional light used until sunset.")] private Light sun;
        [SerializeField, Tooltip("Directional light used after sunset.")] private Light moon;
        [SerializeField, Tooltip("Global volume with exposure, fog and color overrides.")] private Volume volume;
        [SerializeField, Tooltip("Street lamps and shop lights that fade in at dusk.")] private Light[] lamps;
        [SerializeField, Tooltip("Hour shown while editing the scene."), Range(18, 24)] private float previewHour = 18.6f;

        private const float LampStep = .02f;        // smallest lamp change worth pushing to the render pipeline
        private float[] fullPower;
        private float appliedLamps = -1, lightning;
        [SerializeField, Tooltip("Reflection probes that follow the changing light.")] private StreetReflections reflections;
        private Exposure exposure;
        private Fog fog;
        private PhysicallyBasedSky sky;
        private ColorAdjustments color;
        private WhiteBalance balance;

        /// <summary>Rain strength right now, from 0 to 1.</summary>
        public float Rain { get; private set; }
        /// <summary>Street lamp brightness right now, from 0 to 1.</summary>
        public float Lamps { get; private set; }

        /// <summary>Assign scene references from the authoring tool.</summary>
        public void Wire(DaylightSO plan, Light sunLight, Light moonLight, Volume air, Light[] street)
        {
            schedule = plan; sun = sunLight; moon = moonLight; volume = air; lamps = street;
        }

        private void Awake()
        {
            // volume.profile clones the asset, so play mode never edits the saved look.
            Cache(volume.profile);
        }

        private void Cache(VolumeProfile profile)
        {
            profile.TryGet(out exposure);
            profile.TryGet(out fog);
            profile.TryGet(out sky);
            profile.TryGet(out color);
            profile.TryGet(out balance);
            fullPower = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) fullPower[i] = lamps[i].intensity;
        }

        /// <summary>Assign the reflection probes from the authoring tool.</summary>
        public void Wire(StreetReflections probes) => reflections = probes;

        /// <summary>Camera exposure in use, in EV.</summary>
        public float Exposure => exposure.fixedExposure.value;

        /// <summary>Hour to show in place of the game clock. Zero follows the clock.</summary>
        public float PreviewHour { get; set; }

        /// <summary>Brighten the sky for one lightning strike.</summary>
        public void Flash() => lightning = 1;

        /// <summary>Move the evening to a clock hour.</summary>
        public void Show(float hour, float dt, Vector3 focus = default)
        {
            if (PreviewHour > 0) hour = PreviewHour;
            var now = schedule.At(hour);
            Rain = now.rain;
            Lamps = now.lamps;
            lightning = Mathf.MoveTowards(lightning, 0, dt * 4);
            bool day = now.sunLux > .5f;
            sun.transform.rotation = Quaternion.Euler(now.sunHeight, now.sunHeading, 0);
            sun.intensity = now.sunLux;
            sun.color = now.sunTint;
            // Only one directional light may own the shadow cascades, so the moon takes over after sunset.
            var sunShadow = day ? LightShadows.Soft : LightShadows.None;
            if (sun.shadows != sunShadow)
            {
                sun.shadows = sunShadow;
                moon.shadows = day ? LightShadows.None : LightShadows.Soft;
            }
            moon.intensity = now.moonLux + lightning * lightning * 40;
            exposure.fixedExposure.value = now.exposure;
            sky.exposure.value = now.skyBoost;
            fog.meanFreePath.value = now.fogDistance;
            fog.tint.value = now.fogTint;
            color.saturation.value = now.saturation;
            balance.temperature.value = now.warmth;
            FadeLamps(now.lamps);
            if (reflections && Application.isPlaying) reflections.Follow(hour, now.exposure, focus);
        }

        private void FadeLamps(float level)
        {
            if (Mathf.Abs(level - appliedLamps) < LampStep && appliedLamps >= 0) return;
            appliedLamps = level;
            for (int i = 0; i < lamps.Length; i++)
            {
                lamps[i].enabled = level > LampStep;
                lamps[i].intensity = fullPower[i] * level;
            }
        }

#if UNITY_EDITOR
        /// <summary>Show the preview hour in the Scene view without changing lamp power.</summary>
        [ContextMenu("Preview hour")]
        public void Preview()
        {
            Cache(volume.sharedProfile);
            lamps = System.Array.Empty<Light>();
            Show(previewHour, 0);
        }
#endif
    }
}
