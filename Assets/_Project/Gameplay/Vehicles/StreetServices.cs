using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>
    /// Shows freight trucks, the patrol car and the ambulance. The simulation drives them on the street grid: lanes, corners,
    /// lights and stops. This view only smooths the pose between two simulation ticks, turns and rolls the wheels and works the lamps.
    /// </summary>
    public sealed class StreetServices : MonoBehaviour
    {
        [SerializeField, Tooltip("Precinct patrol car.")] private Motor patrol;
        [SerializeField, Tooltip("St. Agnes ambulance.")] private Motor ambulance;
        [Header("Street grid"), SerializeField, Tooltip("Off for the first prototype street, which has no cross streets. Then vehicles use the old straight line.")]
        private bool streetGrid = true;
        [SerializeField, Tooltip("Grid, lanes, corner radii, braking and the traffic light plan. Distances in metres, times in seconds.")]
        private StreetPlan plan = new StreetPlan();
        [SerializeField, Tooltip("When a passer-by calls the ambulance, and how fast the stretcher bearers walk.")]
        private MedicRules medics = new MedicRules();
        [Header("Look"), SerializeField, Tooltip("Distance between front and rear axle in metres, for the steering angle of the front wheels."), Min(1)]
        private float wheelbase = 3;
        [SerializeField, Tooltip("Largest steering angle of the front wheels in degrees."), Range(10, 45)] private float steeringLimit = 32;
        [SerializeField, Tooltip("Metres a service vehicle moves toward the middle of the street to pass an ambient car."), Range(0, 1.6f)] private float passing = 1.35f;
        [Header("Prototype street"), SerializeField, Tooltip("Distance from the street centre while driving.")] private float driving = .3f;
        [SerializeField, Tooltip("Distance while loading beside the kerb cars.")] private float loading = 2.35f;
        [SerializeField, Tooltip("Distance of the garage bay of service cars.")] private float garage = 4.3f;

        private Motor[] motors;
        private Vector3[] shownAt;
        private float[] shownYaw;
        private bool[] placed;
        private float[] shift;                      // metres left of the simulated lane while passing an ambient car
        private Traffic traffic;
        private DistrictSimulation sim;
        private long seenTick;
        private float phase;                        // share of the next tick already passed, 0 to 1

        /// <summary>Patrol car on the street.</summary>
        public Transform PatrolCar => patrol.transform;
        /// <summary>Ambulance on the street.</summary>
        public Transform AmbulanceCar => ambulance.transform;

        /// <summary>Assign vehicles from the authoring tool.</summary>
        public void Wire(Motor police, Motor medical)
        {
            patrol = police; ambulance = medical;
        }

        // Called from the city's Start, before the first simulation tick, so the street grid can still be opened.
        internal void Open(LittleItaly city)
        {
            sim = city.Sim;
            int trucks = city.vehicles.Length;
            motors = new Motor[trucks + 2];
            for (int i = 0; i < trucks; i++) motors[i] = city.vehicles[i].GetComponent<Motor>();
            motors[trucks] = patrol;
            motors[trucks + 1] = ambulance;
            shownAt = new Vector3[motors.Length];
            shownYaw = new float[motors.Length];
            placed = new bool[motors.Length];
            shift = new float[motors.Length];
            traffic = city.traffic;
            sim.Care = medics;
            medics.Validate();
            if (streetGrid && sim.Streets == null && sim.Clock.Ticks == 0 && trucks == sim.Trucks.Length) sim.EnableStreets(plan);
            if (city.traffic && city.traffic.Signals) city.traffic.Signals.Follow(sim);
            seenTick = sim.Clock.Ticks;
        }

        /// <summary>
        /// Report service vehicles as obstacles, so ambient cars stop behind them, and claim the road in front of them,
        /// so nobody drives into their side on a crossing.
        /// </summary>
        public void Announce(RoadUsers users)
        {
            if (traffic) traffic.ClearConvoy();
            for (int i = 0; i < motors.Length; i++)
            {
                if (!motors[i]) continue;
                var body = motors[i].transform;
                users.Add(body.position, motors[i].Length * .5f);
                if (sim.Motions == null || sim.Motions[i].Speed < 1.5f) continue;
                if (traffic) traffic.Meet(body.position, body.forward);
                float reach = sim.Motions[i].Siren ? 16 : 9;
                for (float ahead = 4; ahead <= reach; ahead += 4) users.Claim(body.position + body.forward * ahead, body.forward, 1.2f);
            }
        }

        internal void Draw(DistrictSimulation simulation, float dt, bool lamps)
        {
            sim = simulation;
            Interpolate();
            for (int i = 0; i < motors.Length; i++)
            {
                if (!motors[i]) continue;
                if (sim.Motions != null) Follow(i, dt);
                else Shuttle(i, dt);
                motors[i].Lights(lamps);
            }
            if (sim.Emergency == null) return;
            patrol.Emergency(sim.Patrol.State is CallState.Responding or CallState.Working, Time.time);
            ambulance.Emergency(sim.Ambulance.State != CallState.Idle, Time.time + .2f, true);
        }

        // How far the simulation is between its last tick and the next one. The city advances the simulation with real time
        // times the game speed, so the same sum here tells the share of the coming tick without reading the clock's private credit.
        private void Interpolate()
        {
            long ticks = sim.Clock.Ticks;
            phase += Time.unscaledDeltaTime * sim.Clock.Speed / sim.Clock.Step;
            if (ticks != seenTick) phase -= ticks - seenTick;
            seenTick = ticks;
            phase = Mathf.Clamp01(phase);
        }

        // Street grid: the pose is the simulation's, eased between the last two ticks. Heading always follows the path.
        private void Follow(int i, float dt)
        {
            var motion = sim.Motions[i];
            var from = new Vector3(motion.LastLocation.X, 0, motion.LastLocation.Z);
            var to = new Vector3(motion.Location.X, 0, motion.Location.Z);
            var position = Vector3.Lerp(from, to, phase);
            float yawFrom = Mathf.Atan2(motion.LastFacing.X, motion.LastFacing.Z) * Mathf.Rad2Deg;
            float yawTo = Mathf.Atan2(motion.Facing.X, motion.Facing.Z) * Mathf.Rad2Deg;
            float yaw = Mathf.LerpAngle(yawFrom, yawTo, phase);
            var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float slope = Pass(i, position, forward, Vector3.Distance(from, to) / sim.Clock.Step * dt);
            Place(i, position - Vector3.Cross(Vector3.up, forward) * shift[i], yaw - slope, dt);
        }

        // The simulation knows nothing about ambient cars. When one is in the way, the vehicle passes it near the middle
        // of the street, while the other driver keeps to the kerb. Returns the angle of the lane change in degrees.
        private float Pass(int i, Vector3 position, Vector3 forward, float metres)
        {
            float wanted = traffic && traffic.InFront(position, forward) ? passing : 0;
            float before = shift[i];
            shift[i] = Mathf.MoveTowards(before, wanted, metres * .22f);
            return metres > .001f ? Mathf.Atan((shift[i] - before) / metres) * Mathf.Rad2Deg : 0;
        }

        private void Place(int i, Vector3 position, float yaw, float dt)
        {
            var body = motors[i].transform;
            if (!placed[i])
            {
                placed[i] = true;
                shownAt[i] = position;
                shownYaw[i] = yaw;
                body.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
                return;
            }
            var step = position - shownAt[i];
            float metres = Vector3.Dot(step, Quaternion.Euler(0, yaw, 0) * Vector3.forward);
            float turned = Mathf.DeltaAngle(shownYaw[i], yaw);
            shownAt[i] = position;
            shownYaw[i] = yaw;
            body.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            // Front wheels point along the curve: the angle that turns the car by this much over this distance.
            float steering = Mathf.Abs(metres) > .002f ? Mathf.Atan(wheelbase * turned * Mathf.Deg2Rad / metres) * Mathf.Rad2Deg : 0;
            motors[i].Roll(metres, Mathf.Clamp(steering, -steeringLimit, steeringLimit), dt);
        }

        // ---------------------------------------------------------------- prototype street
        // Without a grid the simulation moves vehicles in a straight line along the avenue; the view keeps them in a lane.
        private void Shuttle(int i, float dt)
        {
            int trucks = sim.Trucks.Length;
            if (i >= trucks && sim.Emergency == null) return;
            var car = i == trucks ? sim.Patrol : sim.Ambulance;
            Point at = i < trucks ? sim.Trucks[i].Location : car.Location;
            bool home = i >= trucks && car.State == CallState.Idle;
            float previous = shownAt[i].z;
            float heading = placed[i] && Mathf.Abs(at.Z - previous) > .0005f ? Mathf.Sign(at.Z - previous) : Mathf.Approximately(shownYaw[i], 180) ? -1 : 1;
            float side = at.X < 0 ? -1 : 1;
            float lateral = home ? side * garage : Mathf.Abs(at.X) > 3 ? at.X : heading * (placed[i] && Mathf.Abs(at.Z - previous) > .0005f ? driving : loading);
            var position = Mathf.Abs(at.X) > 3 && !home ? new Vector3(at.X, 0, at.Z) : new Vector3(lateral, 0, at.Z);
            Place(i, placed[i] ? Vector3.Lerp(shownAt[i], position, 1 - Mathf.Exp(-dt * 6)) : position, heading > 0 ? 0 : 180, dt);
        }
    }
}
