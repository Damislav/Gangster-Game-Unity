using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rossi.Gameplay
{
    /// <summary>
    /// The elevated railway. When its deck stands between the camera and the place the player looks at, the stretch in view is left out
    /// together with its trains, so nobody has to fight behind railway sleepers. Shadows stay, so the light on the street does not jump.
    /// The railway runs along the X axis through the position of this object, and every child is one piece of it.
    /// </summary>
    public sealed class Overpass : MonoBehaviour
    {
        [SerializeField, Tooltip("Lowest and highest point of deck and trains above the street, in metres.")] private Vector2 height = new(4.9f, 10.4f);
        [SerializeField, Tooltip("Half the width of the deck in metres."), Min(.5f)] private float halfWidth = 3.4f;
        [SerializeField, Tooltip("Extra metres round the camera that already count as too close."), Min(0)] private float margin = 1.6f;
        [SerializeField, Tooltip("The deck is only left out while the camera is closer to the street than this. From higher up it is part of the city."), Min(1)] private float closest = 48;
        [SerializeField, Tooltip("Metres left out to each side of the view, and the part of the camera distance added to them.")] private Vector2 stretch = new(12, .8f);
        [SerializeField, Tooltip("Seconds before the deck comes back. Stops flicker while the camera moves."), Min(0)] private float linger = .6f;

        private struct Piece
        {
            public Transform Root;
            public MeshRenderer[] Parts;
            public ShadowCastingMode[] Shadows;
            public bool Hidden;
        }

        private readonly List<Piece> pieces = new(80);
        private float middle, reach, until = -1;    // stretch that is left out, and the moment it may come back

        /// <summary>Remember every piece of the railway and the trains on it. Called once.</summary>
        internal void Prepare(RailService rails)
        {
            foreach (Transform child in transform) Add(child);
            if (rails) foreach (var car in rails.Overhead()) Add(car);
        }

        private void Add(Transform root)
        {
            var parts = root.GetComponentsInChildren<MeshRenderer>(true);
            if (parts.Length > 0) pieces.Add(new Piece { Root = root, Parts = parts, Shadows = System.Array.ConvertAll(parts, part => part.shadowCastingMode) });
        }

        /// <summary>Leave the deck out while it covers the view, and bring it back afterwards.</summary>
        /// <param name="focus">Point on the street the camera looks at.</param>
        /// <param name="eye">Position of the camera.</param>
        /// <param name="street">False on the map and in rooms, where the railway always stays.</param>
        internal void Clear(Vector3 focus, Vector3 eye, bool street)
        {
            float metres = Vector3.Distance(focus, eye);
            if (street && metres < closest && Covers(focus, eye, out float x))
            {
                middle = x;
                reach = stretch.x + stretch.y * metres;
                until = Time.unscaledTime + linger;
            }
            bool open = street && until > Time.unscaledTime;
            for (int i = 0; i < pieces.Count; i++)
            {
                var piece = pieces[i];
                // A piece that is already gone comes back a little later than it went, so the edge of the stretch stays calm.
                bool hide = open && Mathf.Abs(piece.Root.position.x - middle) < (piece.Hidden ? reach + 6 : reach);
                if (hide == piece.Hidden) continue;
                for (int part = 0; part < piece.Parts.Length; part++) piece.Parts[part].shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : piece.Shadows[part];
                piece.Hidden = hide;
                pieces[i] = piece;
            }
        }

        // Whether the line from the camera to the street passes through deck or trains, and where along the railway.
        private bool Covers(Vector3 focus, Vector3 eye, out float x)
        {
            float near = 0, far = 1, side = transform.position.z;
            var way = focus - eye;
            x = 0;
            if (!Cut(eye.y, way.y, height.x - margin, height.y + margin, ref near, ref far) || !Cut(eye.z, way.z, side - halfWidth - margin, side + halfWidth + margin, ref near, ref far)) return false;
            x = eye.x + way.x * near;
            return true;
        }

        // Shorten a line to the part between two limits. False when nothing is left.
        private static bool Cut(float start, float way, float low, float high, ref float near, ref float far)
        {
            if (Mathf.Abs(way) < .0001f) return start > low && start < high;
            float a = (low - start) / way, b = (high - start) / way;
            near = Mathf.Max(near, Mathf.Min(a, b));
            far = Mathf.Min(far, Mathf.Max(a, b));
            return near < far;
        }
    }
}
