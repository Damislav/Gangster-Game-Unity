using System.Collections;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs the houses of the district from the map, from the roofs and from the pavement, by day and in the evening,
    /// and measures what they cost. Pictures are saved as Library/city_N.png.
    /// </summary>
    public static class CaptureStreets
    {
        private const float Afternoon = 18.35f, Evening = 21.2f;
        private const int Frames = 160;

        private readonly struct View
        {
            internal readonly string Name;
            internal readonly Vector3 At;
            internal readonly float Metres, Heading, Hour;

            internal View(string name, float x, float z, float metres, float heading, float hour = Afternoon)
            {
                Name = name; At = new Vector3(x, 0, z); Metres = metres; Heading = heading; Hour = hour;
            }
        }

        private static readonly View[] views =
        {
            new("map", 0, 0, 124, -26), new("map from the south east", 0, 0, 105, 40), new("Baxter roofs", -33, 0, 45, 60), new("Mott roofs", 33, 0, 45, -60),
            new("Baxter 64", -38, -34, 8, 75), new("Baxter 72", -38, -16, 8, 60), new("Baxter 90", -38, 20, 8, 110), new("Baxter 102", -38, 38, 8, 70),
            new("Mott 59", 38, -40, 8, -75), new("Mott 75", 38, -14, 8, -60), new("Mott 93", 38, 27, 8, -100), new("Mott 97", 38, 35, 8, -60),
            new("Hester 70", -22, -47, 8, 10), new("Hester 92", 22, -47, 8, -10), new("Broome 69", -22, 47, 8, 170), new("Broome 91", 22, 47, 8, 190),
            new("map in the evening", 0, 0, 124, -26, Evening), new("Mott in the evening", 38, 30, 14, -70, Evening), new("Baxter in the evening", -38, -34, 12, 60, Evening),
            new("Mulberry Street", 0, -20, 14, -20), new("Mulberry roofs", 0, 0, 60, -26),
            new("Distillery and freight depot", 3, -27, 24, 70), new("Speakeasy and hospital", 3, 27, 24, 110), new("Grocery and precinct", -3, 27, 24, -70), new("Trattoria", -3, -34, 20, -110),
            new("Mott 63", 38, -30, 8, -80), new("Mott 85", 38, 15, 10, -110), new("street behind Mott", 52, 20, 26, 40), new("street behind Baxter", -52, -20, 26, -60),
            new("skyline to the north west", -30, 20, 85, -45), new("skyline to the south east", 40, -20, 85, 130)
        };

        [MenuItem("Rossi/Review/Capture streets")]
        private static void Photograph() => Begin(Film);

        [MenuItem("Rossi/Review/Measure streets")]
        private static void Weigh() => Begin(Measure);

        [MenuItem("Rossi/Review/Capture rooms")]
        private static void Rooms() => Begin(Inside);

        // Lifts the upper floors off every business, which proves that the new houses still open.
        private static IEnumerator Inside(LittleItaly city)
        {
            for (int i = 0; i < city.fronts.Length; i++)
            {
                city.Choose(i);
                city.Center(true);
                for (float t = 0; t < 3; t += Time.unscaledDeltaTime) yield return null;
                ScreenCapture.CaptureScreenshot($"Library/city_room{i}.png");
                for (int k = 0; k < 3; k++) yield return null;
                city.Unpick();
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime) yield return null;
            }
            Done(city);
        }

        [MenuItem("Rossi/Review/Check clicks on buildings")]
        private static void Clicks() => Begin(Point);

        // Looks at every address from its own street and from the map, and points at the roof and at the front wall.
        private static IEnumerator Point(LittleItaly city)
        {
            int good = 0, count = city.fronts.Length + city.shops.Length;
            var missed = new System.Text.StringBuilder();
            for (int mark = 0; mark < count; mark++)
            {
                var place = mark < city.fronts.Length ? city.fronts[mark].transform : city.shops[mark - city.fronts.Length].transform;
                foreach (float metres in new[] { 30f, 124 })
                {
                    yield return Hold(city, new View(place.name, place.position.x, place.position.z, metres, place.eulerAngles.y), .7f);
                    var walls = city.Walls(mark);
                    var wall = place.position - place.forward * .05f + Vector3.up * walls.max.y * .8f;
                    foreach (var (name, spot) in new[] { ("roof", city.Roof(mark)), ("wall", wall) })
                    {
                        var eye = city.lens.transform.position;
                        int hit = city.BuildingAt(new Ray(eye, spot - eye));
                        if (hit == mark) good++; else missed.Append($"{place.name} {name} at {metres} m gave {hit}; ");
                    }
                }
            }
            Debug.Log($"Clicks checked: {good} of {count * 4} right. {missed}");
            Done(city);
        }

        private static void Begin(System.Func<LittleItaly, IEnumerator> work)
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city) { Debug.LogWarning("Enter play mode in MainCity first."); return; }
            Application.runInBackground = true;
            city.StartCoroutine(work(city));
        }

        /// <summary>Take only some of the pictures, by their number in the list.</summary>
        public static void Take(params int[] numbers) => Begin(city => Some(city, numbers));

        private static IEnumerator Film(LittleItaly city)
        {
            for (int i = 0; i < views.Length; i++) yield return Shoot(city, i);
            Done(city);
        }

        private static IEnumerator Some(LittleItaly city, int[] numbers)
        {
            foreach (int i in numbers) yield return Shoot(city, i);
            Done(city);
        }

        private static IEnumerator Shoot(LittleItaly city, int i)
        {
            yield return Hold(city, views[i], 1.6f);
            ScreenCapture.CaptureScreenshot($"Library/city_{i}.png");
            for (int k = 0; k < 3; k++) yield return null;
        }

        private static void Done(LittleItaly city)
        {
            city.daylight.PreviewHour = 0;
            Debug.Log("Streets filmed.");
        }

        private static IEnumerator Hold(LittleItaly city, View view, float seconds)
        {
            city.daylight.PreviewHour = view.Hour;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                city.Frame(view.At, view.Metres, view.Heading);
                yield return null;
            }
        }

        // The same views before and after a change of the city can be compared line by line.
        private static IEnumerator Measure(LittleItaly city)
        {
            var times = new float[Frames];
            // Without the cap every number would only show the refresh rate of the screen.
            int wait = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            foreach (int v in new[] { 0, 2, 3, 6, 10, 16, 17, 19, 20 })
            {
                yield return Hold(city, views[v], 1.5f);
                for (int i = 0; i < Frames; i++)
                {
                    city.Frame(views[v].At, views[v].Metres, views[v].Heading);
                    yield return null;
                    times[i] = Time.unscaledDeltaTime * 1000;
                }
                System.Array.Sort(times);
                Debug.Log($"Streets, {views[v].Name}: median {times[Frames / 2]:0.0} ms, slowest 5% {times[Frames * 95 / 100]:0.0} ms, triangles {UnityStats.triangles / 1000}k, " +
                          $"draws {UnityStats.drawCalls}, shadow casters {UnityStats.shadowCasters}");
            }
            QualitySettings.vSyncCount = wait;
            Application.targetFrameRate = cap;
            city.daylight.PreviewHour = 0;
            Debug.Log("Streets measured.");
        }
    }
}
