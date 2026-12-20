using UnityEngine;
using UnityEngine.Rendering;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Hides buildings that stand between the camera and the street the player looks at.
    /// Hidden buildings still cast shadows, so the light on the street does not jump.
    /// </summary>
    public sealed class Cutaway : MonoBehaviour
    {
        [SerializeField, Tooltip("Width of the cleared view in metres.")] private float clearance = 2.2f;
        [SerializeField, Tooltip("Height above the street that must stay visible.")] private float eye = 1.6f;
        [SerializeField, Tooltip("Seconds before a building returns.")] private float linger = .2f;

        private struct Hidden
        {
            internal Collider Wall;
            internal Renderer[] Parts;
            internal float Until;
        }

        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly Collider[] around = new Collider[16];
        private readonly Hidden[] hidden = new Hidden[24];
        private int count;

        /// <summary>Clear the line between a street point and the camera.</summary>
        /// <param name="open">False at eye level, where the camera stays in front of the walls instead.</param>
        public void Clear(Vector3 focus, Vector3 camera, bool open = true)
        {
            if (open) Find(focus, camera);
            for (int i = count - 1; i >= 0; i--)
            {
                if (Time.unscaledTime < hidden[i].Until) continue;
                Show(hidden[i].Parts, true);
                hidden[i] = hidden[--count];
            }
        }

        private void Find(Vector3 focus, Vector3 camera)
        {
            var from = focus + Vector3.up * eye;
            var axis = camera - from;
            float distance = axis.magnitude;
            int found = Physics.SphereCastNonAlloc(from, clearance * .5f, axis / distance, hits, distance);
            for (int i = 0; i < found; i++) Hide(hits[i].collider);
            // A cast ignores walls that already contain its start, so check the camera itself as well.
            found = Physics.OverlapSphereNonAlloc(camera, clearance, around);
            for (int i = 0; i < found; i++) Hide(around[i]);
        }

        private void Hide(Collider wall)
        {
            // Only houses have both a collider and detail levels on the same object. Cars and shops are left alone.
            if (!wall.TryGetComponent(out LODGroup house) || wall.bounds.size.y < 6) return;
            for (int i = 0; i < count; i++)
                if (hidden[i].Wall == wall)
                {
                    hidden[i].Until = Time.unscaledTime + linger;
                    return;
                }
            if (count == hidden.Length) return;
            var parts = house.GetComponentsInChildren<Renderer>();      // once per hidden building, not per frame
            hidden[count++] = new Hidden { Wall = wall, Parts = parts, Until = Time.unscaledTime + linger };
            Show(parts, false);
        }

        private static void Show(Renderer[] parts, bool visible)
        {
            foreach (var part in parts) part.shadowCastingMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
        }
    }
}
