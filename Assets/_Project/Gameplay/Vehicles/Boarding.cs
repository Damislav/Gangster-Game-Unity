using Rossi.Data;
using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>A whole body in or beside a car, in street coordinates. The animator follows these points instead of a clip.</summary>
    internal struct RidePose
    {
        /// <summary>Middle of the body and its direction.</summary>
        internal Vector3 Body;
        internal Quaternion Turn;
        /// <summary>Left before right.</summary>
        internal Vector3 LeftFoot, RightFoot, LeftKnee, RightKnee, LeftHand, RightHand, LeftElbow, RightElbow;
        internal Quaternion Soles;
        /// <summary>What the eyes follow.</summary>
        internal Vector3 Look;
        /// <summary>0 is the walking clip, 1 this pose.</summary>
        internal float Weight;
        /// <summary>How far a gun is raised out of the window, 0 to 1, and what it points at.</summary>
        internal float Aim;
        internal Vector3 Target;
        /// <summary>How far the fingers of each hand close, 0 is a flat hand and 1 a fist.</summary>
        internal float LeftGrip, RightGrip;
        /// <summary>Direction of the fingers and of the back of each hand, and how strictly they are kept.</summary>
        internal Quaternion LeftPalm, RightPalm;
        internal float Palms;
    }

    /// <summary>Reads the key poses of <see cref="BoardingSO"/> as smooth motion. No allocations, no state.</summary>
    internal static class Boarding
    {
        private enum Part { Hips, OuterFoot, InnerFoot }

        /// <summary>Where somebody sits and which side of the car the door is on. All in the space of the chassis.</summary>
        internal struct Place
        {
            internal FamilyCar Car;
            /// <summary>Cushion beside the used door, and the own cushion. They differ only when a vehicle blocks the own door.</summary>
            internal Vector3 Entry, Own;
            /// <summary>1 for the right side of the car, -1 for the left.</summary>
            internal float Side;
            internal int Door;
            internal bool Driver, Rear;
        }

        // ---------------------------------------------------------------- curves
        private static Vector3 Value(in BoardingSO.Key key, Part part) => part switch { Part.Hips => key.hips, Part.OuterFoot => key.outerFoot, _ => key.innerFoot };

        // A tangent that never overshoots: where a foot stands for two keys, it really stands still.
        private static float Tangent(float before, float after) => before * after <= 0 ? 0 : 2 * before * after / (before + after);

        private static float Hermite(float a, float b, float ta, float tb, float u, float span)
        {
            float u2 = u * u, u3 = u2 * u;
            return (2 * u3 - 3 * u2 + 1) * a + (u3 - 2 * u2 + u) * ta * span + (3 * u2 - 2 * u3) * b + (u3 - u2) * tb * span;
        }

        private static float Slope(BoardingSO.Key[] keys, int i, float from, float to) => (to - from) / Mathf.Max(.001f, keys[i + 1].time - keys[i].time);

        private static float Curve(BoardingSO.Key[] keys, int i, float u, float before, float a, float b, float after)
        {
            float middle = Slope(keys, i, a, b);
            float ta = i > 0 ? Tangent(Slope(keys, i - 1, before, a), middle) : 0;
            float tb = i + 2 < keys.Length ? Tangent(middle, Slope(keys, i + 1, b, after)) : 0;
            return Hermite(a, b, ta, tb, u, keys[i + 1].time - keys[i].time);
        }

        private static Vector3 Sample(BoardingSO.Key[] keys, int i, float u, Part part)
        {
            Vector3 o = Value(keys[Mathf.Max(0, i - 1)], part), a = Value(keys[i], part), b = Value(keys[i + 1], part), c = Value(keys[Mathf.Min(keys.Length - 1, i + 2)], part);
            return new Vector3(Curve(keys, i, u, o.x, a.x, b.x, c.x), Curve(keys, i, u, o.y, a.y, b.y, c.y), Curve(keys, i, u, o.z, a.z, b.z, c.z));
        }

        // A foot that travels is lifted. One that stands stays on the ground.
        private static Vector3 Foot(BoardingSO.Key[] keys, int i, float u, Part part)
        {
            var foot = Sample(keys, i, u, part);
            Vector3 a = Value(keys[i], part), b = Value(keys[i + 1], part);
            float way = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            foot.y += .12f * Mathf.Clamp01(way / .35f) * 4 * u * (1 - u);
            return foot;
        }

        // ---------------------------------------------------------------- getting in
        /// <summary>The body at one moment of getting in. 0 stands beside the car, 1 sits.</summary>
        internal static RidePose Enter(BoardingSO book, in Place at, float time)
        {
            var way = at.Door > 1 ? book.rear : book.front;
            var keys = way.keys;
            int i = 0;
            while (i < keys.Length - 2 && time >= keys[i + 1].time) i++;
            float u = Mathf.InverseLerp(keys[i].time, keys[i + 1].time, time), soft = Mathf.SmoothStep(0, 1, u);
            // From the other side somebody slides across the bench while sitting down.
            var seat = Vector3.Lerp(at.Entry, at.Own, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .9f, time)));
            var hips = Sample(keys, i, u, Part.Hips);
            float turn = Mathf.Lerp(keys[i].turn, keys[i + 1].turn, soft);
            var body = Frame(seat, at.Side, hips);
            var rotation = Turned(at.Side, turn, Mathf.Lerp(keys[i].lean, keys[i + 1].lean, soft), Mathf.Lerp(keys[i].duck, keys[i + 1].duck, soft));
            Vector3 outer = Frame(seat, at.Side, Foot(keys, i, u, Part.OuterFoot)), inner = Frame(seat, at.Side, Foot(keys, i, u, Part.InnerFoot));
            Vector3 outerHand = Vector3.Lerp(Hold(book, at, seat, keys[i], true), Hold(book, at, seat, keys[i + 1], true), soft);
            Vector3 innerHand = Vector3.Lerp(Hold(book, at, seat, keys[i], false), Hold(book, at, seat, keys[i + 1], false), soft);
            var pose = Compose(at.Side, body, rotation, Quaternion.Euler(0, -at.Side * turn, 0), outer, inner, outerHand, innerHand);
            float outerGrip = Mathf.Lerp(Closed(keys[i].outerGrip, at.Driver), Closed(keys[i + 1].outerGrip, at.Driver), soft);
            float innerGrip = Mathf.Lerp(Closed(keys[i].innerGrip, at.Driver), Closed(keys[i + 1].innerGrip, at.Driver), soft);
            (pose.LeftGrip, pose.RightGrip) = at.Side > 0 ? (innerGrip, outerGrip) : (outerGrip, innerGrip);
            // Towards the end the pose becomes the sitting one, so nothing jumps when the car drives off.
            float sits = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(keys[keys.Length - 2].time, 1, time));
            if (sits > 0) pose = Mix(pose, Sit(book, at, at.Driver ? book.driver : book.passenger), sits);
            return pose;
        }

        /// <summary>How far the door is open at this moment.</summary>
        internal static float DoorAt(BoardingSO book, int door, float time) => (door > 1 ? book.rear : book.front).door.Evaluate(time);

        /// <summary>Middle of the body at the first key pose: the place beside the car.</summary>
        internal static Vector3 Beside(BoardingSO book, in Place at, out float turn)
        {
            ref var key = ref (at.Door > 1 ? ref book.rear : ref book.front).keys[0];
            turn = -at.Side * key.turn;
            return Frame(at.Entry, at.Side, key.hips);
        }

        // ---------------------------------------------------------------- sitting
        /// <summary>Somebody who sits still.</summary>
        internal static RidePose Sit(BoardingSO book, in Place at, in BoardingSO.Seated seated)
        {
            var seat = at.Own;
            float side = seat.x < 0 ? -1 : 1;
            Vector3 Pair(Vector3 v, float s) => seat + new Vector3(s * v.x, v.y, v.z);
            var pose = Compose(1, seat + seated.hips, Quaternion.Euler(seated.lean, 0, 0), Quaternion.identity,
                Pair(seated.feet, 1), Pair(seated.feet, -1), Pair(seated.hands, 1), Pair(seated.hands, -1));
            pose.LeftKnee = Pair(seated.knees, -1);
            pose.RightKnee = Pair(seated.knees, 1);
            // The arm beside the door stays close to the body, or the elbow would stick through the window.
            if (side > 0) pose.RightElbow.x = Mathf.Min(pose.RightElbow.x, seat.x + .26f);
            else pose.LeftElbow.x = Mathf.Max(pose.LeftElbow.x, seat.x - .26f);
            pose.LeftGrip = pose.RightGrip = Closed(Grip.Rest, at.Driver);
            pose.Palms = 1;
            // Resting hands lie flat on the thighs.
            pose.LeftPalm = Quaternion.Euler(18, 12, 0);
            pose.RightPalm = Quaternion.Euler(18, -12, 0);
            if (!at.Driver) return pose;
            var chassis = at.Car.Chassis;
            var home = Quaternion.Inverse(chassis.rotation);
            pose.LeftHand = chassis.InverseTransformPoint(at.Car.Rim(-book.handsAt, out var left));
            pose.RightHand = chassis.InverseTransformPoint(at.Car.Rim(book.handsAt, out var right));
            (pose.LeftPalm, pose.RightPalm) = (home * left, home * right);
            return pose;
        }

        /// <summary>Lean out of the own window and raise a gun at something. The target is in the space of the chassis.</summary>
        internal static void LeanOut(BoardingSO book, in Place at, float share, Vector3 target, ref RidePose pose)
        {
            if (share <= 0) return;
            float side = at.Own.x < 0 ? -1 : 1;
            var way = target - pose.Body;
            float yaw = Mathf.Clamp(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, side > 0 ? 5 : -110, side > 0 ? 110 : -5) * .75f;
            var turn = Quaternion.AngleAxis(-side * book.tiltOut, Vector3.forward) * Quaternion.Euler(0, yaw, 0);
            // The rear window sits ahead of the rear seat, so whoever sits there moves up to it.
            var reach = at.Rear ? book.leanOutRear : book.leanOut;
            pose.Body += new Vector3(side * reach.x, reach.y, reach.z) * share;
            pose.Turn = Quaternion.Slerp(pose.Turn, turn, share);
            var shoulder = pose.Body + pose.Turn * new Vector3(0, .40f, .04f);
            var axis = (target - shoulder).normalized;
            if (axis.x * side < .1f) axis = new Vector3(side * .4f, axis.y, axis.z).normalized;      // never through the own car
            var line = Quaternion.LookRotation(axis);
            pose.RightHand = Vector3.Lerp(pose.RightHand, shoulder + axis * .50f + line * new Vector3(.05f, 0, 0), share);
            pose.LeftHand = Vector3.Lerp(pose.LeftHand, shoulder + axis * .50f + line * new Vector3(-.04f, -.04f, .03f), share);
            pose.Look = Vector3.Lerp(pose.Look, target, share);
            pose.Aim = share;
            pose.Palms *= 1 - share;
            pose.Target = target;
        }

        // ---------------------------------------------------------------- helpers
        // Key poses count outwards, the car counts to the right.
        private static Vector3 Frame(Vector3 seat, float side, Vector3 key) => new(seat.x + side * key.x, seat.y + key.y, seat.z + key.z);

        private static Quaternion Turned(float side, float turn, float lean, float duck) =>
            Quaternion.AngleAxis(side * duck, Vector3.forward) * Quaternion.Euler(0, -side * turn, 0) * Quaternion.Euler(lean, 0, 0);

        private static float Closed(Grip grip, bool driver) => grip switch { Grip.Handle or Grip.Strap => .8f, Grip.Rest => driver ? .9f : .3f, _ => .25f };

        private static Vector3 Hold(BoardingSO book, in Place at, Vector3 seat, in BoardingSO.Key key, bool outer)
        {
            var chassis = at.Car.Chassis;
            switch (outer ? key.outerGrip : key.innerGrip)
            {
                case Grip.Handle: return chassis.InverseTransformPoint(at.Car.Handle(at.Door));
                case Grip.Strap: return chassis.InverseTransformPoint(at.Car.Strap(at.Door));
                case Grip.Rest:
                    bool right = outer == at.Side > 0;
                    if (at.Driver) return chassis.InverseTransformPoint(at.Car.Rim(right ? book.handsAt : -book.handsAt, out _));
                    var knee = book.passenger.hands;
                    return at.Own + new Vector3(right ? knee.x : -knee.x, knee.y, knee.z);
                default: return Frame(seat, at.Side, outer ? key.outerHand : key.innerHand);
            }
        }

        private static RidePose Compose(float side, Vector3 body, Quaternion turn, Quaternion heading, Vector3 outer, Vector3 inner, Vector3 outerHand, Vector3 innerHand)
        {
            bool right = side > 0;
            var pose = new RidePose
            {
                Body = body, Turn = turn, Soles = heading, Weight = 1,
                LeftPalm = heading, RightPalm = heading,
                RightFoot = right ? outer : inner, LeftFoot = right ? inner : outer,
                RightHand = right ? outerHand : innerHand, LeftHand = right ? innerHand : outerHand,
                Look = body + heading * new Vector3(0, .35f, 3),
                LeftElbow = body + turn * new Vector3(-.32f, .05f, -.12f), RightElbow = body + turn * new Vector3(.32f, .05f, -.12f)
            };
            pose.LeftKnee = Knee(body, pose.LeftFoot, heading, -.12f);
            pose.RightKnee = Knee(body, pose.RightFoot, heading, .12f);
            return pose;
        }

        // Knees bend forward, and upwards once the foot is as high as the seat.
        private static Vector3 Knee(Vector3 body, Vector3 foot, Quaternion heading, float aside) => (body + foot) * .5f + heading * new Vector3(aside, .15f, .6f);

        /// <summary>Blend two poses of the same space.</summary>
        internal static RidePose Mix(in RidePose a, in RidePose b, float share)
        {
            var pose = a;
            pose.Body = Vector3.Lerp(a.Body, b.Body, share);
            pose.Turn = Quaternion.Slerp(a.Turn, b.Turn, share);
            pose.Soles = Quaternion.Slerp(a.Soles, b.Soles, share);
            pose.LeftFoot = Vector3.Lerp(a.LeftFoot, b.LeftFoot, share);
            pose.RightFoot = Vector3.Lerp(a.RightFoot, b.RightFoot, share);
            pose.LeftKnee = Vector3.Lerp(a.LeftKnee, b.LeftKnee, share);
            pose.RightKnee = Vector3.Lerp(a.RightKnee, b.RightKnee, share);
            pose.LeftHand = Vector3.Lerp(a.LeftHand, b.LeftHand, share);
            pose.RightHand = Vector3.Lerp(a.RightHand, b.RightHand, share);
            pose.LeftElbow = Vector3.Lerp(a.LeftElbow, b.LeftElbow, share);
            pose.RightElbow = Vector3.Lerp(a.RightElbow, b.RightElbow, share);
            pose.Look = Vector3.Lerp(a.Look, b.Look, share);
            pose.LeftPalm = Quaternion.Slerp(a.LeftPalm, b.LeftPalm, share);
            pose.RightPalm = Quaternion.Slerp(a.RightPalm, b.RightPalm, share);
            pose.Palms = Mathf.Lerp(a.Palms, b.Palms, share);
            pose.LeftGrip = Mathf.Lerp(a.LeftGrip, b.LeftGrip, share);
            pose.RightGrip = Mathf.Lerp(a.RightGrip, b.RightGrip, share);
            return pose;
        }

        /// <summary>Move a pose from the space of the chassis into the street. Whoever stands outside stands on the ground, also on the pavement.</summary>
        internal static void ToStreet(Transform chassis, ref RidePose pose)
        {
            float rise = LittleItaly.Pavement(chassis.TransformPoint(pose.Body).x, chassis.TransformPoint(pose.Body).z) * Mathf.InverseLerp(.75f, 1.1f, Mathf.Abs(pose.Body.x));
            pose.LeftFoot = Step(chassis, pose.LeftFoot);
            pose.RightFoot = Step(chassis, pose.RightFoot);
            pose.Body = chassis.TransformPoint(pose.Body) + Vector3.up * rise;
            pose.LeftKnee = chassis.TransformPoint(pose.LeftKnee);
            pose.RightKnee = chassis.TransformPoint(pose.RightKnee);
            pose.LeftPalm = chassis.rotation * pose.LeftPalm;
            pose.RightPalm = chassis.rotation * pose.RightPalm;
            pose.LeftHand = chassis.TransformPoint(pose.LeftHand);
            pose.RightHand = chassis.TransformPoint(pose.RightHand);
            pose.LeftElbow = chassis.TransformPoint(pose.LeftElbow);
            pose.RightElbow = chassis.TransformPoint(pose.RightElbow);
            pose.Look = chassis.TransformPoint(pose.Look);
            pose.Target = chassis.TransformPoint(pose.Target);
            pose.Turn = chassis.rotation * pose.Turn;
            pose.Soles = chassis.rotation * pose.Soles;
        }

        private static Vector3 Step(Transform chassis, Vector3 foot)
        {
            var at = chassis.TransformPoint(foot);
            at.y += LittleItaly.Pavement(at.x, at.z) * Mathf.InverseLerp(.38f, .2f, foot.y);
            return at;
        }
    }
}
