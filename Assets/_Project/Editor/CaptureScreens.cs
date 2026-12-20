using System.Collections;
using System.Linq;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Rossi.Editor
{
    /// <summary>
    /// Opens every HUD screen through real key presses and photographs it, so a broken shortcut shows up as well.
    /// Writes Library/cap_0.png and onward: ledger, police file, settings, controls, sit-down and one pedestrian.
    /// </summary>
    public static class CaptureScreens
    {
        private static int shots;

        [MenuItem("Rossi/Review/Capture screens")]
        private static void Begin()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city)
            {
                Debug.LogWarning("Enter play mode first.");
                return;
            }
            shots = 0;
            Application.runInBackground = true;
            city.StartCoroutine(Walk(city));
        }

        private static IEnumerator Walk(LittleItaly city)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>("Review keyboard");
            var settings = InputSystem.settings;
            var (focus, routing) = (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return Screen(keyboard, Key.L, Key.L);
            yield return Screen(keyboard, Key.I, Key.I);
            yield return Screen(keyboard, Key.F10, Key.Escape);
            yield return Screen(keyboard, Key.F1, Key.Escape);
            yield return Meeting(keyboard);
            (settings.backgroundBehavior, settings.editorInputBehaviorInPlayMode) = (focus, routing);
            InputSystem.RemoveDevice(keyboard);
            if (city.crowd) yield return Passerby(city);
            Debug.Log("Screens done");
        }

        private static IEnumerator Screen(Keyboard keyboard, Key open, Key close)
        {
            yield return Press(keyboard, open);
            yield return new WaitForSecondsRealtime(1.3f);
            yield return Shot();
            yield return Press(keyboard, close);
            yield return new WaitForSecondsRealtime(.3f);
        }

        private static IEnumerator Meeting(Keyboard keyboard)
        {
            yield return Press(keyboard, Key.P);
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot();
                yield return Press(keyboard, Key.Tab);
            }
            yield return Press(keyboard, Key.P);
        }

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private static IEnumerator Passerby(LittleItaly city)
        {
            city.Rate(1);
            var person = city.crowd.GetComponentsInChildren<Animator>().Select(a => a.transform.parent)
                .OrderBy(t => Mathf.Abs(t.position.x) * .5f + Mathf.Abs(t.position.z)).First();
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                city.Frame(person.position, 7, person.position.x > 0 ? 70 : -70);
                yield return null;
            }
            yield return Shot();
        }

        private static IEnumerator Shot()
        {
            ScreenCapture.CaptureScreenshot($"Library/cap_{shots++}.png");
            yield return null;
            yield return null;
        }
    }
}
