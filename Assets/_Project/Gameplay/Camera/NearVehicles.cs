using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Leaves out a vehicle or a street lamp while the camera is inside it or right beside it. The shadow stays, so the light on the
    /// street does not jump. Walls push the camera away instead, but doing that for traffic and lamps would jerk the view.
    /// </summary>
    internal sealed class NearVehicles
    {
        private const float Margin = .7f;           // metres around the body that already count as too close
        private const float Near = 12 * 12;         // squared metres. Farther vehicles are skipped without a closer look

        private struct Vehicle
        {
            public Transform Root;
            public Bounds Body;                     // in the space of the root, so it turns with the vehicle
            public MeshRenderer[] Parts;
            public ShadowCastingMode[] Shadows;
            public bool Hidden;
        }

        private readonly List<Vehicle> vehicles = new(160);

        /// <summary>Remember a vehicle or a lamp. Its size is measured once.</summary>
        /// <param name="root">The object; every mesh under it is hidden together.</param>
        /// <param name="margin">Metres around the body that already count as too close.</param>
        internal void Add(Transform root, float margin = Margin)
        {
            if (!root) return;
            var parts = root.GetComponentsInChildren<MeshRenderer>(true);
            if (parts.Length == 0) return;
            var body = new Bounds();
            for (int i = 0; i < parts.Length; i++)
            {
                var local = parts[i].localBounds;
                var place = root.worldToLocalMatrix * parts[i].transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1);
                    var point = place.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, sign));
                    if (i == 0 && corner == 0) body = new Bounds(point, Vector3.zero);
                    else body.Encapsulate(point);
                }
            }
            body.Expand(margin * 2);
            vehicles.Add(new Vehicle { Root = root, Body = body, Parts = parts, Shadows = System.Array.ConvertAll(parts, part => part.shadowCastingMode) });
        }

        /// <summary>Remember every child of a group, such as a row of parked cars.</summary>
        internal void AddGroup(Transform group)
        {
            if (!group) return;
            foreach (Transform vehicle in group) Add(vehicle);
        }

        /// <summary>Whether a remembered object is left out right now, so that the people who sit in it can be left out with it.</summary>
        internal bool Hides(Transform root)
        {
            for (int i = 0; i < vehicles.Count; i++) if (vehicles[i].Root == root) return vehicles[i].Hidden;
            return false;
        }

        /// <summary>Hide what the camera is inside of and bring everything else back.</summary>
        internal void Clear(Vector3 eye)
        {
            for (int i = 0; i < vehicles.Count; i++)
            {
                var vehicle = vehicles[i];
                bool inside = (vehicle.Root.position - eye).sqrMagnitude < Near && vehicle.Body.Contains(vehicle.Root.InverseTransformPoint(eye));
                if (inside == vehicle.Hidden) continue;
                for (int part = 0; part < vehicle.Parts.Length; part++)
                    vehicle.Parts[part].shadowCastingMode = inside ? ShadowCastingMode.ShadowsOnly : vehicle.Shadows[part];
                vehicle.Hidden = inside;
                vehicles[i] = vehicle;
            }
        }
    }
}
