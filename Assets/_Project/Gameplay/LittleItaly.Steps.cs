using MafiaSim.Core;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Continuous movement of the soldiers between two ticks of the simulation.</summary>
    public sealed partial class LittleItaly
    {
        private const float SideStep = 1.25f;       // metres per second for small corrections beside the recorded place
        private const float Cut=8;                  // a longer jump is bail, hospital or a recruit, nobody walks that

        // The way of one body: the last two recorded places, and how far the drawn body stands beside the record.
        private struct Trail
        {
            internal Vector3 From,To,Aside;
            internal double FromTime,ToTime;
            internal bool Known;
        }

        private Trail[] trails;

        /// <summary>
        /// Place of a soldier on the screen. The simulation moves twenty times per second, the body walks along the line between two ticks.
        /// Everything beside the record, such as room at a shared door or the distance of a punch, is walked and never slid.
        /// </summary>
        private Vector3 Walked(int i,Vector3 recorded,Vector3 wanted)
        {
            trails??=new Trail[models.Length];
            ref var trail=ref trails[i];
            var view=View;
            recorded.y=wanted.y=0;
            if(!trail.Known || (recorded-trail.To).sqrMagnitude>Cut*Cut)
                trail=new Trail{From=recorded,To=recorded,FromTime=view.Stamp,ToTime=view.Stamp,Aside=wanted-recorded,Known=true};
            else if(view.Stamp>trail.ToTime)
            {
                trail.From=trail.To;
                trail.FromTime=trail.ToTime;
                trail.To=recorded;
                trail.ToTime=view.Stamp;
            }
            float share=trail.ToTime>trail.FromTime?Clamp01((float)((view.Shown-trail.FromTime)/(trail.ToTime-trail.FromTime))):1;
            var goal=wanted-recorded;
            if((goal-trail.Aside).sqrMagnitude>Cut*Cut)trail.Aside=goal;
            // Whoever walks anyway takes the correction along the way.
            float pace=SideStep+(trail.To-trail.From).magnitude/Max(.01f,(float)(trail.ToTime-trail.FromTime))*.35f;
            trail.Aside=Vector3.MoveTowards(trail.Aside,goal,pace*view.SimStep);
            return Vector3.Lerp(trail.From,trail.To,share)+trail.Aside;
        }

        // The place from which a fist, a boot or a bat reaches the victim.
        private bool Reach(int i,Vector3 at,out Vector3 place)
        {
            place=at;
            if(!Beating.Of(Sim,charter.motion,i,View.Shown,out var moment) || !crowd)return false;
            ref var task=ref Sim.Tasks[i];
            if(task.Kind is not (JobKind.BeatUp or JobKind.BreakKnees))return false;
            int victim=task.Aim==Aim.Resident?task.Who:Sim.KeeperOf(task.Mark);
            if(victim<0 || !crowd.TryResident(victim,out var there))return false;
            var way=models[i].position-there;
            way.y=0;
            if(way.sqrMagnitude<.01f)way=-models[i].forward;
            place=there+way.normalized*moment.Blow(charter.motion,out _,out _).distance;
            place.y=0;
            return (place-at).sqrMagnitude<9;
        }
    }
}
