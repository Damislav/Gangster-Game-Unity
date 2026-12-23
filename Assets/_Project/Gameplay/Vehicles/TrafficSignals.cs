using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>One shared signal plan for the district: avenues, a short pause, cross streets, a short pause.</summary>
    public sealed class TrafficSignals : MonoBehaviour
    {
        [Header("Plan"), SerializeField, Tooltip("Seconds of green per direction."), Min(3)] private float green = 11;
        [SerializeField, Tooltip("Seconds with every lamp red, so crossings clear."), Min(1)] private float pause = 2.5f;
        [Header("Lamps"), SerializeField, Tooltip("Renderers of every traffic light.")] private Renderer[] lights;
        [SerializeField, Tooltip("Dark lenses in order: avenue red, avenue green, street red, street green.")] private Material[] dark;
        [SerializeField, Tooltip("Lit red lens.")] private Material litRed;
        [SerializeField, Tooltip("Lit green lens.")] private Material litGreen;

        private readonly Material[] lens = new Material[4];
        private float time;
        private int shown = -1;
        private DistrictSimulation clock;           // trucks, police and medics stop for the simulation's lights, so the lamps show those

        /// <summary>
        /// Show the simulation's traffic lights instead of a clock of their own. The simulation's plan then sets green and pause,
        /// and lamps, ambient cars and simulated vehicles agree at every game speed.
        /// </summary>
        public void Follow(DistrictSimulation simulation)
        {
            clock = simulation != null && simulation.Streets != null ? simulation : null;
            if (clock == null) return;
            green = clock.Streets.Green;
            pause = clock.Streets.Pause;
        }

        private float Cycle => 2 * (green + pause);
        /// <summary>Cars and people moving north or south may go.</summary>
        public bool AvenueGreen => time < green;
        /// <summary>Cars and people moving east or west may go.</summary>
        public bool StreetGreen => time >= green + pause && time < 2 * green + pause;

        /// <summary>True while enough green remains to walk across.</summary>
        public bool SafeToCross(bool alongStreet)
        {
            float start = alongStreet ? green + pause : 0;
            return time >= start && time < start + green * .45f;
        }

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(Renderer[] renderers, Material[] lenses, Material red, Material go)
        {
            lights = renderers; dark = lenses; litRed = red; litGreen = go;
        }

        private void Awake()
        {
            // Every light shares four private lens materials, so one change updates all of them.
            for (int i = 0; i < lens.Length; i++) lens[i] = new Material(dark[i]);
            foreach (var light in lights)
            {
                var set = light.sharedMaterials;
                for (int i = 0; i < set.Length; i++)
                    for (int k = 0; k < dark.Length; k++)
                        if (set[i] == dark[k]) set[i] = lens[k];
                light.sharedMaterials = set;
            }
        }

        private void OnDestroy()
        {
            foreach (var material in lens) Destroy(material);
        }

        private void Update()
        {
            time = clock != null ? (float)clock.LightClock : Mathf.Repeat(time + Time.deltaTime, Cycle);
            int state = AvenueGreen ? 0 : StreetGreen ? 1 : 2;
            if (state == shown) return;
            shown = state;
            lens[0].CopyPropertiesFromMaterial(AvenueGreen ? dark[0] : litRed);
            lens[1].CopyPropertiesFromMaterial(AvenueGreen ? litGreen : dark[1]);
            lens[2].CopyPropertiesFromMaterial(StreetGreen ? dark[2] : litRed);
            lens[3].CopyPropertiesFromMaterial(StreetGreen ? litGreen : dark[3]);
        }
    }
}
