using System.Collections;
using System.Linq;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs one soldier from eye level up to the rooftops, prints the real size of people and cars,
    /// and measures the frame time at 8x speed. Use it after changing models or the camera.
    /// Writes Library/cap_0.png and onward.
    /// </summary>
    public static class CaptureScale
    {
        private const int Frames = 150;             // frames per speed measurement

        [MenuItem("Rossi/Review/Capture scale")]
        private static void Begin()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city)
            {
                Debug.LogWarning("Enter play mode in MainCity first.");
                return;
            }
            Application.runInBackground = true;
            city.StartCoroutine(Film(city));
        }

        private static IEnumerator Film(LittleItaly city)
        {
            city.Rate(1);
            city.Select(0, false);
            for (float t = 0; t < 2; t += Time.unscaledDeltaTime) yield return null;
            Measure();
            int shot = 0;
            foreach (float metres in new[] { 3.2f, 6, 12, 22, 45, 90 })
            {
                for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime)
                {
                    var at = city.Sim.Crew[0].Location;
                    city.Frame(new Vector3(at.X, 0, at.Z), metres, -40);
                    yield return null;
                }
                ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
                for (float t = 0; t < .3f; t += Time.unscaledDeltaTime) yield return null;
            }
            city.Rate(8);
            foreach (float metres in new[] { 6f, 45f })
            {
                var times = new float[Frames];
                for (int i = 0; i < Frames; i++)
                {
                    city.Frame(new Vector3(0, 0, -20), metres, -40);
                    yield return null;
                    times[i] = Time.unscaledDeltaTime * 1000;
                }
                System.Array.Sort(times);
                Debug.Log($"Scale: 8x at {metres} m, median {times[Frames / 2]:0.0} ms, slowest 1% {times[Frames * 99 / 100]:0.0} ms");
            }
            city.Rate(0);
            Debug.Log("Scale filmed.");
        }

        // People should stand about 1.6 to 1.9 m, hats included a little more.
        private static void Measure()
        {
            foreach (var person in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).Take(12))
            {
                var head = person.isHuman ? person.GetBoneTransform(HumanBodyBones.Head) : null;
                if (head) Debug.Log($"Scale: {person.name} head joint {head.position.y - person.transform.position.y:0.00} m, root scale {person.transform.lossyScale.y:0.00}");
            }
        }
    }
}
