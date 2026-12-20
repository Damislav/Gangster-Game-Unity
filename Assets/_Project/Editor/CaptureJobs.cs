using System.Collections;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Stages a beating, a bomb and a killing in play mode and photographs them, so effects and poses can be checked in a minute.
    /// Writes Library/cap_0.png and onward. It changes the running game, so start a new one afterwards.
    /// </summary>
    public static class CaptureJobs
    {
        private const int Soldier = 4;            // the enforcer
        private const float Patience = 12;          // seconds before a stuck job is given up

        [MenuItem("Rossi/Review/Capture jobs")]
        private static void Begin()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || city.Sim.Jobs == null)
            {
                Debug.LogWarning("Enter play mode in MainCity first.");
                return;
            }
            Application.runInBackground = true;
            city.StartCoroutine(Film(city));
        }

        private static IEnumerator Film(LittleItaly city)
        {
            int shot = 0, sites = city.fronts.Length;
            int tailor = sites, barber = sites + 1, bakery = sites + 2, smuggler = sites + 3;
            for (int i = 0; i < 8; i++) yield return null;
            city.Rate(1);
            city.Select(Soldier, false);
            city.Choose(smuggler);
            yield return Board(city, true);
            yield return Hold(city, new Vector3(0, 0, -20), 75, -26, 1.2f);
            Photo(shot++);
            yield return Hold(city, new Vector3(0, 0, -20), 75, -26, .3f);
            yield return Board(city, false);

            city.Sim.Stores[0].Bombs = 9;
            var view = new Vector3(-5, 0, -26.6f);
            yield return Until(city, JobKind.Bomb, bakery, view, 16, -60, () => city.Sim.Marks[bakery].Bomber >= 0);
            while (city.Sim.Marks[bakery].Bomber >= 0) { city.Frame(view, 16, -60); yield return null; }
            foreach (float pause in new[] { .2f, .8f, 3 })
            {
                yield return Hold(city, view, 16, -60, pause);
                Photo(shot++);
            }
            yield return Hold(city, view, 16, -60, .3f);

            view = new Vector3(6.9f, 0, 26.6f);
            yield return Until(city, JobKind.Kill, barber, view, 6, 50, () => city.Sim.Marks[barber].State == KeeperState.Dead);
            yield return Hold(city, view, 6, 50, .05f);
            Photo(shot++);
            yield return Hold(city, view, 6, 50, 3);
            Photo(shot++);
            yield return Hold(city, view, 6, 50, .3f);

            city.Choose(tailor);
            view = new Vector3(-6.9f, 0, 26.6f);
            Stand(city, city.Sim.Marks[tailor].Door);
            city.GiveJob(JobKind.BeatUp);
            yield return Hold(city, view, 4.5f, -50, 3);
            Photo(shot);
            yield return Hold(city, view, 4.5f, -50, .3f);
            city.Rate(0);
            Debug.Log("Jobs filmed. " + city.Sim.News);
        }

        // Repeats a job until the dice agree.
        private static IEnumerator Until(LittleItaly city, JobKind kind, int mark, Vector3 view, float metres, float heading, System.Func<bool> done)
        {
            city.Choose(mark);
            for (int attempt = 0; attempt < 8 && !done(); attempt++)
            {
                Stand(city, city.Sim.Marks[mark].Door);
                city.GiveJob(kind);
                for (float t = 0; city.Sim.Tasks[Soldier].Active && t < Patience; t += Time.unscaledDeltaTime)
                {
                    city.Frame(view, metres, heading);
                    yield return null;
                }
            }
        }

        private static void Stand(LittleItaly city, Point door)
        {
            ref var actor = ref city.Sim.Crew[Soldier];
            city.Sim.Assign(Soldier, Order.Move, -1, door);
            actor.Location = actor.Goal = door;
            actor.Travelling = false;
            actor.Condition = Condition.Active;
            actor.Health = 100;
            city.Sim.GiveGun(Soldier, true);
        }

        private static IEnumerator Hold(LittleItaly city, Vector3 at, float metres, float heading, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                city.Frame(at, metres, heading);
                yield return null;
            }
        }

        // Opens the board without a simulated key, because Unity drops those while its window is in the background.
        private static IEnumerator Board(LittleItaly city, bool open)
        {
            city.ShowJobs(open);
            yield return null;
        }

        private static void Photo(int index) => ScreenCapture.CaptureScreenshot($"Library/cap_{index}.png");
    }
}
