using System;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>One vehicle or train on a straight line with an optional timed stop.</summary>
    [Serializable]
    public sealed class RailLine
    {
        [Tooltip("Name shown in the Inspector.")] public string name;
        [Tooltip("Cars from front to back.")] public Transform[] cars;
        [Tooltip("Where the service appears.")] public Vector3 start;
        [Tooltip("Where it leaves.")] public Vector3 end;
        [Tooltip("Metres between car centres.")] public float spacing = 12;
        [Tooltip("Top speed in metres per second.")] public float cruise = 7;
        [Tooltip("Gentle braking and pulling away, in metres per second squared.")] public float ease = 1.1f;
        [Tooltip("Metres from the start to the stop. Negative never stops.")] public float stop = -1;
        [Tooltip("Seconds at the stop.")] public float dwell = 6;
        [Tooltip("Seconds between leaving and the next departure.")] public float interval = 20;
        [Tooltip("Seconds before the first departure.")] public float firstDeparture;
        [Tooltip("Part that spins, such as a propeller.")] public Transform rotor;
        [Tooltip("Cars on the road should wait behind this service.")] public bool onRoad;

        [NonSerialized] internal float Along, Speed, Wait;
        [NonSerialized] internal float Held;
        [NonSerialized] internal bool Served, Away = true;
    }

    /// <summary>Streetcars, elevated trains and mail planes on fixed schedules.</summary>
    public sealed class RailService : MonoBehaviour
    {
        [SerializeField, Tooltip("Scheduled services.")] private RailLine[] lines;

        /// <summary>Raised when a streetcar or train leaves its stop.</summary>
        public event Action<RailLine> Departed;

        /// <summary>Assign services from the authoring tool.</summary>
        public void Wire(RailLine[] services) => lines = services;

        // Trains on the elevated railway. They are left out of the picture together with their deck. The mail plane flies far above it.
        internal System.Collections.Generic.IEnumerable<Transform> Overhead()
        {
            foreach (var line in lines)
                if (!line.onRoad && line.start.y is > 2 and < 12) foreach (var car in line.cars) yield return car;
        }

        // Only services on the road. The elevated trains belong to the overpass.
        internal void List(NearVehicles list)
        {
            foreach (var line in lines)
                if (line.onRoad) foreach (var car in line.cars) list.Add(car);
        }

        private void Awake()
        {
            foreach (var line in lines)
            {
                line.Wait = line.firstDeparture;
                Show(line, false);
            }
        }

        /// <summary>Report road services as obstacles.</summary>
        public void Announce(RoadUsers users)
        {
            road = users;
            foreach (var line in lines)
                if (line.onRoad && !line.Away)
                    foreach (var car in line.cars) users.Add(car.position, line.spacing * .5f);
        }

        private RoadUsers road;                     // everybody on the roadway, one frame old
        private const float Sight = 16, Patience = 8, Gap = 2;      // metres watched, seconds waited, metres kept

        // A streetcar brakes for whoever stands or crosses in front of it, and creeps on when nobody moves.
        private float Clear(RailLine line, float dt)
        {
            if (!line.onRoad || road == null) return float.MaxValue;
            var forward = (line.end - line.start).normalized;
            float room = road.Gap(line.cars[0].position, forward, line.spacing * .5f, Sight) - Gap;
            if (room >= Sight - Gap - .01f) { line.Held = 0; return float.MaxValue; }
            line.Held = line.Speed < .1f ? line.Held + dt : line.Held;
            return line.Held > Patience ? 1.5f : Mathf.Max(0, room);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            foreach (var line in lines) Run(line, dt);
        }

        private void Run(RailLine line, float dt)
        {
            if (line.rotor && !line.Away) line.rotor.Rotate(0, 0, 1900 * dt, Space.Self);
            if (line.Wait > 0)
            {
                line.Wait -= dt;
                if (line.Wait <= 0 && line.Served && !line.Away) Departed?.Invoke(line);
                return;
            }
            if (line.Away)
            {
                line.Away = line.Served = false;
                line.Along = 0;
                line.Speed = line.cruise;
                Show(line, true);
            }
            float length = Vector3.Distance(line.start, line.end);
            bool stopping = line.stop >= 0 && !line.Served;
            float room = stopping ? line.stop - line.Along : float.MaxValue;
            float target = stopping ? Mathf.Min(line.cruise, Mathf.Sqrt(2 * line.ease * Mathf.Max(0, room)) + .05f) : line.cruise;
            float clear = Clear(line, dt);
            if (clear < Sight) target = Mathf.Min(target, Mathf.Sqrt(2 * line.ease * 3 * clear));
            line.Speed = Mathf.MoveTowards(line.Speed, target, line.ease * (target < line.Speed ? 6 : 1) * dt);
            line.Along += line.Speed * dt;
            if (stopping && room < .12f)
            {
                line.Served = true;
                line.Speed = 0;
                line.Wait = line.dwell;
            }
            if (line.Along - line.spacing * line.cars.Length > length)
            {
                line.Away = true;
                line.Wait = line.interval;
                Show(line, false);
                return;
            }
            Place(line);
        }

        private static void Place(RailLine line)
        {
            var axis = (line.end - line.start).normalized;
            var facing = Quaternion.LookRotation(axis);
            for (int i = 0; i < line.cars.Length; i++)
                line.cars[i].SetPositionAndRotation(line.start + axis * (line.Along - i * line.spacing), facing);
        }

        private static void Show(RailLine line, bool visible)
        {
            foreach (var car in line.cars) car.gameObject.SetActive(visible);
        }
    }
}
