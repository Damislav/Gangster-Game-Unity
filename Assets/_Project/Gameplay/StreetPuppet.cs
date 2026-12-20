using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using RootMotion.Dynamics;
using MafiaSim.Core;
using Breakwater;
using static UnityEngine.Mathf;


namespace Rossi.Gameplay
{
    internal sealed class StreetPuppet
    {
        readonly PuppetMaster puppet;
        readonly Animator animator;
        readonly GunHands hands;
        readonly PlayableGraph graph;
        readonly AnimationMixerPlayable mixer;
        readonly Transform root;
        Atelier clothes;
        Vector3 previousPosition,velocity;
        float locomotion;
        readonly float cadence;
        readonly float[] weights={1,0,0,0,0};
        int hitTick;
        bool initializedPose;
        float hitAge=100,downAge;
        bool fallen,frozen,impulsePending;
        /// <summary>Seconds this body has been simulated on the ground, or zero.</summary>
        internal float Loose=>fallen && !frozen?downAge:0;
        internal Vector3 Muzzle=>hands.Muzzle;
        /// <summary>Street position beneath the upper body, also while it lies on the ground.</summary>
        internal Vector3 Chest
        {
            get
            {
                var p=animator.GetBoneTransform(HumanBodyBones.Spine).position;
                p.y=LittleItaly.Pavement(p.x,p.z);
                return p;
            }
        }
        /// <summary>Stop simulating a body that has settled, so the ragdoll budget stays free for the next one.</summary>
        internal void Settle()
        {
            frozen=true;
            puppet.state=PuppetMaster.State.Frozen;
        }
        internal void Dispose(){if(graph.IsValid())graph.Destroy();}

        internal StreetPuppet(LittleItaly city,int i,Workshop art,Wardrobe wardrobe)
        {
            root=city.models[i];
            previousPosition=root.position;
            cadence=.94f+(i*7%11)*.012f;
            foreach(Transform child in root)
                if(child!=city.rings[i].transform)child.gameObject.SetActive(false);
            var actor=Object.Instantiate(city.charter.puppet,root,false);
            actor.name="District humanoid";
            actor.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            puppet=actor.GetComponentInChildren<PuppetMaster>();
            puppet.mode=PuppetMaster.Mode.Kinematic;
            puppet.blendTime=.09f;
            animator=actor.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController=null;
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("Mulberry motion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            mixer=AnimationMixerPlayable.Create(graph,5);
            for(int j=0;j<5;j++)
            {
                var clip=AnimationClipPlayable.Create(graph,city.charter.motion[j]);
                clip.SetApplyFootIK(false);
                clip.SetApplyPlayableIK(true);
                clip.SetTime(j==0?(i*3.721)%24:i*.113);
                graph.Connect(clip,0,mixer,j);
                mixer.SetInputWeight(j,weights[j]);
            }
            AnimationPlayableOutput.Create(graph,"Humanoid",animator).SetSourcePlayable(mixer);
            hands=animator.gameObject.AddComponent<GunHands>();
            hands.Driver=animator;
            hands.Phase=i*2.35f;
            hands.Hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            Outfit(city,i,art,wardrobe);
            graph.Play();
            graph.Evaluate(.03f);
        }

        private void Outfit(LittleItaly city,int i,Workshop art,Wardrobe wardrobe)
        {
            clothes=new Atelier(city,animator,i,art,wardrobe);
            var gun=art.Group(root,"Automatic • walnut and blued steel");
            hands.Weapon=gun.root;
            gun.Box(art.Iron,new Vector3(0,.07f,.076f),new Vector3(.042f,.053f,.249f));
            gun.Box(art.Chrome,new Vector3(0,.1f,.075f),new Vector3(.038f,.009f,.235f));
            gun.Box(art.Paint(0x4c2714),Vector3.zero,new Vector3(.042f,.141f,.055f),false,Quaternion.Euler(14,0,0));
            gun.Tube(art.Rubber,new Vector3(0,.07f,.196f),new Vector3(0,.07f,.21f),.013f);
            gun.Finish();
        }

        internal void Update(DistrictSimulation sim,int i,float dt)
        {
            var a=sim.Crew[i];
            var f=sim.Fighters[i];
            var delta=root.position-previousPosition;
            previousPosition=root.position;
            if(dt>0)
            {
                var measured=delta.sqrMagnitude>2?Vector3.zero:Vector3.ClampMagnitude(delta/dt,5);
                velocity=Vector3.Lerp(velocity,measured,1-Exp(-dt*12));
                locomotion=Lerp(locomotion,a.Travelling?velocity.magnitude:0,1-Exp(-dt*10));
                clothes.Step(dt,velocity);
            }
            bool down=a.Health==0 && a.Condition==Condition.Recovering;
            if(!down && fallen)
            {
                puppet.Resurrect();
                puppet.SwitchToKinematicMode();
                hands.Weapon.gameObject.SetActive(true);
                fallen=frozen=false;
                downAge=0;
                hitAge=100;
            }
            if(f.HitTick!=hitTick)
            {
                hitTick=f.HitTick;
                hitAge=0;
                impulsePending=true;
                puppet.SwitchToActiveMode();
            }
            if(down && !fallen && puppet.initiated && !puppet.muscles[0].rigidbody.isKinematic)
            {
                fallen=true;
                puppet.Kill();
                hands.Weapon.gameObject.SetActive(false);
            }
            hitAge+=dt;
            if(impulsePending && puppet.isActive)
            {
                Vector3 point=new(f.Impact.X,f.Impact.Y,f.Impact.Z);
                Rigidbody best=null;
                float min=float.MaxValue;
                foreach(var muscle in puppet.muscles)
                {
                    if(!muscle.rigidbody || muscle.rigidbody.isKinematic)continue;
                    float dist=(point-muscle.rigidbody.worldCenterOfMass).sqrMagnitude;
                    if(dist<min){min=dist;best=muscle.rigidbody;}
                }
                if(best)
                {
                    var impulse=new Vector3(f.Impulse.X,f.Impulse.Y,f.Impulse.Z);
                    best.AddForceAtPosition(impulse*(down?17:8),Vector3.Lerp(best.worldCenterOfMass,point,.3f),ForceMode.Impulse);
                    impulsePending=false;
                }
            }
            if(down){downAge+=dt;return;}
            if(!initializedPose && puppet.initiated){graph.Evaluate(.03f);initializedPose=true;}
            puppet.pinWeight=Lerp(.62f,1,Clamp01(hitAge*3));
            if(hitAge>.52f && puppet.mode!=PuppetMaster.Mode.Kinematic && !puppet.isSwitchingMode)puppet.SwitchToKinematicMode();
            bool armed=sim.Armed(i);
            var work=Working(sim,i);
            bool holdup=armed && work is JobKind.Raid or JobKind.Kidnap or JobKind.Kill;
            hands.Act=holdup?Gesture.Rest:work switch
            {
                null=>Gesture.Rest,
                JobKind.BeatUp or JobKind.BreakKnees or JobKind.Vandalize or JobKind.Torture or JobKind.Kill=>Gesture.Strike,
                _=>Gesture.Talk
            };
            bool engaged=holdup || armed && !a.Travelling && a.Destination>=0 && sim.Challenger[a.Destination]>=0 && a.Stance!=Stance.HoldFire;
            bool shooting=engaged && f.Shots>0 && f.NextShot>sim.Clock.Ticks;
            float remaining=(f.NextShot-sim.Clock.Ticks)*sim.Clock.Step;
            bool low=sim.InCover(i) && (!shooting || remaining<sim.Tactics.Interval*sim.Clock.Step*.53f);
            int next=low?3:engaged?4:0;
            float blend=1-Exp(-dt*11);
            float moving=engaged?0:SmoothStep(0,1,InverseLerp(.08f,.96f,locomotion));
            float running=SmoothStep(0,1,InverseLerp(1.35f,3.55f,locomotion));
            if(a.Health<45)running*=.42f;
            mixer.GetInput(0).SetSpeed(cadence);
            mixer.GetInput(1).SetSpeed(Clamp(locomotion/1.65f,.7f,1.35f)*cadence);
            mixer.GetInput(2).SetSpeed(Clamp(locomotion/3.95f,.72f,1.3f)*cadence);
            for(int j=0;j<5;j++)
            {
                float target=j==1?moving*(1-running):j==2?moving*running:j==next?1-moving:0;
                weights[j]=Lerp(weights[j],target,blend);
                mixer.SetInputWeight(j,weights[j]);
            }
            hands.Rest=weights[0];
            hands.Aim=Lerp(hands.Aim,engaged?1:0,blend);
            hands.Weapon.gameObject.SetActive(engaged || hands.Aim>.1f || armed && a.Order==Order.Takeover);
            hands.Low=weights[3];
            hands.Target=shooting?new Vector3(f.Aim.X,1.23f,f.Aim.Z):root.position+root.forward*4+Vector3.up*1.35f;
            hands.Kick=Max(0,hands.Kick-dt*7);
        }

        internal void Recoil()=>hands.Kick=1;

        // The job being done at the door right now, or null while walking and between jobs.
        private static JobKind? Working(DistrictSimulation sim,int i)=>
            sim.Jobs!=null && sim.Tasks[i].Active && sim.Tasks[i].Started>0?sim.Tasks[i].Kind:null;
    }
}
