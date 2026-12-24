using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>What the hands do while no gun is raised.</summary>
    internal enum Gesture { Rest, Talk, Cower, Surrender, Menace, Give, Phone, Ribs }

    /// <summary>Humanoid hand targets shared with the recoil and muzzle effects.</summary>
    public sealed class GunHands : MonoBehaviour
    {
        internal Animator Driver;
        internal Transform Weapon,Hand;
        internal float Aim,Kick,Low,Rest=1,Phase;
        internal float Seat;                        // chair height in metres, or zero while standing
        internal Vector3 Target;
        internal Gesture Act;                       // job at the door, or a keeper who protects his face
        internal float Worn;                        // how far a victim has been beaten down, 0 to 1
        internal float Buckle;                      // knees give way, 0 to 1
        internal float Lie;                         // limbs of a body on its back, 0 to 1. The root must lie as well
        internal float Tidy;                        // arms along the body on a stretcher, 0 to 1
        internal bool Straight;                     // legs stay together, so a skirt keeps its shape
        internal bool Riding;                       // in or beside a car: the pose below leads the whole body
        internal RidePose Pose;
        internal Transform Envelope;                // shown in the hand while money changes hands
        private Gesture playing;
        private float force;
        internal Transform Bat;                     // held in both fists while knees are broken
        internal bool Swings;
        private Vector3 reel;                       // direction and strength of the last blow taken, fades in a moment
        internal Vector3 Muzzle=>Weapon.TransformPoint(new Vector3(0,.067f,.207f));

        /// <summary>Take a blow: the head and the shoulders go where the fist went.</summary>
        internal void Reel(Vector3 blow)=>reel=blow;

        private void Sway()
        {
            if(reel.sqrMagnitude<.0004f)return;
            reel*=Mathf.Exp(-Time.deltaTime*7);
            Driver.bodyPosition+=reel*.13f;
            Driver.bodyRotation=Quaternion.AngleAxis(30*reel.magnitude,Vector3.Cross(Vector3.up,reel))*Driver.bodyRotation;
        }

        private void OnAnimatorIK(int layer)
        {
            if(Seat>0){SitStill();return;}
            if(Riding){Ride();return;}
            if(Lie>0 || Buckle>0){Collapse();return;}
            Sway();
            if(Aim<.01f && Perform())return;
            if(Aim<.01f)
            {
                if(Rest<.01f)return;
                float t=Time.time*1.35f+Phase;
                for(int hand=0;hand<2;hand++)
                {
                    var side=hand==0?-1:1;
                    var idleGoal=hand==0?AvatarIKGoal.LeftHand:AvatarIKGoal.RightHand;
                    Driver.SetIKPositionWeight(idleGoal,Rest*.91f);
                    Driver.SetIKPosition(idleGoal,transform.TransformPoint(new Vector3(
                        side*(.256f+Mathf.Sin(t)*.011f),1.005f+.015f*Mathf.Cos(t),.086f+side*.045f*Mathf.Sin(.6f*t))));
                }
                return;
            }
            var forward=transform.forward;
            var shoulder=transform.position+Vector3.up*(1.46f-Low*.44f);
            var axis=(Target-shoulder).normalized;
            if(axis.sqrMagnitude<.1f || Vector3.Dot(axis,forward)<.5f)axis=forward;
            var rot=Quaternion.LookRotation(axis)*Quaternion.Euler(-Kick*12,0,0);
            var grip=shoulder+axis*(.56f-Kick*.07f)+transform.right*.09f;
            Driver.SetLookAtWeight(Aim*.7f,.28f,.8f,.4f,.55f);
            Driver.SetLookAtPosition(Target);
            for(int i=0;i<2;i++)
            {
                var goal=i==0?AvatarIKGoal.LeftHand:AvatarIKGoal.RightHand;
                Driver.SetIKPositionWeight(goal,Aim);
                Driver.SetIKPosition(goal,grip+rot*(i==0?new Vector3(-.085f,-.04f,.03f):new Vector3(0,0,-.055f)));
            }
        }

        // Hands travel through reachable points in front of the chest. Returns false once they are back at rest.
        private bool Perform()
        {
            if(Act!=Gesture.Rest && force<.05f)playing=Act;
            force=Mathf.MoveTowards(force,Act==playing && Act!=Gesture.Rest?1:0,Time.deltaTime*4);
            if(force<=0){playing=Gesture.Rest;return false;}
            float t=Time.time+Phase;
            Bend();
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                Vector3 hand;
                if(playing==Gesture.Surrender)hand=new Vector3(side*.30f,1.80f+.02f*Mathf.Sin(t*5+i),.06f);
                else if(playing==Gesture.Cower)hand=new Vector3(side*.10f,1.50f-.34f*Worn+.02f*Mathf.Sin(t*9+i),.25f+.10f*Worn);
                else if(playing==Gesture.Menace)        // one finger in the other man's face, the other fist stays low
                    hand=i==0?new Vector3(-.27f,.98f,.12f):new Vector3(.12f,1.36f+.04f*Mathf.Sin(t*5.4f),.44f+.08f*Mathf.Max(0,Mathf.Sin(t*5.4f)));
                else if(playing==Gesture.Give)hand=i==0?new Vector3(-.25f,1.0f,.10f):new Vector3(.04f,1.13f+.01f*Mathf.Sin(t*2),.46f);
                else if(playing==Gesture.Phone)hand=i==0?new Vector3(-.12f,1.38f,.36f+.01f*Mathf.Sin(t*3)):new Vector3(.12f,1.62f+.01f*Mathf.Sin(t*4),.10f);
                else if(playing==Gesture.Ribs)hand=i==0?new Vector3(-.02f,1.10f,.19f):new Vector3(.27f,.98f,.12f);
                else hand=i==0?new Vector3(-.25f,1.0f,.10f):new Vector3(.17f+.05f*Mathf.Sin(t*1.9f),1.20f+.09f*Mathf.Sin(t*3.1f),.37f+.05f*Mathf.Sin(t*2.3f));
                var rest=new Vector3(side*.256f,1.005f,.086f);
                var goal=i==0?AvatarIKGoal.LeftHand:AvatarIKGoal.RightHand;
                Driver.SetIKPositionWeight(goal,.94f*Mathf.Max(Rest,force));
                Driver.SetIKPosition(goal,transform.TransformPoint(Vector3.Lerp(rest,hand,force)));
            }
            return true;
        }

        // A frightened person leans away, a beaten one folds up and sinks. The feet stay where they are, so the knees do the work.
        private void Bend()
        {
            float lean=playing switch{Gesture.Cower=>Mathf.Lerp(-9,24,Mathf.Clamp01(Worn*1.6f)),Gesture.Ribs=>13,Gesture.Menace=>5,_=>0};
            float sink=playing switch{Gesture.Cower=>.03f+.30f*Worn,Gesture.Ribs=>.03f,_=>0};
            if(lean==0 && sink==0)return;
            Driver.bodyPosition+=force*(Vector3.down*sink-transform.forward*(playing==Gesture.Cower?.07f*(1-Worn):0));
            Driver.bodyRotation=Quaternion.AngleAxis(force*lean,transform.right)*Driver.bodyRotation;
            Plant(force*Rest);
        }

        // Keep both feet at the place the clip gave them.
        private void Plant(float weight)
        {
            for(int i=0;i<2;i++)
            {
                var foot=i==0?AvatarIKGoal.LeftFoot:AvatarIKGoal.RightFoot;
                var at=Driver.GetIKPosition(foot);
                Driver.SetIKPositionWeight(foot,weight);
                Driver.SetIKPosition(foot,at);
            }
        }

        // First the knees give way and the hands go to the chest, then every limb finds its place on the ground.
        // All points belong to the body: up runs to the head and forward is the sky once the person lies on the back.
        private void Collapse()
        {
            float weight=Mathf.Max(Buckle,Lie);
            float mirror=Mathf.Repeat(Phase,2)<1?1:-1;             // not everybody falls into the same picture
            Driver.bodyPosition-=transform.up*(.42f*Buckle);
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                bool bent=side==mirror;
                var foot=i==0?AvatarIKGoal.LeftFoot:AvatarIKGoal.RightFoot;
                var knee=i==0?AvatarIKHint.LeftKnee:AvatarIKHint.RightKnee;
                var floor=bent && !Straight?new Vector3(side*.27f,.31f,-.02f):new Vector3(side*(Straight?.08f:.14f),.11f,-.02f);
                floor=Vector3.Lerp(floor,new Vector3(side*.09f,.10f,-.02f),Tidy);
                var ground=transform.TransformPoint(floor);
                Driver.SetIKPositionWeight(foot,weight);
                Driver.SetIKPosition(foot,Vector3.Lerp(Driver.GetIKPosition(foot),ground,Lie));
                Driver.SetIKRotationWeight(foot,Lie);
                Driver.SetIKRotation(foot,transform.rotation*Quaternion.Euler(0,side*34,0));
                Driver.SetIKHintPositionWeight(knee,Lie);
                Driver.SetIKHintPosition(knee,transform.TransformPoint(new Vector3(side*(bent?.75f:.2f),.55f,bent?.12f:.5f)));
                var hand=i==0?AvatarIKGoal.LeftHand:AvatarIKGoal.RightHand;
                var flung=bent?new Vector3(side*.42f,1.0f,-.05f):new Vector3(side*.61f,1.24f,-.05f);
                flung=Vector3.Lerp(flung,new Vector3(side*.25f,.96f,-.02f),Tidy);
                Driver.SetIKPositionWeight(hand,weight*.96f);
                Driver.SetIKPosition(hand,transform.TransformPoint(Vector3.Lerp(new Vector3(side*.08f,1.18f,.20f),flung,Lie)));
            }
            Driver.SetLookAtWeight(Lie*.75f*(1-Tidy),0,1,0,.6f);
            Driver.SetLookAtPosition(transform.TransformPoint(new Vector3(mirror*1.3f,1.75f,.75f)));
        }

        // Every limb goes to its place in the car. The clip below only gives the breathing.
        private void Ride()
        {
            float w=Pose.Weight;
            if(w<=0)return;
            Driver.bodyPosition=Vector3.Lerp(Driver.bodyPosition,Pose.Body,w);
            Driver.bodyRotation=Quaternion.Slerp(Driver.bodyRotation,Pose.Turn,w);
            Limb(AvatarIKGoal.LeftFoot,AvatarIKHint.LeftKnee,Pose.LeftFoot,Pose.LeftKnee,w);
            Limb(AvatarIKGoal.RightFoot,AvatarIKHint.RightKnee,Pose.RightFoot,Pose.RightKnee,w);
            Limb(AvatarIKGoal.LeftHand,AvatarIKHint.LeftElbow,Pose.LeftHand,Pose.LeftElbow,w);
            Limb(AvatarIKGoal.RightHand,AvatarIKHint.RightElbow,Pose.RightHand,Pose.RightElbow,w);
            Driver.SetIKRotationWeight(AvatarIKGoal.LeftFoot,w);
            Driver.SetIKRotation(AvatarIKGoal.LeftFoot,Pose.Soles);
            Driver.SetIKRotationWeight(AvatarIKGoal.RightFoot,w);
            Driver.SetIKRotation(AvatarIKGoal.RightFoot,Pose.Soles);
            Driver.SetLookAtWeight(w*.7f,.1f,.8f,0,.6f);
            Driver.SetLookAtPosition(Pose.Look);
        }

        /// <summary>The clothes and the visible hands of this person.</summary>
        internal Atelier Skin;
        private bool gripped;

        // The animator only places the wrists. How a hand lies on the wheel or a knee is decided after it.
        private void Grasp()
        {
            if(Skin==null || !Riding && !gripped)return;
            float share=Riding?Pose.Weight:0;
            gripped=share>0;
            if(share>0 && Pose.Palms>0 && Pose.Aim<=.5f && Driver.enabled)
            {
                Skin.Turn(0,Pose.LeftPalm,Pose.Palms*share);
                Skin.Turn(1,Pose.RightPalm,Pose.Palms*share);
            }
            Skin.Close(0,Pose.LeftGrip*share);
            Skin.Close(1,Mathf.Max(Pose.RightGrip,Pose.Aim*.9f)*share);     // a fist round the gun
        }

        private void Limb(AvatarIKGoal goal,AvatarIKHint joint,Vector3 at,Vector3 bend,float weight)
        {
            Driver.SetIKPositionWeight(goal,weight);
            Driver.SetIKPosition(goal,at);
            Driver.SetIKHintPositionWeight(joint,weight*.9f);
            Driver.SetIKHintPosition(joint,bend);
        }

        // No seated clip exists, so the hips go to the chair and the limbs follow through their targets.
        private void SitStill()
        {
            float t=Time.unscaledTime+Phase;        // a sit-down happens while the street is paused
            Driver.bodyPosition=transform.TransformPoint(new Vector3(0,Seat+.17f,-.04f+.006f*Mathf.Sin(t*1.1f)));
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                var foot=i==0?AvatarIKGoal.LeftFoot:AvatarIKGoal.RightFoot;
                var knee=i==0?AvatarIKHint.LeftKnee:AvatarIKHint.RightKnee;
                Driver.SetIKPositionWeight(foot,1);
                Driver.SetIKRotationWeight(foot,1);
                Driver.SetIKPosition(foot,transform.TransformPoint(new Vector3(side*.15f,.1f,.40f)));
                Driver.SetIKRotation(foot,transform.rotation);
                Driver.SetIKHintPositionWeight(knee,1);
                Driver.SetIKHintPosition(knee,transform.TransformPoint(new Vector3(side*.2f,Seat+.4f,.8f)));
                var hand=i==0?AvatarIKGoal.LeftHand:AvatarIKGoal.RightHand;
                // One hand moves a little while talking. The other rests on the table.
                float lift=i==0?0:Mathf.Max(0,Mathf.Sin(t*.8f))*Mathf.Abs(Mathf.Sin(t*2.3f))*.09f;
                Driver.SetIKPositionWeight(hand,1);
                Driver.SetIKPosition(hand,transform.TransformPoint(new Vector3(side*.14f,.80f+lift,.36f)));
            }
        }

        // ---------------------------------------------------------------- from a ragdoll to a posed body
        private Transform[] limbs;
        private Quaternion[] frozen;
        private Vector3 hips;
        private float ease;

        /// <summary>Remember the present pose and blend from it to the animated one. The first limb must be the hips.</summary>
        internal void Thaw(Transform[] bones)
        {
            limbs=bones;
            frozen??=new Quaternion[bones.Length];
            for(int i=0;i<bones.Length;i++)frozen[i]=i==0?bones[i].rotation:bones[i].localRotation;
            hips=bones[0].position;
            ease=1;
        }

        // Runs after the Animator, so the remembered pose can be mixed into the new one.
        private void Melt()
        {
            ease=Mathf.Max(0,ease-Time.deltaTime/.55f);
            float share=Mathf.SmoothStep(0,1,ease);
            limbs[0].SetPositionAndRotation(Vector3.Lerp(limbs[0].position,hips,share),Quaternion.Slerp(limbs[0].rotation,frozen[0],share));
            for(int i=1;i<limbs.Length;i++)limbs[i].localRotation=Quaternion.Slerp(limbs[i].localRotation,frozen[i],share);
        }

        // The bat continues the line from the shoulders through the fists.
        private void Swing()
        {
            if(!Bat)return;
            if(Bat.gameObject.activeSelf!=Swings)Bat.gameObject.SetActive(Swings);
            if(!Swings)return;
            var line=Hand.position-Driver.GetBoneTransform(HumanBodyBones.Neck).position;
            Bat.SetPositionAndRotation(Hand.position,Quaternion.LookRotation(line));
        }

        private void LateUpdate()
        {
            if(ease>0)Melt();
            Grasp();
            if(Envelope)
            {
                bool shown=playing==Gesture.Give && force>.35f;
                if(Envelope.gameObject.activeSelf!=shown)Envelope.gameObject.SetActive(shown);
                if(shown)Envelope.SetPositionAndRotation(Hand.position+transform.forward*.07f+Vector3.up*.02f,transform.rotation*Quaternion.Euler(0,0,8));
            }
            Swing();
            if(!Weapon || !Driver.enabled)return;      // civilians use the relaxed arms but carry nothing
            Weapon.position=Hand.position+transform.forward*.055f;
            var axis=Target-Weapon.position;
            var aimRotation=axis.sqrMagnitude>.01f?Quaternion.LookRotation(axis):transform.rotation;
            Weapon.rotation=Quaternion.Slerp(transform.rotation*Quaternion.Euler(72,0,0),
                aimRotation*Quaternion.Euler(-Kick*12,0,0),Aim);
        }
    }
}
