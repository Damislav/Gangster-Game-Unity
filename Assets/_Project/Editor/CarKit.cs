using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Rossi.Editor
{
    /// <summary>
    /// Builds the cars of the families: prefabs from the Blender models, effects, decals and the garage assets.
    /// Prefabs and assets that exist are left alone, so everything changed by hand stays. Delete one to get a fresh one.
    /// </summary>
    internal static partial class CarKit
    {
        private const string Data = CityKit.Root + "Data/Cars/", Finishes = CityKit.Root + "Art/Materials/", Surfaces = ModelGuard.Surfaces;
        private static readonly string[] models = { "sedan", "coupe", "limousine" };
        private static readonly (string family, string lacquer, string second)[] colours =
        {
            ("Rossi", "Lacquer Burgundy", "Lacquer"), ("Second family", "Lacquer Navy", "Lacquer"), ("Third family", "Lacquer Bottle", "Lacquer")
        };

        /// <summary>Make everything that is missing.</summary>
        [MenuItem("Rossi/Kit/Cars/Build missing prefabs and assets")]
        internal static void Build()
        {
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(CityKit.Prefabs);
            foreach (string model in models)
                foreach (var colour in colours) Car(model, colour);
            var garage = Garage();
            EditorUtility.SetDirty(garage);
            AssetDatabase.SaveAssets();
            Debug.Log("Cars are ready. Values: Data/Cars. Prefabs: Prefabs/City.");
        }

        /// <summary>Give the open scene its car view and the charter its garage.</summary>
        [MenuItem("Rossi/Kit/Cars/Put cars into the open scene")]
        internal static void Install()
        {
            View();
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!city || city.charter.garage) return;
            city.charter.garage = Load<GarageSO>(Data + "Garage.asset");
            EditorUtility.SetDirty(city.charter);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Only the scene component. Without a garage in the charter it does nothing.</summary>
        [MenuItem("Rossi/Kit/Cars/Add only the car view")]
        internal static void View()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!city || !city.services) { Debug.LogWarning("Open MainCity first."); return; }
            if (city.cars) return;
            city.cars = CityKit.Node("Family cars", city.services.transform.parent, Vector3.zero).gameObject.AddComponent<FamilyCars>();
            EditorUtility.SetDirty(city);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(city.gameObject.scene);
        }

        private static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
        private static string File(string model, string family) => $"Family {model} {family}";

        // ---------------------------------------------------------------- the car
        private static GameObject Car(string model, (string family, string lacquer, string second) colour)
        {
            string name = File(model, colour.family);
            var ready = Load<GameObject>(CityKit.Prefabs + name + ".prefab");
            if (ready) return ready;
            var source = CityKit.Model("Vehicles", "Family " + model).transform;
            var root = new GameObject(name);
            var chassis = CityKit.Node("Chassis", root.transform, Vector3.zero);
            var near = new List<Renderer>();
            var middle = new List<Renderer>();
            var made = new Dictionary<string, Transform>();
            // Doors first, because their windows hang in them.
            foreach (var part in source.Cast<Transform>().OrderBy(p => p.name.Contains(" glass")))
            {
                string label = part.name.Split('~')[0];
                if (!part.name.Contains('~') || label.StartsWith("Far") || label is "Body dented" or "Body wreck") continue;
                if (!made.TryGetValue(label, out var pivot))
                {
                    var parent = label.StartsWith("Wheel") ? root.transform : chassis;
                    if (label.EndsWith(" glass") && made.TryGetValue(label.Replace(" glass", ""), out var door)) parent = door;
                    pivot = made[label] = CityKit.Node(label, parent, Vector3.zero);
                    pivot.position = part.position;
                }
                (part.name.EndsWith("~0") ? near : middle).Add(Copy(part, pivot));
            }
            var far = CityKit.Node("Far", chassis, Vector3.zero);
            var whole = Copy(source.Find("Far~2"), far);
            CityKit.Repaint(root, ("Lacquer", colour.lacquer), ("Lacquer2", colour.second), ("CabinGlass", Cabin().name));
            Levels(root, near, middle, whole);
            Fit(root, chassis, source, made, near, whole);
            return CityKit.Save(root, name);
        }

        private static MeshRenderer Copy(Transform part, Transform pivot)
        {
            var node = CityKit.Node(part.name.Replace("~0", " near").Replace("~1", " middle").Replace("~2", ""), pivot, Vector3.zero);
            node.localRotation = part.rotation;
            node.localScale = part.lossyScale;
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            var look = node.gameObject.AddComponent<MeshRenderer>();
            look.sharedMaterials = part.GetComponent<MeshRenderer>().sharedMaterials;
            if (part.name.Contains("lass")) look.shadowCastingMode = ShadowCastingMode.Off;
            return look;
        }

        // One group at the root counts for all parts, so a door never has another level of detail than its car.
        private static void Levels(GameObject root, List<Renderer> near, List<Renderer> middle, Renderer whole)
        {
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.22f, near.ToArray()), new LOD(.055f, middle.ToArray()), new LOD(.004f, new[] { whole }) });
            group.RecalculateBounds();
        }

        private static void Fit(GameObject root, Transform chassis, Transform source, Dictionary<string, Transform> made, List<Renderer> near, MeshRenderer whole)
        {
            Transform Spot(string name, Transform parent) { var from = source.Find(name); if (!from) return null; var node = CityKit.Node(name, parent, Vector3.zero); node.position = from.position; return node; }
            string[] corners = made.ContainsKey("Door RR") ? new[] { "FL", "FR", "RR", "RL" } : new[] { "FL", "FR" };
            var doors = corners.Select(corner => Door(made, corner, Spot)).ToArray();
            var wheels = new[] { "FL", "FR", "RL", "RR" }.Select(corner => made["Wheel " + corner]).ToArray();
            var bounds = whole.GetComponent<MeshFilter>().sharedMesh.bounds;
            float length = Mathf.Max(bounds.size.y, bounds.size.z) * whole.transform.localScale.x;
            CityKit.Solid(root, new Vector3(0, .95f, 0), new Vector3(1.55f, 1.5f, length - .5f));
            MeshFilter Filter(Transform pivot, int k) => pivot.GetChild(k).GetComponent<MeshFilter>();
            Mesh Shape(string name) => source.Find(name).GetComponent<MeshFilter>().sharedMesh;
            var engine = source.Find("Engine").position;
            var glow = CityKit.Lamp(chassis, "Fire light", engine + Vector3.up * .8f, new Color(1, .48f, .16f), 100, 13);
            glow.enabled = false;
            root.AddComponent<FamilyCar>().Wire(new FamilyCar.Fittings
            {
                chassis = chassis, steering = made["Steering wheel"], wheels = wheels, length = length, wheelbase = wheels[0].position.z - wheels[2].position.z,
                seats = Enumerable.Range(0, corners.Length).Select(i => Spot("Seat " + i, chassis)).ToArray(),
                doors = doors, panes = made.Where(p => p.Key.Contains("lass")).Select(p => p.Value).ToArray(),
                loose = made.Where(p => Mass(p.Key) > 0).Select(p => new FamilyCar.Loose { part = p.Value, mass = Mass(p.Key), lift = p.Key == "Bonnet" ? 1.5f : p.Key.StartsWith("Bumper") ? .8f : 1 }).ToArray(),
                headlamps = new[] { "L", "R" }.Select(s => Headlamp(chassis, source.Find("Headlamp " + s).position)).ToArray(),
                headLenses = made["Lens head"].GetComponentsInChildren<MeshRenderer>(), tailLenses = made["Lens tail"].GetComponentsInChildren<MeshRenderer>(),
                body = new[] { Filter(made["Body"], 0), Filter(made["Body"], 1), whole.GetComponent<MeshFilter>() },
                dented = new[] { Shape("Body dented~0"), Shape("Body dented~1"), null }, wrecked = new[] { Shape("Body wreck~0"), Shape("Body wreck~1"), Shape("Far wreck~2") },
                exhaust = Hang("Car exhaust", chassis, source.Find("Exhaust").position, Exhaust), steam = Hang("Car steam", chassis, engine + new Vector3(0, .1f, .35f), Steam),
                smoke = Hang("Car engine smoke", chassis, engine + Vector3.up * .15f, EngineSmoke), flames = Hang("Car flames", chassis, engine + Vector3.up * .08f, Flames),
                embers = Hang("Car wreck fire", chassis, new Vector3(0, .75f, engine.z * .45f), Embers), glow = glow
            });
        }

        private static FamilyCar.Door Door(Dictionary<string, Transform> made, string corner, Func<string, Transform, Transform> spot)
        {
            var hinge = made["Door " + corner];
            bool right = corner[1] == 'R', front = corner[0] == 'F';
            var handle = spot("Grip " + corner, hinge);
            var strap = CityKit.Node("Strap", hinge, Vector3.zero);
            // Halfway along the door on the inside, where a sitting arm still reaches it.
            strap.localPosition = Vector3.Scale(handle.localPosition, new Vector3(1, 1, .62f)) + new Vector3(right ? -.09f : .09f, .1f, 0);
            return new FamilyCar.Door { hinge = hinge, handle = handle, strap = strap, glass = made["Door " + corner + " glass"], swing = right == front ? 1 : -1 };
        }

        private static float Mass(string part) => part switch
        {
            "Bonnet" => 18, "Boot" => 16, "Bumper front" or "Bumper rear" => 12, _ when part.StartsWith("Wheel") => 22, _ when part.StartsWith("Door") && !part.EndsWith("glass") => 24, _ => 0
        };

        private static Light Headlamp(Transform chassis, Vector3 at)
        {
            var lamp = CityKit.Lamp(chassis, "Headlamp " + (at.x < 0 ? "left" : "right"), at, new Color(1, .86f, .62f), 7000, 30, 46, false, 80);
            lamp.transform.localRotation = Quaternion.Euler(7, at.x < 0 ? -2 : 2, 0);
            lamp.enabled = false;
            return lamp;
        }

        // Effects hang in the car as nested prefabs, so one change of the effect reaches every car.
        private static ParticleSystem Hang(string name, Transform chassis, Vector3 at, Func<ParticleSystem> make)
        {
            var node = CityKit.Place(Effect(name, make), chassis, at);
            node.transform.localRotation = Load<GameObject>(CityKit.Prefabs + name + ".prefab").transform.localRotation;
            return node.GetComponent<ParticleSystem>();
        }

        // ---------------------------------------------------------------- the garage
        private static CarSO Model(string file, string title, string about, int price, int seats, int health, float speed, float pull, float brake, float grip, float flight, float voice, float roll)
        {
            string path = Data + title + ".asset";
            var car = Load<CarSO>(path);
            if (!car)
            {
                car = ScriptableObject.CreateInstance<CarSO>();
                (car.carName, car.description, car.price, car.seats, car.health) = (title, about, price, seats, health);
                (car.speed, car.pull, car.brake, car.grip, car.flight, car.voice, car.roll) = (speed, pull, brake, grip, flight, voice, roll);
                AssetDatabase.CreateAsset(car, path);
            }
            if (car.prefabs == null || car.prefabs.Length == 0) car.prefabs = colours.Select(c => Load<GameObject>(CityKit.Prefabs + File(file, c.family) + ".prefab")).ToArray();
            EditorUtility.SetDirty(car);
            return car;
        }

        private static GarageSO Garage()
        {
            var coupe = Model("coupe", "Bellini Coupe", "Two seats and a quick engine. For somebody who has to get away.", 380, 2, 110, 10.5f, 2.6f, 3, 2.9f, 1.55f, 1.12f, .8f);
            var sedan = Model("sedan", "Hudson Sedan", "Four seats, four doors, no questions.", 450, 4, 140, 9.5f, 2.2f, 2.8f, 2.7f, 1.5f, 1, .85f);
            var grand = Model("limousine", "Imperial Limousine", "Long, heavy and thick in the doors. The boss arrives like this.", 980, 4, 230, 9.2f, 1.8f, 2.7f, 2.4f, 1.4f, .86f, 1);
            string path = Data + "Garage.asset";
            var garage = Load<GarageSO>(path);
            if (!garage)
            {
                garage = ScriptableObject.CreateInstance<GarageSO>();
                garage.models = new[] { sedan, coupe, grand };
                garage.starting = new[] { new GarageSO.Fleet { family = "Rossi", cars = new[] { sedan, coupe } }, new GarageSO.Fleet { family = "First rival", cars = new[] { sedan } }, new GarageSO.Fleet { family = "Second rival", cars = new[] { sedan } } };
                AssetDatabase.CreateAsset(garage, path);
            }
            if (!garage.boarding) garage.boarding = Poses();
            if (!garage.burnt) garage.burnt = Finish("Car burnt", 0x14110f, .16f, .25f);
            if (!garage.lampOff) garage.lampOff = Finish("Car lamp off", 0x5a4c40, .92f, 0);
            if (!garage.brakeLamp) garage.brakeLamp = Bright();
            if (!garage.blast) garage.blast = Effect("Car blast", Blast);
            if (!garage.spark) garage.spark = Effect("Car bullet spark", Spark).GetComponent<ParticleSystem>();
            if (!garage.glass) garage.glass = Effect("Car broken glass", Glass).GetComponent<ParticleSystem>();
            if (!garage.debris) garage.debris = Debris();
            if (!garage.hole) garage.hole = Decal("Car bullet hole", new Vector3(.085f, .085f, .16f), 60, 1, Hole);
            if (!garage.skid) garage.skid = Decal("Car tyre mark", new Vector3(.17f, .52f, .3f), 110, .95f, Rubber);
            if (!garage.scorch) garage.scorch = Decal("Car burned street", new Vector3(7.5f, 7.5f, 1.2f), 140, .92f, Scorch);
            return garage;
        }

        // ---------------------------------------------------------------- key poses
        private static BoardingSO Poses()
        {
            string path = Data + "Boarding.asset";
            var book = Load<BoardingSO>(path);
            if (book) return book;
            book = ScriptableObject.CreateInstance<BoardingSO>();
            FillPoses(book);
            AssetDatabase.CreateAsset(book, path);
            return book;
        }

        private static BoardingSO.Key Key(string note, float time, Vector3 hips, float turn, float lean, float duck, Vector3 outerFoot, Vector3 innerFoot, Vector3 outerHand, Grip outer, Vector3 innerHand, Grip inner) =>
            new() { note = note, time = time, hips = hips, turn = turn, lean = lean, duck = duck, outerFoot = outerFoot, innerFoot = innerFoot, outerHand = outerHand, outerGrip = outer, innerHand = innerHand, innerGrip = inner };

        private static AnimationCurve Swing(float opens, float open, float closes, float shut) =>
            new(new Keyframe(0, 0, 0, 0), new Keyframe(opens, 0, 0, 0), new Keyframe(open, 1, 0, 0), new Keyframe(closes, 1, 0, 0), new Keyframe(shut, 0, 0, 0), new Keyframe(1, 0, 0, 0));

        /// <summary>The first version of all key poses. Numbers are metres from the cushion, outwards, up and ahead.</summary>
        internal static void FillPoses(BoardingSO book)
        {
            Vector3 V(float x, float y, float z) => new(x, y, z);
            const float ground = -.66f, step = -.29f, floor = -.19f;
            book.front = new BoardingSO.Way
            {
                door = Swing(.13f, .31f, .78f, .93f),
                keys = new[]
                {
                    Key("beside the car", 0, V(.92f, .24f, .92f), 100, 0, 0, V(.94f, ground, 1.04f), V(.94f, ground, .80f), V(.86f, .10f, 1.18f), Grip.Free, V(.86f, .10f, .68f), Grip.Free),
                    Key("hand on the handle", .12f, V(.90f, .22f, .90f), 112, 8, 0, V(.94f, ground, 1.04f), V(.94f, ground, .80f), V(.84f, .12f, 1.18f), Grip.Free, default, Grip.Handle),
                    Key("pulls the door open", .30f, V(.95f, .22f, .92f), 100, 4, 0, V(.96f, ground, 1.04f), V(.94f, ground, .80f), V(.70f, .45f, 1.02f), Grip.Free, default, Grip.Handle),
                    Key("one foot on the running board", .42f, V(.80f, .26f, .66f), 35, 8, 8, V(.88f, ground, .66f), V(.52f, step, .56f), V(.46f, .52f, .72f), Grip.Free, V(.20f, .40f, .20f), Grip.Free),
                    Key("head and hips under the roof", .54f, V(.50f, .25f, .32f), 14, 16, 32, V(.86f, ground + .02f, .52f), V(.12f, floor, .56f), V(.44f, .52f, .70f), Grip.Free, V(-.05f, .30f, .28f), Grip.Free),
                    Key("over the seat", .65f, V(.16f, .20f, .06f), 4, 20, 14, V(.52f, step, .48f), V(-.08f, floor, .60f), default, Grip.Strap, V(-.20f, .18f, .22f), Grip.Free),
                    Key("sits, the last foot comes in", .78f, V(.01f, .17f, -.01f), -6, 2, -6, V(.14f, floor, .58f), V(-.12f, floor, .62f), default, Grip.Strap, default, Grip.Rest),
                    Key("the door falls shut", .93f, V(0, .17f, -.02f), 0, -4, 0, V(.13f, floor, .60f), V(-.13f, floor, .60f), default, Grip.Strap, default, Grip.Rest),
                    Key("ready", 1, V(0, .17f, -.02f), 0, -8, 0, V(.13f, floor, .60f), V(-.13f, floor, .60f), default, Grip.Rest, default, Grip.Rest)
                }
            };
            book.rear = new BoardingSO.Way
            {
                door = Swing(.13f, .31f, .77f, .93f),
                keys = new[]
                {
                    Key("beside the car", 0, V(.95f, .24f, .20f), 80, 0, 0, V(.96f, ground, .32f), V(.96f, ground, .08f), V(.86f, .10f, .46f), Grip.Free, V(.86f, .10f, -.06f), Grip.Free),
                    Key("hand on the handle", .12f, V(.93f, .22f, .22f), 66, 8, 0, V(.96f, ground, .32f), V(.96f, ground, .08f), default, Grip.Handle, V(.80f, .12f, .02f), Grip.Free),
                    Key("pulls the door open", .30f, V(.96f, .22f, .16f), 60, 4, 0, V(.96f, ground, .32f), V(.96f, ground, .08f), default, Grip.Handle, V(.62f, .30f, .20f), Grip.Free),
                    Key("one foot on the running board", .42f, V(.80f, .26f, .50f), 30, 8, 8, V(.90f, ground, .44f), V(.52f, step, .72f), V(.72f, .40f, .86f), Grip.Free, V(.40f, .50f, .40f), Grip.Free),
                    Key("head and hips under the roof", .54f, V(.50f, .25f, .50f), 14, 16, 32, V(.84f, ground + .02f, .56f), V(.10f, floor, .74f), default, Grip.Strap, V(-.04f, .34f, .80f), Grip.Free),
                    Key("over the seat", .66f, V(.16f, .20f, .22f), 2, 26, 8, V(.50f, step, .66f), V(-.10f, floor, .62f), default, Grip.Strap, V(-.18f, .22f, .52f), Grip.Free),
                    Key("sits, the last foot comes in", .78f, V(.03f, .17f, .10f), -8, 16, -8, V(.14f, floor, .58f), V(-.12f, floor, .60f), default, Grip.Strap, default, Grip.Rest),
                    Key("the door falls shut", .93f, V(0, .17f, 0), 0, 2, 0, V(.13f, floor, .56f), V(-.13f, floor, .56f), default, Grip.Strap, default, Grip.Rest),
                    Key("ready", 1, V(0, .17f, -.02f), 0, -8, 0, V(.13f, floor, .56f), V(-.13f, floor, .56f), default, Grip.Rest, default, Grip.Rest)
                }
            };
            book.driver = new BoardingSO.Seated { hips = V(0, .17f, -.02f), lean = -6, feet = V(.12f, floor, .62f), hands = V(.14f, .3f, .36f), knees = V(.20f, .62f, .55f) };
            book.passenger = new BoardingSO.Seated { hips = V(0, .17f, -.02f), lean = -9, feet = V(.13f, floor, .56f), hands = V(.13f, .24f, .34f), knees = V(.17f, .62f, .55f) };
            book.ducked = new BoardingSO.Seated { hips = V(0, .15f, 0), lean = 40, feet = V(.14f, floor, .50f), hands = V(.10f, .52f, .46f), knees = V(.22f, .6f, .5f) };
        }
    }
}
