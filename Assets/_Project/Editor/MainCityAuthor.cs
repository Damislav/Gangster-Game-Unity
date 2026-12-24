using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static Rossi.Editor.CityKit;
using Random = System.Random;

namespace Rossi.Editor
{
    /// <summary>
    /// Authors MainCity.unity once from the Blender kit. Everything it places is a prefab instance, so the finished scene is
    /// edited by hand and needs no runtime city generator.
    /// </summary>
    public static partial class MainCityAuthor
    {
        /// <summary>Scene written by this tool.</summary>
        public const string Level = Root + "Scenes/MainCity.unity";
        private const string Source = Root + "Scenes/LittleItaly.unity";

        // Street grid in metres. Block pitch leaves a 10.8 m roadway with parking lanes between granite kerbs.
        private const float PitchX = 44, PitchZ = 53.3f, Road = 5.4f, Line = 8.15f;
        private const float HalfX = PitchX / 2 - Line, HalfZ = PitchZ / 2 - Line;
        private const float KerbX = PitchX / 2 - Road, KerbZ = PitchZ / 2 - Road, Walk = .135f;
        private const int Reach = 4;                // city blocks in each direction
        private const int ExtraBays = 14;           // viaduct bays beyond the grid, so trains leave through the skyline

        private static readonly string[] tenements = { "Tenement A", "Tenement B", "Tenement C", "Tenement D", "Tenement E" };
        private static readonly string[] corners = { "Corner A", "Corner B", "Corner C" };
        private static readonly string[] bricks = { "Brick", "Brick Oxblood", "Brick Ochre", "Brick Umber", "Brick Rose", "Brick Soot" };
        private static readonly string[] joinery = { "Shopfront", "Shopfront Wine", "Shopfront Navy", "Shopfront Black" };
        private static readonly string[] parkedCars = { "Parked sedan", "Parked burgundy", "Parked coupe", "Parked bottle", "Parked truck", "Parked cream" };

        /// <summary>Build the prefabs and the MainCity scene.</summary>
        [MenuItem("Rossi/Kit/Author MainCity scene")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().isDirty)
                throw new System.InvalidOperationException("Save the current scene and leave play mode first.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            BuildPrefabs();
            BuildBlocks();
            BuildScene();
        }

        // ---------------------------------------------------------------- prefabs
        private static void BuildPrefabs()
        {
            Vehicle("Sedan", "Sedan", null, 4.7f);
            Vehicle("Sedan burgundy", "Sedan", "Lacquer Burgundy", 4.7f);
            Vehicle("Sedan navy", "Sedan", "Lacquer Navy", 4.7f);
            Vehicle("Coupe", "Coupe", "Lacquer Bottle", 4.7f);
            Vehicle("Coupe cream", "Coupe", "Lacquer Cream", 4.7f);
            Vehicle("Taxi", "Taxi", "Lacquer Taxi", 4.7f);
            Vehicle("Delivery truck", "Delivery truck", "Lacquer Bottle", 5.0f);
            Vehicle("Police car", "Police car", null, 4.7f, true);
            Vehicle("Ambulance", "Ambulance", "Lacquer White", 4.9f, true);
            Parked("Parked sedan", "Sedan", null);
            Parked("Parked burgundy", "Sedan", "Lacquer Burgundy");
            Parked("Parked coupe", "Coupe", null);
            Parked("Parked bottle", "Coupe", "Lacquer Bottle");
            Parked("Parked truck", "Delivery truck", "Lacquer Navy");
            Parked("Parked cream", "Sedan", "Lacquer Cream");
            StreetLamps();
            foreach (var name in new[] { "Hydrant", "Mailbox", "Ash can", "Telephone pole", "Crates", "Cover crates", "Barrels", "Fruit stand", "Newsstand", "Bench", "Cafe table",
                         "Barber pole", "Police barricade", "Flower cart", "Street tree", "Festoon arch", "Manhole", "El station", "Trolley wire", "Crosswalk", "Street rails", "Traffic light" }) Prop(name);
            Prop("Suspension bridge", 0);
            foreach (var guid in AssetDatabase.FindAssets("t:BuildingArchetypeSO", new[] { Root + "Data" }))
            {
                var recipe = AssetDatabase.LoadAssetAtPath<BuildingArchetypeSO>(AssetDatabase.GUIDToAssetPath(guid));
                Property(recipe.name, recipe);
            }
        }

        private static T Pick<T>(Random random, IReadOnlyList<T> from) => from[random.Next(from.Count)];
        private static float Range(Random random, float low, float high) => low + (float)random.NextDouble() * (high - low);

        private static void BuildBlocks()
        {
            for (int i = 0; i < 6; i++) Block("Block " + (char)('A' + i), 100 + i * 17, false, i < 3);
            for (int i = 0; i < 2; i++) Block("Mulberry block " + (i + 1), 700 + i * 31, true, true);
        }

        /// <summary>One city block: sidewalk slab, two rows of houses, infill on the short ends and kerb furniture.</summary>
        private static void Block(string name, int seed, bool open, bool lit)
        {
            var random = new Random(seed);
            var root = new GameObject(name);
            var slab = Place(Model("Props", "Sidewalk block"), root.transform, Vector3.zero);
            slab.name = "Sidewalk";
            Solid(root, new Vector3(0, Walk / 2 - .1f, 0), new Vector3(KerbX * 2, Walk + .2f, KerbZ * 2));
            var houses = Node("Houses", root.transform, Vector3.zero);
            for (int side = -1; side <= 1; side += 2)
            {
                // The open side of a Mulberry block faces the main street. Its two business lots stay empty for the enterable fronts.
                if (open && side < 0)
                {
                    House(houses, random, Pick(random, tenements), new Vector3(-HalfX, 0, 0), 90, 1);
                    continue;
                }
                float lot = HalfZ * 2 / 5;
                for (int k = 0; k < 5; k++)
                    House(houses, random, k is 0 or 4 ? Pick(random, corners) : Pick(random, tenements), new Vector3(side * HalfX, 0, (k - 2) * lot), side < 0 ? 90 : -90, lot / 7);
            }
            House(houses, random, "Infill A", new Vector3(0, 0, HalfZ), 180, 1);
            House(houses, random, "Infill B", new Vector3(0, 0, -HalfZ), 0, 1);
            Furnish(Node("Street furniture", root.transform, new Vector3(0, Walk, 0)), random, open, lit);
            Park(Node("Parked cars", root.transform, Vector3.zero), random, open);
            Save(root, name);
        }

        private static void House(Transform parent, Random random, string model, Vector3 at, float yaw, float stretch)
        {
            var house = Place(Model("Buildings", model), parent, at, yaw, stretch);
            Repaint(house, ("Brick", Pick(random, bricks)), ("Shopfront", Pick(random, joinery)));
            float height = house.GetComponentInChildren<MeshRenderer>().localBounds.max.y - 3;
            float width = model.StartsWith("Infill") ? 5.7f : 7;
            Solid(house, new Vector3(0, height / 2, 5.5f), new Vector3(width, height, 11));
        }

        private static void Furnish(Transform parent, Random random, bool open, bool lit)
        {
            float x = KerbX - .45f, z = KerbZ - .45f;
            var lamp = Prefab(lit ? "Street lamp" : "Street lamp unlit");
            foreach (float at in new[] { -14.5f, 0, 14.5f })
            {
                Place(lamp, parent, new Vector3(x, 0, at + 2), 0);
                Place(lamp, parent, new Vector3(-x, 0, at - 2), 180);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Place(lamp, parent, new Vector3(5 * s, 0, z * s), -90 * s);
                Place(Prefab("Hydrant"), parent, new Vector3(x * s, 0, -9.5f * s), 90);
                Place(Prefab("Ash can"), parent, new Vector3((HalfX + .55f) * s, 0, 4.2f * s), random.Next(360));
                Place(Prefab("Ash can"), parent, new Vector3((HalfX + .55f) * s, 0, 4.9f * s), random.Next(360));
                Place(Prefab("Mailbox"), parent, new Vector3((KerbX - 2.4f) * s, 0, (KerbZ - .6f) * s), s > 0 ? 0 : 180);
                if (!open || s > 0) Place(Prefab("Street tree"), parent, new Vector3(x * s, 0, 8 * s), random.Next(360));
            }
            Place(Prefab("Telephone pole"), parent, new Vector3(x, 0, -KerbZ + 3.4f), -90);
            Place(Prefab("Telephone pole"), parent, new Vector3(-x, 0, KerbZ - 3.4f), 90);
            string[] clutter = { "Crates", "Barrels", "Bench", "Newsstand", "Fruit stand", "Flower cart" };
            for (int k = 0; k < 3; k++)
            {
                string item = Pick(random, clutter);
                bool wall = item is "Fruit stand" or "Newsstand" or "Crates" or "Barrels";
                Place(Prefab(item), parent, new Vector3(wall ? HalfX + 1.0f : x - .3f, 0, -12 + k * 11.5f + Range(random, 0, 3)), wall ? 90 : -90);
            }
        }

        // Parked cars stay off the main street, where cover and freight follow the simulation.
        private static void Park(Transform parent, Random random, bool open)
        {
            for (int side = open ? 1 : -1; side <= 1; side += 2)
                for (int k = 0; k < 5; k++)
                    if (random.NextDouble() < .55)
                        Place(Prefab(Pick(random, parkedCars)), parent, new Vector3(side * (KerbX + 1.12f), 0, -14 + k * 6.6f + Range(random, 0, 1)), side > 0 ? 180 : 0);
        }

        // ---------------------------------------------------------------- scene
        private static void BuildScene()
        {
            AssetDatabase.DeleteAsset(Level);
            if (!AssetDatabase.CopyAsset(Source, Level)) throw new IOException(Level);
            var scene = EditorSceneManager.OpenScene(Level);
            var director = Object.FindAnyObjectByType<LittleItaly>();
            // The old street, shops and trucks belong to the previous art pass. The copy replaces them with the new kit.
            foreach (var front in director.fronts) Object.DestroyImmediate(front.gameObject);
            foreach (var truck in director.vehicles) Object.DestroyImmediate(truck.gameObject);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name.StartsWith("Mulberry Street")) Object.DestroyImmediate(root);
            var city = new GameObject("City").transform;
            Ground(city);
            Blocks(city);
            Street(city);
            Railway(city);
            Horizon(city);
            Businesses(director, city);
            Shops(director, city);
            Life(director, city);
            Evening(director);
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(scene);
            CutawayKit.Build();
            EditorSceneManager.SaveScene(scene);
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != Level).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(Level, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
        }

        // A flat band reads as a marker on the ground. The prototype's round bars looked like a tyre up close.
        private static void SlimRings(LittleItaly director)
        {
            const int Steps = 72;
            const float Inner = .40f, Outer = .435f, Height = .022f;
            string path = Root + "Art/Selection ring.asset";
            var band = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!band) AssetDatabase.CreateAsset(band = new Mesh { name = "Selection ring" }, path);
            band.Clear();
            var points = new Vector3[Steps * 2];
            var triangles = new int[Steps * 6];
            for (int i = 0; i < Steps; i++)
            {
                float a = i * Mathf.PI * 2 / Steps;
                var out2D = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                points[i * 2] = out2D * Inner + Vector3.up * Height;
                points[i * 2 + 1] = out2D * Outer + Vector3.up * Height;
                int a0 = i * 2, a1 = a0 + 1, b0 = (a0 + 2) % points.Length, b1 = b0 + 1;
                (triangles[i * 6], triangles[i * 6 + 1], triangles[i * 6 + 2]) = (a0, b0, a1);
                (triangles[i * 6 + 3], triangles[i * 6 + 4], triangles[i * 6 + 5]) = (a1, b0, b1);
            }
            band.vertices = points;
            band.normals = Enumerable.Repeat(Vector3.up, points.Length).ToArray();
            band.triangles = triangles;
            band.RecalculateBounds();
            EditorUtility.SetDirty(band);
            foreach (var ring in director.rings)
            {
                ring.GetComponentInChildren<MeshFilter>(true).sharedMesh = band;
                var look = ring.GetComponentInChildren<MeshRenderer>(true);
                look.sharedMaterials = new[] { MaterialShelf.Get("RingGold") };
                look.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static Mesh Plane(string name, float width, float depth, int cells)
        {
            string path = Root + "Art/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh) AssetDatabase.CreateAsset(mesh = new Mesh { name = name }, path);
            mesh.Clear();
            mesh.indexFormat = IndexFormat.UInt32;
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            for (int j = 0; j <= cells; j++)
                for (int i = 0; i <= cells; i++)
                {
                    var p = new Vector3((i / (float)cells - .5f) * width, 0, (j / (float)cells - .5f) * depth);
                    points.Add(p);
                    uv.Add(new Vector2(p.x, p.z));          // metres, like every kit model
                    if (i == cells || j == cells) continue;
                    int k = j * (cells + 1) + i;
                    triangles.AddRange(new[] { k, k + cells + 1, k + 1, k + 1, k + cells + 1, k + cells + 2 });
                }
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static GameObject Sheet(Transform parent, string name, Mesh mesh, string finish, Vector3 at)
        {
            var sheet = Node(name, parent, at).gameObject;
            sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
            sheet.AddComponent<MeshRenderer>().sharedMaterial = MaterialShelf.Get(finish);
            return sheet;
        }

        private static void Ground(Transform city)
        {
            float width = PitchX * Reach * 2 + Road * 2, depth = PitchZ * Reach * 2 + Road * 2;
            var road = Sheet(city, "Roadway", Plane("Roadway", width, depth, 24), "Cobbles", Vector3.zero);
            Solid(road, new Vector3(0, -.5f, 0), new Vector3(width, 1, depth));
            Sheet(city, "Outer ground", Plane("Outer ground", 2400, 2400, 12), "Roofing", new Vector3(0, -.6f, 0));
            Sheet(city, "River", Plane("River", 330, 2400, 8), "River", new Vector3(365, -.3f, 0));
        }

        private static void Blocks(Transform city)
        {
            var parent = Node("Blocks", city, Vector3.zero);
            var random = new Random(1931);
            for (int i = -Reach; i < Reach; i++)
                for (int j = -Reach; j < Reach; j++)
                {
                    var at = new Vector3((i + .5f) * PitchX, 0, (j + .5f) * PitchZ);
                    bool main = i is -1 or 0 && j is -1 or 0;
                    bool near = i is >= -2 and <= 1 && j is >= -2 and <= 1;
                    string name = main ? "Mulberry block " + (1 + ((i + j) & 1)) : "Block " + (char)('A' + random.Next(3) + (near ? 0 : 3));
                    Place(Prefab(name), parent, at, main ? (i < 0 ? 180 : 0) : random.Next(2) * 180);
                }
        }

        private static void Street(Transform city)
        {
            var parent = Node("Street", city, Vector3.zero);
            for (int i = -Reach; i < Reach; i++) Place(Prefab("Street rails"), parent, new Vector3((i + .5f) * PitchX, .004f, 0));
            for (int i = -6; i < 6; i++) Place(Prefab("Trolley wire"), parent, new Vector3((i + .5f) * 22, 0, 0));
            foreach (float z in new[] { -PitchZ, 0, PitchZ })
                foreach (float x in new[] { -PitchX, 0, PitchX })
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Place(Prefab("Crosswalk"), parent, new Vector3(x + s * 7.1f, .006f, z));
                        Place(Prefab("Crosswalk"), parent, new Vector3(x, .006f, z + s * 7.1f), 90);
                        Place(Prefab("Traffic light"), parent, new Vector3(x + s * 6.3f, Walk, z + s * 6.3f));
                    }
            foreach (float z in new[] { -44.6f, -9.2f, 9.2f, 44.6f }) Place(Prefab("Festoon arch"), parent, new Vector3(0, Walk * .5f, z));
            foreach (var p in new[] { new Vector3(.4f, .004f, -20), new Vector3(-.6f, .004f, 24), new Vector3(0, .004f, 3.4f), new Vector3(26, .004f, .2f) }) Place(Prefab("Manhole"), parent, p);
        }

        private static void Railway(Transform city)
        {
            var parent = Node("Elevated railway", city, new Vector3(0, 0, -PitchZ));
            float bay = PitchX / 3;
            for (int i = -Reach * 3 - ExtraBays; i < Reach * 3 + ExtraBays; i++) Place(Model("Props", "El viaduct"), parent, new Vector3((i + .5f) * bay + bay / 2, 0, 0));
            Place(Prefab("El station"), parent, new Vector3(18, 0, 0));
            parent.gameObject.AddComponent<Rossi.Gameplay.Overpass>();
        }

        private static void Horizon(Transform city)
        {
            var parent = Node("Skyline", city, Vector3.zero);
            var random = new Random(12);
            string[] towers = { "Tower Deco", "Tower Office", "Tower Slab", "Tower Campanile" };
            var landmark = new Vector3(-60, 0, 560);
            Place(Model("Skyline", "Tower Empire"), parent, landmark, 12);
            float edgeX = PitchX * Reach + 45, edgeZ = PitchZ * Reach + 45;
            for (int k = 0, made = 0; made < 120 && k < 4000; k++)
            {
                var at = new Vector3(Range(random, -620, 760), 0, Range(random, -560, 760));
                bool river = at.x > 180 && at.x < 570;
                bool inside = Mathf.Abs(at.x) < edgeX && Mathf.Abs(at.z) < edgeZ;
                bool railway = Mathf.Abs(at.z + PitchZ) < 34;
                if (river || inside || railway || Vector3.Distance(at, landmark) < 70) continue;
                if (parent.Cast<Transform>().Any(t => Vector3.Distance(t.localPosition, at) < 46)) continue;
                // Towers near the district stay low, so Little Italy reads as a neighbourhood below the financial skyline.
                float ring = Mathf.Max(Mathf.Abs(at.x) / edgeX, Mathf.Abs(at.z) / edgeZ);
                var tower = Place(Model("Skyline", Pick(random, towers)), parent, at, random.Next(4) * 90);
                tower.transform.localScale = new Vector3(1, Mathf.Clamp(.22f + (ring - 1) * .42f, .22f, 1.05f) * Range(random, .7f, 1.15f), 1);
                made++;
            }
            var bridge = Place(Prefab("Suspension bridge"), parent, new Vector3(372, -4, PitchZ * 3), 8);
            bridge.transform.localScale = Vector3.one * .62f;
        }

        // Cover stands exactly where the simulation blocks bullets: one car and two stacks of crates per business.
        private static void Cover(LittleItaly director, Transform parent)
        {
            var sim = CatalogBaker.Open(director.charter, director.fronts);
            var stand = Node("Street cover", parent, Vector3.zero);
            for (int s = 0; s < sim.Catalog.Length; s++)
            {
                if (sim.Catalog[s].Input == MafiaSim.Core.Goods.None) continue;
                var blocks = sim.Obstacles[s];
                Place(Prefab(parkedCars[s % 4]), stand, new Vector3(blocks[0].Centre.X, 0, blocks[0].Centre.Z), sim.Catalog[s].Door.X > 0 ? 0 : 180).name = sim.Catalog[s].Name + " cover car";
                for (int k = 2; k < blocks.Length; k++)
                {
                    var at = blocks[k].Centre;
                    for (int end = -1; end <= 1; end += 2)      // two stacks fill the 3.8 m barrier
                        Place(Prefab("Cover crates"), stand, new Vector3(at.X, Mathf.Abs(at.X) > Road ? Walk : 0, at.Z + end * .95f), 90 * end).name = sim.Catalog[s].Name + " cover crates";
                }
            }
            director.coverPlaced = true;
        }

        private static void Businesses(LittleItaly director, Transform city)
        {
            var parent = Node("Businesses", city, Vector3.zero);
            // Order is the simulation's stable site index.
            (string name, int side, float z)[] plan =
            {
                ("Rossi House", -1, -15.65f), ("Distillery", 1, -15.65f), ("Grocery", -1, 15.65f), ("Speakeasy", 1, 15.65f),
                ("Trattoria", -1, -37.65f), ("Freight depot", 1, -37.65f), ("Precinct", -1, 37.65f), ("St. Agnes", 1, 37.65f)
            };
            director.fronts = plan.Select(p => Place(Prefab(p.name), parent, new Vector3(p.side * Line, 0, p.z), p.side * 90).GetComponent<Front>()).ToArray();
            director.vehicles = Enumerable.Range(0, 4).Select(i =>
                Place(Prefab("Delivery truck"), parent, new Vector3(i == 2 ? 1.8f : -1.8f, 0, -38 + i * 6)).transform).ToArray();
            for (int i = 0; i < director.models.Length; i++) director.models[i].position = new Vector3(-6.3f, Walk, -17 + i * 1.1f);
            SlimRings(director);
            Cover(director, parent);
            // Cafe tables dress the sidewalk of the sit-down restaurant.
            foreach (float z in new[] { -43.4f, -41.4f, -33.6f }) Place(Prefab("Cafe table"), parent, new Vector3(-7.3f, Walk, z), 90);
        }
    }
}
