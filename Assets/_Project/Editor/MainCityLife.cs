using System.Collections.Generic;
using System.Linq;
using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static Rossi.Editor.CityKit;

namespace Rossi.Editor
{
    /// <summary>Traffic, rail, services and people for the MainCity scene. Everything stays editable in the Hierarchy.</summary>
    public static partial class MainCityAuthor
    {
        private const float LaneSide = 1.8f, TrackSide = 1.6f, DeckTop = 6.32f, ElevatedSide = 1.75f;
        private static readonly string[] trafficPool = { "Sedan", "Taxi", "Coupe", "Sedan burgundy", "Delivery truck", "Sedan navy", "Taxi", "Coupe cream", "Sedan" };

        private static void Life(LittleItaly director, Transform city)
        {
            var life = Node("City life", null, Vector3.zero);
            var signals = Signals(life, city);
            director.traffic = Cars(life, signals);
            director.rails = Rail(life);
            director.services = Services(life);
            var crowd = Node("Crowd", life, Vector3.zero).gameObject.AddComponent<Crowd>();
            crowd.Wire(signals);
            director.crowd = crowd;
            director.table = Meeting(director);
            director.phones = Phones(city);
            ParkedRows(director);
            director.stage = Stage(life);
            director.blood = Node("Blood marks", life, Vector3.zero).gameObject.AddComponent<BloodMarks>();
            director.medics = Node("Medics", life, Vector3.zero).gameObject.AddComponent<MedicStage>();
            director.blood.Wire(BloodPrefab());
            director.cutaway = director.gameObject.AddComponent<Cutaway>();
            director.plan = Plan(city, director);
            director.territory = Territory(life);
        }

        // The table stands just inside the shop window. The capo and the rival take opposite chairs.
        private static SitDownScene Meeting(LittleItaly director)
        {
            var trattoria = director.fronts.First(f => f.recipe.kind == Site.Restaurant);
            var stage = Node("Sit-down", null, Vector3.zero);
            stage.SetParent(trattoria.transform, false);
            var lamp = CityKit.Lamp(stage, "Table lamp", new Vector3(0, 2.75f, 2.6f), new Color(1, .74f, .47f), 400, 6, 118, true, 30);
            lamp.transform.localRotation = Quaternion.Euler(90, 0, 0);
            lamp.enabled = false;
            SitDownScene.Guest Person(float x, float z, float facing, int look, bool seated, int family) =>
                new() { position = new Vector3(x, .134f, z), facing = facing, look = look, seated = seated, family = family };
            var people = new[]
            {
                Person(-.63f, 3.23f, 135, 0, true, 0), Person(-1.45f, 4.1f, 135, 4, false, 0),
                Person(.63f, 1.97f, -45, 5, true, 1), Person(1.5f, 1.15f, -45, 7, false, 1),
                Person(.63f, 1.97f, -45, 10, true, 2), Person(1.5f, 1.15f, -45, 12, false, 2)
            };
            SitDownScene.Shot View(string name, Vector3 target, float yaw, float tilt, float distance, float lens) =>
                new() { name = name, target = target, yaw = yaw, tilt = tilt, distance = distance, lens = lens };
            stage.gameObject.AddComponent<SitDownScene>().Wire(people, new[]
            {
                View("Both at the table", new Vector3(-.55f, 1.12f, 2.6f), 208, 9, 3.4f, 40),
                View("Facing the rival", new Vector3(.25f, 1.28f, 1.75f), 152, 6, 2.5f, 34),
                View("Facing the capo", new Vector3(-.25f, 1.28f, 3.45f), -28, 6, 2.5f, 34)
            }, lamp);
            return stage.GetComponent<SitDownScene>();
        }

        private static TrafficSignals Signals(Transform life, Transform city)
        {
            var lights = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterials.Any(m => m && m.name.StartsWith("Signal"))).Cast<Renderer>().ToArray();
            var plan = Node("Traffic signals", life, Vector3.zero).gameObject.AddComponent<TrafficSignals>();
            plan.Wire(lights, new[] { "SignalMainRed", "SignalMainGreen", "SignalCrossRed", "SignalCrossGreen" }.Select(MaterialShelf.Get).ToArray(),
                MaterialShelf.Get("Signal Red lit"), MaterialShelf.Get("Signal Green lit"));
            return plan;
        }

        /// <summary>Outlines of every house near the district in street metres.</summary>
        internal static Rect[] Outlines(Transform city, LittleItaly director)
        {
            Physics.SyncTransforms();
            var walls = city.GetComponentsInChildren<Collider>().Where(c => c.bounds.size.y > 5 && c.GetComponentInParent<LODGroup>());
            var shops = director.fronts.Select(f => f.GetComponentsInChildren<Renderer>(true).Aggregate(new Bounds(f.transform.position, Vector3.zero), (all, part) => { all.Encapsulate(part.bounds); return all; }));
            return walls.Select(c => c.bounds).Concat(shops).Where(b => Mathf.Abs(b.center.x) < 90 && Mathf.Abs(b.center.z) < 90)
                .Select(b => new Rect(b.min.x, b.min.z, b.size.x, b.size.z)).ToArray();
        }

        // Right-hand traffic. Mulberry Street stays free for families, freight and the feast, so its lanes are closed to ambient cars.
        private static Traffic Cars(Transform life, TrafficSignals signals)
        {
            var lanes = new List<TrafficLane>();
            float endZ = PitchZ * 3 + 8, endX = PitchX * Reach;
            for (int i = -2; i <= 2; i++)
                for (int way = -1; way <= 1; way += 2)
                    lanes.Add(new TrafficLane { start = new Vector3(i * PitchX + way * LaneSide, 0, -way * endZ), end = new Vector3(i * PitchX + way * LaneSide, 0, way * endZ), closed = i == 0 });
            for (int j = -2; j <= 2; j++)
                for (int way = -1; way <= 1; way += 2)
                    lanes.Add(new TrafficLane { start = new Vector3(-way * endX, 0, j * PitchZ - way * LaneSide), end = new Vector3(way * endX, 0, j * PitchZ - way * LaneSide) });
            var parent = Node("Traffic", life, Vector3.zero);
            var cars = Enumerable.Range(0, 34).Select(i => Place(Prefab(trafficPool[i % trafficPool.Length]), parent, new Vector3(i * 6 - 100, 0, -200)).GetComponent<Motor>()).ToArray();
            var traffic = parent.gameObject.AddComponent<Traffic>();
            traffic.Wire(lanes.ToArray(), cars, signals);
            return traffic;
        }

        private static RailService Rail(Transform life)
        {
            var parent = Node("Rail and sky", life, Vector3.zero);
            Transform Car(string model) => Place(Model("Vehicles", model), parent, Vector3.zero).transform;
            float track = PitchX * Reach - 8, elevated = PitchX / 3 * (Reach * 3 + ExtraBays);
            var lines = new List<RailLine>();
            for (int way = -1; way <= 1; way += 2)
            {
                lines.Add(new RailLine
                {
                    name = way > 0 ? "Streetcar east" : "Streetcar west", cars = new[] { Car("Streetcar") }, start = new Vector3(-way * track, 0, -way * TrackSide),
                    end = new Vector3(way * track, 0, -way * TrackSide), spacing = 11.6f, cruise = 7.5f, stop = track - 17, dwell = 7, interval = 14, firstDeparture = way > 0 ? .5f : 9, onRoad = true
                });
                lines.Add(new RailLine
                {
                    name = way > 0 ? "Elevated downtown" : "Elevated uptown", cars = new[] { Car("El motor car"), Car("El coach"), Car("El coach") },
                    start = new Vector3(-way * elevated, DeckTop, -PitchZ - way * ElevatedSide), end = new Vector3(way * elevated, DeckTop, -PitchZ - way * ElevatedSide),
                    spacing = 14, cruise = 15, ease = 1.6f, stop = elevated + way * 18 + 14, dwell = 9, interval = 24, firstDeparture = way > 0 ? 2 : 22
                });
            }
            var plane = Car("Mail plane");
            lines.Add(new RailLine
            {
                name = "Mail plane", cars = new[] { plane }, start = new Vector3(-430, 112, -300), end = new Vector3(420, 124, 260), spacing = 9, cruise = 36, ease = 2,
                interval = 55, firstDeparture = 14, rotor = plane.Find("Propeller")
            });
            var service = parent.gameObject.AddComponent<RailService>();
            service.Wire(lines.ToArray());
            return service;
        }

        private static StreetServices Services(Transform life)
        {
            var parent = Node("Street services", life, Vector3.zero);
            var services = parent.gameObject.AddComponent<StreetServices>();
            services.Wire(Place(Prefab("Police car"), parent, new Vector3(-4.3f, 0, 37.65f)).GetComponent<Motor>(), Place(Prefab("Ambulance"), parent, new Vector3(4.3f, 0, 37.65f)).GetComponent<Motor>());
            return services;
        }

        // The map is painted before post processing, so its borders glow and its edges stay smooth.
        private static TerritoryMap Territory(Transform life)
        {
            string path = Root + "Art/Materials/Territory.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!paint) AssetDatabase.CreateAsset(paint = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "Art/Shaders/Territory.shader")) { name = "Territory" }, path);
            var node = Node("Territory map", life, Vector3.zero).gameObject;
            var volume = node.AddComponent<CustomPassVolume>();
            volume.isGlobal = true;
            volume.injectionPoint = CustomPassInjectionPoint.BeforePostProcess;
            var pass = (FullScreenCustomPass)volume.AddPassOfType<FullScreenCustomPass>();
            pass.name = "Territory";
            pass.fullscreenPassMaterial = paint;
            pass.materialPassName = "Territory";
            pass.fetchColorBuffer = true;
            volume.enabled = false;
            var map = node.AddComponent<TerritoryMap>();
            map.Wire(volume, paint);
            return map;
        }

        // Outlines come from the colliders, so moved or replaced houses show up after the next measurement.
        private static CityPlan Plan(Transform city, LittleItaly director)
        {
            var plan = director.gameObject.AddComponent<CityPlan>();
            plan.Measure(Outlines(city, director));
            return plan;
        }

        // Call boxes on Mulberry Street only. Poles on other streets are scenery.
        private static Transform[] Phones(Transform city) => city.GetComponentsInChildren<Transform>().Where(t =>
            t.name == "Telephone pole" && t.parent && t.parent.name == "Street furniture" && Mathf.Abs(t.position.x) < 8 && Mathf.Abs(t.position.z) < 52).ToArray();

        // The close camera looks through a parked vehicle it stands in, so it has to know them.
        private static void ParkedRows(LittleItaly director)
        {
            var rows = Object.FindObjectsByType<Transform>().Where(t => t.name is "Parked cars" or "Street cover").ToArray();
            var saved = new SerializedObject(director);
            var groups = saved.FindProperty("parkedGroups");
            groups.arraySize = rows.Length;
            for (int i = 0; i < rows.Length; i++) groups.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
            saved.ApplyModifiedPropertiesWithoutUndo();
        }

        private static DecalProjector BloodPrefab()
        {
            string path = Root + "Art/Materials/Blood.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("HDRP/Decal")) { name = "Blood", enableInstancing = true };
                material.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/Surfaces/Blood_BC.png"));
                material.SetColor("_BaseColor", new Color(.95f, .8f, .8f));
                material.SetFloat("_DecalBlend", 1);
                material.SetFloat("_AffectNormal", 0);
                material.SetFloat("_AffectMetal", 0);
                material.SetFloat("_Smoothness", .9f);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_MaskBlendSrc", 0);       // the wet shine follows the blood shape, not the square projection box
            HDMaterial.ValidateMaterial(material);
            EditorUtility.SetDirty(material);
            var node = new GameObject("Blood mark");
            var decal = node.AddComponent<DecalProjector>();
            decal.material = material;
            decal.drawDistance = 90;
            decal.startAngleFade = 60;
            decal.endAngleFade = 90;
            return Save(node, "Blood mark").GetComponent<DecalProjector>();
        }
    }
}
