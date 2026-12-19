using MafiaSim.Core;
using Rossi.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rossi.UI
{
    /// <summary>Presentation only. The command board reads the simulated ledger at a bounded cadence.</summary>
    internal sealed class CommandBoard
    {
        private readonly LittleItaly game;
        private readonly DistrictSimulation sim;
        private readonly int[] rates = {0,1,2,4,8};
        private readonly Button[] speed=new Button[5];
        private VisualElement root,modal,labels,fill,top,crew,books,site,dock,tips;
        private Button[] roster,markers;
        private Label[] roles;
        private VisualElement[] health,dots;
        private Label[] standings;
        private Button action,guard,collect;
        private readonly Color[] colors={new(.51f,.88f,.7f),new(1,.48f,.41f),new(.48f,.75f,1)};
        private Label time,clean,dirty,heat,respect,turf,task,progress,kind,address,stats,member,status,wire,band,summary,title;
        private Button bribe,bail,close,stance;
        private int version=-1;
        private float refreshAt;
        private bool ledgerOpen;

        internal CommandBoard(LittleItaly game) {this.game=game;sim=game.Sim;}

        internal void Bind(VisualElement tree,int nextVersion)
        {
            if(version==nextVersion&&root==tree)return;
            root=tree;version=nextVersion;
            Label Text(string name)=>tree.Q<Label>(name);
            Button ButtonFor(string name,System.Action action)
            {
                var button=tree.Q<Button>(name);
                button.clicked+=action;
                button.focusable=false;
                return button;
            }
            top=root.Q("top");crew=root.Q("crew");books=root.Q("books");site=root.Q("site");
            dock=root.Q("dock");tips=root.Q("tips");fill=root.Q("fill");
            labels=root.Q("map");modal=root.Q("modal");
            time=Text("time");clean=Text("clean");dirty=Text("dirty");heat=Text("heat");respect=Text("respect");
            turf=Text("turf");task=Text("task");progress=Text("progress");kind=Text("kind");address=Text("address");
            stats=Text("stats");member=Text("member");status=Text("status");wire=Text("wire");band=Text("band");
            summary=Text("summary");title=Text("title");
            for(int i=0;i<rates.Length;i++)
            {
                int rate=rates[i];
                speed[i]=ButtonFor("s"+rate,()=>game.Rate(rate));
            }
            ButtonFor("ledger",game.ToggleLedger);
            ButtonFor("inspect",()=>game.Center(true));
            ButtonFor("locate",()=>game.Center(false));
            action=ButtonFor("operate",()=>game.Issue(sim.Buildings[game.Address].Owner>0?Order.Takeover:Order.Operate));
            guard=ButtonFor("guard",()=>game.Issue(Order.Guard));
            collect=ButtonFor("collect",()=>game.Issue(Order.Collect));
            stance=ButtonFor("stance",game.CycleStance);
            close=ButtonFor("close",game.ToggleLedger);
            bribe=ButtonFor("bribe",()=>{sim.Bribe();Invalidate();});
            bail=ButtonFor("bail",()=>{
                for(int i=0;i<sim.PlayerCount;i++)if(sim.PostBail(i))break;
                Invalidate();
            });
            ButtonFor("restart",()=>UnityEngine.SceneManagement.SceneManager.LoadScene(game.gameObject.scene.buildIndex));
            ButtonFor("quit",()=>{
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            });
            roster=new Button[sim.PlayerCount];
            health=new VisualElement[roster.Length];
            roles=new Label[roster.Length];
            for(int i=0;i<roster.Length;i++)
            {
                int id=i;
                var profile=game.charter.crew[i];
                var row=new Button(()=>game.Select(id,Keyboard.current?.shiftKey.isPressed==true)){focusable=false};
                row.AddToClassList("soldier");
                var portrait=new VisualElement();
                portrait.AddToClassList("portrait");
                portrait.style.backgroundImage=profile.portrait;
                var bio=new VisualElement();
                bio.AddToClassList("bio");
                var name=new Label(profile.nickname);
                name.AddToClassList("name");
                roles[i]=new Label();
                roles[i].AddToClassList("role");
                var life=health[i]=new VisualElement();
                life.AddToClassList("life");
                life.style.width=Length.Percent(profile.health);
                bio.Add(name);bio.Add(roles[i]);bio.Add(life);
                row.Add(portrait);row.Add(bio);
                row.tooltip=profile.name+"   /   "+profile.role+"\n"+profile.traits+"   /   "+profile.abilities;
                crew.Add(row);
                roster[i]=row;
            }
            standings=new Label[3];
            var header=new Label("TURF    /    WASHED");
            header.AddToClassList("heading");
            header.style.marginTop=14;
            crew.Add(header);
            for(int i=0;i<3;i++)
            {
                var line=standings[i]=new Label();
                line.style.color=colors[i];
                line.style.fontSize=16;
                line.style.height=24;
                crew.Add(line);
            }
            dots=new VisualElement[sim.Crew.Length];
            for(int i=0;i<dots.Length;i++)
            {
                var dot=dots[i]=new VisualElement{pickingMode=PickingMode.Ignore};
                dot.AddToClassList("unit");
                dot.style.backgroundColor=colors[sim.Crew[i].Family];
                labels.Add(dot);
            }
            markers=new Button[sim.Catalog.Length];
            for(int i=0;i<markers.Length;i++)
            {
                int id=i;
                var marker=new Button(()=>game.Choose(id)){text=sim.Catalog[i].Name.ToUpperInvariant(),focusable=false};
                labels.Add(marker);markers[i]=marker;
            }
            Invalidate();
        }

        internal bool OverUI(Vector2 screen)
        {
            if(root?.panel==null)return true;
            Vector2 point=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(screen.x,Screen.height-screen.y));
            if(top.worldBound.Contains(point)||crew.worldBound.Contains(point)||books.worldBound.Contains(point)||
                site.worldBound.Contains(point)||dock.worldBound.Contains(point)||tips.worldBound.Contains(point))return true;
            for(int i=0;i<markers.Length;i++)if(markers[i].visible&&markers[i].worldBound.Contains(point))return true;
            return false;
        }
        internal void Invalidate()=>refreshAt=0;

        internal void Refresh()
        {
            if(root?.panel==null)return;
            for(int i=0;i<markers.Length;i++)
            {
                var front=game.fronts[i];
                var location=front.roof.activeSelf?front.sign.position:front.door.position;
                var pixel=game.lens.WorldToScreenPoint(location);
                var pin=markers[i];
                pin.visible=pixel.z>0&&pixel.y<Screen.height*.88f&&pixel.y>Screen.height*.14f;
                if(!pin.visible)continue;
                Vector2 pos=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(pixel.x,Screen.height-pixel.y));
                if(!float.IsNaN(pin.layout.width))
                    pin.style.translate=new Translate(pos.x-pin.layout.width*.5f,pos.y-14);
            }
            for(int i=0;i<dots.Length;i++)
            {
                var p=game.lens.WorldToScreenPoint(game.models[i].position+Vector3.up*2.15f);
                dots[i].visible=p.z>0 && game.distance>31;
                if(!dots[i].visible)continue;
                var xy=RuntimePanelUtils.ScreenToPanel(root.panel,new Vector2(p.x,Screen.height-p.y));
                dots[i].style.translate=new Translate(xy.x-5,xy.y-5);
            }
            if(Time.unscaledTime<refreshAt&&ledgerOpen==game.Books)return;
            refreshAt=Time.unscaledTime+.2f;
            ledgerOpen=game.Books;
            modal.style.display=ledgerOpen?DisplayStyle.Flex:DisplayStyle.None;
            var family=sim.Ledger;
            int hour=game.charter.startHour;
            int minutes=(int)(hour*60+(24-hour)*60*sim.Clock.Ticks/(double)sim.Rules.Deadline);
            time.text=$"{minutes/60:00}:{minutes%60:00}";
            clean.text=$"${family.Clean:N0}";
            dirty.text=$"${family.Dirty:N0}";
            respect.text=family.Respect.ToString();
            turf.text=family.Turf+" sites";
            heat.text=family.Heat+"%";
            for(int i=0;i<speed.Length;i++)speed[i].EnableInClassList("chosen",sim.Clock.Speed==rates[i]);
            for(int f=0;f<3;f++)
                standings[f].text=$"{sim.War.Names[f]}     {sim.Families[f].Turf} sites    ${sim.Families[f].Washed}";
            int danger=-1;
            for(int i=0;i<markers.Length;i++)
            {
                var pin=markers[i];
                pin.EnableInClassList("chosen",game.Address==i);
                int f=sim.Buildings[i].Owner;
                if(f<0)continue;
                int enemy=sim.Challenger[i];
                pin.style.borderLeftWidth=6;
                pin.style.borderLeftColor=colors[f];
                string state=sim.War.Names[f].ToUpperInvariant();
                if(enemy>=0)
                {
                    if(f==0)danger=i;
                    int left=(sim.War.Duration-sim.Progress[i]+sim.Rules.Frequency-1)/sim.Rules.Frequency;
                    state="! "+sim.War.Names[enemy]+(sim.Progress[i]==0?" inbound":"  "+left+"s");
                }
                pin.text=sim.Catalog[i].Name.ToUpperInvariant()+"\n"+state;
            }
            for(int i=0;i<roster.Length;i++)
            {
                var person=sim.Crew[i];
                roster[i].EnableInClassList("chosen",game.Selected(i));
                health[i].style.width=Length.Percent(person.Health);
                int wait=(int)((person.ReleaseTick-sim.Clock.Ticks+sim.Rules.Frequency-1)/sim.Rules.Frequency);
                roles[i].text=person.Condition!=Condition.Active?(person.Condition==Condition.Booked?"Booked ":"Hospital ")+wait+"s":
                    person.Destination<0?person.Role:(person.Travelling?"→ ":"")+person.Order+" · "+ShortSite(person.Destination);
            }
            progress.text=$"${family.Washed}  /  ${sim.Rules.Goal}   washed";
            fill.style.width=Length.Percent(Mathf.Min(100,family.Washed*100f/sim.Rules.Goal));
            task.text=danger>=0?"Under attack at "+sim.Catalog[danger].Name+"! Send defensive guards [G].":
                family.Police!=Response.Quiet?"Open the ledger to pay off the captain.":
                sim.Clock.Speed==0?$"Hold {sim.War.Required} businesses. Shift-click crew, choose a rival and press T. Space starts time.":
                family.Dirty>0?"Operate a grocery or restaurant to wash the take.":
                "Operate the club or still and collect the till. Guard your businesses.";
            var def=sim.Catalog[game.Address];
            var store=sim.Buildings[game.Address];
            kind.text=store.Owner<0?"CITY SERVICE":sim.War.Names[store.Owner].ToUpperInvariant()+"   /   "+(def.Suspicion>0?"ILLEGAL":def.Kind.ToString().ToUpperInvariant());
            kind.style.color=store.Owner<0?Color.white:colors[store.Owner];
            action.text=store.Owner>0?(sim.Challenger[game.Address]==0?"REINFORCE  T":$"TAKE  ${sim.War.Fee}  T"):"OPERATE  F";
            action.SetEnabled(def.Input!=Goods.None && sim.Challenger[game.Address]<=0 || store.Owner==0 && def.Input!=Goods.None);
            guard.SetEnabled(store.Owner==0);
            collect.SetEnabled(store.Owner==0 && def.Input!=Goods.None);
            address.text=def.Name;
            stats.text=def.Kind switch
            {
                Site.Precinct=>"Police   "+family.Police+"\nCaptain   "+family.Captain+"\nUse the ledger for bail and bribes.",
                Site.Hospital=>"St. Agnes infirmary\nCity service   /   Open all night",
                Site.Compound=>"Family headquarters   /   Tier 1\nGuards   "+store.Protection,
                Site.Warehouse=>"Freight   "+store.OutputStock+" / "+def.StockLimit+"\nDeliveries   "+sim.Deliveries,
                _=>$"{def.Input}   {store.InputStock} / {def.StockLimit}\n"+(def.Output==Goods.None?$"Till   ${store.Till}   /   {store.Sales} sales":$"Barrels ready   {store.OutputStock}")+
                    $"\nOperators   {store.Staff}      Guards   {store.Protection}"
            };
            if(def.Input!=Goods.None)
                stats.text+=$"\nAttack   {sim.Strength(game.Address,true)}     Defense   {sim.Strength(game.Address,false)}";
            var selected=sim.Crew[game.Member];
            member.text=selected.Nickname;
            status.text=selected.Travelling?"EN ROUTE":selected.Role.ToUpperInvariant()+"   /   "+selected.Health+" HP";
            stance.text=selected.Stance==Stance.HoldFire?"HOLD FIRE":selected.Stance.ToString().ToUpperInvariant();
            wire.text=game.Report;
            band.text=game.Band+(sim.Clock.Speed==0?"   /   PAUSED":"   /   "+sim.Clock.Speed+"x");
            if(ledgerOpen)Ledger();
        }

        private string ShortSite(int id)=>sim.Catalog[id].Kind switch {
            Site.Distillery=>"Still", Site.Speakeasy=>"Club", Site.Restaurant=>"Diner", Site.Compound=>"HQ", _=>"Shop"
        };

        private void Ledger()
        {
            var family=sim.Ledger;
            bool live=sim.Result==Outcome.Playing;
            title.text=sim.Result switch {Outcome.Established=>"THE FAMILY IS ESTABLISHED",
                Outcome.Outmaneuvered=>sim.War.Names[sim.Wins(1)?1:2].ToUpperInvariant()+" TOOK LITTLE ITALY",
                Outcome.Deadline=>"MIDNIGHT   /   DEBT DUE",Outcome.Seized=>"THE WATCH CLOSED IN",_=>"THE ROSSI LEDGER"};
            int arrests=0;
            foreach(var person in sim.Crew)if(person.Family==0 && person.Condition==Condition.Booked)arrests++;
            summary.text=$"Clean   ${family.Clean}         Dirty   ${family.Dirty}         Washed   ${family.Washed}\n"+
                $"Shipments   {sim.Deliveries}         Seized   ${family.Confiscated}\n"+
                $"Police   {family.Police}         Booked   {arrests}\n\n"+
                $"Hold {sim.War.Required} businesses and wash ${sim.Rules.Goal}. Collect from a club or still, then run a shop or restaurant. Aggressive attackers and defensive guards count for 3 each. Operators count for 1. Defense wins ties. Hold Fire sits out.";
            close.style.display=live?DisplayStyle.Flex:DisplayStyle.None;
            bribe.text="PAY THE CAPTAIN    /    $"+sim.Rules.BribeCost;
            bail.text="POST BAIL    /    $"+sim.Rules.Bail;
            bribe.SetEnabled(live&&family.Heat>0&&family.Clean>=sim.Rules.BribeCost);
            bail.SetEnabled(live&&arrests>0&&family.Clean>=sim.Rules.Bail);
        }
    }
}
