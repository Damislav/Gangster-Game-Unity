using System;

namespace MafiaSim.Core
{
    public enum Shelter { Auto, Car, Crates }
    public enum Formation { Cover, Line, Flank }
    public enum Accord { Neutral, War, Truce, Alliance }

    public sealed class TacticalRules
    {
        public int Interval, Damage, CoverPercent, PeaceTicks, Tribute, Gift;
        public float Velocity=305, Dispersion=.063f;
    }

    public struct Fighter
    {
        public Formation Formation;
        public Shelter Shelter;
        public int Slot, NextShot, Shots, HitTick;
        public Point Aim;
        public System.Numerics.Vector3 End,Impact,Impulse;
        public Contact Contact,Wound;
        public int Victim;
    }

    public struct Relations
    {
        public Accord State;
        public int Tension, Until, NextGift;
    }

    public sealed partial class DistrictSimulation
    {
        public Fighter[] Fighters {get; private set;}
        private int[] hits;
        private Relations[,] ties;
        public TacticalRules Tactics => War?.Tactics;

        private void OpenTable()
        {
            if(Tactics.Interval<1 || Tactics.Damage<1 || Tactics.CoverPercent<0 || Tactics.CoverPercent>90 ||
                Tactics.PeaceTicks<1 || Tactics.Tribute<1 || Tactics.Gift<1)throw new ArgumentException("Invalid tactical rules");
            StreetCover();
            Fighters=new Fighter[Crew.Length];
            hits=new int[Crew.Length];
            ties=new Relations[3,3];
            for(int i=0;i<3;i++)
                for(int j=i+1;j<3;j++)
                    ties[i,j]=new Relations{Tension=20+Math.Max(War.Aggression[i],War.Aggression[j])/3};
        }

        // Every pair shares a single entry, including the two AI families.
        private ref Relations Pair(int a,int b)=>ref ties[Math.Min(a,b),Math.Max(a,b)];
        public Relations Relation(int a,int b)=>Pair(a,b);
        public bool AtPeace(int a,int b)=>Tactics!=null && Pair(a,b).Until>Clock.Ticks;
        public int Price(int a,int b)=>Tactics.Tribute+Pair(a,b).Tension;
        private bool ValidPair(int a,int b)=>Tactics!=null && Result==Outcome.Playing &&
            (uint)a<3 && (uint)b<3 && a!=b;

        public bool OfferGift(int a,int b)
        {
            if(!ValidPair(a,b))return false;
            ref var r=ref Pair(a,b);
            if(r.NextGift>Clock.Ticks || Families[a].Clean<Tactics.Gift || r.Tension==0)return false;
            Families[a].Clean-=Tactics.Gift;
            Families[b].Clean+=Tactics.Gift;
            r.Tension=Math.Max(0,r.Tension-30);
            r.NextGift=(int)Clock.Ticks+Rules.Frequency*20;
            return true;
        }

        public bool Negotiate(int a,int b,Accord deal)
        {
            if(!ValidPair(a,b) || AtPeace(a,b))return false;
            ref var r=ref Pair(a,b);
            if(deal==Accord.War)
            {
                if(r.State==Accord.War)return false;
                r.State=deal;
                r.Tension=Math.Min(100,r.Tension+30);
                return true;
            }
            if(deal!=Accord.Truce && deal!=Accord.Alliance)return false;
            bool ally=deal==Accord.Alliance;
            if(r.Tension>(ally?20:80))return false;
            int price=Price(a,b);
            if(Families[a].Clean<price)return false;
            Families[a].Clean-=price;
            Families[b].Clean+=price;
            r.State=deal;
            r.Until=(int)Clock.Ticks+Tactics.PeaceTicks*(ally?2:1);
            r.Tension=Math.Max(0,r.Tension-15);
            for(int s=0;s<Catalog.Length;s++)
                if((Challenger[s]==a && Buildings[s].Owner==b)||(Challenger[s]==b && Buildings[s].Owner==a))
                    Finish(s,false,false);
            if(a==0 || b==0)News="Terms accepted. Both sides stood down.";
            return true;
        }

        private void Diplomacy()
        {
            for(int a=0;a<3;a++)for(int b=a+1;b<3;b++)
            {
                ref var r=ref Pair(a,b);
                if(r.Until>0 && r.Until<=Clock.Ticks)
                {
                    r.State=Accord.Neutral;
                    r.Until=0;
                    if(a==0)News="The agreement expired. Your businesses are exposed again.";
                }
                if(Clock.Ticks%(Rules.Frequency*20)!=0)continue;
                if(r.State!=Accord.War)r.Tension=Math.Max(0,r.Tension-2);
                // A weaker AI can buy time from its rival, paying from its own ledger.
                if(a>0 && !AtPeace(a,b))
                {
                    int weak=Families[a].Turf<Families[b].Turf?a:b;
                    int strong=weak==a?b:a;
                    if(Families[weak].Turf<Families[strong].Turf && Families[weak].Clean>=Price(a,b)+War.Fee)
                        Negotiate(weak,strong,r.Tension<=20?Accord.Alliance:Accord.Truce);
                }
            }
        }

        public Point Position(int site,bool attack,Formation formation,int slot)
        {
            var door=Catalog[site].Door;
            float inward=door.X<0?1:-1;
            float side=slot%2==0?1:-1;
            float depth=attack?3.2f:0;
            if(formation==Formation.Cover && side>0 && attack)depth=3.68f;
            float width=(side>0?2.26f:2.1f)+slot/2*1.15f;
            if(formation==Formation.Line){depth+=attack?-.93f:.93f;width=.65f+slot/2*1.3f;}
            if(formation==Formation.Flank){depth=attack?.24f:3.72f;width=7+slot/2*1.05f;}
            return new Point(door.X+depth*inward,door.Z+side*width);
        }

        private void Deploy(int i)
        {
            ref var a=ref Crew[i];
            ref var f=ref Fighters[i];
            bool attack=a.Order==Order.Takeover;
            int slot=0;
            int parity=f.Formation!=Formation.Cover || f.Shelter==Shelter.Auto?-1:f.Shelter==Shelter.Car?0:1;
            for(int attempt=0;attempt<Crew.Length;attempt++)
            {
                // Three car and two crate positions. Overflow uses the opposite side.
                slot=parity<0?attempt:parity==0?(attempt<3?2*attempt:2*(attempt-3)+1):
                    (attempt<2?2*attempt+1:2*(attempt-2));
                bool free=true;
                for(int j=0;j<Crew.Length;j++)
                    if(i!=j && Crew[j].Destination==a.Destination && Crew[j].Family==a.Family &&
                        Crew[j].Order==a.Order && Fighters[j].Formation==f.Formation && Fighters[j].Slot==slot)
                    {free=false;break;}
                if(free)break;
            }
            f.Slot=slot;
            a.Goal=Position(a.Destination,attack,f.Formation,slot);
            a.Travelling=a.Location.Distance(a.Goal)>.01f;
        }

        public void SetFormation(int i,Formation formation,Shelter shelter=Shelter.Auto)
        {
            if(Tactics==null || Result!=Outcome.Playing || (uint)i>=Crew.Length)return;
            Fighters[i].Formation=formation;
            Fighters[i].Shelter=shelter;
            if(Crew[i].Order==Order.Guard || Crew[i].Order==Order.Takeover)Deploy(i);
        }

        public bool InCover(int i)=>!Crew[i].Travelling && Fighters[i].Formation==Formation.Cover &&
            (Crew[i].Order==Order.Guard || Crew[i].Order==Order.Takeover);

        private bool Ready(int i,int s)
        {
            ref var a=ref Crew[i];
            return a.Destination==s && a.Condition==Condition.Active && !a.Travelling &&
                a.Stance!=Stance.HoldFire && (a.Order==Order.Takeover || a.Order==Order.Guard || a.Order==Order.Operate);
        }

        // Stop counting a soldier who leaves a business in the middle of a tick.
        private void LeavePost(ref CharacterRecord a)
        {
            if(a.Travelling || a.Destination<0)return;
            ref var shop=ref Buildings[a.Destination];
            if(a.Order==Order.Operate)shop.Staff=Math.Max(0,shop.Staff-1);
            if(a.Order==Order.Guard)shop.Protection=Math.Max(0,shop.Protection-1);
        }

        private void Hospital(int i)
        {
            ref var a=ref Crew[i];
            LeavePost(ref a);
            Release(ref a);
            DropChase(i);
            a.Condition=Condition.Recovering;
            a.ReleaseTick=(int)Clock.Ticks+War.Recovery;
            int hospital=Find(Site.Hospital);
            if(hospital>=0)a.Location=a.Goal=Catalog[hospital].Door;
        }

        public bool Treat(int i)
        {
            if(Tactics==null || Result!=Outcome.Playing || (uint)i>=Crew.Length || Crew[i].Condition!=Condition.Active ||
                Crew[i].Health>=maxHealth[i])return false;
            Hospital(i);
            return true;
        }

        // Resolve a volley simultaneously to avoid giving the first family an initiative bonus.
        private void Firefight(int s)
        {
            for(int i=0;i<Crew.Length;i++)
            {
                if(!Ready(i,s) || !Armed(i) || Fighters[i].NextShot>Clock.Ticks)continue;
                ref var a=ref Crew[i];
                ref var gun=ref Fighters[i];
                int pick=-1;
                float best=float.MaxValue;
                for(int j=0;j<Crew.Length;j++)
                {
                    if(Crew[j].Family==a.Family || !Ready(j,s))continue;
                    float score=a.Location.Distance(Crew[j].Location)+Crew[j].Health*.035f;
                    if(InCover(j) && gun.Formation!=Formation.Flank)score+=3;
                    if(score<best){best=score;pick=j;}
                }
                if(pick<0)continue;
                gun.Aim=Crew[pick].Location;
                gun.Shots++;
                int delay=a.Order==Order.Operate?155:a.Stance==Stance.Aggressive?78:100;
                gun.NextShot=(int)Clock.Ticks+Math.Max(1,Tactics.Interval*delay/100);
                if(gun.Formation==Formation.Line && a.Order!=Order.Operate)
                    gun.NextShot-=Math.Max(0,Tactics.Interval/5);
                Shoot(s,i,pick);
                if(Emergency!=null)HearShots(s);
            }
            for(int i=0;i<Crew.Length;i++)
            {
                if(hits[i]==0)continue;
                Crew[i].Health=Math.Max(0,Crew[i].Health-hits[i]);
                Fighters[i].HitTick=(int)Clock.Ticks;
                hits[i]=0;
                if(Crew[i].Health==0 && !Collapse(i))Hospital(i);
            }
        }
    }
}
