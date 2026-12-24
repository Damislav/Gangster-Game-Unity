using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Keeps the reflection probes in step with the evening. Wet cobbles fall back to these probes whenever the
    /// screen does not show what they reflect. Without them every puddle between two houses would mirror bare sky.
    /// </summary>
    public sealed class StreetReflections : MonoBehaviour
    {
        [SerializeField, Tooltip("Probes along the playable streets.")] private HDProbe[] probes = { };
        [SerializeField, Tooltip("Refresh a probe after this much time on the game clock, in hours. Follows any game speed."), Min(.005f)] private float staleHours = .04f;
        [SerializeField, Tooltip("Real seconds between two probe updates. Keeps the cost level at 8x speed."), Min(0)] private float spacing = .5f;
        [SerializeField, Tooltip("Distance in metres at which a probe becomes half as urgent."), Min(1)] private float reach = 25;

        private float[] shown;                      // hour on the clock when each probe was last requested
        private float[] taken;                      // camera exposure at that moment
        private float[] strength;                   // brightness of each probe as authored
        private float rest;
        private const int FirstRound = 8;           // frames between updates until every probe has an image
        private int wait;

        /// <summary>Assign probes from the authoring tool.</summary>
        public void Wire(HDProbe[] streetProbes) => probes = streetProbes;

        private void Awake()
        {
            shown = new float[probes.Length];
            System.Array.Fill(shown, -1);
            taken = new float[probes.Length];
            strength = System.Array.ConvertAll(probes, probe => probe.multiplier);
        }

        /// <summary>Keep all probes in step with the evening. Called every frame.</summary>
        /// <param name="hour">Hour on the game clock.</param>
        /// <param name="exposure">Camera exposure at that hour, in EV.</param>
        /// <param name="focus">Point the player looks at.</param>
        public void Follow(float hour, float exposure, Vector3 focus)
        {
            Renew(hour, exposure, focus);
            // At dusk the light halves within minutes. An image from before would shine in the puddles and then jump when its turn comes,
            // so it fades with the evening. The camera exposure follows that light and tells how much is gone.
            for (int i = 0; i < probes.Length; i++)
                if (shown[i] >= 0) probes[i].multiplier = strength[i] * Mathf.Pow(2, exposure - taken[i]);
        }

        // At most one outdated probe, close ones first.
        private void Renew(float hour, float exposure, Vector3 focus)
        {
            rest -= Time.unscaledDeltaTime;
            wait--;
            int pick = -1;
            float most = 0;
            for (int i = 0; i < probes.Length; i++)
            {
                if (shown[i] < 0)
                {
                    if (wait <= 0) Refresh(i, hour, exposure);
                    return;
                }
                float age = Mathf.Abs(hour - shown[i]);
                if (age < staleHours) continue;
                float urgency = age / (1 + Vector3.Distance(probes[i].transform.position, focus) / reach);
                if (urgency <= most) continue;
                most = urgency;
                pick = i;
            }
            if (pick >= 0 && rest <= 0) Refresh(pick, hour, exposure);
        }

        private void Refresh(int probe, float hour, float exposure)
        {
            shown[probe] = hour;
            taken[probe] = exposure;
            probes[probe].RequestRenderNextUpdate();
            rest = spacing;
            wait = FirstRound;
        }
    }
}
