using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using RootMotion.Dynamics;
using MafiaSim.Core;
using Rossi.Data;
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
        readonly BodyMotion motion;
        readonly MotionSO set;
        readonly Transform root,ring;
        readonly LittleItaly city;
        Atelier clothes;
        Vector3 previousPosition,velocity;
        float yaw;
        int punches;
        double punchedAt=-100;
        int hitTick;
        bool initializedPose;
        float hitAge=100,downAge;
        bool fallen,frozen,impulsePending,carried;
        Transform[] limbs;                          // hips first, for the blend from the ragdoll pose to the stretcher pose
        static readonly HumanBodyBones[] skeleton={HumanBodyBones.Hips,HumanBodyBones.Spine,HumanBodyBones.Chest,HumanBodyBones.Neck,HumanBodyBones.Head,
            HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg,HumanBodyBones.LeftLowerLeg,HumanBodyBones.LeftFoot,HumanBodyBones.RightUpperLeg,HumanBodyBones.RightLowerLeg,HumanBodyBones.RightFoot};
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
        /// <summary>Flat direction from the hips to the head, also while the body lies on the ground.</summary>
        internal Vector3 Headward
        {
            get
            {
                var axis=animator.GetBoneTransform(HumanBodyBones.Head).position-animator.GetBoneTransform(HumanBodyBones.Hips).position;
                axis.y=0;
                return axis.sqrMagnitude>.0001f?axis.normalized:root.forward;
            }
        }

        /// <summary>
        /// Lie on the back on a stretcher. The ragdoll must have come to rest first, then the animated body takes over
        /// and blends from the pose on the ground into a tidy one.
        /// </summary>
        /// <param name="bed">Middle of the stretcher surface.</param>
        /// <param name="turn">Forward points to the head end, up to the sky.</param>
        internal void Carry(Vector3 bed,Quaternion turn)
        {
            if(!carried)
            {
                if(!puppet.isFrozen){Settle();return;}         // a moving ragdoll cannot be lifted yet
                carried=true;
                hands.Thaw(Limbs());
                animator.enabled=true;
                hands.Act=Gesture.Rest;
                hands.Aim=0;
                hands.Weapon.gameObject.SetActive(false);
                hands.Lie=hands.Tidy=1;
            }
            var sky=turn*Vector3.up;
            var head=turn*Vector3.forward;
            root.SetPositionAndRotation(bed+sky*.13f-head*.95f,Quaternion.LookRotation(sky,head));
        }

        private Transform[] Limbs()
        {
            if(limbs!=null)return limbs;
            int count=0;
            foreach(var bone in skeleton)if(animator.GetBoneTransform(bone))count++;
            limbs=new Transform[count];
            count=0;
            foreach(var bone in skeleton){var t=animator.GetBoneTransform(bone);if(t)limbs[count++]=t;}
            return limbs;
        }

        private Renderer[] looks;                   // everything that is visible on this person, without the selection ring
        private bool veiled;

        /// <summary>Leave this person out of the picture for a while.</summary>
        internal void Veil(bool on)
        {
            if(veiled==on)return;
            veiled=on;
            looks??=System.Array.FindAll(root.GetComponentsInChildren<Renderer>(true),part=>!ring || !part.transform.IsChildOf(ring));
            foreach(var part in looks)if(part)part.forceRenderingOff=on;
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
            ring=city.rings[i].transform;
            previousPosition=root.position;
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
            set=city.charter.motion;
            motion=new BodyMotion(graph,animator,set,i*1.013f);
            hands=animator.gameObject.AddComponent<GunHands>();
            hands.Driver=animator;
            hands.Phase=i*2.35f;
            hands.Hand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            this.city=city;
            Outfit(city,i,art,wardrobe);
            graph.Play();
            graph.Evaluate(.03f);
        }

        private void Outfit(LittleItaly city,int i,Workshop art,Wardrobe wardrobe)
        {
            clothes=new Atelier(city,animator,i,art,wardrobe);
            hands.Skin=clothes;
            var gun=art.Group(root,"Automatic • walnut and blued steel");
            hands.Weapon=gun.root;
            gun.Box(art.Iron,new Vector3(0,.07f,.076f),new Vector3(.042f,.053f,.249f));
            gun.Box(art.Chrome,new Vector3(0,.1f,.075f),new Vector3(.038f,.009f,.235f));
            gun.Box(art.Paint(0x4c2714),Vector3.zero,new Vector3(.042f,.141f,.055f),false,Quaternion.Euler(14,0,0));
            gun.Tube(art.Rubber,new Vector3(0,.07f,.196f),new Vector3(0,.07f,.21f),.013f);
            gun.Finish();
            // Money for a bribe travels in a plain envelope. Seen only while it changes hands.
            var paper=art.Group(root,"Envelope • manila");
            paper.Box(art.Paint(0xc9b48a,.3f),Vector3.zero,new Vector3(.11f,.005f,.16f));
            paper.Finish(false);
            hands.Envelope=paper.root;
            paper.root.gameObject.SetActive(false);
            // A bat for the knees. It grows forward out of the fists.
            var bat=art.Group(root,"Bat • ash wood");
            bat.Tube(art.Paint(0x8a6236,.45f),new Vector3(0,0,-.1f),new Vector3(0,0,.32f),.017f);
            bat.Tube(art.Paint(0x8a6236,.45f),new Vector3(0,0,.32f),new Vector3(0,0,.74f),.031f);
            bat.Finish();
            hands.Bat=bat.root;
            bat.root.gameObject.SetActive(false);
        }

        internal void Update(DistrictSimulation sim,int i,float dt)
        {
            var a=sim.Crew[i];
            var f=sim.Fighters[i];
            if(riding)StepOut();
            var delta=root.position-previousPosition;
            previousPosition=root.position;
            var view=city.View;
            float turned=0;
            delta.y=0;
            if(dt>0 && view.SimStep>0)
            {
                var measured=delta.sqrMagnitude>9?Vector3.zero:Vector3.ClampMagnitude(delta/view.SimStep,6);
                velocity=Vector3.Lerp(velocity,measured,1-Exp(-dt*16));
                turned=Abs(DeltaAngle(yaw,root.eulerAngles.y))/view.SimStep;
                clothes.Step(dt,velocity);
            }
            yaw=root.eulerAngles.y;
            bool down=a.Health==0 && a.Condition==Condition.Recovering;
            if(!down && fallen)
            {
                if(carried)
                {
                    // Home from the ward: stand up straight again.
                    carried=false;
                    hands.Lie=hands.Tidy=0;
                    var ahead=Vector3.ProjectOnPlane(root.up,Vector3.up);
                    root.rotation=ahead.sqrMagnitude>.001f?Quaternion.LookRotation(ahead):Quaternion.identity;
                }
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
                hands.Reel(new Vector3(f.Impulse.X,0,f.Impulse.Z).normalized*.8f);
                puppet.SwitchToActiveMode();
            }
            // A blast or a fire kills without a bullet, so nothing has woken the body yet.
            if(down && !fallen && puppet.initiated && puppet.mode==PuppetMaster.Mode.Kinematic && !puppet.isSwitchingMode)
            {
                hitAge=0;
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
            if(down){downAge+=dt;hands.Swings=false;return;}
            if(!initializedPose && puppet.initiated){graph.Evaluate(.03f);initializedPose=true;}
            puppet.pinWeight=Lerp(.62f,1,Clamp01(hitAge*3));
            if(hitAge>.52f && puppet.mode!=PuppetMaster.Mode.Kinematic && !puppet.isSwitchingMode)puppet.SwitchToKinematicMode();
            bool armed=sim.Armed(i);
            var work=Working(sim,i);
            bool escort=armed && a.Condition==Condition.Active && city.Escorting(i);
            bool holdup=armed && work is JobKind.Raid or JobKind.Kidnap or JobKind.Kill || escort && work==null;
            bool fighting=sim.Fighting(i),shoots=fighting && sim.UsesGun(i),dashing=f.Feet==Footwork.Dash;
            hands.Act=a.Condition==Condition.Held?Gesture.Surrender:holdup || fighting?Gesture.Rest:Job(sim,i,work);
            // Runners keep the gun down. Behind cover the gun comes up only for the next burst.
            bool low=sim.Ducked(i),engaged=holdup || shoots && !dashing;
            bool shooting=engaged && f.Shots>0;
            int next=low?3:engaged?4:0;
            float blend=1-Exp(-dt*11);
            hands.Swings=false;
            if(a.Condition==Condition.Active && !shoots)
            {
                if(fighting)Fists(sim,f,view);
                else Beat(sim,i,view);
            }
            if(dt>0)motion.Step(root.InverseTransformDirection(velocity),turned,view.SimStep,next switch{3=>1,4=>2,_=>0});
            hands.Rest=motion.Rest;
            hands.Aim=Lerp(hands.Aim,engaged && !low?1:0,blend);
            hands.Weapon.gameObject.SetActive(engaged || shoots || hands.Aim>.1f || armed && a.Order==Order.Takeover);
            hands.Low=motion.Low;
            hands.Target=shooting?new Vector3(f.Aim.X,1.23f,f.Aim.Z):root.position+root.forward*4+Vector3.up*(escort?.9f:1.35f);
            hands.Kick=Max(0,hands.Kick-dt*7);
        }

        bool riding;

        /// <summary>
        /// The body belongs to a car: getting in, sitting or getting out. The key poses lead and the physics of the body rests,
        /// because a ragdoll in a cabin would push against the doors.
        /// </summary>
        internal void Ride(in RidePose pose,float dt,float simStep)
        {
            if(!riding)
            {
                riding=hands.Riding=true;
                puppet.mode=PuppetMaster.Mode.Disabled;
                hands.Act=Gesture.Rest;
                hands.Swings=false;
                previousPosition=root.position;
            }
            var delta=root.position-previousPosition;
            previousPosition=root.position;
            delta.y=0;
            // Only the last steps to the door are walked. Once the pose leads, the legs of the clip must rest.
            var pace=simStep>0 && pose.Weight<1?Vector3.ClampMagnitude(delta/simStep,3):Vector3.zero;
            if(dt>0)
            {
                velocity=Vector3.Lerp(velocity,pace,1-Exp(-dt*16));
                motion.Step(root.InverseTransformDirection(velocity),0,simStep,0);
                clothes.Step(dt,velocity);
            }
            yaw=root.eulerAngles.y;
            hands.Pose=pose;
            hands.Rest=1;
            hands.Aim=pose.Aim;
            hands.Target=pose.Target;
            hands.Kick=Max(0,hands.Kick-dt*7);
            bool drawn=pose.Aim>.1f;
            if(hands.Weapon.gameObject.activeSelf!=drawn)hands.Weapon.gameObject.SetActive(drawn);
        }

        private void StepOut()
        {
            riding=hands.Riding=false;
            hands.Aim=0;
            puppet.mode=PuppetMaster.Mode.Kinematic;
            previousPosition=root.position;
            velocity=Vector3.zero;
        }

        // What the hands do during a job at a door or with a person. Talkers take turns, a bribe changes hands halfway.
        private static Gesture Job(DistrictSimulation sim,int i,JobKind? work)
        {
            if(work==null)return Gesture.Rest;
            ref var task=ref sim.Tasks[i];
            float done=Civilian.Progress(sim,task);
            double now=sim.Clock.Seconds;
            return work switch
            {
                JobKind.BeatUp or JobKind.Vandalize or JobKind.Torture or JobKind.Kill or JobKind.BreakKnees=>Gesture.Rest,      // the whole body does it
                JobKind.Threaten or JobKind.Extort or JobKind.Kidnap=>Gesture.Menace,
                JobKind.Bribe when done>.45f && done<.8f=>Gesture.Give,
                JobKind.Talk or JobKind.Bribe=>StreetView.SoldierSpeaks(now,i)?Gesture.Talk:Gesture.Rest,
                _=>Gesture.Talk
            };
        }

        internal void Recoil()=>hands.Kick=1;

        // A fight between two men who both hit. The wind-up starts before the blow is due, so fist and reaction meet.
        private void Fists(DistrictSimulation sim,in Fighter f,StreetView view)
        {
            if(punches!=f.Punches){punches=f.Punches;punchedAt=view.Shown;}
            if(f.Feet!=Footwork.Hold)return;                        // runs at the other man first
            float until=(float)(f.NextPunch*sim.Clock.Step-view.Shown),since=(float)(view.Shown-punchedAt);
            if(until<0)until=100;
            bool hook=(since<until?punches:punches+1)%3==0;
            var blow=hook?set.hook:set.cross;
            // Between two blows the guard stays up and the weight shifts from foot to foot.
            if(!blow.Time(until,since,out float at))at=.35f+.25f*Sin((float)(view.Shown*3.1f)+hands.Phase);
            motion.Take(hook?Move.Hook:Move.Cross,at);
        }

        // A beating without an answer, or fists against a shop.
        private void Beat(DistrictSimulation sim,int i,StreetView view)
        {
            if(!Beating.Of(sim,set,i,view.Shown,out var moment))return;
            hands.Swings=moment.Bat;
            moment.Blow(set,out var move,out float at);
            motion.Take(move,at);
        }

        // The job being done at the door right now, or null while walking and between jobs.
        private static JobKind? Working(DistrictSimulation sim,int i)=>
            sim.Jobs!=null && sim.Tasks[i].Active && sim.Tasks[i].Started>0 && sim.Foe(i)<0?sim.Tasks[i].Kind:null;
    }
}
