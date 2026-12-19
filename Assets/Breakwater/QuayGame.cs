using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using static Breakwater.Soundstage;

namespace Breakwater
{
    [DisallowMultipleComponent]
    public sealed class QuayGame : MonoBehaviour
    {
        [SerializeField] Camera gameCamera;
        [SerializeField] Light sun;
        internal enum ScreenMode { Title, Street, Pause, Books, Victory, Defeat }
        internal ScreenMode Mode {get; private set;}
        internal Syndicate Gang {get;}=new();
        internal StreetFight Combat {get; private set;}
        internal Motorcar Car {get; private set;}
        internal Soundstage Sound {get; private set;}
        internal Vector3 Goal {get; private set;}
        internal string Order {get; private set;}
        internal string Prompt {get; private set;}
        internal string Message {get; private set;}
        internal float Notice {get; private set;}
        internal bool Aiming {get; private set;}
        internal Vector3 Location=>Car.Driven?Car.Root.position:hero.Root.position;
        internal Camera Lens=>gameCamera;
        internal float Sensitivity=.105f;
        readonly Workshop art=new();
        District district;
        Performer hero;
        CharacterController walker;
        ChaseCamera rig;
        Atmosphere sky;
        Downpour fx;
        Interface hud;
        InputActionMap map;
        InputAction move,look,attack,interact,sprint,brake;
        Vector2 axis;
        Vector3 velocity;
        float fall,lastPan,wakeTimer,clock,fireBuffer;
        bool handbrake,waitForRelease;
        float previousScale,previousVolume;
        CursorLockMode previousLock;
        bool previousCursor;

        void Awake()
        {
            previousScale=Time.timeScale;
            previousVolume=AudioListener.volume;
            previousCursor=Cursor.visible;
            previousLock=Cursor.lockState;
            map=InputSystem.actions.FindActionMap("Player",true);
            move=map["Move"];look=map["Look"];attack=map["Attack"];
            interact=map["Interact"];sprint=map["Sprint"];brake=map["Jump"];
            sky=new Atmosphere(art,transform,sun,gameCamera);
            rig=new ChaseCamera(transform,gameCamera);
            district=new District(art,transform);
            Car=new Motorcar(art,transform,new(-4.18f,0,.4f),4,0x651e21,true);
            new Motorcar(art,transform,new(4.22f,0,18),180,0x21424b,false);
            new Motorcar(art,transform,new(-4.03f,0,74),0,0x92745d,false);
            hero=new Performer(art,transform,new(-1.5f,.03f,-6.8f),true);
            hero.Root.localRotation=Quaternion.Euler(0,-24,0);
            hero.Root.gameObject.layer=2;
            walker=hero.Root.gameObject.AddComponent<CharacterController>();
            walker.center=Vector3.up*.92f;
            walker.height=1.84f;
            walker.radius=.308f;
            walker.skinWidth=.032f;
            walker.minMoveDistance=0;
            walker.stepOffset=.28f;
            Sound=new Soundstage(art,transform,Car.Root);
            fx=new Downpour(art,transform,gameCamera.transform);
            Combat=new StreetFight(art,transform,Gang,Sound,fx,rig,Car);
            hud=new Interface(this,art);
            rig.Track(hero.Root,false,false,0,1,true);
            Change(ScreenMode.Title);
        }
        void OnEnable() => map?.Enable();
        void OnDisable()
        {
            Time.timeScale=previousScale;
            AudioListener.volume=previousVolume;
            Cursor.lockState=previousLock;Cursor.visible=previousCursor;
        }
        void OnDestroy() => art.Release();
        internal void Change(ScreenMode mode)
        {
            Mode=mode;
            bool play=mode==ScreenMode.Street;
            Cursor.lockState=play?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!play;
            Time.timeScale=play||mode==ScreenMode.Title?1:0;
            AudioListener.volume=previousVolume*(mode==ScreenMode.Pause||mode==ScreenMode.Books?.5f:1);
            axis=default;
            fireBuffer=0;
            waitForRelease=play;
            if(play&&Gang.Elapsed==0)MessageFor("Cinder Quay   /   1949",1.9f);
        }
        internal void Restart()
        {
            Time.timeScale=1;
            SceneManager.LoadScene(gameObject.scene.buildIndex);
        }
        internal void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        internal void MessageFor(string value,float duration=2.6f)
        {
            Message=value;Notice=duration;
        }

        void Update()
        {
            var key=Keyboard.current;var pad=Gamepad.current;
            bool back=key?.escapeKey.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true;
            bool tab=key?.tabKey.wasPressedThisFrame==true||pad?.selectButton.wasPressedThisFrame==true;
            bool select=key?.enterKey.wasPressedThisFrame==true||brake.WasPressedThisFrame();
            float dt=Min(Time.deltaTime,.0667f);
            Notice-=Time.unscaledDeltaTime;
            if(Mode==ScreenMode.Title)
            {
                if(select){Change(ScreenMode.Street);return;}
                clock+=dt;
                rig.Yaw=-24+Sin(clock*.13f)*4.7f;
                hero.Pose(default,0,0,0,dt);
                rig.Track(hero.Root,false,false,0,dt,true);
                Ambience(dt);
                return;
            }
            if(Mode==ScreenMode.Victory||Mode==ScreenMode.Defeat)
            {
                if(select)Restart();
                return;
            }
            if(back||tab)
            {
                Change(Mode==ScreenMode.Street?(tab?ScreenMode.Books:ScreenMode.Pause):ScreenMode.Street);
                return;
            }
            if(Mode!=ScreenMode.Street)
            {
                if(Mode==ScreenMode.Books&&key!=null)
                {
                    if(key.digit1Key.wasPressedThisFrame)Buy(1);
                    if(key.digit2Key.wasPressedThisFrame)Buy(2);
                    if(key.digit3Key.wasPressedThisFrame)Buy(3);
                }
                if(Mode==ScreenMode.Pause&&key?.rKey.wasPressedThisFrame==true)Restart();
                return;
            }
            if(dt<=0)return;
            axis=move.ReadValue<Vector2>();
            handbrake=brake.IsPressed();
            var mouse=look.ReadValue<Vector2>();
            if(look.activeControl?.device is Gamepad)mouse*=dt*1270;
            if(mouse.sqrMagnitude>.04f)
            {
                lastPan=1.43f;
                float gain=Sensitivity*(Aiming?.65f:1);
                rig.Yaw+=Clamp(mouse.x*gain,-55,55);
                rig.Pitch=Clamp(rig.Pitch-mouse.y*gain,-48,61);
            }
            lastPan-=dt;
            bool held=attack.IsPressed()||pad?.rightTrigger.isPressed==true;
            if(!held)waitForRelease=false;
            if(!waitForRelease&&(attack.WasPressedThisFrame()||pad?.rightTrigger.wasPressedThisFrame==true))fireBuffer=.28f;
            bool firing=fireBuffer>0||(!waitForRelease&&held);
            Aiming=!Car.Driven&&(Mouse.current?.rightButton.isPressed==true||pad?.leftTrigger.isPressed==true||firing||Combat.Raised>0);
            Gang.Tick(dt);
            if(Car.Driven)FollowCar(dt);
            else Walk(dt);
            Combat.Tick(Location,dt);
            int before=Combat.Rounds;
            Combat.Shoot(hero.Muzzle.position,firing&&fireBuffer<.16f,key?.rKey.wasPressedThisFrame==true||pad?.rightShoulder.wasPressedThisFrame==true,dt);
            fireBuffer=Combat.Rounds<before?0:fireBuffer-dt;
            Objective(interact.WasPressedThisFrame());
            rig.Track(Car.Driven?Car.Root:hero.Root,Car.Driven,Aiming,Car.Driven?Car.Speed:velocity.magnitude,dt,false);
            clock+=dt;
            Ambience(dt);
            if(Gang.Lost)Change(ScreenMode.Defeat);
            else if(Gang.Won)Change(ScreenMode.Victory);
        }
        internal void Buy(int i)
        {
            MessageFor(Gang.Buy(i));
            Sound.Play(Cue.Deal,Location,.41f);
        }
        void Ambience(float dt)
        {
            if(sky.Weather(dt))Sound.Play(Cue.Thunder,Location,.44f);
            district.Animate(clock);
            Sound.Mix(District.Inside(Location),Car,Mode==ScreenMode.Title,dt);
            fx.Draw(dt,clock,Location);
        }
        void FixedUpdate()
        {
            if(Mode==ScreenMode.Street)Car.Drive(axis,handbrake,Time.fixedDeltaTime);
        }

        void Walk(float dt)
        {
            bool run=sprint.IsPressed()&&!Aiming;
            Vector3 direction=Quaternion.Euler(0,rig.Yaw,0)*new Vector3(axis.x,0,axis.y);
            float speed=Aiming?2.45f:run?6.35f:3.38f;
            velocity=Vector3.MoveTowards(velocity,direction*speed,dt*(axis.sqrMagnitude<.01f?26:19));
            if(walker.isGrounded||fall< -16)fall=-2;
            else fall-=28*dt;
            walker.Move((velocity+Vector3.up*fall)*dt);
            if(direction.sqrMagnitude>.001f||Aiming)
            {
                var target=Quaternion.LookRotation(Aiming?rig.Forward:direction);
                hero.Root.rotation=Quaternion.RotateTowards(hero.Root.rotation,target,(Aiming?960:630)*dt);
            }
            Vector3 real=walker.velocity;real.y=0;
            if(hero.Pose(real,Aiming?1:0,rig.Pitch,Combat.Kick,dt))
            {
                Sound.Play(Cue.Step,Location,.29f);
                if(!District.Inside(Location))fx.Wake(Location+Vector3.up*.055f,real.magnitude);
            }
        }
        void FollowCar(float dt)
        {
            if(lastPan<0&&Abs(Car.Speed)>.4f)
            {
                rig.Yaw=LerpAngle(rig.Yaw,Car.Root.eulerAngles.y,1-Exp(-dt*5));
                rig.Pitch=Lerp(rig.Pitch,11,dt*4);
            }
            wakeTimer-=dt;
            if(wakeTimer<0&&Abs(Car.Speed)>2)
            {
                wakeTimer=.044f;
                foreach(var wheel in Car.Wheels)fx.Wake(wheel.position-Vector3.up*.34f,Abs(Car.Speed));
            }
        }

        void SwapSeat()
        {
            if(!Car.Driven)
            {
                walker.enabled=false;
                hero.Root.gameObject.SetActive(false);
                Car.Occupy(true);
                velocity=default;
                rig.Yaw=Car.Root.eulerAngles.y;rig.Pitch=11;
            }
            else
            {
                if(Abs(Car.Speed)>2.7f){MessageFor("Brake before getting out");return;}
                for(int s=-1;s<2;s+=2)
                {
                    Vector3 p=Car.Root.position+Car.Root.right*(s*1.72f)+Vector3.up*.22f;
                    if(Physics.CheckCapsule(p+Vector3.up*.34f,p+Vector3.up*1.54f,.325f,1))continue;
                    Car.Occupy(false);
                    hero.Root.position=p;
                    hero.Root.gameObject.SetActive(true);
                    walker.enabled=true;
                    fall=-2;
                    return;
                }
                MessageFor("Both doors blocked");
            }
        }
        void Objective(bool use)
        {
            Prompt=null;
            int id=Gang.Turf;
            if(id>=3)return;
            var threat=Combat.Nearest(id,Location);
            float distance=Vector3.Distance(Location,District.Doors[id]);
            bool fight=threat!=null&&distance<38;
            Order=id==0?"Take the ledger inside the Marlin":fight?"Clear the dock gang":id==1?"Take over Vale Motors":"Deliver the ledger at Pier Nine";
            bool insideTarget=District.Inside(Location)&&Abs(Location.z-District.Doors[id].z)<8;
            Goal=fight?threat.Man.Root.position+Vector3.up*2.35f:
                distance>4.8f&&!insideTarget?District.Doors[id]+Vector3.up*1.83f:District.Desk(id)+Vector3.up*.4f;
            if(Car.Driven||Car.Body.bounds.SqrDistance(Location+Vector3.up)<2.78f)
            {
                Prompt=Car.Driven?"Leave car":"Drive Mercer Eight";
                if(use)SwapSeat();
            }
            else if(Vector3.Distance(Location+Vector3.up,District.Desk(id))<2.1f)
            {
                Prompt=threat!=null?"Clear the dock gang first":id==0?"Take ledger":id==1?"Buy deed   $275":"Make the handoff";
                if(use&&threat==null)
                {
                    MessageFor(Gang.Claim(id));
                    if(id==0)district.Ledger.gameObject.SetActive(false);
                    Sound.Play(Cue.Deal,Location);
                }
            }
        }
        void OnGUI() => hud?.Draw();
    }
}
