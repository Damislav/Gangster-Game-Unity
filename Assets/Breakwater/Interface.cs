using UnityEngine;
using static UnityEngine.Mathf;
using static Breakwater.Palette;
using Mode=Breakwater.QuayGame.ScreenMode;

namespace Breakwater
{
    internal sealed class Interface
    {
        readonly QuayGame game;
        readonly Font display,serif,body;
        GUIStyle style;
        float w,h;
        readonly Color paper=Tint(Ivory),amber=Tint(Gold),ink=Tint(0x080f14,.89f),muted=Tint(0xbbc5c6),danger=Tint(0xff6752);

        public Interface(QuayGame game,Workshop art)
        {
            this.game=game;
            display=art.Keep(Font.CreateDynamicFontFromOSFont(new[]{"Impact","Bahnschrift","Arial"},98));
            serif=art.Keep(Font.CreateDynamicFontFromOSFont(new[]{"Georgia","Cambria","Times New Roman"},46));
            body=art.Keep(Font.CreateDynamicFontFromOSFont(new[]{"Bahnschrift","Segoe UI","Arial"},32));
        }
        void Panel(float x,float y,float width,float height,Color c)
        {
            GUI.color=c;
            GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Text(float x,float y,string value,int size,Color c,Font font=null,int align=0)
        {
            if(string.IsNullOrEmpty(value))return;
            style.font=font?font:body;
            style.fontSize=size;
            style.alignment=align==0?TextAnchor.MiddleLeft:align>0?TextAnchor.MiddleRight:TextAnchor.MiddleCenter;
            var r=new Rect(x-(align==0?0:align>0?870:435),y-size,870,size*2);
            style.normal.textColor=Tint(0x070b0e,.75f);
            GUI.Label(new Rect(r.x+1,r.y+2,r.width,r.height),value,style);
            style.normal.textColor=c;
            GUI.Label(r,value,style);
        }
        void Line(float x,float y,float length,float width,float angle,Color color)
        {
            Matrix4x4 mat=GUI.matrix;
            GUI.matrix=mat*Matrix4x4.TRS(new Vector3(x,y),Quaternion.Euler(0,0,angle),Vector3.one)
                *Matrix4x4.Translate(new Vector3(-x,-y));
            Panel(x,y-width/2,length,width,color);
            GUI.matrix=mat;
        }
        void Diamond(float x,float y,float size,Color c)
        {
            var mat=GUI.matrix;
            GUI.matrix=mat*Matrix4x4.TRS(new Vector3(x,y),Quaternion.Euler(0,0,45),Vector3.one)
                *Matrix4x4.Translate(new Vector3(-x,-y));
            Panel(x-size*.5f,y-size*.5f,size,size,c);
            Panel(x-size*.33f,y-size*.33f,size*.66f,size*.66f,ink);
            GUI.matrix=mat;
        }
        bool Button(float x,float y,float width,string label,bool primary=false)
        {
            Rect rect=new(x,y,width,43);
            bool over=rect.Contains(Event.current.mousePosition);
            Color fg=over||primary?Tint(Ink):paper;
            Panel(x,y,width,43,over?paper:primary?amber:Tint(0x26323a,.89f));
            style.font=body;style.fontSize=18;style.alignment=TextAnchor.MiddleCenter;style.normal.textColor=fg;
            GUI.Label(rect,label,style);
            if(Event.current.type==EventType.MouseDown&&Event.current.button==0&&over)
            {
                Event.current.Use();
                return true;
            }
            return false;
        }
        float Slider(float x,float y,string label,float value)
        {
            Text(x,y,label,17,paper);
            Panel(x+150,y-2,229,4,Tint(Slate));
            Panel(x+150,y-2,229*value,4,amber);
            Panel(x+147+229*value,y-8,6,16,paper);
            var e=Event.current;
            if(new Rect(x+145,y-14,241,28).Contains(e.mousePosition)&&(e.type==EventType.MouseDown||e.type==EventType.MouseDrag))
                return Clamp01((e.mousePosition.x-x-150)/229);
            return value;
        }
        public void Draw()
        {
            style??=new GUIStyle(GUI.skin.label){padding=new RectOffset(),clipping=TextClipping.Overflow,wordWrap=false};
            float scale=Min(Screen.width/1250f,Screen.height/750f);
            w=Screen.width/scale;h=Screen.height/scale;
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(game.Mode==Mode.Title)Title();
            else if(game.Mode==Mode.Street)Street();
            else Overlay();
            GUI.matrix=previous;
        }
        void Title()
        {
            for(int i=0;i<80;i++)
                Panel(w*i*.01f,0,w*.0102f,h,Tint(0x050c11,.89f*Pow(1-i/80f,1.52f)));
            float x=w*.069f,y=h*.48f;
            for(int i=0;i<=12;i++)Line(x+48,y-114,20+(6-Abs(6-i))*3.5f,1.6f,180+i*15,amber);
            Panel(x,y-113,97,2,amber);
            Panel(x+9,y-108,79,1,amber);
            Text(x+115,y-122,"C I N D E R    Q U A Y       /       1 9 4 9",16,amber);
            Text(x-4,y-42,"BREAKWATER",95,paper,display);
            Panel(x,y+21,464,1,amber);
            Text(x,y+56,"Three fronts. One stolen ledger.",27,paper,serif);
            Text(x,y+94,"Take the waterfront before the watch closes in.",18,muted);
            if(Button(x,y+151,221,"BEGIN  THE  JOB",true))game.Change(Mode.Street);
            if(Button(x+232,y+151,111,"QUIT"))game.Quit();
            Text(x,h-50,"ENTER    Begin      /      ESC    Pause      /      TAB    Syndicate",16,muted);
        }
        void Street()
        {
            var gang=game.Gang;
            var combat=game.Combat;
            if(combat.Hurt>0)
            {
                Panel(0,0,w,h,Tint(0xb22b14,combat.Hurt*.55f));
                Panel(0,0,w,8,danger);
            }
            Panel(31,30,413,74,ink);
            Panel(31,30,3,74,amber);
            Text(52,51,"0"+(gang.Turf+1)+"    /    "+District.Names[Min(2,gang.Turf)].ToUpperInvariant(),15,amber);
            Text(52,80,game.Order,21,paper,serif);
            Text(w-39,46,"$"+gang.Cash,29,paper,display,1);
            Text(w-39,76,"TAB    /    SYNDICATE",14,amber,null,1);
            Panel(34,h-91,227,59,ink);
            Text(50,h-72,"VITALS",14,paper);
            Text(50,h-49,"HEAT",14,paper);
            Panel(111,h-76,131,7,Tint(Slate));Panel(111,h-76,1.31f*gang.Health,7,paper);
            Panel(111,h-53,131,7,Tint(Slate));Panel(111,h-53,1.31f*gang.Heat,7,danger);
            if(game.Car.Driven)
            {
                Text(w-42,h-65,RoundToInt(Abs(game.Car.Speed)*2.237f)+" MPH",35,paper,display,1);
                Text(w*.5f,h-38,"W S    Throttle & reverse       A D    Steer       SPACE    Handbrake",16,paper,null,-1);
            }
            else
            {
                Text(w-39,h-77,combat.Reloading>0?"RELOAD":combat.Rounds.ToString("00")+"  /  09",32,paper,display,1);
                Text(w-39,h-41,"SERVICE  .45",15,amber,null,1);
                if(gang.Elapsed<19)
                    Text(w*.5f,h-39,"WASD    Move      SHIFT    Sprint      RMB    Aim      LMB    Fire      R    Reload",16,paper,null,-1);
            }
            Vector3 point=game.Lens.WorldToViewportPoint(game.Goal);
            if(point.z<0)point.x=point.x<.5f?1:0;
            float px=Clamp(point.x*w,66,w-66),py=point.z<0?h/2:Clamp((1-point.y)*h,143,h-174);
            Diamond(px,py,15,amber);
            Text(px,py+26,CeilToInt(Vector3.Distance(game.Location,game.Goal))+" m",15,paper,null,-1);
            if(game.Aiming)
            {
                var c=combat.HitMark>0?danger:paper;
                float r=5+combat.Kick*9;
                for(int i=0;i<4;i++)
                {
                    float a=PI*.5f*i+(combat.HitMark>0?PI*.25f:0);
                    Line(w*.5f+Cos(a)*r,h*.5f+Sin(a)*r,8,2,a*Rad2Deg,c);
                }
                Panel(w*.5f-1,h*.5f-1,2,2,c);
            }
            if(game.Prompt!=null&&(!game.Car.Driven||Abs(game.Car.Speed)<2.7f))
            {
                Panel(w*.5f-148,h-127,296,45,ink);
                Text(w*.5f,h-104,"[ E ]     "+game.Prompt,18,amber,null,-1);
            }
            if(game.Notice>0)Text(w*.5f,h*.203f,game.Message,23,paper,serif,-1);
        }
        void Overlay()
        {
            Panel(0,0,w,h,Tint(0x040a0f,.65f));
            float x=w*.5f-225,y=h*.5f-259;
            Panel(x-24,y-25,498,568,ink);
            Panel(x-24,y-25,498,2,amber);
            var g=game.Gang;
            bool books=game.Mode==Mode.Books,pause=game.Mode==Mode.Pause;
            Text(x,y+15,"C I N D E R   Q U A Y     /     $"+g.Cash,16,amber);
            Text(x,y+64,books?"THE SYNDICATE":pause?"INTERMISSION":g.Won?"QUAY SECURED":g.Busted?"BUSTED":"JOB FAILED",49,paper,display);
            if(books)
            {
                Text(x,y+128,g.Turf+" / 3  fronts      "+g.Crew+" / 2  crew      $"+g.Income+" every 20s",20,paper);
                Text(x,y+163,"Police attention    "+RoundToInt(g.Heat)+"%     /     Arrest at 100%",17,muted);
                if(Button(x,y+203,450,"1     Hire protection     /     $180     /     -18% damage"))game.Buy(1);
                if(Button(x,y+255,450,"2     Bribe the watch     /     $100     /     -47 heat"))game.Buy(2);
                if(Button(x,y+307,450,"3     Improve a front     /     $150     /     +$55 income"))game.Buy(3);
                Text(x,y+382,"Crew cost $20 per payday. Lay low to lose heat.",16,muted);
                if(game.Notice>0)Text(x,y+417,game.Message,19,amber,serif);
                if(Button(x,y+461,450,"BACK TO THE STREET",true))game.Change(Mode.Street);
            }
            else if(pause)
            {
                Text(x,y+116,"WASD  Move or drive     /     Shift  Sprint     /     E  Use",17,paper);
                Text(x,y+145,"RMB  Aim     /     LMB  Fire     /     R  Reload     /     Tab  Books",16,paper);
                Text(x,y+174,"Shoot red drums to break the roadblocks.",18,amber,serif);
                game.Sound.Music=Slider(x,y+232,"Music",game.Sound.Music);
                game.Sound.Volume=Slider(x,y+278,"Effects",game.Sound.Volume);
                game.Sensitivity=.028f+.22f*Slider(x,y+324,"Look speed",(game.Sensitivity-.028f)/.22f);
                if(Button(x,y+386,450,"RESUME",true))game.Change(Mode.Street);
                if(Button(x,y+443,215,"RESTART"))game.Restart();
                if(Button(x+227,y+443,223,"QUIT"))game.Quit();
            }
            else
            {
                Text(x,y+137,g.Won?"Your name is on every door.":g.Busted?"The watch seized your books.":"The dock gang held the line.",24,paper,serif);
                Text(x,y+212,"FRONTS HELD     "+g.Turf+" / 3",17,amber);
                Text(x,y+254,"TIME     "+FloorToInt(g.Elapsed/60)+"m "+FloorToInt(g.Elapsed%60)+"s",17,amber);
                Text(x,y+307,g.Won?"The last shipment slipped through at dawn.":"Keep moving. Use the car and the red drums.",17,muted);
                if(Button(x,y+388,450,"RETURN TO TITLE",true))game.Restart();
                if(Button(x,y+448,450,"QUIT"))game.Quit();
            }
        }
    }
}
