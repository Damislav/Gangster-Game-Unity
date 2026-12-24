using MafiaSim.Core;
using Rossi.Bridge;
using Rossi.Data;
using Rossi.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;

namespace Rossi.Gameplay
{
    /// <summary>Mouse and keyboard, the selected soldiers and the orders they receive.</summary>
    public sealed partial class LittleItaly
    {
        private void ReadOrders(float dt)
        {
            var key=Keyboard.current;
            if(key==null)return;
            if(key.f1Key.wasPressedThisFrame)hud.ToggleHelp();
            if(key.f10Key.wasPressedThisFrame)hud.ToggleSettings();
            if(key.escapeKey.wasPressedThisFrame && hud.Back())return;
            if(key.iKey.wasPressedThisFrame && !Books && !Talking)hud.ToggleFile();
            if(hud.Covered){ForgetPointer();return;}
            if(key.pKey.wasPressedThisFrame || (Talking && key.escapeKey.wasPressedThisFrame)){SitDown();return;}
            if(Talking)
            {
                ForgetPointer();
                if(table && key.tabKey.wasPressedThisFrame){table.NextShot();TakeShot();}
                return;
            }
            if(key.escapeKey.wasPressedThisFrame||key.lKey.wasPressedThisFrame)ToggleLedger();
            if(Books){ForgetPointer();return;}
            if(Aiming)Targets.Advance(ArmedJob);
            if(key.spaceKey.wasPressedThisFrame)Rate(Sim.Clock.Speed==0?lastSpeed:0);
            if(key.digit1Key.wasPressedThisFrame)Rate(1);
            if(key.digit2Key.wasPressedThisFrame)Rate(2);
            if(key.digit3Key.wasPressedThisFrame)Rate(4);
            if(key.digit4Key.wasPressedThisFrame)Rate(8);
            if(key.zKey.wasPressedThisFrame)Deploy(Formation.Cover);
            if(key.jKey.wasPressedThisFrame){if(key.shiftKey.isPressed)hud.ToggleBoard();else hud.ToggleJobs();}
            if(key.tabKey.wasPressedThisFrame)SelectNext();
            if(key.mKey.wasPressedThisFrame)ToggleMap();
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
            bool control=key.ctrlKey.isPressed;         // with Ctrl the letter A means everybody
            if(control && key.aKey.wasPressedThisFrame)SelectAll();
            Vector3 pan=control?Vector3.zero:new Vector3(key.dKey.ReadValue()-key.aKey.ReadValue(),0,key.wKey.ReadValue()-key.sKey.ReadValue());
            panning=pan!=Vector3.zero;
            destination+=Quaternion.Euler(0,yaw,0)*Vector3.ClampMagnitude(pan,1)*panSpeed*distance*dt;
            ReadMouse(key.shiftKey.isPressed);
        }

        private void ReadMouse(bool shift)
        {
            var mouse=Mouse.current;
            if(mouse==null||Rehearsed||Orders==null)return;
            var pointer=mouse.position.ReadValue();
            if(pressed)
            {
                Drag(pointer);
                if(!mouse.leftButton.isPressed)Release(pointer,shift);
                return;
            }
            var surface=HoverAt(pointer);
            if(surface==Surface.Panel)return;
            float wheel=mouse.scroll.ReadValue().y;
            if(Abs(wheel)>.01f)Wheel(wheel,lens.ScreenPointToRay(pointer));
            if(mouse.rightButton.wasPressedThisFrame){Secondary(pointer);return;}
            // Portraits of our people on the map can be dragged, so they follow the mouse themselves.
            bool grip=OnMap && surface==Surface.Label && Hovered.Is(Aim.Person) && Ours(Hovered.Who);
            if(!mouse.leftButton.wasPressedThisFrame || grip)return;
            Press(pointer);
            if(!mouse.leftButton.isPressed)Release(pointer,shift);      // pressed and released within one slow frame
        }

        // Address under the mouse, or -1. Shops come after the businesses.
        private int AddressAt(Ray ray)
        {
            if(!Physics.Raycast(ray,out var hit,410,1<<GroundLayer))return -1;
            var front=hit.collider.GetComponentInParent<Front>();
            if(front)return System.Array.IndexOf(fronts,front);
            var shop=hit.collider.GetComponentInParent<ShopFront>();
            return shop?fronts.Length+System.Array.IndexOf(shops,shop):-1;
        }

        // The crew walks on Mulberry Street and, where it exists, on the cross street.
        private static Point OnPavement(Vector3 p)
        {
            bool side=crossStreet && Abs(p.x)>7.7f && Abs(p.z)<Abs(p.x);
            return side?new Point(Clamp(p.x,-30,30),Clamp(p.z,-7.2f,7.2f)):new Point(Clamp(p.x,-7.7f,7.7f),Clamp(p.z,-45,45));
        }

        /// <summary>Select a soldier without moving the camera. Shift adds somebody to the group or takes somebody out of it.</summary>
        public void Select(int index,bool additive)
        {
            if(additive && selected[index])
            {
                selected[index]=false;
                if(Member==index && SelectedCount>0)Member=System.Array.IndexOf(selected,true);
            }
            else
            {
                if(!additive)System.Array.Clear(selected,0,selected.Length);
                Member=index;
                selected[index]=true;
            }
            Regrouped();
        }

        /// <summary>Let everybody go and close the building card, so only the city is left on the screen.</summary>
        public void ClearSelection()
        {
            System.Array.Clear(selected,0,selected.Length);
            hud.Field.CloseBar();
            Unpick();
            hud.CloseSide();
            Regrouped();
        }

        /// <summary>Select everybody who can take orders.</summary>
        public void SelectAll()
        {
            if(Sim.Crew[Member].Condition!=Condition.Active)Member=Max(0,NextActive(Member));
            for(int i=0;i<selected.Length;i++)selected[i]=i==Member || Sim.Crew[i].Condition==Condition.Active;
            Regrouped();
        }

        /// <summary>Select the next soldier in the roster who can take orders.</summary>
        public void SelectNext()
        {
            int next=NextActive(Member);
            if(next>=0)Select(next,false);
        }

        /// <summary>Whoever is shot, taken or arrested leaves the group while somebody else in it can still take orders.</summary>
        internal void Muster()
        {
            if(SelectedCount<2)return;
            bool ready=false,changed=false;
            for(int i=0;i<selected.Length;i++)ready|=selected[i] && Sim.Crew[i].Condition==Condition.Active;
            for(int i=0;ready && i<selected.Length;i++)
            {
                if(!selected[i] || Sim.Crew[i].Condition==Condition.Active)continue;
                selected[i]=false;
                changed=true;
            }
            if(!changed)return;
            if(!selected[Member])Member=System.Array.IndexOf(selected,true);
            Regrouped();
        }

        private int NextActive(int from)
        {
            // After an empty selection the last leader is the first choice.
            for(int step=SelectedCount==0?0:1;step<=selected.Length;step++)
            {
                int i=(from+step)%selected.Length;
                if(Sim.Crew[i].Condition==Condition.Active)return i;
            }
            return -1;
        }

        // Other people have other odds, so an armed job looks at every target again.
        private void Regrouped()
        {
            if(Aiming)Targets.Renew(ArmedJob);
            hud.Invalidate();
        }

        /// <summary>Whether a portrait belongs to the active selection.</summary>
        public bool Selected(int index)=>selected[index];

        /// <summary>Select a business without forcing a camera move.</summary>
        public void Choose(int index)
        {
            if(index<0)return;
            Mark=index;
            picked=true;
            Aim=Aim.Address;
            if(index<fronts.Length)Address=index;
            if(inspected>=0&&inspected!=Mark){inspected=-1;desiredDistance=55;}
            hud.ShowAddress();
        }

        /// <summary>Assign the selected group to the inspected front.</summary>
        public void Issue(Order order)
        {
            if(order==Order.Takeover && Sim.Buildings[Address].Owner>0 && Sim.AtPeace(0,Sim.Buildings[Address].Owner))
            {Notify("The sit-down agreement protects this business.");return;}
            if(Mark!=Address){Notify("Independent shops are handled with jobs. Right-click the shop.");return;}
            if(SelectedCount==0){Notify("Choose a soldier first. Click a portrait.");return;}
            bool accepted=false;
            for(int i=0;i<selected.Length;i++)if(selected[i])accepted|=Sim.Assign(i,order,Address,default);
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
                if(!Willing(i))continue;
                int score=Odds(i,kind,0)+(Check(i,kind)==Obstacle.None?1000:0)+Leisure(i);
                if(score>best){best=score;pick=i;}
            }
            return pick;
        }

        // Whoever is selected takes the order. With nobody selected the family sends its best free man.
        private bool Willing(int i)=>Sim.Crew[i].Condition==Condition.Active && (selected[i] || SelectedCount==0);
        private int Leisure(int i)=>SelectedCount==0 && Sim.Crew[i].Order==Order.Move && !Sim.Crew[i].Travelling?500:0;

        /// <summary>Selected soldiers who would join the leader. Errands are done alone.</summary>
        public int Helpers(JobKind kind)
        {
            if(Alone(kind))return 0;
            int count=-1;
            for(int i=0;i<selected.Length;i++)if(selected[i] && Sim.Crew[i].Condition==Condition.Active)count++;
            return Max(0,count);
        }

        private bool Alone(JobKind kind)=>kind is JobKind.Bribe or JobKind.Talk || Sim.Jobs.Jobs[(int)kind].Tier==JobTier.Supply;

        /// <summary>Nickname of the leader, with the size of the group.</summary>
        public string GroupName=>SelectedCount==0?"the best free man":SelectedCount>1?Sim.Crew[Member].Nickname+" and "+(SelectedCount-1)+" more":Sim.Crew[Member].Nickname;

        /// <summary>Send the active group on a job at the chosen target. The leader goes first, so the others may come without a gun. False when nobody could go.</summary>
        public bool GiveJob(JobKind kind)
        {
            int leader=Candidate(kind);
            var obstacle=leader<0?Obstacle.Unavailable:Begin(leader,kind);
            if(obstacle!=Obstacle.None){Notify(CommandBoard.Reason(obstacle));return false;}
            if(!Alone(kind))
                for(int i=0;i<selected.Length;i++)if(selected[i] && i!=leader)Begin(i,kind);
            Notify(Sent(leader,kind)+(Sim.Clock.Speed==0?" Press Space to begin.":""));
            return true;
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

        public void Deploy(Formation formation,Shelter shelter=Shelter.Auto)
        {
            for(int i=0;i<selected.Length;i++)if(selected[i])Sim.SetFormation(i,formation,shelter);
            Notify(formation switch {
                Formation.Cover=>"Cover. U for cars, K for timber. Occupied positions use the nearest free slot.",
                Formation.Line=>"Line. Faster fire, no cover.",
                _=>"Flank. Seek a clear angle around the obstacle. Exposed to return fire."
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
    }
}
