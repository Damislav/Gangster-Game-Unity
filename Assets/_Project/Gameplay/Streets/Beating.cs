using MafiaSim.Core;
using Rossi.Data;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>How far down the victim of a beating is.</summary>
    internal enum Fallen { Standing, Kneeling, Ground }

    /// <summary>
    /// One moment of a beating nobody answers: fists while the victim still stands, blows from above once he is on his knees, kicks at the end.
    /// Both bodies read the same moment from the clock of the job, so every fist meets a face at any game speed.
    /// </summary>
    internal readonly struct Beating
    {
        private const float First = .6f;            // seconds before the first blow lands
        private const float Heavy = 1.55f;          // a bat needs more time than a fist

        /// <summary>Where the blows so far have put the victim.</summary>
        internal readonly Fallen Stage;
        /// <summary>Number of blows that have landed.</summary>
        internal readonly int Landed;
        /// <summary>Whether the attacker holds a bat.</summary>
        internal readonly bool Bat;
        private readonly Fallen aim;                // where the present blow is aimed
        private readonly int number;
        private readonly float until, since;

        private Beating(MotionSO set, bool bat, bool wall, float past, float whole)
        {
            Bat = bat;
            float beat = set.beat * (bat ? Heavy : 1);
            Landed = past < First ? 0 : 1 + (int)((past - First) / beat);
            float next = First + Landed * beat;
            until = next - past;
            since = Landed == 0 ? 100 : beat - until;
            // The follow-through still belongs to the last blow, the wind-up to the next one.
            number = since < until ? Landed - 1 : Landed;
            Stage = At(set, bat, wall, next / whole, Landed);
            aim = At(set, bat, wall, (First + number * beat) / whole, number);
        }

        private static Fallen At(MotionSO set, bool bat, bool wall, float share, int blows)
        {
            if (wall || blows == 0) return Fallen.Standing;
            if (share >= set.falls.y) return Fallen.Ground;
            return bat || share >= set.falls.x ? Fallen.Kneeling : Fallen.Standing;     // the bat takes the legs away at once
        }

        /// <summary>Whether a job is done with fists, feet or a bat right now.</summary>
        internal static bool Of(DistrictSimulation sim, MotionSO set, int member, double shown, out Beating moment)
        {
            moment = default;
            if (sim.Jobs == null || sim.Foe(member) >= 0) return false;
            ref var task = ref sim.Tasks[member];
            if (!task.Active || task.Started <= 0) return false;
            bool victim = task.Kind is JobKind.BeatUp or JobKind.BreakKnees && task.Aim != Aim.Person;
            bool wall = task.Kind is JobKind.Vandalize or JobKind.Torture || task.Kind == JobKind.Kill && !sim.Armed(member);
            if (!victim && !wall) return false;
            double step = sim.Clock.Step;
            float past = Mathf.Max(0, (float)(shown - task.Started * step)), whole = Mathf.Max(1, (float)((task.Ends - task.Started) * step));
            moment = new Beating(set, task.Kind == JobKind.BreakKnees, wall, past, whole);
            return true;
        }

        /// <summary>The blow of the attacker at this moment, and the place inside its clip.</summary>
        internal MotionSO.Blow Blow(MotionSO set, out Move move, out float at)
        {
            var blow = Pick(set, out move);
            if (!blow.Time(until, since, out at)) at = blow.start;
            return blow;
        }

        private MotionSO.Blow Pick(MotionSO set, out Move move)
        {
            if (Bat) { move = Move.Bat; return set.bat; }
            if (aim == Fallen.Ground) { move = Move.Kick; return set.kick; }
            if (aim == Fallen.Kneeling) { move = Move.Low; return set.low; }
            if (Hook(number)) { move = Move.Hook; return set.hook; }
            move = Move.Cross;
            return set.cross;
        }

        /// <summary>Whether a blow of the series is a hook, which turns the head to the side.</summary>
        internal static bool Hook(int number) => number % 3 == 1;
    }
}
