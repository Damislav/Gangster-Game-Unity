using Breakwater;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    // A waist-pinned surface. The two leg chains define a moving collision envelope.
    internal sealed class Hem
    {
        const int U=28,V=10,N=(U+1)*(V+1);
        readonly Transform root;
        readonly Transform[] bones;
        readonly Mesh mesh;
        readonly Vector3[] now=new Vector3[N],before=new Vector3[N],goal=new Vector3[N],render=new Vector3[2*N];
        readonly float length,width,flex;
        readonly bool dress;
        bool seeded;
        float debt;
        internal Hem(Workshop art,Transform parent,Transform[] skeleton,float flex,bool woman,int style,Color tint)
        {
            root=parent;bones=skeleton;dress=woman;this.flex=flex;
            length=woman?.69f+(style%3)*.035f:style%3==0?.565f:.18f;
            width=woman?.166f:.178f;
            var panel=Workshop.Node(dress?"Bias cut skirt":"Vented coat tails",root,default);
            var textile=art.Keep(new Material(art.Tile("Tweed",0x3e4148)));
            textile.SetColor("_BaseColor",(tint*(dress?.56f:.38f)).linear);
            var uv=new Vector2[2*N];
            var index=new int[U*V*12];
            int t=0;
            for(int y=0;y<=V;y++)
            for(int x=0;x<=U;x++)
            {
                int i=y*(U+1)+x;
                uv[i+N]=uv[i]=new Vector2(x*2f/U,y*length*2/V);
                if(x==0 || y==0)continue;
                int a=i-U-2,b=i-U-1,c=i-1;
                index[t++]=a;index[t++]=b;index[t++]=i;
                index[t++]=i;index[t++]=c;index[t++]=a;
                index[t++]=N+a;index[t++]=N+i;index[t++]=N+b;
                index[t++]=N+i;index[t++]=N+a;index[t++]=N+c;
            }
            mesh=art.Keep(new Mesh{name=panel.name,vertices=render,uv=uv,triangles=index});
            mesh.MarkDynamic();
            panel.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            panel.gameObject.AddComponent<MeshRenderer>().sharedMaterial=textile;
            Simulate(.02f,Vector3.zero,Vector3.zero,0);
        }

        Vector3 Local(int i)=>root.InverseTransformPoint(bones[i].position);

        internal void Simulate(float dt,Vector3 velocity,Vector3 acceleration,float turn)
        {
            var hip=Local(0);
            for(int y=0;y<=V;y++)
            {
                float v=y/(float)V;
                float down=length*v;
                var left=Leg(9,down);
                var right=Leg(15,down);
                var centre=Vector3.Lerp(hip+Vector3.up*.132f,(left+right)*.5f,Clamp01(v*4));
                centre.y=Max(.02f,Max(hip.y+.132f-down,centre.y-.05f));
                var span=right-left;
                for(int x=0;x<=U;x++)
                {
                    float angle=(x*2f/U-1)*PI*(dress?1:1-.095f*v);
                    float fold=(dress?.022f:.008f)*Sin(angle*9)*v;
                    float radius=width+fold+v*(dress?.069f:.024f)+.026f*Sin(PI*v);
                    float sx=Sin(angle);
                    float z=-Cos(angle)*(.15f+v*.046f+fold+Abs(span.z)*.35f);
                    goal[y*(U+1)+x]=centre+new Vector3(sx*(radius+Max(0,Abs(span.x)-.2f)*.45f),0,z+sx*span.z*.34f);
                }
            }
            if(!seeded)
            {
                System.Array.Copy(goal,now,N);
                System.Array.Copy(goal,before,N);
                seeded=true;
            }
            const float step=1/90f;
            debt+=Min(dt,.055f);
            var wind=-root.InverseTransformDirection(velocity)*1.8f-acceleration*.42f+Vector3.right*Sin(Time.time*2.7f);
            while(debt>=step)
            {
                debt-=step;
                for(int i=0;i<N;i++)
                {
                    float v=(i/(U+1))/(float)V;
                    var p=now[i];
                    var twist=Vector3.Cross(Vector3.up,goal[i]-hip)*(-turn*.07f);
                    now[i]+=(p-before[i])*.89f+((wind+twist)*v*flex+(goal[i]-p)*148)*step*step;
                    before[i]=p;
                }
                for(int pass=0;pass<3;pass++)
                for(int i=0;i<N;i++)
                {
                    if(i<=U){now[i]=goal[i];continue;}
                    Link(i,i-U-1);
                    if(i%(U+1)!=0)Link(i,i-1);
                    if(dress && i%(U+1)==U)now[i]=now[i-U];
                    float v=(i/(U+1))/(float)V;
                    now[i]=goal[i]+Vector3.ClampMagnitude(now[i]-goal[i],v*length*.19f*flex);
                    now[i].y=Max(.024f,now[i].y);
                }
            }
            for(int i=0;i<N;i++)render[i]=render[i+N]=now[i];
            mesh.vertices=render;
            mesh.RecalculateNormals();
        }

        Vector3 Leg(int index,float depth)
        {
            var top=Local(index)+Vector3.up*.17f;
            var knee=Local(index+1);
            return depth<.58f?Vector3.Lerp(top,knee,depth/.58f):Vector3.Lerp(knee,Local(index+2),(depth-.58f)/.41f);
        }

        void Link(int i,int j)
        {
            var delta=now[i]-now[j];
            float rest=(goal[i]-goal[j]).magnitude;
            var adjust=delta*(1-rest/Max(.0001f,delta.magnitude))*.5f;
            now[i]-=adjust;
            if(j>U)now[j]+=adjust;
        }
    }
}
