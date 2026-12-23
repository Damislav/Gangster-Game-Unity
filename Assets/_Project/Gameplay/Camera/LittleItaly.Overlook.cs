using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Houses always stay whole, so the street camera has to find a clear view by itself. It leans over the roofs in front of the
    /// street, stays inside the street when it is close, and hops over a block when the player moves across it.
    /// </summary>
    public sealed partial class LittleItaly
    {
        [Header("Clear view"), SerializeField, Tooltip("Height in metres the camera has to pass over. A little above the usual roof.")] private float roofLine = 23;
        [SerializeField, Tooltip("Metres of pavement in front of the near houses that must stay visible.")] private float nearPavement = 2.2f;
        [SerializeField, Tooltip("Steepest street view in degrees."), Range(50, 85)] private float steepest = 72;
        [SerializeField, Tooltip("Below this camera distance the view looks at the middle of the street instead of its edge.")] private float streetRange = 40;

        private const float Middle = 3.2f;          // metres from the street centre the close view may look at
        private const float LeanUp = 9, LeanDown = 2.6f;       // how fast the camera leans over a roof, and how calmly it comes down again
        private float lean, hop;                    // tilt that clears the roofs, and extra metres over a block, both smoothed
        private bool panning;                       // the player is moving the view with the keys right now

        private static bool InBlock(Vector3 at, float margin) => Abs(FromAvenue(at.x)) > Wall + margin && Abs(FromCross(at.z)) > Wall + margin;

        // Metres from a street point to the first house on the way to the camera.
        private static float HouseLine(Vector3 from, Vector3 back, float most)
        {
            const float Step = .5f;
            for (float t = 0; t < most; t += Step)
                if (InBlock(from + back * t, .7f)) return t;
            return most;
        }

        // Smallest tilt that keeps the houses out of the view: the camera stays in front of them, or it looks over their roofs.
        private float ClearTilt(Vector3 at, float metres)
        {
            if (InBlock(at, 0)) return Min(steepest, Asin(Clamp01((roofLine + 3) / metres)) * Rad2Deg);
            float room = HouseLine(at, Quaternion.Euler(0, yaw, 0) * Vector3.back, metres);
            if (room >= metres) return 0;
            room = Max(.5f, room - nearPavement);
            return Min(steepest, Min(Acos(Clamp01(room / metres)), Atan(roofLine / room)) * Rad2Deg);
        }

        // Look at the middle of the street when close. The edge would put the near houses in front of the lens.
        // At eye level this ends, because there the player may want to look at somebody on the pavement.
        private Vector3 Centred(Vector3 at, float weight)
        {
            float pull = weight * InverseLerp(streetRange, streetRange * .65f, distance), x = FromAvenue(at.x), z = FromCross(at.z);
            if (Abs(z) > Abs(x)) at.x += (Clamp(x, -Middle, Middle) - x) * pull;
            else at.z += (Clamp(z, -Middle, Middle) - z) * pull;
            return at;
        }

        // A view that comes to rest on top of a block slides to the nearer street, because there is nothing to see on a roof.
        private void LeaveRoofs(float dt)
        {
            if (panning || distance > streetRange * .75f || !InBlock(destination, -.7f)) return;
            var street = destination;
            StepOut(ref street);
            destination = Vector3.Lerp(destination, street, 1 - Exp(-dt * 5));
        }

        // Lean and hop follow their goals smoothly. Only a camera that would stand inside a house is lifted at once.
        private float Overlook(Vector3 at, float tilt, float dt)
        {
            float need = Max(tilt, ClearTilt(at, distance));
            lean = Lerp(lean, need, 1 - Exp(-dt * (need > lean ? LeanUp : LeanDown)));
            float over = InBlock(at, 0) ? Max(0, (roofLine + 3) / Sin(Max(lean, 20) * Deg2Rad) - distance) : 0;
            hop = Lerp(hop, over, 1 - Exp(-dt * (over > hop ? LeanUp : LeanDown)));
            var back = Quaternion.Euler(lean, yaw, 0) * Vector3.back * (distance + hop);
            var eye = at + back;
            if (InBlock(eye, .2f) && eye.y < roofLine + .5f && !InBlock(at, 0)) lean = need;
            return lean;
        }
    }
}
