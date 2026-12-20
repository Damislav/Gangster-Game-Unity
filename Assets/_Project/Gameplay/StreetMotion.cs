using Breakwater;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Interpolated street motion. None of the bone or garment offsets feed back into orders.</summary>
    internal sealed class StreetMotion
    {
        private readonly Transform waist;
        private readonly Transform[] legs=new Transform[2],feet=new Transform[2],arms=new Transform[2],
            shins=new Transform[2],gloves=new Transform[2];
        private readonly Transform pistol;
        private readonly Vector3[] basePositions=new Vector3[2], hands=new Vector3[2];
        private readonly Vector3 grip;
        private readonly Quaternion[] rest=new Quaternion[2];
        private readonly Quaternion holstered;
        internal Vector3 Muzzle=>pistol.TransformPoint(new Vector3(0,.078f,.20f));

        internal void Aim(float kick,bool low,float flinch)
        {
            waist.localPosition=Vector3.down*(low?.18f:0);
            waist.localRotation=Quaternion.Euler(-flinch*14,0,flinch*8);
            pistol.localPosition=new Vector3(.105f,1.42f,.58f-kick*.09f);
            pistol.localRotation=Quaternion.Euler(-kick*16,0,0);
            for(int i=0;i<2;i++)
            {
                var shoulder=arms[i].localPosition;
                var hand=pistol.localPosition+(i==0?new Vector3(-.07f,-.04f,0):Vector3.zero);
                var axis=hand-shoulder;
                var bend=Vector3.ProjectOnPlane(Vector3.down,axis).normalized;
                var elbow=(hand+shoulder)*.5f+bend*Sqrt(Max(0,.329f*.329f-axis.sqrMagnitude*.25f));
                arms[i].localRotation=Quaternion.FromToRotation(Vector3.down,elbow-shoulder);
                gloves[i].localPosition=elbow;
                gloves[i].localRotation=Quaternion.FromToRotation(Vector3.down,hand-elbow);
            }
        }
        private readonly Tailoring overcoat,locks;
        private float phase,weight;

        internal StreetMotion(Transform model,int id,Workshop workshop)
        {
            waist=model.Find("Balance");
            int leg=0,arm=0,shoe=0,calf=0,wrist=0;
            foreach(Transform part in model)
            {
                if(part.name.StartsWith("Trouser")) legs[leg++]=part;
                if(part.name.StartsWith("Brogue"))feet[shoe++]=part;
                if(part.name.StartsWith("Pleat"))shins[calf++]=part;
            }
            foreach(Transform part in waist)
            {
                if(part.name.StartsWith("Shoulder"))arms[arm++]=part;
                if(part.name.StartsWith("Glove"))gloves[wrist++]=part;
            }
            pistol=waist.Find("Service automatic");
            grip=pistol.localPosition;
            holstered=pistol.localRotation;
            for(int i=0;i<2;i++)rest[i]=gloves[i].localRotation;
            for(int i=0;i<feet.Length;i++)basePositions[i]=feet[i].localPosition;
            for(int i=0;i<2;i++)hands[i]=gloves[i].localPosition;
            var cloth=waist.Find("Double breasted").GetComponent<Renderer>().sharedMaterial;
            overcoat=new Tailoring(workshop,waist,cloth,false);
            if(id==2)locks=new Tailoring(workshop,waist.Find("Profile"),workshop.Paint(0x382119),true);
            phase=id*1.21f;
        }

        internal void Pose(Vector3 delta,float dt)
        {
            if(dt<=0)return;
            pistol.localRotation=holstered;
            var speed=Vector3.ClampMagnitude(delta/dt,6);
            phase+=Min(delta.magnitude*3.82f,dt*17);
            weight=MoveTowards(weight,Clamp01(speed.magnitude/2),dt*8);
            float stride=Sin(phase)*weight;
            waist.localPosition=Vector3.up*(-.04f*Abs(stride)+.006f*Sin(phase+Time.time*2.7f));
            waist.localRotation=Quaternion.Euler(weight*4,-stride*7,stride*1.8f);
            for(int i=0;i<2;i++)
            {
                int side=2*i-1;
                feet[i].localPosition=basePositions[i]+new Vector3(0,Max(0,Cos(phase)*side)*weight*.14f,side*stride*.34f);
                var axis=feet[i].localPosition-legs[i].localPosition;
                var knee=legs[i].localPosition+axis*.5f+Vector3.ProjectOnPlane(Vector3.forward,axis).normalized*
                    Sqrt(Max(0,.427f*.427f-axis.sqrMagnitude*.25f));
                shins[i].localPosition=knee;
                legs[i].localRotation=Quaternion.FromToRotation(Vector3.down,knee-legs[i].localPosition);
                shins[i].localRotation=Quaternion.FromToRotation(Vector3.down,feet[i].localPosition-knee);
                arms[i].localRotation=Quaternion.Euler(side*stride*21,0,side*7);
                var swing=new Vector3(0,weight*.04f,-side*stride*.111f);
                gloves[i].localPosition=hands[i]+swing;
                gloves[i].localRotation=rest[i];
                if(i==1)pistol.localPosition=grip+swing;
            }
            overcoat.Simulate(dt,speed,stride);
            locks?.Simulate(dt,speed,stride);
        }
    }
}
