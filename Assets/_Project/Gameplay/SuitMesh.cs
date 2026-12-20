using System.Collections.Generic;
using UnityEngine;
using Breakwater;

namespace Rossi.Gameplay
{
    internal static class SuitMesh
    {
        // Keep the rigged face, fingers, boots, sleeves and trousers. The source rig
        // also contains disconnected flight equipment, straps, helmet and radio.
        internal static Mesh Tailor(SkinnedMeshRenderer skin,Transform root,Workshop art)
        {
            var mesh=art.Keep(Object.Instantiate(skin.sharedMesh));
            if(mesh.vertexCount!=11764 || mesh.subMeshCount!=2)return mesh;
            mesh.name="Mulberry • tailored silhouette";
            var v=mesh.vertices;
            var groups=new int[v.Length];
            var count=new int[v.Length];
            var centres=new Vector3[v.Length];
            var local=root.worldToLocalMatrix*skin.transform.localToWorldMatrix;
            for(int i=0;i<v.Length;i++)groups[i]=i;
            int Find(int i)
            {
                while(groups[i]!=i)i=groups[i];
                return i;
            }
            var cloth=new List<int>();
            var head=new List<int>();
            var leather=new List<int>();
            var triangles=mesh.triangles;
            for(int i=0;i<triangles.Length;i+=3)
            {
                int id=Find(triangles[i]);
                groups[Find(triangles[i+1])]=id;
                groups[Find(triangles[i+2])]=id;
            }
            for(int i=0;i<v.Length;i++)
            {
                int id=Find(i);
                count[id]++;
                centres[id]+=local.MultiplyPoint3x4(v[i]);
            }
            for(int sub=0;sub<2;sub++)
            {
                var indices=mesh.GetTriangles(sub);
                for(int i=0;i<indices.Length;i+=3)
                {
                    var g=Find(indices[i]);
                    int size=count[g];
                    var p=centres[g]/size;
                    var output=cloth;
                    if(sub==1)
                    {
                        if(size<1000)continue;
                        output=head;
                    }
                    else if(p.y<.21f || (Mathf.Abs(p.x)>.35f && p.z>.27f))output=leather;
                    else if(p.y>1.015f && (size<300 || Mathf.Abs(p.x)<.065f))continue;
                    output.Add(indices[i]);output.Add(indices[i+1]);output.Add(indices[i+2]);
                }
            }
            mesh.subMeshCount=3;
            mesh.SetTriangles(cloth,0);mesh.SetTriangles(head,1);mesh.SetTriangles(leather,2);
            return mesh;
        }
    }
}
