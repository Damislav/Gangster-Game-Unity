using UnityEngine;

namespace Rossi.Data
{
    /// <summary>One model of car: what it costs, how it drives, how its body moves on the springs and how it falls apart.</summary>
    [CreateAssetMenu(menuName = "Rossi/Car")]
    public sealed class CarSO : ScriptableObject
    {
        [Tooltip("Name in the interface.")] public string carName;
        [Tooltip("One sentence for the garage."), TextArea] public string description;
        [Tooltip("Car prefab per family in the order Rossi, first rival, second rival. With fewer entries the last one is used for everybody.")] public GameObject[] prefabs;
        [Header("Garage"), Tooltip("Dollars for a new one."), Min(0)] public int price = 450;
        [Tooltip("Places inside. One and two sit in front. Three and four need rear doors."), Range(1, 4)] public int seats = 4;
        [Tooltip("Damage it takes before it catches fire."), Min(1)] public int health = 140;
        [Header("Driving"), Tooltip("Calm top speed in metres per second."), Min(2)] public float speed = 9.5f;
        [Tooltip("Pulling away, in metres per second squared."), Min(.2f)] public float pull = 2.2f;
        [Tooltip("Braking, in metres per second squared."), Min(.2f)] public float brake = 2.8f;
        [Tooltip("Sideways acceleration the driver dares in a corner, in metres per second squared."), Min(.2f)] public float grip = 2.7f;
        [Tooltip("Speed, acceleration and grip are multiplied by this while somebody shoots at the car."), Range(1, 2.5f)] public float flight = 1.5f;
        [Header("Springs"), Tooltip("Degrees the nose rises or dives per metre per second squared."), Range(0, 2)] public float pitch = .75f;
        [Tooltip("Degrees the body leans in a corner per metre per second squared."), Range(0, 2)] public float roll = .85f;
        [Tooltip("Swings per second of the body on its springs."), Range(.5f, 4)] public float bounce = 1.5f;
        [Tooltip("How quickly a swing dies down. One stops it at once."), Range(.05f, 1)] public float damping = .28f;
        [Tooltip("Shaking on the cobbles at full speed, in metres."), Range(0, .03f)] public float cobbles = .006f;
        [Header("Explosion"), Tooltip("Speed of the parts that fly away, in metres per second."), Range(1, 16)] public float burst = 7;
        [Tooltip("Pitch of the engine. A small engine sings higher."), Range(.5f, 2)] public float voice = 1;

        /// <summary>Prefab in the colours of a family.</summary>
        public GameObject For(int family) => prefabs == null || prefabs.Length == 0 ? null : prefabs[Mathf.Clamp(family, 0, prefabs.Length - 1)];
    }
}
