using System.IO;
using System.Linq;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Editor
{
    /// <summary>Turns imported kit models into prefabs with lights, colliders and editable references.</summary>
    internal static class CityKit
    {
        internal const string Root = "Assets/_Project/";
        internal const string Prefabs = Root + "Prefabs/City/";
        private static readonly Color lampTint = new(1f, .78f, .52f), clubTint = new(1f, .30f, .22f), clinicTint = new(.86f, .94f, 1f);

        // ---------------------------------------------------------------- helpers
        internal static GameObject Model(string folder, string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelGuard.Models}{folder}/{name}.fbx");
            return model ? model : throw new FileNotFoundException(folder + "/" + name);
        }

        internal static GameObject Prefab(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");
            return prefab ? prefab : throw new FileNotFoundException(name);
        }

        internal static GameObject Place(GameObject source, Transform parent, Vector3 position, float yaw = 0, float stretch = 1)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
            item.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            if (stretch != 1) item.transform.localScale = new Vector3(stretch, 1, 1);
            return item;
        }

        internal static Transform Node(string name, Transform parent, Vector3 position)
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        internal static GameObject Save(GameObject item, string name)
        {
            Directory.CreateDirectory(Prefabs);
            var asset = PrefabUtility.SaveAsPrefabAsset(item, Prefabs + name + ".prefab");
            Object.DestroyImmediate(item);
            return asset;
        }

        internal static void Solid(GameObject item, Vector3 centre, Vector3 size)
        {
            var box = item.AddComponent<BoxCollider>();
            box.center = centre;
            box.size = size;
        }

        /// <summary>Punctual light in candela, with a fade distance so far blocks cost nothing.</summary>
        internal static Light Lamp(Transform parent, string name, Vector3 at, Color tint, float candela, float range, float cone = 0, bool shadows = false, float fade = 130)
        {
            var node = Node(name, parent, at);
            var data = node.gameObject.AddHDLight(cone > 0 ? LightType.Spot : LightType.Point);
            var light = node.GetComponent<Light>();
            light.lightUnit = LightUnit.Candela;
            light.useColorTemperature = false;
            light.color = tint;
            light.intensity = candela;
            light.range = range;
            if (cone > 0)
            {
                light.spotAngle = cone;
                light.innerSpotAngle = cone * .6f;
                node.localRotation = Quaternion.Euler(90, 0, 0);
            }
            data.fadeDistance = fade;
            data.volumetricDimmer = .7f;
            data.EnableShadows(shadows);
            if (shadows)
            {
                data.SetShadowResolutionOverride(true);
                data.SetShadowResolution(512);
                data.shadowFadeDistance = 70;
            }
            return light;
        }

        /// <summary>Swap named material slots on every LOD, stored as prefab overrides.</summary>
        internal static void Repaint(GameObject item, params (string slot, string finish)[] swaps)
        {
            foreach (var renderer in item.GetComponentsInChildren<MeshRenderer>())
            {
                var set = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < set.Length; i++)
                    foreach (var (slot, finish) in swaps)
                        if (set[i] && set[i].name == slot)
                        {
                            set[i] = MaterialShelf.Get(finish);
                            changed = true;
                            break;
                        }
                if (changed) renderer.sharedMaterials = set;
            }
        }

        // ---------------------------------------------------------------- vehicles
        /// <summary>Build one drivable vehicle prefab with rolling wheels and lamps.</summary>
        internal static GameObject Vehicle(string name, string model, string lacquer, float length, bool emergency = false)
        {
            var root = new GameObject(name);
            var body = Place(Model("Vehicles", model), root.transform, Vector3.zero);
            if (lacquer != null) Repaint(body, ("Lacquer", lacquer));
            var wheels = new[] { "Wheel FL", "Wheel FR", "Wheel RL", "Wheel RR" }.Select(w => body.transform.Find(w)).Where(w => w).ToArray();
            var cones = new Light[2];
            for (int s = 0; s < 2; s++)
            {
                cones[s] = Lamp(root.transform, "Headlamp", new Vector3(s * 1.1f - .55f, .93f, 2.15f), new Color(1, .86f, .62f), 900, 22, 46, false, 80);
                cones[s].transform.localRotation = Quaternion.Euler(7, s * 4 - 2, 0);
                cones[s].enabled = false;
            }
            var beacon = emergency ? Lamp(root.transform, "Beacon", new Vector3(0, 2.15f, .2f), new Color(1, .16f, .10f), 380, 14) : null;
            if (beacon) beacon.enabled = false;
            Solid(root, new Vector3(0, .85f, 0), new Vector3(1.7f, 1.5f, length - .2f));
            root.AddComponent<Motor>().Wire(wheels, length, cones, beacon);
            return Save(root, name);
        }

        /// <summary>Parked car without lights or scripts, with a cull distance.</summary>
        internal static GameObject Parked(string name, string model, string lacquer)
        {
            var root = new GameObject(name);
            var body = Place(Model("Vehicles", model), root.transform, Vector3.zero);
            if (lacquer != null) Repaint(body, ("Lacquer", lacquer));
            Cull(root, .012f);
            Solid(root, new Vector3(0, .75f, 0), new Vector3(1.7f, 1.4f, 4.6f));
            return Save(root, name);
        }

        /// <summary>Hide a detailed object once it covers less than a fraction of the screen height.</summary>
        internal static void Cull(GameObject root, float height)
        {
            if (root.GetComponentInChildren<LODGroup>()) return;
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(height, root.GetComponentsInChildren<Renderer>()) });
            group.RecalculateBounds();
        }

        // ---------------------------------------------------------------- street furniture
        /// <summary>Wrap a prop model in a prefab with a cull distance.</summary>
        internal static GameObject Prop(string name, float cull = .010f)
        {
            var root = new GameObject(name);
            Place(Model("Props", name), root.transform, Vector3.zero);
            if (cull > 0) Cull(root, cull);
            return Save(root, name);
        }

        /// <summary>Two lamp prefabs: one with a real light for nearby blocks, one that only glows for the far grid.</summary>
        internal static void StreetLamps()
        {
            foreach (bool lit in new[] { true, false })
            {
                var root = new GameObject(lit ? "Street lamp" : "Street lamp unlit");
                Place(Model("Props", "Street lamp"), root.transform, Vector3.zero);
                Cull(root, .008f);
                if (lit) Lamp(root.transform, "Lamp light", new Vector3(1.12f, 4.6f, 0), lampTint, 2600, 21, 150);
                Save(root, root.name);
            }
        }

        /// <summary>
        /// Height of the walls with their parapet in metres. Tanks, chimneys and signs on the roof do not count,
        /// or a low house would be framed and clicked as if it were a tower.
        /// </summary>
        internal static float Wall(string name) => name switch
        {
            "Rossi House" => 14, "Distillery" => 9, "Freight depot" => 7.2f, "Precinct" => 8.7f, "Grocery" or "St. Agnes" => 15, "Speakeasy" or "Trattoria" => 11.6f,
            "Shop Tailor" or "Shop Pharmacy" => 15, "Shop Bakery" or "Shop Cigars" or "Shop Hardware" => 11.6f, "Shop Barber" or "Shop Butcher" or "Shop Cafe" => 8.2f,
            _ => throw new System.ArgumentOutOfRangeException(nameof(name), name, "No wall height")
        };

        // ---------------------------------------------------------------- properties
        /// <summary>Enterable business: street floor, removable upper floors, lights, colliders and tactical markers.</summary>
        internal static GameObject Property(string name, BuildingArchetypeSO recipe)
        {
            var root = new GameObject(name);
            var model = Place(Model("Properties", name), root.transform, Vector3.zero);
            var front = root.AddComponent<Front>();
            front.recipe = recipe;
            front.door = Node("Entrance", root.transform, new Vector3(0, 0, -1.62f));
            var upper = model.transform.Find("Upper").gameObject;
            front.roof = upper;
            float top = Wall(name);
            front.sign = Node("Map anchor", root.transform, new Vector3(0, Mathf.Min(top, 15), 2));
            front.highlight = Marker(root.transform);
            var tint = name is "Speakeasy" ? clubTint : name is "St. Agnes" or "Precinct" ? clinicTint : lampTint;
            for (int s = -1; s <= 1; s += 2)
            {
                Lamp(root.transform, "Interior light", new Vector3(s * 3.4f, 3.1f, 4.6f), tint, 210, 9.5f, 0, false, 90);
                Lamp(root.transform, "Shopfront light", new Vector3(s * 4.2f, 3.35f, -1.15f), tint, 190, 9, 0, false, 110);
            }
            Solid(root, new Vector3(0, .067f, 5.5f), new Vector3(15, .134f, 11));
            Solid(root, new Vector3(0, 2, 10.85f), new Vector3(15, 4, .3f));
            for (int s = -1; s <= 1; s += 2)
            {
                Solid(root, new Vector3(s * 7.37f, 2, 5.5f), new Vector3(.26f, 4, 11));
                Solid(root, new Vector3(s * 4.35f, 1.9f, .1f), new Vector3(6.3f, 3.8f, .35f));
            }
            var block = upper.AddComponent<BoxCollider>();      // clicked when the upper floors are visible
            block.center = new Vector3(0, (4 + top) / 2, 5.5f);
            block.size = new Vector3(15, top - 4, 11);
            return Save(root, name);
        }

        private static GameObject Marker(Transform parent)
        {
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            strip.name = "Marked frontage";
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            strip.transform.SetParent(parent, false);
            strip.transform.localPosition = new Vector3(0, .145f, -2.45f);
            strip.transform.localScale = new Vector3(14.6f, .02f, .10f);
            strip.GetComponent<MeshRenderer>().sharedMaterial = MaterialShelf.Get("ShopGlow");
            strip.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            strip.SetActive(false);
            return strip;
        }
    }
}
