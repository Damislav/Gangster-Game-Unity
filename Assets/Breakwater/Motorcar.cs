using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using R = Breakwater.Batch.Ring;

namespace Breakwater
{
    internal sealed class Motorcar
    {
        public readonly Transform Root;
        public readonly BoxCollider Body;
        public readonly Transform[] Wheels = new Transform[4];
        readonly Rigidbody chassis;
        readonly Light[] brakes=new Light[2];
        readonly Transform shell;
        float steer,roll,load,previous;
        public float Speed => chassis ? Vector3.Dot(chassis.linearVelocity,Root.forward) : 0;
        public bool Driven { get; private set; }
        public bool Sliding { get; private set; }

        public Motorcar(Workshop art,Transform parent,Vector3 position,float yaw,int color,bool usable)
        {
            Root=Node(usable?"Mercer Eight":"Parked saloon",parent,position,yaw);
            Body=Root.gameObject.AddComponent<BoxCollider>();
            Body.size=new Vector3(1.95f,1.21f,4.96f);
            Body.center=new Vector3(0,.82f,0);
            if(usable)
            {
                chassis=Root.gameObject.AddComponent<Rigidbody>();
                chassis.mass=1560;
                chassis.constraints=RigidbodyConstraints.FreezePositionY|RigidbodyConstraints.FreezeRotationX|RigidbodyConstraints.FreezeRotationZ;
                chassis.interpolation=RigidbodyInterpolation.Interpolate;
                chassis.isKinematic=true;
            }
            var paint=art.Paint(color,.88f,.49f);
            var silver=art.Chrome;
            var windows=art.Paint(0x132730,.95f,.61f);
            var rim=art.Paint(0xe4ccaa,.36f);
            var b=art.Group(Root,"Coachwork");
            shell=b.root;
            Quaternion along=Quaternion.Euler(90,0,0);
            b.Loft(paint,new(0,.696f,0),new R[]{
                new(-2.51f,.79f,.24f),new(-2.43f,.94f,.31f),new(-2.26f,1.02f,.395f),
                new(-1.5f,1.045f,.4f),new(-1.22f,1.01f,.4f),new(0,.966f,.36f),new(1,.98f,.365f),
                new(1.52f,1.04f,.39f),new(2.22f,1.014f,.34f),new(2.43f,.94f,.29f),new(2.5f,.7f,.25f)},along,32,.46f);
            b.Loft(windows,new(0,0,-.17f),new R[]{
                new(.96f,.936f,1.57f),new(1.07f,.912f,1.48f),new(1.51f,.744f,.94f,-.076f),new(1.57f,.709f,.84f,-.093f)},default,40,.35f);
            b.Loft(silver,new(0,0,-.25f),new R[]{new(1.50f,.79f,.99f),new(1.54f,.79f,.98f)},default,40,.38f);
            b.Loft(paint,new(0,0,-.25f),new R[]{new(1.536f,.8f,1),new(1.596f,.76f,.94f),new(1.66f,.62f,.78f),new(1.675f,.27f,.47f)},default,40,.48f);
            b.Round(paint,new(0,1.013f,1.51f),new(1.56f,.2f,1.82f),default,32);
            b.Bar(silver,new(0,1.14f,1.3f),new(0,1.065f,2.38f),.034f);
            b.Round(art.Brass,new(0,1.108f,2.25f),new(.058f,.105f,.21f));
            b.Box(art.Rubber,new(0,.688f,2.49f),new(1.37f,.421f,.072f));
            for(int j=-7;j<=7;j++) b.Box(silver,new(j*.09f,.69f,2.537f),new(.038f,.411f,.052f));
            for(int s=-1;s<=1;s+=2)
            {
                b.Box(silver,new(0,.463f,s*2.502f),new(1.94f,.153f,.16f));
                b.Box(rim,new(0,.544f,s*2.599f),new(.46f,.185f,.026f));
                for(int j=-2;j<3;j++) b.Box(art.Iron,new(j*.071f,.543f,s*2.617f),new(.046f,.105f,.01f));
                b.Bar(silver,new(s*.973f,.91f,-2.36f),new(s*.99f,.838f,2.3f),.039f);
                b.Bar(silver,new(s*.964f,.42f,-1.13f),new(s*.964f,.42f,1.09f),.042f);
                b.Bar(silver,new(s*.89f,1.054f,1.23f),new(s*.73f,1.528f,.568f),.061f);
                b.Bar(silver,new(s*.92f,1.045f,-.47f),new(s*.768f,1.53f,-.46f),.059f);
                b.Bar(paint,new(s*.863f,1.01f,-1.55f),new(s*.737f,1.52f,-1.03f),.16f);
                b.Box(silver,new(s*.98f,.916f,-.38f),new(.053f,.042f,.21f));
                b.Bar(silver,new(s*.91f,1.05f,.83f),new(s*1.082f,1.19f,.81f),.037f);
                b.Round(silver,new(s*1.082f,1.19f,.81f),new(.172f,.164f,.088f));
                b.Round(paint,new(s*.79f,.81f,1.87f),new(.51f,.58f,1.34f));
                b.Tube(silver,new(s*.79f,.84f,2.39f),new(s*.79f,.84f,2.51f),.194f,24);
                b.Round(art.Lamp(Ivory,52),new(s*.79f,.84f,2.518f),new(.32f,.32f,.098f));
                b.Tube(silver,new(s*.839f,.833f,-2.35f),new(s*.839f,.833f,-2.5f),.137f,20);
                b.Round(art.Lamp(Red,30),new(s*.839f,.83f,-2.52f),new(.216f,.215f,.141f));
                b.Tube(art.Iron,new(s*.618f,.292f,-2.22f),new(s*.618f,.292f,-2.546f),.057f);
                if(usable)
                {
                    var beam=LightAt(Root,new(s*.79f,.86f,2.61f),Ivory,1600,29,true,49);
                    beam.transform.localRotation=Quaternion.Euler(8,s*4,0);
                    brakes[s<0?0:1]=LightAt(Root,new(s*.84f,.83f,-2.68f),Red,21,4);
                }
                for(int k=-1;k<=1;k+=2)
                {
                    int i=(s+1)+(k+1)/2;
                    var tire=art.Group(Root,"Whitewall",new(.94f*s,.38f,k*1.561f));
                    Wheels[i]=tire.root;
                    void Disc(Material mat,float inner,float outer,float r)=>tire.Tube(mat,new(s*inner,0,0),new(s*outer,0,0),r,32);
                    Disc(art.Rubber,-.145f,.135f,.381f);
                    Disc(rim,.135f,.139f,.302f);
                    Disc(art.Rubber,.139f,.142f,.234f);
                    Disc(silver,.142f,.165f,.205f);
                    tire.Round(paint,new(.166f*s,0,0),new(.074f,.33f,.33f));
                    Disc(silver,.19f,.212f,.074f);
                    for(int j=0;j<6;j++)
                    {
                        float a=j*PI/3;
                        tire.Round(silver,new(.195f*s,.11f*Sin(a),.11f*Cos(a)),Vector3.one*.031f,default,6);
                    }
                    tire.Finish();
                }
            }
            b.Finish();
        }
        public void Occupy(bool active)
        {
            if(!active)
            {
                chassis.linearVelocity=Vector3.zero;
                chassis.angularVelocity=Vector3.zero;
                chassis.collisionDetectionMode=CollisionDetectionMode.Discrete;
                shell.localRotation=Quaternion.identity;
                foreach(var lamp in brakes)lamp.intensity=21;
            }
            chassis.isKinematic=!active;
            if(active) chassis.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            Driven=active;
            Root.gameObject.layer=active?2:0;
        }
        public void Drive(Vector2 axis,bool handbrake,float dt)
        {
            if(!Driven)return;
            var forward=Root.forward;
            var v=chassis.linearVelocity;
            float speed=Vector3.Dot(forward,v);
            float lateral=Vector3.Dot(Root.right,v);
            bool slowing=axis.y*speed<-.05f;
            float limit=axis.y>=0?24:8;
            float push=slowing?15:8.8f;
            float target=handbrake?0:axis.y*limit;
            speed=MoveTowards(speed,target,(handbrake?10:Abs(axis.y)<.06f?2.7f:push)*dt);
            steer=MoveTowards(steer,axis.x,dt*4);
            var yaw=steer*Clamp(speed*.26f,-1,1)*Lerp(1.62f,.77f,Abs(speed)/22)*(handbrake?1.66f:1);
            lateral=Lerp(lateral,0,1-Exp(-(handbrake?2:8)*dt));
            chassis.linearVelocity=forward*speed+Root.right*lateral;
            chassis.angularVelocity=Vector3.up*yaw;
            Sliding=handbrake||Abs(lateral)>1.75f;
            foreach(var lamp in brakes)lamp.intensity=slowing||handbrake?103:19;
            roll+=speed*dt*Rad2Deg/.38f;
            load=Lerp(load,Clamp((speed-previous)/dt,-16,16),dt*8);
            previous=speed;
            shell.localRotation=Quaternion.Euler(-load*.22f,0,Clamp(yaw*speed*.27f,-6,6));
            for(int i=0;i<4;i++) Wheels[i].localRotation=Quaternion.Euler(0,i%2==1?steer*24:0,0)*Quaternion.Euler(roll,0,0);
        }
    }
}
