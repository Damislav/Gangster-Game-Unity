using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using R = Breakwater.Batch.Ring;

namespace Breakwater
{
    internal sealed class Performer
    {
        public readonly Transform Root, Muzzle;
        readonly Transform waist,head,gun;
        readonly Transform[] thigh=new Transform[2],shin=new Transform[2],foot=new Transform[2],
            sleeve=new Transform[2],cuff=new Transform[2];
        readonly Tailoring coat,hair;
        float phase,weight,raise,lean,tilt;
        Vector3 oldSpeed;
        public Performer(Workshop art,Transform parent,Vector3 position,bool lead)
        {
            Root=Node(lead?"Frankie Vale":"Dock enforcer",parent,position);
            waist=Node("Balance",Root,default);
            var fabric=art.Tile("Tweed",lead?0xb27951:0x394252);
            var facing=art.Tile("Tweed",lead?0x865237:0x222634);
            var dark=art.Tile("Tweed",0x292531);
            var band=art.Paint(0x371b19);
            var skin=art.Paint(lead?0xbd8161:0x975c41,.37f);
            var leather=art.Paint(0x37211e,.65f);
            var buttons=art.Brass;
            var hairColor=art.Paint(0x271614,.46f);
            var torso=art.Group(waist,"Double breasted");
            torso.Loft(fabric,default,new R[]{new(.92f,.216f,.141f),new(1.09f,.19f,.142f),
                new(1.18f,.186f,.145f),new(1.37f,.231f,.154f),new(1.463f,.25f,.135f),
                new(1.51f,.212f,.12f),new(1.563f,.088f,.101f)},default,28,.79f);
            torso.Loft(facing,default,new R[]{new(1.308f,.245f,.163f),new(1.337f,.24f,.16f),new(1.458f,.262f,.146f),
                new(1.518f,.216f,.133f),new(1.568f,.095f,.108f)},default,28,.81f);
            torso.Loft(leather,default,new R[]{new(1.096f,.21f,.164f),new(1.171f,.207f,.159f)},default,28,.8f);
            torso.Box(buttons,new(0,1.135f,.16f),new(.084f,.064f,.021f));
            torso.Box(leather,new(.035f,1.1f,-.176f),new(.052f,.188f,.02f),false,Quaternion.Euler(0,0,20));
            torso.Box(buttons,new(0,1.14f,-.171f),new(.06f,.055f,.018f));
            torso.Tube(skin,new(0,1.49f,0),new(0,1.672f,.012f),.083f);
            torso.Loft(facing,default,new R[]{new(1.49f,.142f,.147f),new(1.605f,.163f,.168f)},Quaternion.identity,24);
            torso.Tube(band,new(0,1.572f,0),new(0,1.62f,0),.113f);
            for(int s=-1;s<=1;s+=2)
            {
                torso.Bar(fabric,new(.153f*s,1.53f,.119f),new(.032f*s,1.23f,.161f),.081f,.024f);
                torso.Bar(fabric,new(.105f*s,1.539f,0),new(.238f*s,1.499f,0),.028f,.111f);
                torso.Round(buttons,new(.208f*s,1.516f,0),new(.025f,.012f,.026f));
                for(int j=0;j<3;j++)torso.Round(buttons,new(.073f*s,1.232f+j*.094f,.157f),Vector3.one*.022f);
            }
            torso.Finish();
            var skull=art.Group(waist,"Profile",new(0,1.578f,.022f));
            head=skull.root;
            skull.Loft(skin,default,new R[]{new(.008f,.055f,.062f,.052f),new(.054f,.092f,.105f,.026f),
                new(.139f,.118f,.118f,.012f),new(.222f,.114f,.113f),new(.266f,.086f,.08f)},default,28,.88f);
            skull.Round(skin,new(0,.108f,.136f),new(.036f,.065f,.042f));
            skull.Box(band,new(0,.064f,.134f),new(.056f,.008f,.008f));
            skull.Round(hairColor,new(0,.174f,-.063f),new(.248f,.227f,.182f));
            for(int s=-1;s<=1;s+=2)
            {
                skull.Round(skin,new(s*.116f,.12f,0),new(.036f,.07f,.042f));
                skull.Round(hairColor,new(s*.052f,.14f,.122f),new(.036f,.011f,.014f));
                skull.Bar(hairColor,new(s*.022f,.152f,.136f),new(s*.084f,.162f,.109f),.013f);
            }
            var felt=lead?art.Paint(0x452a24,.29f):dark;
            skull.Loft(felt,default,new R[]{new(.18f,.181f,.207f),new(.189f,.205f,.234f),new(.199f,.207f,.234f),
                new(.203f,.142f,.153f),new(.233f,.138f,.152f),new(.308f,.123f,.136f),new(.316f,.102f,.119f),
                new(.298f,.073f,.09f)},Quaternion.Euler(5,0,-4),40);
            skull.Loft(lead?band:leather,default,new R[]{new(.204f,.144f,.158f),new(.241f,.141f,.154f)},Quaternion.Euler(5,0,-4),40);
            skull.Finish();
            if(lead)
            {
                coat=new Tailoring(art,waist,fabric,false);
                hair=new Tailoring(art,head,hairColor,true);
            }
            for(int i=0;i<2;i++)
            {
                var a=art.Group(waist,"Shoulder");
                sleeve[i]=a.root;
                a.Loft(fabric,default,new R[]{new(-.339f,.074f,.075f),new(-.31f,.084f,.085f),new(-.276f,.077f,.081f),
                    new(-.07f,.094f,.108f),new(-.01f,.095f,.095f),new(.046f,.075f,.076f),new(.072f,.025f,.038f)});
                a.Finish();
                var f=art.Group(waist,"Glove");
                cuff[i]=f.root;
                f.Loft(fabric,default,new R[]{new(-.263f,.061f,.063f),new(-.2f,.066f,.068f),new(-.15f,.073f,.078f),
                    new(-.075f,.072f,.072f),new(-.044f,.081f,.082f),new(.021f,.076f,.075f),new(.058f,.044f,.046f)});
                f.Tube(facing,new(0,-.17f,0),new(0,-.216f,0),.073f);
                f.Round(leather,new(0,-.315f,0),new(.1f,.169f,.099f));
                f.Finish();
                var leg=art.Group(Root,"Trouser");
                thigh[i]=leg.root;
                leg.Loft(dark,default,new R[]{new(-.442f,.083f,.083f),new(-.359f,.09f,.1f),new(-.126f,.113f,.124f),
                    new(0,.104f,.105f),new(.047f,.077f,.089f)});
                leg.Finish();
                var calf=art.Group(Root,"Pleat");
                shin[i]=calf.root;
                calf.Loft(dark,default,new R[]{new(-.389f,.092f,.092f),new(-.357f,.082f,.08f),
                    new(-.32f,.086f,.086f),new(-.14f,.092f,.103f,-.009f),new(-.055f,.084f,.088f),
                    new(.015f,.088f,.093f),new(.063f,.064f,.068f)});
                calf.Finish();
                var shoe=art.Group(Root,"Brogue");
                foot[i]=shoe.root;
                shoe.Loft(leather,new(0,0,.063f),new R[]{new(-.084f,.084f,.161f),new(-.021f,.082f,.162f),
                    new(.016f,.073f,.123f,-.023f),new(.079f,.067f,.077f,-.065f)},default,20,.78f);
                shoe.Round(art.Rubber,new(0,-.084f,.06f),new(.174f,.033f,.326f));
                shoe.Finish();
            }
            var pistol=art.Group(waist,"Service automatic");
            gun=pistol.root;
            pistol.Box(art.Iron,new(0,.078f,.071f),new(.041f,.054f,.236f));
            pistol.Box(art.Chrome,new(0,.103f,.071f),new(.039f,.011f,.229f));
            pistol.Box(art.Rubber,new(0,.115f,.174f),new(.011f,.013f,.016f));
            pistol.Box(leather,new(0,.008f,0),new(.038f,.143f,.057f),false,Quaternion.Euler(12,0,0));
            pistol.Tube(art.Rubber,new(0,.078f,.167f),new(0,.078f,.198f),.015f);
            Muzzle=Node("Bore",gun,new(0,.078f,.206f));
            pistol.Finish();
            Pose(default,0,0,0,0);
        }

        static void Segment(Transform t,Vector3 a,Vector3 b)
        {
            t.localPosition=a;
            t.localRotation=Quaternion.FromToRotation(Vector3.down,b-a);
        }
        // Two equal length links with a preferred bend plane.
        static Vector3 Bend(Vector3 a,Vector3 b,Vector3 pole,float length)
        {
            var d=b-a;
            return (a+b)*.5f+Vector3.ProjectOnPlane(pole,d).normalized*Sqrt(Max(0,length*length-d.sqrMagnitude*.25f));
        }

        public bool Pose(Vector3 velocity,float aim,float pitch,float recoil,float dt)
        {
            float speed=velocity.magnitude;
            float prior=phase;
            float walk=Clamp01(speed/2.5f);
            phase+=dt*Lerp(6,14,Clamp01(speed/6))*walk;
            weight=MoveTowards(weight,walk,dt*6.4f);
            raise=MoveTowards(raise,aim,dt*6.9f);
            Vector3 local=Root.InverseTransformDirection(velocity);
            Vector3 delta=Root.InverseTransformDirection((velocity-oldSpeed)/Max(dt,.001f));
            oldSpeed=velocity;
            lean=Lerp(lean,Clamp(local.z*1.5f+delta.z*.22f,-8,14),dt*8);
            tilt=Lerp(tilt,Clamp(-delta.x*.44f,-9,9),dt*9);
            float stride=Sin(phase)*weight;
            float bounce=-.038f*Abs(stride)+.005f*Sin(Time.time*2.7f);
            waist.localPosition=new Vector3(.026f*stride,bounce,.012f*stride);
            waist.localRotation=Quaternion.Euler(lean*.36f,(-7*stride+raise*14),tilt*.35f+stride*1.52f);
            head.localRotation=Quaternion.Euler(pitch*.54f-lean*.33f,-raise*14+stride*5,0);
            Vector3 dir=local.normalized;
            Vector3 grip=new(.152f,1.421f,.61f-recoil*.084f);
            grip=new Vector3(0,1.45f,0)+Quaternion.Euler(pitch-lean*.32f,-raise*14,0)*(grip-new Vector3(0,1.45f,0));
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                Vector3 hip=new(s*.106f,.925f+bounce,0);
                float lift=Max(0,Cos(phase)*s)*weight;
                var ankle=new Vector3(s*.121f,.103f+lift*(.11f+.025f*speed),.039f*s)+dir*(stride*s*(.21f+speed*.029f));
                ankle=hip+Vector3.ClampMagnitude(ankle-hip,.846f);
                Vector3 knee=Bend(hip,ankle,Vector3.forward,.427f);
                Segment(thigh[i],hip,knee);
                Segment(shin[i],knee,ankle);
                foot[i].localPosition=ankle;
                foot[i].localRotation=Quaternion.Euler(lift*23,s*5,0);
                Vector3 shoulder=new(s*.23f,1.43f,0);
                Vector3 hand=new(s*.313f,.831f+weight*.096f,.084f-s*stride*.34f);
                hand=Vector3.Lerp(hand,grip+new Vector3(i==0?-.069f:0,i==0?-.042f:0,0),raise);
                Vector3 elbow=Bend(shoulder,hand,new Vector3(s*.35f,-raise,-1+raise),.329f);
                Segment(sleeve[i],shoulder,elbow);
                Segment(cuff[i],elbow,hand);
                if(i==1)
                {
                    gun.localPosition=hand;
                    gun.localRotation=Quaternion.Euler(Lerp(72,pitch-recoil*19,raise),-raise*14,0);
                }
            }
            coat?.Simulate(dt,velocity,stride*dir.z);
            hair?.Simulate(dt,velocity,stride);
            return weight>.13f&&FloorToInt((prior+PI/2)/PI)!=FloorToInt((phase+PI/2)/PI);
        }
    }
}
