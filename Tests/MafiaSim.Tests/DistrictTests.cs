using System;
using MafiaSim.Core;
using NUnit.Framework;

public class DistrictTests
{
    static DistrictSimulation Open(int target=500, int end=5000)
    {
        var rules = new Rules { Frequency=10,Cycle=10,WashPercent=80,HeatDecay=1,RaidHeat=40,
            ReportTicks=5,DispatchTicks=5,RaidTicks=5,SentenceTicks=80,BribeCost=10,BribeReduction=30,
            Bail=20,Goal=target,Deadline=end,TruckCapacity=3,TruckSpeed=8 };
        var sites = new [] {
            new BuildingArchetypeDef(Site.Warehouse,"Depot",new Point(0,-7),Goods.None,Goods.Provisions,50,0,9,0,0),
            new BuildingArchetypeDef(Site.Distillery,"Still",new Point(0,0),Goods.Grain,Goods.Liquor,20,0,3,0,0),
            new BuildingArchetypeDef(Site.Speakeasy,"Club",new Point(0,5),Goods.Liquor,Goods.None,20,130,0,9,0),
            new BuildingArchetypeDef(Site.Grocery,"Grocery",new Point(0,10),Goods.Provisions,Goods.None,20,80,0,0,50),
            new BuildingArchetypeDef(Site.Precinct,"Police",new Point(0,15),Goods.None,Goods.None,1,0,0,0,0)
        };
        var crew = new CharacterRecord[5];
        for (int i=0;i<crew.Length;i++) crew[i] = new CharacterRecord { Pace=9,Destination=-1 };
        return new DistrictSimulation(rules,sites,crew,200);
    }

    [TestCase(1)] [TestCase(2)] [TestCase(4)] [TestCase(8)]
    public void ClockScalesAndPausesEverySystem(int speed)
    {
        var sim=Open();
        sim.Clock.SetSpeed(speed);
        sim.Advance(4d/speed);
        Assert.That(sim.Clock.Ticks,Is.EqualTo(40));
        var location=sim.Trucks[0].Location.Z;
        sim.Clock.SetSpeed(0);
        sim.Assign(0,Order.Operate,3,default);
        sim.Advance(1000);
        Assert.That(sim.Clock.Ticks,Is.EqualTo(40));
        Assert.That(sim.Trucks[0].Location.Z,Is.EqualTo(location));
        Assert.That(sim.Crew[0].Location.Z,Is.Zero);
    }

    [Test]
    public void CollectionCannotDuplicateProceedsAndTradeCanWin()
    {
        var sim=Open(32);
        sim.Assign(0,Order.Operate,1,default);
        sim.Assign(1,Order.Operate,2,default);
        sim.Advance(5);
        var due=sim.Buildings[2].Till;
        Assert.That(due,Is.GreaterThan(0));
        sim.Assign(2,Order.Collect,2,default);
        sim.Assign(3,Order.Collect,2,default);
        sim.Advance(.9);
        Assert.That(sim.Ledger.Dirty,Is.EqualTo(due));
        sim.Assign(4,Order.Operate,3,default);
        sim.Advance(5);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Established));
        Assert.That(sim.Ledger.Washed,Is.EqualTo(40));
        Assert.That(sim.Ledger.Dirty,Is.EqualTo(due-50));
        Assert.That(sim.Clock.Speed,Is.Zero);
    }

    [Test]
    public void AttentionReducesLegalSales()
    {
        var safe=Open();var hot=Open();
        hot.Ledger.Heat=30;
        foreach(var sim in new[]{safe,hot}) { sim.Assign(1,Order.Operate,3,default);sim.Advance(5); }
        Assert.That(hot.Buildings[3].Till,Is.LessThan(safe.Buildings[3].Till));
    }

    [Test]
    public void WitnessReportCanBeStopped()
    {
        var sim=Open();
        sim.Ledger.Heat=60;sim.Advance(.1);
        Assert.That(sim.Ledger.Police,Is.EqualTo(Response.Witness));
        sim.Advance(.5);
        Assert.That(sim.Ledger.Police,Is.EqualTo(Response.Reported));
        Assert.That(sim.Bribe(),Is.True);
        Assert.That(sim.Ledger.Clean,Is.EqualTo(190));
        sim.Advance(4);
        Assert.That(sim.Ledger.Police,Is.EqualTo(Response.Quiet));
    }

    [Test]
    public void RaidBlocksOrdersUntilBail()
    {
        var sim=Open();
        sim.Assign(0,Order.Operate,2,default);
        sim.Ledger.Heat=60;
        sim.Advance(1.1);
        Assert.That(sim.Ledger.Police,Is.EqualTo(Response.Dispatched));
        sim.Advance(.5);
        Assert.That(sim.Assign(0,Order.Guard,1,default),Is.False);
        Assert.That(sim.PostBail(0),Is.True);
        Assert.That(sim.PostBail(0),Is.False);
        Assert.That(sim.Ledger.Clean,Is.EqualTo(180));
    }

    [Test]
    public void SustainedTradeHasBoundedStockAndNoTickAllocations()
    {
        var sim=Open(int.MaxValue,int.MaxValue);
        sim.Assign(0,Order.Operate,1,default);
        sim.Assign(1,Order.Operate,3,default);
        sim.Advance(20);
        long bytes=GC.GetAllocatedBytesForCurrentThread();
        sim.Advance(90*600);
        long difference=GC.GetAllocatedBytesForCurrentThread()-bytes;
        Assert.That(difference,Is.Zero);
        foreach(var b in sim.Buildings)
        {
            Assert.That(b.InputStock,Is.InRange(0,20));
            Assert.That(b.OutputStock,Is.InRange(0,50));
        }
        Assert.That(sim.Trucks[2].Trips,Is.GreaterThan(100));
        Assert.That(sim.Ledger.Dirty,Is.Zero);
    }

    [Test]
    public void ClocksMatchAfterMixedFrameTimes()
    {
        var a=Open();var b=Open();
        foreach(var sim in new[]{a,b})
        {
            sim.Assign(0,Order.Operate,1,default);
            sim.Assign(1,Order.Operate,3,default);
        }
        a.Clock.SetSpeed(8);
        for(int i=0;i<60;i++)a.Advance(1d/60);
        b.Advance(8);
        Assert.That(a.Clock.Ticks,Is.EqualTo(b.Clock.Ticks));
        Assert.That(a.Buildings,Is.EqualTo(b.Buildings));
        Assert.That(a.Trucks,Is.EqualTo(b.Trucks));
    }

    [Test]
    public void ReassignmentCancelsProductionAndARejectedOrderPreservesDuty()
    {
        var sim=Open();
        sim.Assign(0,Order.Operate,3,default);
        sim.Advance(6);
        Assert.That(sim.Buildings[3].Till,Is.Positive);
        Assert.That(sim.Assign(0,Order.Operate,4,default),Is.False);
        sim.Advance(1);
        Assert.That(sim.Buildings[3].Staff,Is.EqualTo(1));
        int due=sim.Buildings[3].Till;
        sim.Assign(0,Order.Move,-1,new Point(2,1));
        sim.Advance(10);
        Assert.That(sim.Buildings[3].Staff,Is.Zero);
        Assert.That(sim.Buildings[3].Till,Is.EqualTo(due));
    }

    [Test]
    public void GuardReducesExposureAndCustodyTimesOut()
    {
        var covered=Open();var alone=Open();
        covered.Assign(2,Order.Guard,2,default);
        foreach(var sim in new[]{covered,alone})
        {
            sim.Assign(1,Order.Operate,1,default);
            sim.Assign(0,Order.Operate,2,default);
            sim.Advance(6);
        }
        Assert.That(covered.Ledger.Heat,Is.LessThan(alone.Ledger.Heat));
        alone.Ledger.Heat=60;
        alone.Advance(2);
        Assert.That(alone.Crew[0].Condition,Is.EqualTo(Condition.Booked));
        alone.Advance(10);
        Assert.That(alone.Crew[0].Condition,Is.EqualTo(Condition.Active));
        Assert.That(alone.Buildings[2].Staff,Is.Zero);
    }

    [Test]
    public void RejectsInvalidTimeAndSpeed()
    {
        var sim=Open();
        Assert.Throws<ArgumentOutOfRangeException>(()=>sim.Clock.SetSpeed(3));
        Assert.Throws<ArgumentOutOfRangeException>(()=>sim.Advance(-1));
        Assert.Throws<ArgumentOutOfRangeException>(()=>sim.Advance(double.PositiveInfinity));
        Assert.That(sim.Clock.Ticks,Is.Zero);
    }

    [Test]
    public void DeadlineEndsAndRejectsLateOrders()
    {
        var sim=Open(20,30);
        sim.Advance(9);
        Assert.That(sim.Result,Is.EqualTo(Outcome.Deadline));
        Assert.That(sim.Assign(0,Order.Move,0,default),Is.False);
        Assert.That(sim.Clock.Ticks,Is.EqualTo(30));
    }
}
