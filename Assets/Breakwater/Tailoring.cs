using UnityEngine;
using static UnityEngine.Mathf;

namespace Breakwater
{
    // A pleated surface with a pinned top seam. Verlet integration and iterative distance
    // constraints run at a fixed frequency in body space. Hair panels split into narrow locks.
    internal sealed class Tailoring
    {
        const float Step=1f/90;
        readonly int cols,rows;
        readonly bool hair;
        readonly Mesh mesh;
        readonly Vector3[] rest,now,old,verts;
        readonly float[] vertical,horizontal;
        readonly Transform frame;
        Quaternion lastTurn;
        Vector3 lastSpeed;
        float debt;
        public Tailoring(Workshop art,Transform parent,Material surface,bool hair)
        {
            this.hair=hair;
            frame=Workshop.Node(hair?"Marcel waves":"Storm coat",parent,default);
            cols=hair?36:33;
            rows=hair?10:14;
            int n=cols*rows;
            rest=new Vector3[n]; now=new Vector3[n]; old=new Vector3[n];
            vertical=new float[n];horizontal=new float[n];
            verts=new Vector3[n*2];
            var tex=new Vector2[n*2];
            var triangles=new System.Collections.Generic.List<int>();
            for(int y=0;y<rows;y++)
            for(int x=0;x<cols;x++)
            {
                int i=y*cols+x;
                float u=(float)x/(cols-1),v=(float)y/(rows-1);
                float a=PI*(hair?.59f:.96f)*(u*2-1);
                float fold=Sin(a*11)*.013f*v;
                if(hair)
                {
                    float wave=Sin(v*PI*3+u*5)*.021f;
                    rest[i]=new Vector3(Sin(a)*(.127f+v*.033f)+wave,
                        .195f-v*(.337f+Cos(a*7)*.024f),-Cos(a)*(.126f+wave*.52f)-.166f*v+fold);
                }
                else rest[i]=new Vector3(Sin(a)*(.201f+.115f*v+fold),
                    1.15f-.616f*v,-Cos(a)*(.158f+.115f*v+fold)-v*.061f);
                old[i]=now[i]=verts[i]=verts[i+n]=rest[i];
                tex[i]=tex[i+n]=new Vector2(2*u,v);
                if(y>0) vertical[i]=Vector3.Distance(rest[i],rest[i-cols]);
                if(x>0) horizontal[i]=Vector3.Distance(rest[i],rest[i-1]);
                if(x==0||y==0||(hair && x%4==0))continue;
                int p=i-cols-1,q=i-cols,r=i-1;
                triangles.AddRange(new[]{p,q,i,i,r,p,p+n,i+n,q+n,i+n,p+n,r+n});
            }
            mesh=art.Keep(new Mesh {name=frame.name, vertices=verts, uv=tex, triangles=triangles.ToArray()});
            mesh.MarkDynamic();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.bounds=new Bounds(Vector3.up*.6f,Vector3.one*3);
            frame.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            frame.gameObject.AddComponent<MeshRenderer>().sharedMaterial=surface;
            lastTurn=frame.rotation;
        }

        void Link(int i,int j,float length)
        {
            Vector3 d=now[i]-now[j];
            Vector3 correction=d*(1-length/Max(.0001f,d.magnitude));
            if(j<cols)now[i]-=correction;
            else { now[i]-=.5f*correction; now[j]+=.5f*correction; }
        }
        public void Simulate(float dt,Vector3 velocity,float stride)
        {
            if(dt<=0)return;
            debt+=Min(dt,.055f);
            if(debt<Step)return;
            Vector3 local=frame.InverseTransformDirection(velocity);
            Vector3 accel=Vector3.ClampMagnitude(frame.InverseTransformDirection((velocity-lastSpeed)/debt),23);
            float twist=Clamp(DeltaAngle(lastTurn.eulerAngles.y,frame.eulerAngles.y)/debt,-375,375)*Deg2Rad;
            lastTurn=frame.rotation;
            lastSpeed=velocity;
            Vector3 wind=-local*1.28f-accel*.72f+new Vector3(Sin(Time.time*3)*1.3f,-3.6f,-.5f);
            while(debt>=Step)
            {
                debt-=Step;
                for(int i=cols;i<now.Length;i++)
                {
                    Vector3 p=now[i];
                    float f=(float)(i/cols)/(rows-1);
                    Vector3 force=wind-Vector3.Cross(Vector3.up,rest[i])*(twist*8);
                    now[i]+=(p-old[i])*.934f+(force*f+(rest[i]-p)*(hair?186:82))*Step*Step;
                    old[i]=p;
                }
                for(int pass=0;pass<4;pass++)
                for(int i=cols;i<now.Length;i++)
                {
                    Link(i,i-cols,vertical[i]);
                    if(i%cols!=0&&(!hair||i%4!=0)) Link(i,i-1,horizontal[i]);
                    Vector3 p=now[i], anchor=rest[i];
                    float v=(float)(i/cols)/(rows-1);
                    if(!hair)
                    {
                        // Reserve space for the two moving thighs inside the garment.
                        float z=Sign(anchor.x)*stride*v*.28f;
                        Vector2 d=new(p.x-Sign(anchor.x)*.111f,p.z-z);
                        float reach=.111f+v*.029f;
                        if(d.sqrMagnitude<reach*reach)
                        {
                            var delta=d.normalized*reach-d;
                            p+=new Vector3(delta.x,0,delta.y);
                        }
                    }
                    else p.z=Min(p.z,anchor.z+.022f);
                    now[i]=anchor+Vector3.ClampMagnitude(p-anchor,v*(hair?.128f:.32f));
                }
            }
            for(int i=0;i<now.Length;i++) verts[i]=verts[i+now.Length]=now[i];
            mesh.vertices=verts;
            mesh.RecalculateNormals();
        }
    }
}
