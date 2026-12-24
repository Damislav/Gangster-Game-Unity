using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>What a hand holds on to while somebody gets into a car.</summary>
    public enum Grip
    {
        /// <summary>The point written in the key pose.</summary>
        Free,
        /// <summary>The handle outside on the door.</summary>
        Handle,
        /// <summary>The strap inside on the door.</summary>
        Strap,
        /// <summary>The steering wheel for the driver, the own knee for everybody else.</summary>
        Rest
    }

    /// <summary>
    /// Getting into a car as a row of key poses. There is no clip for it, so the body is placed by these points and the arms and legs follow.
    /// All points are measured from the cushion of the seat: x points out of the car to the own door, y up, z to the bonnet.
    /// Left and right seats use the same numbers mirrored. Getting out plays the row backwards.
    /// </summary>
    [CreateAssetMenu(menuName = "Rossi/Boarding poses")]
    public sealed class BoardingSO : ScriptableObject
    {
        /// <summary>One pose of the whole body.</summary>
        [Serializable]
        public struct Key
        {
            [Tooltip("What happens here. Only for you to read.")] public string note;
            [Tooltip("Share of the whole time."), Range(0, 1)] public float time;
            [Tooltip("Middle of the hips.")] public Vector3 hips;
            [Tooltip("Direction of the body: 0 looks to the bonnet, 90 into the car, -90 out of the car.")] public float turn;
            [Tooltip("Degrees the back bends forward. Negative leans back.")] public float lean;
            [Tooltip("Degrees the back bends into the car.")] public float duck;
            [Tooltip("Ankle of the foot next to the door.")] public Vector3 outerFoot;
            [Tooltip("Ankle of the other foot.")] public Vector3 innerFoot;
            [Tooltip("Hand next to the door.")] public Vector3 outerHand;
            [Tooltip("What it holds.")] public Grip outerGrip;
            [Tooltip("The other hand.")] public Vector3 innerHand;
            [Tooltip("What it holds.")] public Grip innerGrip;
        }

        /// <summary>One way into the car.</summary>
        [Serializable]
        public struct Way
        {
            [Tooltip("Key poses in the order of their time. The first one is reached after a short blend from walking.")] public Key[] keys;
            [Tooltip("How far the door is open over the time, 0 to 1.")] public AnimationCurve door;
        }

        /// <summary>Somebody who sits, measured from the cushion like the key poses.</summary>
        [Serializable]
        public struct Seated
        {
            [Tooltip("Middle of the hips.")] public Vector3 hips;
            [Tooltip("Degrees the back bends forward.")] public float lean;
            [Tooltip("Ankles: distance to each side, height and distance ahead.")] public Vector3 feet;
            [Tooltip("Hands on the knees: distance to each side, height and distance ahead.")] public Vector3 hands;
            [Tooltip("Knees: distance to each side, height and distance ahead.")] public Vector3 knees;
        }

        [Header("Ways in"), Tooltip("Front doors. They are hinged behind the seat, so one stands in front of the opening.")] public Way front;
        [Tooltip("Rear doors. They are hinged at the front.")] public Way rear;
        [Tooltip("Degrees the doors swing open.")] public float doorAngle = 76;
        [Tooltip("Share of the time for the blend between walking and the first key pose."), Range(.01f, .3f)] public float blend = .1f;
        [Tooltip("Whoever flees from a burning car does not close the door. The row stops at this share of the time."), Range(0, .6f)] public float hurryStop = .3f;
        [Header("Sitting"), Tooltip("Behind the wheel.")] public Seated driver;
        [Tooltip("Everybody else.")] public Seated passenger;
        [Tooltip("Head down while somebody shoots at the car.")] public Seated ducked;
        [Tooltip("How far a gunman leans out of the window: outwards, up and ahead in metres.")] public Vector3 leanOut = new(.17f, .05f, .10f);
        [Tooltip("The same for the rear seats. Their window sits ahead of the seat.")] public Vector3 leanOutRear = new(.17f, .05f, .68f);
        [Tooltip("Degrees his back tilts out of the window."), Range(0, 60)] public float tiltOut = 24;
        [Tooltip("Hands on the steering wheel in degrees from the top.")] public float handsAt = 62;
        [Tooltip("Turns of the steering wheel for one degree of the front wheels."), Range(1, 20)] public float steeringRatio = 9;
    }
}
