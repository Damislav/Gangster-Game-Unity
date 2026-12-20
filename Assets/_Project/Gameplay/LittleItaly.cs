using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Connects the hand-placed Little Italy block to a single real-time simulation.</summary>
    public sealed class LittleItaly : MonoBehaviour
    {
        [Header("District"), Tooltip("Editable rules, roster and time settings.")]
        public GameConfigSO charter;
        [Tooltip("Buildings in stable site ID order.")] public Front[] fronts;
        [Tooltip("Independent shops and the smuggler. Job targets follow the businesses in this order.")] public ShopFront[] shops;
        [Tooltip("Assigned character models in roster order.")] public Transform[] models;
        [Tooltip("The selection rings beneath the crew.")] public GameObject[] rings;
        [Tooltip("Delivery vehicles in recipient order.")] public Transform[] vehicles;
        [Header("Presentation"), Tooltip("Overhead camera with a continuous street-to-map zoom.")]
        public Camera lens;
        [Tooltip("Directional sunlight.")] public Light sunset;
        [Tooltip("Evening schedule for sun, fog and lamps.")] public Daylight daylight;
        [Tooltip("Player graphics options.")] public GraphicsSettingsManager graphics;
        [Tooltip("Street telephones that witnesses can reach.")] public Transform[] phones;
        [Tooltip("Ambient cars.")] public Traffic traffic;
        [Tooltip("Streetcars, elevated trains and mail planes.")] public RailService rails;
        [Tooltip("Freight, police and ambulance.")] public StreetServices services;
        [Tooltip("Civilians.")] public Crowd crowd;
        [Tooltip("Meeting at the trattoria.")] public SitDownScene table;
        [Tooltip("Keepers, explosions, fires and boarded windows.")] public JobStage stage;
        [Tooltip("Blood decals.")] public BloodMarks blood;
        [Tooltip("Hides buildings in front of the camera.")] public Cutaway cutaway;
        [Tooltip("Building outlines for the minimap.")] public CityPlan plan;
        [Tooltip("The scene already contains the parked cars and crates used as cover.")] public bool coverPlaced;
        [Tooltip("UI Toolkit command board.")] public PanelRenderer panel;
        [Tooltip("Pan speed relative to camera distance."),Min(.1f)] public float panSpeed=.58f;
        [Tooltip("Starting street focus.")] public Vector3 focus = new Vector3(0,0,-6);
        [Tooltip("Distance at startup."), Range(3,155)] public float distance=55;
        [Tooltip("Street orientation in degrees.")] public float yaw=-26;
        /// <summary>Current charter state for the view and test harness.</summary>
        public DistrictSimulation Sim {get; private set;}
        /// <summary>Selected crew leader, indexed in the roster.</summary>
        public int Member {get; private set;}
        /// <summary>Currently inspected site ID.</summary>
        public int Address {get; private set;}
        /// <summary>Target of the next job: a site ID, or a shop after the last site.</summary>
        public int Mark {get; private set;}
        /// <summary>Whether to show the income and police ledger.</summary>
        public bool Books {get; private set;}
        /// <summary>Zoom band label, shared with the map.</summary>
        public string Band => distance < 40 ? "STREET" : distance < 110 ? "TACTICAL" : "TERRITORY";
        /// <summary>Transient response to a command.</summary>
        public string Report => Time.unscaledTime < messageEnd ? message : Sim.News;

        private const int GroundLayer = 0;
        private const float StreetLens = 48;            // vertical field of view outside the sit-down
        private const float EyeLens = 58;               // wider at eye level, like standing on the pavement
        private const float EyeHeight = 1.45f;          // the close camera looks at faces instead of the ground
        private const float EyeLevel = 14;              // metres of camera distance below which the view comes down to the street
        private const float Nearest = 3.2f;
        private const float firstStrike = 14;           // seconds of heavy rain before the first thunder
        private const float kerb = 5.4f;                // distance from the street centre to the sidewalk
        private float nextStrike, shake, reach;
        private readonly RaycastHit[] walls = new RaycastHit[16];
        private static bool crossStreet;                // the block has a paved crossing in the middle
        private readonly Breakwater.Workshop art = new();
        private Breakwater.Downpour weather;
        private Breakwater.Soundstage soundtrack;
        private readonly Wardrobe wardrobe = new();
        private CommandBoard hud;
        private Battlefield battle;
        public bool Talking {get; private set;}
        private Vector3 previousFocus;
        private float previousYaw,previousDistance;
        private bool streetFight;
        private int lastSpeed=1, inspected=-1;
        private float desiredDistance,weatherTime,messageEnd;
        private string message;
        private Vector3 destination;
        private bool[] selected;
        private StreetPuppet[] motionRigs;
        private float originalTimeScale;
        private float targetYaw;
        private int mapBlend;
        private bool wired;

        private void Awake()
        {
            crossStreet=shops is {Length:>0};
            Sim=CatalogBaker.Open(charter,fronts,phones,shops);
            selected=new bool[models.Length];
            System.Array.Resize(ref models,Sim.Crew.Length);
            System.Array.Resize(ref rings,Sim.Crew.Length);
            for(int i=Sim.PlayerCount;i<models.Length;i++)
            {
                models[i]=Instantiate(models[i%Sim.PlayerCount],transform);
                models[i].name=Sim.War.Names[Sim.Crew[i].Family]+" soldier";
                rings[i]=models[i].Find("Selection").gameObject;
                rings[i].SetActive(false);
            }
            distance=104;
            focus=Vector3.zero;
            originalTimeScale=Time.timeScale;
            motionRigs=new StreetPuppet[models.Length];
            for(int i=0;i<models.Length;i++)motionRigs[i]=new StreetPuppet(this,i,art,wardrobe);
            selected[0]=true;
            Mark=Address=Sim.Find(Site.Distillery);
            desiredDistance=distance;
            targetYaw=yaw;
            destination=focus;
            mapBlend=Shader.PropertyToID("_EmpireMapBlend");
            hud=new CommandBoard(this);
            weather=new Breakwater.Downpour(art,transform,lens.transform);
            soundtrack=new Breakwater.Soundstage(art,transform,fronts[0].transform);
            battle=new Battlefield(this,art,soundtrack);
            lens.fieldOfView=StreetLens;
            lens.nearClipPlane=.16f;
            lens.farClipPlane=1600;
            nextStrike=firstStrike;
            PositionCamera(1);
            SyncActors(1);
        }
        // Start runs after every Awake, so pools and settings are ready. Ambient systems are optional,
        // and the first prototype scene still runs without them.
        private void Start()
        {
            if(services)services.Open(this);
            if(crowd)crowd.Open(this,art,wardrobe);
            if(table)table.Open(this,art,wardrobe);
            if(stage)stage.Open(this,art,wardrobe);
            if(!graphics)return;
            graphics.Changed+=UseGraphics;
            UseGraphics();
        }

        private void UseGraphics()
        {
            var choices=graphics.Current;
            if(traffic)traffic.SetDensity(choices.traffic);
            if(crowd)crowd.SetDensity(choices.pedestrians);
            if(blood)blood.Configure(choices);
        }

        // Every road user is listed first, then everyone reacts to the same picture of the street.
        private void MoveCity(float dt)
        {
            bool dusk=daylight && daylight.Lamps>.6f;
            if(services)services.Draw(Sim,dt,dusk);
            if(traffic)
            {
                var users=traffic.Users;
                users.Clear();
                traffic.Announce();
                if(services)services.Announce(users);
                if(crowd)crowd.Announce(users);
                if(rails)rails.Announce(users);
                traffic.Drive(dt,dusk);
            }
            if(crowd)crowd.Walk(Sim,dt,distance<45);
            if(stage)stage.Draw(dt);
        }

        private void OnEnable() => panel.RegisterUIReloadCallback(Bind);
        private void OnDisable()
        {
            panel.UnregisterUIReloadCallback(Bind);
            Shader.SetGlobalFloat(mapBlend,0);
        }
        private void Bind(PanelRenderer renderer, VisualElement root, int version)
        {
            hud.Bind(root,version);
            wired=true;
        }
        private void OnDestroy()
        {
            Time.timeScale=originalTimeScale;
            if(graphics)graphics.Changed-=UseGraphics;
            if(motionRigs!=null)foreach(var rig in motionRigs)rig?.Dispose();
            art.Release();
        }

        private void Update()
        {
            if(!wired)return;
            float dt=Time.unscaledDeltaTime;
            ReadOrders(dt);
            if(!hud.Holding)Sim.Advance(dt);
            Time.timeScale=Min(2,Sim.Clock.Speed);
            if(Sim.Result!=Outcome.Playing&&!Books)ToggleLedger();
            PositionCamera(dt);
            SyncActors(dt);
            MoveCity(Time.deltaTime);
            float motion=Sim.Clock.Speed==0?0:Min(dt,.05f);
            weatherTime+=motion;
            ShowEvening(motion);
            soundtrack.DistrictMix(Books,dt);
            hud.Refresh();
        }
        /// <summary>Hour on the game clock, from the charter's opening hour to midnight.</summary>
        public float Hour=>charter.startHour+(24-charter.startHour)*Clamp01((float)(Sim.Clock.Seconds/charter.deadline));

        // Rain follows the evening schedule. Thunder only rolls once the storm is heavy.
        private void ShowEvening(float motion)
        {
            if(!daylight)return;                    // the first prototype scene keeps its own saved light
            daylight.Show(Hour,motion,focus);
            weather.Density=daylight.Rain;
            weather.Draw(motion,weatherTime,focus,true);
            if(daylight.Rain<.5f)return;
            nextStrike-=motion;
            if(nextStrike>0)return;
            nextStrike=Random.Range(19f,44f);
            daylight.Flash();
            soundtrack.Play(Breakwater.Soundstage.Cue.Thunder,lens.transform.position,.29f);
        }

        private void ReadOrders(float dt)
        {
            var key=Keyboard.current;
            if(key==null)return;
            if(key.f1Key.wasPressedThisFrame)hud.ToggleHelp();
            if(key.f10Key.wasPressedThisFrame)hud.ToggleSettings();
            if(key.escapeKey.wasPressedThisFrame && hud.Back())return;
            if(key.iKey.wasPressedThisFrame && !Books && !Talking)hud.ToggleFile();
            if(hud.Covered)return;
            if(key.pKey.wasPressedThisFrame || (Talking && key.escapeKey.wasPressedThisFrame)){SitDown();return;}
            if(Talking)
            {
                if(table && key.tabKey.wasPressedThisFrame){table.NextShot();TakeShot();}
                return;
            }
            if(key.escapeKey.wasPressedThisFrame||key.lKey.wasPressedThisFrame)ToggleLedger();
            if(Books)return;
            if(key.spaceKey.wasPressedThisFrame)Rate(Sim.Clock.Speed==0?lastSpeed:0);
            if(key.digit1Key.wasPressedThisFrame)Rate(1);
            if(key.digit2Key.wasPressedThisFrame)Rate(2);
            if(key.digit3Key.wasPressedThisFrame)Rate(4);
            if(key.digit4Key.wasPressedThisFrame)Rate(8);
            if(key.zKey.wasPressedThisFrame)Deploy(Formation.Cover);
            if(key.jKey.wasPressedThisFrame)hud.ToggleJobs();
            if(key.uKey.wasPressedThisFrame)Deploy(Formation.Cover,Shelter.Car);
            if(key.kKey.wasPressedThisFrame)Deploy(Formation.Cover,Shelter.Crates);
            if(key.xKey.wasPressedThisFrame)Deploy(Formation.Line);
            if(key.vKey.wasPressedThisFrame)Deploy(Formation.Flank);
            if(key.hKey.wasPressedThisFrame)Treat();
            if(key.bKey.wasPressedThisFrame)BattleView();
            if(key.rKey.wasPressedThisFrame)Intercept();
            if(key.tKey.wasPressedThisFrame)Issue(Order.Takeover);
            if(key.fKey.wasPressedThisFrame)Issue(Order.Operate);
            if(key.cKey.wasPressedThisFrame)Issue(Order.Collect);
            if(key.gKey.wasPressedThisFrame)Issue(Order.Guard);
            float turn=key.eKey.ReadValue()-key.qKey.ReadValue();
            targetYaw+=turn*dt*71;
            Vector3 pan=new(key.dKey.ReadValue()-key.aKey.ReadValue(),0,key.wKey.ReadValue()-key.sKey.ReadValue());
            destination+=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(pan,1)*panSpeed*distance*dt;
            var mouse=Mouse.current;
            if(mouse==null)return;
            var pointer=mouse.position.ReadValue();
            if(hud.OverUI(pointer))return;
            float wheel=mouse.scroll.ReadValue().y;
            if(Abs(wheel)>.01f)
            {
                desiredDistance=Clamp(desiredDistance*Pow(.84f,Sign(wheel)),Nearest,155);
                if(desiredDistance>40)streetFight=false;
            }
            bool right=mouse.rightButton.wasPressedThisFrame;
            if(!right&&!mouse.leftButton.wasPressedThisFrame)return;
            Ray ray=lens.ScreenPointToRay(pointer);
            if(!right)
            {
                for(int i=0;i<selected.Length;i++)
                {
                    Vector3 pixel=lens.WorldToScreenPoint(models[i].position+Vector3.up);
                    if(pixel.z>0&&Vector2.Distance(pointer,pixel)<Screen.height*.027f)
                    {
                        Select(i,key.shiftKey.isPressed);
                        return;
                    }
                }
                Choose(Pointed(ray));
                return;
            }
            // A right click on a house asks what to do there. On the street it is a walking order.
            int doorway=Pointed(ray);
            if(doorway>=0 && Sim.Jobs!=null)
            {
                Choose(doorway);
                hud.ShowJobs();
                return;
            }
            if(!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out var depth))return;
            var target=ray.GetPoint(depth);
            for(int i=0;i<selected.Length;i++)if(selected[i])
                Sim.Assign(i,Order.Move,-1,OnPavement(target,(i-Member)*.73f));
            Notify("On the way.");
        }

        // Address under the mouse, or -1. Shops come after the businesses.
        private int Pointed(Ray ray)
        {
            if(!Physics.Raycast(ray,out var hit,410,1<<GroundLayer))return -1;
            var front=hit.collider.GetComponentInParent<Front>();
            if(front)return System.Array.IndexOf(fronts,front);
            var shop=hit.collider.GetComponentInParent<ShopFront>();
            return shop?fronts.Length+System.Array.IndexOf(shops,shop):-1;
        }

        // The crew walks on Mulberry Street and, where it exists, on the cross street.
        private static Point OnPavement(Vector3 p,float spread)
        {
            bool side=crossStreet && Abs(p.x)>7.7f && Abs(p.z)<Abs(p.x);
            return side?new Point(Clamp(p.x+spread,-30,30),Clamp(p.z,-7.2f,7.2f)):new Point(Clamp(p.x,-7.7f,7.7f),Clamp(p.z+spread,-45,45));
        }

        /// <summary>Walking height at a street position: roadway or raised sidewalk.</summary>
        internal static float Pavement(float x,float z)=>Abs(x)<kerb || crossStreet && Abs(z)<kerb?.01f:.14f;

        private void PositionCamera(float dt)
        {
            float wide=crossStreet?30:22;
            destination.x=Clamp(destination.x,-wide,wide);
            destination.z=Clamp(destination.z,-52,52);
            float blend=1-Exp(-dt*9);
            focus=Vector3.Lerp(focus,destination,blend);
            distance=Lerp(distance,desiredDistance,blend);
            bool room=Talking || inspected>=0;         // interiors choose their own height
            float level=room?0:InverseLerp(EyeLevel,5,distance);
            if(level>0)KeepOutside();
            yaw=LerpAngle(yaw,targetYaw,blend);
            // Low near the street for a cinematic view, steep on the map for clear tactics.
            var tilt=Lerp(Lerp(4,40,InverseLerp(4,34,distance)),74,InverseLerp(34,112,distance));
            lens.fieldOfView=Talking&&table?table.Current.lens:Lerp(StreetLens,EyeLens,level);
            if(Talking)tilt=table?table.Current.tilt:54;
            else if(streetFight)tilt=Max(tilt,62);
            var rotation=Quaternion.Euler(tilt,yaw,0);
            var aim=focus+Vector3.up*(EyeHeight*SmoothStep(0,1,level));
            reach=level>0?Reach(aim,-(rotation*Vector3.forward),dt):distance;
            shake=Max(0,shake-dt*1.6f);
            float jolt=shake*shake*3;
            rotation*=Quaternion.Euler(jolt*(PerlinNoise(Time.unscaledTime*23,0)-.5f),jolt*(PerlinNoise(0,Time.unscaledTime*23)-.5f),0);
            lens.transform.SetPositionAndRotation(aim-rotation*Vector3.forward*reach,rotation);
            // Background blur belongs to the sit-down. On an open street it makes people and cars look like toys.
            if(graphics)graphics.Focus(distance,Talking?1:0);
            if(cutaway)cutaway.Clear(focus,lens.transform.position,level<=0);
            Shader.SetGlobalFloat(mapBlend,InverseLerp(93,126,distance));
            for(int i=0;i<fronts.Length;i++)
            {
                var front=fronts[i];
                bool cut=i==inspected||(level<=0&&distance<32&&Vector3.Distance(focus,front.door.position)<8);
                Vector3 local=front.transform.InverseTransformPoint(lens.transform.position);
                if(level<=0&&local.y<front.sign.position.y+2&&Abs(local.x)<9&&local.z>-.7f&&local.z<13)cut=true;
                if(cut&&distance>43)cut=false;
                if(Talking&&table)cut=false;         // the meeting keeps its ceiling
                if(front.roof.activeSelf==cut)front.roof.SetActive(!cut);
                if(front.highlight.activeSelf!=(i==Mark))front.highlight.SetActive(i==Mark);
            }
        }

        // At eye level the view stays on the streets. Houses are solid there.
        private void KeepOutside()
        {
            const float Wall=7.4f;
            if(Abs(destination.x)<=Wall || crossStreet && Abs(destination.z)<=Wall)return;
            if(crossStreet && Abs(destination.z)<Abs(destination.x))destination.z=Sign(destination.z)*Wall;
            else destination.x=Sign(destination.x)*Wall;
        }

        // Pull the close camera in front of walls and cars, at once when blocked and gently when free again.
        private float Reach(Vector3 from,Vector3 direction,float dt)
        {
            float free=distance;
            int found=Physics.SphereCastNonAlloc(from,.28f,direction,walls,distance,1<<GroundLayer,QueryTriggerInteraction.Ignore);
            for(int i=0;i<found;i++)
                if(walls[i].distance>0 && walls[i].collider.bounds.size.sqrMagnitude>6)free=Min(free,walls[i].distance);     // people are small enough to pass
            free=Max(1.1f,free);
            return free<reach?free:Lerp(reach,free,1-Exp(-dt*5));
        }

        /// <summary>Lamp strength that looks the same at any hour, because it follows the camera exposure.</summary>
        internal float LampPower=>Pow(2,daylight?daylight.Exposure:6);

        /// <summary>Explosion: sound and a short shake that fades with distance.</summary>
        internal void Boom(Vector3 at)
        {
            soundtrack.Play(Breakwater.Soundstage.Cue.Explosion,at,.75f);
            shake=Clamp01(60/Max(30,Vector3.Distance(lens.transform.position,at)));
        }

        /// <summary>One shot by a crew member at a point, for a killing at a door.</summary>
        internal void Shoot(int member,Vector3 at)=>battle.Fire(member,motionRigs[member],at);

        /// <summary>Glide to a street position. Used by the minimap.</summary>
        public void LookAt(Vector3 point)
        {
            streetFight=false;
            inspected=-1;
            destination=point;
        }

        /// <summary>Open or close the job board. Used by review tools.</summary>
        internal void ShowJobs(bool open)
        {
            if(open)hud.ShowJobs();
            else hud.Back();
        }

        /// <summary>Cut the camera to a street position. Used by review tools.</summary>
        public void Frame(Vector3 point,float metres,float heading)
        {
            destination=focus=point;
            desiredDistance=distance=metres;
            targetYaw=yaw=heading;
        }

        private void SyncActors(float dt)
        {
            float smooth=1-Exp(-dt*22);
            for(int i=0;i<models.Length;i++)
            {
                var actor=Sim.Crew[i];
                if(!Present(i))continue;
                if(actor.Condition==Condition.Recovering && actor.Health==0)
                {
                    motionRigs[i].Update(Sim,i,dt*Time.timeScale);
                    rings[i].SetActive(false);
                    battle.Draw(i,motionRigs[i]);
                    continue;
                }
                var point=actor.Location;
                // Separate actors standing at a shared door without changing the order's logical destination.
                float offset=0;
                for(int j=0;j<i;j++)
                    if(Sim.Crew[j].Location.Distance(point)<.38f)offset+=.79f;
                var position=new Vector3(point.X,Pavement(point.X,point.Z),point.Z+offset);
                var model=models[i];
                if(actor.Destination>=0&&actor.Order==Order.Operate&&!actor.Travelling&&Sim.Challenger[actor.Destination]<0)
                    position=fronts[actor.Destination].transform.TransformPoint(new Vector3(offset,.135f,3.8f));
                if(actor.Travelling)
                {
                    var direction=new Vector3(actor.Goal.X-point.X,0,actor.Goal.Z-point.Z);
                    if(direction.sqrMagnitude>.0001f)model.rotation=Quaternion.RotateTowards(model.rotation,Quaternion.LookRotation(direction),dt*380);
                }
                else if(actor.Destination>=0 && Sim.Challenger[actor.Destination]<0)
                    model.rotation=Quaternion.RotateTowards(model.rotation,fronts[actor.Destination].transform.rotation*Quaternion.Euler(0,actor.Order==Order.Operate?0:180,0),dt*285);
                else if(stage && actor.Order==Order.Job && Sim.Tasks[i].Started>0)
                    model.rotation=Quaternion.RotateTowards(model.rotation,stage.Facing(Sim.Tasks[i].Kind==JobKind.Torture?actor.Home:Sim.Tasks[i].Mark),dt*285);
                // Bail, hospital and recruits change the address at once. Nobody glides across the block.
                model.position=(model.position-position).sqrMagnitude>64?position:Vector3.Lerp(model.position,position,smooth);
                motionRigs[i].Update(Sim,i,dt*Time.timeScale);
                battle.Draw(i,motionRigs[i]);
                if(i<selected.Length && rings[i].activeSelf!=selected[i])rings[i].SetActive(selected[i]);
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

        // Patients inside the ambulance or the ward are out of sight, and so is an arriving recruit.
        private bool Present(int i)
        {
            if(Sim.Emergency==null)return true;
            bool visible=Sim.Wounds[i] is Trauma.None or Trauma.Bleeding || Sim.Crew[i].Condition==Condition.Active;
            var model=models[i].gameObject;
            if(model.activeSelf!=visible)model.SetActive(visible);
            return visible;
        }

        /// <summary>Select a soldier. Shift adds a second operator to the group.</summary>
        public void Select(int index,bool additive)
        {
            if(!additive)System.Array.Clear(selected,0,selected.Length);
            Member=index;
            selected[index]=true;
            if(!additive && (!streetFight || distance<14))destination=new Vector3(models[index].position.x,0,models[index].position.z);
            hud.Invalidate();
        }

        /// <summary>Whether a portrait belongs to the active selection.</summary>
        public bool Selected(int index)=>selected[index];

        /// <summary>Select a business without forcing a camera move.</summary>
        public void Choose(int index)
        {
            if(index<0)return;
            Mark=index;
            if(index<fronts.Length)Address=index;
            if(inspected>=0&&inspected!=Mark){inspected=-1;desiredDistance=55;}
            hud.Invalidate();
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

        /// <summary>Assign the selected group to the inspected front.</summary>
        public void Issue(Order order)
        {
            if(order==Order.Takeover && Sim.Buildings[Address].Owner>0 && Sim.AtPeace(0,Sim.Buildings[Address].Owner))
            {Notify("The sit-down agreement protects this business.");return;}
            if(Mark!=Address){Notify("Independent shops are handled with jobs. Press J.");return;}
            bool accepted=false,gunman=false;
            for(int i=0;i<selected.Length;i++)if(selected[i]){gunman|=Sim.Armed(i);accepted|=Sim.Assign(i,order,Address,default);}
            if(!accepted && order==Order.Takeover && !gunman){Notify("Nobody takes a business without a gun. Arm somebody first.");return;}
            Notify(!accepted && order==Order.Takeover?"Check funds, stance and target. Only one family can challenge at a time.":
                !accepted?"This order needs an available soldier and a family business.":
                Sim.Clock.Speed==0?"Order queued. Press Space or choose a speed to begin.":"Orders sent to the crew.");
        }

        // ---------------------------------------------------------------- jobs
        /// <summary>Selected soldier who would lead a job: the best one who can, or else the best one who is free. -1 without anybody.</summary>
        public int Candidate(JobKind kind)
        {
            int pick=-1,best=-1;
            for(int i=0;i<selected.Length;i++)
            {
                if(!selected[i] || Sim.Crew[i].Condition!=Condition.Active)continue;
                int score=Sim.Chance(i,kind,Mark,0)+(Sim.Check(i,kind,Mark)==Obstacle.None?1000:0);
                if(score>best){best=score;pick=i;}
            }
            return pick;
        }

        /// <summary>Selected soldiers who would join the leader. Errands are done alone.</summary>
        public int Helpers(JobKind kind)
        {
            if(Alone(kind))return 0;
            int count=-1;
            for(int i=0;i<selected.Length;i++)if(selected[i] && Sim.Crew[i].Condition==Condition.Active)count++;
            return Max(0,count);
        }

        private bool Alone(JobKind kind)=>kind==JobKind.Bribe || Sim.Jobs.Jobs[(int)kind].Tier==JobTier.Supply;

        /// <summary>Nickname of the leader, with the size of the group.</summary>
        public string GroupName=>SelectedCount>1?Sim.Crew[Member].Nickname+" and "+(SelectedCount-1)+" more":Sim.Crew[Member].Nickname;

        /// <summary>Send the active group on a job at the chosen address. The leader goes first, so the others may come without a gun.</summary>
        public void GiveJob(JobKind kind)
        {
            int leader=Candidate(kind);
            var obstacle=leader<0?Obstacle.Unavailable:Sim.StartJob(leader,kind,Mark);
            if(obstacle!=Obstacle.None){Notify(CommandBoard.Reason(obstacle));return;}
            if(!Alone(kind))
                for(int i=0;i<selected.Length;i++)if(selected[i] && i!=leader)Sim.StartJob(i,kind,Mark);
            Notify(Sim.Crew[leader].Nickname+" is on the way to "+Sim.PlaceName(Mark)+"."+(Sim.Clock.Speed==0?" Press Space to begin.":""));
        }

        /// <summary>Give the selected soldier a gun from the store, or take it back.</summary>
        public void SwapGun()
        {
            bool give=!Sim.Armed(Member);
            if(!Sim.GiveGun(Member,give))Notify(give?"The store is empty. Buy a gun at the cigar store.":"Not in the middle of a fight.");
            else Notify(Sim.Crew[Member].Nickname+(give?" carries a gun now.":" returned the gun to the store."));
        }

        /// <summary>Number of soldiers in the active group.</summary>
        public int SelectedCount
        {
            get
            {
                int count=0;
                for(int i=0;i<selected.Length;i++)if(selected[i])count++;
                return count;
            }
        }

        /// <summary>Send the active group to protect one of the family's businesses.</summary>
        public void Defend(int site)
        {
            Choose(site);
            Issue(Order.Guard);
            LookAt(fronts[site].door.position);
        }

        /// <summary>Set the rules of engagement for the active group.</summary>
        public void SetStance(Stance stance)
        {
            for(int i=0;i<selected.Length;i++)if(selected[i])Sim.Crew[i].Stance=stance;
            hud.Invalidate();
        }

        /// <summary>Change game speed without changing the responsiveness of the HUD.</summary>
        public void Rate(int rate)
        {
            if(Books||Talking||Sim.Result!=Outcome.Playing)return;
            if(rate>0)lastSpeed=rate;
            Sim.Clock.SetSpeed(rate);
            hud.Invalidate();
        }

        public void Deploy(Formation formation,Shelter shelter=Shelter.Auto)
        {
            for(int i=0;i<selected.Length;i++)if(selected[i])Sim.SetFormation(i,formation,shelter);
            Notify(formation switch {
                Formation.Cover=>"Cover • U for cars, K for timber. Occupied positions use the nearest free slot.",
                Formation.Line=>"Line • faster fire, no cover.",
                _=>"Flank • seek a clear angle around the obstacle. Exposed to return fire."
            });
        }

        public void Treat()
        {
            bool sent=false;
            for(int i=0;i<selected.Length;i++)if(selected[i])sent|=Sim.Treat(i);
            Notify(sent?"Wounded soldiers sent to St. Agnes.":"Select a wounded soldier first.");
        }

        /// <summary>Send each selected soldier after the witness closest to them.</summary>
        public void Intercept()
        {
            if(Sim.Emergency==null)return;
            bool sent=false;
            for(int i=0;i<selected.Length;i++)if(selected[i])sent|=Sim.Intercept(i,NearestWitness(Sim.Crew[i].Location));
            Notify(sent?"Stop that witness before the call goes through.":"No witness is on the move.");
        }

        // Site of the closest witness who has not finished the call, or -1.
        private int NearestWitness(Point from)
        {
            int nearest=-1;
            float shortest=float.MaxValue;
            for(int s=0;s<Sim.Witnesses.Length;s++)
            {
                if(Sim.Witnesses[s].State is not (WitnessState.Running or WitnessState.Calling))continue;
                float metres=(float)from.Distance(Sim.Witnesses[s].Location);
                if(metres>=shortest)continue;
                shortest=metres;
                nearest=s;
            }
            return nearest;
        }

        /// <summary>Improve the family compound.</summary>
        public void Upgrade()
        {
            if(Sim.UpgradeCompound(0))Notify(Sim.News);
            else Notify("The vault cannot cover the builders yet.");
        }

        public void BattleView()
        {
            inspected=-1;
            var p=Mark<fronts.Length?fronts[Mark].door.position:shops[Mark-fronts.Length].door.position;
            destination=Abs(p.x)<8?new Vector3(p.x*.55f,0,p.z):new Vector3(p.x,0,p.z*.55f);
            streetFight=true;
            desiredDistance=22;
            targetYaw=p.x>0?55:-55;
        }

        public void SitDown()
        {
            if(Books || Sim.Result!=Outcome.Playing)return;
            Talking=!Talking;
            if(Talking)
            {
                resume=Sim.Clock.Speed;
                Sim.Clock.SetSpeed(0);
                previousFocus=destination;previousYaw=targetYaw;previousDistance=desiredDistance;
                var cafe=fronts[Sim.Find(Site.Restaurant)];
                destination=cafe.transform.TransformPoint(new Vector3(0,0,4));
                desiredDistance=18;targetYaw=-79;
                if(table)
                {
                    table.Begin(daylight?daylight.Exposure:6,models);
                    TakeShot();
                }
            }
            else
            {
                destination=previousFocus;targetYaw=previousYaw;desiredDistance=previousDistance;
                Sim.Clock.SetSpeed(resume);
                if(table)
                {
                    table.End();
                    Frame(previousFocus,previousDistance,previousYaw);
                }
            }
            hud.Invalidate();
        }

        // A film cut. Gliding from the map into a room would pass through walls.
        private void TakeShot()=>Frame(table.Target,table.Current.distance,table.Heading);

        /// <summary>Choose which rival sits opposite at the sit-down.</summary>
        public void FaceRival(int family)
        {
            if(table)table.Face(family);
        }

        private int resume;
        /// <summary>Opening the books automatically freezes all active orders and deliveries.</summary>
        public void ToggleLedger()
        {
            if(Talking || (Books&&Sim.Result!=Outcome.Playing))return;
            Books=!Books;
            if(Books){resume=Sim.Clock.Speed;Sim.Clock.SetSpeed(0);}
            else Sim.Clock.SetSpeed(resume);
            hud.Invalidate();
        }

        /// <summary>Announce an action to the player.</summary>
        public void Notify(string text)
        {
            message=text;
            messageEnd=Time.unscaledTime+3;
            hud.Invalidate();
        }
    }
}
