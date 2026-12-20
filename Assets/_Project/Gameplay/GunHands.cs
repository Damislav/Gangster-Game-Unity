using UnityEngine;

namespace Rossi.Gameplay
{
    /// <summary>Humanoid hand targets shared with the recoil and muzzle effects.</summary>
    public sealed class GunHands : MonoBehaviour
    {
        internal Animator Driver;
        internal Transform Weapon,Hand;
        internal float Aim,Kick,Low,Rest=1,Phase;
        internal float Seat;                        // chair height in metres, or zero while standing
        internal Vector3 Target;
        internal Vector3 Muzzle=>Weapon.TransformPoint(new Vector3(0,.067f,.207f));

        private void OnAnimatorIK(int layer)
        {
            if(Seat>0){SitStill();return;}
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

        private void LateUpdate()
        {
            if(!Weapon || !Driver.enabled)return;      // civilians use the relaxed arms but carry nothing
            Weapon.position=Hand.position+transform.forward*.055f;
            var axis=Target-Weapon.position;
            var aimRotation=axis.sqrMagnitude>.01f?Quaternion.LookRotation(axis):transform.rotation;
            Weapon.rotation=Quaternion.Slerp(transform.rotation*Quaternion.Euler(72,0,0),
                aimRotation*Quaternion.Euler(-Kick*12,0,0),Aim);
        }
    }
}
