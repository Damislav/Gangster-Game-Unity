using System.Collections;
using System.IO;
using MafiaSim.Core;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Editor
{
    /// <summary>
    /// Films the family cars: getting in and out, driving, corners, parking, flight under fire, burning, explosion and wreck.
    /// The cars follow a script, so every moment can be looked at again and again. Pictures go to Library/Cars.
    /// </summary>
    public static class CaptureCars
    {
        private const string Folder = "Library/Cars/";
        private const int Wide = 760, High = 480;

        private static LittleItaly city;
        private static FamilyCars.Rehearsal act;
        private static GarageSO garage;
        private static Camera eye;
        private static RenderTexture film;
        private static float speed;                 // metres per second of the scripted car

        [MenuItem("Rossi/Review/Capture cars")]
        private static void All() => Film("all");

        /// <summary>Film one scene: all, boarding, seats, drive, damage, live. A model number and a seat may follow after colons, more scenes after a space.</summary>
        public static void Film(string scene)
        {
            city = Object.FindAnyObjectByType<LittleItaly>();
            if (!EditorApplication.isPlaying || !city || !city.cars) { Debug.LogWarning("Enter play mode in MainCity first. The scene needs the car view."); return; }
            Application.runInBackground = true;
            Directory.CreateDirectory(Folder);
            city.StopAllCoroutines();
            city.StartCoroutine(Run(scene));
        }

        private static IEnumerator Run(string scene)
        {
            Prepare();
            foreach (string one in scene.Split(' '))
            {
                var parts = one.Split(':');
                int model = parts.Length > 1 ? int.Parse(parts[1]) : 0, seat = parts.Length > 2 ? int.Parse(parts[2]) : 0;
                if (parts[0] is "all" or "boarding") yield return Boarding(model, seat);
                if (parts[0] is "all" or "seats") yield return Seats(model);
                if (parts[0] is "all" or "drive") yield return Drive(model);
                if (parts[0] is "all" or "damage") yield return Damage(model);
                if (parts[0] == "veil") yield return Veil(model);
                if (parts[0] == "time") yield return Measure();
                if (parts[0] == "live") yield return Live(seat > 0 ? seat : 1);
            }
            city.cars.Script = null;
            Object.Destroy(eye.gameObject);
            city.Rate(0);
            Debug.Log("Cars filmed: " + scene);
        }

        // ---------------------------------------------------------------- the stage
        private static void Prepare()
        {
            garage = AssetDatabase.LoadAssetAtPath<GarageSO>("Assets/_Project/Data/Cars/Garage.asset");
            city.cars.Borrow(garage);
            if (city.traffic) city.traffic.SetDensity(0);
            foreach (var group in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude)) if (group && group.name.StartsWith("Parked cars")) group.gameObject.SetActive(false);
            // Trucks and service cars keep running in the simulation, only the picture is without them.
            foreach (var part in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
                if (part.GetComponentInParent<Motor>(true) && !part.GetComponentInParent<FamilyCar>(true)) part.forceRenderingOff = true;
            if (eye) Object.Destroy(eye.gameObject);
            eye = new GameObject("Review camera").AddComponent<Camera>();
            eye.CopyFrom(city.lens);
            city.lens.GetComponent<HDAdditionalCameraData>().CopyTo(eye.gameObject.AddComponent<HDAdditionalCameraData>());
            if (!film) film = new RenderTexture(Wide, High, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = film;
            eye.nearClipPlane = .05f;
        }

        // One car and an empty street. Nobody sits in it yet.
        private static void Stage(int model, int family, Vector3 at, float yaw)
        {
            int people = city.Sim.Crew.Length;
            act = new FamilyCars.Rehearsal
            {
                Cars = new[] { new CarRecord { Model = model, Family = family, Keeper = 0, Driver = -1, Health = garage.models[model].health, State = CarState.Parked } },
                At = new[] { at }, Yaw = new[] { yaw }, Flee = new bool[1], Seats = new FamilyCars.Rehearsal.Seat[people]
            };
            for (int i = 0; i < people; i++) act.Seats[i].Car = -1;
            speed = 0;
            city.cars.Script = act;
        }

        // A kerb without crates and barrels.
        private static float Clear()
        {
            for (float z = -9; z < 18; z += 1)
            {
                bool free = true;
                foreach (var site in city.Sim.Obstacles)
                    if (site != null)
                        foreach (var box in site) free &= Mathf.Abs(box.Centre.X - 4.8f) > 2 || Mathf.Abs(box.Centre.Z - z) > 5;
                if (free) return z;
            }
            return 0;
        }

        private static void Put(int member, int seat, RidePhase phase, float share)
        {
            var body = Quaternion.Euler(0, act.Yaw[0], 0);
            float side = seat is 0 or 3 ? -1 : 1, along = seat < 2 ? .8f : -1.1f;
            act.Seats[member] = new FamilyCars.Rehearsal.Seat { Car = 0, Index = seat, Phase = phase, Share = share, Door = act.At[0] + body * new Vector3(side * 1.27f, 0, along) };
        }

        private static IEnumerator Photo(string name, Vector3 from, Vector3 to, float angle = 40, int frames = 5)
        {
            var body = Quaternion.Euler(0, act.Yaw[0], 0);
            eye.transform.position = act.At[0] + body * from;
            eye.transform.LookAt(act.At[0] + body * to);
            eye.fieldOfView = angle;
            for (int i = 0; i < frames; i++) yield return null;
            yield return Snap(name);
        }

        // A picture of this moment, without waiting.
        private static IEnumerator Snap(string name)
        {
            yield return new WaitForEndOfFrame();
            var before = RenderTexture.active;
            RenderTexture.active = film;
            var picture = new Texture2D(Wide, High, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Wide, High), 0, 0);
            RenderTexture.active = before;
            File.WriteAllBytes(Folder + (act != null ? act.Cars[0].Model + "_" : "") + name + ".jpg", picture.EncodeToJPG(88));
            Object.Destroy(picture);
        }

        // ---------------------------------------------------------------- people
        private static readonly float[] moments = { .02f, .10f, .20f, .32f, .42f, .50f, .58f, .66f, .74f, .82f, .90f, .97f };

        private static IEnumerator Boarding(int model, int seat)
        {
            Stage(model, 0, new Vector3(4.15f, 0, Clear()), 0);
            act.Cars[0].State = CarState.Boarding;
            // The game camera stays away, because it hides a car it stands in. The clock runs, because the animator rests in a paused game.
            city.Frame(act.At[0], 40, -30);
            city.Rate(1);
            float side = seat is 0 or 3 ? -1 : 1, along = seat < 2 ? .35f : -.8f;
            for (int k = 0; k < moments.Length; k++)
            {
                Put(0, seat, RidePhase.GettingIn, moments[k]);
                yield return Photo($"in{seat}_{k:00}a", new Vector3(side * 3.6f, 1.7f, along + 2.2f), new Vector3(side * .6f, .95f, along), 42);
                yield return Photo($"in{seat}_{k:00}b", new Vector3(side * 3.4f, 1.9f, along - 2.4f), new Vector3(side * .6f, .95f, along), 42, 3);
            }
        }

        private static IEnumerator Seats(int model)
        {
            Stage(model, 0, new Vector3(1.9f, 0, 14), 0);
            act.Cars[0].State = CarState.Driving;
            city.Frame(act.At[0], 40, -30);
            int count = garage.models[model].seats;
            for (int s = 0; s < count; s++) Put(s, s, RidePhase.Seated, 1);
            city.Rate(1);
            yield return new WaitForSeconds(.5f);
            yield return Photo("seat_front", new Vector3(-1.6f, 1.75f, 3.6f), new Vector3(0, 1.2f, 0), 34);
            yield return Photo("seat_left", new Vector3(-3.4f, 1.5f, -.4f), new Vector3(0, 1.15f, -.5f), 40);
            yield return Photo("seat_cabin", new Vector3(.5f, 1.55f, .62f), new Vector3(-.3f, 1.05f, -.5f), 78);
            yield return Photo("seat_back", new Vector3(0, 1.62f, -.95f), new Vector3(-.2f, 1.1f, .6f), 82);
            yield return Photo("seat_grip", new Vector3(-.34f, 1.44f, .95f), new Vector3(-.34f, 1.2f, .36f), 60);
            yield return Photo("seat_wheel", new Vector3(.12f, 1.52f, .1f), new Vector3(-.36f, 1.12f, .42f), 62);
            act.Flee[0] = true;
            yield return new WaitForSeconds(.9f);
            yield return Photo("seat_ducked", new Vector3(-3.2f, 1.7f, .9f), new Vector3(0, 1.1f, -.4f), 40);
            for (int s = 1; s < count; s++) Gunfire(s, s == 3 ? -8 : 8);
            yield return new WaitForSeconds(.4f);
            yield return Photo("seat_shoot_a", new Vector3(3.8f, 1.7f, 2.2f), new Vector3(.5f, 1.15f, -.4f), 42);
            yield return Photo("seat_shoot_b", new Vector3(3.4f, 2.2f, -2.6f), new Vector3(.5f, 1.15f, -.4f), 42);
            yield return Photo("seat_shoot_c", new Vector3(-3.6f, 1.7f, .8f), new Vector3(-.5f, 1.15f, -.6f), 42);
        }

        // Somebody in the car shoots at the pavement.
        private static void Gunfire(int member, float aside)
        {
            ref var gun = ref city.Sim.Fighters[member];
            gun.Aim = new Point(act.At[0].x + aside, act.At[0].z + 4);
            gun.End = new System.Numerics.Vector3(gun.Aim.X, 1.2f, gun.Aim.Z);
            gun.Victim = -1;
            gun.LastShot = (int)city.Sim.Clock.Ticks;
            gun.Shots++;
        }

        // ---------------------------------------------------------------- driving
        // Drive for some seconds with a push along the road and a bend in degrees per metre.
        private static IEnumerator Roll(float seconds, float push, float bend, float top, string name = null, int pictures = 0)
        {
            float next = 0;
            int shot = 0;
            for (float t = 0; t < seconds; t += city.Sim.Clock.Speed * Time.unscaledDeltaTime)
            {
                float step = Mathf.Min(.1f, city.Sim.Clock.Speed * Time.unscaledDeltaTime);
                speed = Mathf.Clamp(speed + push * step, 0, top);
                act.Yaw[0] += bend * speed * step;
                act.At[0] += Quaternion.Euler(0, act.Yaw[0], 0) * Vector3.forward * (speed * step);
                eye.transform.position = act.At[0] + new Vector3(-5.6f, 2.6f, 6.4f);
                eye.transform.LookAt(act.At[0] + Vector3.up * .8f);
                eye.fieldOfView = 40;
                city.Frame(act.At[0], 40, -30);
                if (name != null && t >= next && shot < pictures)
                {
                    next += seconds / pictures;
                    yield return Snap($"{name}_{shot++}");
                }
                yield return null;
            }
        }

        private static IEnumerator Drive(int model)
        {
            Stage(model, 0, new Vector3(1.9f, 0, -18), 0);
            act.Cars[0].State = CarState.Driving;
            for (int s = 0; s < garage.models[model].seats; s++) Put(s, s, RidePhase.Seated, 1);
            city.Rate(1);
            yield return Roll(2.4f, 2.4f, 0, 9, "drive_start", 2);
            yield return Roll(1.6f, 0, 0, 9, "drive_road", 1);
            yield return Roll(1.6f, -4.5f, 0, 9, "drive_brake", 3);
            yield return Roll(1.2f, 3, 0, 9);
            act.Flee[0] = true;
            // A swerve to the left and back, then hard on the brakes.
            yield return Roll(.45f, 1, -6.5f, 8, "drive_flee_a", 1);
            yield return Roll(.9f, 1, 6.5f, 8, "drive_flee_b", 2);
            yield return Roll(.45f, 1, -6.5f, 8, "drive_flee_c", 1);
            yield return Roll(1.6f, -6, 0, 9, "drive_stop", 3);
            yield return Photo("drive_marks", new Vector3(-2.4f, 2.6f, -7.5f), new Vector3(0, .2f, -2), 50);
            yield return Photo("drive_lamps", new Vector3(-1.8f, 1.5f, -4.8f), new Vector3(0, .8f, -1.5f), 45);
        }

        // ---------------------------------------------------------------- damage
        private static void Shoot(Vector3 from)
        {
            act.Hits[act.HitCount % act.Hits.Length] = new CarHit { Car = 0, Damage = 12, Shooter = 0, From = new Point(from.x, from.z) };
            act.HitCount++;
        }

        private static IEnumerator Damage(int model)
        {
            Stage(model, 0, new Vector3(1.9f, 0, 12), 0);
            act.Cars[0].State = CarState.Driving;
            Put(0, 0, RidePhase.Seated, 1);
            city.Rate(1);
            city.Frame(act.At[0], 40, -30);
            int health = garage.models[model].health;
            Vector3 view = new(-4.6f, 2.2f, 5.2f), middle = new(0, .9f, 0);
            foreach (int percent in new[] { 100, 65, 50, 25 })
            {
                act.Cars[0].Health = health * percent / 100;
                for (int k = 0; k < 6; k++) { Shoot(act.At[0] + new Vector3(-9, 0, 5 - k * 2)); yield return null; }
                yield return Photo("hurt_" + percent + "_sparks", view, middle, 40, 1);
                yield return new WaitForSeconds(percent == 100 ? .6f : 2.2f);
                yield return Photo("hurt_" + percent, view, middle);
                yield return Photo("hurt_" + percent + "_near", new Vector3(-2.7f, 1.6f, .9f), new Vector3(-.4f, .95f, -.2f), 46, 2);
            }
            act.Cars[0].State = CarState.Burning;
            for (int k = 0; k < 3; k++)
            {
                Put(0, 0, RidePhase.GettingOut, .3f + k * .3f);
                yield return Photo("burn_" + k, view, middle, 40, 25);
            }
            act.Seats[0].Car = -1;
            act.Cars[0].State = CarState.Wreck;
            act.Cars[0].BlastTick = 77;
            yield return Explosion();
            yield return Photo("wreck_near", view, middle);
            yield return Photo("wreck_far", new Vector3(-12, 13, 15), middle, 40);
        }

        private static IEnumerator Explosion()
        {
            eye.transform.position = act.At[0] + new Vector3(-9, 4.2f, 11);
            eye.transform.LookAt(act.At[0] + Vector3.up * 1.6f);
            eye.fieldOfView = 46;
            float start = Time.time;
            int shot = 0;
            foreach (float moment in new[] { .04f, .14f, .35f, .8f, 1.6f, 3.2f, 7 })
            {
                while (Time.time - start < moment) yield return null;
                yield return Snap("blast_" + shot++);
            }
        }

        // ---------------------------------------------------------------- the real thing
        /// <summary>Three soldiers drive somewhere in the running simulation. Then the car is shot to pieces under them.</summary>
        private static IEnumerator Live(int speedFactor)
        {
            city.cars.Script = null;
            act = null;
            beside = -4.6f;
            var sim = city.Sim;
            if (sim.Cars == null) { Debug.LogWarning("The simulation has no cars: GameConfig.garage is empty."); yield break; }
            Debug.Log($"live: key {sim.AssignCar(0, 0)}, car at {sim.CarMotion(0).Location.X:F1} {sim.CarMotion(0).Location.Z:F1}");
            for (int i = 0; i < 3; i++) sim.Assign(i, Order.Move, -1, new Point(50, -70 + i));
            city.Rate(speedFactor);
            int shot = 0;
            float next = 0;
            var state = CarState.Parked;
            var phase = RidePhase.OnFoot;
            for (float t = 0; t < 75 && shot < 30; t += Time.unscaledDeltaTime)
            {
                var car = Watch(sim, 0);
                bool news = sim.Cars[0].State != state || sim.PhaseOf(0) != phase;
                (state, phase) = (sim.Cars[0].State, sim.PhaseOf(0));
                if (news) next = Mathf.Min(next, t + .3f);
                if (t >= next)
                {
                    next = t + (phase is RidePhase.GettingIn or RidePhase.GettingOut ? .6f : 3) / Mathf.Sqrt(speedFactor);
                    Debug.Log($"live {shot}: {state} {phase} riders {sim.Riders(0)} at {car.x:F1} {car.z:F1} speed {sim.CarMotion(0).Speed:F1}");
                    yield return Snap($"live{speedFactor}_{shot++:00}");
                }
                if (state == CarState.Parked && phase == RidePhase.OnFoot && shot > 6 && sim.CarMotion(0).Location.Distance(new Point(50, -70)) < 40) break;
                yield return null;
            }
            // On the way back a rival stands at the kerb and empties a gun into the car. The rule is private, and only this tool calls it from outside.
            for (int i = 0; i < 3; i++) sim.Assign(i, Order.Move, -1, new Point(-50, 70 + i));
            for (float t = 0; t < 40 && sim.Cars[0].State != CarState.Driving; t += Time.unscaledDeltaTime) { Watch(sim, 0); yield return null; }
            yield return new WaitForSeconds(3);
            var hit = typeof(DistrictSimulation).GetMethod("ShootCar", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            // The passengers carry guns in this film only, so the answer from the windows can be seen.
            var guns = (bool[])typeof(DistrictSimulation).GetField("armed", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(sim);
            guns[1] = guns[2] = true;
            beside = 4.6f;                          // the rival stands on the right
            int rival = System.Array.FindIndex(sim.Crew, x => x.Family > 0 && x.Condition == Condition.Active);
            for (int k = 0; k < 14 && sim.Cars[0].State == CarState.Driving; k++)
            {
                var motion = sim.CarMotion(0);
                sim.Crew[rival].Location = new Point(motion.Location.X + motion.Facing.X * 7 + motion.Facing.Z * 5, motion.Location.Z + motion.Facing.Z * 7 - motion.Facing.X * 5);
                hit.Invoke(sim, new object[] { rival, 0 });
                for (int f = 0; f < 4; f++) { Watch(sim, 0); yield return null; }
                Debug.Log($"live flee {k}: health {sim.CarHealth(0)} fleeing {sim.Fleeing(0)} speed {motion.Speed:F1} armed {sim.Armed(1)} {sim.Armed(2)} shots back {sim.Fighters[1].Shots + sim.Fighters[2].Shots}");
                if (k == 4) yield return Pause(sim, speedFactor);
                yield return Snap($"live{speedFactor}_flee_{k:00}");
                for (float t = 0; t < .7f / Mathf.Sqrt(speedFactor); t += Time.unscaledDeltaTime) { Watch(sim, 0); yield return null; }
            }
            for (int k = 0; k < 40; k++)
            {
                Watch(sim, 0);
                if (sim.Cars[0].State is CarState.Driving or CarState.Leaving && k % 3 == 0) hit.Invoke(sim, new object[] { rival, 0 });
                Debug.Log($"live hurt {k}: {sim.Cars[0].State} health {sim.CarHealth(0)} riders {sim.Riders(0)} fleeing {sim.Fleeing(0)} phase {sim.PhaseOf(0)} speed {sim.CarMotion(0).Speed:F1}");
                yield return Snap($"live{speedFactor}_hurt_{k:00}");
                for (float t = 0; t < .8f / Mathf.Sqrt(speedFactor); t += Time.unscaledDeltaTime) { Watch(sim, 0); yield return null; }
            }
        }

        // The game camera itself, close beside a car and in it, while people get out on both sides.
        private static IEnumerator Veil(int model)
        {
            Stage(model, 0, new Vector3(1.9f, 0, Clear()), 0);
            act.Cars[0].State = CarState.Leaving;
            for (int s = 0; s < garage.models[model].seats; s++) Put(s, s, s < 2 ? RidePhase.GettingOut : RidePhase.Seated, .35f);
            city.Rate(1);
            int shot = 0;
            foreach (float yaw in new[] { -90f, 90, -35, 145 })
                foreach (float metres in new[] { 4f, 2.2f, 1.75f, 1.62f })
                {
                    for (int k = 0; k < 50; k++) { city.Frame(act.At[0], metres, yaw); yield return null; }
                    var lens = city.lens;
                    eye.transform.SetPositionAndRotation(lens.transform.position, lens.transform.rotation);
                    (eye.fieldOfView, eye.nearClipPlane) = (lens.fieldOfView, lens.nearClipPlane);
                    var car = city.cars.CarOf(0);
                    var place = car ? car.InverseTransformPoint(lens.transform.position) : Vector3.zero;
                    Debug.Log($"veil {shot}: yaw {yaw} asked {metres} m, camera in car space {place.ToString("F2")}, near plane {lens.nearClipPlane:F2}, car hidden {city.Hidden(car)}");
                    for (int k = 0; k < 6; k++) { city.Frame(act.At[0], metres, yaw); yield return null; }
                    yield return Snap("veil_" + shot++.ToString("00"));
                }
            eye.nearClipPlane = .05f;
        }

        // Nothing may move while the game is paused: not the car, not its wheels, not a person, not the smoke.
        private static IEnumerator Pause(DistrictSimulation sim, int speedFactor)
        {
            city.Rate(0);
            for (int i = 0; i < 5; i++) { Watch(sim, 0); yield return null; }
            var parts = city.cars.CarOf(0).GetComponentsInChildren<Transform>();
            var body = city.models[0].GetComponentsInChildren<Transform>();
            var before = System.Array.ConvertAll(parts, x => x.position);
            var people = System.Array.ConvertAll(body, x => x.position);
            var turned = System.Array.ConvertAll(parts, x => x.rotation);
            yield return Snap($"live{speedFactor}_pause_0");
            yield return new WaitForSecondsRealtime(1.2f);
            float far = 0, angle = 0, person = 0;
            for (int i = 0; i < parts.Length; i++) { far = Mathf.Max(far, (parts[i].position - before[i]).magnitude); angle = Mathf.Max(angle, Quaternion.Angle(parts[i].rotation, turned[i])); }
            for (int i = 0; i < body.Length; i++) person = Mathf.Max(person, (body[i].position - people[i]).magnitude);
            yield return Snap($"live{speedFactor}_pause_1");
            Debug.Log($"live pause: in 1.2 s the car moved {far * 1000:F2} mm and turned {angle:F2} degrees, the driver moved {person * 1000:F2} mm");
            city.Rate(speedFactor);
        }

        // Every family gets as many cars as it may own, and each of its first soldiers drives one through the district.
        private static void Crowd()
        {
            var sim = city.Sim;
            var provide = typeof(DistrictSimulation).GetMethod("Provide", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            for (int f = 0; f < sim.Families.Length; f++)
                for (int k = 0; k < sim.CarBook.Most; k++) provide.Invoke(sim, new object[] { f, k % sim.CarBook.Models.Length });
            int there = 0, keys = 0, crew = sim.Crew.Length / sim.Families.Length;
            for (int car = 0; car < sim.Cars.Length; car++)
            {
                int family = sim.Cars[car].Family;
                if (family < 0) continue;
                there++;
                int member = family * crew + car % sim.CarBook.Most;
                if (sim.AssignCar(member, car) != Obstacle.None) continue;
                keys++;
                sim.Assign(member, Order.Move, -1, new Point(car % 2 == 0 ? 50 : -50, 70 - 16 * car));
            }
            Debug.Log($"time: {there} cars on the street, {keys} with a driver");
        }

        // Frame time with and without the drawn cars. The simulation runs them both times.
        private static IEnumerator Measure()
        {
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (0, -1);
            eye.enabled = false;
            Crowd();
            foreach (int rate in new[] { 1, 8, 1, 8 })
                foreach (bool drawn in new[] { true, false })
                {
                    city.cars.Script = drawn ? null : new FamilyCars.Rehearsal { Cars = new CarRecord[0], At = new Vector3[0], Yaw = new float[0], Flee = new bool[0], Seats = Nobody() };
                    city.Rate(rate);
                    yield return new WaitForSecondsRealtime(1.5f);
                    using var memory = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 4000);
                    int frames = 0;
                    float start = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - start < 4) { frames++; yield return null; }
                    Debug.Log($"time {rate}x cars {(drawn ? "drawn" : "left out")}: {(Time.realtimeSinceStartup - start) * 1000 / frames:F2} ms, {Average(memory):F0} bytes a frame, {System.Array.FindAll(city.Sim.Cars, x => x.State == CarState.Driving).Length} driving");
                }
            eye.enabled = true;
            (QualitySettings.vSyncCount, Application.targetFrameRate) = (vsync, target);
            city.cars.Script = null;
        }

        private static double Average(Unity.Profiling.ProfilerRecorder memory)
        {
            double sum = 0;
            for (int i = 0; i < memory.Count; i++) sum += memory.GetSample(i).Value;
            return memory.Count > 0 ? sum / memory.Count : -1;
        }

        private static FamilyCars.Rehearsal.Seat[] Nobody()
        {
            var seats = new FamilyCars.Rehearsal.Seat[city.Sim.Crew.Length];
            for (int i = 0; i < seats.Length; i++) seats[i].Car = -1;
            return seats;
        }

        private static float beside = -4.6f;       // which side of the car the camera follows on

        private static Vector3 Watch(DistrictSimulation sim, int car)
        {
            ref readonly var motion = ref sim.CarMotion(car);
            var at = new Vector3(motion.Location.X, 0, motion.Location.Z);
            var turn = Quaternion.LookRotation(new Vector3(motion.Facing.X, 0, motion.Facing.Z));
            eye.transform.position = Vector3.Lerp(eye.transform.position, at + turn * new Vector3(beside, 2.2f, 4.6f), .25f);
            if ((eye.transform.position - at).sqrMagnitude > 160) eye.transform.position = at + turn * new Vector3(beside, 2.2f, 4.6f);
            eye.transform.LookAt(at + Vector3.up * .9f);
            eye.fieldOfView = 44;
            city.Frame(at, 40, -30);
            return at;
        }
    }
}
