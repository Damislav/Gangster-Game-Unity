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
        [Tooltip("Assigned character models in roster order.")] public Transform[] models;
        [Tooltip("The selection rings beneath the crew.")] public GameObject[] rings;
        [Tooltip("Delivery vehicles in recipient order.")] public Transform[] vehicles;
        [Header("Presentation"), Tooltip("Overhead camera with a continuous street-to-map zoom.")]
        public Camera lens;
        [Tooltip("Directional light used for dusk and lightning.")] public Light sunset;
        [Tooltip("UI Toolkit command board.")] public PanelRenderer panel;
        [Tooltip("Pan speed relative to camera distance."),Min(.1f)] public float panSpeed=.58f;
        [Tooltip("Starting street focus.")] public Vector3 focus = new Vector3(0,0,-6);
        [Tooltip("Distance at startup."), Range(12,155)] public float distance=55;
        [Tooltip("Street orientation in degrees.")] public float yaw=-26;
        /// <summary>Current charter state for the view and test harness.</summary>
        public DistrictSimulation Sim {get; private set;}
        /// <summary>Selected crew leader, indexed in the roster.</summary>
        public int Member {get; private set;}
        /// <summary>Currently inspected site ID.</summary>
        public int Address {get; private set;}
        /// <summary>Whether to show the income and police ledger.</summary>
        public bool Books {get; private set;}
        /// <summary>Zoom band label, shared with the map.</summary>
        public string Band => distance < 40 ? "STREET" : distance < 110 ? "TACTICAL" : "TERRITORY";
        /// <summary>Transient response to a command.</summary>
        public string Report => Time.unscaledTime < messageEnd ? message : Sim.News;

        private const int GroundLayer = 0;
        private readonly Breakwater.Workshop art = new();
        private Breakwater.Atmosphere lightRig;
        private Breakwater.Downpour weather;
        private Breakwater.Soundstage soundtrack;
        private CommandBoard hud;
        private int lastSpeed=1, inspected=-1;
        private float desiredDistance,weatherTime,messageEnd;
        private string message;
        private Vector3 destination;
        private bool[] selected;
        private StreetMotion[] motionRigs;
        private float targetYaw;
        private int mapBlend;
        private bool wired;

        private void Awake()
        {
            Sim=CatalogBaker.Open(charter,fronts);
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
            motionRigs=new StreetMotion[models.Length];
            for(int i=0;i<models.Length;i++)motionRigs[i]=new StreetMotion(models[i],i,art);
            selected[0]=true;
            Address=Sim.Find(Site.Distillery);
            desiredDistance=distance;
            targetYaw=yaw;
            destination=focus;
            mapBlend=Shader.PropertyToID("_EmpireMapBlend");
            hud=new CommandBoard(this);
            lightRig=new Breakwater.Atmosphere(art,transform,sunset,lens);
            lightRig.Dusk();
            weather=new Breakwater.Downpour(art,transform,lens.transform);
            soundtrack=new Breakwater.Soundstage(art,transform,fronts[0].transform);
            lens.fieldOfView=48;
            lens.nearClipPlane=.16f;
            lens.farClipPlane=470;
            PositionCamera(1);
            SyncActors(1);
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
        private void OnDestroy() => art.Release();

        private void Update()
        {
            if(!wired)return;
            float dt=Time.unscaledDeltaTime;
            ReadOrders(dt);
            Sim.Advance(dt);
            if(Sim.Result!=Outcome.Playing&&!Books)ToggleLedger();
            PositionCamera(dt);
            SyncActors(dt);
            float motion=Sim.Clock.Speed==0?0:Min(dt,.05f);
            weatherTime+=motion;
            if(lightRig.Weather(motion))soundtrack.Play(Breakwater.Soundstage.Cue.Thunder,lens.transform.position,.29f);
            weather.Draw(motion,weatherTime,focus,true);
            soundtrack.DistrictMix(Books,dt);
            hud.Refresh();
        }
        private void ReadOrders(float dt)
        {
            var key=Keyboard.current;
            if(key==null)return;
            if(key.escapeKey.wasPressedThisFrame||key.lKey.wasPressedThisFrame)ToggleLedger();
            if(Books)return;
            if(key.spaceKey.wasPressedThisFrame)Rate(Sim.Clock.Speed==0?lastSpeed:0);
            if(key.digit1Key.wasPressedThisFrame)Rate(1);
            if(key.digit2Key.wasPressedThisFrame)Rate(2);
            if(key.digit3Key.wasPressedThisFrame)Rate(4);
            if(key.digit4Key.wasPressedThisFrame)Rate(8);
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
            if(Abs(wheel)>.01f)desiredDistance=Clamp(desiredDistance*Pow(.84f,Sign(wheel)),12,155);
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
                if(Physics.Raycast(ray,out var hit,410,1<<GroundLayer))
                {
                    var shop=hit.collider.GetComponentInParent<Front>();
                    if(shop)Choose(System.Array.IndexOf(fronts,shop));
                }
                return;
            }
            if(!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out var depth))return;
            var target=ray.GetPoint(depth);
            for(int i=0;i<selected.Length;i++)if(selected[i])
                Sim.Assign(i,Order.Move,-1,new Point(Clamp(target.x,-7.7f,7.7f),Clamp(target.z+(i-Member)*.73f,-45,45)));
            Notify("Move order issued on Mulberry Street.");
        }

        private void PositionCamera(float dt)
        {
            destination.x=Clamp(destination.x,-22,22);
            destination.z=Clamp(destination.z,-49,49);
            float blend=1-Exp(-dt*9);
            focus=Vector3.Lerp(focus,destination,blend);
            distance=Lerp(distance,desiredDistance,blend);
            yaw=LerpAngle(yaw,targetYaw,blend);
            var tilt=Lerp(36,74,InverseLerp(12,112,distance));
            var rotation=Quaternion.Euler(tilt,yaw,0);
            lens.transform.SetPositionAndRotation(focus-rotation*Vector3.forward*distance,rotation);
            Shader.SetGlobalFloat(mapBlend,InverseLerp(93,126,distance));
            for(int i=0;i<fronts.Length;i++)
            {
                var front=fronts[i];
                bool cut=i==inspected||(distance<32&&Vector3.Distance(focus,front.door.position)<8);
                Vector3 local=front.transform.InverseTransformPoint(lens.transform.position);
                if(local.y<front.sign.position.y+2&&Abs(local.x)<9&&local.z>-.7f&&local.z<13)cut=true;
                if(cut&&distance>43)cut=false;
                if(front.roof.activeSelf==cut)front.roof.SetActive(!cut);
                if(front.highlight.activeSelf!=(i==Address))front.highlight.SetActive(i==Address);
            }
        }

        private void SyncActors(float dt)
        {
            float smooth=1-Exp(-dt*22);
            for(int i=0;i<models.Length;i++)
            {
                var actor=Sim.Crew[i];
                var point=actor.Location;
                // Separate actors standing at a shared door without changing the order's logical destination.
                float offset=0;
                for(int j=0;j<i;j++)
                    if(Sim.Crew[j].Location.Distance(point)<.38f)offset+=.79f;
                var position=new Vector3(point.X,Abs(point.X)>4.4f?.155f:.035f,point.Z+offset);
                var model=models[i];
                if(actor.Destination>=0&&actor.Order==Order.Operate&&!actor.Travelling)
                    position=fronts[actor.Destination].transform.TransformPoint(new Vector3(offset,.15f,3.8f));
                if(actor.Travelling)model.rotation=Quaternion.LookRotation(new Vector3(actor.Goal.X-point.X,0,actor.Goal.Z-point.Z)+Vector3.forward*.0001f);
                else if(actor.Destination>=0)model.rotation=fronts[actor.Destination].transform.rotation*Quaternion.Euler(0,actor.Order==Order.Operate?0:180,0);
                var previous=model.position;
                model.position=Vector3.Lerp(model.position,position,smooth);
                motionRigs[i].Pose(model.position-previous,Sim.Clock.Speed==0?0:dt);
                if(i<selected.Length && rings[i].activeSelf!=selected[i])rings[i].SetActive(selected[i]);
            }
            for(int i=0;i<Sim.Trucks.Length;i++)
            {
                var vehicle=vehicles[i];
                var point=Sim.Trucks[i].Location;
                var goal=new Vector3(point.X,.031f,point.Z);
                if((goal-vehicle.position).sqrMagnitude>.01f)
                    vehicle.rotation=Quaternion.Slerp(vehicle.rotation,Quaternion.LookRotation(goal-vehicle.position),smooth);
                vehicle.position=Vector3.Lerp(vehicle.position,goal,smooth);
            }
        }

        /// <summary>Select a soldier. Shift adds a second operator to the group.</summary>
        public void Select(int index,bool additive)
        {
            if(!additive)System.Array.Clear(selected,0,selected.Length);
            Member=index;
            selected[index]=true;
            if(!additive)destination=models[index].position;
            hud.Invalidate();
        }

        /// <summary>Whether a portrait belongs to the active selection.</summary>
        public bool Selected(int index)=>selected[index];

        /// <summary>Select a business without forcing a camera move.</summary>
        public void Choose(int index)
        {
            if(index<0)return;
            Address=index;
            if(inspected>=0&&inspected!=Address){inspected=-1;desiredDistance=55;}
            hud.Invalidate();
        }

        /// <summary>Look inside an establishment or return to its neighborhood view.</summary>
        public void Center(bool inspect)
        {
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
            bool accepted=false;
            for(int i=0;i<selected.Length;i++)if(selected[i])accepted|=Sim.Assign(i,order,Address,default);
            Notify(!accepted && order==Order.Takeover?"Check funds, stance and target. Only one family can challenge at a time.":
                !accepted?"This order needs an available soldier and a family business.":
                Sim.Clock.Speed==0?"Order queued. Press Space or choose a speed to begin.":"Orders sent to the crew.");
        }

        /// <summary>Cycle the tactical rules of engagement on the active group.</summary>
        public void CycleStance()
        {
            for(int i=0;i<selected.Length;i++)if(selected[i])Sim.Crew[i].Stance=(Stance)(((int)Sim.Crew[i].Stance+1)%3);
            hud.Invalidate();
        }

        /// <summary>Change game speed without changing the responsiveness of the HUD.</summary>
        public void Rate(int rate)
        {
            if(Books||Sim.Result!=Outcome.Playing)return;
            if(rate>0)lastSpeed=rate;
            Sim.Clock.SetSpeed(rate);
            hud.Invalidate();
        }

        private int resume;
        /// <summary>Opening the books automatically freezes all active orders and deliveries.</summary>
        public void ToggleLedger()
        {
            if(Books&&Sim.Result!=Outcome.Playing)return;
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
