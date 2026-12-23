using System;
using UnityEngine;

namespace Rossi.Data
{
    /// <summary>
    /// Every humanoid clip of the street with the numbers the code needs to use it: how much ground a step covers and when a blow lands.
    /// With honest numbers nobody slides over the pavement and every punch meets a face.
    /// </summary>
    [CreateAssetMenu(menuName = "Rossi/Motion set")]
    public sealed class MotionSO : ScriptableObject
    {
        /// <summary>A walking or running clip.</summary>
        [Serializable]
        public struct Stride
        {
            [Tooltip("Looping humanoid clip.")] public AnimationClip clip;
            [Tooltip("Metres per second the planted foot covers when the clip plays at normal speed."), Min(.1f)] public float speed;
            [Tooltip("Share of the loop at which the left foot is furthest ahead. Blended clips step together because of it."), Range(0, 1)] public float leftFoot;
        }

        /// <summary>One blow cut out of a longer clip. Times are seconds inside the clip.</summary>
        [Serializable]
        public struct Blow
        {
            [Tooltip("Humanoid clip that holds the blow.")] public AnimationClip clip;
            [Tooltip("The wind-up begins here."), Min(0)] public float start;
            [Tooltip("The fist, the foot or the bat arrives here."), Min(0)] public float contact;
            [Tooltip("Back in the guard."), Min(0)] public float end;
            [Tooltip("Playback speed."), Min(.1f)] public float rate;
            [Tooltip("Metres between the two people when it lands."), Min(.2f)] public float distance;

            /// <summary>Place inside the clip, from the seconds until the next blow and since the last one. False between two blows.</summary>
            public readonly bool Time(float until, float since, out float at)
            {
                at = contact - until * rate;
                if (at >= start) return true;
                at = contact + since * rate;
                return at <= end;
            }
        }

        [Header("Standing"), Tooltip("Relaxed.")] public AnimationClip idle;
        [Tooltip("Behind cover.")] public AnimationClip crouch;
        [Tooltip("Gun raised.")] public AnimationClip aim;
        [Header("Steps")] public Stride walk;
        [Tooltip("Used above the speeds below.")] public Stride run;
        [Tooltip("Backwards, eyes still on the enemy.")] public Stride back;
        [Tooltip("Sidestep to the left.")] public Stride left;
        [Tooltip("Sidestep to the right.")] public Stride right;
        [Tooltip("Metres per second at which a walk starts to become a run, and at which it is one.")] public Vector2 trot = new(2.1f, 2.9f);
        [Header("Fists"), Tooltip("Straight right hand to the head.")] public Blow cross;
        [Tooltip("Right hook.")] public Blow hook;
        [Header("One-sided beating"), Tooltip("Downward blow at somebody on the knees.")] public Blow low;
        [Tooltip("Kick at somebody on the ground.")] public Blow kick;
        [Tooltip("Swing with the bat.")] public Blow bat;
        [Tooltip("Getting up from the ground. It also plays backwards while somebody goes down.")] public AnimationClip ground;
        [Tooltip("Seconds inside that clip: on the feet, on the knees, on the ground.")] public Vector3 groundTimes = new(1.6f, 1, .3f);
        [Tooltip("Seconds between two blows of a beating."), Min(.3f)] public float beat = .82f;
        [Tooltip("Share of the job after which the victim is on the knees, and on the ground.")] public Vector2 falls = new(.38f, .68f);
    }
}
