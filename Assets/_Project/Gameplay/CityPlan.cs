using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Building outlines for the minimap. The scene authoring tool measures them once.</summary>
    public sealed class CityPlan : MonoBehaviour
    {
        [SerializeField, Tooltip("Building footprints in street metres. X runs east and Y runs north.")] private Rect[] footprints = { };
        [SerializeField, Tooltip("Width of the mapped area in metres.")] private float span = 150;
        [SerializeField, Tooltip("Elevated railway across the map: south edge and north edge.")] private Vector2 railway = new(-56.5f, -50.1f);

        /// <summary>Building footprints in street metres.</summary>
        public Rect[] Footprints => footprints;
        /// <summary>Width of the mapped area in metres.</summary>
        public float Span => span;
        /// <summary>South and north edge of the elevated railway.</summary>
        public Vector2 Railway => railway;

        /// <summary>Store measured outlines from the authoring tool.</summary>
        public void Measure(Rect[] outlines) => footprints = outlines;
    }
}
