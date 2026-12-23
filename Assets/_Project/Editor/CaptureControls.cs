using System.Collections;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs the new way of giving orders: the job bar after a portrait click, targets with their odds on the street and in
    /// God mode, a blocked target, the selection box, name cards, the menu at a person, a speech bubble and the witness list.
    /// It plays the mouse itself and logs a warning with the reason whenever a step does not behave as expected.
    /// The tour changes the running game, so start a new one afterwards. Pictures go to Library/cap_N.png.
    /// </summary>
    public static class CaptureControls
    {
        private const string Line = "We don't want any trouble, mister.";

        private const float HouseLine = 8;          // metres from the middle of a street to the house fronts
        private static int shot, problems;

        [MenuItem("Rossi/Review/Capture controls")]
        private static void Controls()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || city.Sim.Jobs == null || city.Orders == null)
            {
                Debug.LogWarning("Capture controls: enter play mode in MainCity first.");
                return;
            }
            Application.runInBackground = true;
            shot = problems = 0;
            city.StartCoroutine(Tour(city));
        }

        private static IEnumerator Tour(LittleItaly city)
        {
            city.Rehearsed = true;                  // the tour moves the mouse, the real one is ignored
            city.Rate(1);
            yield return Wait(2);
            city.Rate(0);
            yield return Street(city);
            yield return GodMode(city);
            yield return Boxes(city);
            yield return Cards(city);
            yield return Menus(city);
            yield return Speech(city);
            yield return Witnesses(city);
            city.Rehearsed = false;
            city.Disarm();
            city.Orders.CloseMenu();
            Debug.Log("Capture controls: " + shot + " pictures, " + (problems == 0 ? "everything behaved." : problems + " problems, see the warnings above."));
        }

        // ---------------------------------------------------------------- portrait, job, target
        private static IEnumerator Street(LittleItaly city)
        {
            yield return Look(city, city.Feet(0), 20);
            Expect(city.SelectedCount == 0 && !city.Orders.BarOpen, "the screen does not start clear.");
            yield return Photo("nobody selected, clear screen");
            city.Portrait(0, false);
            yield return Wait(.6f);
            city.Portrait(0, false);
            yield return Wait(.3f);
            Expect(city.SelectedCount == 0 && !city.Orders.BarOpen, "a second click on the portrait did not put the jobs away.");
            city.Portrait(0, false);
            yield return Wait(.4f);
            Expect(city.Orders.BarOpen, "the job bar did not open after a click on the first portrait.");
            yield return Photo("job bar after a portrait click");

            if (!city.Arm(JobKind.Threaten)) Problem("Threaten could not be armed: " + city.Report);
            yield return Wait(.3f);
            Expect(city.Aiming, "no job is armed after choosing Threaten.");
            Expect(city.Orders.Marks.Marked > 0 || city.Orders.Marks.Pointing, "no target carries odds and no arrow points to one.");
            var good = Find(city, true);
            if (good.Any) city.HoverAt(Pixel(city, good));
            else Problem("no possible target for Threaten is in sight.");
            yield return Wait(.3f);
            Expect(!good.Any || city.Orders.Card.Chip.Contains("%"), "the chip at the mouse does not show the odds: " + city.Orders.Card.Chip);
            yield return Photo("targeting on the street");

            var bad = Find(city, false);
            if (bad.Any) city.HoverAt(Pixel(city, bad));
            else Problem("no impossible target for Threaten is in sight, so the refusal could not be shown.");
            yield return Wait(.3f);
            Expect(!bad.Any || city.Orders.Card.Chip.StartsWith("Not possible"), "the chip over an impossible target does not refuse: " + city.Orders.Card.Chip);
            yield return Photo("a blocked target");
        }

        private static IEnumerator GodMode(LittleItaly city)
        {
            city.ToggleMap();
            yield return Wait(4.5f);
            Expect(city.OnMap, "the camera did not rise to God mode.");
            if (!city.Aiming && !city.Arm(JobKind.Threaten)) Problem("Threaten could not be armed in God mode: " + city.Report);
            yield return Wait(.3f);
            Expect(city.Orders.Marks.Marked > 0, "no target carries odds in God mode.");
            var good = Find(city, true);
            if (good.Any) city.HoverAt(Pixel(city, good));
            yield return Wait(.3f);
            yield return Photo("targeting in God mode");
            city.Disarm();
            city.ToggleMap();
            yield return Wait(4.5f);
            Expect(!city.OnMap, "the camera did not return to the street.");
        }

        // ---------------------------------------------------------------- box
        private static IEnumerator Boxes(LittleItaly city)
        {
            city.Orders.CloseBar();
            yield return Look(city, city.Feet(0), 24);
            var area = Area(city);
            city.Select(0, false);
            city.Press(area.min);
            for (int step = 1; step <= 6; step++)
            {
                city.Drag(Vector2.Lerp(area.min, area.max, step / 6f));
                yield return null;
            }
            Expect(city.Boxing, "dragging over the street did not draw a box.");
            yield return Photo("box while dragging");
            city.Release(area.max, false);
            yield return Wait(.3f);
            Expect(city.SelectedCount > 1, "the box selected " + city.SelectedCount + " soldier, expected the group in it.");
            yield return Photo("box after release");
        }

        // ---------------------------------------------------------------- name cards
        private static IEnumerator Cards(LittleItaly city)
        {
            var sim = city.Sim;
            int civilian = Civilian(city, false);
            yield return Card(city, civilian < 0 ? default : new Target(Aim.Resident, civilian), "a civilian");
            yield return Card(city, Outside(city, sim.PlayerCount, sim.Crew.Length), "a rival");
            yield return Card(city, Soldier(city, 0, sim.PlayerCount), "one of ours");
            int witness = Civilian(city, true);
            if (witness < 0 && civilian >= 0)
            {
                // Nobody has seen anything yet, so the civilian from before becomes a witness of a beating at the first address.
                sim.Residents[civilian].Saw = new Testimony { Any = true, Family = 0, Member = 0, Kind = JobKind.BeatUp, Mark = 0 };
                witness = civilian;
            }
            yield return Card(city, witness < 0 ? default : new Target(Aim.Resident, witness), "a witness");
            Expect(witness < 0 || city.Orders.Card.Visible, "the card of the witness is missing.");
        }

        private static IEnumerator Card(LittleItaly city, Target target, string who)
        {
            if (!target.Any) { Problem("no " + who + " could be found for the name card."); yield break; }
            yield return Look(city, city.Spot(target), 9);
            city.HoverAt(Pixel(city, target));
            yield return Wait(.35f);
            var found = city.TargetAt(Pixel(city, target));
            Expect(city.Orders.Card.Visible, $"no name card over {who} ({target.Aim} {target.Who}); the mouse finds {found.Aim} {found.Who}.");
            yield return Photo("name card on " + who + ": " + city.Orders.Card.Title);
        }

        // ---------------------------------------------------------------- menu and speech
        private static IEnumerator Menus(LittleItaly city)
        {
            var target = Soldier(city, city.Sim.PlayerCount, city.Sim.Crew.Length);
            if (!target.Any)
            {
                int civilian = Civilian(city, false);
                target = civilian < 0 ? default : new Target(Aim.Resident, civilian);
            }
            if (!target.Any) { Problem("nobody to open the menu at."); yield break; }
            yield return Look(city, city.Spot(target), 10);
            city.Ask(target, Pixel(city, target));
            yield return Wait(.35f);
            Expect(city.Orders.MenuOpen, "the menu did not open.");
            int closed = city.Orders.Menu.Visible;
            yield return Photo("menu at a person, closed");
            city.Orders.Menu.Expand();
            yield return Wait(.3f);
            Expect(city.Orders.Menu.Visible > closed, "Attack did not open any job.");
            yield return Photo("menu at a person, Attack open");
            city.Orders.CloseMenu();
        }

        private static IEnumerator Speech(LittleItaly city)
        {
            int civilian = Civilian(city, false);
            if (civilian < 0) { Problem("nobody in sight to speak."); yield break; }
            var target = new Target(Aim.Resident, civilian);
            yield return Look(city, city.Spot(target), 9);
            city.Orders.Speech.Say(target, Line);
            yield return Wait(.4f);
            Expect(city.Orders.Speech.Speaking > 0, "the speech bubble is missing.");
            yield return Photo("speech bubble");
        }

        private static IEnumerator Witnesses(LittleItaly city)
        {
            yield return Wait(.4f);                 // the list counts its witnesses a few times per second
            city.Orders.Witnesses.Toggle();
            yield return Wait(.4f);
            Expect(city.Orders.ListOpen, "the witness list did not open (" + city.Orders.Witnesses.Count + " witnesses).");
            yield return Photo("witness list");
            city.Orders.Witnesses.Close();
        }

        // ---------------------------------------------------------------- finding things on the screen
        // A target in sight where the armed job is possible, or impossible when asked for.
        private static Target Find(LittleItaly city, bool possible)
        {
            var list = city.Targets;
            for (int i = 0; i < list.Count; i++)
            {
                var target = list[i];
                if (!city.Known(target) || city.Judge(city.ArmedJob, target).Possible != possible || !Seen(city, target)) continue;
                if (!possible && city.Judge(city.ArmedJob, target).Obstacle == Obstacle.Unavailable) continue;
                return target;
            }
            return default;
        }

        // A soldier out on the street. Guards inside a shop are hidden by its walls, so they cannot carry a name card.
        private static Target Outside(LittleItaly city, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                var feet = city.Feet(i);
                bool street = Mathf.Abs(feet.x - 44 * Mathf.Round(feet.x / 44)) < HouseLine || Mathf.Abs(feet.z) < HouseLine;
                if (street && city.Sim.Crew[i].Condition == Condition.Active && city.models[i].gameObject.activeSelf) return new Target(Aim.Person, i);
            }
            return Soldier(city, from, to);
        }

        private static Target Soldier(LittleItaly city, int from, int to)
        {
            for (int i = from; i < to; i++)
                if (city.Sim.Crew[i].Condition == Condition.Active && city.models[i].gameObject.activeSelf) return new Target(Aim.Person, i);
            return default;
        }

        private static int Civilian(LittleItaly city, bool witness)
        {
            var people = city.Sim.Residents;
            for (int r = 0; people != null && r < people.Length; r++)
            {
                if (people[r].Life != Life.Well || witness != city.Witnessing(r)) continue;
                if (city.crowd && city.crowd.TryResident(r, out _)) return r;
            }
            return -1;
        }

        private static bool Seen(LittleItaly city, Target target)
        {
            var pixel = Pixel(city, target);
            return pixel.x > Screen.width * .2f && pixel.x < Screen.width * .78f && pixel.y > Screen.height * .2f && pixel.y < Screen.height * .9f;
        }

        // The middle of a body, or the label of a place, in screen pixels.
        private static Vector2 Pixel(LittleItaly city, Target target)
        {
            if (city.Outline(target, out var body)) return body.center;
            var pixel = city.lens.WorldToScreenPoint(city.Anchor(target));
            return pixel.z > 0 ? (Vector2)pixel : new Vector2(-1, -1);
        }

        // A box around the first three soldiers who stand on the street.
        private static Rect Area(LittleItaly city)
        {
            var area = new Rect(Screen.width * .45f, Screen.height * .45f, 1, 1);
            int found = 0;
            for (int i = 0; i < city.Sim.PlayerCount && found < 3; i++)
            {
                if (!city.Outline(new Target(Aim.Person, i), out var body)) continue;
                area = found++ == 0 ? body : Rect.MinMaxRect(Mathf.Min(area.xMin, body.xMin), Mathf.Min(area.yMin, body.yMin), Mathf.Max(area.xMax, body.xMax), Mathf.Max(area.yMax, body.yMax));
            }
            if (found < 2) Problem("fewer than two of our soldiers are in sight for the box.");
            return Rect.MinMaxRect(area.xMin - 12, area.yMin - 12, area.xMax + 12, area.yMax + 12);
        }

        // ---------------------------------------------------------------- helpers
        private static IEnumerator Look(LittleItaly city, Vector3 at, float metres)
        {
            for (int frame = 0; frame < 4; frame++)
            {
                city.Frame(new Vector3(at.x, 0, at.z), metres, -30);
                yield return null;
            }
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime) yield return null;
        }

        private static void Expect(bool fine, string problem)
        {
            if (!fine) Problem(problem);
        }

        private static void Problem(string problem)
        {
            problems++;
            Debug.LogWarning("Capture controls, picture " + shot + ": " + problem);
        }

        private static IEnumerator Photo(string what)
        {
            Debug.Log("Capture controls: cap_" + shot + " shows " + what + ".");
            ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
            for (int i = 0; i < 3; i++) yield return null;
        }
    }
}
