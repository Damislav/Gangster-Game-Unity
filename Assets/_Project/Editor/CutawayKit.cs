using System.Collections.Generic;
using System.IO;
using Rossi.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace Rossi.Editor
{
    /// <summary>Makes the second set of house materials, which the camera uses to cut a house open. Run it again after changing house materials.</summary>
    public static class CutawayKit
    {
        private const string Folder = "Assets/_Project/Art/Materials/Cutaway/";

        /// <summary>Create or refresh the cutaway materials of the open scene and wire them to its camera.</summary>
        [MenuItem("Rossi/Kit/Build cutaway materials")]
        public static void Build()
        {
            var cutaway = Object.FindAnyObjectByType<Cutaway>();
            var city = Object.FindAnyObjectByType<LittleItaly>();
            if (!cutaway || !city) { Debug.LogWarning("Open MainCity first."); return; }
            Directory.CreateDirectory(Folder);
            var normal = new List<Material>();
            foreach (var house in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include))
                if (house.TryGetComponent(out Collider wall) && wall.bounds.size.y >= 6) Collect(house.gameObject, normal);
            foreach (var front in city.fronts) Collect(front.roof, normal);
            var shader = Shader.Find("Rossi/Lit Cutaway");
            var open = normal.ConvertAll(material => Twin(material, shader));
            Undo.RecordObject(cutaway, "Cutaway materials");
            cutaway.Wire(normal.ToArray(), open.ToArray(), Lid());
            EditorUtility.SetDirty(cutaway);
            EditorSceneManager.MarkSceneDirty(cutaway.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Cutaway materials: " + normal.Count);
        }

        // A dark square that lies in the cut. Its size is one metre, the camera stretches it over the house.
        private static GameObject Lid()
        {
            const string Prefab = "Assets/_Project/Prefabs/City/Cutaway section.prefab";
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            if (saved) return saved;
            var dark = new Material(Shader.Find("HDRP/Lit")) { name = "Section", enableInstancing = true };
            dark.SetColor("_BaseColor", new Color(.035f, .036f, .04f));
            dark.SetFloat("_Smoothness", .12f);
            AssetDatabase.CreateAsset(dark, Folder + "Section.mat");
            var mesh = new Mesh { name = "Section" };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateTangents();
            AssetDatabase.CreateAsset(mesh, "Assets/_Project/Art/Cutaway section.asset");
            var model = new GameObject("Cutaway section");
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var look = model.AddComponent<MeshRenderer>();
            look.sharedMaterial = dark;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var prefab = PrefabUtility.SaveAsPrefabAsset(model, Prefab);
            Object.DestroyImmediate(model);
            return prefab;
        }

        private static void Collect(GameObject model, List<Material> into)
        {
            foreach (var part in model.GetComponentsInChildren<Renderer>(true))
                foreach (var material in part.sharedMaterials)
                    if (material && material.shader.name == "HDRP/Lit" && !into.Contains(material)) into.Add(material);
        }

        private static Material Twin(Material source, Shader shader)
        {
            string path = Folder + source.name + ".mat";
            var open = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!open) AssetDatabase.CreateAsset(open = new Material(source), path);
            open.CopyPropertiesFromMaterial(source);
            open.SetFloat("_DoubleSidedEnable", 1);             // the inside of the walls becomes the dark section
            HDMaterial.ValidateMaterial(open);
            var words = open.shaderKeywords;
            open.shader = shader;
            open.shaderKeywords = words;
            EditorUtility.SetDirty(open);
            return open;
        }
    }
}
