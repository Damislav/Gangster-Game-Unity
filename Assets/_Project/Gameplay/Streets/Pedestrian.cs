using Breakwater;
using Rossi.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Rossi.Gameplay
{
    /// <summary>One dressed civilian with idle, walk, run and a fall. Has no physics puppet, so a crowd stays cheap.</summary>
    internal sealed class Pedestrian
    {
        internal readonly Transform Root;
        private readonly Atelier clothes;
        private readonly Animator animator;
        private readonly PlayableGraph graph;
        private readonly BodyMotion motion;
        private readonly MotionSO set;
        private readonly GunHands arms;
        private const float LongestClothStep = 1 / 45f;     // at high game speed the cloth may lag rather than cost more
        private const float LongestPose = .5f;              // seconds one late pose update may cover
        private readonly int turn;                          // spreads the pose updates of distant people over the frames
        private Vector3 velocity;
        private float owed, yaw;
        private bool manual;

        internal Pedestrian(Transform parent, GameConfigSO charter, int index, Workshop art, Wardrobe wardrobe, int look = -1, bool whilePaused = false)
        {
            Root = new GameObject("Pedestrian " + index).transform;
            Root.SetParent(parent, false);
            turn = index;
            var body = Object.Instantiate(charter.puppet.GetComponentInChildren<Animator>(true).gameObject, Root, false);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            // The clothes are added after the Animator has listed its renderers, so any culling mode would freeze everyone.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Pedestrian");
            graph.SetTimeUpdateMode(whilePaused ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime);
            set = charter.motion;
            motion = new BodyMotion(graph, animator, set, index * .731f);
            arms = body.AddComponent<GunHands>();
            arms.Driver = animator;
            arms.Phase = index * 1.83f;
            clothes = new Atelier(Root, animator, look < 0 ? index % 15 : look, index, charter, art, wardrobe, true);
            graph.Play();
        }

        /// <summary>What the hands do while standing or walking.</summary>
        internal Gesture Act { set => arms.Act = value; }

        /// <summary>How far somebody has been beaten down, from 0 to 1.</summary>
        internal float Worn { set => arms.Worn = value; }

        /// <summary>Go down under a beating or get up again: 0 on the feet, 1 on the knees, 2 on the ground.</summary>
        internal void Sink(float depth)
        {
            if (depth <= .02f) return;
            var times = set.groundTimes;
            motion.Take(Move.Ground, depth < 1 ? Mathf.Lerp(times.x, times.y, depth) : Mathf.Lerp(times.y, times.z, depth - 1));
        }

        /// <summary>Take a blow from this direction.</summary>
        internal void Reel(Vector3 blow) => arms.Reel(blow);

        /// <summary>A woman's skirt needs legs that stay together on the ground.</summary>
        internal bool Skirt { set => arms.Straight = value; }

        /// <summary>Take a seat. The chair height is measured from the floor.</summary>
        internal void Sit(float height) => arms.Seat = height;

        /// <summary>Pose of a fall: knees that give way, limbs on the ground, and arms along the body on a stretcher.</summary>
        internal void Limp(float buckle, float lie, float tidy)
        {
            arms.Buckle = buckle;
            arms.Lie = lie;
            arms.Tidy = tidy;
        }

        /// <summary>Stop or resume the animation. A body that has come to rest keeps its last pose for free.</summary>
        internal bool Still
        {
            set { if (animator.enabled == value) animator.enabled = !value; }
        }

        /// <summary>Forget the last person: standing, calm and dressed.</summary>
        internal void Reset()
        {
            Still = false;
            Limp(0, 0, 0);
            arms.Act = Gesture.Rest;
            arms.Worn = 0;
            velocity = Vector3.zero;
            owed = 0;
            motion.Reset();
        }

        internal void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        /// <summary>Match the steps to the ground that was covered and step the clothing.</summary>
        /// <param name="moved">Metres since the last frame.</param>
        /// <param name="view">Clocks of this frame.</param>
        /// <param name="near">Cloth is simulated only for people close to the camera.</param>
        internal void Animate(Vector3 moved, StreetView view, bool near)
        {
            float dt = view.Step;
            if (dt <= 0) return;
            // The steps follow the ground on the simulation clock. A stroll at 8x is still a stroll, only played faster.
            float heading = Root.eulerAngles.y, sim = view.SimStep;
            var real = sim > 0 ? Vector3.ClampMagnitude(moved / sim, 6) : Vector3.zero;
            velocity = Vector3.Lerp(velocity, real, 1 - Mathf.Exp(-dt * 16));
            motion.Step(Root.InverseTransformDirection(velocity), sim > 0 ? Mathf.Abs(Mathf.DeltaAngle(yaw, heading)) / sim : 0, sim, 0);
            yaw = heading;
            arms.Rest = motion.Rest;
            Pose(view.Rhythm(Root.position), dt);
            if (near) clothes.Step(Mathf.Min(dt, LongestClothStep), velocity);       // cloth is invisible from the map
        }

        // Far away and behind the camera the skeleton is posed every few frames with the time that has passed since.
        private void Pose(int rhythm, float dt)
        {
            if (manual != rhythm > 1)
            {
                manual = rhythm > 1;
                // A graph that was driven by hand does not wake up by itself. Without the restart people glide home with frozen legs.
                graph.Stop();
                graph.SetTimeUpdateMode(manual ? DirectorUpdateMode.Manual : DirectorUpdateMode.GameTime);
                graph.Play();
                owed = 0;
            }
            if (!manual) return;
            owed = Mathf.Min(owed + dt, LongestPose);
            if ((Time.frameCount + turn) % rhythm != 0) return;
            graph.Evaluate(owed);
            owed = 0;
        }
    }
}
