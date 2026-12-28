using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public class MissionTests
    {
        static CampaignRun Run(Mission type)
        {
            int index=System.Array.FindIndex(Site.All,x=>x.Mission==type);
            return CampaignRun.Start("chaos",false,88,new Deployment{site=index,serial=1});
        }
        [Test]
        public void WaterwayHardwareStartsUnpairedAndSurvivesReplay()
        {
            var b=Run(Mission.Gates); var s=b.Sim;
            Assert.AreEqual(2,s.Ports.Count);
            Assert.AreEqual(0,s.OpenGates); Assert.IsTrue(s.Ports.All(p=>p.Number==0));
            foreach(var p in s.Ports.ToArray()) Assert.IsTrue(b.Issue(Order.LinkGate,1,0,p.Node.Id));
            Assert.AreEqual(2,s.OpenGates); Assert.AreEqual(4,s.FieldLoad);
            b.Step();
            var watch=b.Watch("chaos",false); while (!watch.Done) Assert.IsTrue(watch.Advance());
            Assert.AreEqual(s.Energy,watch.Battle.Sim.Energy);
            Assert.AreEqual(s.OpenGates,watch.Battle.Sim.OpenGates);
            var e=s.SpawnVariant("crawler",Strain.Base,0,6.52);
            b.Step();
            Assert.IsTrue(e.Transited); Assert.AreEqual(4,e.Row);
            Assert.AreEqual(1,s.StatCrossings);
            StringAssert.Contains("穿门 1 次",s.MissionProgress());
        }

        [Test]
        public void OneWayHardwareReplaysTheExactDirection()
        {
            var b=Run(Mission.Gates); var s=b.Sim;
            var left=s.Ports[0]; var right=s.Ports[1];
            Assert.IsTrue(b.Issue(Order.GateEntrance,4,0,left.Node.Id));
            Assert.IsFalse(b.Issue(Order.LinkGate,4,0,right.Node.Id));
            Assert.IsTrue(b.Issue(Order.GateExit,4,0,right.Node.Id));
            for (int i=0;i<25;i++) b.Step();
            var watch=b.Watch("chaos",false); Assert.IsNotNull(watch);
            while(!watch.Done) Assert.IsTrue(watch.Advance());
            var sim=watch.Battle.Sim;
            Assert.AreEqual(2,sim.OpenGates);
            Assert.AreEqual(4,sim.Ports[1].Number);
            Assert.AreEqual(GateFlow.Entrance,sim.Ports[0].Node.Flow);
            Assert.AreEqual(GateFlow.Exit,sim.Ports[1].Node.Flow);
            Assert.AreSame(sim.Ports[1],sim.Other(sim.Ports[0]));
            Assert.IsNull(sim.Other(sim.Ports[1]));
            Assert.AreEqual(s.Energy,sim.Energy);
            Assert.AreEqual(s.RngState,sim.RngState);
        }

        [Test]
        public void AnActualDefeatLeavesATraceInTheNextReplayedSortie()
        {
            var ledger=new ResearchLedger{outside=true};
            var b=CampaignRun.Start("chaos",false,43,ledger.Prepare(0));
            var s=b.Sim;
            Assert.IsTrue(b.Issue(Order.Deploy,2,0,card:"sym_amp"));
            Assert.IsTrue(b.Issue(Order.Deploy,2,1,card:"sprout"));
            string gene=s.Warehouse.First(x=>Workshop.Side(x)=="G");
            Assert.IsTrue(b.Issue(Order.Equip,2,1,card:gene));
            for(int i=0;i<30000 && b.Active;i++)
            {
                if (s.Phase==SimPhase.Prep) b.Issue(Order.EarlyStart);
                b.Step();
            }
            Assert.AreEqual(SimPhase.Lost,s.Phase);
            Assert.IsTrue(ledger.Settle(b.deployment,s.Cargo,Extraction.Retreat,false,true,s.PrionTotal,s.TraceCard,s.TraceParts,s.TraceHand));
            Assert.AreEqual(0,ledger.matter);
            var second=CampaignRun.Start("chaos",false,44,ledger.Prepare(0));
            Assert.Greater(second.deployment.pressure,b.deployment.pressure);
            var mark=second.Sim.Corpses.Single(c=>c.Trace);
            Assert.AreEqual("sprout",mark.Card);
            Assert.AreEqual(-1,mark.Hand);
            for(int i=0;i<10;i++) second.Step();
            var tape=second.Watch("chaos",false);
            while(!tape.Done) Assert.IsTrue(tape.Advance());
            Assert.AreEqual(mark.Life,tape.Battle.Sim.Corpses.Single(c=>c.Trace).Life);
            Assert.AreEqual(1,ledger.sites[0].failures);
        }

        [Test]
        public void SpatialMimicCannotSwapOutsideTheLastLane()
        {
            // Seed 109 on Heart produced a source at row 0.10057 reflected along row 2.5 to 4.89943.
            // On a 5-row field that would resolve to a non-existent sixth lane.
            var b=Run(Mission.Heart); var s=b.Sim;
            s.Mirrors.Add(new MirrorSegment(2.5,7.5,2.5,5,3));
            Assert.IsFalse(s.Projection(.10057,7.4935,out _,out _));
            Assert.IsFalse(s.Projection(.5,7,out _,out _));
            Assert.IsTrue(s.Projection(.501,7,out double r,out _));
            Assert.AreEqual(4,(int)System.Math.Floor(r+.5));
            s.Mirrors.Clear();
            s.Mirrors.Add(new MirrorSegment(0,4.5,4,4.5,5));
            Assert.IsFalse(s.Projection(2,.1,out _,out _));
            Assert.IsTrue(s.Projection(2,.51,out _,out _));
        }

        [Test]
        public void LakeUsesOneImagePerBodyOnTheSameMiddleLane()
        {
            var b=Run(Mission.Twins); var s=b.Sim;
            Assert.AreEqual(6,s.Mirrors.Count);
            var a=s.SpawnVariant("crawler",Strain.Base,1,6);
            var d=s.SpawnVariant("crawler",Strain.Base,3,6);
            b.Step(); Assert.AreEqual(2,s.Copies.Count);
            Assert.AreEqual(2,s.ImageOf(a.Id).Lane);
            Assert.AreEqual(2,s.ImageOf(d.Id).Lane);
            a.Hp=0; b.Step();
            Assert.IsNull(s.ImageOf(a.Id)); Assert.IsTrue(s.ImageOf(d.Id).Alive);
            Assert.AreEqual(0,Run(Mission.Survey).Sim.Mirrors.Count);
        }

        [Test]
        public void NarrowFrontUsesTheShownSlopeAndShootsAlongTheActualRay()
        {
            var b=Run(Mission.Cone); var s=b.Sim;
            s.Energy=5000;
            Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"ark_oil"));
            Assert.IsTrue(b.Issue(Order.Deploy,2,0,card:"ark_accel"));
            Assert.IsTrue(b.Issue(Order.Deploy,1,1,card:"ark_sniper"));
            var u=s.UnitAtCell(1,1);
            u.Cooldown=0;
            var preview=s.SniperPreview(u.Row,u.Col);
            Assert.IsTrue(preview.Any(p=>p[0]==2 && p[1]==4));
            Assert.IsFalse(preview.Any(p=>p[0]==2 && p[1]==3));
            Assert.IsFalse(preview.Any(p=>p[0]==2 && p[1]==7));
            Assert.IsEmpty(Run(Mission.Survey).Sim.SniperPreview(1,1));
            var off=s.SpawnVariant("crawler",Strain.Base,0,3);
            var on=s.SpawnVariant("gearhost",Strain.Base,2,5);
            off.Speed=on.Speed=0;
            for(int i=0;i<20;i++) b.Step();
            Assert.AreEqual(off.MaxHp,off.Hp);
            Assert.Less(on.Hp,on.MaxHp);
            Assert.AreEqual(1,s.StatDiagonalHits);
            s.Warehouse.Add("nerve");
            Assert.AreEqual(100,s.Forecast(u,"nerve").Stability);
        }

        [Test]
        public void FlippingSniperHandSwapsTheTwoShouldersOfTheCone()
        {
            foreach(int hand in new[]{-1,1})
            {
                var b=Run(Mission.Cone); var s=b.Sim;
                s.Energy=5000;
                Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"ark_oil"));
                Assert.IsTrue(b.Issue(Order.Deploy,3,0,card:"ark_accel"));
                Assert.IsTrue(b.Issue(Order.Deploy,2,1,card:"ark_sniper"));
                var gun=s.UnitAtCell(2,1);
                s.Warehouse.Add("nerve");
                Assert.IsTrue(b.Issue(Order.Equip,2,1,card:"nerve"));
                gun.Flipped=hand>0; gun.Cooldown=0;
                Assert.AreEqual(hand,gun.Hand);
                var tiles=s.SniperPreview(gun);
                Assert.IsTrue(tiles.Any(x=>x[0]==2+hand && x[1]==3));
                Assert.IsFalse(tiles.Any(x=>x[0]==2-hand && x[1]==3));
                Assert.IsTrue(tiles.Any(x=>x[0]==2 && x[1]==3));
                var top=s.SpawnVariant("crawler",Strain.Base,1,3);
                var bottom=s.SpawnVariant("crawler",Strain.Base,3,3);
                top.Speed=bottom.Speed=0;
                for (int i=0;i<18;i++) b.Step();
                Assert.AreEqual(hand<0,top.Hp<top.MaxHp);
                Assert.AreEqual(hand>0,bottom.Hp<bottom.MaxHp);
            }
        }

        [Test]
        public void InoculationAddsCapacityOnEarnedEvenWavesIncludingAFullHold()
        {
            var ledger=new ResearchLedger{outside=true,matter=3};
            Assert.IsTrue(ledger.Learn("culture"));
            var plan=ledger.Prepare(0,1);
            var b=CampaignRun.Start("chaos",false,46,plan);
            var s=b.Sim;
            Assert.AreEqual(9,plan.Capacity);
            Assert.AreEqual(8,s.CargoCapacity);
            s.Cargo.material=8;
            for(int wave=1;wave<=3;wave++)
            {
                Assert.IsTrue(b.Issue(Order.EarlyStart));
                s.SpawnQueue.Clear();
                s.Enemies.Clear();
                b.Step();
                Assert.AreEqual(wave,s.ClearedWave);
                Assert.AreEqual(8+wave/2,s.CargoCapacity);
                Assert.AreEqual(s.CargoCapacity,s.Cargo.material);
            }
            Assert.AreEqual(SimPhase.Won,s.Phase);
            Assert.IsTrue(ledger.Settle(plan,s.Cargo,Extraction.Clean,true,false,0,null,null,0));
            Assert.AreEqual(9,ledger.matter);
            foreach(var site in Site.All)
            {
                Assert.AreEqual(site.Cap,site.Capacity(-1));
                Assert.AreEqual(site.Cap,site.Capacity(0));
                Assert.AreEqual(site.Cap+site.Waves/2,site.Capacity(1,999));
            }
        }

        [Test]
        public void WithdrawalForecastMatchesTheActualGrantAndNeverExceedsNodeCapacity()
        {
            foreach(var choice in new[]{Extraction.Return,Extraction.Clean,Extraction.Cultivate,Extraction.Retreat})
            foreach(int count in new[]{0,6,7,8})
            foreach(bool pack in new[]{true,false})
            {
                var ledger=new ResearchLedger {outside=true,matter=4};
                if (pack) ledger.Learn("pack");
                var plan=ledger.Prepare(0);
                if (!pack) ledger.Learn("pack"); // Does not change the active departure.
                var goods=new ExpeditionCargo { material=count };
                goods.Item("sprout").Add(1,3);
                var preview=new ExtractionPreview(plan,goods,choice,7);
                Assert.IsTrue(ledger.Settle(plan,goods,choice,choice!=Extraction.Retreat,false,7,null,null,0));
                Assert.AreEqual(ledger.matter,preview.Matter);
                Assert.AreEqual(ledger.sites[0].residue,preview.Residue);
                Assert.AreEqual(ledger.book.Sum(x=>x.left+x.right),preview.Samples);
                Assert.LessOrEqual(preview.Matter,8);
                if (choice==Extraction.Cultivate) Assert.AreEqual(System.Math.Min(8,count+3),preview.Matter);
                if (choice==Extraction.Retreat) Assert.AreEqual(pack ? 1 : 0,preview.Samples);
            }
        }

        [TestCase(false,false)]
        [TestCase(false,true)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void TheChosenLoadRespectsTheDepartureAndKeepsLossConsequences(bool lost,bool expand)
        {
            var ledger=new ResearchLedger{outside=true,matter=4};
            if (expand) Assert.IsTrue(ledger.Learn("pack"));
            var plan=ledger.Prepare(0);
            if (!expand) Assert.IsTrue(ledger.Learn("pack"));
            var goods=new ExpeditionCargo{material=7};
            goods.Item("sprout").Add(-1,4);
            goods.Item("ark_oil").Add(-1);
            goods.Item("ark_oil").Add(1,2);
            var load=expand ? new RetreatLoad(5,"ark_oil",1) : new RetreatLoad(1);
            var preview=new ExtractionPreview(plan,goods,Extraction.Retreat,9,lost,load);
            Assert.AreEqual(expand ? 6 : 2,RetreatLoad.Capacity(plan));
            Assert.AreEqual(expand ? 5 : 1,preview.Matter);
            Assert.AreEqual(expand ? 1 : 0,preview.Samples);
            Assert.AreEqual(lost ? 17 : 9,preview.Residue);
            bool Commit() => ledger.Settle(plan,goods,Extraction.Retreat,false,lost,9,"sprout","nerve",-1,load);
            Assert.IsTrue(Commit());
            Assert.IsFalse(Commit());
            Assert.AreEqual(load.Matter,ledger.matter);
            Assert.AreEqual(lost ? 1 : 0,ledger.sites[0].failures);
            Assert.AreEqual(preview.Residue,ledger.sites[0].residue);
            Assert.AreEqual(0,ledger.sites[0].clears);
            Assert.AreEqual(7,goods.SampleCount);
            if (expand)
            {
                var item=ledger.book.Single();
                Assert.AreEqual("ark_oil",item.card);
                Assert.AreEqual(1,item.right);
                Assert.AreEqual(0,item.left);
                StringAssert.Contains("右旋",ledger.memory);
            }
            else Assert.IsEmpty(ledger.book);
        }

        [Test]
        public void InvalidWithdrawalCannotMintLootOrConsumeTheChoice()
        {
            var ledger=new ResearchLedger{outside=true,matter=4};
            var plan=ledger.Prepare(0);
            Assert.IsTrue(ledger.Learn("pack"));
            var goods=new ExpeditionCargo{material=3};
            goods.Item("sprout").Add(1);
            foreach(var invalid in new[]{new RetreatLoad(-1),new RetreatLoad(3),new RetreatLoad(1,"sprout",1),
                new RetreatLoad(0,"sprout",0),new RetreatLoad(0,"sprout",2)})
                Assert.IsFalse(ledger.Settle(plan,goods,Extraction.Retreat,false,true,4,null,null,0,invalid));
            Assert.IsFalse(ledger.Settle(plan,goods,Extraction.Return,true,false,4,null,null,0,new RetreatLoad(1)));
            Assert.AreEqual(0,ledger.sites[0].failures);
            Assert.AreEqual(0,ledger.matter);
            Assert.IsEmpty(ledger.book);
            Assert.IsTrue(ledger.Settle(plan,goods,Extraction.Retreat,false,true,4,null,null,0,new RetreatLoad(0)));
            Assert.AreEqual(1,ledger.sites[0].failures);
            Assert.AreEqual(0,ledger.matter);
            Assert.IsEmpty(ledger.book);
        }

        [Test]
        public void ExpandedSlotOnlyAcceptsTheExactSpecimenInTheHold()
        {
            var ledger=new ResearchLedger{outside=true,matter=4};
            Assert.IsTrue(ledger.Learn("pack"));
            var plan=ledger.Prepare(0);
            var goods=new ExpeditionCargo{material=1};
            goods.Item("observer").Add(-1);
            foreach(var load in new[]{new RetreatLoad(2),new RetreatLoad(0,"observer",1),
                new RetreatLoad(0,"missing",-1),new RetreatLoad(0,"sprout",-1)})
                Assert.IsFalse(ledger.Settle(plan,goods,Extraction.Retreat,false,true,4,null,null,0,load));
            Assert.IsTrue(ledger.Settle(plan,goods,Extraction.Retreat,false,true,4,null,null,0,new RetreatLoad(0,"observer",-1)));
            Assert.AreEqual(0,ledger.matter);
            Assert.AreEqual(1,ledger.book.Single().left);
        }

        [Test]
        public void FarmNeedsFourTilesAndStopsAtItsSharedCap()
        {
            var b=Run(Mission.Farming); var s=b.Sim;
            s.PrionTimer=500;
            for(int c=0;c<3;c++) s.Cells[1,c].Prion=true;
            s.PrionTotal=3; s.NextHarvest=0;
            b.Step(); Assert.AreEqual(0,s.Cargo.harvested);
            s.Cells[1,3].Prion=true; s.PrionTotal++; s.NextHarvest=0;
            b.Step(); Assert.AreEqual(1,s.Cargo.harvested);
            s.Cargo.material=s.Plan.Site.Cap; s.NextHarvest=0;
            b.Step(); Assert.AreEqual(1,s.Cargo.harvested);
        }
    }
}
