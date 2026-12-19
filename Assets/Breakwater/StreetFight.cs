using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Workshop;
using static Breakwater.Soundstage;

namespace Breakwater
{
    internal sealed class StreetFight
    {
        internal sealed class Guard
        {
            public Performer Man;
            public CharacterController Body;
            public Vector3 Home;
            public int Zone;
            public float Health=86, Wait, Fall, Hit;
            public bool Alert;
        }
        sealed class Fuel
        {
            public Transform Tank;
            public BoxCollider Collider;
        }
        public readonly List<Guard> Guards=new();
        readonly List<Fuel> fuel=new();
        readonly Syndicate gang;
        readonly Soundstage audio;
        readonly Downpour fx;
        readonly ChaseCamera rig;
        readonly Motorcar car;
        public int Rounds { get; private set; }=9;
        public float Reloading { get; private set; }
        public float Kick {get; private set;}
        public float HitMark {get; private set;}
        public float Hurt {get; private set;}
        public float Raised {get; private set;}
        float delay;
        Vector3 player;
        public StreetFight(Workshop art,Transform parent,Syndicate gang,Soundstage audio,Downpour fx,ChaseCamera rig,Motorcar car)
        {
            this.gang=gang;this.audio=audio;this.fx=fx;this.rig=rig;this.car=car;
            void Enemy(float x,float z,int zone)
            {
                Vector3 p=new(x,.16f,z);
                var actor=new Performer(art,parent,p,false);
                var body=actor.Root.gameObject.AddComponent<CharacterController>();
                body.height=1.84f;
                body.radius=.318f;
                body.center=Vector3.up*.92f;
                actor.Root.rotation=Quaternion.Euler(0,180,0);
                Guards.Add(new Guard{Man=actor,Body=body,Zone=zone,Home=p,Wait=Random.Range(1.2f,2.4f)});
            }
            void Petrol(float x,float z)
            {
                var drum=art.Group(parent,"Petrol",new(x,.01f,z));
                var red=art.Paint(0xb22f1e,.57f,.44f);
                drum.Tube(red,default,new(0,1.12f,0),.436f,28);
                for(int i=0;i<4;i++)drum.Tube(art.Iron,new(0,i*.356f,0),new(0,.046f+i*.356f,0),.456f,28);
                drum.Tube(art.Paint(Ivory),new(0,.444f,0),new(0,.667f,0),.439f,28);
                drum.Tube(art.Iron,new(.21f,1.12f,0),new(.21f,1.17f,0),.083f);
                var col=drum.Solid(new(0,.56f,0),new(.87f,1.12f,.87f));
                drum.Finish();
                fuel.Add(new Fuel{Tank=drum.root,Collider=col});
            }
            Enemy(-3.3f,45,1);Enemy(3.88f,51,1);Enemy(-6.48f,58,1);
            Enemy(3.7f,114,2);Enemy(-3.75f,119,2);Enemy(6.43f,127,2);Enemy(7.46f,138,2);
            Petrol(-2.01f,44);Petrol(3.1f,49.5f);Petrol(2.12f,112);Petrol(-2.8f,118);
            new Motorcar(art,parent,new(2.77f,0,45),68,0x263531,false);
            new Motorcar(art,parent,new(-2.78f,0,114),-73,0x4a2d23,false);
        }

        public Guard Nearest(int zone,Vector3 position)
        {
            Guard result=null;
            float best=float.MaxValue;
            foreach(var g in Guards)
            {
                if(g.Zone!=zone||g.Health<=0)continue;
                float distance=(g.Man.Root.position-position).sqrMagnitude;
                if(distance<best){ best=distance;result=g; }
            }
            return result;
        }
        void Hit(Guard g,float amount)
        {
            if(g.Health<=0)return;
            HitMark=.19f;
            g.Health-=amount;
            g.Alert=true;g.Hit=.17f;
            if(g.Health<=0)
            {
                g.Body.enabled=false;
                gang.Defeat();
            }
        }
        void Harm(float damage)
        {
            Hurt=.28f;
            gang.Damage(damage*(car.Driven?.46f:1));
            rig.Kick(.054f);
        }
        void Explode(Fuel f)
        {
            Vector3 p=f.Tank.position+Vector3.up*.51f;
            f.Tank.gameObject.SetActive(false);
            audio.Play(Cue.Explosion,p);
            fx.Blast(p);
            rig.Kick(.46f*Clamp01(1-Vector3.Distance(p,player)/36));
            gang.Noise(9);
            foreach(var g in Guards)
            {
                float d=Vector3.Distance(g.Man.Root.position+Vector3.up,p);
                if(d<6)Hit(g,200*(1-d/6));
            }
            float distance=Vector3.Distance(p,player);
            if(distance<6)Harm((6-distance)*15);
        }

        public void Shoot(Vector3 muzzle,bool trigger,bool reload,float dt)
        {
            delay-=dt;
            Kick=MoveTowards(Kick,0,dt*6.4f);
            Raised-=dt;
            HitMark-=dt;
            Hurt-=dt;
            if(Reloading>0)
            {
                Reloading=Max(0,Reloading-dt);
                if(Reloading==0)Rounds=9;
                return;
            }
            if(car.Driven)return;
            if((reload&&Rounds<9)||Rounds==0)
            {
                Reloading=1.14f;
                audio.Play(Cue.Reload,muzzle);
                return;
            }
            if(delay>0||!trigger)return;
            Rounds--;delay=.238f;Raised=1.1f;Kick=1;
            var ray=rig.Lens.ViewportPointToRay(new Vector3(.5f,.5f,0));
            Vector3 target=Physics.Raycast(ray,out var aim,130)?aim.point:ray.GetPoint(130);
            Vector3 path=target-muzzle;
            bool struck=Physics.Raycast(muzzle,path.normalized,out var impact,path.magnitude+.15f);
            if(struck)
            {
                target=impact.point;
                foreach(var g in Guards)
                    if(impact.collider==g.Body)Hit(g,impact.point.y-g.Man.Root.position.y>1.49f?105:49);
                foreach(var drum in fuel)if(impact.collider==drum.Collider)Explode(drum);
            }
            fx.Shot(muzzle,target,impact.normal,struck);
            audio.Play(Cue.Fire,muzzle,.86f);
            rig.Kick(.055f);
            rig.Pitch=Max(-49,rig.Pitch-.83f);
            gang.Noise(2.8f);
        }
        public void Tick(Vector3 position,float dt)
        {
            player=position;
            Vector3 target=player+Vector3.up*(car.Driven?.93f:1.28f);
            foreach(var f in fuel)
                if(f.Tank.gameObject.activeSelf&&car.Driven&&car.Body.bounds.SqrDistance(f.Tank.position+Vector3.up*.5f)<.32f)
                    Explode(f);
            foreach(var g in Guards)
            {
                var actor=g.Man;
                Transform t=actor.Root;
                if(g.Health<=0)
                {
                    if(g.Fall<1)
                    {
                        g.Fall=MoveTowards(g.Fall,1,dt*1.83f);
                        t.localRotation=Quaternion.Euler(-90*g.Fall,t.eulerAngles.y,0);
                        t.position+=Vector3.up*dt*.29f;
                    }
                    continue;
                }
                Vector3 diff=position-t.position;
                diff.y=0;
                float d=diff.magnitude;
                if(car.Driven&&Abs(car.Speed)>4&&car.Body.bounds.SqrDistance(t.position+Vector3.up*.65f)<.26f)
                {
                    Hit(g,150);
                    gang.Noise(8);
                    continue;
                }
                if(d>41) {g.Alert=false;continue;}
                Vector3 origin=t.position+Vector3.up*1.48f;
                bool sight=!Physics.Linecast(origin,target,out var cover,Physics.DefaultRaycastLayers)||cover.collider==car.Body&&car.Driven;
                if(d<25&&sight)g.Alert=true;
                g.Wait-=g.Alert?dt:0;
                g.Hit-=dt;
                t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(diff.normalized+Vector3.forward*.001f),dt*235);
                Vector3 move=Vector3.zero;
                if(g.Alert&&d<33)
                {
                    Vector3 desired=g.Home+Vector3.right*(Sin(Time.time*.78f+g.Home.z)*1.32f);
                    if(!sight&&d>4)desired=Vector3.MoveTowards(desired,position,5);
                    move=Vector3.ClampMagnitude(desired-t.position,1)*1.56f;
                    if(sight&&d<29&&g.Wait<=0&&g.Hit<=0)
                    {
                        g.Wait=Random.Range(1.55f,2.75f);
                        var muzzle=actor.Muzzle.position;
                        bool hit=Random.value<Clamp(.87f-d*.017f,.33f,.83f);
                        Vector3 end=hit?target:target+Vector3.right*Random.Range(1.4f,3)+Vector3.up;
                        audio.Play(Cue.Fire,muzzle,.64f);
                        fx.Shot(muzzle,end,Vector3.up,false);
                        if(hit)Harm(Random.Range(8f,14));
                    }
                }
                g.Body.Move((move+Vector3.down*3)*dt);
                actor.Pose(move,g.Alert?1:0,0,g.Hit>0?1:0,dt);
            }
        }
    }
}
