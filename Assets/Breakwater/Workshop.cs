using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using static Breakwater.Palette;

namespace Breakwater
{
    // One owner for runtime meshes and materials. Shared by the district, cars and articulated actors.
    internal sealed class Workshop
    {
        readonly Dictionary<(string,int,float,float,float),Material> paints = new();
        readonly List<Object> owned = new();
        public T Keep<T>(T item) where T : Object { owned.Add(item); return item; }
        public void Release()
        {
            foreach (var asset in owned) if (asset) Object.Destroy(asset);
            owned.Clear();
            paints.Clear();
        }
        public Material Paint(int rgb, float smooth=.48f, float metal=0, float glow=0, string map="Enamel")
        {
            var key = (map,rgb,smooth,metal,glow);
            if (paints.TryGetValue(key,out var found)) return found;
            var m = Keep(new Material(Resources.Load<Material>(map)));
            m.name = map+" "+rgb.ToString("X6");
            m.SetColor("_BaseColor",Tint(rgb));
            m.SetFloat("_Smoothness",smooth);
            m.SetFloat("_Metallic",metal);
            if (glow>0) m.SetColor("_EmissiveColor",Tint(rgb).linear*glow);
            paints.Add(key,m);
            return m;
        }
        public Material Tile(string map,int rgb) => Paint(rgb,map:map);
        public Material Chrome => Paint(0xb9c7ce,.86f,.86f);
        public Material Iron => Paint(0x263239,.55f,.65f);
        public Material Rubber => Paint(0x181b1e,.28f);
        public Material Brass => Paint(0xcf9650,.66f,.74f);
        public Material Lamp(int rgb,float glow=25) => Paint(rgb,glow:glow);
        public static Transform Node(string name,Transform parent,Vector3 position,float yaw=0)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=position;
            t.localRotation=Quaternion.Euler(0,yaw,0);
            return t;
        }
        public static Light LightAt(Transform parent,Vector3 p,int rgb,float power,float radius,
            bool shadows=false,float cone=0)
        {
            var t=Node("Practical",parent,p);
            var data=t.gameObject.AddHDLight(cone>0?LightType.Spot:LightType.Point);
            Light l=t.GetComponent<Light>();
            l.color=Tint(rgb);
            l.useColorTemperature=false;
            l.range=radius;
            if(cone>0){ l.spotAngle=cone; l.innerSpotAngle=cone*.62f; }
            l.intensity=power;
            data.SetLightDimmer(1,.48f);
            data.EnableShadows(shadows);
            if(shadows) data.SetShadowResolution(512);
            return l;
        }

        public Batch Group(Transform parent,string name,Vector3 p=default,float yaw=0) =>
            new Batch(this,Node(name,parent,p,yaw));
    }

    // Architectural detail is merged by finish within a block. Distances and texture UVs are in metres.
    internal sealed class Batch
    {
        public readonly Transform root;
        readonly Workshop art;
        readonly Dictionary<Material,List<int>> faces = new();
        readonly List<Vector3> pos = new();
        readonly List<Vector2> uv = new();
        public Batch(Workshop art,Transform root) { this.art=art; this.root=root; }

        List<int> Triangles(Material m)
        {
            if(!faces.TryGetValue(m,out var tris)) faces.Add(m,tris=new List<int>());
            return tris;
        }
        public Mesh Finish(bool cast=true)
        {
            var mesh=art.Keep(new Mesh {name=root.name,indexFormat=pos.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16});
            mesh.SetVertices(pos);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount=faces.Count;
            var mats=new Material[faces.Count];
            int i=0;
            foreach(var pair in faces)
            {
                mats[i]=pair.Key;
                mesh.SetTriangles(pair.Value,i++,false);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=mats;
            if(!cast) renderer.shadowCastingMode=ShadowCastingMode.Off;
            return mesh;
        }

        public BoxCollider Solid(Vector3 p,Vector3 size)
        {
            var col=root.gameObject.AddComponent<BoxCollider>();
            col.center=p;
            col.size=size;
            return col;
        }
        public void Face(Material m,Vector3 center,Vector3 right,Vector3 up)
        {
            int k=pos.Count;
            Vector3 a=center-(right+up)*.5f;
            pos.Add(a); pos.Add(a+right); pos.Add(a+right+up); pos.Add(a+up);
            float s=m.name.StartsWith("Tweed")?2:m.name.StartsWith("Asphalt")?.114f:m.name.StartsWith("Tide")?.06f:.45f;
            var u=new Vector2(right.magnitude*s,0); var v=new Vector2(0,up.magnitude*s);
            uv.Add(default); uv.Add(u); uv.Add(u+v); uv.Add(v);
            Quad(Triangles(m),k,k+1,k+2,k+3);
        }
        static void Quad(List<int> t,int a,int b,int c,int d)
        {
            t.Add(a);t.Add(b);t.Add(c); t.Add(c);t.Add(d);t.Add(a);
        }
        public void Box(Material m,Vector3 p,Vector3 size,bool solid=false,Quaternion rotation=default)
        {
            var x=Vector3.right*size.x; var y=Vector3.up*size.y; var z=Vector3.forward*size.z;
            if(rotation!=default){x=rotation*x;y=rotation*y;z=rotation*z;}
            Face(m,p+z*.5f,x,y); Face(m,p-z*.5f,-x,y);
            Face(m,p+x*.5f,-z,y); Face(m,p-x*.5f,z,y);
            Face(m,p+y*.5f,x,-z); Face(m,p-y*.5f,x,z);
            if(solid) Solid(p,size);
        }
        public void Bar(Material m,Vector3 a,Vector3 b,float width,float depth=0)
        {
            Box(m,(a+b)*.5f,new Vector3(width,(b-a).magnitude,depth==0?width:depth),
                false,Quaternion.FromToRotation(Vector3.up,b-a));
        }

        public readonly struct Ring
        {
            public readonly float y,x,z,shift;
            public Ring(float y,float x,float z,float shift=0){this.y=y;this.x=x;this.z=z;this.shift=shift;}
        }
        public void Round(Material m,Vector3 center,Vector3 size,Quaternion rotation=default,int segments=16)
        {
            var rings=new Ring[11];
            for(int j=0;j<11;j++)
            {
                float a=(j/10f-.5f)*PI;
                rings[j]=new Ring(Sin(a)*size.y*.5f,Max(.001f,Cos(a))*size.x*.5f,Max(.001f,Cos(a))*size.z*.5f);
            }
            Loft(m,center,rings,rotation,segments);
        }
        public void Tube(Material m,Vector3 a,Vector3 b,float radius,int segments=12)
        {
            float h=(b-a).magnitude;
            Loft(m,a,new[]{new Ring(0,radius,radius),new Ring(h,radius,radius)},
                Quaternion.FromToRotation(Vector3.up,b-a),segments);
        }

        // Stacked elliptical or superelliptical cross sections, with separate cap normals.
        public void Loft(Material m,Vector3 origin,Ring[] rings,Quaternion rotation=default,int segments=24,float exponent=1)
        {
            if(rotation==default) rotation=Quaternion.identity;
            int first=pos.Count;
            var t=Triangles(m);
            float Curve(float a)=>Sign(a)*Pow(Abs(a),exponent);
            for(int j=0;j<rings.Length;j++)
            {
                var r=rings[j];
                for(int s=0;s<=segments;s++)
                {
                    float f=(float)s/segments, a=f*2*PI;
                    int k=pos.Count;
                    pos.Add(origin+rotation*new Vector3(Curve(Cos(a))*r.x,r.y,Curve(Sin(a))*r.z+r.shift));
                    uv.Add(new Vector2(f*2,r.y*2));
                    if(j>0 && s>0) Quad(t,k-segments-2,k-1,k,k-segments-1);
                }
            }
            for(int end=0;end<2;end++)
            {
                int offset=first+end*(rings.Length-1)*(segments+1), cap=pos.Count;
                for(int s=0;s<segments;s++)
                {
                    var v=pos[offset+s];
                    pos.Add(v);
                    uv.Add(new Vector2(v.x,v.z));
                    if(s<2)continue;
                    t.Add(cap); t.Add(cap+s-1+end);t.Add(cap+s-end);
                }
            }
        }
    }
}
