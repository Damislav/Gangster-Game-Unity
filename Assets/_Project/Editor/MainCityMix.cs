using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Rossi.Editor.CityKit;

namespace Rossi.Editor
{
    /// <summary>
    /// Puts a building of its own on every address round Mulberry Street: saloon, laundry, loft, garage, cinema and so on.
    /// Each one is a prefab in Prefabs/City/Houses that is made once and never overwritten, so it can be changed by hand.
    /// The scene keeps its order of addresses, its shop assets and all other wiring.
    /// </summary>
    public static class MainCityMix
    {
        private const string Homes = Prefabs + "Houses/";
        private const float Lot = 7.4f, Infill = 5.7f, Depth = 11;
        private const float LowestWall = 6.1f;      // the cutaway, the plan and the mouse look for walls of at least six metres

        private readonly struct Address
        {
            internal readonly string File;          // model, prefab and shop asset share this name
            internal readonly float Wall, Glow;     // height of the walls in metres, light in front of the door in candela

            internal Address(string file, float wall, float glow = 0) { File = file; Wall = wall; Glow = glow; }
        }

        // Only places that are open in the evening light up the pavement. Every light costs time.
        private static readonly Address[] addresses =
        {
            new("Baxter 60", 11.6f, 190), new("Baxter 64", 8.2f), new("Baxter 68", 18.4f), new("Baxter 72", 13), new("Baxter 76", 15, 170),
            new("Baxter 86", 18.4f), new("Baxter 90", 8.8f, 170), new("Baxter 94", 10.9f), new("Baxter 98", 11.6f), new("Baxter 102", LowestWall),
            new("Mott 59", 15, 190), new("Mott 63", 8.9f), new("Mott 67", 18.4f), new("Mott 71", 16), new("Mott 75", 15, 190),
            new("Mott 85", LowestWall), new("Mott 89", 11.9f), new("Mott 93", 13.4f, 260), new("Mott 97", 9.2f, 320), new("Mott 101", 15),
            new("Hester 70", 7.2f, 150), new("Hester 92", 11.6f), new("Broome 69", 7.7f), new("Broome 91", 8.7f)
        };

        /// <summary>Replace the anonymous houses of the open district. Safe to run again: finished addresses and prefabs stay as they are.</summary>
        [MenuItem("Rossi/Kit/Mix the buildings")]
        public static void Build()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !city || !city.territory) { Debug.LogWarning("Open MainCity outside play mode first."); return; }
            MaterialShelf.Build();
            var before = Wiring(city);
            var ground = GameObject.Find("City").transform;
            int moved = Move(city, ground);
            if (moved > 0) Clear(city);
            Doorways();
            int blocks = Neighbours();
            Refresh(city, ground);
            Compare(before, Wiring(city));
            Debug.Log($"Mixed buildings: {moved} new, {city.shops.Length} addresses besides the businesses, {blocks} blocks behind them rebuilt.");
        }

        // Light, plan and cutaway follow whatever stands in the scene now.
        private static void Refresh(LittleItaly city, Transform ground)
        {
            Light(city.daylight, ground);
            if (city.plan)
            {
                city.plan.Measure(MainCityAuthor.Outlines(ground, city));
                EditorUtility.SetDirty(city.plan);
            }
            CutawayKit.Build();
            EditorUtility.SetDirty(city);
            EditorSceneManager.MarkSceneDirty(city.gameObject.scene);
        }

        // ---------------------------------------------------------------- the addresses
        private static int Move(LittleItaly city, Transform ground)
        {
            var street = ground.Find("Addresses");
            if (!street) street = Node("Addresses", ground, Vector3.zero);
            int moved = 0;
            for (int i = 0; i < city.shops.Length; i++)
            {
                var old = city.shops[i];
                if (!old || !old.shop) continue;
                int k = System.Array.FindIndex(addresses, a => a.File == old.shop.name);
                if (k < 0) continue;
                var prefab = Home(addresses[k]);
                if (PrefabUtility.GetCorrespondingObjectFromSource(old.gameObject) == prefab) continue;
                city.shops[i] = Settle(prefab, old, street);
                moved++;
            }
            return moved;
        }

        // The new house takes the place, the direction and the shop asset of the old one.
        private static ShopFront Settle(GameObject prefab, ShopFront old, Transform street)
        {
            var house = (GameObject)PrefabUtility.InstantiatePrefab(prefab, street);
            house.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            var front = house.GetComponent<ShopFront>();
            if (front.shop != old.shop) front.shop = old.shop;
            foreach (var anchor in new[] { old.door, old.sign }) if (anchor && anchor.parent == old.transform) Object.DestroyImmediate(anchor.gameObject);
            Object.DestroyImmediate(old);
            return front;
        }

        /// <summary>The prefab of an address. It is only made when it does not exist yet.</summary>
        private static GameObject Home(in Address address)
        {
            string path = Homes + address.File + ".prefab";
            var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (made) return made;
            Directory.CreateDirectory(Homes);
            var root = new GameObject(address.File);
            var house = Place(Model("Buildings", address.File), root.transform, Vector3.zero);
            // On the model itself, where the cutaway looks for houses that block the view.
            Solid(house, new Vector3(0, address.Wall / 2, Depth / 2), new Vector3(Width(address.File), address.Wall, Depth));
            var front = root.AddComponent<ShopFront>();
            front.shop = AssetDatabase.LoadAssetAtPath<ShopSO>(Root + "Data/Shops/Houses/" + address.File + ".asset");
            front.door = Node("Entrance", root.transform, new Vector3(0, 0, -1.62f));
            front.sign = Node("Map anchor", root.transform, new Vector3(0, Mathf.Min(address.Wall, 13), 1));
            if (address.Glow > 0) Lamp(root.transform, "Shopfront light", new Vector3(0, 3.2f, -1.25f), new Color(1, .78f, .52f), address.Glow, 9, 0, false, 90);
            return Save(root, "Houses/" + address.File);
        }

        private static float Width(string model) => model.StartsWith("Hester") || model.StartsWith("Broome") || model.StartsWith("Infill") ? Infill : Lot;

        // The blocks behind Mulberry Street now hold addresses only, so their own anonymous houses go.
        private static void Clear(LittleItaly city)
        {
            foreach (var name in new[] { "Mulberry block 1", "Mulberry block 2" })
            {
                if (InUse(city, name)) { Debug.LogWarning(name + " keeps its houses, because some of them are still addresses."); continue; }
                Rebuild(name, "Houses", houses =>
                {
                    for (int i = houses.childCount - 1; i >= 0; i--) Object.DestroyImmediate(houses.GetChild(i).gameObject);
                });
                var copies = Copies(name).ToArray();
                PrefabUtility.RemoveUnusedOverrides(copies, InteractionMode.AutomatedAction);
            }
        }

        private static bool InUse(LittleItaly city, string block) =>
            Copies(block).Any(copy => city.shops.Any(shop => shop && shop.transform.IsChildOf(copy.transform)));

        private static IEnumerable<GameObject> Copies(string block)
        {
            var prefab = Prefab(block);
            return Object.FindObjectsByType<LittleItaly>().SelectMany(c => c.gameObject.scene.GetRootGameObjects()).SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Select(t => t.gameObject).Where(g => PrefabUtility.IsAnyPrefabInstanceRoot(g) && PrefabUtility.GetCorrespondingObjectFromSource(g) == prefab);
        }

        // Street furniture of the old houses that stood in front of a new door, with its old and its new place along the pavement.
        private static readonly (string block, string item, float from, float to)[] doorways =
        {
            ("Mulberry block 1", "Bench", -9.3f, -5.2f), ("Mulberry block 1", "Fruit stand", 1.3f, -12.1f), ("Mulberry block 1", "Flower cart", 13.4f, 11.1f), ("Mulberry block 1", "Street tree", 8, 4.6f),
            ("Mulberry block 2", "Newsstand", -10.6f, -11.1f), ("Mulberry block 2", "Fruit stand", -.3f, 12.4f), ("Mulberry block 2", "Crates", 11.7f, 10), ("Mulberry block 2", "Street tree", 8, 4.6f)
        };

        // Things that were moved by hand are no longer at the old place, so they stay where they are.
        private static void Doorways()
        {
            foreach (var block in doorways.Select(d => d.block).Distinct())
            {
                var blocking = Prefab(block).transform.Find("Street furniture");
                if (!doorways.Any(d => d.block == block && Stands(blocking, d.item, d.from))) continue;
                Rebuild(block, "Street furniture", props =>
                {
                    foreach (var way in doorways.Where(d => d.block == block))
                    {
                        var item = Stands(props, way.item, way.from);
                        if (item) item.localPosition = new Vector3(item.localPosition.x, item.localPosition.y, way.to);
                    }
                });
            }
        }

        private static Transform Stands(Transform props, string item, float at) =>
            props.Cast<Transform>().FirstOrDefault(t => t.name == item && Mathf.Abs(t.localPosition.z - at) < .1f);

        // Opens a block prefab and touches one group only, so parked cars and call boxes keep their references.
        private static void Rebuild(string block, string group, System.Action<Transform> work)
        {
            string path = Prefabs + block + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                work(root.transform.Find(group));
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---------------------------------------------------------------- the blocks round the district
        // Low shops, workshops and brownstones between the tenements. West side, east side, then the two short ends.
        private static readonly (string block, string[] west, string[] east, string north, string south)[] neighbours =
        {
            ("Block A", new[] { "Corner Dry goods", "Tenement A", "Row Lunch room", "Tenement C", "Corner B" }, new[] { "Corner Vesuvio", "Row Laundry", "Tenement E", "Row Paper boxes", "Corner Fish market" }, "Infill Express", "Infill B"),
            ("Block B", new[] { "Corner Fish market", "Row Brownstone", "Row Brownstone", "Tenement B", "Corner A" }, new[] { "Corner C", "Row Furniture", "Row Lunch room", "Tenement D", "Corner Dry goods" }, "Infill A", "Infill Plumbing"),
            ("Block C", new[] { "Corner Vesuvio", "Row Paper boxes", "Tenement D", "Row Laundry", "Corner C" }, new[] { "Corner B", "Tenement C", "Row Brownstone", "Row Brownstone", "Corner Fish market" }, "Infill B", "Infill Express"),
            ("Block D", new[] { "Corner A", "Row Lunch room", "Row Furniture", "Tenement B", "Corner Dry goods" }, new[] { "Corner Fish market", "Tenement E", "Row Laundry", "Tenement A", "Corner B" }, "Infill Plumbing", "Infill A"),
            ("Block E", new[] { "Corner Dry goods", "Row Brownstone", "Row Brownstone", "Row Paper boxes", "Corner Vesuvio" }, new[] { "Corner C", "Tenement D", "Row Lunch room", "Row Furniture", "Corner A" }, "Infill Express", "Infill B"),
            ("Block F", new[] { "Corner B", "Tenement A", "Row Laundry", "Tenement D", "Corner Fish market" }, new[] { "Corner Dry goods", "Tenement C", "Row Paper boxes", "Row Lunch room", "Corner Vesuvio" }, "Infill A", "Infill Plumbing")
        };

        private static readonly string[] bricks = { "Brick", "Brick Oxblood", "Brick Ochre", "Brick Umber", "Brick Rose", "Brick Soot" };
        private static readonly string[] joinery = { "Shopfront", "Shopfront Wine", "Shopfront Navy", "Shopfront Black" };

        // A block that already holds one of the new workshops has been mixed before and may have been changed by hand.
        private static int Neighbours()
        {
            int rebuilt = 0;
            foreach (var plan in neighbours)
            {
                if (Prefab(plan.block).transform.Find("Houses").Cast<Transform>().Any(t => t.name.StartsWith("Row "))) continue;
                Rebuild(plan.block, "Houses", houses =>
                {
                    for (int i = houses.childCount - 1; i >= 0; i--) Object.DestroyImmediate(houses.GetChild(i).gameObject);
                    var random = new System.Random(plan.block[plan.block.Length - 1] * 31);
                    for (int k = 0; k < 5; k++)
                    {
                        Neighbour(houses, random, plan.west[k], new Vector3(-13.85f, 0, (k - 2) * Lot), 90);
                        Neighbour(houses, random, plan.east[k], new Vector3(13.85f, 0, (k - 2) * Lot), -90);
                    }
                    Neighbour(houses, random, plan.north, new Vector3(0, 0, 18.5f), 180);
                    Neighbour(houses, random, plan.south, new Vector3(0, 0, -18.5f), 0);
                });
                rebuilt++;
            }
            return rebuilt;
        }

        private static void Neighbour(Transform houses, System.Random random, string model, Vector3 at, float yaw)
        {
            // The older models are seven metres wide and are stretched a little to close the row.
            bool narrow = model.StartsWith("Tenement") || model is "Corner A" or "Corner B" or "Corner C";
            var house = Place(Model("Buildings", model), houses, at, yaw, narrow ? Lot / 7 : 1);
            Repaint(house, ("Brick", bricks[random.Next(bricks.Length)]), ("Shopfront", joinery[random.Next(joinery.Length)]));
            float wall = Storeys(model);
            Solid(house, new Vector3(0, wall / 2, Depth / 2), new Vector3(narrow ? 7 : Width(model), wall, Depth));
        }

        private static float Storeys(string model) => model switch
        {
            "Row Lunch room" or "Corner Fish market" => LowestWall, "Row Laundry" or "Infill Plumbing" => 8.2f, "Infill Express" => 8.7f, "Row Brownstone" => 10.9f,
            "Tenement D" or "Infill A" or "Corner Dry goods" => 11.6f, "Row Paper boxes" => 13, "Tenement B" or "Corner B" or "Infill B" or "Row Furniture" or "Corner Vesuvio" => 15,
            _ => 18.4f
        };

        // ---------------------------------------------------------------- light and wiring
        // Shop lights fade in at dusk together with the street lamps, so new ones join the same list.
        private static void Light(Daylight daylight, Transform ground)
        {
            if (!daylight) return;
            var kit = new SerializedObject(daylight);
            var list = kit.FindProperty("lamps");
            var known = new HashSet<Object>();
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                var lamp = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (!lamp) list.DeleteArrayElementAtIndex(i); else known.Add(lamp);
            }
            foreach (var lamp in ground.GetComponentsInChildren<Light>().Where(l => l.name == "Shopfront light" && !known.Contains(l)))
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = lamp;
            }
            kit.ApplyModifiedProperties();
        }

        private static Dictionary<string, string> Wiring(LittleItaly city)
        {
            var found = new Dictionary<string, string>();
            var step = new SerializedObject(city).GetIterator();
            while (step.Next(true))
                if (step.propertyType == SerializedPropertyType.ObjectReference) found[step.propertyPath] = step.objectReferenceValue ? step.objectReferenceValue.name : "nothing";
            return found;
        }

        private static void Compare(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            var lost = before.Where(p => !after.TryGetValue(p.Key, out var now) || now != p.Value)
                .Select(p => p.Key + ": " + p.Value + " > " + (after.TryGetValue(p.Key, out var now) ? now : "gone")).ToArray();
            Debug.Log($"Scene wiring: {before.Count} references before, {after.Count} after, changed: {(lost.Length == 0 ? "none" : string.Join("; ", lost))}");
        }
    }
}
