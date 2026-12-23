using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Marks street furniture the close camera may pass through, such as a street lamp. While the lens is inside it, or nearer than
    /// the margin, it is drawn as shadow only. Without this a glowing lamp head sweeps across the whole picture when zooming in.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LensClearance : MonoBehaviour
    {
        [SerializeField, Tooltip("Metres around the object that already count as too close to the lens."), Min(0)]
        private float margin = 1.4f;

        /// <summary>Metres around the object that already count as too close to the lens.</summary>
        public float Margin => margin;
    }
}
