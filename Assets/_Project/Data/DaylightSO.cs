using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>One moment of the evening. Values between two moments are blended.</summary>
    [Serializable]
    public struct DaylightKey
    {
        [Tooltip("Clock time in hours, for example 20.5 is half past eight.")] public float hour;
        [Header("Sun and moon"), Tooltip("Sun height above the horizon in degrees. Negative after sunset.")] public float sunHeight;
        [Tooltip("Compass direction of the sunlight in degrees.")] public float sunHeading;
        [Tooltip("Sunlight in lux."), Min(0)] public float sunLux;
        [Tooltip("Sunlight tint.")] public Color sunTint;
        [Tooltip("Moonlight in lux. Only used once the sun is gone."), Min(0)] public float moonLux;
        [Tooltip("Extra sky brightness in stops. Lifts shade without changing the sun.")] public float skyBoost;
        [Header("Air"), Tooltip("Camera exposure in EV100. Lower is brighter.")] public float exposure;
        [Tooltip("Distance in metres at which fog becomes dense."), Min(1)] public float fogDistance;
        [Tooltip("Fog tint.")] public Color fogTint;
        [Tooltip("Rain strength."), Range(0, 1)] public float rain;
        [Header("Street"), Tooltip("Brightness of street lamps and shop lights."), Range(0, 1)] public float lamps;
        [Header("Film"), Tooltip("Color saturation offset."), Range(-100, 100)] public float saturation;
        [Tooltip("White balance. Positive is warmer."), Range(-100, 100)] public float warmth;
    }

    /// <summary>Editable evening schedule that follows the game clock from golden hour to midnight.</summary>
    [CreateAssetMenu(menuName = "Rossi/Daylight schedule")]
    public sealed class DaylightSO : ScriptableObject
    {
        [Tooltip("Moments ordered by hour.")] public DaylightKey[] moments;

        /// <summary>Blend the two moments around an hour. Returns the closest end outside the schedule.</summary>
        public DaylightKey At(float hour)
        {
            if (hour <= moments[0].hour) return moments[0];
            for (int i = 1; i < moments.Length; i++)
            {
                if (hour > moments[i].hour) continue;
                var a = moments[i - 1];
                var b = moments[i];
                float t = Mathf.InverseLerp(a.hour, b.hour, hour);
                return new DaylightKey
                {
                    hour = hour,
                    sunHeight = Mathf.Lerp(a.sunHeight, b.sunHeight, t),
                    sunHeading = Mathf.LerpAngle(a.sunHeading, b.sunHeading, t),
                    sunLux = Mathf.Lerp(a.sunLux, b.sunLux, t),
                    sunTint = Color.Lerp(a.sunTint, b.sunTint, t),
                    moonLux = Mathf.Lerp(a.moonLux, b.moonLux, t),
                    skyBoost = Mathf.Lerp(a.skyBoost, b.skyBoost, t),
                    exposure = Mathf.Lerp(a.exposure, b.exposure, t),
                    fogDistance = Mathf.Lerp(a.fogDistance, b.fogDistance, t),
                    fogTint = Color.Lerp(a.fogTint, b.fogTint, t),
                    rain = Mathf.Lerp(a.rain, b.rain, t),
                    lamps = Mathf.Lerp(a.lamps, b.lamps, t),
                    saturation = Mathf.Lerp(a.saturation, b.saturation, t),
                    warmth = Mathf.Lerp(a.warmth, b.warmth, t)
                };
            }
            return moments[^1];
        }
    }
}
