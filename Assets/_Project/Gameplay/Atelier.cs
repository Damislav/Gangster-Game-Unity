using System.IO;
using System.Text;
using UnityEngine;
using Breakwater;
using R=Breakwater.Batch.Ring;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    // Geometry is fitted offline to a common MakeHuman reference pose.
    // Bind each garment to the existing physical puppet without rescaling its joints.
    internal sealed class Atelier
    {
        static readonly string[] names={"Pelvis","Spine1","Spine2","Spine3","Neck1","NeckHead",
            "LArmUpper1","LArmForearm1","LArmHand","LLegUpper","LLegCalf","LLegAnkle",
            "RArmUpper1","RArmForearm1","RArmHand","RLegUpper","RLegCalf","RLegAnkle"};
        readonly Transform[] bones=new Transform[18];
        readonly Vector3[] source=new Vector3[18];
        readonly Matrix4x4[] bind=new Matrix4x4[18];
        readonly Transform root;
        readonly Workshop art;
        readonly Color fabric,hair;
        readonly float width;
        SkinnedMeshRenderer locks;
        readonly Hem skirt;
        SkinnedMeshRenderer suit;
        SkinnedMeshRenderer skin;
        readonly Quaternion[] palms=new Quaternion[2];
        readonly bool woman;
        readonly float stature;
        Vector3 lastVelocity,swing,speed;
        Quaternion previous;
        readonly float hairFlex,clothFlex;

        // Pedestrians reuse the meshes of a look that is already loaded. Bind poses depend only on the look.
        readonly Wardrobe wardrobe;
        readonly int look;
        readonly bool extra;

        internal Atelier(LittleItaly city,Animator animator,int id,Workshop art,Wardrobe wardrobe):this(city.models[id],animator,
            city.charter.appearances.Length>id?Clamp(city.charter.appearances[id],0,14):id%15,id,city.charter,art,wardrobe,false){}

        internal Atelier(Transform root,Animator animator,int look,int variant,Rossi.Data.GameConfigSO charter,Workshop art,Wardrobe wardrobe,bool extra)
        {
            this.art=art;
            this.root=root;
            this.look=look;
            this.wardrobe=wardrobe;
            this.extra=extra;
            var asset=Resources.Load<TextAsset>($"Atelier/Look{look:00}");
            using var reader=new BinaryReader(new MemoryStream(asset.bytes));
            woman=look==2 || look==7 || look==10 || look==12;
            width=(woman?.93f:1)+.035f*((look*7)%5-2);
            stature=(woman?-.058f:0)+.009f*((look*11)%7-3);
            hairFlex=charter.hairMotion;
            clothFlex=charter.clothMotion;
            var transforms=animator.GetComponentsInChildren<Transform>();
            for(int j=0;j<bones.Length;j++)
            {
                foreach(var t in transforms)if(t.name==names[j]){bones[j]=t;break;}
                source[j]=Read(reader);
            }
            for(int j=0;j<bones.Length;j++)bind[j]=Fit(j);
            for(int hand=0;hand<2;hand++)palms[hand]=Lay(hand);
            previous=bones[5].rotation;
            fabric=charter.wool[(look+(extra?variant:0))%charter.wool.Length];
            if(extra)fabric*=.72f+.11f*(variant*5%6);        // strangers wear duller cloth than the families
            hair=charter.hair[(look+(extra?variant:0))%charter.hair.Length];
            animator.GetComponentInChildren<SkinnedMeshRenderer>().enabled=false;
            if(wardrobe.Has(look))foreach(var piece in wardrobe.Pieces(look))Wear(piece);
            else while(reader.BaseStream.Position<reader.BaseStream.Length)ReadPart(reader);
            wardrobe.Close(look);
            Accessories(look);
            if(woman || look%3==0 && !extra)skirt=new Hem(art,root,bones,charter.clothMotion,woman,look,fabric);
        }

        void Accessories(int look)
        {
            var accent=art.Paint(look%3==0?0x764039:look%3==1?0x275550:0x403341,.47f);
            var cream=art.Paint(0xe4c89e,.45f);
            if(look==0 || look==4 || look==5 || look==6 || look==9 || look==13 || look==14)
            {
                var hat=art.Group(bones[5],"Felt • pinched crown");
                hat.root.rotation=root.rotation*Quaternion.Euler(4,0,look%2==0?3:-4);
                hat.root.localScale=Vector3.one/bones[5].lossyScale.x;
                hat.root.position=root.TransformPoint(Local(5)+new Vector3(0,stature-.013f,.032f));
                var felt=art.Tile("Tweed",look==4?0x856f50:look==5?0x574636:0x393336);
                hat.Loft(felt,default,new R[]{new(.094f,.12f,.134f),new(.095f,.164f,.19f),
                    new(.102f,.172f,.195f),new(.109f,.117f,.144f),new(.19f,.108f,.136f),
                    new(.211f,.104f,.132f),new(.218f,.094f,.115f),new(.206f,.077f,.094f),
                    new(.193f,.001f,.001f)},default,48);
                hat.Loft(accent,default,new R[]{new(.11f,.119f,.146f),new(.144f,.116f,.144f)},default,40);
                hat.Box(accent,new Vector3(-.117f,.126f,0),new Vector3(.012f,.026f,.067f));
                hat.Finish();
            }
            if(!woman)return;
            var silk=art.Group(bones[3],"Silk jabot • pearl fastening");
            silk.root.rotation=root.rotation;
            silk.root.localScale=Vector3.one/bones[3].lossyScale.x;
            silk.root.position=root.TransformPoint(new Vector3(0,1.485f+stature*.62f,.02f));
            var cloth=look==2 || look==10?cream:accent;
            silk.Loft(cloth,default,new R[]{new(-.136f,.018f,.02f,.156f),new(-.095f,.043f,.023f,.151f),
                new(-.028f,.04f,.025f,.134f),new(.026f,.055f,.029f,.1f),new(.08f,.041f,.022f,.075f)},default,30);
            silk.Loft(accent,default,new R[]{new(.042f,.089f,.095f),new(.059f,.096f,.099f),new(.086f,.08f,.084f)},default,32);
            for(int sign=-1;sign<=1;sign+=2)
                silk.Round(cloth,new Vector3(sign*.039f,.026f,.124f),new Vector3(.088f,.049f,.035f),Quaternion.Euler(0,0,sign*26));
            silk.Round(art.Brass,new Vector3(0,.026f,.145f),Vector3.one*.034f);
            silk.Round(cream,new Vector3(0,.026f,.156f),Vector3.one*.022f);
            silk.Finish();
        }

        static Vector3 Read(BinaryReader reader)=>new(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        Vector3 Local(int i)=>root.InverseTransformPoint(bones[i].position);

        Matrix4x4 Fit(int i)
        {
            var target=Local(i);
            Quaternion turn=Quaternion.identity;
            var scale=new Vector3(width,1,1);
            if(i<=3)
            {
                target=new Vector3(0,.945f+(source[i].y-source[0].y)*(1.12f+stature),source[i].z-source[0].z+.01f);
                scale.y=1.12f;
            }
            else if(i==4 || i==5)
            {
                target=Local(5)+(source[i]-source[5])*1.04f+new Vector3(0,.002f+stature,.025f);
                scale=Vector3.one*1.04f;
            }
            else
            {
                int seg=(i-6)%3;
                if(i==6 || i==12)target.y+=stature*.6f;
                if(seg<2)
                {
                    var src=source[i+1]-source[i];
                    var dst=Local(i+1)-target;
                    turn=Quaternion.FromToRotation(src,dst);
                    scale=Vector3.one*Clamp(dst.magnitude/src.magnitude,.87f,1.18f);
                }
                else if(i==8 || i==14)
                    turn=Quaternion.FromToRotation(source[i]-source[i-1],target-Local(i-1));
                else target.y=.085f;
            }
            return bones[i].worldToLocalMatrix*root.localToWorldMatrix*
                Matrix4x4.TRS(target,turn,scale)*Matrix4x4.Translate(-source[i]);
        }

        void ReadPart(BinaryReader reader)
        {
            int kind=reader.ReadByte(),len=reader.ReadByte(),count=reader.ReadInt32(),n=reader.ReadInt32();
            var name=Encoding.UTF8.GetString(reader.ReadBytes(len));
            var vertices=new Vector3[count];
            var tex=new Vector2[count];
            var weights=new BoneWeight[count];
            for(int j=0;j<count;j++)
            {
                vertices[j]=Read(reader);
                tex[j]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                weights[j]=new BoneWeight{boneIndex0=reader.ReadByte(),boneIndex1=reader.ReadByte(),
                    boneIndex2=reader.ReadByte(),boneIndex3=reader.ReadByte(),weight0=reader.ReadSingle(),
                    weight1=reader.ReadSingle(),weight2=reader.ReadSingle(),weight3=reader.ReadSingle()};
            }
            var triangles=new int[n];
            for(int j=0;j<n;j++)triangles[j]=reader.ReadInt32();
            var mesh=art.Keep(new Mesh{name=name,vertices=vertices,uv=tex,triangles=triangles,bindposes=bind,boneWeights=weights});
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            Shapes(kind,count,vertices,mesh);
            if(kind==0)for(int hand=0;hand<2;hand++)Fist(hand,vertices,weights,mesh);
            var piece=new Wardrobe.Piece{Name=name,Kind=kind,Mesh=mesh};
            wardrobe.Keep(look,piece);
            Wear(piece);
        }

        // Cloth and hair bend through blend shapes, so every wearer of a look can share one mesh.
        void Shapes(int kind,int count,Vector3[] vertices,Mesh mesh)
        {
            if(kind==1 && !woman)
            {
                var tails=new Vector3[count];
                for(int j=0;j<count;j++)
                {
                    float d=vertices[j].y-source[0].y;
                    float weight=Clamp01((.12f-d)/.22f)*Clamp01((d+.17f)/.08f);
                    if(vertices[j].z<source[0].z-.08f)tails[j]=Vector3.back*(.046f*weight);
                }
                mesh.AddBlendShapeFrame("Jacket vents",100,tails,null,null);
            }
            if(kind!=3)return;
            var deltas=new Vector3[count];
            for(int axis=0;axis<2;axis++)
            {
                for(int j=0;j<count;j++)
                {
                    var local=vertices[j]-source[5];
                    float length=Clamp01((.12f-local.y)/.18f);
                    float reach=woman?.056f:.014f;
                    deltas[j]=(axis==0?Vector3.right:Vector3.forward)*reach*length*length;
                }
                mesh.AddBlendShapeFrame(axis==0?"Sway":"Lift",100,deltas,null,null);
            }
        }

        // ---------------------------------------------------------------- hands
        // The visible hand hangs on one bone, so its fingers bend through a shape in the mesh and not through the skeleton.
        static readonly float[] knuckles={.50f,.70f,.84f};      // finger joints as shares of the length of the hand
        static readonly float[] bends={58,72,42};               // degrees of each joint in a closed fist
        const int FistFrames=5;                                 // steps on the way, because a fingertip travels on an arc

        // Fingers and back of a hand as it was modelled: arms half raised, palms to the hips, thumbs in front.
        void HandAxes(int hand,out int bone,out Vector3 along,out Vector3 palm,out Vector3 thumb)
        {
            bone=hand==0?8:14;
            float inwards=hand==0?1:-1;
            along=(source[bone]-source[bone-1]).normalized;
            palm=Vector3.ProjectOnPlane(new Vector3(inwards*.64f,-.77f,-.06f),along).normalized;
            thumb=Vector3.Cross(along,palm)*inwards;
        }

        // The same axes in the space of the hand bone, so a wrist can be turned by what the player sees.
        Quaternion Lay(int hand)
        {
            HandAxes(hand,out int bone,out var along,out var palm,out _);
            var turn=Quaternion.FromToRotation(source[bone]-source[bone-1],Local(bone)-Local(bone-1));
            return Quaternion.Inverse(bones[bone].rotation)*root.rotation*turn*Quaternion.LookRotation(along,-palm);
        }

        void Fist(int hand,Vector3[] vertices,BoneWeight[] weights,Mesh mesh)
        {
            HandAxes(hand,out int bone,out var along,out var palm,out var thumb);
            float length=0;
            for(int j=0;j<vertices.Length;j++)
                if(weights[j].boneIndex0==bone && weights[j].weight0>.5f)length=Max(length,Vector3.Dot(vertices[j]-source[bone],along));
            var normals=mesh.normals;
            var moved=new Vector3[vertices.Length];
            var turned=new Vector3[vertices.Length];
            for(int frame=1;frame<=FistFrames;frame++)
            {
                float share=frame/(float)FistFrames;
                for(int j=0;j<vertices.Length;j++)
                {
                    moved[j]=turned[j]=default;
                    if(weights[j].boneIndex0!=bone || weights[j].weight0<=.5f)continue;
                    var from=vertices[j]-source[bone];
                    var at=new Vector3(Vector3.Dot(from,thumb),Vector3.Dot(from,palm),Vector3.Dot(from,along))/length;
                    if(at.x>.25f && at.z<.57f)continue;                             // the thumb stays where it is
                    float size=Lerp(.86f,1,InverseLerp(-.24f,-.08f,at.x));          // the little finger is shorter
                    var to=at;
                    var turn=Quaternion.identity;
                    for(int k=2;k>=0;k--)
                    {
                        // The skin next to a joint follows half way, so the finger does not break.
                        float follow=SmoothStep(0,1,InverseLerp(knuckles[k]-.045f,knuckles[k]+.045f,at.z/size));
                        if(follow<=0)continue;
                        var pivot=new Vector3(at.x,Lerp(.05f,.19f,InverseLerp(.45f,1,knuckles[k])),knuckles[k]*size);
                        var bend=Quaternion.AngleAxis(-bends[k]*share*follow,Vector3.right);
                        to=pivot+bend*(to-pivot);
                        turn=bend*turn;
                    }
                    var normal=new Vector3(Vector3.Dot(normals[j],thumb),Vector3.Dot(normals[j],palm),Vector3.Dot(normals[j],along));
                    var after=turn*normal;
                    var step=(to-at)*length;
                    moved[j]=thumb*step.x+palm*step.y+along*step.z;
                    turned[j]=thumb*(after.x-normal.x)+palm*(after.y-normal.y)+along*(after.z-normal.z);
                }
                mesh.AddBlendShapeFrame(hand==0?"Left fist":"Right fist",share*100,moved,turned,null);
            }
        }

        /// <summary>Turn a wrist by the hand that is seen: fingers along the forward axis, back of the hand up.</summary>
        internal void Turn(int hand,Quaternion target,float share)
        {
            var wrist=bones[hand==0?8:14];
            wrist.rotation=Quaternion.Slerp(wrist.rotation,target*Quaternion.Inverse(palms[hand]),share);
        }

        /// <summary>Close the fingers of a hand, 0 open to 1 fist.</summary>
        internal void Close(int hand,float share)
        {
            if(!skin)return;
            share*=100;
            if(!Approximately(skin.GetBlendShapeWeight(hand),share))skin.SetBlendShapeWeight(hand,share);
        }

        void Wear(Wardrobe.Piece piece)
        {
            int kind=piece.Kind;
            string name=piece.Name;
            var part=Workshop.Node(name,root,default).gameObject.AddComponent<SkinnedMeshRenderer>();
            part.bones=bones;
            part.rootBone=bones[0];
            part.sharedMesh=piece.Mesh;
            part.localBounds=new Bounds(Vector3.zero,Vector3.one*3.4f);
            part.updateWhenOffscreen=!extra;
            part.quality=SkinQuality.Bone4;
            var mat=art.Keep(new Material(art.Paint(0xffffff,kind==4?.75f:kind==0?.36f:.25f)));
            mat.SetTexture("_BaseColorMap",Resources.Load<Texture2D>("Atelier/"+name));
            mat.SetColor("_BaseColor",kind switch{1=>fabric.linear,3=>hair.linear,6=>fabric.linear,_=>Color.white});
            if(kind==2 && woman)mat.SetColor("_BaseColor",new Color(.42f,.35f,.31f));
            if(kind==3 || kind==5)
            {
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.SetFloat("_AlphaCutoffEnable",1);
                mat.SetFloat("_AlphaCutoff",.42f);
                mat.SetFloat("_AlphaCutoffShadow",.42f);
                mat.SetFloat("_DoubleSidedEnable",1);
                mat.SetFloat("_CullMode",0);
                mat.SetFloat("_CullModeForward",0);
                mat.EnableKeyword("_DOUBLESIDED_ON");
                mat.renderQueue=2450;
            }
            part.sharedMaterial=mat;
            if(kind==1 && !woman)suit=part;
            if(kind==3)locks=part;
            if(kind==0)skin=part;
        }

        internal void Step(float dt,Vector3 velocity)
        {
            if(dt<=0)return;
            dt=Min(dt,.045f);
            var head=bones[5];
            var acceleration=root.InverseTransformDirection(Vector3.ClampMagnitude((velocity-lastVelocity)/dt,22));
            var angular=Clamp(DeltaAngle(previous.eulerAngles.y,head.eulerAngles.y)/dt,-240,240);
            lastVelocity=velocity;
            previous=head.rotation;
            var force=-acceleration+new Vector3(angular*.12f,0,-velocity.magnitude*2.7f);
            speed+=(force*3.4f-swing*122-speed*15)*dt;
            swing=Vector3.ClampMagnitude(swing+speed*dt,1);
            locks.SetBlendShapeWeight(0,swing.x*100*hairFlex);
            locks.SetBlendShapeWeight(1,swing.z*100*hairFlex);
            if(suit)suit.SetBlendShapeWeight(0,Clamp01(.17f*velocity.magnitude+Abs(angular)*.001f)*100*clothFlex);
            skirt?.Simulate(dt,velocity,acceleration,angular);
        }
    }
}
