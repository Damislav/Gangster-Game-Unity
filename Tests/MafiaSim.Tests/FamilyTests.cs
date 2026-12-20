using System;
using MafiaSim.Core;
using NUnit.Framework;

public class FamilyTests
{
    static DistrictSimulation Open(bool tactical=false)
    {
        var rules=new Rules {Frequency=10,Cycle=80,WashPercent=80,HeatDecay=3,RaidHeat=65,
            ReportTicks=60,DispatchTicks=50,RaidTicks=100,SentenceTicks=550,BribeCost=95,
            BribeReduction=40,Bail=120,Goal=550,Deadline=6000,TruckCapacity=4,TruckSpeed=5};
        BuildingArchetypeDef Make(Site kind,Goods input,int sale,int risk=0,int production=0) =>
            new BuildingArchetypeDef(kind,kind.ToString(),default,input,Goods.None,50,sale,production,risk,50);
        var sites=new[]{Make(Site.Warehouse,Goods.None,0,0,10),Make(Site.Distillery,Goods.Grain,40,5,3),
            Make(Site.Speakeasy,Goods.Liquor,145,10),Make(Site.Grocery,Goods.Provisions,88),
            Make(Site.Restaurant,Goods.Provisions,103),Make(Site.Hospital,Goods.None,0)};
        var crew=new CharacterRecord[15];
        for(int i=0;i<15;i++)crew[i]=new CharacterRecord{Health=95,Pace=4,Destination=-1};
        var sim=new DistrictSimulation(rules,sites,crew,300);
        sim.EnableWar(new WarRules{Fee=65,Heat=12,Duration=20,Recovery=40,Required=3,
            Tactics=tactical?new TacticalRules{Interval=10,Damage=20,CoverPercent=50,PeaceTicks=50,Gift=35,Tribute=60}:null,
            Names=new[]{"Rossi","Vitale","Moretti"},Aggression=new[]{0,80,25}});
        return sim;
    }

    [Test]
    public void FullSquadUsesSeparateSlotsAndCanChangeCover()
    {
        var sim=Open(true);
        for(int i=0;i<5;i++)
        {
            sim.SetFormation(i,Formation.Cover,Shelter.Car);
            sim.Assign(i,Order.Takeover,1,default);
            Assert.That(sim.Fighters[i].Slot%2,Is.EqualTo(i<3?0:1));
            for(int j=0;j<i;j++)Assert.That(sim.Crew[i].Goal.Distance(sim.Crew[j].Goal),Is.GreaterThan(.9));
        }
        sim.Assign(3,Order.Move,-1,default);
        sim.SetFormation(0,Formation.Cover,Shelter.Crates);
        Assert.That(sim.Fighters[0].Slot,Is.EqualTo(1));
        Assert.That(sim.Crew[0].Travelling);
        Assert.That(sim.Ledger.Clean,Is.EqualTo(235));
    }

    [Test]
    public void GlassConsumesEnergyWithoutStoppingEveryShot()
    {
        int Remaining(bool pane)
        {
            var sim=Open(true);
            sim.Tactics.Dispersion=0;
            sim.Crew[5].Stance=Stance.HoldFire;
            sim.Assign(0,Order.Takeover,1,default);
            sim.Obstacles[1]=pane?new[]{new Barrier(new System.Numerics.Vector3(-1,1,0),new System.Numerics.Vector3(.05f,4,20),Contact.Glass)}:Array.Empty<Barrier>();
            sim.Advance(1.3);
            Assert.That(sim.Fighters[0].Victim,Is.EqualTo(6));
            return sim.Crew[6].Health;
        }
        Assert.That(Remaining(true),Is.GreaterThan(Remaining(false)));
    }

    [Test]
    public void SegmentSweepStopsFastBulletsAndRejectsParallelMisses()
    {
        var barrier=new Barrier(System.Numerics.Vector3.Zero,new System.Numerics.Vector3(.08f,2,2),Contact.Steel);
        Assert.That(barrier.Sweep(new System.Numerics.Vector3(-3,0,0),new System.Numerics.Vector3(12,0,0),out float impact));
        Assert.That(impact,Is.EqualTo(2.96f/12).Within(.0001f));
        Assert.That(barrier.Sweep(new System.Numerics.Vector3(-3,2,0),new System.Numerics.Vector3(12,0,0),out _),Is.False);
    }

    [Test]
    public void SteelBetweenEnemiesStopsBothRounds()
    {
        var sim=Open(true);
        sim.Crew[5].Stance=Stance.HoldFire;
        sim.Assign(0,Order.Takeover,1,default);
        sim.Obstacles[1]=new[]{new Barrier(new System.Numerics.Vector3(-1.5f,1,0),new System.Numerics.Vector3(.06f,4,20),Contact.Steel)};
        sim.Advance(3);
        Assert.That(sim.Fighters[0].Contact,Is.EqualTo(Contact.Steel));
        Assert.That(sim.Fighters[6].Contact,Is.EqualTo(Contact.Steel));
        Assert.That(sim.Crew[6].Health,Is.EqualTo(95));
        Assert.That(sim.Crew[0].Health,Is.EqualTo(95));
    }

    [Test]
    public void CoverReducesIncomingFireAndFlankBypassesIt()
    {
        int AfterShot(Formation formation,int member)
        {
            var sim=Open(true);
            sim.Crew[5].Stance=Stance.HoldFire;
            sim.SetFormation(0,formation);
            sim.Assign(0,Order.Takeover,1,default);
            for(int t=0;t<40 && sim.Fighters[0].Shots==0;t++)sim.Advance(.1);
            Assert.That(sim.Fighters[0].Shots,Is.EqualTo(1));
            Assert.That(sim.Fighters[5].Shots,Is.Zero);
            Assert.That(sim.Progress[1],Is.Zero);
            return sim.Crew[member].Health;
        }
        Assert.That(AfterShot(Formation.Cover,0),Is.GreaterThan(AfterShot(Formation.Line,0)));
        Assert.That(AfterShot(Formation.Flank,6),Is.LessThan(AfterShot(Formation.Cover,6)));
    }

    [Test]
    public void PauseAndRedeployDuringFirefight()
    {
        var sim=Open(true);
        sim.Assign(0,Order.Takeover,1,default);
        sim.Assign(1,Order.Takeover,1,default);
        Assert.That(sim.Crew[0].Goal.Z,Is.Not.EqualTo(sim.Crew[1].Goal.Z));
        sim.Advance(2);
        Assert.That(sim.Fighters[0].Shots,Is.Positive);
        sim.Clock.SetSpeed(0);
        int hp=sim.Crew[0].Health;
        sim.SetFormation(0,Formation.Flank);
        sim.Advance(30);
        Assert.That(sim.Crew[0].Health,Is.EqualTo(hp));
        Assert.That(sim.Crew[0].Travelling);
        Assert.That(sim.InCover(0),Is.False);
        Assert.That(sim.Ledger.Clean,Is.EqualTo(235));
    }

    [Test]
    public void PeaceCancelsBothAttacksUntilItExpires()
    {
        var sim=Open(true);
        sim.Assign(0,Order.Takeover,1,default);
        sim.Assign(7,Order.Takeover,2,default);
        sim.Advance(2);
        Assert.That(sim.Relation(1,0).State,Is.EqualTo(Accord.War));
        Assert.That(sim.Negotiate(0,1,Accord.Truce),Is.False);
        Assert.That(sim.OfferGift(0,1));
        Assert.That(sim.OfferGift(1,0),Is.False);
        Assert.That(sim.Negotiate(0,1,Accord.Truce));
        Assert.That(sim.Challenger[1],Is.EqualTo(-1));
        Assert.That(sim.Challenger[2],Is.EqualTo(-1));
        Assert.That(sim.Families[1].Clean+sim.Ledger.Clean,Is.EqualTo(470));
        Assert.That(sim.Assign(7,Order.Takeover,2,default),Is.False);
        Assert.That(sim.Assign(0,Order.Takeover,1,default),Is.False);
        sim.Advance(5);
        Assert.That(sim.Assign(7,Order.Takeover,2,default));
    }

    [Test]
    public void AllianceRequiresLowTensionAndShieldsBothFamilies()
    {
        var sim=Open(true);
        Assert.That(sim.Negotiate(0,2,Accord.Alliance),Is.False);
        Assert.That(sim.OfferGift(0,2));
        Assert.That(sim.Negotiate(0,2,Accord.Alliance));
        sim.Advance(6);
        Assert.That(sim.AtPeace(2,0));
        Assert.That(sim.Negotiate(2,0,Accord.War),Is.False);
        Assert.That(sim.Assign(0,Order.Takeover,1,default));
        sim.Advance(4);
        Assert.That(sim.AtPeace(0,2),Is.False);
    }

    [Test]
    public void FirefightEndsWithCasualtiesAndOccupation()
    {
        var sim=Open(true);
        for(int i=0;i<4;i++)
        {
            sim.Crew[i].Stance=Stance.Aggressive;
            sim.SetFormation(i,i==2?Formation.Flank:Formation.Cover);
            sim.Assign(i,Order.Takeover,1,default);
        }
        sim.Advance(8);
        Assert.That(sim.Buildings[1].Owner,Is.Zero);
        Assert.That(sim.Fighters[6].HitTick,Is.Positive);
        Assert.That(sim.Fighters[5].HitTick,Is.Positive);
    }

    [Test]
    public void TreatmentWithdrawsWoundedGuardUntilFullyRecovered()
    {
        var sim=Open(true);
        sim.Assign(0,Order.Guard,2,default);
        sim.Advance(1);
        Assert.That(sim.Buildings[2].Protection,Is.EqualTo(1));
        Assert.That(sim.Treat(0),Is.False);
        sim.Crew[0].Health=23;
        Assert.That(sim.Treat(0));
        Assert.That(sim.Buildings[2].Protection,Is.Zero);
        Assert.That(sim.Assign(0,Order.Guard,2,default),Is.False);
        sim.Advance(4);
        Assert.That(sim.Crew[0].Health,Is.EqualTo(95));
        Assert.That(sim.Crew[0].Condition,Is.EqualTo(Condition.Active));
    }

    [Test]
    public void WeakerRivalPaysForProtectionFromStrongerRival()
    {
        var sim=Open(true);
        sim.Assign(5,Order.Move,-1,default);
        sim.Assign(6,Order.Move,-1,default);
        sim.Assign(0,Order.Takeover,1,default);
        sim.Advance(5);
        Assert.That(sim.Families[1].Turf,Is.Zero);
        sim.Advance(15);
        Assert.That(sim.AtPeace(1,2));
        Assert.That(sim.Families[2].Clean,Is.GreaterThan(300));
        Assert.That(sim.Assign(9,Order.Takeover,4,default),Is.False);
    }

    [Test]
    public void FullCharterKeepsCashTurfAndHealthConsistent()
    {
        var sim=Open(true);
        for(int t=0;t<600 && sim.Result==Outcome.Playing;t++)
        {
            sim.Advance(1);
            int total=0;
            foreach(var account in sim.Families)
            {
                Assert.That(account.Clean,Is.GreaterThanOrEqualTo(0));
                total+=account.Turf;
            }
            Assert.That(total,Is.EqualTo(4));
            foreach(var actor in sim.Crew)
                Assert.That(actor.Health,Is.InRange(0,95));
        }
        Assert.That(sim.Result,Is.Not.EqualTo(Outcome.Playing));
    }

    [Test]
    public void GroupPaysOnceAndMustHoldTurfToWin()
    {
        var sim=Open();
        sim.Ledger.Washed=550;
        for(int i=0;i<2;i++){
            sim.Crew[i].Stance=Stance.Aggressive;
            Assert.That(sim.Assign(i,Order.Takeover,1,default));
        }
        Assert.That(sim.Ledger.Clean,Is.EqualTo(235));
        Assert.That(sim.Ledger.Heat,Is.EqualTo(12));
        sim.Advance(1);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Playing));
        sim.Advance(1);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Established));
        Assert.That(sim.Families[1].Turf,Is.Zero);
        Assert.That(sim.Crew[0].Order,Is.EqualTo(Order.Operate));
        Assert.That(sim.Crew[1].Order,Is.EqualTo(Order.Guard));
    }

    [Test]
    public void TieWoundsAttackersAndRecoveryRestoresHealth()
    {
        var sim=Open();
        sim.Assign(0,Order.Takeover,1,default);
        sim.Assign(1,Order.Takeover,1,default);
        sim.Advance(2);
        Assert.That(sim.Crew[0].Condition,Is.EqualTo(Condition.Recovering));
        Assert.That(sim.Assign(0,Order.Guard,2,default),Is.False);
        sim.Advance(4);
        Assert.That(sim.Crew[0].Health,Is.EqualTo(95));
        Assert.That(sim.Crew[0].Condition,Is.EqualTo(Condition.Active));
    }

    [Test]
    public void CannotAttackPublicOwnOrUnaffordableSites()
    {
        var sim=Open();
        foreach(int s in new[]{-1,0,2,3,5,6})Assert.That(sim.Assign(0,Order.Takeover,s,default),Is.False);
        sim.Crew[0].Stance=Stance.HoldFire;
        Assert.That(sim.Assign(0,Order.Takeover,1,default),Is.False);
        sim.Ledger.Clean=64;
        Assert.That(sim.Assign(1,Order.Takeover,1,default),Is.False);
    }

    [Test]
    public void ReinforcementDoesNotRestartClockOrChargeTwice()
    {
        var sim=Open();
        sim.Assign(0,Order.Takeover,1,default);
        sim.Advance(1);
        Assert.That(sim.Assign(10,Order.Takeover,1,default),Is.False);
        sim.Crew[1].Stance=Stance.Aggressive;
        sim.Assign(1,Order.Takeover,1,default);
        sim.Advance(1);
        Assert.That(sim.Ledger.Clean,Is.EqualTo(235));
        Assert.That(sim.Buildings[1].Owner,Is.Zero);
        Assert.That(sim.Crew[5].Condition,Is.EqualTo(Condition.Recovering));
        Assert.That(sim.Crew[6].Condition,Is.EqualTo(Condition.Recovering));
    }

    [Test]
    public void WithdrawingAnAttackLeavesDefendersAndOwnershipIntact()
    {
        var sim=Open();
        sim.Assign(0,Order.Takeover,1,default);
        sim.Advance(1);
        sim.Assign(0,Order.Move,-1,default);
        sim.Advance(1);
        Assert.That(sim.Challenger[1],Is.EqualTo(-1));
        Assert.That(sim.Progress[1],Is.Zero);
        Assert.That(sim.Buildings[1].Owner,Is.EqualTo(1));
        Assert.That(sim.Crew[6].Order,Is.EqualTo(Order.Guard));
        Assert.That(sim.Ledger.Clean,Is.EqualTo(235));
    }

    [Test]
    public void RivalWithTerritoryAndLaunderedCashEndsCharter()
    {
        var sim=Open();
        sim.Families[2].Washed=550;
        sim.Advance(1);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Playing));
        sim.Families[2].Turf=3;
        sim.Advance(1);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Outmaneuvered));
        Assert.That(sim.Clock.Speed,Is.Zero);
    }

    [Test]
    public void RivalsCanTakeUnguardedShopsAndCollect()
    {
        var sim=Open();
        sim.Advance(19);
        Assert.That(sim.Challenger[2],Is.EqualTo(1));
        Assert.That(sim.Families[1].Heat,Is.Positive);
        sim.Advance(2);
        Assert.That(sim.Buildings[2].Owner,Is.EqualTo(1));
        Assert.That(sim.Families[1].Dirty,Is.Positive);
        sim.Advance(10);
        Assert.That(sim.Buildings[3].Owner,Is.EqualTo(2));
        Assert.That(sim.Ledger.Turf,Is.Zero);
    }
}
