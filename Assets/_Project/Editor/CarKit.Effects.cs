using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace Rossi.Editor
{
    /// <summary>First versions of the car effects: particles, flying parts, decals and burned finishes.</summary>
    internal static partial class CarKit
    {
        // ---------------------------------------------------------------- finishes
        private static Material Finish(string name, int colour, float smooth, float metal)
        {
            string path = Finishes + name + ".mat";
            var material = Load<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find("HDRP/Lit")) { name = name, enableInstancing = true };
            material.SetColor("_BaseColor", new Color32((byte)(colour >> 16), (byte)(colour >> 8), (byte)colour, 255));
            material.SetFloat("_Smoothness", smooth);
            material.SetFloat("_Metallic", metal);
            HDMaterial.ValidateMaterial(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material Copy(string name, string original, Action<Material> change)
        {
            string path = Finishes + name + ".mat";
            var material = Load<Material>(path);
            if (material) return material;
            material = new Material(MaterialShelf.Get(original)) { name = name };
            change(material);
            HDMaterial.ValidateMaterial(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Tail lamps shine brighter under braking.
        private static Material Bright() => Copy("Car brake lamp", "TailLamp", m =>
        {
            m.SetFloat("_EmissiveIntensity", 130);
            m.SetColor("_EmissiveColor", new Color(1, .14f, .07f).linear * 130);
        });

        // Clear glass, so the people inside can be seen.
        private static Material Cabin() => Copy("CabinGlass", "ShopGlass", m => m.SetColor("_BaseColor", new Color(.55f, .62f, .62f, .13f)));

        private static Material Vapour(string name, float glow, float additive, float detail)
        {
            string path = Finishes + name + ".mat";
            var material = Load<Material>(path);
            if (material) return material;
            material = new Material(Load<Shader>(CityKit.Root + "Art/Shaders/StreetSmoke.shader")) { name = name };
            material.SetFloat("_Glow", glow);
            material.SetFloat("_Additive", additive);
            material.SetFloat("_Detail", detail);
            material.SetFloat("_Soft", additive > 0 ? .5f : .35f);       // no hard cut where fire and smoke meet the street
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material Flame => Vapour("Car fire", 5.5f, .8f, .9f);
        private static Material Soot => Vapour("Car soot", 1, 0, .95f);
        private static Material Embered => Vapour("Car sparks", 15, 1, 0);

        // ---------------------------------------------------------------- particles
        private static GameObject Effect(string name, Func<ParticleSystem> make)
        {
            var ready = Load<GameObject>(CityKit.Prefabs + name + ".prefab");
            return ready ? ready : CityKit.Save(make().gameObject, name);
        }

        private static Gradient Fade(Color from, Color to, float strength, float rise = .1f, float hold = .5f)
        {
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(strength, rise), new GradientAlphaKey(strength * .7f, hold), new GradientAlphaKey(0, 1) });
            return fade;
        }

        // Puffs per metre close the gaps that a moving source leaves between puffs per second.
        private static void Along(ParticleSystem system, float perMetre, int most = 90)
        {
            var emission = system.emission;
            emission.rateOverDistance = perMetre;
            var main = system.main;
            main.maxParticles = most;
        }

        /// <summary>One emitter. A burst above zero makes a single puff, otherwise particles flow at the given rate.</summary>
        private static ParticleSystem Emitter(Transform parent, string name, Material look, float life, float speed, float size, float rate, int burst, float radius, Gradient tint, float growth, float gravity)
        {
            var node = CityKit.Node(name, parent, Vector3.zero);
            var effect = node.gameObject.AddComponent<ParticleSystem>();
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = effect.main;
            main.duration = burst > 0 ? 1 : 5;
            main.loop = burst == 0;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .6f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * growth * .6f, size * growth);
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.gravityModifier = gravity;
            main.maxParticles = burst > 0 ? burst * 3 : Mathf.CeilToInt(rate * life) + 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = effect.emission;
            emission.rateOverTime = rate;
            if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)burst) });
            var source = effect.shape;
            source.shapeType = ParticleSystemShapeType.Sphere;
            source.radius = radius;
            var fade = effect.colorOverLifetime;
            fade.enabled = true;
            fade.color = tint;
            var grow = effect.sizeOverLifetime;
            grow.enabled = growth != 1;
            grow.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1 / growth, 0, 3), new Keyframe(1, 1, .2f, 0)));
            var spin = effect.rotationOverLifetime;
            spin.enabled = growth != 1;
            spin.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            var draw = node.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = look;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.sortMode = ParticleSystemSortMode.Distance;
            return effect;
        }

        private static void Cone(ParticleSystem effect, float angle, float radius)
        {
            var source = effect.shape;
            (source.shapeType, source.angle, source.radius) = (ParticleSystemShapeType.Cone, angle, radius);
        }

        private static void Drag(ParticleSystem effect, float drag)
        {
            var limit = effect.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100;
            limit.drag = drag;
        }

        // Streaks in the direction of flight instead of round dots.
        private static void Streaks(ParticleSystem effect, float stretch)
        {
            var draw = effect.GetComponent<ParticleSystemRenderer>();
            draw.renderMode = ParticleSystemRenderMode.Stretch;
            draw.velocityScale = stretch;
            draw.lengthScale = 1;
        }

        private static ParticleSystem Blast()
        {
            var fire = Emitter(null, "Car blast", Flame, .95f, 9, 1.5f, 0, 46, .8f, Fade(new Color(1, .70f, .30f), new Color(.62f, .09f, .01f), .95f, .05f, .45f), 2.4f, -.12f);
            Drag(fire, 2.6f);
            fire.emission.SetBursts(new[] { new ParticleSystem.Burst(0, 34), new ParticleSystem.Burst(.11f, 20), new ParticleSystem.Burst(.32f, 14) });
            var flash = Emitter(fire.transform, "Flash", Vapour("Car flash", 16, 1, 0), .13f, 0, 5.5f, 0, 1, .01f, Fade(new Color(1, .86f, .6f), new Color(1, .5f, .2f), 1, .02f), 1.4f, 0);
            flash.GetComponent<ParticleSystemRenderer>().sortingFudge = -4;
            var roll = Emitter(fire.transform, "Rolling smoke", Soot, 5.5f, 6.5f, 1.8f, 0, 30, 1.2f, Fade(new Color(.17f, .11f, .08f), new Color(.27f, .26f, .25f), .5f, .04f, .4f), 3.1f, -.10f);
            Drag(roll, 1.7f);
            var column = Emitter(fire.transform, "Black column", Soot, 6, 4.4f, 1.3f, 9, 0, .6f, Fade(new Color(.08f, .07f, .065f), new Color(.25f, .245f, .24f), .46f, .1f, .45f), 3.4f, -.08f);
            Cone(column, 13, .8f);
            column.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var life = column.main;
            (life.loop, life.duration) = (false, 4);
            var sparks = Emitter(fire.transform, "Sparks", Embered, 1.7f, 19, .055f, 0, 120, .5f, Fade(new Color(1, .74f, .36f), new Color(1, .25f, .05f), 1, .01f, .7f), 1, 1.1f);
            Streaks(sparks, .045f);
            var ring = Emitter(fire.transform, "Dust ring", Soot, 1.9f, 13, .9f, 0, 60, .5f, Fade(new Color(.40f, .36f, .30f), new Color(.34f, .31f, .28f), .5f, .05f, .35f), 3.2f, 0);
            var circle = ring.shape;
            (circle.shapeType, circle.radius, circle.radiusThickness) = (ParticleSystemShapeType.Circle, 1.4f, .1f);
            ring.transform.localPosition = Vector3.down * .5f;
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0);
            Drag(ring, 3.4f);
            var bits = Emitter(fire.transform, "Splinters", Vapour("Car splinters", .06f, 0, 0), 2.2f, 13, .07f, 0, 70, .6f, Fade(Color.white, Color.white, 1, .01f, .9f), 1, 1.3f);
            Bounce(bits);
            CityKit.Lamp(fire.transform, "Flash light", Vector3.up * 1.6f, new Color(1, .66f, .34f), 400, 38, 0, false, 200).enabled = false;
            return fire;
        }

        private static void Bounce(ParticleSystem effect)
        {
            var hit = effect.collision;
            hit.enabled = true;
            hit.type = ParticleSystemCollisionType.World;
            hit.quality = ParticleSystemCollisionQuality.Low;
            (hit.bounce, hit.dampen, hit.lifetimeLoss) = (.3f, .4f, .1f);
        }

        private static ParticleSystem Flames()
        {
            var fire = Emitter(null, "Car flames", Flame, .75f, 1.7f, .42f, 46, 0, .34f, Fade(new Color(1, .60f, .20f), new Color(.75f, .10f, .01f), .85f, .12f, .45f), 1.9f, -.22f);
            var bed = fire.shape;
            bed.scale = new Vector3(1.2f, .3f, 1.6f);
            var sparks = Emitter(fire.transform, "Sparks", Embered, 1.1f, 2.6f, .03f, 9, 0, .3f, Fade(new Color(1, .7f, .3f), new Color(1, .25f, .05f), 1), 1, -.12f);
            Streaks(sparks, .03f);
            return fire;
        }

        private static ParticleSystem Embers()
        {
            var fire = Emitter(null, "Car wreck fire", Flame, .8f, 1, .30f, 15, 0, .5f, Fade(new Color(1, .52f, .16f), new Color(.7f, .09f, .01f), .75f, .15f, .4f), 1.7f, -.16f);
            Emitter(fire.transform, "Smoke", Soot, 5, 1.3f, .6f, 5, 0, .4f, Fade(new Color(.09f, .085f, .08f), new Color(.26f, .255f, .25f), .34f, .15f, .45f), 3.6f, -.12f);
            return fire;
        }

        private static ParticleSystem EngineSmoke()
        {
            var smoke = Emitter(null, "Car engine smoke", Soot, 4, .9f, .5f, 18, 0, .22f, Fade(new Color(.045f, .04f, .04f), new Color(.17f, .165f, .16f), .92f, .06f, .45f), 4, -.07f);
            Along(smoke, 3.5f, 200);
            return smoke;
        }

        private static ParticleSystem Steam()
        {
            var steam = Emitter(null, "Car steam", Soot, 1.7f, 1.5f, .2f, 17, 0, .08f, Fade(new Color(.62f, .63f, .64f), new Color(.55f, .56f, .58f), .6f, .08f, .4f), 4, -.08f);
            Along(steam, 4, 120);
            Cone(steam, 22, .08f);
            steam.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            return steam;
        }

        private static ParticleSystem Exhaust()
        {
            var puff = Emitter(null, "Car exhaust", Soot, 1.3f, .7f, .10f, 9, 0, .02f, Fade(new Color(.34f, .35f, .37f), new Color(.38f, .39f, .41f), .2f, .1f, .4f), 5, -.03f);
            Cone(puff, 9, .02f);
            puff.transform.localRotation = Quaternion.Euler(0, 180, 0);
            return puff;
        }

        private static ParticleSystem Spark()
        {
            var spark = Emitter(null, "Car bullet spark", Embered, .34f, 6.5f, .022f, 0, 13, .02f, Fade(new Color(1, .82f, .5f), new Color(1, .35f, .08f), 1, .01f, .6f), 1, .7f);
            Cone(spark, 38, .01f);
            Streaks(spark, .04f);
            var dust = Emitter(spark.transform, "Paint dust", Soot, .7f, .8f, .07f, 0, 4, .02f, Fade(new Color(.30f, .29f, .28f), new Color(.34f, .33f, .32f), .4f), 3, 0);
            Cone(dust, 25, .02f);
            return spark;
        }

        private static ParticleSystem Glass()
        {
            var glass = Emitter(null, "Car broken glass", Vapour("Glass dust", 1.1f, .25f, 0), 1.1f, 3, .026f, 0, 55, .24f, Fade(new Color(.75f, .85f, .88f), new Color(.5f, .6f, .62f), .9f, .02f, .8f), 1, 1);
            Bounce(glass);
            return glass;
        }

        // ---------------------------------------------------------------- flying parts
        private static Rigidbody Debris()
        {
            var ready = Load<GameObject>(CityKit.Prefabs + "Car flying part.prefab");
            if (ready) return ready.GetComponent<Rigidbody>();
            var root = new GameObject("Car flying part");
            root.AddComponent<MeshFilter>();
            root.AddComponent<MeshRenderer>();
            var box = root.AddComponent<BoxCollider>();
            box.material = Rubbing();
            var body = root.AddComponent<Rigidbody>();
            (body.mass, body.linearDamping, body.angularDamping, body.collisionDetectionMode, body.interpolation) = (20, .08f, .35f, CollisionDetectionMode.ContinuousDynamic, RigidbodyInterpolation.Interpolate);
            var trail = Emitter(root.transform, "Trail", Soot, 1.8f, .3f, .22f, 24, 0, .08f, Fade(new Color(.07f, .06f, .055f), new Color(.2f, .19f, .19f), .55f, .08f, .4f), 3.4f, -.04f);
            var fire = Emitter(trail.transform, "Fire", Flame, .3f, .3f, .09f, 25, 0, .06f, Fade(new Color(1, .55f, .18f), new Color(.7f, .1f, .01f), .6f), 2, -.1f);
            // A fast part leaves a line and not a row of balls.
            Along(trail, 4);
            Along(fire, 9);
            return CityKit.Save(root, root.name).GetComponent<Rigidbody>();
        }

        private static PhysicsMaterial Rubbing()
        {
            string path = Data + "Car part.physicMaterial";
            var material = Load<PhysicsMaterial>(path);
            if (material) return material;
            material = new PhysicsMaterial("Car part") { bounciness = .32f, dynamicFriction = .55f, staticFriction = .6f };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------------------------------------------------------------- decals
        private static GameObject Decal(string name, Vector3 size, float distance, float strength, Func<float, float, Color> paint)
        {
            var ready = Load<GameObject>(CityKit.Prefabs + name + ".prefab");
            if (ready) return ready;
            string path = Finishes + name + ".mat";
            var material = Load<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("HDRP/Decal")) { name = name, enableInstancing = true };
                material.SetTexture("_BaseColorMap", Picture(name, paint));
                material.SetFloat("_DecalBlend", 1);
                material.SetFloat("_AffectNormal", 0);
                material.SetFloat("_AffectMetal", 0);
                material.SetFloat("_Smoothness", .12f);
                material.SetFloat("_MaskBlendSrc", 0);
                HDMaterial.ValidateMaterial(material);
                AssetDatabase.CreateAsset(material, path);
            }
            var node = new GameObject(name);
            var decal = node.AddComponent<DecalProjector>();
            (decal.material, decal.size, decal.pivot, decal.drawDistance, decal.fadeFactor) = (material, size, new Vector3(0, 0, size.z * .5f), distance, strength);
            (decal.startAngleFade, decal.endAngleFade) = (60, 88);
            return CityKit.Save(node, name);
        }

        private static Texture2D Picture(string name, Func<float, float, Color> paint)
        {
            string path = $"{Surfaces}{name.Replace(" ", "")}_BC.png";
            if (!System.IO.File.Exists(path))
            {
                const int size = 256;
                var picture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++) picture.SetPixel(x, y, paint((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1));
                System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                AssetDatabase.ImportAsset(path);
            }
            return Load<Texture2D>(path);
        }

        // Black hole, a ring of bare metal and chipped paint around it.
        private static Color Hole(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y), rough = Mathf.PerlinNoise(x * 4 + 9, y * 4 + 3) * .22f;
            if (r < .34f + rough * .3f) return new Color(.01f, .01f, .01f, 1);
            float bare = Mathf.InverseLerp(.82f, .6f, r + rough);
            return new Color(.44f, .43f, .41f, bare);
        }

        // Two darker shoulders like a real tyre, with small gaps.
        private static Color Rubber(float x, float y)
        {
            float edge = Mathf.InverseLerp(1, .82f, Mathf.Abs(x)), shoulder = .62f + .38f * Mathf.Abs(x);
            float grain = Mathf.Lerp(.72f, 1, Mathf.PerlinNoise(x * 9 + 20, y * 1.3f + 5));
            return new Color(.018f, .017f, .017f, edge * shoulder * grain);
        }

        private static Color Scorch(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y), angle = Mathf.Atan2(y, x);
            float rays = Mathf.PerlinNoise(Mathf.Cos(angle) * 5 + 7, Mathf.Sin(angle) * 5 + 7), cloud = Mathf.PerlinNoise(x * 5 + 31, y * 5 + 11);
            float reach = .45f + .5f * rays;
            return new Color(.016f, .014f, .013f, Mathf.Clamp01((reach - r) * 2.4f + (cloud - .5f) * .5f) * Mathf.InverseLerp(1, .85f, r));
        }
    }
}
