using Rossi.Data;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Rossi.Gameplay
{
    /// <summary>A pose that takes over the whole body.</summary>
    internal enum Move { None, Cross, Hook, Low, Kick, Bat, Ground }

    /// <summary>
    /// The clip mixer of one body, shared by soldiers and civilians. Steps are driven by the ground that was really covered:
    /// the loop turns exactly as far as the body moved, so a planted foot stays where it is at every pace and every game speed.
    /// </summary>
    internal sealed class BodyMotion
    {
        private const int Idle = 0, Crouch = 1, Walk = 3, Run = 4, Back = 5, Left = 6, Right = 7, Moves = 7, Count = 14;
        private const float Shuffle = 55;           // degrees per second from which somebody has to lift the feet to turn

        private readonly MotionSO set;
        private readonly AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable[] clips = new AnimationClipPlayable[Count];
        private readonly float[] lengths = new float[Count];
        private readonly MotionSO.Stride[] strides;
        private readonly float[] weight = new float[Count], target = new float[Count];
        private float cycle, gait, act, moment;
        private Move move;

        /// <summary>Share of the relaxed standing pose. The hands only hang down by themselves in it.</summary>
        internal float Rest => weight[Idle];
        /// <summary>Share of the crouch.</summary>
        internal float Low => weight[Crouch];

        /// <summary>Build the mixer and connect it to the body.</summary>
        internal BodyMotion(PlayableGraph graph, Animator animator, MotionSO set, float seed)
        {
            this.set = set;
            strides = new[] { set.walk, set.run, set.back, set.left, set.right };
            mixer = AnimationMixerPlayable.Create(graph, Count);
            var all = new[]
            {
                set.idle, set.crouch, set.aim, set.walk.clip, set.run.clip, set.back.clip, set.left.clip, set.right.clip,
                set.cross.clip, set.hook.clip, set.low.clip, set.kick.clip, set.bat.clip, set.ground
            };
            for (int j = 0; j < Count; j++)
            {
                lengths[j] = all[j].length;
                var clip = clips[j] = AnimationClipPlayable.Create(graph, all[j]);
                clip.SetApplyFootIK(false);
                clip.SetApplyPlayableIK(true);      // the arms hang naturally through hand targets
                clip.SetTime(j < Walk ? seed * 3.7f % lengths[j] : 0);
                if (j >= Walk) clip.SetSpeed(0);    // these are placed by hand every frame
                graph.Connect(clip, 0, mixer, j);
            }
            cycle = Mathf.Repeat(seed * .37f, 1);
            weight[Idle] = 1;
            mixer.SetInputWeight(Idle, 1);
            AnimationPlayableOutput.Create(graph, "Body", animator).SetSourcePlayable(mixer);
        }

        /// <summary>Forget the last person.</summary>
        internal void Reset()
        {
            System.Array.Clear(weight, 0, Count);
            weight[Idle] = 1;
            gait = act = 0;
            move = Move.None;
        }

        /// <summary>Take a pose for this frame. Without a new call the body goes back to standing and walking.</summary>
        internal void Take(Move pose, float seconds)
        {
            move = pose;
            moment = seconds;
        }

        /// <summary>Advance by one frame.</summary>
        /// <param name="local">Real speed over the ground seen from the body, in metres per second: x to the right, z ahead.</param>
        /// <param name="turn">Degrees per second the body turns.</param>
        /// <param name="step">Seconds on the simulation clock.</param>
        /// <param name="stance">0 relaxed, 1 behind cover, 2 with a raised gun.</param>
        internal void Step(Vector3 local, float turn, float step, int stance)
        {
            float speed = new Vector2(local.x, local.z).magnitude;
            float going = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.04f, .45f, speed));
            // Turning on the spot needs small steps too, otherwise the soles rotate on the stone.
            float stepping = going < .3f ? .35f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Shuffle, Shuffle * 3, turn)) : 0;
            gait = Mathf.Lerp(gait, Mathf.Max(going, stepping), 1 - Mathf.Exp(-step * 14));
            System.Array.Clear(target, 0, Count);
            if (move == Move.None)
            {
                Directions(local, speed);
                target[stance] = 1 - gait;
            }
            else
            {
                target[Moves + (int)move] = 1;
                clips[Moves + (int)move].SetTime(moment);
            }
            Blend(1 - Mathf.Exp(-step * (move != Move.None || act > .1f ? 16 : 12)), out float stride);
            // A blend with the standing pose makes shorter steps, so the loop has to turn faster for the same ground.
            float turns = stride > .05f ? speed / stride : 0;
            cycle = Mathf.Repeat(cycle + Mathf.Min(Mathf.Max(turns, stepping * 2.6f), 3) * step, 1);
            for (int j = Walk; j <= Right; j++)
                if (weight[j] > 0) clips[j].SetTime(Mathf.Repeat(cycle + strides[j - Walk].leftFoot, 1) * lengths[j]);
            move = Move.None;
        }

        // Moves the weights to their goals and adds up the ground one loop covers in this mixture.
        private void Blend(float share, out float stride)
        {
            stride = act = 0;
            for (int j = 0; j < Count; j++)
            {
                weight[j] = Mathf.Lerp(weight[j], target[j], share);
                if (weight[j] < .002f) weight[j] = 0;
                mixer.SetInputWeight(j, weight[j]);
                if (j > Moves) act += weight[j];
                else if (j >= Walk) stride += weight[j] * strides[j - Walk].speed * lengths[j];
            }
        }

        private void Directions(Vector3 local, float speed)
        {
            if (speed < .03f) { target[Walk] = gait; return; }
            float ahead = local.z / speed, side = local.x / speed;
            // Straight on is a walk with a bend in it. Only a real sidestep crosses the legs.
            side = Mathf.Sign(side) * Mathf.Clamp01((Mathf.Abs(side) - .35f) / .65f);
            float sum = Mathf.Abs(ahead) + Mathf.Abs(side), run = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(set.trot.x, set.trot.y, speed));
            float front = Mathf.Max(0, ahead) / sum, sides = Mathf.Abs(side) / sum;
            // Nobody sidesteps at a run. Whoever is that fast runs, whatever the hips do.
            front += sides * run;
            sides *= 1 - run;
            target[Walk] = gait * front * (1 - run);
            target[Run] = gait * front * run;
            target[Back] = gait * Mathf.Max(0, -ahead) / sum;
            target[side < 0 ? Left : Right] = gait * sides;
        }
    }
}
