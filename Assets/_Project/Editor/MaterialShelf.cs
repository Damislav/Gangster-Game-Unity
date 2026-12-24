using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Editor
{
    /// <summary>
    /// Creates the first version of every HDRP material used by the Blender kit and binds model slots to them by name.
    /// Existing materials are never overwritten, so Inspector edits are safe.
    /// </summary>
    public static class MaterialShelf
    {
        private const string Folder = "Assets/_Project/Art/Materials/";

        /// <summary>Starting recipe for one material. Emission is in nits.</summary>
        private readonly struct Finish
        {
            internal readonly string Name, Map;
            internal readonly int Tint;
            internal readonly float Smooth, Metal, Nits, Metres, Alpha;
            internal Finish(string name, int tint, float smooth = .4f, float metal = 0, string map = null, float metres = 1, float nits = 0, float alpha = 1)
            { Name = name; Tint = tint; Smooth = smooth; Metal = metal; Map = map; Metres = metres; Nits = nits; Alpha = alpha; }
        }

        private static readonly Finish[] finishes =
        {
            // Masonry. Brick variants share one texture set and differ only in tint.
            new("Brick", 0xffffff, map: "Brick", metres: 2.4f), new("Brick Oxblood", 0xc99a90, map: "Brick", metres: 2.4f),
            new("Brick Ochre", 0xffe2b0, map: "Brick", metres: 2.4f), new("Brick Umber", 0xb9aca0, map: "Brick", metres: 2.4f),
            new("Brick Rose", 0xffcdb9, map: "Brick", metres: 2.4f), new("Brick Soot", 0x8f8a88, map: "Brick", metres: 2.4f),
            new("Limestone", 0xffffff, map: "Limestone", metres: 2.4f), new("Terracotta", 0xd9925f, map: "Limestone", metres: 2.4f),
            new("Plaster", 0xe6d3b1, map: "Plaster", metres: 3), new("Sidewalk", 0xffffff, map: "Sidewalk", metres: 6),
            new("Cobbles", 0xffffff, map: "Cobbles", metres: 12), new("Roofing", 0xffffff, map: "Roofing", metres: 8),
            new("River", 0x0b1416, .93f),
            // Painted and stained joinery.
            new("Trim", 0x46584c, .5f, map: "Paint"), new("Cornice", 0x4f5b4e, .45f, map: "Paint"), new("Shopfront", 0x1e3a2f, .68f, map: "Paint"),
            new("Shopfront Wine", 0x4a1a1c, .68f, map: "Paint"), new("Shopfront Navy", 0x1b2c42, .68f, map: "Paint"), new("Shopfront Black", 0x17191b, .72f, map: "Paint"),
            new("Iron", 0x1c2022, .52f, .55f, "Paint"), new("SignBoard", 0x14110f, .62f, map: "Paint"), new("RoadPaint", 0xb9b4a4, .35f, map: "Paint"),
            new("Timber", 0xffffff, map: "Timber", metres: 2), new("TimberDark", 0x8a6a58, map: "Timber", metres: 2), new("Canvas", 0xffffff, map: "Canvas"),
            new("Gilt", 0xe0ac55, .74f, 1), new("Brass", 0xd9a45b, .80f, 1), new("Copper", 0xd9805a, .78f, 1), new("Chrome", 0xd4d8da, .90f, 1),
            // Glass.
            new("Windows", 0xffffff, map: "Windows", nits: 7), new("Skyline", 0xffffff, map: "Skyline", nits: 6), new("Skylight", 0x55686c, .9f, nits: 2),
            new("ShopGlass", 0xc9d6d2, .96f, alpha: .10f), new("ShopGlow", 0xffc37a, .5f, nits: 22), new("CarGlass", 0x10161a, .95f), new("TramGlass", 0xffd9a0, .92f, nits: 8),
            new("BottleGreen", 0x1d4a2b, .93f), new("BottleAmber", 0x7a3d0e, .93f), new("BottleClear", 0xd5e2e0, .95f, alpha: .25f),
            // Lamps.
            new("RingGold", 0xf0bd5e, .3f, nits: 32), new("LampWarm", 0xffbf73, .5f, nits: 240), new("LampPolice", 0x58ff9b, .5f, nits: 110), new("NeonRed", 0xff2a1e, .5f, nits: 90), new("NeonAmber", 0xff9a2e, .5f, nits: 90),
            new("Headlamp", 0xffe3b0, .9f, nits: 260), new("TailLamp", 0xff2412, .8f, nits: 26), new("BulbRed", 0xff3a22, .7f, nits: 90), new("BulbGreen", 0x4dff7a, .7f, nits: 70),
            new("SignalMainRed", 0x2a0604, .8f), new("SignalMainGreen", 0x04200c, .8f), new("SignalCrossRed", 0x2a0604, .8f), new("SignalCrossGreen", 0x04200c, .8f),
            new("Signal Red lit", 0xff2a18, .8f, nits: 130), new("Signal Green lit", 0x2cff7e, .8f, nits: 90),
            // Interiors.
            new("Tile", 0xe9e6da, .78f), new("WallGreen", 0x3f5a49, .3f, map: "Plaster", metres: 3), new("WallWine", 0x5b2226, .34f, map: "Plaster", metres: 3),
            new("WallCream", 0xdcc9a2, .3f, map: "Plaster", metres: 3), new("WallMint", 0xb4cdbd, .42f, map: "Plaster", metres: 3), new("Checker", 0x9c8f7c, .62f, map: "Paint"),
            new("Leather", 0x4a2a1c, .58f, map: "Paint"), new("Velvet", 0x6a1622, .22f, map: "Wool", metres: .25f), new("Baize", 0x1f5b3a, .16f, map: "Wool", metres: .25f),
            new("Burlap", 0xb89a6c, .12f, map: "Wool", metres: .25f), new("CarpetRed", 0x6d1c1e, .14f, map: "Wool", metres: .25f), new("CarpetGold", 0xa57b35, .16f, map: "Wool", metres: .25f),
            new("Fabric", 0x6b5a48, .18f, map: "Wool", metres: .25f), new("LinenWhite", 0xece5d6, .22f), new("LinenBlue", 0x4c6d8e, .22f), new("LinenRed", 0xa02a22, .24f),
            new("GoodsRed", 0xb32a1c, .58f), new("GoodsGreen", 0x4a7a34, .52f), new("GoodsAmber", 0xd98f2b, .52f), new("GoodsCream", 0xe3d4ae, .42f), new("EnamelWhite", 0xe6e4dc, .82f),
            // The mixed street: painted signs, sheet metal, slates, stucco and coloured roofs.
            new("Signs", 0xffffff, .42f, map: "Signs", nits: 5), new("WallAds", 0xe6dfd2, .16f, map: "WallAds"), new("Panes", 0xffffff, map: "Panes", nits: 6),
            new("Corrugated", 0xffffff, map: "Corrugated", metres: 2.4f), new("Slate", 0x7f8894, map: "Slate", metres: 2), new("Verdigris", 0x5f9482, .34f, map: "Paint"),
            new("Gravel", 0xffffff, map: "Gravel", metres: 6), new("Gravel Red", 0xb5705a, map: "Gravel", metres: 6), new("Gravel Green", 0x7f9880, map: "Gravel", metres: 6),
            new("Brownstone", 0xa8705a, map: "Limestone", metres: 2.4f), new("Stucco Cream", 0xe9d9b4, .2f, map: "Plaster", metres: 3), new("Stucco Rose", 0xc98f74, .2f, map: "Plaster", metres: 3),
            new("Glazed White", 0xe8e6dc, .82f, map: "Paint"), new("Black Glass", 0x0b0d10, .94f), new("Coal", 0x131315, .55f, map: "Gravel", metres: 6),
            new("Cornice Brown", 0x54392b, .45f, map: "Paint"), new("Cornice Cream", 0xb3a684, .45f, map: "Paint"), new("Trim Cream", 0xc4b894, .5f, map: "Paint"),
            new("Trim Navy", 0x2a4266, .5f, map: "Paint"), new("Trim Oxblood", 0x5a2320, .5f, map: "Paint"),
            // Vehicles.
            new("Lacquer", 0x0b0c0f, .90f, .1f), new("Lacquer Burgundy", 0x3f0d12, .90f, .1f), new("Lacquer Bottle", 0x0e2a20, .90f, .1f), new("Lacquer Navy", 0x0f1c33, .90f, .1f),
            new("Lacquer Cream", 0xcdbb92, .86f), new("Lacquer Taxi", 0xe0a012, .86f), new("Lacquer White", 0xdedbd0, .86f), new("Lacquer2", 0x1b1714, .88f, .1f),
            new("Rubber", 0x16161a, .30f), new("Whitewall", 0xd8d2c2, .38f), new("Plate", 0x1c2f4c, .6f), new("Tarpaulin", 0x7d745c, .2f, map: "Wool", metres: .25f),
            new("TramRed", 0x7c1a17, .80f, map: "Paint"), new("TramCream", 0xd9c795, .76f, map: "Paint"), new("TrainGreen", 0x1f3d2f, .70f, map: "Paint")
        };

        /// <summary>Find a material in the project library by slot name.</summary>
        public static Material Get(string name) => AssetDatabase.LoadAssetAtPath<Material>(Folder + name + ".mat");

        /// <summary>Create missing materials, then bind every model slot to its library material.</summary>
        [MenuItem("Rossi/Kit/Build materials and bind models")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            foreach (var finish in finishes)
                if (!Get(finish.Name)) AssetDatabase.CreateAsset(Create(finish), Folder + finish.Name + ".mat");
            Signpost(Get("RingGold"));
            AssetDatabase.SaveAssets();
            Bind();
        }

        // Interface markers in the world keep one brightness from golden hour to midnight, so they ignore the camera exposure.
        private static void Signpost(Material marker)
        {
            marker.SetFloat("_UseEmissiveIntensity", 0);       // otherwise HDRP recomputes the colour from its nits
            marker.SetColor("_EmissiveColor", new Color(1.5f, .78f, .20f));
            marker.SetFloat("_EmissiveExposureWeight", 0);
            EditorUtility.SetDirty(marker);
        }

        private static Texture2D Map(string set, string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ModelGuard.Surfaces}{set}_{kind}.png");

        private static Material Create(Finish f)
        {
            var m = new Material(Shader.Find("HDRP/Lit")) { name = f.Name, enableInstancing = true };
            ColorUtility.TryParseHtmlString("#" + f.Tint.ToString("X6"), out var tint);
            tint.a = f.Alpha;
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", f.Smooth);
            m.SetFloat("_Metallic", f.Metal);
            if (f.Map != null) Dress(m, f);
            if (f.Nits > 0) Light(m, f, tint);
            if (f.Alpha < 1) Glaze(m);
            if (f.Map == "WallAds") Wear(m);
            HDMaterial.ValidateMaterial(m);
            return m;
        }

        private static void Dress(Material m, Finish f)
        {
            m.SetTexture("_BaseColorMap", Map(f.Map, "BC"));
            m.SetTexture("_NormalMap", Map(f.Map, "N"));
            var mask = Map(f.Map, "M");
            m.SetTexture("_MaskMap", mask);
            // UVs are in metres, so tiling is the inverse of the tile size.
            foreach (var slot in new[] { "_BaseColorMap", "_NormalMap", "_MaskMap" }) m.SetTextureScale(slot, Vector2.one / f.Metres);
            if (!mask) return;
            // Painted surfaces use the mask only for wear, so remap it around the authored smoothness.
            bool painted = f.Map is "Paint" or "Wool" || f.Name.StartsWith("Wall");
            m.SetFloat("_SmoothnessRemapMin", painted ? f.Smooth * .55f : 0);
            m.SetFloat("_SmoothnessRemapMax", painted ? Mathf.Min(1, f.Smooth * 1.15f) : 1);
            m.SetFloat("_MetallicRemapMin", painted ? f.Metal : 0);
            m.SetFloat("_MetallicRemapMax", painted ? f.Metal : 1);
        }

        private static void Light(Material m, Finish f, Color tint)
        {
            var map = f.Map == null ? null : Map(f.Map, "E");
            var glow = map ? Color.white : tint;
            m.SetTexture("_EmissiveColorMap", map);
            if (map) m.SetTextureScale("_EmissiveColorMap", Vector2.one / f.Metres);
            m.SetFloat("_UseEmissiveIntensity", 1);
            m.SetFloat("_EmissiveIntensityUnit", 0);
            m.SetFloat("_EmissiveIntensity", f.Nits);
            m.SetColor("_EmissiveColorLDR", glow);
            m.SetColor("_EmissiveColor", glow.linear * f.Nits);
            m.SetFloat("_EmissiveExposureWeight", 1);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            if (!map) m.SetColor("_BaseColor", tint * .35f);
        }

        private static void Glaze(Material m)
        {
            m.SetFloat("_SurfaceType", 1);
            m.SetFloat("_BlendMode", 0);
            m.SetFloat("_EnableBlendModePreserveSpecularLighting", 1);
            m.SetFloat("_DoubleSidedEnable", 1);
            m.SetFloat("_ReceivesSSRTransparent", 0);
        }

        // Worn paint: the brick shows where the texture has no paint left.
        private static void Wear(Material m)
        {
            m.SetFloat("_AlphaCutoffEnable", 1);
            m.SetFloat("_AlphaCutoff", .5f);
        }

        /// <summary>Point every imported slot at the library. Reports slots without a matching material.</summary>
        public static void Bind()
        {
            var missing = new HashSet<string>();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelGuard.Models.TrimEnd('/') }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                    var bound = importer.GetExternalObjectMap();
                    bool changed = false;
                    foreach (var slot in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
                    {
                        var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), slot.name);
                        var match = Get(slot.name);
                        if (!match) { missing.Add(slot.name); continue; }
                        if (bound.TryGetValue(id, out var current) && current == match) continue;
                        importer.AddRemap(id, match);
                        changed = true;
                    }
                    if (changed) importer.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            if (missing.Count > 0) Debug.LogWarning("Material slots without a library entry: " + string.Join(", ", missing));
        }
    }
}
