using MafiaSim.Core;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Turns the street into a territory map while the camera rises. Every address is a whole building with the pavement in front of it, and takes the colour
    /// of the family that runs it or collects protection there. The drawing happens in Territory.shader.
    /// </summary>
    public sealed class TerritoryMap : MonoBehaviour
    {
        /// <summary>Most addresses the shader can draw.</summary>
        public const int Capacity = 64;

        [SerializeField, Tooltip("Full screen pass that paints the map.")] private CustomPassVolume pass;
        [SerializeField, Tooltip("Material with the Territory shader.")] private Material paint;
        [Header("Zoom"), SerializeField, Tooltip("Camera distance in metres at which the first colour appears.")] private float opens = 82;
        [SerializeField, Tooltip("Camera distance at which the map is complete.")] private float complete = 116;
        [SerializeField, Tooltip("Camera distance of the map key.")] private float overview = 124;
        [SerializeField, Tooltip("Farthest camera distance.")] private float farthest = 150;
        [SerializeField, Tooltip("Camera tilt in degrees on the finished map."), Range(60, 89)] private float tilt = 83;
        [Header("Ground"), SerializeField, Tooltip("Half width and half length of the district in metres.")] private Vector2 district = new(39.4f, 48.7f);
        [Header("Colour"), SerializeField, Tooltip("Rossi, then the two rivals.")] private Color[] families =
            { new(.20f, .50f, .36f), new(.66f, .20f, .16f), new(.22f, .38f, .62f) };
        [SerializeField, Tooltip("Addresses that nobody controls.")] private Color nobody = new(.42f, .39f, .34f);
        [SerializeField, Tooltip("Seconds until a new owner's colour has covered the ground."), Min(.05f)] private float floodSeconds = 1.7f;

        private static readonly int seatsId = Shader.PropertyToID("_Seats"), halvesId = Shader.PropertyToID("_Halves"), nowId = Shader.PropertyToID("_Now"), oldId = Shader.PropertyToID("_Old"), rivalId = Shader.PropertyToID("_Rival"),
            countId = Shader.PropertyToID("_Count"), blendId = Shader.PropertyToID("_Blend"), timeId = Shader.PropertyToID("_Clock"), districtId = Shader.PropertyToID("_District");

        // x and z of the address, how far the new colour has spread, and how strongly the address is highlighted.
        private readonly Vector4[] seats = new Vector4[Capacity];
        private readonly Vector4[] halves = new Vector4[Capacity];     // half width and half depth of the building
        private bool[] named;                       // carries a label on the map all the time, so family names keep away from it
        // Colour of the owner, with the family number plus one in the last component.
        private readonly Vector4[] now = new Vector4[Capacity], old = new Vector4[Capacity], rival = new Vector4[Capacity];
        private int[] holders;
        private Material ink;
        private int count;

        /// <summary>0 on the street, 1 on the finished map.</summary>
        public float Blend { get; private set; }
        /// <summary>Camera distance at which the first colour appears.</summary>
        public float Opens => opens;
        /// <summary>Farthest camera distance.</summary>
        public float Farthest => farthest;
        /// <summary>Camera distance of the map key.</summary>
        public float Overview => overview;
        /// <summary>Camera tilt on the finished map.</summary>
        public float Tilt => tilt;
        /// <summary>Counts every change of ownership, so labels know when to look for a new place.</summary>
        public int Changes { get; private set; }

        /// <summary>Connect the pass from the authoring tool.</summary>
        public void Wire(CustomPassVolume volume, Material material)
        {
            pass = volume;
            paint = material;
        }

        internal void Open(DistrictSimulation sim, Camera lens, System.Func<int, Bounds> walls)
        {
            // Reflection probes have cameras too. A probe that photographs the map would leave the street in the dark.
            pass.targetCamera = lens;
            ink = new Material(paint);                  // the asset stays as the artist left it
            ((FullScreenCustomPass)pass.customPasses[0]).fullscreenPassMaterial = ink;
            count = Mathf.Min(Capacity, sim.Marks?.Length ?? sim.Catalog.Length);
            holders = new int[count];
            named = new bool[count];
            for (int i = 0; i < count; i++)
            {
                var house = walls(i);
                named[i] = sim.Marks == null || sim.Marks[i].Kind != MarkKind.Tenement;
                holders[i] = Holder(sim, i);
                seats[i] = new Vector4(house.center.x, house.center.z, 1, 0);
                halves[i] = new Vector4(house.extents.x, house.extents.z);
                now[i] = old[i] = Paint(holders[i]);
            }
            Show(0);
        }

        private void OnDestroy()
        {
            if (ink) Destroy(ink);
        }

        private Vector4 Paint(int family)
        {
            var colour = (family < 0 ? nobody : families[family % families.Length]).linear;
            return new Vector4(colour.r, colour.g, colour.b, family + 1);
        }

        /// <summary>Family that controls an address: the owner of a business, or whoever collects protection from a shop. -1 for nobody.</summary>
        public static int Holder(DistrictSimulation sim, int mark) => mark < sim.Catalog.Length ? sim.Buildings[mark].Owner : sim.Marks[mark].Protector;

        /// <summary>Centre of an address on the ground.</summary>
        public Vector3 Seat(int mark) => new(seats[mark].x, 0, seats[mark].y);

        /// <summary>Address whose ground contains a point, or -1 outside the district.</summary>
        public int At(Vector3 point)
        {
            if (Mathf.Abs(point.x) > district.x || Mathf.Abs(point.z) > district.y) return -1;
            return Nearest(point.x, point.z, -2, out _);
        }

        // Metres to the walls of a building, negative inside. The shader measures in the same way.
        private float Walls(int i, float x, float z)
        {
            float dx = Mathf.Abs(x - seats[i].x) - halves[i].x, dz = Mathf.Abs(z - seats[i].y) - halves[i].y;
            float ox = Mathf.Max(dx, 0), oz = Mathf.Max(dz, 0);
            return Mathf.Sqrt(ox * ox + oz * oz) + Mathf.Min(Mathf.Max(dx, dz), 0);
        }

        // Closest building that does not belong to the given family.
        private int Nearest(float x, float z, int except, out float metres)
        {
            int pick = -1;
            metres = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (holders[i] == except) continue;
                float distance = Walls(i, x, z);
                if (distance >= metres) continue;
                metres = distance;
                pick = i;
            }
            return pick;
        }

        // Metres to the closest label that is always on the map.
        private float Label(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
                if (named[i]) best = Mathf.Min(best, new Vector2((seats[i].x - x) * 1.4f, seats[i].y - z).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        /// <summary>
        /// The middle of the widest free strip inside a family's ground, where its name has room between the address labels.
        /// Returns the length of that strip in metres, or 0 when the family controls nothing.
        /// </summary>
        public float Heart(int family, out Vector3 at)
        {
            const float Pace = 2;
            float best = -1;
            at = default;
            for (float x = -district.x + 8; x <= district.x - 8; x += Pace)
                for (float z = -district.y + 6; z <= district.y - 6; z += Pace)
                {
                    if (!Holds(family, x, z)) continue;
                    Nearest(x, z, family, out float enemy);
                    // Room on every side counts, but a name that covers the label of an address helps nobody.
                    float room = Mathf.Min(enemy, 6) + Mathf.Min(Label(x, z), 14);
                    if (room <= best) continue;
                    best = room;
                    at = new Vector3(x, 0, z);
                }
            if (best < 0) return 0;
            float low = at.z, high = at.z;
            while (Holds(family, at.x, low - 1) && Label(at.x, low - 1) > LabelRoom) low--;
            while (Holds(family, at.x, high + 1) && Label(at.x, high + 1) > LabelRoom) high++;
            at.z = (low + high) * .5f;
            return high - low;
        }

        private const float LabelRoom = 6;          // metres a family name keeps from the label of an address

        private bool Holds(int family, float x, float z) => Mathf.Abs(x) <= district.x && Mathf.Abs(z) <= district.y && Nearest(x, z, -2, out _) is var own && own >= 0 && holders[own] == family;

        /// <summary>How complete the map is at a camera distance.</summary>
        public float BlendAt(float distance) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(opens, complete, distance));

        /// <summary>Update owners and highlights once per frame.</summary>
        internal void Draw(DistrictSimulation sim, float distance, int chosen, int pointed, float dt)
        {
            Show(BlendAt(distance));
            float fade = 1 - Mathf.Exp(-dt * 10);
            for (int i = 0; i < count; i++)
            {
                Repaint(sim, i, dt);
                seats[i].w = Mathf.Lerp(seats[i].w, i == chosen ? 1 : i == pointed ? .55f : 0, fade);
                int enemy = i < sim.Catalog.Length ? sim.Challenger[i] : -1;
                var target = enemy < 0 ? rival[i] : Paint(enemy);
                target.w = Mathf.Lerp(rival[i].w, enemy < 0 ? 0 : 1, fade);
                rival[i] = target;
            }
            if (Blend <= 0) return;
            ink.SetInt(countId, count);
            ink.SetFloat(blendId, Blend);
            ink.SetFloat(timeId, Time.unscaledTime);            // the map stays alive while the game is paused
            ink.SetVector(districtId, district);
            ink.SetVectorArray(seatsId, seats);
            ink.SetVectorArray(halvesId, halves);
            ink.SetVectorArray(nowId, now);
            ink.SetVectorArray(oldId, old);
            ink.SetVectorArray(rivalId, rival);
        }

        private void Repaint(DistrictSimulation sim, int i, float dt)
        {
            int holder = Holder(sim, i);
            if (holder != holders[i])
            {
                holders[i] = holder;
                old[i] = now[i];
                now[i] = Paint(holder);
                seats[i].z = 0;
                Changes++;
            }
            // On the street nobody sees the flood. It waits until the player looks at the map, so a change is never missed.
            if (Blend > .6f) seats[i].z = Mathf.MoveTowards(seats[i].z, 1, dt / floodSeconds);
        }

        private void Show(float blend)
        {
            Blend = blend;
            if (pass.enabled != blend > 0) pass.enabled = blend > 0;
        }
    }
}
