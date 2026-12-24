using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Moves the models of the soldiers to their places in the simulation.</summary>
    public sealed partial class LittleItaly
    {
        private void SyncActors(float dt)
        {
            float smooth=1-Exp(-dt*22);
            View.Advance();
            if(cars)cars.Place();                   // seats move with the cars, so the cars come first
            for(int i=0;i<models.Length;i++)
            {
                var actor=Sim.Crew[i];
                if(!Present(i))continue;
                if(actor.Condition==Condition.Recovering && actor.Health==0)
                {
                    // The body stays where it fell until the bearers lift it. Then it follows the stretcher.
                    if(medics && medics.TryCarry(Aim.Person,i,out var bed,out var turn))motionRigs[i].Carry(bed,turn);
                    motionRigs[i].Update(Sim,i,dt*Time.timeScale);
                    rings[i].SetActive(false);
                    battle.Draw(i,motionRigs[i]);
                    continue;
                }
                if(cars && Ride(i,dt))continue;
                var point=actor.Location;
                // Separate actors standing at a shared door without changing the order's logical destination.
                float offset=0;
                for(int j=0;j<i;j++)
                    if(Sim.Crew[j].Location.Distance(point)<.38f)offset+=.79f;
                var recorded=new Vector3(point.X,0,point.Z);
                var position=recorded+Vector3.forward*offset;
                var model=models[i];
                if(actor.Destination>=0&&actor.Order==Order.Operate&&!actor.Travelling&&Sim.Challenger[actor.Destination]<0&&Sim.Foe(i)<0)
                    position=fronts[actor.Destination].transform.TransformPoint(new Vector3(offset,.135f,3.8f));
                else if(Reach(i,position,out var close))position=close;
                var before=model.position;
                position=Walked(i,recorded,position);
                // A kerb is one step up, not a ramp and not a jump.
                position.y=MoveTowards(before.y,Pavement(position.x,position.z),(before-position).sqrMagnitude>64?100:Max(View.SimStep,dt)*1.1f);
                bool walking=actor.Travelling || Sim.Shifting(i) || actor.Condition==Condition.Held;
                if(walking || Sim.Foe(i)>=0)
                {
                    // Soldiers walk around cars, so the body follows the real step and not the goal.
                    var direction=new Vector3(position.x-model.position.x,0,position.z-model.position.z);
                    if(walking && direction.magnitude>.25f*View.SimStep && View.SimStep>0)model.rotation=Quaternion.RotateTowards(model.rotation,Quaternion.LookRotation(direction),Max(View.SimStep,dt)*380);
                }
                else if(actor.Destination>=0 && Sim.Challenger[actor.Destination]<0)
                    model.rotation=Quaternion.RotateTowards(model.rotation,fronts[actor.Destination].transform.rotation*Quaternion.Euler(0,actor.Order==Order.Operate?0:180,0),dt*285);
                else if(stage && actor.Order==Order.Job && Sim.Tasks[i].Started>0)
                    model.rotation=Quaternion.RotateTowards(model.rotation,Facing(i),dt*285);
                model.position=position;
                motionRigs[i].Update(Sim,i,dt*Time.timeScale);
                battle.Draw(i,motionRigs[i]);
                if(i>=selected.Length)MarkTarget(i);
                else if(rings[i].activeSelf!=selected[i])rings[i].SetActive(selected[i]);
            }
            LimitBodies();
            if(services)return;                     // MainCity draws its vehicles with the service view
            for(int i=0;i<Sim.Trucks.Length;i++)
            {
                var vehicle=vehicles[i];
                var point=Sim.Trucks[i].Location;
                var goal=new Vector3(point.X,0,point.Z);
                if((goal-vehicle.position).sqrMagnitude>.01f)
                    vehicle.rotation=Quaternion.Slerp(vehicle.rotation,Quaternion.LookRotation(goal-vehicle.position),smooth);
                vehicle.position=Vector3.Lerp(vehicle.position,goal,smooth);
            }
        }

        // In a car the seat decides, not the pavement. Returns false for everybody on foot.
        private bool Ride(int i,float dt)
        {
            var ring=rings[i].transform;
            if(!cars.TryRider(i,out var root,out var heading,out var pose))
            {
                if(ringSize!=Vector3.zero && ring.localScale!=ringSize)(ring.localScale,ring.localPosition)=(ringSize,ringPlace);
                return false;
            }
            if(ringSize==Vector3.zero)(ringSize,ringPlace)=(ring.localScale,ring.localPosition);
            if(trails!=null)trails[i].Known=false;          // the way on foot begins again at the door
            models[i].SetPositionAndRotation(root,heading);
            motionRigs[i].Ride(pose,dt*Time.timeScale,View.SimStep);
            battle.Draw(i,motionRigs[i]);
            bool marked=i<selected.Length && selected[i];
            if(rings[i].activeSelf!=marked)rings[i].SetActive(marked);
            // The ring goes round the whole car. Under a seat nobody would see it.
            if(marked)ring.localScale=ringSize*CarRing;
            if(marked)ring.position=cars.CarOf(i).position+Vector3.up*ringPlace.y;
            return true;
        }

        private const float CarRing=4.6f;           // a ring round a car instead of a person
        private Vector3 ringSize,ringPlace;

        // A soldier at work looks at the door, at the man he talks to or at the truck he stopped.
        private Quaternion Facing(int i)
        {
            ref var task=ref Sim.Tasks[i];
            Vector3 target;
            if(task.Aim==Aim.Address)
            {
                // A keeper on the step is looked in the eye. Otherwise the soldier faces the door.
                int keeper=task.Kind==JobKind.Torture?-1:Sim.KeeperOf(task.Mark);
                if(keeper<0 || !crowd || !crowd.TryResident(keeper,out target))return stage.Facing(task.Kind==JobKind.Torture?Sim.Crew[i].Home:task.Mark);
            }
            else if(task.Aim==Aim.Resident)
            {
                if(!crowd || !crowd.TryResident(task.Who,out target))return models[i].rotation;
            }
            else target=(task.Aim==Aim.Person?models[task.Who]:vehicles[task.Who]).position;
            var axis=target-models[i].position;
            axis.y=0;
            return axis.sqrMagnitude>.01f?Quaternion.LookRotation(axis):models[i].rotation;
        }

        private StreetView view;
        /// <summary>Clocks and street plan shared by everybody drawn on the pavement.</summary>
        internal StreetView View=>view??=new StreetView(this);

        /// <summary>A blow lands on somebody.</summary>
        internal void Thud(Vector3 at)=>soundtrack.Play(Breakwater.Soundstage.Cue.Punch,at,.5f);

        /// <summary>Whether a soldier walks a civilian prisoner away and keeps the gun on them.</summary>
        internal bool Escorting(int member)=>crowd && crowd.Escorting(member);

        /// <summary>
        /// Ground under the chest and the flat direction to the head of somebody lying in the street: a soldier (Aim.Person)
        /// or a civilian (Aim.Resident). The stretcher bearers use it to lift the body and to draw the chalk outline.
        /// </summary>
        internal bool TryBody(Aim kind,int who,out Vector3 chest,out Vector3 head)
        {
            chest=head=default;
            if(kind==Aim.Resident)return crowd && crowd.TryBody(who,out chest,out head);
            if(kind!=Aim.Person || (uint)who>=motionRigs.Length || !models[who].gameObject.activeInHierarchy)return false;
            if(Sim.Crew[who].Health>0 || Sim.Crew[who].Condition!=Condition.Recovering)return false;
            chest=motionRigs[who].Chest;
            head=motionRigs[who].Headward;
            return true;
        }

        // Keeps at most the chosen number of bodies in full physics. The body that fell first settles first.
        private void LimitBodies()
        {
            int budget=graphics?graphics.Current.ragdolls:motionRigs.Length,loose=0,oldest=-1;
            for(int i=0;i<motionRigs.Length;i++)
            {
                float age=motionRigs[i].Loose;
                if(age<=0)continue;
                loose++;
                if(age>1.5f && (oldest<0 || age>motionRigs[oldest].Loose))oldest=i;
            }
            if(oldest>=0 && (loose>budget || motionRigs[oldest].Loose>6))motionRigs[oldest].Settle();
        }
    }
}
