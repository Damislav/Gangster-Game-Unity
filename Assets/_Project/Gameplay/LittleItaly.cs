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
    public sealed partial class LittleItaly : MonoBehaviour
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
        [Tooltip("Cars of the families and everybody in them.")] public FamilyCars cars;
        [Tooltip("Civilians.")] public Crowd crowd;
        [Tooltip("Meeting at the trattoria.")] public SitDownScene table;
        [Tooltip("Keepers, explosions, fires and boarded windows.")] public JobStage stage;
        [Tooltip("Blood decals.")] public BloodMarks blood;
        [Tooltip("Stretcher bearers and chalk outlines.")] public MedicStage medics;
        [Tooltip("Hides buildings in front of the camera.")] public Cutaway cutaway;
        [Tooltip("Building outlines for the minimap.")] public CityPlan plan;
        [Tooltip("The scene already contains the parked cars and crates used as cover.")] public bool coverPlaced;
        [Tooltip("Paints the families' ground when the camera rises.")] public TerritoryMap territory;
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
        private const float EyeLevel = 17;              // metres of camera distance below which the view comes down to the street. From here on it looks over any ground floor
        private const float Nearest = 3.2f;
        private const float WallHeight = 2;             // the close camera stands higher than any car, so only taller things block it
        private const float firstStrike = 14;           // seconds of heavy rain before the first thunder
        private const float kerb = 5.4f;                // distance from the street centre to the sidewalk
        private float nextStrike, shake, reach;
        private readonly RaycastHit[] walls = new RaycastHit[16];
        private static bool crossStreet;                // the block has a paved crossing in the middle
        private static Vector2 grid;                    // metres between avenues and between cross streets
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
            grid=streetGrid;
            Sim=CatalogBaker.Open(charter,fronts,phones,shops,plan?plan.Footprints:null);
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
            distance=territory?territory.Opens*.9f:104;       // the game begins right below the map
            focus=Vector3.zero;
            originalTimeScale=Time.timeScale;
            motionRigs=new StreetPuppet[models.Length];
            for(int i=0;i<models.Length;i++)motionRigs[i]=new StreetPuppet(this,i,art,wardrobe);
            Mark=Address=Sim.Find(Site.Distillery);
            desiredDistance=distance;
            targetYaw=yaw;
            destination=focus;
            mapBlend=Shader.PropertyToID("_EmpireMapBlend");
            hud=new CommandBoard(this);
            weather=new Breakwater.Downpour(art,transform,lens.transform);
            soundtrack=new Breakwater.Soundstage(art,transform);
            battle=new Battlefield(this,art,soundtrack);
            lens.fieldOfView=StreetLens;
            lens.nearClipPlane=.16f;
            lens.farClipPlane=1600;
            nextStrike=firstStrike;
            MeasureBuildings();
            if(territory)territory.Open(Sim,lens,Walls);
            PositionCamera(1);
            SyncActors(1);
        }
        // Start runs after every Awake, so pools and settings are ready. Ambient systems are optional,
        // and the first prototype scene still runs without them.
        private void Start()
        {
            if(Sim.CarBook!=null)Sim.CarBook.Standing=ParkedCars();      // before the street grid opens, so nobody parks inside another car
            if(services)services.Open(this);
            if(cars)cars.Open(this);
            if(crowd)crowd.Open(this,art,wardrobe);
            if(table)table.Open(this,art,wardrobe);
            if(stage)stage.Open(this,art,wardrobe);
            if(medics)medics.Open(this,art,wardrobe);
            WatchVehicles();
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

        // Middle of every parked car of the scene. The simulation knows only the ones used as cover.
        private Point[] ParkedCars()
        {
            var places=new System.Collections.Generic.List<Point>();
            if(parkedGroups!=null)
                foreach(var group in parkedGroups)
                    if(group)foreach(Transform car in group)places.Add(new Point(car.position.x,car.position.z));
            return places.ToArray();
        }

        // Wide enough for an open door and whoever stands in it, so the picture never cuts into them.
        private const float FamilyCarMargin=.6f;

        /// <summary>The close camera also looks through a car that is delivered during the game.</summary>
        internal void Watch(Transform vehicle)=>nearVehicles.Add(vehicle,FamilyCarMargin);

        /// <summary>People in a car, boarding or leaving it are seen or left out together with it.</summary>
        internal void Veil(int member,Transform car)=>motionRigs[member].Veil(Hidden(car));

        /// <summary>Whether the camera is in a car, so that the car is left out of the picture.</summary>
        internal bool Hidden(Transform car)=>car && nearVehicles.Hides(car);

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
                if(cars)cars.Announce(users);
                if(crowd)crowd.Announce(users);
                if(rails)rails.Announce(users);
                traffic.Drive(dt,dusk);
            }
            if(crowd)crowd.Walk(Sim,dt,distance<45);
            if(stage)stage.Draw(dt);
            if(cars)cars.Draw(dt,dusk);
            if(medics)medics.Draw(dt);
        }

        private void OnEnable()
        {
            soundtrack?.SetDistrictActive(true);
            panel.RegisterUIReloadCallback(Bind);
        }
        private void OnDisable()
        {
            soundtrack?.SetDistrictActive(false);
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
            // A script saved during play rebuilds the code while the game runs: the board made in Start is gone, so stand still.
            if(!wired||hud==null)return;
            float dt=Time.unscaledDeltaTime;
            ReadOrders(dt);
            if(!hud.Holding)Sim.Advance(dt);
            Time.timeScale=Min(2,Sim.Clock.Speed);
            if(Sim.Result!=Outcome.Playing&&!Books)ToggleLedger();
            PositionCamera(dt);
            SyncActors(dt);
            if(cars)cars.Veil();                    // the camera has decided which cars it looks through
            MoveCity(Time.deltaTime);
            float motion=Sim.Clock.Speed==0?0:Min(dt,.05f);
            weatherTime+=motion;
            ShowEvening(motion);
            soundtrack.DistrictMix(Books,Talking||inspected>=0,daylight?daylight.Rain:0,distance,dt);
            if(services && Sim.Emergency!=null)
            {
                bool running=Sim.Clock.Speed>0;
                soundtrack.DistrictSirens(services.PatrolCar,running&&Sim.Patrol.State==CallState.Responding,
                    services.AmbulanceCar,AmbulanceSiren(running),dt);
            }
            hud.Refresh();
        }
        // The ambulance also sounds its siren while it rushes a living patient away, and keeps quiet while it waits out a fight.
        private bool AmbulanceSiren(bool running)=>running&&(Sim.Motions!=null?Sim.Motions[Sim.AmbulanceCar].Siren:Sim.Ambulance.State==CallState.Responding);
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

        /// <summary>Walking height at a street position: roadway or raised sidewalk.</summary>
        internal static float Pavement(float x,float z)=>Abs(FromAvenue(x))<kerb || Abs(FromCross(z))<kerb?.01f:.14f;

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

        /// <summary>Open or close the job board. Used by review tools.</summary>
        internal void ShowJobs(bool open)
        {
            if(open)hud.ShowJobs();
            else hud.Back();
        }

        /// <summary>Change game speed without changing the responsiveness of the HUD.</summary>
        public void Rate(int rate)
        {
            if(Books||Talking||Sim.Result!=Outcome.Playing)return;
            if(rate>0)lastSpeed=rate;
            Sim.Clock.SetSpeed(rate);
            hud.Invalidate();
        }

        /// <summary>Improve the family compound.</summary>
        public void Upgrade()
        {
            if(Sim.UpgradeCompound(0))Notify(Sim.News);
            else Notify("The vault cannot cover the builders yet.");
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
