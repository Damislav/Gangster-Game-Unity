using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Rossi.Editor
{
    /// <summary>
    /// Import guardrails for the Blender kit. Applies one set of rules to every model and surface texture, and reports
    /// anything that would hurt the frame budget before it reaches a prefab.
    /// </summary>
    public sealed class ModelGuard : AssetPostprocessor
    {
        /// <summary>Folder watched for exported FBX files.</summary>
        public const string Models = "Assets/_Project/Art/Models/";
        /// <summary>Folder watched for baked PBR texture sets.</summary>
        public const string Surfaces = "Assets/_Project/Art/Surfaces/";

        private const int SlotCap = 40;                 // sub-meshes per renderer before a warning is shown
        private const int TriangleCap = 90000;          // triangles per mesh before a warning is shown
        private const float LargestModel = 1000;        // metres. Anything larger is almost certainly a unit mistake

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Models)) return;
            var model = (ModelImporter)assetImporter;
            model.globalScale = 1;
            model.useFileScale = true;
            model.importCameras = model.importLights = model.importBlendShapes = model.importVisibility = false;
            model.importAnimation = false;
            model.animationType = ModelImporterAnimationType.None;
            model.importNormals = ModelImporterNormals.Import;
            model.importTangents = ModelImporterTangents.CalculateMikk;
            model.meshCompression = ModelImporterMeshCompression.Off;   // compression opens hairline cracks in brick courses
            model.isReadable = false;                                   // keeps one GPU copy instead of a second CPU copy
            model.generateSecondaryUV = false;
            model.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(Models)) return;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                long triangles = Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i)) / 3;
                if (mesh.subMeshCount > SlotCap) context.LogImportWarning($"{renderer.name} uses {mesh.subMeshCount} material slots. The cap is {SlotCap}.");
                if (triangles > TriangleCap) context.LogImportWarning($"{renderer.name} has {triangles:N0} triangles. Add a lower LOD.");
                if (mesh.bounds.size.magnitude > LargestModel) context.LogImportWarning($"{renderer.name} is {mesh.bounds.size.magnitude:N0} m across. Check the export scale.");
            }
            if (!root.TryGetComponent<LODGroup>(out var group)) return;
            // Screen-height switches tuned for the tactical camera: full detail in the street band, flat walls on the map.
            float[] heights = { .20f, .055f, .004f };
            var levels = group.GetLODs();
            for (int i = 0; i < levels.Length; i++) levels[i].screenRelativeTransitionHeight = i == levels.Length - 1 ? heights[2] : heights[i];
            group.SetLODs(levels);
            group.fadeMode = LODFadeMode.None;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Surfaces)) return;
            var texture = (TextureImporter)assetImporter;
            string map = System.IO.Path.GetFileNameWithoutExtension(assetPath).Split('_').Last();
            texture.textureType = map == "N" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            texture.sRGBTexture = map is "BC" or "E";
            texture.mipmapEnabled = true;
            texture.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            texture.anisoLevel = 8;                                     // streets are seen at grazing angles
            texture.maxTextureSize = 4096;
            texture.streamingMipmaps = true;
            texture.textureCompression = TextureImporterCompression.CompressedHQ;
            bool worn = assetPath.Contains("WallAds"), atlas = worn || assetPath.Contains("Blood") || assetPath.Contains("Signs") || assetPath.Contains("Panes");
            texture.alphaIsTransparency = worn || assetPath.Contains("Blood");
            texture.mipMapsPreserveCoverage = worn;                     // distant paint does not wear away in the small mip levels
            texture.wrapMode = atlas ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        }
    }
}
