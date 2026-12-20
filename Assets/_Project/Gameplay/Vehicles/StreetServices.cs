using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Shows freight trucks, the patrol car and the ambulance. The simulation owns their positions along the avenue.
    /// This view only chooses the lateral lane, the heading, wheel spin and lamps.
    /// </summary>
    public sealed class StreetServices : MonoBehaviour
    {
        [SerializeField, Tooltip("Precinct patrol car.")] private Motor patrol;
        [SerializeField, Tooltip("St. Agnes ambulance.")] private Motor ambulance;
        [Header("Lanes"), SerializeField, Tooltip("Distance from the street centre while driving.")] private float driving = .3f;
        [SerializeField, Tooltip("Distance while passing oncoming traffic.")] private float passing = 1.15f;
        [SerializeField, Tooltip("Distance while loading beside the kerb cars.")] private float loading = 2.35f;
        [SerializeField, Tooltip("Distance of the garage bay of service cars.")] private float garage = 4.3f;
        [SerializeField, Tooltip("Metres along the street between an address and the patrol car or ambulance that serves it. Keeps trucks, police and medics apart.")] private float berth = 6.5f;
        [SerializeField, Tooltip("Largest turn rate in degrees per second.")] private float turnRate = 170;

        private struct Trail
        {
            internal Motor Motor;
            internal Vector3 Velocity, Last;
            internal float Moving, Direction;
            internal bool Placed;
        }

        private const float Memory = .35f;          // seconds a vehicle still counts as moving between simulation ticks
        private Trail[] trails;

        /// <summary>Patrol car on the street.</summary>
        public Transform PatrolCar => patrol.transform;
        /// <summary>Ambulance on the street.</summary>
        public Transform AmbulanceCar => ambulance.transform;

        /// <summary>Assign vehicles from the authoring tool.</summary>
        public void Wire(Motor police, Motor medical)
        {
            patrol = police; ambulance = medical;
        }

        internal void Open(LittleItaly city)
        {
            trails = new Trail[city.vehicles.Length + 2];
            for (int i = 0; i < city.vehicles.Length; i++) trails[i].Motor = city.vehicles[i].GetComponent<Motor>();
            trails[^2].Motor = patrol;
            trails[^1].Motor = ambulance;
        }

        /// <summary>Report service vehicles as obstacles.</summary>
        public void Announce(RoadUsers users)
        {
            foreach (var trail in trails) users.Add(trail.Motor.transform.position, trail.Motor.Length * .5f);
        }

        internal void Draw(DistrictSimulation sim, float dt, bool lamps)
        {
            for (int i = 0; i < sim.Trucks.Length; i++) Follow(i, sim.Trucks[i].Location, loading, dt, lamps);
            if (sim.Emergency == null) return;
            int p = trails.Length - 2, a = trails.Length - 1;
            Follow(p, sim.Patrol.Location, sim.Patrol.State == CallState.Idle ? garage : loading, dt, lamps, sim.Patrol.State == CallState.Idle ? 0 : berth);
            Follow(a, sim.Ambulance.Location, sim.Ambulance.State == CallState.Idle ? garage : loading, dt, lamps, sim.Ambulance.State == CallState.Idle ? 0 : -berth);
            patrol.Emergency(sim.Patrol.State is CallState.Responding or CallState.Working, Time.time);
            ambulance.Emergency(sim.Ambulance.State != CallState.Idle, Time.time + .2f);
        }

        private void Follow(int i, Point at, float rest, float dt, bool lamps, float offset = 0)
        {
            ref var trail = ref trails[i];
            var record = new Vector3(at.X, 0, at.Z);
            float step = record.z - trail.Last.z;
            if (trail.Placed && Mathf.Abs(step) > .0005f)
            {
                trail.Moving = Memory;
                trail.Direction = Mathf.Sign(step);
            }
            else trail.Moving -= dt;
            trail.Last = record;
            bool moving = trail.Moving > 0;
            float side = at.X < 0 ? -1 : 1;
            float lateral = moving ? trail.Direction * (Oncoming(i) ? passing : driving) : side * rest;
            // Calls on the cross street leave Mulberry's lanes, so the car follows its record directly.
            var goal = Mathf.Abs(at.X) > 3 ? record : new Vector3(lateral, 0, at.Z + offset);
            var body = trail.Motor.transform;
            if (!trail.Placed)
            {
                trail.Placed = true;
                body.SetPositionAndRotation(goal, Quaternion.Euler(0, side > 0 ? 0 : 180, 0));
                return;
            }
            trail.Motor.Lights(lamps);
            if (dt <= 0) return;
            var before = body.position;
            body.position = Vector3.SmoothDamp(before, goal, ref trail.Velocity, .28f, 40, dt);
            Steer(ref trail, body, dt);
            trail.Motor.Roll(Vector3.Dot(body.position - before, body.forward), 0, dt);
        }

        // Face the direction of travel, or line up with the kerb once the vehicle is parked.
        private void Steer(ref Trail trail, Transform body, float dt)
        {
            var heading = trail.Velocity;
            heading.y = 0;
            float speed = heading.magnitude;
            var target = speed > .6f ? Quaternion.LookRotation(heading) : Quaternion.Euler(0, body.forward.z >= 0 ? 0 : 180, 0);
            float turn = Mathf.DeltaAngle(body.eulerAngles.y, target.eulerAngles.y);
            body.rotation = Quaternion.RotateTowards(body.rotation, target, turnRate * Mathf.Clamp01(.25f + speed * .4f) * dt);
            trail.Motor.Roll(0, Mathf.Clamp(turn, -30, 30), dt);
        }

        private bool Oncoming(int i)
        {
            float z = trails[i].Last.z;
            for (int k = 0; k < trails.Length; k++)
                if (k != i && trails[k].Moving > 0 && trails[k].Direction != trails[i].Direction && Mathf.Abs(trails[k].Last.z - z) < 12) return true;
            return false;
        }
    }
}
