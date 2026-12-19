using Breakwater;
using UnityEngine;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using static UnityEngine.Mathf;

namespace Rossi.Editor
{
    public sealed partial class CityAuthor
    {
        private GameObject Upper(Transform parent,int id,int floors,Material wall)
        {
            var b=art.Group(parent,"Roof cutaway");
            float height=4+floors*3.4f;
            var limestone=art.Tile("Stone",0xb8a587);
            var zinc=art.Tile("Stone",0x464745);
            var iron=art.Iron;
            var panes=art.Paint(0x243b45,.86f,.45f);
            var awning=art.Paint(id%3==0?0x823529:id%3==1?0x306056:0x805431);
            b.Box(wall,new(0,4+floors*1.7f,5.5f),new(15,3.4f*floors,11),true);
            b.Box(zinc,new(0,height+.06f,5.5f),new(15.15f,.14f,11.02f));
            b.Box(limestone,new(0,4.07f,5.5f),new(15.45f,.29f,11.53f));
            for(int j=0;j<4;j++)
            {
                b.Box(j%2==0?zinc:limestone,new(0,height-.6f+j*.16f,-.15f),new(15.32f,.14f,.46f+j*.16f));
                b.Box(iron,new(-4+j*2.7f,height+.21f,4.17f),new(1.95f,.25f,3.25f));
                b.Box(panes,new(-4+j*2.7f,height+.38f,4.17f),new(1.75f,.15f,3.07f));
            }
            for(int s=-1;s<2;s+=2)
            {
                b.Box(wall,new(0,height+.35f,5.5f+5.32f*s),new(15,.66f,.31f));
                b.Box(limestone,new(0,height+.71f,5.5f+5.32f*s),new(15,.094f,.39f));
                b.Box(wall,new(7.37f*s,height+.35f,5.5f),new(.28f,.66f,11));
                b.Box(limestone,new(7.37f*s,height+.71f,5.5f),new(.36f,.094f,11));
                b.Box(wall,new(6*s,height+.81f,8),new(.89f,1.94f,1.33f));
                b.Box(iron,new(6*s,height+1.79f,8),new(1.1f,.19f,1.5f));
                for(int j=0;j<12;j++)
                {
                    float x=s*(1.41f+j*.48f);
                    b.Box(j%2==0?awning:limestone,new(x,2.77f,-.86f),new(.481f,.09f,1.71f),false,Quaternion.Euler(-17,0,0));
                    b.Box(j%2==0?awning:limestone,new(x,2.398f,-1.67f),new(.481f,.263f,.061f));
                }
            }
            for(int floor=0;floor<floors;floor++)
            {
                float y=5.63f+3.4f*floor;
                void Window(Vector3 center,Vector3 direction,int seed)
                {
                    var r=Quaternion.LookRotation(direction);
                    b.Box(iron,center,new(1.53f,2.14f,.14f),false,r);
                    b.Box(seed%5<2?art.Lamp(0xe4ac70,seed%2==0?2.45f:1.04f):panes,
                        center+direction*.084f,new(1.36f,1.93f,.05f),false,r);
                    b.Box(iron,center+direction*.124f,new(.052f,2.09f,.033f),false,r);
                    b.Box(iron,center+direction*.124f,new(1.49f,.076f,.033f),false,r);
                    b.Box(limestone,center+Vector3.up*1.15f,new(1.85f,.22f,.39f),false,r);
                    b.Box(limestone,center-Vector3.up*1.12f,new(1.83f,.15f,.51f),false,r);
                }
                for(int j=-2;j<=2;j++)Window(new(2.81f*j,y,-.02f),Vector3.back,id+floor*7+j*j);
                for(int s=-1;s<=1;s+=2)for(int j=0;j<4;j++)
                    Window(new(7.52f*s,y,1.71f+j*2.51f),Vector3.right*s,id+floor*7+j*3);
                if(id%3!=0)
                {
                    b.Box(iron,new(1.32f,y-1.21f,-.83f),new(5.15f,.091f,1.67f));
                    b.Box(iron,new(1.32f,y-.19f,-1.61f),new(5.15f,.062f,.066f));
                    for(int j=0;j<17;j++)b.Box(iron,new(-1.11f+j*.307f,y-.71f,-1.61f),new(.033f,1,.04f));
                    if(floor<floors-1)
                        for(int j=0;j<12;j++)b.Box(iron,new(-.63f+j*.314f,y-1.12f+j*.285f,-.69f),new(.32f,.06f,.89f));
                }
            }
            if(id==1||id==2||id==5)
            {
                var basePoint=new Vector3(-3,height,7.44f);
                for(int i=0;i<4;i++)b.Bar(iron,basePoint+new Vector3(i%2==0?1:-1,0,i<2?-1:1),
                    basePoint+new Vector3(i%2==0?.79f:-.79f,2.4f,i<2?-.79f:.79f),.16f);
                b.Tube(art.Tile("Timber",0x8c5f3d),basePoint+Vector3.up*2.2f,basePoint+Vector3.up*5.69f,1.9f,28);
                for(int k=0;k<4;k++)b.Tube(iron,basePoint+Vector3.up*(k+2.42f),basePoint+Vector3.up*(k+2.54f),1.96f,28);
                b.Loft(iron,basePoint,new Batch.Ring[]{new(5.7f,2.21f,2.21f),new(6.84f,.064f,.064f)});
            }
            b.Finish();
            return b.root.gameObject;
        }

        private Transform Truck(int i)
        {
            var b=art.Group(null,"Delivery "+(i+1));
            var enamel=art.Paint(i%2==0?0x3e554b:0x752f22,.8f,.39f);
            b.Box(art.Iron,new(0,.52f,0),new(1.81f,.25f,4.51f));
            b.Box(art.Tile("Timber",0x9b6f4a),new(0,1.21f,-.92f),new(1.86f,1.33f,2.64f));
            b.Box(enamel,new(0,1.23f,.95f),new(1.77f,1.33f,1.14f));
            b.Box(art.Paint(0x1c252a,.91f,.4f),new(0,1.68f,.95f),new(1.78f,.59f,1.16f));
            b.Box(enamel,new(0,2.03f,.95f),new(1.87f,.14f,1.25f));
            b.Box(enamel,new(0,1.014f,1.93f),new(1.21f,.83f,.84f));
            b.Box(art.Chrome,new(0,1.01f,2.36f),new(1.13f,.72f,.06f));
            for(int j=-4;j<=4;j++)b.Box(art.Iron,new(j*.11f,1.01f,2.398f),new(.052f,.65f,.03f));
            for(int s=-1;s<=1;s+=2)
            {
                b.Round(art.Lamp(Ivory,25),new(.72f*s,1.15f,2.3f),new(.26f,.26f,.18f));
                b.Box(art.Iron,new(0,1.22f,-.92f+s*1.082f),new(1.92f,1.4f,.12f));
                for(int k=-1;k<=1;k+=2)
                {
                    float z=k*1.51f;
                    b.Tube(art.Rubber,new(.78f*s,.41f,z),new(1.04f*s,.41f,z),.42f,24);
                    b.Tube(art.Chrome,new(1.04f*s,.41f,z),new(1.06f*s,.41f,z),.22f);
                }
            }
            b.Finish();
            return b.root;
        }

        private Transform Avenue()
        {
            var b=art.Group(null,"Mulberry Street");
            var stone=art.Tile("Stone",0x918777);
            var tar=art.Tile("Asphalt",0x525354);
            var iron=art.Iron;
            b.Box(tar,new(0,-.08f,0),new(220,.16f,220),true);
            for(int j=-1;j<=1;j++)
            {
                float x=j*44;
                for(int s=-1;s<=1;s+=2)
                {
                    float offset=x+2.32f*s;
                    b.Box(art.Chrome,new(offset,.009f,0),new(.038f,.02f,220));
                    b.Box(art.Chrome,new(offset+1.2f*s,.009f,0),new(.038f,.02f,220));
                    b.Box(art.Chrome,new(0,.017f,offset),new(220,.022f,.062f));
                }
            }
            for(int sx=-1;sx<=1;sx+=2)
            for(int sz=-1;sz<=1;sz+=2)
            {
                var center=new Vector3(22*sx,.07f,22*sz);
                b.Box(stone,center,new(34.85f,.14f,34.85f));
                for(int j=0;j<17;j++)
                {
                    float z=sz*(5.6f+2.05f*j);
                    b.Box(stone,new(sx*4.48f,.093f,z),new(.23f,.186f,2.01f));
                    b.Box(stone,new(z,.093f,sx*4.48f),new(2.01f,.186f,.23f));
                    if(j%6==0)
                    {
                        Vector3 p=new(sx*4.92f,.1f,z);
                        b.Tube(iron,p,p+Vector3.up*5.1f,.094f);
                        b.Tube(iron,p,p+Vector3.up*.71f,.2f);
                        b.Round(art.Lamp(Ivory,39),p+Vector3.up*5.25f,new(.51f,.69f,.51f));
                        var lamp=LightAt(b.root,p+Vector3.up*4.81f,Gold,640,12,true,119);
                        lamp.transform.rotation=Quaternion.Euler(90,0,0);
                    }
                }
                for(int j=0;j<2;j++)
                {
                    var block=art.Group(b.root,"Second row",new(33*sx,0,sz*(12+j*18)),sx>0?90:-90);
                    var brick=art.Tile("Brick",j==1?Brick:0x705046);
                    block.Box(brick,new(0,1.91f,5.5f),new(15,3.82f,11));
                    block.Finish();
                    Upper(block.root,j+2,3+j*2,brick);
                }
                for(int j=0;j<9;j++)
                for(int k=0;k<9;k++)
                {
                    if(j<4&&k<4)continue;
                    float h=8+((j*13+k*31+sx+sz)&15);
                    var p=new Vector3(sx*(8+13*j),0,sz*(8+13*k));
                    b.Box(art.Tile("Brick",j%2==0?0x67453c:0x534743),p+Vector3.up*(h*.5f),new(11,h,11));
                    b.Box(stone,p+Vector3.up*h,new(11.45f,.32f,11.45f));
                    for(int f=0;f<h/4-1;f++)for(int l=0;l<4;l++)
                    {
                        var pane=(f+l+j*k)%4==0?art.Lamp(Ivory,2):iron;
                        b.Box(pane,p+new Vector3(-sx*5.51f,f*4+3,l*2.5f-3.75f),new(.1f,2,1.52f));
                        b.Box(pane,p+new Vector3(l*2.5f-3.75f,f*4+3,-sz*5.51f),new(1.52f,2,.1f));
                    }
                }
            }
            b.Finish();
            return b.root;
        }
    }
}
