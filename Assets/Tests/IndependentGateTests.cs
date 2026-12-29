using System;
using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public sealed class IndependentGateTests
    {
        CampaignRun run;
        CanonicalSimulation s;
        CanonicalUnit a,b,gravity,amplifier;

        void Start(string version=CampaignRun.FrontierRules)
        {
            run=CampaignRun.Start("chaos",true,42,new Deployment());
            run.rules=version;
            Assert.IsTrue(run.Restore("chaos",true));
            s=run.Sim;
            s.Energy=5000; s.PrepRemaining=500; s.PrionTimer=500;
            Put("space_accumulator",0,0);
        }

        CanonicalUnit Put(string card,int row,int col)
        {
            s.Slot(card).Cooldown=0;
            Assert.IsTrue(run.Issue(Order.Deploy,row,col,card:card),s.LastError);
            return s.UnitAtCell(row,col);
        }

        void Link(CanonicalUnit u,Order order,int channel,int edge) =>
            Assert.IsTrue(run.Issue(order,channel,edge,u.Id),s.LastError);

        void Step(int count=1)
        {
            for(int i=0;i<count;i++) run.Step();
        }

        void Setup(string version=CampaignRun.FrontierRules,int startTick=1,bool scatter=false,int primary=0)
        {
            Start(version);
            a=Put("protocol_tower",2,2);
            b=Put("protocol_tower",2,4);
            gravity=Put("gravity_controller",2,3);
            amplifier=Put("curvature_amp",0,1);
            if (scatter) s.ShockFields.Add(new ShockField { Row=2,Col=3,Radius=1,ExpiresAt=500 });
            Step(startTick);
            Assert.IsTrue(a.ObsSpace && b.ObsSpace);
            Link(a,Order.LinkGate,1,primary);
            Link(b,Order.LinkGate,1,0);
        }

        void FourEdges()
        {
            Setup();
            Link(a,Order.SideEntrance,2,1);
            Link(b,Order.SideExit,2,1);
            Link(a,Order.SideExit,4,2);
            Link(b,Order.SideEntrance,4,2);
            Link(a,Order.SidePair,3,3);
            Link(b,Order.SidePair,3,3);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        public void ExistingVersionsKeepOneOpeningAndRejectNewCommands(string rules)
        {
            Setup(rules);
            int n=run.commands.Count;
            foreach(var action in new[]{Order.SidePair,Order.SideEntrance,Order.SideExit,Order.TransitEdge,Order.MoveSideGate})
                Assert.IsFalse(run.Issue(action,2,1,a.Id));
            Assert.AreEqual(n,run.commands.Count);
            Assert.IsFalse(a.HasSideGates);
            Assert.AreEqual(2,s.Ports.Count);
            Assert.AreEqual(2,s.OpenGates);
        }

        [TestCase(-1,1)]
        [TestCase(9,1)]
        [TestCase(2,-1)]
        [TestCase(2,4)]
        [TestCase(2,0)]
        [TestCase(1,3)]
        [TestCase(0,2)]
        public void BadOrdersCannotChangeAnExistingOpening(int number,int edge)
        {
            Setup();
            int n=run.commands.Count;
            Assert.IsFalse(run.Issue(Order.SidePair,number,edge,a.Id));
            Assert.IsFalse(run.Issue(Order.SideEntrance,number,edge,a.Id));
            Assert.IsFalse(run.Issue(Order.SideExit,number,edge,a.Id));
            Assert.AreEqual(n,run.commands.Count);
            Assert.IsFalse(a.HasSideGates);
            Assert.AreEqual(1,a.Channel);
            Assert.AreEqual(2,s.OpenGates);
        }

        [Test]
        public void EachEdgeRetunesOnItsOwnAndCannotReplaceThePrimary()
        {
            Setup();
            double before=s.Energy;
            Link(a,Order.SideEntrance,2,1);
            Assert.IsFalse(run.Issue(Order.SidePair,3,1,a.Id));
            Link(a,Order.SideEntrance,2,3);
            Link(b,Order.SideExit,2,1);
            Assert.IsFalse(run.Issue(Order.SideExit,2,2,a.Id));
            Assert.IsFalse(run.Issue(Order.SidePair,2,2,b.Id));
            Assert.IsTrue(a.SideGate(1).Online && a.SideGate(3).Online);
            Assert.AreEqual(5,s.OpenGates);
            Assert.AreEqual(10,s.FieldLoad);
            Assert.AreEqual(before,s.Energy);
            Assert.AreSame(b.SideGate(1),s.Other(a.SideGate(3)));
            Assert.IsNull(s.Other(b.SideGate(1)));
            Step(41);
            Assert.IsFalse(run.Issue(Order.LinkGate,1,1,a.Id));
            Link(a,Order.SideEntrance,0,1);
            Assert.IsFalse(a.SideGate(1).Online);
            Assert.IsFalse(run.Issue(Order.LinkGate,1,1,a.Id));
            Assert.AreEqual(4,s.OpenGates);
            Assert.IsTrue(a.SideGate(3).Online);
            Step(41);
            Link(a,Order.LinkGate,1,1);
            Assert.IsNull(a.SideGate(1));
            Assert.AreEqual(4,s.OpenGates);
        }

        [Test]
        public void NumberOrderCapacityInterferenceAndLossOfSpaceAreReversible()
        {
            FourEdges();
            Assert.AreEqual(8,s.Ports.Count);
            Assert.AreEqual(6,s.OpenGates);
            Assert.AreEqual(12,s.FieldLoad);
            Assert.IsFalse(a.SideGate(2).Online);
            s.Cells[3,2].JamUntil=1;
            Step();
            Assert.IsFalse(a.SideGate(1).Online);
            Assert.IsFalse(b.SideGate(1).Online);
            Assert.IsTrue(b.SideGate(2).Online);
            Assert.AreEqual(6,s.OpenGates);
            Assert.IsTrue(run.Issue(Order.Curvature,col:16,id:amplifier.Id));
            Assert.AreEqual(2,s.OpenGates);
            s.Cells[3,2].JamUntil=0;
            Assert.IsTrue(run.Issue(Order.Curvature,col:0,id:amplifier.Id));
            Assert.IsTrue(a.SideGate(1).Online);
            Assert.IsTrue(run.Issue(Order.Recall,2,3));
            Assert.AreEqual(2,s.OpenGates);
            Assert.AreEqual(4,s.FieldLoad);
            Assert.IsFalse(a.ObsSpace);
            Assert.IsFalse(a.SideGate(1).Online);
            Assert.IsTrue(run.Issue(Order.Redeploy,2,3,gravity.Id));
            Assert.AreEqual(6,s.OpenGates);
            Assert.AreSame(b.SideGate(1),s.Other(a.SideGate(1)));
        }

        [TestCase(CampaignRun.ThirdFieldRules,false)]
        [TestCase(CampaignRun.FrontierRules,false)]
        [TestCase(CampaignRun.FrontierRules,true)]
        public void SideTurnKeepsDirectedLinkAndLocksOnlyTheTwoAffectedEdges(string version,bool scatter)
        {
            Setup(version,60,scatter);
            Link(a,Order.SideEntrance,2,1);
            Link(b,Order.SideExit,2,3);
            var original=a.SideGate(1);
            int delay=scatter ? 10 : 40;
            Step(delay-1);
            Assert.IsFalse(run.Issue(Order.MoveSideGate,1,2,a.Id));
            Step();
            int count=run.commands.Count;
            double before=s.Energy,main=a.RetuneAt;
            Assert.IsTrue(run.Issue(Order.MoveSideGate,1,2,a.Id),s.LastError);
            Assert.AreEqual(count+1,run.commands.Count);
            Assert.AreEqual(before,s.Energy);
            Assert.AreEqual(1,a.Channel);
            Assert.AreEqual(main,a.RetuneAt);
            Assert.AreEqual(0,a.SideGate(1).Number);
            Assert.IsFalse(a.SideGate(1).Online);
            Assert.AreSame(original,a.SideGate(2));
            Assert.AreEqual(CellEdge.West,original.Edge);
            Assert.AreEqual(2,original.Number);
            Assert.AreEqual(GateFlow.Entrance,original.Flow);
            Assert.AreSame(b.SideGate(3),s.Other(original));
            Assert.IsNull(s.Other(b.SideGate(3)));
            Assert.AreEqual(4,s.OpenGates);
            Assert.AreEqual(8,s.FieldLoad);
            Link(a,Order.SidePair,3,3);
            Step(delay-1);
            Assert.IsFalse(s.FreeEdge(a,1));
            Assert.IsFalse(run.Issue(Order.LinkGate,1,1,a.Id));
            Assert.IsFalse(run.Issue(Order.SideEntrance,0,2,a.Id));
            Step();
            Assert.IsTrue(run.Issue(Order.MoveSideGate,2,1,a.Id),s.LastError);
            Assert.AreSame(original,a.SideGate(1));
            Assert.AreEqual(CellEdge.South,original.Edge);
            Assert.AreEqual(0,a.SideGate(2).Number);
            Assert.AreEqual(CellEdge.West,a.SideGate(2).Edge);
            Assert.AreEqual(3,a.SideGate(3).Number);
        }

        [Test]
        public void InvalidSideTurnsNeverDetachAnExitOrOverwriteACoolingEdge()
        {
            Setup();
            Link(a,Order.SideExit,2,1);
            Link(b,Order.SideEntrance,2,1);
            Link(a,Order.SidePair,3,2);
            Link(a,Order.SidePair,4,3);
            Step(40);
            Link(a,Order.SidePair,0,3);
            int count=run.commands.Count;
            var exit=a.SideGate(1);
            double ready=exit.RetuneAt;
            foreach(int edge in new[]{-1,0,1,2,3,4})
                Assert.IsFalse(run.Issue(Order.MoveSideGate,1,edge,a.Id));
            Step(40);
            foreach(int source in new[]{-1,0,3,4})
                Assert.IsFalse(run.Issue(Order.MoveSideGate,source,3,a.Id));
            Assert.IsFalse(run.Issue(Order.MoveSideGate,1,3,gravity.Id));
            Assert.IsFalse(run.Issue(Order.MoveSideGate,1,3,-1));
            Assert.AreEqual(count,run.commands.Count);
            Assert.AreEqual(ready,exit.RetuneAt);
            Assert.AreEqual(3,a.SideGate(2).Number);
            Assert.AreSame(exit,s.Other(b.SideGate(1)));
            Assert.IsTrue(run.Issue(Order.MoveSideGate,1,3,a.Id),s.LastError);
            Assert.AreSame(a.SideGate(3),s.Other(b.SideGate(1)));
        }

        [Test]
        public void SideTurnRequiresSpaceAndAnInBoundsDestinationEvenForAnUnnumberedPrimary()
        {
            Setup();
            var top=Put("protocol_tower",0,3);
            Step();
            Link(top,Order.SidePair,8,1);
            Link(b,Order.SidePair,8,1);
            Step(40);
            Assert.AreEqual(0,top.Channel);
            Assert.IsFalse(run.Issue(Order.MoveSideGate,1,3,top.Id));
            Assert.IsTrue(run.Issue(Order.MoveSideGate,1,2,top.Id),s.LastError);
            Assert.AreSame(b.SideGate(1),s.Other(top.SideGate(2)));
            Assert.IsTrue(run.Issue(Order.Recall,gravity.Row,gravity.Col));
            Step(40);
            Assert.IsFalse(top.ObsSpace);
            Assert.IsFalse(run.Issue(Order.MoveSideGate,2,1,top.Id));
            Assert.AreEqual(8,top.SideGate(2).Number);
            Link(top,Order.SidePair,0,2);
            Assert.IsFalse(top.HasSideGates);
        }

        [TestCase(CampaignRun.ThirdFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void SideTurnAcrossCheckpointRestoresBothCooldownsAndCommandTail(string version)
        {
            Setup(version);
            Link(a,Order.SidePair,2,1);
            Link(b,Order.SidePair,2,3);
            Step(40);
            Assert.IsTrue(run.Issue(Order.MoveSideGate,1,2,a.Id));
            Assert.IsTrue(run.Issue(Order.EarlyStart));
            s.SpawnQueue.Clear();
            Step();
            Assert.Greater(run.checkpointTick,0);
            Assert.IsTrue(run.Restore("chaos",true));
            var node=run.Sim.UnitAtCell(2,2);
            Assert.AreEqual(0,node.SideGate(1).Number);
            Assert.AreEqual(node.SideGate(1).RetuneAt,node.SideGate(2).RetuneAt);
            Assert.IsFalse(run.Sim.FreeEdge(node,1));
            Assert.IsFalse(run.Issue(Order.MoveSideGate,2,3,node.Id));
            Step(40);
            Assert.IsTrue(run.Issue(Order.MoveSideGate,2,3,node.Id),run.Sim.LastError);
            var replay=run.Watch("chaos",true);
            while(!replay.Done) Assert.IsTrue(replay.Advance());
            Assert.IsTrue(run.Restore("chaos",true));
            foreach(var copy in new[]{replay.Battle.Sim,run.Sim})
            {
                var left=copy.UnitAtCell(2,2);
                Assert.AreSame(copy.UnitAtCell(2,4).SideGate(3),copy.Other(left.SideGate(3)));
                Assert.AreEqual(0,left.SideGate(2).Number);
                Assert.IsFalse(copy.FreeEdge(left,2));
            }
        }

        [Test]
        public void ARightSecondaryDoesNotInheritANonRightPrimaryNumberWhenSpaceEnds()
        {
            Setup();
            Step(41);
            Link(a,Order.LinkGate,1,3);
            Link(a,Order.SideEntrance,2,0);
            Link(b,Order.SideExit,2,1);
            var other=Put("protocol_tower",4,5);
            Link(other,Order.GateEntrance,2,0);
            Assert.IsTrue(run.Issue(Order.Recall,2,3));
            var actual=s.Ports.Single(x=>x.Node==a && x.Edge==CellEdge.East);
            Assert.AreEqual(2,actual.Number);
            Assert.IsFalse(s.Ports.Single(x=>x.Node==a && !x.Additional).Online);
            Assert.AreEqual(0,s.OpenGates);
            Assert.IsTrue(run.Issue(Order.Redeploy,2,3,gravity.Id));
            Assert.AreEqual(5,s.OpenGates);
            Assert.AreSame(b.SideGate(1),s.Other(actual));
        }

        [Test]
        public void ReturningNodeKeepsOtherNumbersWithoutDisplacingAReassignedExit()
        {
            FourEdges();
            Assert.IsTrue(run.Issue(Order.Recall,b.Row,b.Col));
            var replacement=Put("protocol_tower",0,5);
            Link(replacement,Order.GateExit,2,0);
            Assert.IsTrue(run.Issue(Order.Redeploy,2,4,b.Id));
            Assert.AreEqual(0,b.SideGate(1).Number);
            Assert.AreEqual(1,b.Channel);
            Assert.AreEqual(3,b.SideGate(3).Number);
            Assert.AreEqual(4,b.SideGate(2).Number);
            Assert.AreSame(replacement,s.Other(a.SideGate(1)).Node);
        }

        [TestCase(CampaignRun.FirstFieldRules,false)]
        [TestCase(CampaignRun.FirstFieldRules,true)]
        [TestCase(CampaignRun.SecondFieldRules,false)]
        [TestCase(CampaignRun.SecondFieldRules,true)]
        [TestCase(CampaignRun.FrontierRules,false)]
        [TestCase(CampaignRun.FrontierRules,true)]
        public void PrimaryAndSideRetuningUseThePlannersReadyTick(string version,bool scatter)
        {
            Setup(version,60,scatter);
            Assert.AreEqual(scatter,a.ObsScatter);
            if (s.CurrentField) Link(a,Order.SidePair,2,1);
            Step(scatter ? 9 : 39);
            Assert.IsFalse(run.Issue(Order.LinkGate,1,0,a.Id));
            Assert.IsFalse(s.CanAssignSide(a,1,0,GateFlow.Pair));
            Assert.Greater(s.SecondsUntil(a.RetuneAt),.0499);
            Step();
            Assert.AreEqual(s.CurrentField,s.SecondsUntil(a.RetuneAt)==0);
            Assert.AreEqual(s.CurrentField,run.Issue(Order.LinkGate,1,0,a.Id));
            if (!s.CurrentField)
            {
                Step();
                Link(a,Order.LinkGate,1,0);
                return;
            }
            Assert.IsTrue(s.CanAssignSide(a,1,0,GateFlow.Pair));
            Link(a,Order.SidePair,0,1);
            Step(scatter ? 9 : 39);
            Assert.IsFalse(s.FreeEdge(a,1));
            Step();
            Assert.IsTrue(s.FreeEdge(a,1));
            Link(a,Order.LinkGate,1,1);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void ReturnTripWaitsForTheFortiethTickInNewGames(string version)
        {
            Setup(version,60,primary:1);
            Put("ark_oil",4,0);
            var gun=Put("ark_infantry",3,1);
            Assert.IsTrue(run.Issue(Order.Transit,row:a.Id,id:gun.Id),s.LastError);
            Assert.AreEqual(5,gun.Col);
            Step(39);
            Assert.IsFalse(run.Issue(Order.Transit,row:b.Id,id:gun.Id));
            Step();
            Assert.AreEqual(s.CurrentField,s.SecondsUntil(gun.NextTransit)==0);
            Assert.AreEqual(s.CurrentField,run.Issue(Order.Transit,row:b.Id,id:gun.Id));
            if (!s.CurrentField)
            {
                Step();
                Assert.IsTrue(run.Issue(Order.Transit,row:b.Id,id:gun.Id),s.LastError);
            }
            Assert.AreEqual(2,s.StatCrossings);
            Assert.AreEqual(3,gun.Row);
            Assert.AreEqual(2,gun.Col);
        }

        [Test]
        public void TransitRecomputesBothNeighborhoodsAndTheMirrorBeforeTimeAdvances()
        {
            Setup(startTick:12);
            Link(a,Order.SidePair,2,1);
            Link(b,Order.SidePair,2,1);
            Put("ark_oil",4,0);
            var gun=Put("ark_infantry",3,1);
            var start=Put("ark_infantry",4,1);
            var target=Put("ark_infantry",4,4);
            foreach(var u in new[]{gun,start,target}) u.Parts.Add(Workshop.GeneTag);
            Put("phase_anchor",3,2);
            Step();
            Assert.AreEqual(1,start.SynergyLevel);
            Assert.AreEqual(0,target.SynergyLevel);
            Assert.AreEqual(1,s.Copies.Single(x=>x.Friend==gun).Col);
            int tick=run.ticks;
            double energy=s.Energy;
            Assert.IsTrue(run.Issue(Order.TransitEdge,a.Id,1,gun.Id),s.LastError);
            Assert.AreEqual(tick,run.ticks);
            Assert.AreEqual(energy,s.Energy);
            Assert.AreEqual(0,start.SynergyLevel);
            Assert.AreEqual(1,target.SynergyLevel);
            var copy=s.Copies.Single(x=>x.Friend==gun);
            Assert.AreEqual(4,copy.Row);
            Assert.AreEqual(4,copy.Col);
            Assert.IsTrue(s.ExitBlocked(gun,a.SideGate(1)));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FriendlyUsesChosenExitWithoutFallingBackWhenBlocked(bool blocked)
        {
            FourEdges();
            Put("ark_oil",4,0);
            var gun=Put("ark_infantry",3,1);
            if (blocked) Put("ark_infantry",3,4);
            Assert.IsFalse(run.Issue(Order.TransitEdge,a.Id,-1,gun.Id));
            Assert.IsFalse(run.Issue(Order.TransitEdge,a.Id,4,gun.Id));
            Assert.IsFalse(run.Issue(Order.TransitEdge,a.Id,2,gun.Id));
            Assert.AreEqual(!blocked,run.Issue(Order.TransitEdge,a.Id,1,gun.Id));
            Assert.AreEqual(3,gun.Row);
            Assert.AreEqual(blocked ? 1 : 4,gun.Col);
            Assert.AreEqual(blocked ? 0 : 1,s.StatCrossings);
            if (!blocked) Assert.IsFalse(run.Issue(Order.Transit,b.Id,id:gun.Id));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EndOfWaveSnapshotRestoresNumberModeRetuneAndSeat(bool benched)
        {
            FourEdges();
            if (benched) Assert.IsTrue(run.Issue(Order.Recall,b.Row,b.Col));
            Assert.IsTrue(run.Issue(Order.EarlyStart));
            s.SpawnQueue.Clear();
            Step();
            Assert.Greater(run.checkpointTick,0);
            Assert.AreEqual(7,BitConverter.ToInt32(Convert.FromBase64String(run.checkpoint),0));
            Assert.IsTrue(run.Restore("chaos",true));
            s=run.Sim;
            var left=s.UnitAtCell(2,2);
            var right=benched ? s.Bench.Single() : s.UnitAtCell(2,4);
            Assert.AreEqual(b.SideGate(1).RetuneAt,right.SideGate(1).RetuneAt);
            Assert.AreEqual(GateFlow.Exit,right.SideGate(1).Flow);
            Assert.AreEqual(GateFlow.Pair,right.SideGate(3).Flow);
            Assert.AreEqual(4,right.SideGate(2).Number);
            Assert.IsFalse(run.Issue(Order.SidePair,0,1,left.Id));
            if (benched)
            {
                Assert.AreEqual(0,s.OpenGates);
                Assert.IsTrue(run.Issue(Order.Redeploy,2,4,right.Id));
            }
            Assert.AreSame(right.SideGate(1),s.Other(left.SideGate(1)));
            Assert.AreEqual(6,s.OpenGates);
            var replay=run.Watch("chaos",true);
            Assert.IsTrue(replay.Done && !replay.Diverged);
            Assert.AreEqual(6,replay.Battle.Sim.OpenGates);
            Assert.IsTrue(run.Restore("chaos",true));
            Assert.AreEqual(6,run.Sim.OpenGates);
            run.rules=CampaignRun.SecondFieldRules;
            Assert.IsFalse(run.Restore("chaos",true));
        }

        void SecondaryEntrance()
        {
            Start();
            s.ObserverActivationFields.Add(new ObserverActivationField { Row=2,Col=3,ExpiresAt=500 });
            a=Put("protocol_tower",1,4);
            b=Put("protocol_tower",3,1);
            Step();
            Link(a,Order.LinkGate,7,3);
            Link(b,Order.LinkGate,1,0);
            Link(a,Order.SidePair,1,0);
        }

        [Test]
        public void ChargeAndItsForecastUseTheApproachedOpening()
        {
            SecondaryEntrance();
            var e=s.SpawnVariant("capacitor",Strain.Space,1,5.4);
            Step(18);
            Assert.IsTrue(s.PredictBlast(e,out var forecast));
            Assert.AreEqual(1,forecast.Channel);
            Assert.AreEqual(3,forecast.Row);
            Assert.AreEqual(2,forecast.Col);
            for(int i=0;i<42 && !e.Transited;i++) Step();
            Assert.IsTrue(e.Detonated && e.Transited);
            Assert.AreEqual(forecast.Col,e.ColF);
            Assert.AreEqual(forecast.Row,e.Row);
            Assert.AreEqual(300,a.Hp);
            Assert.AreEqual(165,b.Hp);
        }

        [Test]
        public void SpitAndTetherUseTheActualSecondEdge()
        {
            SecondaryEntrance();
            Step(24);
            var vine=s.SpawnVariant("parasite",Strain.Space,1,4.9);
            var spit=s.SpawnVariant("acid_spitter",Strain.Space,1,4.9);
            spit.Speed=spit.AttackCooldown=0;
            BattleCue shot=default;
            s.Presented+=x=>{if(x.Type==BattleCueType.Acid) shot=x;};
            Step();
            Assert.IsTrue(shot.ThroughGate);
            Assert.AreEqual(1.5,shot.AimX);
            Assert.AreEqual(1,shot.AimZ);
            Assert.AreEqual(-1.5,shot.ExitX);
            Assert.AreEqual(-1,shot.ExitZ);
            Assert.AreEqual(b.Id,vine.Captive);
            Link(a,Order.SidePair,0,0);
            Step(2);
            Assert.AreEqual(0,vine.Captive);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RealCommandsReplayExactlyOnEitherSideOfTheFirstCheckpoint(bool pastBoundary)
        {
            var tape=CampaignRun.Start("third",true,42,new Deployment());
            var battle=tape.Sim;
            void Place(string card,int row,int col)
            {
                while (!tape.Issue(Order.Deploy,row,col,card:card))
                {
                    Assert.IsTrue(tape.Active && tape.ticks<4000,card+" "+battle.LastError);
                    if (battle.Motes.Count>0) tape.Issue(Order.Collect,id:battle.Motes[0].Id);
                    tape.Step();
                }
            }
            Place("space_accumulator",0,0);
            Place("protocol_tower",1,1);
            Place("space_accumulator",4,0);
            Place("protocol_tower",4,1);
            Place("gravity_controller",2,1);
            if (pastBoundary) Place("curvature_amp",2,0);
            int left=battle.UnitAtCell(1,1).Id,right=battle.UnitAtCell(4,1).Id;
            Assert.AreEqual(pastBoundary,tape.checkpointTick>0);
            Assert.IsTrue(tape.Issue(Order.LinkGate,1,0,left));
            Assert.IsTrue(tape.Issue(Order.LinkGate,1,0,right));
            Assert.IsTrue(tape.Issue(Order.SideEntrance,2,1,left),battle.LastError);
            Assert.IsTrue(tape.Issue(Order.SideExit,2,3,right),battle.LastError);
            int active=pastBoundary ? 4 : 2;
            Assert.AreEqual(active,battle.OpenGates);
            var cursor=tape.Watch("third",true);
            while(!cursor.Done) Assert.IsTrue(cursor.Advance());
            Assert.AreEqual(active,cursor.Battle.Sim.OpenGates);
            Assert.IsTrue(tape.Restore("third",true));
            Assert.AreEqual(battle.RngState,tape.Sim.RngState);
            Assert.AreEqual(battle.Energy,tape.Sim.Energy);
            Assert.AreEqual(active*2,tape.Sim.FieldLoad);
            var entrance=tape.Sim.UnitAtCell(1,1).SideGate(1);
            var exit=tape.Sim.UnitAtCell(4,1).SideGate(3);
            Assert.AreEqual(GateFlow.Entrance,entrance.Flow);
            Assert.AreEqual(2,entrance.Number);
            Assert.AreEqual(GateFlow.Exit,exit.Flow);
            Assert.AreSame(pastBoundary ? exit : null,tape.Sim.Other(entrance));
            for(int i=0;i<40;i++) tape.Step();
            Assert.AreEqual(pastBoundary,tape.checkpointTick>0);
            Assert.IsTrue(tape.Issue(Order.MoveSideGate,1,2,left),tape.Sim.LastError);
            var moved=tape.Watch("third",true);
            while(!moved.Done) Assert.IsTrue(moved.Advance());
            Assert.AreEqual(2,moved.Battle.Sim.UnitAtCell(1,1).SideGate(2).Number);
            Assert.IsTrue(tape.Restore("third",true));
            Assert.AreEqual(0,tape.Sim.UnitAtCell(1,1).SideGate(1).Number);
            Assert.AreEqual(moved.Battle.Sim.Energy,tape.Sim.Energy);
            Assert.AreEqual(moved.Battle.Sim.FieldLoad,tape.Sim.FieldLoad);
        }
    }
}
