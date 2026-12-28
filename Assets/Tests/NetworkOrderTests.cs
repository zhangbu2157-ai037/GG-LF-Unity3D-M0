using System.Collections.Generic;
using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public sealed class NetworkOrderTests
    {
        CampaignRun run;
        CanonicalSimulation s;
        CanonicalUnit amp;
        CanonicalUnit[] nodes;
        EdgePortal Port(CanonicalUnit unit) => s.Ports.Single(port=>port.Node==unit);

        CanonicalUnit Put(string id,int row,int col)
        {
            s.Slot(id).Cooldown=0;
            Assert.IsTrue(run.Issue(Order.Deploy,row,col,card:id),id+" "+s.LastError);
            return s.UnitAtCell(row,col);
        }

        void Prepare(string rules=CampaignRun.FrontierRules,bool directed=false)
        {
            var plan=new Deployment {site=0,serial=1,research=new[]{Workshop.MetalShop,Workshop.MetalTag}};
            run=CampaignRun.Start("chaos",false,42,plan);
            run.rules=rules;
            Assert.IsTrue(run.Restore("chaos",false));
            s=run.Sim;
            s.Energy=5000; s.PrepRemaining=500; s.PrionTimer=500;
            Put("space_accumulator",4,0);
            nodes=new CanonicalUnit[4];
            nodes[0]=Put("protocol_tower",0,1);
            Put("gravity_controller",2,0);
            amp=Put("curvature_amp",0,0);
            Assert.AreEqual(s.CurrentField ? 6 : 2,s.GateCapacity);
            run.Step();
            for(int r=1;r<=3;r++) nodes[r]=Put("protocol_tower",r,1);
            for(int r=0;r<4;r++)
            {
                var action=directed && r<2 ? r==0 ? Order.GateExit : Order.GateEntrance : Order.LinkGate;
                Assert.IsTrue(run.Issue(action,1+r/2,0,nodes[r].Id),s.LastError);
            }
            Assert.AreEqual(4,s.OpenGates);
            Assert.AreEqual(8,s.FieldLoad);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void CurvatureReallocatesCapacityWithoutChargingAnExtraTick(string rules)
        {
            Prepare(rules);
            double energy=s.Energy;
            int tick=run.ticks;
            Assert.IsTrue(run.Issue(Order.Curvature,col:16,id:amp.Id));
            Assert.AreEqual(.8,s.CurvatureReduction,.00001);
            Assert.AreEqual(1,s.EffectiveCooldown(Workshop.Card("observer")),.00001);
            Assert.AreEqual(s.CurrentField ? 2 : 6,s.GateCapacity);
            Assert.AreEqual(s.CurrentField ? 2 : 4,s.OpenGates);
            Assert.AreEqual(s.CurrentField ? 4 : 8,s.FieldLoad);
            Assert.AreEqual(energy,s.Energy);
            Assert.AreEqual(tick,run.ticks);
            Assert.IsNotNull(s.Other(Port(nodes[0])));
            Assert.AreEqual(s.CurrentField,s.Other(Port(nodes[2]))==null);
            run.Step();
            Assert.AreEqual(2,s.OpenGates);
            Assert.IsTrue(run.Issue(Order.Curvature,col:8,id:amp.Id));
            Assert.AreEqual(.4,s.CurvatureReduction,.00001);
            Assert.AreEqual(s.CurrentField ? 4 : 2,s.OpenGates);
            run.Step();
            Assert.AreEqual(4,s.OpenGates);
        }

        [Test]
        public void DisabledRouteRejectsSameTickPassageAndCanReopen()
        {
            Prepare();
            Put("ark_oil",1,4);
            var ally=Put("ark_infantry",2,2);
            Assert.IsTrue(run.Issue(Order.Curvature,col:16,id:amp.Id));
            Assert.IsFalse(run.Issue(Order.Transit,row:nodes[2].Id,id:ally.Id));
            Assert.AreSame(ally,s.UnitAtCell(2,2));
            Assert.IsTrue(run.Issue(Order.Curvature,col:8,id:amp.Id));
            Assert.IsTrue(run.Issue(Order.Transit,row:nodes[2].Id,id:ally.Id),s.LastError);
            Assert.AreSame(ally,s.UnitAtCell(3,2));
            Assert.AreEqual(1,s.StatCrossings);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void ReserveCannotBypassUniqueStructureLimitInNewGames(string rules)
        {
            Prepare(rules);
            Assert.IsTrue(run.Issue(Order.Recall,0,0));
            if (s.CurrentField) Assert.AreEqual(2,s.OpenGates);
            var other=Put("curvature_amp",3,4);
            int count=run.commands.Count;
            Assert.AreEqual(!s.CurrentField,run.Issue(Order.Redeploy,0,0,amp.Id));
            if (!s.CurrentField) { Assert.AreEqual(2,s.UnitCount(amp.CardId)); return; }
            Assert.AreEqual(1,s.UnitCount(amp.CardId));
            Assert.AreEqual(count,run.commands.Count);
            Assert.AreSame(amp,s.Bench.Single());
            Assert.AreSame(other,s.UnitAtCell(3,4));
            Assert.IsTrue(run.Issue(Order.Recall,3,4));
            Assert.IsTrue(run.Issue(Order.Redeploy,0,0,amp.Id));
            Assert.AreEqual(6,s.GateCapacity);
        }

        [TestCase(false,false)]
        [TestCase(false,true)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void ReturningPortKeepsAFreeNumberButDoesNotDisplaceAnotherRoute(bool directed,bool replace)
        {
            Prepare(directed:directed);
            var away=nodes[0];
            var previous=Port(away);
            Assert.IsTrue(run.Issue(Order.Recall,0,1));
            Assert.AreEqual(2,s.OpenGates);
            Assert.IsNull(s.Other(previous));
            Assert.IsNull(s.Other(Port(nodes[1])));
            CanonicalUnit assigned=away;
            if (replace)
            {
                assigned=Put("protocol_tower",0,3);
                Assert.IsTrue(run.Issue(directed ? Order.GateExit : Order.LinkGate,1,0,assigned.Id));
            }
            Assert.IsTrue(run.Issue(Order.Redeploy,0,1,away.Id),s.LastError);
            Assert.AreEqual(replace ? 0 : 1,away.Channel);
            Assert.AreEqual(directed ? GateFlow.Exit : GateFlow.Pair,away.Flow);
            Assert.AreEqual(2,s.Ports.Count(p=>p.Number==1));
            Assert.AreSame(Port(assigned),s.Other(Port(nodes[1])));
            Assert.AreEqual(4,s.OpenGates);
        }

        [Test]
        public void ReturningAnchorFacesAValidEdgeWithProjectionStateRefreshed()
        {
            Prepare();
            var mirror=Put("phase_anchor",2,4);
            Assert.IsTrue(run.Issue(Order.TurnEdge,col:1,id:mirror.Id));
            Assert.IsTrue(run.Issue(Order.Recall,2,4));
            Assert.IsNull(s.Anchor);
            Assert.IsEmpty(s.Mirrors);
            Assert.IsEmpty(s.Copies);
            Assert.IsTrue(run.Issue(Order.Redeploy,4,4,mirror.Id),s.LastError);
            Assert.AreSame(mirror,s.Anchor);
            Assert.IsTrue(s.Room(4,4,mirror.Facing));
            Assert.IsNotEmpty(s.Mirrors);
        }

        [Test]
        public void PoweredTagGrantsAtMostOneExtraGateEvenWithDoubleLocalLevel()
        {
            Prepare();
            Assert.IsTrue(run.Issue(Order.Curvature,col:16,id:amp.Id));
            s.Warehouse.Clear();
            for(int i=0;i<2;i++)
            {
                s.Warehouse.Add(Workshop.MetalTag);
                nodes[i].EmpActivationTimer=10;
                Assert.IsTrue(run.Issue(Order.Equip,i,1,card:Workshop.MetalTag));
                Assert.AreEqual(2,nodes[i].Level);
                Assert.AreEqual(3,s.GateCapacity);
            }
            Assert.IsTrue(run.Issue(Order.Unequip,0,1,card:Workshop.MetalTag));
            Assert.AreEqual(3,s.GateCapacity);
            Assert.IsTrue(run.Issue(Order.Unequip,1,1,card:Workshop.MetalTag));
            Assert.AreEqual(2,s.GateCapacity);
        }

        [TestCase(.09,0,false)]
        [TestCase(.101,0,true)]
        [TestCase(.199,0,true)]
        [TestCase(.2001,2,false)]
        [TestCase(.25,2,false)]
        [TestCase(.299,2,false)]
        [TestCase(.301,2,true)]
        [TestCase(4.99,2,true)]
        [TestCase(5,4,true)]
        [TestCase(10,4,true)]
        public void AnchorPreviewSpendsNothingAndMatchesThePowerLeftAfterGateAllocation(
            double remainder,int open,bool mirror)
        {
            Prepare();
            s.Energy=s.EffectiveCost(Workshop.Card("phase_anchor"))+remainder;
            double before=s.Energy;
            uint rng=s.RngState;
            var edges=new List<MirrorSegment>();
            for(int i=0;i<3;i++)
            {
                Assert.AreEqual(1,s.PreviewMirror(edges,2,2,false));
                Assert.AreEqual(mirror,edges.Count>0);
            }
            Assert.AreEqual(before,s.Energy);
            Assert.AreEqual(rng,s.RngState);
            Assert.AreEqual(4,s.OpenGates);
            Assert.IsEmpty(s.Mirrors);
            Assert.IsNotNull(s.Other(Port(nodes[2])));
            Put("phase_anchor",2,2);
            Assert.AreEqual(open,s.OpenGates);
            Assert.AreEqual(remainder,s.Energy,.000001);
            CollectionAssert.AreEqual(edges,s.Mirrors);
            Assert.AreEqual(open*2+(mirror ? 2 : 0),s.FieldLoad);
        }

        [Test]
        public void FullBenchRejectsOrderWithoutDiscardingAnyUnit()
        {
            Prepare();
            s.BenchCap=1;
            Assert.IsTrue(run.Issue(Order.Recall,0,0));
            Assert.IsFalse(run.Issue(Order.Recall,0,1));
            Assert.AreSame(amp,s.Bench.Single());
            Assert.AreSame(nodes[0],s.UnitAtCell(0,1));
            Assert.AreEqual(2,s.OpenGates);
        }

        [Test]
        public void SameTickChangesSurviveAnActualEndlessRestoreWithoutTimeAdvancing()
        {
            var tape=CampaignRun.Start("third",true,42,new Deployment());
            var sim=tape.Sim;
            void Place(string card,int row,int col)
            {
                while (!tape.Issue(Order.Deploy,row,col,card:card))
                {
                    Assert.IsTrue(tape.Active && tape.ticks<4000,card+" "+sim.LastError);
                    if (sim.Motes.Count>0) tape.Issue(Order.Collect,id:sim.Motes[0].Id);
                    tape.Step();
                }
            }
            Place("space_accumulator",0,0);
            Place("protocol_tower",1,1);
            Place("space_accumulator",4,0);
            Place("protocol_tower",4,1);
            Place("gravity_controller",2,1);
            Place("curvature_amp",2,0);
            var tower=sim.UnitAtCell(1,1);
            int at=tape.ticks, id=sim.UnitAtCell(2,0).Id;
            Assert.IsTrue(tape.Issue(Order.LinkGate,1,0,tower.Id));
            Assert.IsTrue(tape.Issue(Order.LinkGate,1,0,sim.UnitAtCell(4,1).Id));
            Assert.IsTrue(tape.Issue(Order.Curvature,col:16,id:id));
            Assert.IsTrue(tape.Issue(Order.Curvature,col:8,id:id));
            Assert.IsTrue(tape.Issue(Order.Recall,1,1));
            Assert.IsTrue(tape.Issue(Order.Redeploy,1,2,tower.Id));
            Assert.AreEqual(4,sim.GateCapacity);
            Assert.AreEqual(2,sim.OpenGates);
            Assert.IsTrue(tape.Restore("third",true));
            Assert.AreEqual(at,tape.ticks);
            Assert.AreEqual(sim.GateCapacity,tape.Sim.GateCapacity);
            Assert.AreEqual(sim.OpenGates,tape.Sim.OpenGates);
            Assert.AreEqual(sim.FieldLoad,tape.Sim.FieldLoad);
            Assert.AreEqual(sim.Energy,tape.Sim.Energy);
            Assert.AreEqual(sim.RngState,tape.Sim.RngState);
            Assert.AreEqual(tower.Id,tape.Sim.UnitAtCell(1,2).Id);
            Assert.AreEqual(tower.Hp,tape.Sim.UnitAtCell(1,2).Hp);
        }
    }
}
