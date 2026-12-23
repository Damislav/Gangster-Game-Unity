using System.Collections;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Photographs the rise to the territory map, a business that changes hands and a job given from the map.
    /// A second command films street fights. Both change the running game, so start a new one afterwards.
    /// </summary>
    public static class CaptureMap
    {
        private static int shot;

        [MenuItem("Rossi/Review/Capture map")]
        private static void Map() => Begin(Rise);

        [MenuItem("Rossi/Review/Capture fights")]
        private static void Fights() => Begin(Brawls);

        [MenuItem("Rossi/Review/Capture landing")]
        private static void Landings() => Begin(Landing);

        [MenuItem("Rossi/Review/Capture contracts")]
        private static void Contracts() => Begin(Business);

        private static void Begin(System.Func<LittleItaly, IEnumerator> film)
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || city.Sim.Jobs == null)
            {
                Debug.LogWarning("Enter play mode in MainCity first.");
                return;
            }
            Application.runInBackground = true;
            shot = 0;
            city.StartCoroutine(film(city));
        }

        // ---------------------------------------------------------------- map
        private static IEnumerator Rise(LittleItaly city)
        {
            city.Rate(1);
            for (float t = 0; t < 6; t += Time.unscaledDeltaTime) yield return null;
            foreach (float metres in new[] { 88f, 99, 108 })
            {
                yield return Hold(city, new Vector3(0, 0, -4), metres, -26, .9f);
                yield return Photo(city);
            }
            city.Frame(new Vector3(0, 0, -6), 60, -26);
            yield return null;
            city.ToggleMap();
            for (float t = 0; t < 5; t += Time.unscaledDeltaTime) yield return null;
            yield return Photo(city);
            // A business falls to us. The colour should flood outwards from the house.
            int still = city.Sim.Find(Site.Distillery);
            city.Sim.Buildings[still].Owner = 0;
            for (float t = 0; t < .65f; t += Time.unscaledDeltaTime) yield return null;
            yield return Photo(city);
            city.Select(4, false);
            city.GiveJob(JobKind.Threaten);
            city.Offer(7, -1, -1);
            for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) yield return null;
            yield return Photo(city);
            city.GiveJob(JobKind.BeatUp);
            city.ShowJobs(false);
            for (float t = 0; t < .8f; t += Time.unscaledDeltaTime) yield return null;
            yield return Photo(city);
            city.Rate(0);
            Debug.Log("Map filmed. " + city.Sim.News);
        }

        // Up to the map, a look around, and back to the street. The light has to be right the moment the camera lands.
        private static IEnumerator Landing(LittleItaly city)
        {
            city.Rate(1);
            yield return Hold(city, new Vector3(0, 0, 2), 12, -26, 2);
            yield return Photo(city);
            city.ToggleMap();
            for (float t = 0; t < 9; t += Time.unscaledDeltaTime) yield return null;
            yield return Photo(city);
            city.ToggleMap();
            foreach (float pause in new[] { .5f, .5f, .6f, 1, 2 })
            {
                for (float t = 0; t < pause; t += Time.unscaledDeltaTime) yield return null;
                yield return Photo(city);
            }
            yield return Hold(city, new Vector3(0, 0, 0), 124, 90, 9);
            yield return Hold(city, new Vector3(0, 0, 2), 12, -26, .5f);
            yield return Photo(city);
            yield return Hold(city, new Vector3(0, 0, 2), 12, -26, 2);
            yield return Photo(city);
            city.Rate(0);
            Debug.Log("Landing filmed.");
        }

        // ---------------------------------------------------------------- fights
        private static IEnumerator Brawls(LittleItaly city)
        {
            var sim = city.Sim;
            city.Rate(1);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime) yield return null;
            // Rivals stay at home, or they would walk through the picture.
            int still = sim.Find(Site.Distillery);
            sim.Buildings[still].Owner = 1;
            // Fists: two of ours against one of theirs on an empty corner.
            const int Victim = 8;
            var corner = new Point(-3.2f, 9.5f);
            for (int i = 5; i < 15; i++) if (i != Victim) Stand(sim, i, new Point(6, 47 + (i - 5) * .4f));
            Stand(sim, Victim, corner);
            sim.GiveGun(Victim, false);
            foreach (int i in new[] { 1, 3 })
            {
                Stand(sim, i, new Point(corner.X - 1.6f + i * .5f, corner.Z - 3));
                sim.GiveGun(i, false);
                sim.StartJobOn(i, JobKind.BeatUp, Victim);
            }
            for (float t = 0; t < .7f; t += Time.unscaledDeltaTime) { Near(city, Victim, 3.6f, -40); yield return null; }
            for (int k = 0; k < 4; k++)
            {
                for (float t = 0; t < .4f; t += Time.unscaledDeltaTime) { Near(city, Victim, 3.6f, -40); yield return null; }
                yield return Photo(city);
            }
            // A gunfight for the distillery, filmed while people change their cover.
            sim.Stores[0].Guns += 3;
            sim.Stores[1].Guns += 3;
            var door = sim.Catalog[still].Door;
            for (int i = 0; i < 4; i++)
            {
                Stand(sim, i, new Point(-5 + i * .4f, door.Z + i * 2 - 3));
                sim.Crew[i].Health = 95;
                sim.GiveGun(i, i != 3);
                if (sim.Tasks[i].Active) sim.Assign(i, Order.Move, -1, sim.Crew[i].Location);
                sim.Crew[i].Stance = i % 2 == 0 ? Stance.Aggressive : Stance.Defensive;
                sim.Assign(i, Order.Takeover, still, default);
            }
            for (int i = 5; i < 8; i++)
            {
                Stand(sim, i, door);
                sim.Crew[i].Health = 95;
                sim.GiveGun(i, true);
                sim.Crew[i].Stance = Stance.Aggressive;
                sim.Assign(i, Order.Guard, still, default);
            }
            var view = new Vector3(1.5f, 0, door.Z + 1);
            for (float t = 0; t < 12 && sim.Challenger[still] < 0; t += Time.unscaledDeltaTime) { city.Frame(view, 12, 68); yield return null; }
            for (int k = 0; k < 6; k++)
            {
                yield return Hold(city, view, 12, 68, 1.1f);
                string state = "Fight: ";
                for (int i = 0; i < 8; i++) if (i != 4) state += sim.Crew[i].Nickname + " " + sim.Fighters[i].Feet + (sim.Ducked(i) ? " ducked" : "") + (sim.Armed(i) ? "" : " fists") + " " + sim.Crew[i].Health + ", ";
                Debug.Log(state);
                yield return Photo(city, view, 12, 68);
            }
            city.Rate(0);
            Debug.Log("Fights filmed. " + sim.News);
        }

        // ---------------------------------------------------------------- jobs aimed at people and trucks
        private static IEnumerator Business(LittleItaly city)
        {
            const int Vito = 0, Enzo = 1, Nico = 4, Hunter = 6, Prey = 7, Captor = 5;
            var sim = city.Sim;
            city.Rate(1);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime) yield return null;
            for (int i = 0; i < 15; i++) Stand(sim, i, new Point(i < 5 ? -6 : 6, 47 + i * .4f));

            // Two men wait beside the lane for a rival delivery.
            int truck = -1;
            for (float t = 0; t < 20 && truck < 0; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < sim.Trucks.Length; i++) if (sim.Trucks[i].Load > 0 && sim.CheckTruck(Nico, i) == Obstacle.None) truck = i;
                yield return null;
            }
            if (truck >= 0)
            {
                Stand(sim, Vito, new Point(2, 0));
                Stand(sim, Nico, new Point(2, 2));
                Debug.Log("Ambush: " + sim.StartAmbush(Nico, truck) + ", " + sim.StartAmbush(Vito, truck));
                yield return Until(city, Nico, 25, () => sim.Tasks[Nico].Started > 0 || !sim.Tasks[Nico].Active, 9);
                for (float t = 0; t < .8f; t += Time.unscaledDeltaTime) { Near(city, Nico, 9, -40); yield return null; }
                yield return Photo(city);
                yield return Until(city, Nico, 10, () => !sim.Tasks[Nico].Active, 9);
                yield return Photo(city);
            }

            // A bodyguard throws himself at the attacker.
            Stand(sim, Vito, new Point(-3, 9));
            Stand(sim, Nico, new Point(-4.5f, 8));
            Stand(sim, Hunter, new Point(1, 11));
            sim.GiveGun(Hunter, false);
            Debug.Log("Protect: " + sim.StartJobOn(Nico, JobKind.Protect, Vito) + ", attack: " + sim.StartJobOn(Hunter, JobKind.BeatUp, Vito));
            for (int k = 0; k < 2; k++)
            {
                for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime) { Near(city, Vito, 5, -40); yield return null; }
                Debug.Log($"Bodyguard fights {sim.Foe(Nico)}, attacker fights {sim.Foe(Hunter)}");
                yield return Photo(city);
            }
            Stand(sim, Hunter, new Point(6, 49));

            // A rival with empty hands looks into a barrel and comes along.
            var home = sim.Catalog[sim.Crew[Nico].Home].Door;
            float away = home.X < 0 ? 4 : -4;
            Stand(sim, Prey, new Point(home.X + away, home.Z - 9));
            Stand(sim, Nico, new Point(home.X + away, home.Z - 12));
            sim.GiveGun(Prey, false);
            sim.GiveGun(Nico, true);
            Debug.Log("Kidnap: " + sim.StartJobOn(Nico, JobKind.Kidnap, Prey));
            yield return Until(city, Prey, 14, () => sim.Crew[Prey].Condition != Condition.Active);
            for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime) { Near(city, Prey, 5, -40); yield return null; }
            yield return Photo(city);
            yield return Until(city, Nico, 14, () => sim.Cellar[Prey] >= 0);
            Debug.Log($"Prisoner {sim.Crew[Prey].Condition}, cellar {sim.Cellar[Prey]}. {sim.News}");
            yield return Photo(city);

            // They take one of ours, and we fetch him back.
            home = sim.Catalog[sim.Crew[Captor].Home].Door;
            Stand(sim, Enzo, new Point(home.X * .5f, home.Z + 5));
            Stand(sim, Captor, new Point(home.X * .5f, home.Z + 8));
            sim.GiveGun(Enzo, false);
            sim.Stores[1].Guns++;
            sim.GiveGun(Captor, true);
            Debug.Log("They kidnap: " + sim.StartJobOn(Captor, JobKind.Kidnap, Enzo));
            yield return Until(city, Enzo, 16, () => sim.Cellar[Enzo] >= 0);
            int cellar = sim.Cellar[Enzo];
            Debug.Log($"Enzo {sim.Crew[Enzo].Condition}, cellar {cellar}. {sim.News}");
            if (cellar >= 0)
            {
                city.Select(Nico, false);
                city.Choose(cellar);
                for (int attempt = 0; attempt < 5 && sim.Crew[Enzo].Condition == Condition.Held; attempt++)
                {
                    Stand(sim, Nico, sim.Catalog[cellar].Door);
                    sim.Crew[Nico].Health = 100;
                    city.GiveJob(JobKind.Rescue);
                    yield return Until(city, Nico, 8, () => !sim.Tasks[Nico].Active);
                }
                Debug.Log($"Rescue: Enzo {sim.Crew[Enzo].Condition}. {sim.News}");
                yield return Photo(city);
            }

            city.Rate(0);
            Debug.Log("Contracts filmed. Truck " + truck + ". " + sim.News);
        }

        // Follows a soldier with the camera until something happens or the patience ends.
        private static IEnumerator Until(LittleItaly city, int member, float patience, System.Func<bool> done, float metres = 5)
        {
            for (float t = 0; t < patience && !done(); t += Time.unscaledDeltaTime) { Near(city, member, metres, -40); yield return null; }
        }

        private static void Near(LittleItaly city, int member, float metres, float heading)
        {
            var at = city.Sim.Crew[member].Location;
            city.Frame(new Vector3(at.X, 0, at.Z), metres, heading);
        }

        private static void Stand(DistrictSimulation sim, int member, Point at)
        {
            sim.Assign(member, Order.Move, -1, at);
            ref var person = ref sim.Crew[member];
            person.Location = person.Goal = at;
            person.Travelling = false;
            person.Condition = Condition.Active;
        }

        private static IEnumerator Hold(LittleItaly city, Vector3 at, float metres, float heading, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                city.Frame(at, metres, heading);
                yield return null;
            }
        }

        private static IEnumerator Photo(LittleItaly city)
        {
            ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
            for (int i = 0; i < 3; i++) yield return null;
        }

        private static IEnumerator Photo(LittleItaly city, Vector3 at, float metres, float heading)
        {
            city.Frame(at, metres, heading);
            yield return Photo(city);
        }
    }
}
