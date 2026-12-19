using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;

namespace Breakwater.Editor
{
    // Build actual HDRP material assets so the player contains the shader variants used at runtime.
    public static class SurfaceWorkshop
    {
        const string Folder = "Assets/Breakwater/Resources/";
        [MenuItem("Breakwater/Bake surface library")]
        public static void Bake()
        {
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder("Assets/Breakwater", "Resources");
            foreach (string kind in new[] { "Enamel", "Asphalt", "Brick", "Stone", "Tweed", "Tide", "Timber" })
            {
                string path = Folder + kind + ".mat";
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find("HDRP/Lit"));
                    AssetDatabase.CreateAsset(m, path);
                }
                if (kind != "Enamel") Finish(m, kind, path);
                HDMaterial.ValidateMaterial(m);
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }

        static float Grain(int x, int y)
        {
            uint a = (uint)(x * 1973 + y * 9277 + 26699);
            a = (a ^ (a >> 16)) * 0x7feb352du;
            a = (a ^ (a >> 15)) * 0x846ca68bu;
            return (a ^ (a >> 16)) / 4294967295f;
        }

        static float Tile(float x, float y, int cells, int rows)
        {
            float u = x * cells, v = y * rows;
            int a = (int)u, b = (int)v, c = (a + 1) % cells, d = (b + 1) % rows;
            float t = SmoothStep(0, 1, u - a);
            return Lerp(Lerp(Grain(a,b), Grain(c,b), t), Lerp(Grain(a,d), Grain(c,d), t), SmoothStep(0,1,v-b));
        }

        static void Finish(Material m, string kind, string path)
        {
            int n = kind == "Tweed" ? 256 : 512;
            var albedo = new Color32[n*n];
            var packed = new Color32[n*n];
            var normal = new Color32[n*n];
            var height = new float[n*n];
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                int i = y*n+x;
                float u = (float)x/n, v = (float)y/n;
                float grit = Grain(x,y), fines = Tile(u,v,140,140), blotch = Tile(u,v,9,9);
                float soft = Tile(u,v,4,4)*.64f + blotch*.23f + Tile(u,v,27,27)*.1f + fines*.03f;
                float a = .59f + grit*.14f + fines*.11f + soft*.18f, h = grit*.11f + fines*.11f, gloss = .42f;
                if (kind == "Asphalt")
                {
                    float wet = SmoothStep(0,1,(soft-.42f)*12);
                    gloss = Lerp(.62f+grit*.16f,.985f,wet);
                    a = (.33f + grit*.34f + fines*.19f + blotch*.18f) * (1-wet*.54f);
                    h = h*(1.55f-wet*1.5f)+soft*.23f;
                }
                if (kind=="Brick" || kind=="Timber")
                {
                    bool wood = kind=="Timber";
                    float r = v*(wood ? 18 : 20), q = u*(wood ? 2 : 8) + ((int)r%2)*.5f;
                    float joint = SmoothStep(0,1, Min((.5f-Abs(Repeat(q,1)-.5f))*(wood?12:2.5f),
                        .5f-Abs(Repeat(r,1)-.5f))*13f + grit*.23f);
                    float tone = Grain((int)q,(int)r);
                    a *= Lerp(wood?.36f:1.04f, .52f+tone*.49f, joint);
                    if (wood) a *= .74f+Tile(u,v,5,220)*.36f;
                    h = joint*.65f + h*.6f;
                    gloss = wood?.55f:.28f;
                }
                if (kind=="Tweed")
                {
                    float weave = ((x+y*2)%6<3) ? .98f:.75f;
                    a *= weave;
                    h = h*.54f + weave*.08f;
                    gloss = .33f+blotch*.12f;
                }
                if (kind=="Tide")
                {
                    h = Tile(u,v,8,24)*2 + Tile(u,v,21,54)*.98f + Tile(u,v,60,158)*.34f+fines*.09f;
                    a = .54f+soft*.4f;
                    gloss = .94f;
                }
                albedo[i] = new Color(a,a,a,1);
                height[i] = h;
                packed[i] = new Color(.02f, .88f+grit*.12f, .5f, gloss);
            }
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                int i = y*n+x;
                var dir = new Vector3(height[y*n+(x+n-1)%n]-height[y*n+(x+1)%n],
                    height[((y+n-1)%n)*n+x]-height[((y+1)%n)*n+x], 1).normalized;
                normal[i] = new Color(.5f+dir.x*.5f,.5f+dir.y*.5f, .5f+dir.z*.5f,1);
            }
            void Map(string slot, Color32[] pixels, bool linear)
            {
                Texture2D tex = m.GetTexture(slot) as Texture2D;
                if (!tex || AssetDatabase.GetAssetPath(tex)!=path)
                {
                    tex = new Texture2D(n,n,TextureFormat.RGBA32,true,linear) { name=kind+slot, anisoLevel=8 };
                    AssetDatabase.AddObjectToAsset(tex,m);
                }
                tex.SetPixels32(pixels);
                tex.Apply();
                EditorUtility.SetDirty(tex);
                m.SetTexture(slot,tex);
            }
            Map("_BaseColorMap",albedo,false);
            Map("_NormalMap",normal,true);
            Map("_MaskMap",packed,true);
            m.SetFloat("_SmoothnessRemapMin",0);
            m.SetFloat("_SmoothnessRemapMax",1);
            m.SetFloat("_NormalMapSpace",0);
            m.SetFloat("_NormalScale",1);
        }
    }
}
