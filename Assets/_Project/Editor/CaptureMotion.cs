using System.Collections;
using System.Collections.Generic;
using System.Text;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Checks the bodies on the street in play mode: how far planted feet slide, what a beating looks like and how two men box.
    /// The films change the running game, so start a new one afterwards. Pictures go to Library/cap_N.png.
    /// </summary>
    public static class CaptureMotion
    {
        private const int Bins = 8;
        private const float Planted = .06f;           // toe height in metres that still counts as standing on the ground
        private static readonly float[] limits = { .05f, .4f, 1, 1.6f, 2.4f, 3.2f, 4 };
        private static int shot;

        private static LittleItaly City()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (EditorApplication.isPlaying && city && city.Sim?.Jobs != null)
            {
                Application.runInBackground = true;
                shot = 0;
                return city;
            }
            Debug.LogWarning("Enter play mode in MainCity first.");
            return null;
        }

        // ---------------------------------------------------------------- sliding feet
        /// <summary>Send the crew up the avenue and log how fast the lower foot of everybody near the camera moves over the ground.</summary>
        [MenuItem("Rossi/Review/Measure steps")]
        private static void Steps()
        {
            var city = City();
            if (city) city.StartCoroutine(Measure(city));
        }

        private sealed class Walker
        {
            internal Animator Body;
            internal Transform[] Feet;
            internal readonly Vector3[] Was = new Vector3[2];
            internal Vector3 Place;
            internal bool Crew;
        }

        private static IEnumerator Measure(LittleItaly city)
        {
            var people = new List<Walker>();
            foreach (var body in Object.FindObjectsByType<Animator>())
                if (body.isHuman)
                    people.Add(new Walker { Body = body, Crew = !body.transform.parent.name.StartsWith("Pedestrian"),
                        Feet = new[] { body.GetBoneTransform(HumanBodyBones.LeftToes), body.GetBoneTransform(HumanBodyBones.RightToes) } });
            foreach (int rate in new[] { 1, 8 })
            {
                city.Rate(rate);
                for (int m = 0; m < city.Sim.PlayerCount; m++) city.Select(m, m > 0);
                city.Choose(city.Sim.Crew[0].Location.Z < 0 ? 2 : 0);
                city.Issue(Order.Guard);
                var slide = new List<float>[2, Bins];
                var pace = new float[2, Bins];
                for (int f = 0; f < 420; f++)
                {
                    yield return new WaitForEndOfFrame();
                    if (f == 60) ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
                    city.Frame(new Vector3(0, 0, city.models[0].position.z), 24, -30);
                    float time = city.View.SimStep;
                    if (time > 0) foreach (var walker in people) Note(city, walker, time, f > 15, slide, pace);
                }
                Report(rate, slide, pace);
            }
            Debug.Log("Steps measured.");
        }

        private static void Note(LittleItaly city, Walker walker, float time, bool count, List<float>[,] slide, float[,] pace)
        {
            if (!walker.Body || !walker.Body.isActiveAndEnabled || !walker.Feet[0]) return;
            var place = walker.Body.transform.position;
            float speed = Flat(place - walker.Place) / time;
            // Only a foot on the stone counts. A runner has moments with both feet in the air, and a swinging foot is no slide.
            float slip = -1;
            for (int i = 0; i < 2; i++)
                if (walker.Feet[i].position.y - place.y < Planted) slip = Mathf.Max(slip, Flat(walker.Feet[i].position - walker.Was[i]) / time);
            var way = place - city.lens.transform.position;
            if (count && slip >= 0 && way.magnitude < 42 && Vector3.Dot(way, city.lens.transform.forward) > 0 && speed < 8 && slip < 12)
            {
                int bin = 0, kind = walker.Crew ? 0 : 1;
                while (bin < limits.Length && speed > limits[bin]) bin++;
                (slide[kind, bin] ??= new List<float>()).Add(slip);
                pace[kind, bin] += speed;
            }
            for (int i = 0; i < 2; i++) walker.Was[i] = walker.Feet[i].position;
            walker.Place = place;
        }

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        private static void Report(int rate, List<float>[,] slide, float[,] pace)
        {
            var text = new StringBuilder("Steps at " + rate + "x, metres per second (pace, middle slide of the planted foot, samples)\n");
            for (int kind = 0; kind < 2; kind++)
                for (int bin = 0; bin < Bins; bin++)
                {
                    var list = slide[kind, bin];
                    if (list == null) continue;
                    list.Sort();
                    text.AppendLine($"STEP {(kind == 0 ? "soldier " : "civilian")} {pace[kind, bin] / list.Count:F2}  {list[list.Count / 2]:F2}  {list.Count}");
                }
            Debug.Log(text.ToString());
        }

        // ---------------------------------------------------------------- beatings
        /// <summary>Film a beating, broken knees and a fist fight, twelve pictures each.</summary>
        [MenuItem("Rossi/Review/Capture fists")]
        private static void Fists()
        {
            var city = City();
            if (city) city.StartCoroutine(Film(city));
        }

        private static IEnumerator Film(LittleItaly city)
        {
            city.Rate(1);
            yield return Beating(city, JobKind.BeatUp, 0);
            yield return Beating(city, JobKind.BreakKnees, 1);
            yield return Boxing(city);
            Debug.Log("Fists filmed: " + shot + " pictures.");
        }

        private static IEnumerator Beating(LittleItaly city, JobKind kind, int member)
        {
            var sim = city.Sim;
            int victim = Closest(city, member);
            if (victim < 0) { Debug.LogWarning("Capture fists: nobody to beat up in the street."); yield break; }
            var order = sim.StartJobOnResident(member, kind, victim);
            if (order != Obstacle.None) { Debug.LogWarning("Capture fists: " + kind + " refused, " + order); yield break; }
            for (float t = 0; t < 14 && sim.Tasks[member].Started <= 0; t += Time.unscaledDeltaTime)
            {
                Look(city, member);
                yield return null;
            }
            if (sim.Tasks[member].Started <= 0) { Debug.LogWarning("Capture fists: " + kind + " never started."); yield break; }
            float whole = (float)((sim.Tasks[member].Ends - sim.Tasks[member].Started) * sim.Clock.Step);
            yield return Series(city, member, 12, (whole + 1.6f) / 12);
        }

        private static IEnumerator Boxing(LittleItaly city)
        {
            var sim = city.Sim;
            int us = 2, them = -1;
            float best = float.MaxValue;
            // The nearest unarmed rival, so the walk there does not eat the whole film.
            for (int i = sim.PlayerCount; i < sim.Crew.Length; i++)
            {
                float metres = sim.Crew[i].Location.Distance(sim.Crew[us].Location);
                if (sim.Crew[i].Condition == Condition.Active && !sim.Armed(i) && metres < best) { best = metres; them = i; }
            }
            var order = them < 0 ? Obstacle.Unavailable : sim.StartJobOn(us, JobKind.BeatUp, them);
            if (order != Obstacle.None) { Debug.LogWarning("Capture fists: no fist fight, " + order); yield break; }
            city.Rate(4);
            for (float t = 0; t < 30 && sim.Fighters[us].Punches == 0 && sim.Tasks[us].Active; t += Time.unscaledDeltaTime)
            {
                Look(city, us, true);
                yield return null;
            }
            city.Rate(1);
            if (sim.Fighters[us].Punches == 0)
            {
                Debug.LogWarning($"Capture fists: no punch thrown. Rival {them} was {best:F0} m away, job active {sim.Tasks[us].Active}, " +
                                 $"foe {sim.Foe(us)}, now {sim.Crew[us].Location.Distance(sim.Crew[them].Location):F1} m apart.");
                yield break;
            }
            Debug.Log($"Capture fists: first punch, {sim.Crew[us].Location.Distance(sim.Crew[them].Location):F2} m apart in the simulation, " +
                      $"{Vector3.Distance(city.models[us].position, city.models[them].position):F2} m apart on the street, rival body shown {city.models[them].gameObject.activeInHierarchy}.");
            yield return Series(city, us, 12, .24f, true);
        }

        private static IEnumerator Series(LittleItaly city, int member, int count, float pause, bool along = false)
        {
            for (int i = 0; i < count; i++)
            {
                ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
                for (float t = 0; t < pause; t += Time.unscaledDeltaTime)
                {
                    Look(city, member, along);
                    yield return null;
                }
            }
        }

        // Close enough to judge hands and feet. Along the pavement, parked cars stay to one side instead of between camera and fight.
        private static void Look(LittleItaly city, int member, bool along = false)
        {
            var body = city.models[member];
            var at = body.position + body.forward * .5f;
            float yaw = body.position.x < 0 ? -50 : 50;
            if (along) yaw = Mathf.Abs(Mathf.Repeat(body.position.x + 22, 44) - 22) < 12 ? 15 : 105;   // avenues every 44 m run north
            city.Frame(new Vector3(at.x, 0, at.z), 7, yaw);
        }

        private static int Closest(LittleItaly city, int member)
        {
            int pick = -1;
            float best = float.MaxValue;
            var people = city.Sim.Residents;
            for (int r = 0; r < people.Length; r++)
            {
                if (people[r].Place != Whereabouts.Street || people[r].Life != Life.Well) continue;
                float metres = people[r].Location.Distance(city.Sim.Crew[member].Location);
                if (metres < best) { best = metres; pick = r; }
            }
            return pick;
        }
    }
}
