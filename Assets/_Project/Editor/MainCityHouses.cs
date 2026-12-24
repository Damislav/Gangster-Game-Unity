using System.Collections.Generic;
using System.Linq;
using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static Rossi.Editor.CityKit;

namespace Rossi.Editor
{
    /// <summary>
    /// Turns the ordinary houses round Mulberry Street into addresses with a landlord, so every building of the district can be chosen,
    /// read and worked on. Values changed in the Inspector are kept on later runs.
    /// </summary>
    public static class MainCityHouses
    {
        private readonly struct Entry
        {
            internal readonly float X, Z;
            internal readonly string File, Name, Keeper, Trade;
            internal readonly int Nerve, Fee, Look, Family;

            internal Entry(float x, float z, string file, string name, string keeper, string trade, int nerve, int fee, int look, int family = -1)
            {
                X = x; Z = z; File = file; Name = name; Keeper = keeper; Trade = trade; Nerve = nerve; Fee = fee; Look = look; Family = family;
            }
        }

        // West to east, south to north. The last number is the family that already collects there.
        private static readonly Entry[] entries =
        {
            new(-30.4f, -41.5f, "Baxter 60", "Fusco Rooming House", "Gennaro Fusco", "landlord", 40, 8, 10, 2), new(-30.4f, -34.1f, "Baxter 64", "Baxter Laundry", "Concetta Abate", "laundress", 28, 7, 1, 2),
            new(-30.4f, -26.7f, "Baxter 68", "Casa Pagano", "Rocco Pagano", "landlord", 45, 8, 0, 2), new(-30.4f, -19.3f, "Baxter 72", "Scala Printing Shop", "Ottavio Scala", "printer", 38, 9, 2),
            new(-30.4f, -11.9f, "Baxter 76", "Corner House", "Filomena Longo", "landlady", 32, 7, 3, 0), new(-30.4f, 11.9f, "Baxter 86", "Casa Amato", "Saverio Amato", "landlord", 36, 8, 5, 0),
            new(-30.4f, 19.3f, "Baxter 90", "Cuomo Pool Hall", "Cosimo Cuomo", "pool hall owner", 58, 11, 4), new(-30.4f, 26.7f, "Baxter 94", "Baxter Boarding House", "Assunta Ferri", "landlady", 30, 7, 6),
            new(-30.4f, 34.1f, "Baxter 98", "Goldberg Loans", "Isidore Goldberg", "pawnbroker", 62, 13, 7), new(-30.4f, 41.5f, "Baxter 102", "Sanna Coal Cellar", "Bartolomeo Sanna", "coal dealer", 48, 8, 9),
            new(30.4f, -41.5f, "Mott 59", "Mott Rooming House", "Patrick Doyle", "landlord", 44, 8, 12), new(30.4f, -34.1f, "Mott 63", "Duffy Undertakers", "Cornelius Duffy", "undertaker", 66, 11, 14),
            new(30.4f, -26.7f, "Mott 67", "Casa Marini", "Umberto Marini", "landlord", 42, 8, 8, 1), new(30.4f, -19.3f, "Mott 71", "Rizzi Button Works", "Agata Rizzi", "button maker", 34, 9, 11, 1),
            new(30.4f, -11.9f, "Mott 75", "Mott Corner House", "Fortunato Mazza", "landlord", 38, 8, 0, 1), new(30.4f, 11.9f, "Mott 85", "Kowalski Shoe Repair", "Stanislaw Kowalski", "cobbler", 35, 8, 2),
            new(30.4f, 19.3f, "Mott 89", "Casa Palermo", "Vincenza Palermo", "landlady", 33, 7, 13), new(30.4f, 26.7f, "Mott 93", "Sons of Naples Club", "Domenico Orlando", "club steward", 55, 10, 5),
            new(30.4f, 34.1f, "Mott 97", "Villa Music School", "Arturo Villa", "music teacher", 24, 6, 7), new(30.4f, 41.5f, "Mott 101", "Brennan Boarding House", "Nora Brennan", "landlady", 46, 8, 8),
            new(-22, -39.7f, "Hester 70", "Gatti Stables", "Ercole Gatti", "stableman", 50, 9, 9), new(22, -39.7f, "Hester 92", "Hester Hat Shop", "Esther Katz", "hatter", 30, 8, 3),
            new(-22, 39.7f, "Broome 69", "Broome Dairy", "Antonietta Sala", "dairywoman", 28, 7, 6), new(22, 39.7f, "Broome 91", "Santoro Chandlery", "Ignazio Santoro", "candle maker", 37, 8, 10)
        };

        /// <summary>Give every house of the open district its landlord, door and place in the list of addresses.</summary>
        [MenuItem("Rossi/Kit/Open the houses")]
        public static void Build()
        {
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!city || !city.territory) { Debug.LogWarning("Open MainCity first."); return; }
            var houses = Object.FindObjectsByType<LODGroup>().Where(g => g.TryGetComponent(out Collider wall) && wall.bounds.size.y > 6).ToArray();
            var list = city.shops.Where(s => s && s.shop.kind != MarkKind.Tenement).ToList();
            foreach (var entry in entries)
            {
                var at = new Vector3(entry.X, 0, entry.Z);
                var house = houses.FirstOrDefault(h => Flat(h.GetComponent<Collider>().bounds.center - at) < 1.5f);
                if (!house) { Debug.LogWarning("No house for " + entry.Name); continue; }
                list.Add(Open(house, entry));
            }
            Undo.RecordObject(city, "Open the houses");
            city.shops = list.ToArray();
            Frames(city);
            EditorUtility.SetDirty(city);
            EditorSceneManager.MarkSceneDirty(city.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Addresses beside the businesses: " + list.Count);
        }

        private static float Flat(Vector3 way) => new Vector2(way.x, way.z).magnitude;

        private static ShopFront Open(LODGroup house, in Entry entry)
        {
            // A finished address carries its front on the prefab root, above the model.
            var front = house.GetComponentInParent<ShopFront>();
            if (!front) front = Undo.AddComponent<ShopFront>(house.gameObject);
            front.shop = Asset(entry);
            float top = house.GetComponent<Collider>().bounds.max.y;
            if (!front.door) front.door = Child(house.transform, "Entrance", new Vector3(0, 0, -1.62f));
            if (!front.sign) front.sign = Child(house.transform, "Map anchor", new Vector3(0, Mathf.Min(top, 13), 1));
            EditorUtility.SetDirty(front);
            return front;
        }

        private static Transform Child(Transform parent, string name, Vector3 at)
        {
            var node = Node(name, parent, at);
            Undo.RegisterCreatedObjectUndo(node.gameObject, "Open the houses");
            return node;
        }

        private static ShopSO Asset(in Entry entry)
        {
            const string Folder = Root + "Data/Shops/Houses";
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "Data/Shops", "Houses");
            string path = Folder + "/" + entry.File + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<ShopSO>(path);
            if (asset) return asset;
            asset = ScriptableObject.CreateInstance<ShopSO>();
            (asset.kind, asset.shopName, asset.keeper, asset.trade) = (MarkKind.Tenement, entry.Name, entry.Keeper, entry.Trade);
            (asset.nerve, asset.fee, asset.look, asset.protector) = (entry.Nerve, entry.Fee, entry.Look, entry.Family);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---------------------------------------------------------------- the frame round a chosen building
        private static void Frames(LittleItaly city)
        {
            var kit = new SerializedObject(city);
            Frame(kit.FindProperty("chosenFrame"), "Chosen address", new Color(1, .74f, .30f), .55f, city.transform);
            Frame(kit.FindProperty("hoveredFrame"), "Address under the mouse", new Color(.95f, .92f, .84f), .16f, city.transform);
            kit.ApplyModifiedProperties();
        }

        private static void Frame(SerializedProperty slot, string name, Color tint, float power, Transform parent)
        {
            if (slot.objectReferenceValue) return;
            string path = Prefabs + name + ".prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!prefab) prefab = Model(name, tint, power);
            var item = Place(prefab, parent, Vector3.zero);
            Undo.RegisterCreatedObjectUndo(item, "Open the houses");
            item.SetActive(false);
            slot.objectReferenceValue = item.GetComponent<AddressFrame>();
        }

        private static GameObject Model(string name, Color tint, float power)
        {
            var root = new GameObject(name);
            var bars = new List<Transform>();
            for (int i = 0; i < 12; i++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = i < 4 ? "Ground edge" : i < 8 ? "Roof edge" : "Corner";
                Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(root.transform, false);
                var look = bar.GetComponent<MeshRenderer>();
                look.sharedMaterial = MaterialShelf.Get("ShopGlow");
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
                bars.Add(bar.transform);
            }
            root.AddComponent<AddressFrame>().Wire(bars.ToArray(), tint, power);
            return Save(root, name);
        }
    }
}
