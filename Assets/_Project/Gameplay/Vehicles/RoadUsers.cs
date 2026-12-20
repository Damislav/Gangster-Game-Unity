using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Flat list of everything on the roadway this frame. Drivers look here for the next obstacle,
    /// so freight, streetcars, police and people on foot are all avoided in the same way.
    /// </summary>
    public sealed class RoadUsers
    {
        private const int Capacity = 192;
        private readonly Vector3[] place = new Vector3[Capacity];
        private readonly float[] reach = new float[Capacity];
        private int count;

        /// <summary>Forget last frame.</summary>
        public void Clear() => count = 0;

        /// <summary>Add one obstacle with half its length in metres.</summary>
        public void Add(Vector3 position, float halfLength)
        {
            if (count == Capacity) return;
            place[count] = position;
            reach[count++] = halfLength;
        }

        /// <summary>Free metres ahead of a bumper. Returns the search distance when the lane is clear.</summary>
        public float Gap(Vector3 from, Vector3 forward, float halfLength, float search)
        {
            float best = search;
            for (int i = 0; i < count; i++)
            {
                float dx = place[i].x - from.x, dz = place[i].z - from.z;
                float ahead = dx * forward.x + dz * forward.z;
                if (ahead < .4f || ahead > search + 8) continue;        // itself, behind, or too far
                float side = dx * forward.z - dz * forward.x;
                if (side > 1.75f || side < -1.75f) continue;
                best = Mathf.Min(best, ahead - halfLength - reach[i]);
            }
            return best;
        }
    }
}
