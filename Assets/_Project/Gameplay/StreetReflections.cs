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
        private float rest;
        private const int FirstRound = 8;           // frames between updates until every probe has an image
        private int wait;

        /// <summary>Assign probes from the authoring tool.</summary>
        public void Wire(HDProbe[] streetProbes) => probes = streetProbes;

        private void Awake()
        {
            shown = new float[probes.Length];
            System.Array.Fill(shown, -1);
        }

        /// <summary>Refresh at most one outdated probe, close ones first. Called every frame with the game clock.</summary>
        public void Follow(float hour, Vector3 focus)
        {
            rest -= Time.unscaledDeltaTime;
            wait--;
            int pick = -1;
            float most = 0;
            for (int i = 0; i < probes.Length; i++)
            {
                if (shown[i] < 0)
                {
                    if (wait <= 0) Refresh(i, hour);
                    return;
                }
                float age = Mathf.Abs(hour - shown[i]);
                if (age < staleHours) continue;
                float urgency = age / (1 + Vector3.Distance(probes[i].transform.position, focus) / reach);
                if (urgency <= most) continue;
                most = urgency;
                pick = i;
            }
            if (pick >= 0 && rest <= 0) Refresh(pick, hour);
        }

        private void Refresh(int probe, float hour)
        {
            shown[probe] = hour;
            probes[probe].RequestRenderNextUpdate();
            rest = spacing;
            wait = FirstRound;
        }
    }
}
