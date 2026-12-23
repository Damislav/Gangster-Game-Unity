using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using Random = UnityEngine.Random;

namespace Breakwater
{
    internal sealed class District
    {
        public static readonly Vector3[] Doors = { new(-9,.14f,8), new(-9,.14f,56), new(9,.14f,132) };
        public static readonly string[] Names = { "The Marlin", "Vale Motors", "Pier Nine" };
        public static Vector3 Desk(int i)=>Doors[i]+new Vector3(i==2?5:-5,1,0);
        public static bool Inside(Vector3 p) => (p.x < -9 && (Abs(p.z-8)<7.5f||Abs(p.z-56)<7.5f))
            || (p.x>9 && p.x<19 && Abs(p.z-132)<7.5f);
        readonly Workshop art;
        readonly Transform root;
        readonly Material concrete, brick, stone, black, wood, glass, bronze, light;
        readonly Material tide;
        readonly Transform[] launches = new Transform[3];
        readonly Vector3[] moorings = { new(21,-.79f,17),new(17,-.79f,60),new(24,-.79f,106) };
        Mesh swell;
        readonly Vector3[] sea = new Vector3[97*193];
        public Transform Ledger { get; private set; }
        public District(Workshop art,Transform parent)
        {
            this.art=art;
            root=Node("Cinder Quay",parent,default);
            concrete=art.Tile("Stone",0x969187);
            brick=art.Tile("Brick",Brick);
            stone=art.Tile("Stone",0x635f55);
            wood=art.Tile("Timber",0x85513a);
            black=art.Iron;
            bronze=art.Brass;
            glass=art.Paint(0x1e333b,.93f,.58f);
            light=art.Lamp(Ivory,17);
            tide=art.Tile("Tide",0x194350);
            var state=Random.state;
            Random.InitState(1949);
            Street();
            for(int i=-3;i<=10;i++)
            {
                if(i==0||i==3) continue;
                Frontage(new Vector3(-9,.14f,8+i*16),-90,i);
            }
            for(int i=-3;i<0;i++) Frontage(new Vector3(9,.14f,8+i*16),90,i+1);
            for(int i=0;i<3;i++) Business(i);
            Harbor();
            Random.state=state;
        }
        public void Animate(float t)
        {
            var flow=new Vector4(1,1,t*.012f,Sin(t*.42f)*.02f-t*.026f);
            tide.SetVector("_BaseColorMap_ST",flow);
            tide.SetTextureOffset("_BaseColorMap",new Vector2(flow.z,flow.w));
            for(int i=0;i<launches.Length;i++)
            {
                var p=moorings[i];
                launches[i].localPosition=p+Vector3.up*(.083f*Sin(t*1.6f+i));
                launches[i].localRotation=Quaternion.Euler(1.38f*Sin(t*1.25f+i),i==1?166:6,2.1f*Sin(t*1.74f));
            }
            for(int j=0;j<193;j++)
            {
                float phase=j*.36f+t*1.06f;
                float chop=Sin(j*.68f+t*1.68f)*.058f;
                for(int i=0;i<97;i++)
                    sea[j*97+i].y=chop+Sin(phase+i*.87f)*.086f+Sin(i*.44f-j*.63f-t*1.39f)*.057f;
            }
            swell.vertices=sea;
            swell.RecalculateNormals();
        }
        void Street()
        {
            var b=art.Group(root,"Salt Street");
            b.Box(art.Tile("Asphalt",0x57595a),new(0,-.12f,62),new(20,.24f,224),true);
            var line=art.Tile("Stone",0xc7ab6c);
            for(int i=-46;i<172;i+=5)
            {
                b.Box(line,new(0,.002f,i),new(.095f,.004f,2.4f));
                if(i%20==-6||i%20==14)
                    for(int j=-4;j<=4;j++) b.Box(concrete,new(j*1.22f,.003f,i),new(.54f,.005f,2.6f));
            }
            for(int s=-1;s<=1;s+=2)
            {
                float width=s<0?4:6;
                b.Solid(new(s*(5.6f+width*.5f),.02f,62),new(width,.24f,224));
                for(int i=-49;i<=173;i+=2)
                {
                    b.Box(concrete,new(s*5.7f,.06f,i),new(.2f,.16f,1.98f));
                    b.Box(stone,new(s*(5.8f+(width-.2f)*.5f),.06f,i),new(width-.2f,.16f,1.992f));
                    if(i%12==3)
                    {
                        b.Box(black,new(s*5.34f,.004f,i),new(.44f,.008f,.88f));
                        for(int j=-3;j<=3;j++) b.Box(art.Rubber,new(s*5.34f,.01f,i+j*.11f),new(.39f,.01f,.058f));
                    }
                }
                for(int i=-34;i<166;i+=18) LampPost(b,s,i+s*4);
                for(int i=-34;i<166;i+=36)
                {
                    var p=new Vector3(s*7,0,i);
                    b.Tube(wood,p,p+Vector3.up*9,.11f);
                    b.Box(black,p+Vector3.up*8.6f,new(2,.12f,.15f));
                    for(int wire=-1;wire<=1;wire++)
                    {
                        Vector3 Point(int k)=>p+new Vector3(wire*.8f,8.75f-Sin(PI*k/12)*1.5f,k*3);
                        for(int k=0;k<12;k++) b.Bar(black,Point(k),Point(k+1),.027f);
                    }
                }
            }
            for(int i=1;i<170;i+=4)
            {
                if(i>=123&&i<143)continue;
                b.Tube(black,new(11,.1f,i),new(11,1.35f,i),.07f);
                for(int k=0;k<3;k++) b.Box(k==2?bronze:black,new(11,.46f+k*.43f,i+2),new(.064f,.065f,4.1f));
            }
            b.Solid(new(11,.64f,87),new(.22f,1.5f,174));
            LightAt(root,new(1.1f,4.2f,-10.65f),0xb1d5ff,285,10);
            LightAt(root,new(-5.4f,3.8f,-7.3f),0xff8a59,146,7);
            b.Solid(new(-19,2,62),new(1,7,224));
            for(int s=-1;s<2;s+=2)
            {
                float z=s==1?163:-33;
                b.Box(concrete,new(0,.45f,z),new(24,.9f,.6f),true);
                for(int j=-10;j<=10;j+=2)
                {
                    b.Box(black,new(j,.46f,z),new(.8f,.86f,.63f),false,Quaternion.Euler(0,0,-28));
                    b.Box(art.Lamp(Red,8),new(j,1,z),new(.18f,.18f,.16f));
                }
            }
            for(int i=0;i<8;i++)
            {
                Vector3 p=new(-7.93f,.14f,23+i*16);
                if(i==2)continue;
                b.Tube(black,p,p+Vector3.up*1.1f,.42f,24);
                b.Tube(stone,p+Vector3.up*1.08f,p+Vector3.up*1.15f,.46f,24);
                for(int k=0;k<12;k++)
                {
                    float a=PI*k/6;
                    b.Box(art.Iron,p+new Vector3(.42f*Cos(a),.56f,.42f*Sin(a)),new(.05f,1,.05f));
                }
                b.Solid(p+Vector3.up*.55f,new(.87f,1.1f,.87f));
                for(int j=0;j<15;j++)
                {
                    var scrap=p+new Vector3(Random.Range(.1f,2),.007f,Random.Range(-2f,2));
                    b.Box(j%3==0?wood:concrete,scrap,new(.16f,.006f,.21f),false,Quaternion.Euler(0,Random.Range(-90f,90),0));
                }
            }
            b.Finish();
        }

        void LampPost(Batch b,int s,float z)
        {
            var baseP=new Vector3(s*6.13f,0,z);
            b.Loft(black,baseP,new Batch.Ring[]{new(.1f,.27f,.27f),new(.25f,.27f,.27f),
                new(.34f,.2f,.2f),new(1.25f,.16f,.16f),new(1.4f,.085f,.085f),new(5.85f,.065f,.065f)});
            b.Solid(baseP+Vector3.up*2,new(.3f,4,.3f));
            var top=new Vector3(s*4.74f,5.7f,z);
            b.Bar(black,top,baseP+Vector3.up*5.8f,.095f);
            b.Bar(black,top,baseP+Vector3.up*5,.061f);
            b.Round(black,top,new(.93f,.28f,.8f));
            b.Round(light,top-Vector3.up*.14f,new(.64f,.19f,.56f));
            var lamp=LightAt(root,top-Vector3.up*.27f,s<0?0xffbe7a:0xbfdefb,710,14,true,118);
            lamp.transform.localRotation=Quaternion.Euler(86,0,0);
        }

        void Frontage(Vector3 p,float yaw,int id)
        {
            var b=art.Group(root,"Tenement "+id,p,yaw);
            int floors=Random.Range(3,8);
            float h=floors*3.35f+4;
            Material wall=id%3==0?concrete:id%2==0?brick:art.Tile("Brick",0x69554b);
            b.Box(wall,new(0,h*.5f,5),new(15.96f,h,10),true);
            b.Box(black,new(0,.35f,-.07f),new(16,.7f,.19f));
            b.Box(stone,new(0,3.8f,-.18f),new(16,.4f,.45f));
            b.Box(concrete,new(0,h,-.14f),new(16,.4f,.68f));
            b.Box(black,new(0,h+.25f,-.14f),new(16,.18f,.83f));
            for(int j=0;j<5;j++)
            {
                float x=(j-2)*3.05f;
                b.Box(stone,new(x-1.42f,1.9f,-.17f),new(.32f,3.7f,.49f));
                b.Box(j==2?wood:glass,new(x,1.65f,-.084f),new(2.48f,3.2f,.13f));
                for(int k=0;k<9;k++) b.Box(black,new(x,1.33f+k*.22f,-.19f),new(2.58f,.068f,.12f));
                for(int k=0;k<floors;k++) Window(b,x,5.65f+k*3.35f);
            }
            b.Tube(black,new(7.7f,0,-.24f),new(7.7f,h,-.24f),.092f);
            if(id%2!=0)
            {
                for(int i=0;i<floors-1;i++)
                {
                    float y=4.46f+i*3.35f;
                    b.Box(black,new(1.5f,y,-.8f),new(5,.12f,1.6f));
                    b.Box(black,new(1.5f,y+1,-1.55f),new(5,.067f,.065f));
                    for(int j=0;j<16;j++) b.Box(black,new(-.94f+j*.32f,y+.5f,-1.55f),new(.038f,1,.04f));
                    for(int j=0;j<12;j++) b.Box(black,new(-.4f+j*.29f,y+j*.28f,-.89f),new(.33f,.068f,.8f));
                }
            }
            if(id%3!=0)
            {
                b.Box(black,new(0,3.28f,-.49f),new(11,.88f,.28f));
                Sign(b,id%2==0?"HOTEL":"CAFE",new(0,3.28f,-.65f),.54f,art.Lamp(id%2==0?Gold:Cyan,9));
            }
            b.Finish();
        }

        void Window(Batch b,float x,float y)
        {
            var pane=Random.value<.62f?glass:art.Lamp(Random.value<.8f?0xf9be7e:0x9abbc8,Random.value<.65f?1.4f:4);
            b.Box(black,new(x,y,-.056f),new(1.68f,2.3f,.14f));
            b.Box(pane,new(x,y,-.135f),new(1.48f,2.12f,.04f));
            b.Box(black,new(x,y,-.17f),new(.065f,2.18f,.048f));
            b.Box(black,new(x,y+.13f,-.17f),new(1.53f,.084f,.048f));
            b.Box(concrete,new(x,y-1.18f,-.16f),new(1.98f,.15f,.4f));
            b.Box(stone,new(x,y+1.18f,-.16f),new(1.84f,.18f,.32f));
        }

        void Business(int id)
        {
            var b=art.Group(root,Names[id],Doors[id],id==2?90:-90);
            var stripe=art.Paint(id==0?0x78212a:id==1?0x24584f:0x284053);
            int color=id==0?0xff4935:id==1?Cyan:Gold;
            var neon=art.Lamp(color,28);
            var trim=id==0?bronze:art.Chrome;
            b.Box(id==0?wood:concrete,new(0,-.12f,5),new(16,.24f,10),true);
            b.Box(brick,new(0,2.25f,9.78f),new(16,4.5f,.44f),true);
            b.Box(stone,new(0,4.5f,5),new(16,.26f,10),true);
            for(int s=-1;s<2;s+=2)
            {
                b.Box(brick,new(7.8f*s,2.25f,5),new(.4f,4.5f,10),true);
                b.Box(stripe,new(7.55f*s,.65f,5),new(.16f,1.3f,10));
                b.Box(trim,new(7.52f*s,1.35f,5),new(.22f,.08f,10));
                b.Box(brick,new(s*4.65f,.51f,0),new(6.7f,1,.38f),true);
                b.Box(brick,new(s*4.65f,3.8f,0),new(6.7f,1.53f,.38f),true);
                b.Solid(new(s*4.65f,2,0),new(6.7f,2,.13f));
                for(int w=0;w<=6;w++) b.Box(trim,new(s*(1.34f+w*1.09f),2,0),new(.092f,2.16f,.23f));
                b.Box(trim,new(4.65f*s,2.65f,0),new(6.75f,.07f,.25f));
                b.Box(black,new(1.29f*s,1.74f,-.1f),new(.23f,3.5f,.66f),true);
                b.Box(neon,new(1.29f*s,1.74f,-.45f),new(.042f,3.48f,.05f));
                b.Box(black,new(s*7.7f,2.18f,-.12f),new(.62f,4.36f,.5f));
                b.Box(neon,new(s*7.7f,2.1f,-.39f),new(.04f,4.2f,.05f));
                for(int k=0;k<3;k++)
                {
                    float z=1.6f+k*3;
                    var bulb=new Vector3(s*4,3.26f,z);
                    b.Tube(black,bulb,bulb+Vector3.up*1.1f,.022f);
                    b.Round(light,bulb,new(.55f,.34f,.55f));
                    b.Tube(trim,bulb,bulb+Vector3.up*.2f,.36f);
                    LightAt(b.root,bulb-Vector3.up*.28f,id==1?0xb7e6ea:0xffae63,84,5.8f);
                    if(id==0)
                    {
                        var table=new Vector3(s*5,.82f,z);
                        b.Tube(wood,table,table+Vector3.up*.086f,.76f,28);
                        b.Tube(black,table,table-Vector3.up*.82f,.1f);
                        b.Solid(table*.999f-Vector3.up*.36f,new(1.42f,.92f,1.42f));
                        for(int f=-1;f<=1;f+=2)
                        {
                            b.Box(stripe,new(s*5,.33f,z+f*1.08f),new(2,.65f,.61f),true);
                            b.Box(stripe,new(s*5,.75f,z+f*1.34f),new(2,1.14f,.22f));
                        }
                        b.Tube(light,table+Vector3.up*.09f,table+Vector3.up*.29f,.07f);
                    }
                    else if(id==1)
                    {
                        Vector3 p=new(s*5.6f,0,z);
                        for(int rim=0;rim<3;rim++)
                        {
                            b.Tube(art.Rubber,p+Vector3.up*(rim*.33f),p+Vector3.up*(rim*.33f+.31f),.65f,32);
                            b.Tube(art.Chrome,p+Vector3.up*(rim*.33f+.31f),p+Vector3.up*(rim*.33f+.324f),.39f,24);
                        }
                        b.Solid(p+Vector3.up*.5f,new(1.3f,1,1.3f));
                        b.Box(art.Iron,p+new Vector3(s*1.6f,1.86f,0),new(.19f,3.72f,2.4f));
                        for(int tool=0;tool<5;tool++)b.Box(trim,p+new Vector3(s*1.41f,2.38f,tool*.32f-.68f),new(.061f,.65f,.087f));
                    }
                    else Crate(b,new(s*5.35f,.7f,z));
                }
            }
            b.Box(wood,new(0,.56f,5.6f),new(5,1.12f,.87f),true);
            b.Box(trim,new(0,1.14f,5.6f),new(5.14f,.11f,1.02f));
            b.Box(black,new(0,2.04f,9.4f),new(6,3,.32f));
            Sign(b,id==0?"THE MARLIN":id==1?"SERVICE":"SHIPPING",new(0,3.86f,9),.43f,neon);
            for(int k=0;k<5;k++)
            {
                b.Box(trim,new(0,.15f+k*.18f,5.151f),new(4.85f,.016f,.038f));
                if(id!=0)continue;
                Vector3 seat=new(-2+k,0,4.25f);
                if(k==2)continue;
                b.Tube(black,seat,seat+Vector3.up*.046f,.235f,20);
                b.Tube(trim,seat,seat+Vector3.up*.67f,.06f);
                b.Tube(stripe,seat+Vector3.up*.64f,seat+Vector3.up*.76f,.276f,24);
            }
            for(int k=0;k<3;k++)
            {
                b.Box(wood,new(0,.97f+k*.75f,9),new(6,.12f,.65f));
                for(int j=0;j<14;j++)
                {
                    var p=new Vector3(-2.66f+j*.4f,1.03f+k*.75f,9);
                    b.Loft(j%2==0?art.Paint(0x1e482e,.84f):art.Paint(0x804c25,.7f),p,
                        new Batch.Ring[]{new(0,.09f,.09f),new(.28f,.09f,.09f),new(.34f,.04f,.04f),new(.44f,.04f,.04f)},default,8);
                    b.Tube(concrete,p+Vector3.up*.09f,p+Vector3.up*.2f,.095f,8);
                }
            }
            if(id==0)
            {
                var book=art.Group(b.root,"Syndicate ledger",new(0,1.23f,5.32f),-12);
                book.Box(art.Paint(0xa32a24),default,new(.53f,.085f,.38f));
                book.Box(light,new(0,0,-.01f),new(.52f,.053f,.38f));
                book.Box(bronze,new(-.18f,0,0),new(.043f,.09f,.39f));
                book.Finish();
                Ledger=book.root;
            }
            b.Box(black,new(0,3.79f,-.9f),new(15.6f,1.4f,2.3f),true);
            for(int j=0;j<3;j++)
            {
                b.Box(neon,new(0,3.2f+j*.58f,-2.066f),new(15.6f,.039f,.046f));
                b.Box(trim,new(0,3.26f+j*.58f,-2.064f),new(15.6f,.047f,.045f));
            }
            b.Box(stripe,new(0,3.78f,-2.115f),new(8.76f,1.48f,.2f));
            string sign=id==0?"MARLIN":id==1?"VALE MOTORS":"PIER NINE";
            Sign(b,sign,new(0,3.8f,-2.235f),.91f,light);
            for(int i=-7;i<=7;i++) b.Round(light,new(i,3.05f,-1.88f),new(.115f,.135f,.115f),default,8);
            LightAt(b.root,new(0,2.79f,-1.94f),color,259,7);
            LightAt(b.root,new(0,3,5.4f),0xffbd76,142,8,true);
            if(id!=2)
            {
                b.Box(brick,new(0,10.5f,5),new(16,12,10),true);
                for(int j=-2;j<=2;j++) for(int k=0;k<3;k++) Window(b,j*3,6.65f+3.46f*k);
                for(int i=0;i<4;i++) b.Box(i%2==0?stone:concrete,new(0,15.46f+.32f*i,-.08f),new(16,.26f,.48f+.18f*i));
                var blade=art.Group(b.root,"Blade sign",new(5.94f,9.66f,-1.55f),90);
                blade.Box(black,default,new(2,9,.54f));
                for(int j=-1;j<=1;j+=2) blade.Box(neon,new(j*.9f,0,-.28f),new(.052f,8.9f,.07f));
                string word=id==0?"JAZZ":"AUTO";
                for(int k=0;k<4;k++)Sign(blade,word[k].ToString(),new(0,3-k*2,-.33f),1.46f,neon);
                blade.Finish();
                LightAt(b.root,new(5.94f,7,-1.22f),color,450,9);
            }
            b.Finish();
        }
        public void Crate(Batch b,Vector3 p)
        {
            b.Box(wood,p,new(1.4f,1.4f,1.4f),true);
            for(int s=-1;s<=1;s+=2)
            {
                b.Box(stone,p+new Vector3(0,s*.56f,0),new(1.44f,.13f,1.44f));
                b.Box(black,p+new Vector3(s*.47f,0,0),new(.052f,1.48f,1.48f));
            }
        }

        void Harbor()
        {
            var water=Node("The Sound",root,new(10,-.98f,-58));
            var uv=new Vector2[sea.Length];
            var triangles=new int[96*192*6];
            for(int j=0;j<193;j++)
            for(int i=0;i<97;i++)
            {
                int k=j*97+i;
                sea[k]=new Vector3(i*1.21f,0,j*1.37f);
                uv[k]=new Vector2(sea[k].x/17,sea[k].z/17);
                if(i==96||j==192)continue;
                int a=(j*96+i)*6;
                triangles[a]=k;triangles[a+1]=k+97;triangles[a+2]=k+1;
                triangles[a+3]=k+1;triangles[a+4]=k+97;triangles[a+5]=k+98;
            }
            swell=art.Keep(new Mesh{name="Wind swell",vertices=sea,uv=uv,triangles=triangles});
            swell.MarkDynamic();
            swell.RecalculateNormals();
            swell.RecalculateTangents();
            water.gameObject.AddComponent<MeshFilter>().sharedMesh=swell;
            water.gameObject.AddComponent<MeshRenderer>().sharedMaterial=tide;
            for(int i=0;i<3;i++)launches[i]=Launch(moorings[i],i);
            var b=art.Group(root,"Breakwater Bridge");
            b.Box(concrete,new(10,-1,62),new(2.9f,2.2f,224));
            for(int j=-4;j<20;j++)
            {
                float x=j*14;
                b.Box(black,new(x,13,91),new(14,1.2f,7));
                b.Box(black,new(x,13,86.8f),new(14,.46f,.43f));
                b.Box(black,new(x,16,86.8f),new(14,.46f,.46f));
                for(int k=0;k<4;k++)
                {
                    float u=x-7+k*3.5f;
                    b.Bar(black,new(u,k%2==0?13:16,86.8f),new(u+3.5f,k%2==0?16:13,86.8f),.24f);
                    b.Round(art.Lamp(Gold,55),new(u,16.3f,86.8f),Vector3.one*.23f,default,6);
                }
                if(j%3==1||j==-1)
                {
                    for(int k=-1;k<=1;k+=2) b.Box(stone,new(x+k*1.7f,5.6f,91),new(2,14,6),true);
                    b.Box(concrete,new(x,11.67f,91),new(10,1.6f,7));
                    LightAt(b.root,new(x,10,87),Gold,1100,18);
                }
            }
            for(int j=0;j<54;j++)
            {
                float x=Random.Range(74,157),z=j*7-110,h=Random.Range(16,80);
                b.Box(black,new(x,h/2-2,z),new(13,h,12));
                b.Box(stone,new(x,h-1,z),new(9,5,8));
                for(int k=0;k<6;k++)
                for(int l=1;l<h/3-1;l++)
                {
                    if(Random.value<.55f)continue;
                    b.Box(Random.value<.7f?art.Lamp(0xfac281,2.25f):art.Lamp(0x7ec5e5,1.1f),new(x-6.57f,l*3,z-5+k*1.93f),new(.18f,1.54f,1.18f));
                }
            }
            for(int i=0;i<4;i++)
            {
                var p=new Vector3(20,-1,25+i*29);
                b.Box(wood,p+new Vector3(0,.85f,0),new(18,.4f,4));
                b.Box(black,p+new Vector3(5,7,0),new(.51f,16,.52f));
                b.Bar(stone,p+new Vector3(5,8,0),p+new Vector3(14,18,0),.35f);
                b.Bar(black,p+new Vector3(5,15,0),p+new Vector3(14,18,0),.1f);
                b.Bar(black,p+new Vector3(14,5,0),p+new Vector3(14,18,0),.07f);
                b.Box(art.Lamp(Red,45),p+new Vector3(14,18,0),Vector3.one*.32f);
                LightAt(b.root,p+new Vector3(3,4,0),i%2==0?Cyan:Gold,520,14);
            }
            b.Finish();
        }

        Transform Launch(Vector3 p,int id)
        {
            var b=art.Group(root,"Harbor launch",p);
            var hull=art.Paint(id==0?0x163442:0x50201e,.77f,.51f);
            b.Loft(hull,default,new Batch.Ring[]{new(-1,1.15f,3.95f),new(.08f,1.75f,5.34f),
                new(1.08f,2.01f,5.78f)},default,40,.63f);
            b.Loft(concrete,default,new Batch.Ring[]{new(.82f,1.99f,5.74f),new(.91f,2.01f,5.78f)},default,40,.63f);
            b.Box(concrete,new(0,1.62f,-.5f),new(2.84f,1.12f,4.71f));
            b.Box(wood,new(0,2.72f,-.5f),new(2.66f,1.17f,4.54f));
            for(int s=-1;s<2;s+=2)
            {
                for(int j=0;j<5;j++)
                {
                    b.Box(j==3?glass:art.Lamp(0xffbe77,5),new(1.34f*s,2.73f,-2.16f+.84f*j),new(.057f,.77f,.68f));
                    b.Box(black,new(1.83f*s,1.52f,-2+j),new(.053f,.89f,.053f));
                }
                b.Box(art.Chrome,new(1.83f*s,1.95f,0),new(.049f,.052f,4.07f));
                LightAt(b.root,new(1.82f*s,2.29f,-1),Gold,153,6);
            }
            b.Box(concrete,new(0,3.39f,-.51f),new(3.12f,.18f,5.36f));
            b.Tube(wood,new(0,3.41f,0),new(0,7,0),.086f);
            b.Bar(black,new(0,6.45f,0),new(0,1.12f,4.85f),.034f);
            b.Bar(black,new(0,6.45f,0),new(0,1.12f,-4.85f),.034f);
            b.Round(art.Lamp(Red,62),new(0,7,0),Vector3.one*.27f);
            b.Finish();
            return b.root;
        }

        // Line lettering on a five-by-five grid. A slash lifts the pen.
        internal static void Sign(Batch b,string text,Vector3 center,float size,Material m)
        {
            const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            string[] strokes={"UKFBDJOY/KO","UADJNM/KNSTXU","EDBFPVXY","UADJTXU","EAUY/KN","EAU/KN",
                "EBFPVXYOM","AU/EY/KO","AE/CW/UY","AE/DXVP","AU/EKY","AUY","UAM EY","UAYE",
                "B DJTXVPFB","UADJNK","BDJTXVPFB/MSY","UADJNK/MY","EBFKNTXU","AE/CW",
                "APV XTE","APWTE","AUMYE","AY/EU","AM E/MW","AEUY"};
            for(int i=0;i<text.Length;i++)
            {
                int index=alphabet.IndexOf(text[i]);
                if(index<0)continue;
                var path=strokes[index].Replace(" ","");
                Vector3 Point(char c)
                {
                    int n=c-'A';
                    return center+new Vector3(((i-(text.Length-1)*.5f)*.87f+(n%5-2)*.154f)*size,(2-n/5)*size*.25f,0);
                }
                for(int j=1;j<path.Length;j++)
                    if(path[j]!='/' && path[j-1]!='/') b.Bar(m,Point(path[j-1]),Point(path[j]),size*.066f);
            }
        }
    }
}
