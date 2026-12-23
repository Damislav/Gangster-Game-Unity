using System;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Street measurements that the people on the pavement need: kerbs, house fronts and walking height.</summary>
    [Serializable]
    internal struct PavementPlan
    {
        [Tooltip("Distance between avenue centres and between cross street centres.")] public Vector2 grid;
        [Tooltip("Sidewalk height in metres.")] public float kerbHeight;
        [Tooltip("Distance from a street centre to the kerb.")] public float kerb;
        [Tooltip("Distance from a street centre to the house fronts.")] public float houseLine;

        /// <summary>Measurements of the MainCity block kit.</summary>
        internal static PavementPlan Default => new() { grid = new Vector2(44, 53.3f), kerbHeight = .135f, kerb = 5.3f, houseLine = 8.15f };

        // Signed distance to the centre of the nearest street that runs across this axis.
        private static float Offset(float value, float pitch) => Mathf.Repeat(value + pitch / 2, pitch) - pitch / 2;

        /// <summary>Whether a point lies on the carriageway.</summary>
        internal bool Roadway(Vector3 p) => Mathf.Min(Mathf.Abs(Offset(p.x, grid.x)), Mathf.Abs(Offset(p.z, grid.y))) < kerb;

        /// <summary>Walking height at a point.</summary>
        internal float Ground(Vector3 p) => Roadway(p) ? .01f : kerbHeight;

        /// <summary>Metres from a point to the closest house front. Negative inside a house.</summary>
        internal float ToWall(Vector3 p) => houseLine - Mathf.Min(Mathf.Abs(Offset(p.x, grid.x)), Mathf.Abs(Offset(p.z, grid.y)));

        /// <summary>Direction from the sidewalk into the nearest house.</summary>
        internal Vector3 Inward(Vector3 p)
        {
            float x = Offset(p.x, grid.x), z = Offset(p.z, grid.y);
            // The street that belongs to a doorstep is the one whose centre is closer.
            return Mathf.Abs(x) < Mathf.Abs(z) ? new Vector3(Mathf.Sign(x), 0, 0) : new Vector3(0, 0, Mathf.Sign(z));
        }

        /// <summary>
        /// Flat direction in which a falling body has room. Starts with the wanted direction and turns away from walls and kerbs,
        /// because a body across a kerb or inside a wall looks broken.
        /// </summary>
        internal Vector3 Headward(Vector3 feet, Vector3 wanted)
        {
            wanted.y = 0;
            wanted = wanted.sqrMagnitude > .001f ? wanted.normalized : Vector3.forward;
            for (int step = 0; step <= 12; step++)
            {
                float turn = (step + 1) / 2 * 15f * (step % 2 == 0 ? 1 : -1);
                var way = Quaternion.Euler(0, turn, 0) * wanted;
                if (Fits(feet, way)) return way;
            }
            // Nothing within ninety degrees. The opposite half circle is the last choice.
            for (int step = 1; step <= 12; step++)
            {
                var way = Quaternion.Euler(0, 180 + (step + 1) / 2 * 15f * (step % 2 == 0 ? 1 : -1), 0) * wanted;
                if (Fits(feet, way)) return way;
            }
            return wanted;
        }

        private bool Fits(Vector3 feet, Vector3 way)
        {
            const float Length = 1.85f, Shoulder = .3f;
            bool road = Roadway(feet);
            for (int i = 1; i <= 3; i++)
            {
                var p = feet + way * (Length * i / 3);
                if (Roadway(p) != road || ToWall(p) < Shoulder) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// What everybody on the pavement shares during one frame: the time between two simulation ticks, the camera and the street plan.
    /// Residents move twenty times per second. This clock turns their steps into continuous walking at every game speed.
    /// </summary>
    internal sealed class StreetView
    {
        internal readonly LittleItaly City;
        internal readonly DistrictSimulation Sim;
        internal PavementPlan Plan = PavementPlan.Default;

        /// <summary>Simulation time of the latest tick, and the slightly older moment that is on screen. In seconds.</summary>
        internal double Stamp, Shown;
        /// <summary>Simulation seconds and animation seconds since the previous frame.</summary>
        internal float SimStep, Step;
        /// <summary>How much faster the simulation runs than the animation. One up to double speed, four at 8x.</summary>
        internal float Haste = 1;
        private Vector3 eye, gaze;
        private int frame = -1;

        internal StreetView(LittleItaly city)
        {
            City = city;
            Sim = city.Sim;
            Stamp = Shown = Sim.Clock.Seconds;
        }

        /// <summary>Read the clocks once per frame, whoever asks first.</summary>
        internal void Advance()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            var clock = Sim.Clock;
            Stamp = clock.Seconds;
            double before = Shown, earliest = Stamp - clock.Step;
            Shown += Time.unscaledDeltaTime * clock.Speed;
            if (Shown < earliest) Shown = earliest;
            if (Shown > Stamp) Shown = Stamp;
            SimStep = Mathf.Max(0, (float)(Shown - before));
            Step = Time.deltaTime;
            Haste = Step > 0 && SimStep > 0 ? Mathf.Clamp(SimStep / Step, 1, 4) : 1;
            var lens = City.lens.transform;
            eye = lens.position;
            gaze = lens.forward;
        }

        /// <summary>
        /// Turn taking in a conversation between a soldier and a civilian: a few seconds each, on the simulation clock,
        /// so both sides agree and a paused game holds the moment.
        /// </summary>
        internal static bool SoldierSpeaks(double seconds, int member) => (long)((seconds + member * 1.7) / 2.6) % 2 == 0;

        /// <summary>Frames between two pose updates. Nobody sees the fingers of a person across the district or behind the camera.</summary>
        internal int Rhythm(Vector3 at)
        {
            var way = at - eye;
            float ahead = Vector3.Dot(way, gaze);
            if (ahead < -3) return 8;
            return way.sqrMagnitude > 70 * 70 ? 3 : way.sqrMagnitude > 45 * 45 ? 2 : 1;
        }
    }
}
