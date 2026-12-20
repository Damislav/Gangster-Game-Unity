using Breakwater;
using Rossi.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Rossi.Gameplay
{
    /// <summary>One dressed civilian with idle, walk and run. Has no physics puppet, so a crowd stays cheap.</summary>
    internal sealed class Pedestrian
    {
        internal readonly Transform Root;
        private readonly Atelier clothes;
        private readonly PlayableGraph graph;
        private readonly AnimationMixerPlayable mixer;
        private readonly GunHands arms;
        private readonly float cadence;
        private readonly float[] weight = { 1, 0, 0 };
        private const float LongestClothStep = 1 / 45f;     // at high game speed the cloth may lag rather than cost more
        private Vector3 velocity;

        internal Pedestrian(Transform parent, GameConfigSO charter, int index, Workshop art, Wardrobe wardrobe, int look = -1, bool whilePaused = false)
        {
            Root = new GameObject("Pedestrian " + index).transform;
            Root.SetParent(parent, false);
            cadence = .93f + index * 7 % 11 * .014f;
            var body = Object.Instantiate(charter.puppet.GetComponentInChildren<Animator>(true).gameObject, Root, false);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            // The clothes are added after the Animator has listed its renderers, so any culling mode would freeze everyone.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Pedestrian");
            graph.SetTimeUpdateMode(whilePaused ? DirectorUpdateMode.UnscaledGameTime : DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, weight.Length);
            for (int j = 0; j < weight.Length; j++)
            {
                var clip = AnimationClipPlayable.Create(graph, charter.motion[j]);
                clip.SetApplyFootIK(false);
                clip.SetApplyPlayableIK(true);          // the arms hang naturally through hand targets
                clip.SetTime(index * .731f + j * .2f);
                graph.Connect(clip, 0, mixer, j);
                mixer.SetInputWeight(j, weight[j]);
            }
            AnimationPlayableOutput.Create(graph, "Body", animator).SetSourcePlayable(mixer);
            arms = body.AddComponent<GunHands>();
            arms.Driver = animator;
            arms.Phase = index * 1.83f;
            clothes = new Atelier(Root, animator, look < 0 ? index % 15 : look, index, charter, art, wardrobe, true);
            graph.Play();
        }

        /// <summary>What the hands do while standing.</summary>
        internal Gesture Act { set => arms.Act = value; }

        /// <summary>Take a seat. The chair height is measured from the floor.</summary>
        internal void Sit(float height) => arms.Seat = height;

        internal void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        /// <summary>Blend the gait to the real ground speed and step the clothing.</summary>
        internal void Animate(Vector3 moved, float dt, bool near)
        {
            velocity = Vector3.Lerp(velocity, Vector3.ClampMagnitude(moved / dt, 5), 1 - Mathf.Exp(-dt * 9));
            float pace = velocity.magnitude;
            float moving = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, .8f, pace)), running = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.9f, 3.1f, pace));
            float blend = 1 - Mathf.Exp(-dt * 8);
            Mix(0, 1 - moving, blend);
            Mix(1, moving * (1 - running), blend);
            Mix(2, moving * running, blend);
            arms.Rest = weight[0];
            mixer.GetInput(1).SetSpeed(Mathf.Clamp(pace / 1.65f, .6f, 1.35f) * cadence);
            mixer.GetInput(2).SetSpeed(Mathf.Clamp(pace / 3.95f, .72f, 1.3f) * cadence);
            if (near) clothes.Step(Mathf.Min(dt, LongestClothStep), velocity);       // cloth is invisible from the map
        }

        private void Mix(int input, float target, float blend)
        {
            weight[input] = Mathf.Lerp(weight[input], target, blend);
            mixer.SetInputWeight(input, weight[input]);
        }
    }
}
