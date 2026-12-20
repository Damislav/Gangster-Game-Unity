using System.Linq;
using Rossi.Bridge;
using Rossi.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Rossi.Editor.CityKit;

namespace Rossi.Editor
{
    /// <summary>Independent shops, and the effects that jobs play on them.</summary>
    public static partial class MainCityAuthor
    {
        private const float SideLot = 22, ShortRow = 8.15f, LongRow = PitchZ / 2;

        // Four shops on Mulberry Street between the businesses, four round the corner on the cross street.
        private static readonly (string name, float x, float z, float yaw)[] parade =
        {
            ("Tailor", -Line, LongRow, -90), ("Barber", Line, LongRow, 90), ("Bakery", -Line, -LongRow, -90), ("Cigars", Line, -LongRow, 90),
            ("Butcher", -SideLot, ShortRow, 0), ("Pharmacy", SideLot, ShortRow, 0), ("Hardware", -SideLot, -ShortRow, 180), ("Cafe", SideLot, -ShortRow, 180)
        };

        private static void Shops(LittleItaly director, Transform city)
        {
            UnderworldKit.Author(director.charter);
            var parent = Node("Shops", city, Vector3.zero);
            var houses = city.GetComponentsInChildren<LODGroup>().Where(g => g.transform.parent && g.transform.parent.name == "Houses").ToArray();
            director.shops = parade.Select(lot =>
            {
                var at = new Vector3(lot.x, 0, lot.z);
                // The shop replaces the anonymous house that the block prefab has on this lot.
                foreach (var house in houses) if (Vector3.Distance(house.transform.position, at) < 1.5f) house.gameObject.SetActive(false);
                return Place(Shop(lot.name), parent, at, lot.yaw).GetComponent<ShopFront>();
            }).ToArray();
        }

        private static GameObject Shop(string name)
        {
            var root = new GameObject("Shop " + name);
            var house = Place(Model("Buildings", "Shop " + name), root.transform, Vector3.zero);
            float top = house.GetComponentInChildren<MeshRenderer>().localBounds.max.y, width = name is "Tailor" or "Barber" or "Bakery" or "Cigars" ? 7 : 5.7f;
            // On the model itself, where the cutaway looks for houses that block the view.
            Solid(house, new Vector3(0, (top - 3) / 2, 5.5f), new Vector3(width, top - 3, 11));
            var front = root.AddComponent<ShopFront>();
            front.shop = UnderworldKit.Shop(name);
            front.door = Node("Entrance", root.transform, new Vector3(0, 0, -1.62f));
            front.sign = Node("Map anchor", root.transform, new Vector3(0, Mathf.Min(top, 13), 1));
            Lamp(root.transform, "Shopfront light", new Vector3(0, 3.35f, -1.15f), new Color(1, .78f, .52f), 190, 9, 0, false, 110);
            return Save(root, root.name);
        }

        private static JobStage Stage(Transform life)
        {
            var stage = Node("Job stage", life, Vector3.zero).gameObject.AddComponent<JobStage>();
            stage.Wire(Blast(), Burning(), Glass(), Boards());
            return stage;
        }

        // ---------------------------------------------------------------- effects
        private static Material Vapour(string name, float glow, float additive, float detail)
        {
            string path = Root + "Art/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(Root + "Art/Shaders/StreetSmoke.shader")) { name = name };
            material.SetFloat("_Glow", glow);
            material.SetFloat("_Additive", additive);
            material.SetFloat("_Detail", detail);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material Flame => Vapour("Flame", 5, .85f, .8f);
        private static Material Smoke => Vapour("Smoke", 1, 0, .85f);

        /// <summary>One emitter. A burst above zero makes a single puff, otherwise particles flow at the given rate.</summary>
        private static ParticleSystem Emitter(Transform parent, string name, Material look, float life, float speed, float size, float rate, int burst,
            float width, Gradient tint, float growth, float gravity)
        {
            var node = Node(name, parent, Vector3.zero);
            var effect = node.gameObject.AddComponent<ParticleSystem>();
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = effect.main;
            main.duration = burst > 0 ? 1 : 5;
            main.loop = burst == 0;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .35f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * growth * .6f, size * growth);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = gravity;
            main.maxParticles = burst > 0 ? burst : Mathf.CeilToInt(rate * life) + 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = effect.emission;
            emission.rateOverTime = rate;
            if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)burst) });
            var source = effect.shape;
            source.shapeType = ParticleSystemShapeType.Sphere;
            source.radius = 1;
            source.scale = new Vector3(width, .45f, .45f);
            var fade = effect.colorOverLifetime;
            fade.enabled = true;
            fade.color = tint;
            var grow = effect.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1 / growth, 1, 1));
            var draw = node.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = look;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.sortMode = ParticleSystemSortMode.Distance;
            return effect;
        }

        private static Gradient Fade(Color from, Color to, float strength)
        {
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(strength, .12f), new GradientAlphaKey(strength * .7f, .5f), new GradientAlphaKey(0, 1) });
            return fade;
        }

        private static ParticleSystem Blast()
        {
            var core = Emitter(null, "Bomb blast", Flame, .95f, 8, 1.7f, 0, 40, .6f, Fade(new Color(1, .62f, .24f), new Color(.75f, .12f, .02f), .95f), 2.2f, -.1f);
            Emitter(core.transform, "Smoke", Smoke, 7, 3.4f, 1.5f, 0, 46, 1.2f, Fade(new Color(.26f, .23f, .21f), new Color(.46f, .44f, .42f), .9f), 3.6f, -.06f);
            Emitter(core.transform, "Sparks", Vapour("Spark", 14, 1, 0), 1.6f, 17, .07f, 0, 90, .4f, Fade(new Color(1, .7f, .3f), new Color(1, .22f, .04f), 1), 1, 1);
            return Keep(core);
        }

        private static ParticleSystem Burning()
        {
            var core = Emitter(null, "Shop fire", Flame, 1.1f, 1.1f, .85f, 34, 0, 1.9f, Fade(new Color(1, .55f, .18f), new Color(.8f, .10f, .01f), .8f), 1.5f, -.26f);
            Emitter(core.transform, "Smoke", Smoke, 6, .7f, 1.3f, 9, 0, 1.7f, Fade(new Color(.22f, .20f, .18f), new Color(.40f, .38f, .36f), .7f), 3, -.13f);
            Lamp(core.transform, "Glow", new Vector3(0, .4f, -1.3f), new Color(1, .46f, .14f), 400, 15, 0, false, 120).enabled = false;
            return Keep(core);
        }

        private static ParticleSystem Glass() =>
            Keep(Emitter(null, "Broken glass", Vapour("Glass dust", 1.1f, .25f, 0), 1.2f, 4.6f, .05f, 0, 110, 1.8f, Fade(new Color(.75f, .85f, .88f), new Color(.5f, .6f, .62f), .9f), 1, 1));

        private static ParticleSystem Keep(ParticleSystem effect) => Save(effect.gameObject, effect.name).GetComponent<ParticleSystem>();

        // A board with texture coordinates in metres, like every other kit model.
        private static Mesh Plank()
        {
            const float Length = 1.8f, Height = .17f, Depth = .03f;
            string path = Root + "Art/Plank.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            mesh = Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
            mesh.name = "Plank";
            mesh.vertices = mesh.vertices.Select(v => Vector3.Scale(v, new Vector3(Length, Height, Depth))).ToArray();
            mesh.uv = mesh.uv.Select(v => new Vector2(v.y * Height, v.x * Length)).ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static GameObject Boards()
        {
            var root = new GameObject("Boarded windows");
            var random = new System.Random(7);
            var board = Plank();
            for (int s = -1; s <= 1; s++)
                for (int k = 0; k < 5; k++)
                {
                    var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(plank.GetComponent<Collider>());
                    plank.transform.SetParent(root.transform, false);
                    plank.transform.localPosition = new Vector3(s * 1.85f, .75f + k * .42f, -.16f - .012f * (k % 2));
                    plank.transform.localRotation = Quaternion.Euler(0, 0, Range(random, -5, 5));
                    plank.transform.localScale = new Vector3(Range(random, .95f, 1.1f), 1, 1);
                    plank.GetComponent<MeshFilter>().sharedMesh = board;
                    plank.GetComponent<MeshRenderer>().sharedMaterial = MaterialShelf.Get("Timber");
                }
            return Save(root, root.name);
        }
    }
}
