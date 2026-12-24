using Breakwater;
using MafiaSim.Core;
using UnityEngine;

namespace Rossi.Gameplay
{
    internal sealed class Battlefield
    {
        private readonly LittleItaly city;
        private readonly Soundstage audio;
        private readonly Transform[] flashes,traces,impacts;
        private readonly float[] fired;
        private readonly int[] shots,punches;
        private readonly bool[] fallen;

        internal Battlefield(LittleItaly city,Workshop art,Soundstage audio)
        {
            this.city=city;
            this.audio=audio;
            var sim=city.Sim;
            int n=sim.Crew.Length;
            flashes=new Transform[n];
            traces=new Transform[n];
            origins=new Vector3[n];
            targets=new Vector3[n];
            impacts=new Transform[n];
            fired=new float[n];
            shots=new int[n];
            punches=new int[n];
            fallen=new bool[n];
            var flare=art.Lamp(0xffbb60,150);
            var spark=art.Lamp(0xffdda3,24);
            for(int i=0;i<n;i++)
            {
                var flash=art.Group(city.transform,"Muzzle burst");
                flash.Round(flare,Vector3.zero,new Vector3(.11f,.11f,.34f));
                flash.Finish(false);
                flashes[i]=flash.root;
                var line=art.Group(city.transform,"Street tracer");
                line.Box(spark,Vector3.zero,Vector3.one);
                line.Finish(false);
                traces[i]=line.root;
                var burst=art.Group(city.transform,"Impact • flecks");
                for(int j=0;j<7;j++)
                {
                    var direction=Quaternion.Euler(j*47,j*137,0)*Vector3.up;
                    burst.Bar(spark,direction*.05f,direction*(.09f+.031f*j),.009f);
                }
                burst.Finish(false);
                impacts[i]=burst.root;
                impacts[i].gameObject.SetActive(false);
                fired[i]=-10;
            }
            if(!city.coverPlaced)BuildCover(city,art);
        }

        private const float Flight=.07f,Streak=2.6f,Thickness=.007f,Glare=.0014f;      // seconds in the air, metres of light behind a bullet, metres across, extra width per metre from the camera
        private Vector3[] origins,targets;          // path of the last bullet of every soldier

        private void Launch(int i,Vector3 start,Vector3 end)
        {
            origins[i]=start;
            targets[i]=end;
            traces[i].rotation=Quaternion.LookRotation(end-start);
        }

        // A bullet is a short streak on its way. A line over the whole path would look like a plank from close by.
        private void Fly(int i,float age)
        {
            bool flying=age<Flight;
            if(traces[i].gameObject.activeSelf!=flying)traces[i].gameObject.SetActive(flying);
            if(!flying)return;
            float path=Vector3.Distance(origins[i],targets[i]),head=path*Mathf.Clamp01(age/Flight+.25f),tail=Mathf.Max(0,head-Streak);
            traces[i].position=Vector3.Lerp(origins[i],targets[i],path>0?(head+tail)*.5f/path:0);
            // Light keeps about two pixels on the screen. Without that the streak vanishes when the camera is high.
            float width=Mathf.Max(Thickness,Glare*Vector3.Distance(traces[i].position,city.lens.transform.position));
            traces[i].localScale=new Vector3(width,width,head-tail);
        }

        // Only the first prototype scene needs this. MainCity has cover prefabs that can be edited by hand.
        private static void BuildCover(LittleItaly city,Workshop art)
        {
            var sim=city.Sim;
            var wood=art.Paint(0x71442b,.24f);
            var edge=art.Paint(0xb38251,.27f);
            var batch=art.Group(city.transform,"Mulberry • timber freight");
            for(int s=0;s<sim.Catalog.Length;s++)
            {
                if(sim.Catalog[s].Input==Goods.None)continue;
                var obstacles=sim.Obstacles[s];
                var car=obstacles[0].Centre;
                new Motorcar(art,city.transform,new Vector3(car.X,0,car.Z),0,s%2==0?0x462526:0x1b383b,false);
                for(int k=2;k<obstacles.Length;k++)
                {
                    bool attack=k==2;
                    float dx=(sim.Catalog[s].Door.X>0?1:-1)*(attack?1:-1);
                    var c=obstacles[k].Centre;
                    var p=new Vector3(c.X,c.Y,c.Z);
                    batch.Solid(p,new Vector3(.66f,1.02f,3.8f));
                    batch.Box(wood,p,new Vector3(.62f,.96f,3.8f));
                    for(int t=-2;t<=2;t++)
                        batch.Box(edge,p+Vector3.forward*t*.92f,new Vector3(.67f,1,.08f));
                    for(int t=-1;t<=1;t+=2)
                        batch.Box(edge,p+Vector3.up*t*.42f,new Vector3(.68f,.09f,3.81f));
                    for(int t=-1;t<=1;t++)
                        batch.Bar(edge,p+new Vector3(-dx*.34f,-.37f,t-.48f),p+new Vector3(-dx*.34f,.37f,t+.48f),.065f);
                }
            }
            batch.Finish();
        }

        /// <summary>One shot outside a firefight, for a killing at a door.</summary>
        internal void Fire(int i,StreetPuppet rig,Vector3 end)
        {
            fired[i]=Time.unscaledTime;
            rig.Recoil();
            var start=rig.Muzzle;
            flashes[i].SetPositionAndRotation(start,city.models[i].rotation);
            Launch(i,start,end);
            audio.Play(Soundstage.Cue.Fire,start,.3f);
        }

        // A running man looks where he runs. Everybody else keeps his eyes on the enemy.
        private void Turn(Transform model,DistrictSimulation sim,int i)
        {
            ref var f=ref sim.Fighters[i];
            if(f.Feet==Footwork.Dash)return;                     // the body already follows its steps
            var to=f.Aim;
            if(sim.Foe(i)>=0)to=sim.Crew[sim.Foe(i)].Location;
            else if(f.Shots==0 && f.Punches==0 && f.Feet==Footwork.Hold)return;
            var axis=new Vector3(to.X-model.position.x,0,to.Z-model.position.z);
            if(axis.sqrMagnitude>.01f)model.rotation=Quaternion.RotateTowards(model.rotation,Quaternion.LookRotation(axis),Time.deltaTime*545);
        }

        private void Swing(int i,StreetPuppet rig,in Fighter f)
        {
            if(f.Victim<0)return;
            var hit=city.models[f.Victim].position+Vector3.up*1.5f;
            audio.Play(Soundstage.Cue.Punch,hit,.53f);
            if(f.Punches%3==0 && city.blood)city.blood.Splash(hit,hit-rig.Chest);
        }

        internal void Draw(int i,StreetPuppet rig)
        {
            var sim=city.Sim;
            var a=sim.Crew[i];
            var f=sim.Fighters[i];
            var model=city.models[i];
            bool fire=shots[i]!=f.Shots,swing=punches[i]!=f.Punches;
            shots[i]=f.Shots;
            punches[i]=f.Punches;
            bool fighting=sim.Fighting(i);
            bool aboard=city.cars && city.cars.Aboard(i);          // shoots out of the window of a car
            if(fighting && !aboard)Turn(model,sim,i);
            if(swing)Swing(i,rig,f);
            bool aiming=(fighting || aboard) && f.Shots>0 && f.LastShot+sim.Tactics.Interval*3>sim.Clock.Ticks;
            if(fire && aiming)fired[i]=Time.unscaledTime;
            float age=Time.unscaledTime-fired[i];
            if(aiming)
            {
                var end=new Vector3(f.End.X,f.End.Y,f.End.Z);
                if(fire)
                {
                    rig.Recoil();
                    if(f.Victim>=0 && city.blood)city.blood.Splash(end,end-rig.Muzzle);
                    bool hard=f.Contact==Contact.Steel || f.Contact==Contact.Wood;
                    impacts[i].position=end;
                    impacts[i].gameObject.SetActive(hard);
                    var start=rig.Muzzle;
                    flashes[i].SetPositionAndRotation(start,model.rotation);
                    Launch(i,start,end);
                    audio.Play(Soundstage.Cue.Fire,start,.22f);
                }
            }
            bool down=a.Health==0 && a.Condition==Condition.Recovering;
            if(down && !fallen[i] && city.blood)city.blood.Pool(rig.Chest);
            fallen[i]=down;
            flashes[i].gameObject.SetActive(age<.09f);
            Fly(i,age);
            if(age>.095f)impacts[i].gameObject.SetActive(false);
        }
    }
}
