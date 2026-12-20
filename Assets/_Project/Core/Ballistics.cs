using System;
using System.Numerics;

namespace MafiaSim.Core
{
    public enum Contact { Miss, Wood, Steel, Glass, Torso, Head, Legs }

    public readonly struct Barrier
    {
        public readonly Vector3 Centre, Size;
        public readonly Contact Material;
        public Barrier(Vector3 centre,Vector3 size,Contact material)
        {
            Centre=centre; Size=size; Material=material;
        }

        // Clip the whole swept segment, including rounds that cross an object in one step.
        public bool Sweep(Vector3 origin,Vector3 delta,out float enter)
        {
            var low=Centre-Size*.5f;
            var high=Centre+Size*.5f;
            enter=0;
            float leave=1;
            return Clip(origin.X,delta.X,low.X,high.X,ref enter,ref leave)
                && Clip(origin.Y,delta.Y,low.Y,high.Y,ref enter,ref leave)
                && Clip(origin.Z,delta.Z,low.Z,high.Z,ref enter,ref leave);
        }
        private static bool Clip(float x,float step,float min,float max,ref float start,ref float end)
        {
            if(Math.Abs(step)<.000001f)return x>=min && x<=max;
            float a=(min-x)/step,b=(max-x)/step;
            start=Math.Max(start,Math.Min(a,b));
            end=Math.Min(end,Math.Max(a,b));
            return start<=end;
        }
    }

    public sealed partial class DistrictSimulation
    {
        public Barrier[][] Obstacles {get; private set;}
        private void StreetCover()
        {
            Obstacles=new Barrier[Catalog.Length][];
            for(int s=0;s<Catalog.Length;s++)
            {
                if(Catalog[s].Input==Goods.None)continue;
                var d=Catalog[s].Door;
                int side=d.X<0?-1:1;
                float x=d.X-side*2.15f;
                float parking=d.Z+(d.Z< -20?3.5f:2.48f);
                Obstacles[s]=new[]{
                    new Barrier(new Vector3(x,.56f,parking),new Vector3(1.95f,1.12f,5.04f),Contact.Steel),
                    new Barrier(new Vector3(x,1.37f,parking-.22f),new Vector3(1.62f,.5f,2.52f),Contact.Glass),
                    new Barrier(new Vector3(d.X-side*2.59f,.51f,d.Z-3.34f),new Vector3(.66f,1.02f,3.8f),Contact.Wood),
                    new Barrier(new Vector3(d.X-side*.61f,.65f,d.Z-3.34f),new Vector3(.66f,1.02f,3.8f),Contact.Wood)
                };
            }
        }

        private static float Noise(int index)
        {
            uint x=unchecked((uint)index*747796405u+2891336453u);
            x=unchecked(((x>>((int)(x>>28)+4))^x)*277803737u);
            return ((x>>22^x)&65535)/32767.5f-1;
        }

        private void Shoot(int s,int source,int intended)
        {
            ref var gun=ref Fighters[source];
            var from=Crew[source].Location;
            var to=Crew[intended].Location;
            bool low=InCover(intended);
            int seed=source*7919+gun.Shots*317+intended*17;
            float spread=Tactics.Dispersion*(Crew[source].Stance==Stance.Aggressive?1.32f:1);
            var origin=new Vector3(from.X,1.52f,from.Z);
            var aim=new Vector3(to.X,low?1.14f:1.32f,to.Z);
            var dir=Vector3.Normalize(aim-origin+new Vector3(0,.0001f,0));
            var right=Vector3.Cross(Vector3.UnitY,dir);
            var velocity=Vector3.Normalize(dir+right*Noise(seed)*spread+
                Vector3.UnitY*Noise(seed+41)*spread*1.65f)*Tactics.Velocity;
            var pos=origin;
            float energy=1;
            int passed=0;
            gun.Contact=Contact.Miss;
            gun.Victim=-1;
            // Resolve the short street flight in 2 ms substeps within the firing tick.
            for(int step=0;step<150 && Vector3.DistanceSquared(origin,pos)<400;step++)
            {
                const float dt=.002f;
                var delta=velocity*dt-new Vector3(0,4.905f*dt*dt,0);
                float first=2;
                int hit=-1,objectId=-1;
                Contact surface=Contact.Miss;
                var barriers=Obstacles[s];
                for(int k=0;k<barriers.Length;k++)
                {
                    if((passed & (1<<k))!=0)continue;
                    if(barriers[k].Sweep(pos,delta,out float t) && t<first)
                    {first=t;surface=barriers[k].Material;objectId=k;}
                }
                for(int j=0;j<Crew.Length;j++)
                {
                    if(j==source || !Ready(j,s))continue;
                    var p=Crew[j].Location;
                    float top=InCover(j)?1.42f:1.84f;
                    var body=new Barrier(new Vector3(p.X,top*.5f,p.Z),new Vector3(.43f,top,.43f),Contact.Torso);
                    if(body.Sweep(pos,delta,out float t) && t<first)
                    {
                        first=t;hit=j;objectId=-1;
                        float y=pos.Y+t*delta.Y;
                        surface=y>top-.23f?Contact.Head:y<top*.47f?Contact.Legs:Contact.Torso;
                    }
                }
                if(objectId>=0 && surface!=Contact.Steel)
                {
                    passed|=1<<objectId;
                    energy*=surface==Contact.Glass?.75f:1-Tactics.CoverPercent*.01f;
                    if(energy>.3f)
                    {
                        velocity*=.84f;
                        pos+=delta*first;
                        continue;
                    }
                }
                if(first<=1)
                {
                    pos+=delta*first;
                    gun.Contact=surface;
                    if(hit>=0 && Crew[hit].Family!=Crew[source].Family)
                    {
                        gun.Victim=hit;
                        float power=surface==Contact.Head?1.55f:surface==Contact.Legs?.65f:1;
                        if(Crew[hit].Stance==Stance.Defensive)power*=.85f;
                        hits[hit]+=Math.Max(1,(int)(Tactics.Damage*power*energy));
                        Fighters[hit].Impact=pos;
                        Fighters[hit].Impulse=Vector3.Normalize(velocity)*energy;
                        Fighters[hit].Wound=surface;
                    }
                    break;
                }
                pos+=delta;
                velocity.Y-=9.81f*dt;
                if(pos.Y<=0)break;
            }
            gun.End=pos;
        }
    }
}
