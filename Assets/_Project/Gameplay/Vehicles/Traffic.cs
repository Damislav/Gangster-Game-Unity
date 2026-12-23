using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Rossi.Gameplay
{
    /// <summary>One straight lane between two edges of the district. Its direction follows from start to end.</summary>
    [Serializable]
    public struct TrafficLane
    {
        [Tooltip("Where cars enter.")] public Vector3 start;
        [Tooltip("Where cars leave.")] public Vector3 end;
        [Tooltip("Ambient cars stay out, but cross traffic still obeys the signals here.")] public bool closed;
    }

    /// <summary>
    /// Ambient cars on the avenues and cross streets. Each car keeps its distance, stops at red lights and sometimes turns right.
    /// The cars are scene objects, so the pool can be edited by hand. State lives in flat arrays, ready for a Burst job.
    /// </summary>
    public sealed class Traffic : MonoBehaviour
    {
        [Header("Streets"), SerializeField, Tooltip("Straight lanes.")] private TrafficLane[] lanes;
        [SerializeField, Tooltip("Cars in the pool.")] private Motor[] cars;
        [SerializeField, Tooltip("District signal plan.")] private TrafficSignals signals;
        [Header("Driving"), SerializeField, Tooltip("Cruising speed in metres per second.")] private float cruise = 8.5f;
        [SerializeField, Tooltip("Pulling away, in metres per second squared.")] private float pull = 2.6f;
        [SerializeField, Tooltip("Braking, in metres per second squared.")] private float brake = 6.5f;
        [SerializeField, Tooltip("Gap kept behind a stopped car in metres.")] private float gap = 1.8f;
        [SerializeField, Tooltip("Chance of a right turn at a crossing."), Range(0, 1)] private float turnChance = .22f;

        private const float StopLine = 8.6f;        // metres from the crossing centre to the stop line
        private const float Corner = 5.2f;          // radius of a right turn
        private const float Look = 22;              // metres a driver watches ahead
        private const float Aside = .6f;            // metres toward the kerb when a truck or siren passes. More would touch the parked cars

        private readonly List<Vector3> convoyAt = new(16), convoyWay = new(16);     // service vehicles of this frame
        private float[] aside;

        private Vector3[] direction;
        private float[] length;
        private int[] lane, turnLane;
        private float[] along, speed, blocked, turnStart, turnDone, turnExit;
        private int active;

        /// <summary>Obstacles of this frame. Filled by the city before cars move.</summary>
        public RoadUsers Users { get; } = new();
        /// <summary>Signal plan shared with pedestrians.</summary>
        public TrafficSignals Signals => signals;

        /// <summary>Assign references from the authoring tool.</summary>
        public void Wire(TrafficLane[] streets, Motor[] pool, TrafficSignals plan)
        {
            lanes = streets; cars = pool; signals = plan;
        }

        // The close camera must not look at the inside of a passing car.
        internal void List(NearVehicles list)
        {
            foreach (var car in cars) list.Add(car.transform);
        }

        private void Awake()
        {
            int n = cars.Length;
            direction = new Vector3[lanes.Length];
            length = new float[lanes.Length];
            for (int i = 0; i < lanes.Length; i++)
            {
                var axis = lanes[i].end - lanes[i].start;
                length[i] = axis.magnitude;
                direction[i] = axis / length[i];
            }
            aside = new float[n];
            lane = new int[n]; turnLane = new int[n];
            along = new float[n]; speed = new float[n]; blocked = new float[n];
            turnStart = new float[n]; turnDone = new float[n]; turnExit = new float[n];
            for (int i = 0; i < n; i++)
            {
                lane[i] = OpenLane(i);
                // Golden ratio spacing spreads the opening traffic without clumps.
                along[i] = Mathf.Repeat(i * .618f, 1) * length[lane[i]];
                speed[i] = cruise * .7f;
                turnLane[i] = -1;
            }
            active = n;
        }

        private int OpenLane(int from)
        {
            for (int k = 0; k < lanes.Length; k++)
                if (!lanes[(from + k) % lanes.Length].closed) return (from + k) % lanes.Length;
            return 0;
        }

        /// <summary>Use a share of the pool.</summary>
        public void SetDensity(float share)
        {
            active = Mathf.RoundToInt(cars.Length * Mathf.Clamp01(share));
            for (int i = 0; i < cars.Length; i++) cars[i].gameObject.SetActive(i < active);
        }

        /// <summary>Report every car as an obstacle.</summary>
        public void Announce()
        {
            for (int i = 0; i < active; i++) Users.Add(cars[i].transform.position, cars[i].Length * .5f);
        }

        /// <summary>Forget the service vehicles of the last frame.</summary>
        internal void ClearConvoy()
        {
            convoyAt.Clear();
            convoyWay.Clear();
        }

        /// <summary>Tell the drivers where a truck, the patrol car or the ambulance is, so they make room for it.</summary>
        internal void Meet(Vector3 position, Vector3 forward)
        {
            convoyAt.Add(position);
            convoyWay.Add(forward);
        }

        /// <summary>Whether an ambient car drives or waits in front of or beside a service vehicle in the same lane.</summary>
        internal bool InFront(Vector3 position, Vector3 forward)
        {
            for (int i = 0; i < active; i++)
            {
                var car = cars[i].transform;
                if (Vector3.Dot(car.forward, forward) < .8f) continue;
                var gap = car.position - position;
                float ahead = Vector3.Dot(gap, forward), right = Vector3.Dot(gap, Vector3.Cross(Vector3.up, forward));
                if (ahead > -6 && ahead < 15 && right > -1.6f && right < 1.8f) return true;
            }
            return false;
        }

        // A service vehicle comes from behind or is passing right now.
        private bool Overtaken(Vector3 here, Vector3 forward)
        {
            for (int k = 0; k < convoyAt.Count; k++)
            {
                if (Vector3.Dot(convoyWay[k], forward) < .8f) continue;
                var gap = here - convoyAt[k];
                float ahead = Vector3.Dot(gap, forward), right = Vector3.Dot(gap, Vector3.Cross(Vector3.up, forward));
                if (ahead > -5.5f && ahead < 17 && right > -1 && right < 3) return true;
            }
            return false;
        }

        /// <summary>Move every car.</summary>
        public void Drive(float dt, bool headlamps)
        {
            if (dt <= 0) return;
            for (int i = 0; i < active; i++)
            {
                cars[i].Lights(headlamps);
                if (turnLane[i] >= 0) Turn(i, dt);
                else Straight(i, dt);
            }
        }

        private void Straight(int i, float dt)
        {
            int road = lane[i];
            var forward = direction[road];
            var here = lanes[road].start + forward * along[i];
            var right = Vector3.Cross(Vector3.up, forward);
            aside[i] = Mathf.MoveTowards(aside[i], Overtaken(here, forward) ? Aside : 0, Mathf.Min(speed[i] * .2f + .05f, .8f) * dt);
            here += right * aside[i];
            float half = cars[i].Length * .5f;
            float room = Users.Gap(here, forward, half, Look) - gap;
            if (blocked[i] > 9) room = Mathf.Max(room, 3);              // creep out of a rare standoff
            room = Mathf.Min(room, SignalRoom(here, forward, half));
            Accelerate(i, room, dt);
            float step = speed[i] * dt;
            along[i] += step;
            blocked[i] = speed[i] < .2f ? blocked[i] + dt : 0;
            if (along[i] >= length[road]) Enter(i, OpenLane(Random.Range(0, lanes.Length)));
            else Place(i, lanes[lane[i]].start + direction[lane[i]] * along[i] + right * aside[i], direction[lane[i]], step, dt);
        }

        // Distance to the stop line when the light is red, or the search distance when the car may go.
        private float SignalRoom(Vector3 here, Vector3 forward, float half)
        {
            bool avenue = Mathf.Abs(forward.z) > .5f;
            if (avenue ? signals.AvenueGreen : signals.StreetGreen) return Look;
            float room = Look;
            for (int k = 0; k < lanes.Length; k++)
            {
                if (Mathf.Abs(Vector3.Dot(direction[k], forward)) > .1f) continue;
                float crossing = Vector3.Dot(RoadCentre(k) - here, forward);
                float line = crossing - StopLine - half;
                if (line > -1 && line < room) room = line;              // past the line the car keeps going
            }
            return Mathf.Max(0, room);
        }

        // Lanes sit 1.8 m right of the road axis. Signals measure from the axis itself.
        private Vector3 RoadCentre(int road) => lanes[road].start - Vector3.Cross(Vector3.up, direction[road]) * LaneOffset;
        private const float LaneOffset = 1.8f;

        private void Accelerate(int i, float room, float dt)
        {
            // Speed from which the car can still stop within the free distance.
            float safe = room <= 0 ? 0 : Mathf.Min(cruise, Mathf.Sqrt(2 * brake * .6f * room));
            speed[i] = Mathf.MoveTowards(speed[i], safe, (safe > speed[i] ? pull : brake * 1.6f) * dt);
            TryTurn(i, room);
        }

        private void TryTurn(int i, float room)
        {
            if (turnLane[i] >= 0 || room < Corner || aside[i] > .05f) return;
            int road = lane[i];
            var right = Vector3.Cross(Vector3.up, direction[road]);
            for (int k = 0; k < lanes.Length; k++)
            {
                if (lanes[k].closed || Vector3.Dot(direction[k], right) < .9f) continue;   // only lanes that leave to the right
                float crossing = Vector3.Dot(lanes[k].start - lanes[road].start, direction[road]);
                float left = crossing - Corner - along[i];
                if (left < 0 || left > .35f) continue;
                // One fixed draw per car and crossing, so the choice does not depend on the frame rate.
                if (Mathf.Repeat((i * 7.13f + k * 3.71f + Mathf.Floor(along[i] * .05f) * 1.37f) * .381f, 1) > turnChance) continue;
                turnLane[i] = k;
                turnStart[i] = along[i];
                turnDone[i] = 0;
                turnExit[i] = Vector3.Dot(lanes[road].start + direction[road] * crossing - lanes[k].start, direction[k]);
                return;
            }
        }

        private void Turn(int i, float dt)
        {
            int road = lane[i], next = turnLane[i];
            var a = lanes[road].start + direction[road] * turnStart[i];
            var b = lanes[next].start + direction[next] * turnExit[i];
            var c = lanes[next].start + direction[next] * (turnExit[i] + Corner);
            float t = turnDone[i];
            var tangent = (2 * (1 - t) * (b - a) + 2 * t * (c - b));
            float room = Users.Gap(Curve(a, b, c, t), tangent.normalized, cars[i].Length * .5f, 9) - gap;
            float target = room < .5f ? 0 : cruise * .42f;
            speed[i] = Mathf.MoveTowards(speed[i], target, brake * dt);
            blocked[i] = speed[i] < .2f ? blocked[i] + dt : 0;
            if (blocked[i] > 9) speed[i] = 1;
            float step = speed[i] * dt;
            turnDone[i] = t += step / Mathf.Max(1, tangent.magnitude);
            if (t >= 1)
            {
                lane[i] = next;
                along[i] = turnExit[i] + Corner;
                turnLane[i] = -1;
                return;
            }
            Place(i, Curve(a, b, c, t), tangent.normalized, step, dt);
        }

        private static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * b + t * t * c;

        private void Enter(int i, int road)
        {
            lane[i] = road;
            along[i] = aside[i] = 0;
            turnLane[i] = -1;
            blocked[i] = 0;
        }

        private void Place(int i, Vector3 position, Vector3 forward, float step, float dt)
        {
            var body = cars[i].transform;
            float steering = Vector3.SignedAngle(body.forward, forward, Vector3.up);
            body.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
            cars[i].Roll(step, Mathf.Clamp(steering * 9, -32, 32), dt);
        }
    }
}
