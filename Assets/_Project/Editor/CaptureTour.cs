using System.Globalization;
using System.IO;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs the running city from a list of viewpoints so art changes can be compared.
    /// Reads Library/tour.txt, one view per line: x z distance yaw hour. Writes Library/cap_0.png and onward.
    /// </summary>
    public static class CaptureTour
    {
        private const string Plan = "Library/tour.txt";
        private const int Settle = 130;              // frames that temporal effects need before a photo

        [MenuItem("Rossi/Review/Capture tour")]
        private static void Begin()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || !File.Exists(Plan))
            {
                Debug.LogWarning("Enter play mode and write " + Plan + " first.");
                return;
            }
            Application.runInBackground = true;
            city.StartCoroutine(Walk(city, File.ReadAllLines(Plan)));
        }

        // Average processor and graphics cost of the last frames.
        private static string Cost()
        {
            var frames = new FrameTiming[16];
            uint count = FrameTimingManager.GetLatestTimings((uint)frames.Length, frames);
            double main = 0, render = 0, gpu = 0;
            for (int i = 0; i < count; i++) { main += frames[i].cpuMainThreadFrameTime; render += frames[i].cpuRenderThreadFrameTime; gpu += frames[i].gpuFrameTime; }
            return count == 0 ? "no timings" : $"main {main / count:0.0}, render {render / count:0.0}, gpu {gpu / count:0.0} ms, {Screen.width}x{Screen.height}";
        }

        private static System.Collections.IEnumerator Walk(LittleItaly city, string[] views)
        {
            for (int i = 0; i < views.Length; i++)
            {
                var v = System.Array.ConvertAll(views[i].Split(' '), s => float.Parse(s, CultureInfo.InvariantCulture));
                city.Frame(new Vector3(v[0], 0, v[1]), v[2], v[3]);
                city.daylight.PreviewHour = v[4];
                float start = 0;
                for (int k = 0; k < Settle; k++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (k == Settle / 2) start = Time.realtimeSinceStartup;
                    yield return null;
                }
                float ms = (Time.realtimeSinceStartup - start) / (Settle - Settle / 2) * 1000;
                Debug.Log($"View {i}: {ms:0.0} ms per frame, {Cost()}");
                ScreenCapture.CaptureScreenshot($"Library/cap_{i}.png");
                yield return null;
                yield return null;
            }
            city.daylight.PreviewHour = 0;
        }
    }
}
