using System.Collections;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs named people on the street: somebody walking, a talk, a threat, a beating, a kidnapping from the grab to the cellar,
    /// a killing with the body on the pavement, a shopkeeper and the successor, and somebody going into a house.
    /// Writes Library/people_0.png and onward and logs every name. Each step that did not behave as expected logs a warning with the reason.
    /// It changes the running game, so start a new one afterwards.
    /// </summary>
    public static class CapturePeople
    {
        private const int Soldier = 4;              // the enforcer
        private const float Patience = 25;          // seconds of real time before a step is given up
        private static int shot;

        [MenuItem("Rossi/Review/Capture people")]
        private static void Begin()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || city.Sim.Jobs == null)
            {
                Debug.LogWarning("Enter play mode in MainCity first.");
                return;
            }
            if (city.Sim.Residents == null || !city.crowd)
            {
                Debug.LogWarning("This scene has no named residents or no crowd, so there is nobody to photograph.");
                return;
            }
            Application.runInBackground = true;
            shot = 0;
            city.StartCoroutine(Film(city));
        }

        private static IEnumerator Film(LittleItaly city)
        {
            var sim = city.Sim;
            city.Rate(1);
            for (float t = 0; t < 2; t += Time.unscaledDeltaTime) yield return null;
            sim.Stores[0].Guns += 4;
            sim.Families[0].Clean += 2000;
            yield return Walker(city);
            yield return Visit(city, JobKind.Talk, "Talk");
            yield return Visit(city, JobKind.Threaten, "Threat");
            yield return Beating(city);
            yield return Kidnapping(city);
            yield return Killing(city);
            yield return Keepers(city);
            yield return Homecoming(city);
            city.Rate(0);
            Debug.Log("People filmed: " + shot + " photographs in Library/people_*.png. " + sim.News);
        }

        // ---------------------------------------------------------------- steps
        private static IEnumerator Walker(LittleItaly city)
        {
            var sim = city.Sim;
            int person = Outdoors(city, Vector3.zero, 60);
            if (person < 0) { Debug.LogWarning("Walking: nobody is outdoors, so the crowd is empty."); yield break; }
            var record = sim.Residents[person];
            Debug.Log($"Walking: {record.Name}, {record.Trade}, body {record.Look}, {(record.Woman ? "woman" : "man")}.");
            if (DistrictSimulation.WomanLook(record.Look) != record.Woman) Debug.LogWarning($"Walking: {record.Name} wears body {record.Look}, which is dressed for the other sex.");
            if (!city.crowd.TryResident(person, out var start)) { Debug.LogWarning($"Walking: {record.Name} is outdoors but no body is drawn."); yield break; }
            yield return Follow(city, person, 1.5f, 4.5f);
            yield return Photo();
            yield return Follow(city, person, 1.2f, 4.5f);
            if (city.crowd.TryResident(person, out var end) && (end - start).sqrMagnitude < .04f && sim.Residents[person].Place == Whereabouts.Street)
                Debug.LogWarning($"Walking: {record.Name} stood still for almost three seconds while the record says Street.");
            yield return Photo();
        }

        // Talk or threat: two people face each other and the civilian stops.
        private static IEnumerator Visit(LittleItaly city, JobKind kind, string label)
        {
            var sim = city.Sim;
            int person = Prepare(city, out var name);
            if (person < 0) { Debug.LogWarning($"{label}: nobody outdoors."); yield break; }
            var obstacle = sim.StartJobOnResident(Soldier, kind, person);
            Debug.Log($"{label}: {sim.Crew[Soldier].Nickname} and {name}: {obstacle}.");
            if (obstacle != Obstacle.None) { Debug.LogWarning($"{label}: the job could not start ({obstacle})."); yield break; }
            yield return Until(city, person, () => sim.VisitorOf(person) == Soldier);
            if (sim.VisitorOf(person) != Soldier) { Debug.LogWarning($"{label}: {sim.Crew[Soldier].Nickname} never reached {name}."); yield break; }
            var before = sim.Residents[person].Location;
            yield return Follow(city, person, 1.2f, 3.6f);
            if (before.Distance(sim.Residents[person].Location) > .05f) Debug.LogWarning($"{label}: {name} kept walking during the conversation.");
            yield return Photo();
            yield return Until(city, person, () => !sim.Tasks[Soldier].Active);
            Debug.Log($"{label}: done. {sim.News}");
        }

        private static IEnumerator Beating(LittleItaly city)
        {
            var sim = city.Sim;
            int person = Prepare(city, out var name);
            if (person < 0) { Debug.LogWarning("Beating: nobody outdoors."); yield break; }
            sim.GiveGun(Soldier, false);
            var obstacle = sim.StartJobOnResident(Soldier, JobKind.BeatUp, person);
            Debug.Log($"Beating: {sim.Crew[Soldier].Nickname} beats {name}: {obstacle}.");
            if (obstacle != Obstacle.None) { Debug.LogWarning($"Beating: the job could not start ({obstacle})."); yield break; }
            yield return Until(city, person, () => sim.VisitorOf(person) == Soldier);
            yield return Follow(city, person, 1.4f, 3.6f);
            yield return Photo();                                   // the blows
            yield return Until(city, person, () => !sim.Tasks[Soldier].Active);
            yield return Follow(city, person, 1.2f, 3.6f);
            yield return Photo();                                   // the victim on the ground
            var after = sim.Residents[person];
            if (after.Place != Whereabouts.Down && after.Life != Life.Hurt) Debug.LogWarning($"Beating: {name} is {after.Place} and {after.Life} afterwards. The beating failed or left no mark.");
            else Debug.Log($"Beating: {name} is {after.Place}, {after.Life}, health {after.Health}.");
        }

        private static IEnumerator Kidnapping(LittleItaly city)
        {
            var sim = city.Sim;
            int person = Prepare(city, out var name);
            if (person < 0) { Debug.LogWarning("Kidnapping: nobody outdoors."); yield break; }
            sim.GiveGun(Soldier, true);
            var obstacle = sim.StartJobOnResident(Soldier, JobKind.Kidnap, person);
            Debug.Log($"Kidnapping: {sim.Crew[Soldier].Nickname} takes {name}: {obstacle}.");
            if (obstacle != Obstacle.None) { Debug.LogWarning($"Kidnapping: the job could not start ({obstacle})."); yield break; }
            yield return Until(city, person, () => sim.VisitorOf(person) == Soldier);
            yield return Follow(city, person, .8f, 4);
            yield return Photo();                                   // hands up
            yield return Until(city, person, () => sim.Residents[person].Place == Whereabouts.Led);
            if (sim.Residents[person].Place != Whereabouts.Led) { Debug.LogWarning($"Kidnapping: {name} was not led away ({sim.Residents[person].Place}). {sim.News}"); yield break; }
            yield return Follow(city, person, 2, 6);
            if (!city.Escorting(Soldier)) Debug.LogWarning($"Kidnapping: {sim.Crew[Soldier].Nickname} does not walk behind {name} with the gun raised.");
            yield return Photo();                                   // on the way
            city.Rate(4);
            yield return Until(city, person, () => sim.Residents[person].Place == Whereabouts.Cellar, 7, 60);
            city.Rate(1);
            yield return Photo();                                   // at the cellar door
            if (sim.Residents[person].Place != Whereabouts.Cellar) Debug.LogWarning($"Kidnapping: {name} never reached the cellar ({sim.Residents[person].Place}).");
            else Debug.Log($"Kidnapping: {name} is in the cellar. {sim.News}");
        }

        private static IEnumerator Killing(LittleItaly city)
        {
            var sim = city.Sim;
            int person = Prepare(city, out var name);
            if (person < 0) { Debug.LogWarning("Killing: nobody outdoors."); yield break; }
            sim.GiveGun(Soldier, true);
            var obstacle = sim.StartJobOnResident(Soldier, JobKind.Kill, person);
            Debug.Log($"Killing: {sim.Crew[Soldier].Nickname} kills {name}: {obstacle}.");
            if (obstacle != Obstacle.None) { Debug.LogWarning($"Killing: the job could not start ({obstacle})."); yield break; }
            yield return Until(city, person, () => sim.Residents[person].Life == Life.Dead);
            if (sim.Residents[person].Life != Life.Dead) { Debug.LogWarning($"Killing: {name} is still alive. {sim.News}"); yield break; }
            yield return Follow(city, person, .35f, 4);
            yield return Photo();                                   // falling
            yield return Follow(city, person, 2.5f, 4);
            yield return Photo();                                   // on the pavement
            if (sim.Residents[person].Place != Whereabouts.Down) Debug.LogWarning($"Killing: the body of {name} is not on the ground but {sim.Residents[person].Place}.");
            if (!city.crowd.TryBody(person, out var chest, out var head)) { Debug.LogWarning($"Killing: no body of {name} is drawn on the ground."); yield break; }
            float gap = city.View.Plan.ToWall(chest);
            Debug.Log($"Killing: {name} lies at {chest}, head towards {head}, {gap:0.00} m from the house fronts.");
            if (gap < .25f) Debug.LogWarning($"Killing: the body of {name} reaches into a wall.");
        }

        // The keeper at the door, killed, and the person who takes over the shop.
        private static IEnumerator Keepers(LittleItaly city)
        {
            var sim = city.Sim;
            int mark = city.fronts.Length + 1;                      // the second shop
            int keeper = sim.KeeperOf(mark);
            if (keeper < 0) { Debug.LogWarning($"Keeper: {sim.PlaceName(mark)} has no keeper."); yield break; }
            string name = sim.Residents[keeper].Name;
            var door = sim.Marks[mark].Door;
            var view = new Vector3(door.X, 0, door.Z);
            Stand(sim, door);
            sim.GiveGun(Soldier, true);
            Debug.Log($"Keeper: {name} runs {sim.PlaceName(mark)}. Threaten: {sim.StartJob(Soldier, JobKind.Threaten, mark)}.");
            yield return Hold(city, view, () => sim.VisitorOf(keeper) == Soldier, Patience);
            yield return Hold(city, view, null, 1.5f);
            if (!city.crowd.TryResident(keeper, out _)) Debug.LogWarning($"Keeper: {name} did not come to the door.");
            yield return Photo();
            yield return Hold(city, view, () => !sim.Tasks[Soldier].Active, Patience);
            for (int attempt = 0; attempt < 6 && sim.Residents[keeper].Life != Life.Dead; attempt++)
            {
                Stand(sim, door);
                Debug.Log($"Keeper: kill {name}: {sim.StartJob(Soldier, JobKind.Kill, mark)}.");
                yield return Hold(city, view, () => !sim.Tasks[Soldier].Active, Patience);
            }
            if (sim.Residents[keeper].Life != Life.Dead) { Debug.LogWarning($"Keeper: {name} survived six attempts. {sim.News}"); yield break; }
            yield return Hold(city, view, null, 2.5f);
            if (!city.crowd.TryBody(keeper, out _, out _)) Debug.LogWarning($"Keeper: the body of {name} is not drawn in front of the door.");
            yield return Photo();
            // The family mourns, then somebody else opens the shop.
            city.Rate(8);
            yield return Hold(city, view, () => sim.KeeperOf(mark) >= 0 && sim.KeeperOf(mark) != keeper, 60);
            city.Rate(1);
            int heir = sim.KeeperOf(mark);
            if (heir < 0 || heir == keeper) { Debug.LogWarning($"Keeper: nobody took over {sim.PlaceName(mark)} after the death of {name}."); yield break; }
            Debug.Log($"Keeper: {sim.Residents[heir].Name} took over from {name}. Bodies {sim.Residents[keeper].Look} and {sim.Residents[heir].Look}.");
            if (sim.Residents[heir].Look == sim.Residents[keeper].Look) Debug.LogWarning("Keeper: the successor wears the same body as the dead keeper.");
            Stand(sim, door);
            Debug.Log($"Keeper: threaten the successor: {sim.StartJob(Soldier, JobKind.Threaten, mark)}.");
            yield return Hold(city, view, () => sim.VisitorOf(heir) == Soldier, Patience);
            yield return Hold(city, view, null, 1.5f);
            if (!city.crowd.TryResident(heir, out _)) Debug.LogWarning($"Keeper: {sim.Residents[heir].Name} did not come to the door.");
            yield return Photo();
            yield return Hold(city, view, () => !sim.Tasks[Soldier].Active, Patience);
        }

        // Somebody near a door walks in and leaves the picture behind the wall line.
        private static IEnumerator Homecoming(LittleItaly city)
        {
            var sim = city.Sim;
            int person = -1;
            for (float t = 0; t < Patience && person < 0; t += Time.unscaledDeltaTime)
            {
                person = Arriving(city);
                yield return null;
            }
            if (person < 0) { Debug.LogWarning("Entering: nobody walked up to a door within the time."); yield break; }
            string name = sim.Residents[person].Name;
            Debug.Log($"Entering: {name} walks up to a door.");
            yield return Until(city, person, () => sim.Residents[person].Place == Whereabouts.Indoors, 5);
            if (sim.Residents[person].Place != Whereabouts.Indoors) { Debug.LogWarning($"Entering: {name} did not go in ({sim.Residents[person].Place})."); yield break; }
            for (int k = 0; k < 3; k++)
            {
                yield return Photo();
                for (float t = 0; t < .35f; t += Time.unscaledDeltaTime) yield return null;
            }
            if (city.crowd.TryResident(person, out var still)) Debug.LogWarning($"Entering: {name} is indoors, but the body still stands at {still} a second later.");
        }

        // ---------------------------------------------------------------- helpers
        // A civilian outdoors, with the enforcer placed a step and a half away and ready.
        private static int Prepare(LittleItaly city, out string name)
        {
            var sim = city.Sim;
            int person = Outdoors(city, Vector3.zero, 40);
            name = person >= 0 ? sim.Residents[person].Name : null;
            if (person < 0) return -1;
            var at = sim.Residents[person].Location;
            Stand(sim, new Point(at.X, at.Z + 1.6f));       // on the same pavement, never across a wall
            return person;
        }

        // A healthy walker closest to a point.
        private static int Outdoors(LittleItaly city, Vector3 near, float within)
        {
            var people = city.Sim.Residents;
            int best = -1;
            float closest = within * within;
            for (int i = 0; i < people.Length; i++)
            {
                if (people[i].Place != Whereabouts.Street || people[i].Life != Life.Well || city.Sim.VisitorOf(i) >= 0) continue;
                if (city.stage && city.stage.Owns(i)) continue;
                if (city.Sim.CheckResident(Soldier, JobKind.Threaten, i) != Obstacle.None) continue;     // our own staff and friends
                float dx = people[i].Location.X - near.x, dz = people[i].Location.Z - near.z, d = dx * dx + dz * dz;
                if (d < closest) { closest = d; best = i; }
            }
            return best;
        }

        // A walker less than a metre and a bit from a house front.
        private static int Arriving(LittleItaly city)
        {
            var people = city.Sim.Residents;
            for (int i = 0; i < people.Length; i++)
                if (people[i].Place == Whereabouts.Street && city.crowd.TryResident(i, out var at) && city.View.Plan.ToWall(at) < 1.2f) return i;
            return -1;
        }

        private static void Stand(DistrictSimulation sim, Point at)
        {
            sim.Assign(Soldier, Order.Move, -1, at);
            ref var actor = ref sim.Crew[Soldier];
            actor.Location = actor.Goal = at;
            actor.Travelling = false;
            actor.Condition = Condition.Active;
            actor.Health = 100;
        }

        // Keeps the camera on a person until something happens or the patience ends.
        private static IEnumerator Until(LittleItaly city, int person, System.Func<bool> done, float metres = 4, float patience = Patience)
        {
            for (float t = 0; t < patience && !done(); t += Time.unscaledDeltaTime)
            {
                Watch(city, person, metres);
                yield return null;
            }
        }

        private static IEnumerator Follow(LittleItaly city, int person, float seconds, float metres)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                Watch(city, person, metres);
                yield return null;
            }
        }

        private static IEnumerator Hold(LittleItaly city, Vector3 at, System.Func<bool> done, float seconds)
        {
            for (float t = 0; t < seconds && (done == null || !done()); t += Time.unscaledDeltaTime)
            {
                city.Frame(at, 5, -40);
                yield return null;
            }
        }

        private static void Watch(LittleItaly city, int person, float metres)
        {
            if (city.crowd.TryResident(person, out var at)) city.Frame(new Vector3(at.x, 0, at.z), metres, -40);
        }

        private static IEnumerator Photo()
        {
            ScreenCapture.CaptureScreenshot($"Library/people_{shot++}.png");
            for (int i = 0; i < 3; i++) yield return null;
        }
    }
}
