using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using Random=UnityEngine.Random;

namespace Breakwater
{
    internal sealed class Downpour
    {
        enum Kind { Spark, Fire, Smoke, Tracer, Splash, Ring, Flash }
        struct Fleck
        {
            public Vector3 point,velocity;
            public float size,age,life;
            public Kind kind;
        }
        const int Capacity=5100;
        readonly Vector3[] points=new Vector3[4*Capacity],uv=new Vector3[4*Capacity];
        readonly Color[] tints=new Color[4*Capacity];
        readonly int[] indices=new int[Capacity*6];
        readonly Mesh mesh;
        readonly Fleck[] flecks=new Fleck[1400];
        readonly Vector3[] drops=new Vector3[3200];
        readonly Light[] flares=new Light[6];
        int cursor,index,lightIndex;
        readonly Transform view;
        /// <summary>Share of rain drops to draw, from 0 for a dry street to 1 for a storm.</summary>
        public float Density=1;
        public Downpour(Workshop art,Transform parent,Transform camera)
        {
            view=camera;
            var rain=Node("Rain, wake and powder",parent,default);
            var renderer=rain.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=art.Keep(new Material(Resources.Load<Shader>("Spray")) { name="Storm spray" });
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            mesh=art.Keep(new Mesh {name="Atmospheric effects"});
            mesh.MarkDynamic();
            rain.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            for(int i=0;i<Capacity;i++)
            {
                int k=i*4;
                indices[i*6]=k;indices[i*6+1]=k+1;indices[i*6+2]=k+2;
                indices[i*6+3]=k+2;indices[i*6+4]=k+3;indices[i*6+5]=k;
            }
            for(int i=0;i<drops.Length;i++)drops[i]=new Vector3(Random.value,Random.value,Random.value);
            for(int i=0;i<flares.Length;i++)flares[i]=LightAt(parent,default,Gold,0,9);
        }
        void Add(Kind kind,Vector3 position,Vector3 velocity,float size,float life)
        {
            flecks[cursor++%flecks.Length]=new Fleck{kind=kind,point=position,velocity=velocity,size=size,life=life};
        }
        void Flare(Vector3 point,float intensity,float range)
        {
            Light l=flares[lightIndex++%flares.Length];
            l.transform.position=point;
            l.intensity=intensity;l.range=range;
        }
        public void Shot(Vector3 from,Vector3 to,Vector3 normal,bool hit)
        {
            Flare(from,233,6);
            Add(Kind.Flash,from,default,.31f,.066f);
            Add(Kind.Tracer,(from+to)*.5f,(to-from)*.5f,.017f,.047f);
            for(int i=0;i<6;i++) Add(Kind.Smoke,from,Random.insideUnitSphere*.48f+Vector3.up*.39f,.17f,.43f);
            if(!hit)return;
            Flare(to+normal*.15f,53,3);
            for(int i=0;i<15;i++)Add(Kind.Spark,to,normal*3+Random.insideUnitSphere*5,.026f,Random.Range(.1f,.49f));
            for(int i=0;i<7;i++)Add(Kind.Smoke,to,normal+Random.insideUnitSphere,.29f,.42f);
        }
        public void Blast(Vector3 p)
        {
            Flare(p+Vector3.up*1.52f,7400,24);
            for(int i=0;i<135;i++) Add(Kind.Spark,p,Random.onUnitSphere*Random.Range(4f,17)+Vector3.up*6,.05f,Random.Range(.28f,1.48f));
            for(int i=0;i<40;i++) Add(Kind.Fire,p,Random.insideUnitSphere*6+Vector3.up*4,Random.Range(.65f,2),Random.Range(.38f,1.1f));
            for(int i=0;i<35;i++)Add(Kind.Smoke,p,Random.insideUnitSphere*1.84f+Vector3.up*2.9f,2.1f,Random.Range(1.7f,4.6f));
            Add(Kind.Ring,p+Vector3.up*.16f,default,7,.38f);
        }
        public void Wake(Vector3 p,float speed)
        {
            for(int i=0;i<5;i++)
                Add(Kind.Splash,p,Random.insideUnitSphere*1.4f+Vector3.up*speed*.105f,.034f,.32f);
            Add(Kind.Ring,p,default,.29f,.32f);
        }
        void Card(Vector3 p,Vector3 u,Vector3 v,Color tint,float type=0)
        {
            int k=index*4;
            if(index>=Capacity)return;
            points[k]=p-u-v;points[k+1]=p+u-v;points[k+2]=p+u+v;points[k+3]=p-u+v;
            tints[k]=tints[k+1]=tints[k+2]=tints[k+3]=tint;
            uv[k]=new(-1,-1,type);uv[k+1]=new(1,-1,type);uv[k+2]=new(1,1,type);uv[k+3]=new(-1,1,type);
            index++;
        }
        public void Draw(float dt,float time,Vector3 focus,bool overhead=false)
        {
            index=0;
            Vector3 right=view.right,up=view.up;
            foreach(var l in flares) if(l.intensity>0)l.intensity=l.intensity<.45f?0:l.intensity*Exp(-dt*(l.range>10?5:35));
            var center=overhead?Vector3.Lerp(focus,view.position,.53f):view.position+view.forward*7;
            for(int i=0;i<drops.Length*Density;i++)
            {
                var seed=drops[i];
                float z=center.z+Repeat(seed.z*28+14-center.z,28)-14;
                float x=center.x+Repeat(seed.x*28+time*.88f-center.x,28)-14;
                float floor=overhead?center.y-5:x>11.45f?-.95f:Abs(x)>5.6f?.16f:.021f;
                float y=Repeat(seed.y*11-time*(11+seed.x*4),11);
                Vector3 p=new(x,y+floor,z);
                if(!overhead&&(x < -8.97f||District.Inside(p)||(z<0&&x>9)|| (z>86&&z<95&&y<11))) continue;
                float d=(p-view.position).sqrMagnitude;
                if(d<1.6f)continue;
                Color air=Tint(Mist);
                air.a=Lerp(.29f,.083f,d/145);
                Card(p,right*(.0042f+seed.z*.004f),new Vector3(-.013f,.18f+seed.y*.055f,0),air);
                if(!overhead&&y<1.45f)
                {
                    p.y=floor;
                    float r=(1-y/1.45f)*.143f;
                    Card(p,Vector3.right*r,Vector3.forward*r,Tint(Mist,y*.21f),1);
                }
            }
            for(int i=0;i<flecks.Length;i++)
            {
                ref var f=ref flecks[i];
                if(f.age>=f.life)continue;
                float t=f.age/f.life;
                if(f.kind!=Kind.Tracer)f.point+=f.velocity*dt;
                float size=f.size;
                Vector3 p=f.point;
                switch(f.kind)
                {
                    case Kind.Tracer:
                        Card(p,right*size+up*size*.73f,f.velocity,new Color(4,2,.48f,.65f*(1-t)));
                        break;
                    case Kind.Spark:
                    case Kind.Splash:
                        f.velocity.y-=dt*12;
                        if(p.y<.03f)f.velocity.y=Abs(f.velocity.y)*.33f;
                        Card(p,right*size,f.velocity*.022f,f.kind==Kind.Spark?new Color(9,3,.32f,1-t):Tint(Mist,.61f*(1-t)));
                        break;
                    case Kind.Ring:
                        Card(p,Vector3.right*t*size,Vector3.forward*t*size,Tint(Ivory,.43f*(1-t)),1);
                        break;
                    case Kind.Smoke:
                        float reach=size*(.35f+t*1.32f);
                        Card(p,right*reach,up*reach,new Color(.048f,.054f,.062f,.32f*(1-t)),2);
                        break;
                    default:
                        size*=1-t*t;
                        Card(p,right*size,up*size,new Color(13-12*t,5*(1-t)*(1-t),.19f,1-t),2);
                        break;
                }
                f.age+=dt;
            }
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetColors(tints);
            mesh.SetIndices(indices,0,index*6,MeshTopology.Triangles,0,false);
            mesh.bounds=new Bounds(focus,Vector3.one*450);
        }
    }
}
