using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>The street camera: gliding, eye level, walls and looks inside a building.</summary>
    public sealed partial class LittleItaly
    {
        [Header("Camera reach"), SerializeField, Tooltip("Metres between avenues and between cross streets.")] private Vector2 streetGrid=new(44,53.3f);
        [SerializeField, Tooltip("How far the street camera may travel from the middle of the district. People walk this far.")] private Vector2 cameraReach=new(84,74);

        [SerializeField, Tooltip("Groups of parked vehicles. The close camera looks through a vehicle it stands in.")] private Transform[] parkedGroups;

        private readonly NearVehicles nearVehicles=new();
        private Overpass overpass;                  // elevated railway, or null

        // Every vehicle the camera could end up in. Called once, after all pools are ready.
        private void WatchVehicles()
        {
            foreach(var truck in vehicles)nearVehicles.Add(truck);
            if(services){nearVehicles.Add(services.PatrolCar);nearVehicles.Add(services.AmbulanceCar);}
            if(traffic)traffic.List(nearVehicles);
            if(rails)rails.List(nearVehicles);
            if(parkedGroups!=null)foreach(var group in parkedGroups)nearVehicles.AddGroup(group);
            overpass=FindAnyObjectByType<Overpass>();
            if(overpass)overpass.Prepare(rails);
            // Lamps carry their own marker, so no list in the scene has to be kept up to date when the street changes.
            foreach(var lamp in FindObjectsByType<LensClearance>(FindObjectsInactive.Exclude))nearVehicles.Add(lamp.transform,lamp.Margin);
        }

        private const float WalkEdge=6.7f;         // what the eye level view looks at. Leaves room for the camera itself before the shop windows
        private const float Wall=7.4f;              // the eye level view stays this close to a street centre, in front of the houses

        private void PositionCamera(float dt)
        {
            TurnMap();
            // The finished map fits on the screen, so there is less to pan.
            float map=territory?territory.BlendAt(desiredDistance):0,wide=Lerp(crossStreet?cameraReach.x:22,14,map),deep=Lerp(crossStreet?cameraReach.y:52,18,map);
            destination.x=Clamp(destination.x,-wide,wide);
            destination.z=Clamp(destination.z,-deep,deep);
            float blend=1-Exp(-dt*(flying?MapHaste:WheelHaste));
            if(flying && Abs(distance-desiredDistance)<desiredDistance*.01f)flying=false;
            focus=Vector3.Lerp(focus,destination,blend);
            distance*=Pow(desiredDistance/distance,blend);         // equal steps look equal at any height
            bool room=Talking || inspected>=0;         // interiors choose their own height
            float level=room?0:InverseLerp(EyeLevel,5,distance);
            if(level>0)KeepOutside();
            else if(!room)LeaveRoofs(dt);
            yaw=LerpAngle(yaw,targetYaw,blend);
            // Low near the street for a cinematic view, steep on the map for clear tactics.
            var tilt=Lerp(Lerp(4,40,InverseLerp(4,34,distance)),74,InverseLerp(34,112,distance));
            if(territory)tilt=Lerp(tilt,territory.Tilt,Map);
            lens.fieldOfView=Talking&&table?table.Current.lens:Lerp(StreetLens,EyeLens,level);
            if(Talking)tilt=table?table.Current.tilt:54;
            else if(streetFight)tilt=Max(tilt,62);
            var aim=focus+Lift(dt);
            if(room){lean=tilt;hop=0;}
            else if(crossStreet && !OnMap)
            {
                aim=Centred(aim,1-level);
                tilt=Lerp(Overlook(aim,tilt,dt),tilt,SmoothStep(0,1,level));       // at eye level the walls decide instead
            }
            else {lean=tilt;hop=0;}
            var rotation=Quaternion.Euler(tilt,yaw,0);
            aim+=Vector3.up*(EyeHeight*SmoothStep(0,1,level));
            reach=level>0?Reach(aim,-(rotation*Vector3.forward),dt):distance+hop;
            shake=Max(0,shake-dt*1.6f);
            float jolt=shake*shake*3;
            rotation*=Quaternion.Euler(jolt*(PerlinNoise(Time.unscaledTime*23,0)-.5f),jolt*(PerlinNoise(0,Time.unscaledTime*23)-.5f),0);
            lens.transform.SetPositionAndRotation(aim-rotation*Vector3.forward*reach,rotation);
            // Background blur belongs to the sit-down. On an open street it makes people and cars look like toys.
            if(graphics)graphics.Focus(distance,Talking?1:0);
            if(cutaway)cutaway.Clear(focus,lens.transform.position,level<=0 && !room);
            nearVehicles.Clear(lens.transform.position);
            if(overpass)overpass.Clear(aim,lens.transform.position,!room && !OnMap);
            if(territory)territory.Draw(Sim,distance,Aim==Aim.Address?Mark:-1,Pointed,dt);
            Shader.SetGlobalFloat(mapBlend,territory?Map:InverseLerp(93,126,distance));
            FrameBuildings();
            for(int i=0;i<fronts.Length;i++)
            {
                var front=fronts[i];
                // Only the player opens a building, with "Look inside". The camera never takes a roof off by itself.
                bool cut=i==inspected && distance<=43 && !Talking;
                // The upper floors dissolve instead of blinking out. Scenes without the cutaway keep the simple switch.
                bool standing=cutaway?cutaway.Lift(front.roof,cut):!cut;
                if(front.roof.activeSelf!=standing)front.roof.SetActive(standing);
                bool lit=!chosenFrame && i==Mark && !OnMap;         // the frame of light replaces the old strip on the pavement
                if(front.highlight.activeSelf!=lit)front.highlight.SetActive(lit);
            }
        }

        // At eye level the view stays on the streets. Houses are solid there.
        private void KeepOutside()
        {
            float x=FromAvenue(destination.x),z=FromCross(destination.z);
            if(Abs(x)>WalkEdge && Abs(z)>WalkEdge)StepOut(ref destination);
        }

        // Move a point inside a block to the nearer street.
        private static void StepOut(ref Vector3 at)
        {
            float x=FromAvenue(at.x),z=FromCross(at.z);
            if(Abs(z)<Abs(x))at.z+=Sign(z)*WalkEdge-z;
            else at.x+=Sign(x)*WalkEdge-x;
        }

        // Signed metres to the nearest avenue and to the nearest cross street. A district without a crossing has one avenue only.
        private static float FromAvenue(float x)=>crossStreet?x-Round(x/grid.x)*grid.x:x;
        private static float FromCross(float z)=>crossStreet?z-Round(z/grid.y)*grid.y:float.MaxValue;

        // Shop fronts are glass and their rooms are open, so no collider keeps the camera out. The street itself is the limit.
        private float Street(Vector3 from,Vector3 direction,float metres)
        {
            const float Step=.2f;
            // Seen from the roadway the camera stays off the pavement, or a lamp post would sweep across the picture.
            float side=Min(Abs(FromAvenue(from.x)),Abs(FromCross(from.z))),limit=Lerp(kerb-.5f,Wall+.3f,InverseLerp(Middle,kerb,side));
            for(float t=Step;t<metres;t+=Step)
                if(Abs(FromAvenue(from.x+direction.x*t))>limit && Abs(FromCross(from.z+direction.z*t))>limit)return t-Step;
            return metres;
        }

        // Pull the close camera in front of walls, at once when blocked and gently when free again.
        private float Reach(Vector3 from,Vector3 direction,float dt)
        {
            float free=Street(from,direction,distance);
            int found=Physics.SphereCastNonAlloc(from,.28f,direction,walls,distance,1<<GroundLayer,QueryTriggerInteraction.Ignore);
            for(int i=0;i<found;i++)
                if(walls[i].distance>0 && walls[i].collider.bounds.size.y>WallHeight)free=Min(free,walls[i].distance);
            free=Max(1.1f,free);
            return free<reach?free:Lerp(reach,free,1-Exp(-dt*5));
        }

        /// <summary>Glide to a street position. Used by the minimap.</summary>
        public void LookAt(Vector3 point)
        {
            streetFight=false;
            inspected=-1;
            destination=point;
            if(OnMap)desiredDistance=streetDistance;
            flying=OnMap;
        }

        /// <summary>Cut the camera to a street position. Used by review tools.</summary>
        public void Frame(Vector3 point,float metres,float heading)
        {
            destination=focus=point;
            desiredDistance=distance=metres;
            targetYaw=yaw=heading;
            flying=false;
        }

        /// <summary>Look inside an establishment or return to its neighborhood view.</summary>
        public void Center(bool inspect)
        {
            streetFight=false;
            if(Mark>=fronts.Length)
            {
                inspected=-1;
                destination=shops[Mark-fronts.Length].door.position;
                desiredDistance=30;
                hud.Invalidate();
                return;
            }
            var site=fronts[Address];
            inspected=inspect&&inspected!=Address?Address:-1;
            destination=inspected>=0?site.transform.TransformPoint(new Vector3(0,0,5)):site.door.position;
            desiredDistance=inspected>=0?19:56;
            if(inspected>=0)targetYaw=site.door.position.x<0?-78:78;
            else targetYaw=-26;
            hud.Invalidate();
        }

        public void BattleView()
        {
            inspected=-1;
            var p=Mark<fronts.Length?fronts[Mark].door.position:shops[Mark-fronts.Length].door.position;
            flying=OnMap;
            destination=Abs(p.x)<8?new Vector3(p.x*.55f,0,p.z):new Vector3(p.x,0,p.z*.55f);
            streetFight=true;
            desiredDistance=22;
            targetYaw=p.x>0?55:-55;
        }
    }
}
