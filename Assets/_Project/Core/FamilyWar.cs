using System;

namespace MafiaSim.Core
{
    /// <summary>Scenario parameters shared by human and AI families.</summary>
    public sealed class WarRules
    {
        public int Fee, Heat, Duration, Recovery, Required;
        public TacticalRules Tactics;
        public string[] Names;
        public int[] Aggression;
    }

    public sealed partial class DistrictSimulation
    {
        public WarRules War { get; private set; }
        public int PlayerCount => Crew.Length/Families.Length;
        public int[] Challenger { get; private set; }
        public int[] Progress { get; private set; }
        private int[] maxHealth;

        public bool Wins(int family) => Families[family].Washed>=Rules.Goal &&
            (War==null || Families[family].Turf>=War.Required);

        public void EnableWar(WarRules rules)
        {
            if(War!=null || Crew.Length%3!=0 || Crew.Length<9 || rules.Duration<1 || rules.Recovery<1 ||
               rules.Fee<1 || rules.Required<1 || rules.Names.Length!=3 || rules.Aggression.Length!=3 ||
               Find(Site.Distillery)<0 || Find(Site.Restaurant)<0)
                throw new ArgumentException("Invalid family charter.");
            War=rules;
            if(Tactics!=null)OpenTable();
            Families=new[]{Ledger,Ledger,Ledger};
            Challenger=new int[Catalog.Length];
            Progress=new int[Catalog.Length];
            maxHealth=new int[Crew.Length];
            for(int f=0;f<3;f++) Families[f].Turf=0;
            for(int s=0;s<Catalog.Length;s++)
            {
                Challenger[s]=-1;
                if(Catalog[s].Kind==Site.Warehouse) Buildings[s].Owner=-1;
                if(Catalog[s].Input==Goods.None) continue;
                int f=Catalog[s].Kind switch {Site.Distillery=>1,Site.Restaurant=>2,_=>0};
                Buildings[s].Owner=f;
                Families[f].Turf++;
            }
            for(int i=0;i<Crew.Length;i++)
            {
                ref var a=ref Crew[i];
                maxHealth[i]=a.Health;
                a.Family=i/PlayerCount;
                if(a.Family==0)continue;
                a.Home=Find(a.Family==1?Site.Distillery:Site.Restaurant);
                a.Location=Catalog[a.Home].Door;
                Assign(i,i%PlayerCount==0?Order.Operate:i%PlayerCount==1?Order.Guard:Order.Move,a.Home,a.Location);
                if(Tactics!=null)
                {
                    if(a.Order==Order.Move)
                        a.Goal=new Point(a.Location.X,a.Location.Z-5-(i%PlayerCount-2)*1.1f);
                    a.Location=a.Goal;
                }
                a.Travelling=false;
                if(a.Order==Order.Operate)Buildings[a.Home].Staff++;
                if(a.Order==Order.Guard)Buildings[a.Home].Protection++;
            }
            News="Shift-click portraits to group soldiers. Select Aggressive for attacks and Defensive for guards.";
        }

        private bool Challenge(int i,int s,bool raid=false)
        {
            ref var a=ref Crew[i];
            if(War==null || (uint)s>=Catalog.Length || Catalog[s].Input==Goods.None ||
                Buildings[s].Owner==a.Family || AtPeace(a.Family,Buildings[s].Owner) || a.Stance==Stance.HoldFire ||
                (Challenger[s]>=0 && Challenger[s]!=a.Family))return false;
            if(Challenger[s]<0)
            {
                ref var account=ref Families[a.Family];
                // A takeover needs men on the payroll. Raiders are paid from the loot.
                int fee=raid?0:War.Fee;
                if(account.Clean<fee)return false;
                account.Clean-=fee;
                AddHeat(a.Family,raid?Jobs.Jobs[(int)JobKind.Raid].Heat:War.Heat);
                if(Jobs!=null)Raiding[s]=raid;
                Challenger[s]=a.Family;
                if(Tactics!=null)
                {
                    ref var r=ref Pair(a.Family,Buildings[s].Owner);
                    r.State=Accord.War;
                    r.Tension=Math.Min(100,r.Tension+18);
                }
                if(Buildings[s].Owner==0)News=raid?"They are coming to rob us! Send armed guards to the marked business.":"Incoming takeover! Send defensive guards to the marked business.";
            }
            DropChase(i);
            a.Order=Order.Takeover;
            a.Destination=s;
            a.Goal=Catalog[s].Door;
            a.Travelling=true;
            if(Tactics!=null)Deploy(i);
            return true;
        }

        // Operators contribute little to defense. Ties favor the incumbent.
        public int Strength(int s,bool attacking)
        {
            int power=0;
            for(int i=0;i<Crew.Length;i++)
            {
                ref var a=ref Crew[i];
                if(a.Destination!=s || a.Travelling || a.Condition!=Condition.Active || a.Stance==Stance.HoldFire)continue;
                if(attacking && a.Order==Order.Takeover)power+=!Armed(i)?1:a.Stance==Stance.Aggressive?3:2;
                if(!attacking && a.Order==Order.Guard)power+=!Armed(i)?1:a.Stance==Stance.Defensive?3:2;
                if(!attacking && a.Order==Order.Operate)power++;
            }
            return power;
        }

        private void ResolveBlocks()
        {
            for(int s=0;s<Buildings.Length;s++)
            {
                int attacker=Challenger[s];
                if(attacker<0)continue;
                bool pending=false;
                foreach(var a in Crew)
                    if(a.Destination==s && a.Order==Order.Takeover && a.Stance!=Stance.HoldFire)pending=true;
                if(!pending) { Finish(s,false,false); continue; }
                int force=Strength(s,true);
                if(force==0)continue;
                if(Tactics!=null && Strength(s,false)>0)
                {
                    Firefight(s);
                    continue;
                }
                if(Tactics!=null)Secure(s);
                bool raid=Jobs!=null && Raiding[s];
                if(++Progress[s]<(raid?Jobs.Jobs[(int)JobKind.Raid].Ticks:War.Duration))continue;
                if(raid)Loot(s,attacker);
                Finish(s,!raid && force>Strength(s,false),Tactics==null);
            }
        }

        private void Finish(int s,bool taken,bool fought)
        {
            int attacker=Challenger[s], owner=Buildings[s].Owner;
            if(taken)
            {
                Families[owner].Turf--;
                Families[attacker].Turf++;
                Families[attacker].Respect++;
                Buildings[s].Owner=attacker;
                Buildings[s].Staff=Buildings[s].Protection=0;
            }
            bool staffed=false;
            for(int i=0;i<Crew.Length;i++)
            {
                ref var a=ref Crew[i];
                if(a.Destination!=s)continue;
                Calm(i);
                if(a.Family==attacker && taken)
                {
                    bool operate=!staffed && !a.Travelling;
                    staffed|=operate;
                    Assign(i,operate?Order.Operate:Order.Guard,s,default);
                }
                else if(a.Family==(taken?owner:attacker))
                {
                    bool hurt=fought && !a.Travelling && a.Stance!=Stance.HoldFire;
                    Release(ref a);
                    if(!hurt)continue;
                    a.Condition=Condition.Recovering;
                    a.Health=0;
                    a.ReleaseTick=(int)Clock.Ticks+War.Recovery;
                    int hospital=Find(Site.Hospital);
                    if(hospital>=0)a.Location=a.Goal=Catalog[hospital].Door;
                }
            }
            bool raided=Jobs!=null && Raiding[s] && Progress[s]>0 && !taken;
            if((attacker==0 || owner==0) && !raided)
                News=taken?(owner==0?"We lost a business. Check the hospital.":"Business secured. An operator is on duty."):
                    owner==0?"Our business is safe.":"Attack ended. Check your crew.";
            Challenger[s]=-1;
            Progress[s]=0;
            if(Jobs!=null)Raiding[s]=false;
            if(Tactics!=null)Regroup(s);
        }

        // Site where a witness is about to report this family's attack.
        private int Talker(int family)
        {
            if(Emergency==null)return -1;
            for(int s=0;s<Witnesses.Length;s++)
                if((s<Catalog.Length && Challenger[s]==family || Witnesses[s].Suspect==family) && Witnesses[s].State is (WitnessState.Running or WitnessState.Calling))return s;
            return -1;
        }

        private void PlanFamilies()
        {
            for(int f=1;f<=2;f++)
            {
                int drive=War.Aggression[f];
                // Jobs are small errands, so rivals think about them more often than about taking a business.
                if(Jobs!=null && (Clock.Ticks+f*Rules.Frequency)%Jobs.PlanTicks==0)PlanJobs(f);
                if(Clock.Ticks%((30-drive*15/100)*Rules.Frequency)!=0)continue;
                if(Families[f].Heat>=Rules.RaidHeat)PayCaptain(f);
                int target=-1, best=int.MinValue, defend=-1, collect=-1, missing=-1;
                bool busy=false;
                for(int s=0;s<Catalog.Length;s++)
                {
                    if(Catalog[s].Input==Goods.None)continue;
                    var shop=Buildings[s];
                    if(shop.Owner==f)
                    {
                        if(Challenger[s]>=0)defend=s;
                        if(shop.Staff==0)missing=s;
                        if(shop.Till>0 && (collect<0 || shop.Till>Buildings[collect].Till))collect=s;
                        continue;
                    }
                    if(Challenger[s]==f)busy=true;
                    if(Challenger[s]>=0 || AtPeace(f,shop.Owner))continue;
                    int value=Catalog[s].Sale-Strength(s,false)*(110-drive);
                    if(Families[f].Dirty>0 && Catalog[s].WashLimit>0)value+=150;
                    if(Tactics!=null)
                    {
                        var relation=Relation(f,shop.Owner);
                        if(relation.State==Accord.War)value+=relation.Tension;
                        if(Relation(f,3-f).State==Accord.Alliance || Relation(f,0).State==Accord.Alliance)value+=100;
                    }
                    if(value>best){best=value;target=s;}
                }
                // Rivals invest spare cash and silence witnesses under the same rules as the player.
                if(Emergency!=null && Families[f].CompoundTier<Emergency.Tiers.Length &&
                    Families[f].Clean>Emergency.Tiers[Families[f].CompoundTier].Cost+War.Fee*3)UpgradeCompound(f);
                int talker=Talker(f);
                int sent=0,guards=0;
                for(int i=f*PlayerCount;i<(f+1)*PlayerCount;i++)
                {
                    ref var a=ref Crew[i];
                    if(a.Condition!=Condition.Active || a.Travelling || a.Order==Order.Takeover || a.Order==Order.Job || Foe(i)>=0)continue;
                    if(a.Order==Order.Operate && Buildings[a.Destination].Staff==1)continue;
                    if(talker>=0 && Intercept(i,talker)){talker=-1;continue;}
                    if(missing>=0){Assign(i,Order.Operate,missing,default);missing=-1;continue;}
                    a.Stance=Stance.Defensive;
                    if(defend>=0 && guards<(drive>=60?1:2))
                    {
                        SetFormation(i,Formation.Cover);
                        Assign(i,Order.Guard,defend,default);
                        guards++;
                        continue;
                    }
                    if(collect>=0){Assign(i,Order.Collect,collect,default);collect=-1;continue;}
                    if(busy || target<0 || sent>=(drive>=60?3:2) || Families[f].Heat>=Rules.RaidHeat)continue;
                    if(sent==0 && !Armed(i))continue;          // a gunman goes first, others may follow with their fists
                    a.Stance=Stance.Aggressive;
                    SetFormation(i,sent==1?Formation.Flank:Formation.Cover);
                    if(Assign(i,Order.Takeover,target,default))sent++;
                    else a.Stance=Stance.Defensive;
                }
            }
        }
    }
}
