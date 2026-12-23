using System.Collections;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Films a death in the street from the fall to the chalk outline, and one delivery truck through a whole loop.
    /// Both change the running game, so start a new one afterwards. Photos go to Library/cap_N.png like the other reviews.
    /// </summary>
    public static class CaptureMedics
    {
        private const int Killer = 1, Victim = 8;
        private const float Heading = -26;
        private static int shot;

        [MenuItem("Rossi/Review/Capture medics")]
        private static void Medics() => Begin(Death);

        [MenuItem("Rossi/Review/Capture trucks")]
        private static void Trucks() => Begin(Delivery);

        private static void Begin(System.Func<LittleItaly, IEnumerator> film)
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || city.Sim.Jobs == null || city.Sim.Motions == null)
            {
                Debug.LogWarning("Enter play mode in MainCity first. The street services must have the street grid switched on.");
                return;
            }
            Application.runInBackground = true;
            shot = 0;
            city.StartCoroutine(film(city));
        }

        // ---------------------------------------------------------------- a death
        private static IEnumerator Death(LittleItaly city)
        {
            var sim = city.Sim;
            city.Rate(1);
            // The others stay out of the picture, far enough not to start a street fight beside the body.
            for (int i = 0; i < sim.Crew.Length; i++) if (i != Killer && i != Victim) Stand(sim, i, new Point(i < 5 ? -6 : 6, 47 + i * .4f));
            var place = new Point(-3, 9.5f);
            Stand(sim, Victim, place);
            Stand(sim, Killer, new Point(place.X - 1, place.Z - 5));
            sim.GiveGun(Victim, false);
            sim.Crew[Victim].Health = 12;
            sim.Stores[0].Guns++;
            sim.GiveGun(Killer, true);
            Debug.Log("Kill: " + sim.StartJobOn(Killer, JobKind.Kill, Victim));
            var at = new Vector3(place.X, 0, place.Z);
            yield return Wait(city, () => at, 6, 40, () => sim.CasualtyOf(Aim.Person, Victim) >= 0);
            int slot = sim.CasualtyOf(Aim.Person, Victim);
            if (slot < 0) { Debug.LogWarning("Nobody fell. Run the command again."); yield break; }
            Stand(sim, Killer, new Point(-6, 45));
            var body = sim.Casualties[slot];
            at = new Vector3(body.Where.X, 0, body.Where.Z);
            yield return Wait(city, () => at, 6, 2, () => false);
            yield return Photo("the fall", sim, slot);
            yield return Wait(city, () => city.services.AmbulanceCar.position, 14, 60, () => sim.Motions[sim.AmbulanceCar].Speed > 5);
            yield return Photo("lamps and siren", sim, slot);
            yield return Wait(city, () => at, 12, 90, () => sim.Casualties[slot].Stage != CasualtyStage.Lying);
            yield return Photo("arrival", sim, slot);
            foreach (string name in new[] { "bearers walk", "beside the body", "lifted", "to the doors", "inside" })
            {
                body = sim.Casualties[slot];
                int tick = name == "bearers walk" ? body.Reached - body.Walk / 2 : name == "beside the body" ? body.Raised - 4 :
                    name == "lifted" ? body.Raised + body.Walk / 3 : name == "to the doors" ? body.Raised + body.Walk : body.Stowed - 4;
                yield return Wait(city, () => at, 9, 30, () => sim.Clock.Ticks >= tick);
                yield return Photo(name, sim, slot);
            }
            yield return Wait(city, () => at, 5, 6, () => false);
            yield return Photo("chalk outline, close", sim, slot);
            yield return Wait(city, () => at, 22, 1, () => false);
            yield return Photo("chalk outline, street zoom", sim, slot);
            city.Rate(0);
            Debug.Log("Medics filmed. " + sim.News);
        }

        // ---------------------------------------------------------------- a delivery
        // Truck 1 serves the grocery: from the depot dock, round the block and back. Photos at corners and stops.
        private static IEnumerator Delivery(LittleItaly city)
        {
            var sim = city.Sim;
            int truck = Mathf.Min(1, sim.Trucks.Length - 1);
            city.Rate(1);
            System.Func<Vector3> view = () => city.vehicles[truck].position;
            yield return Wait(city, view, 16, 200, () => sim.Hauls[truck] == Haul.Loading);
            yield return Photo("depot", sim, truck);
            bool turning = false, wasThere = false;
            for (float t = 0; t < 260 && shot < 40; t += Time.unscaledDeltaTime)
            {
                var motion = sim.Motions[truck];
                bool corner = Mathf.Abs(motion.Facing.X) > .3f && Mathf.Abs(motion.Facing.Z) > .3f;
                if (corner && !turning) yield return Photo("corner", sim, truck);
                turning = corner;
                if (sim.Hauls[truck] == Haul.Unloading && !wasThere)
                {
                    wasThere = true;
                    yield return Photo("unloading", sim, truck);
                }
                if (wasThere && sim.Hauls[truck] == Haul.Loading) break;
                city.Frame(view(), 16, Heading);
                yield return null;
            }
            yield return Photo("depot again", sim, truck);
            city.Rate(0);
            Debug.Log("Trucks filmed.");
        }

        // ---------------------------------------------------------------- helpers
        // Hold the camera on something until it happens or the patience ends.
        private static IEnumerator Wait(LittleItaly city, System.Func<Vector3> at, float metres, float patience, System.Func<bool> done)
        {
            for (float t = 0; t < patience && !done(); t += Time.unscaledDeltaTime)
            {
                city.Frame(at(), metres, Heading);
                yield return null;
            }
        }

        private static void Stand(DistrictSimulation sim, int member, Point at)
        {
            sim.Assign(member, Order.Move, -1, at);
            ref var person = ref sim.Crew[member];
            person.Location = person.Goal = at;
            person.Travelling = false;
        }

        private static IEnumerator Photo(string name, DistrictSimulation sim, int subject)
        {
            Debug.Log($"cap_{shot}: {name}, {sim.Clock.Seconds:0.0} s, subject {subject}, ambulance {sim.Ambulance.State}");
            ScreenCapture.CaptureScreenshot($"Library/cap_{shot++}.png");
            for (int i = 0; i < 3; i++) yield return null;
        }
    }
}
