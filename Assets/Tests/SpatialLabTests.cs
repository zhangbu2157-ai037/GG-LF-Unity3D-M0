using System;
using System.IO;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;
using NUnit.Framework;
using UnityEngine;
using Order = GeneGearSim.Canonical.CampaignRun.Action;
using Object = UnityEngine.Object;

namespace GeneGearTests
{
    public class SpatialLabTests
    {
        static CampaignRun NewRun(uint seed=42) => new CampaignRun("third",false,seed,true);

        // Skip earlier encounters only for isolated mechanics. Full matches below use command input exclusively.
        static CampaignRun Encounter(int wave)
        {
            var run = NewRun();
            for (int i=1;i<wave;i++)
            {
                Assert.IsTrue(run.Issue(Order.EarlyStart));
                run.Sim.SpawnQueue.Clear();
                run.Step();
            }
            Assert.IsTrue(run.Issue(Order.EarlyStart));
            run.Sim.SpawnTimer = 120;
            return run;
        }

        static bool Set(CampaignRun run,LabCircuit circuit,bool enabled) =>
            run.Issue(Order.SetCircuit,(int)circuit,enabled ? 1 : 0);

        static bool Gate(CampaignRun run,int end,CellEdge edge,int number=1) =>
            run.Issue(Order.ConfigureGate,end,(int)edge,number);

        [Test]
        public void LabIsIndependentOfEveryStandardOpeningAndEndlessMode()
        {
            var r=NewRun();
            Assert.AreEqual(CampaignRun.LabRules,r.rules);
            Assert.AreEqual((5,9,3),(r.Sim.Rows,r.Sim.Cols,r.Sim.TotalWaves));
            Assert.AreEqual(6,r.Sim.Cards.Count);
            Assert.IsFalse(r.Restore("third",false));
            Assert.Throws<ArgumentException>(() => new CampaignRun("third",true,42,true));
            Assert.Throws<ArgumentException>(() => new CampaignRun("plant",false,42,true));
            foreach (string faction in new[]{"plant","human","third","chaos"})
                foreach (bool endless in new[]{false,true})
                {
                    var other=new CampaignRun(faction,endless,42);
                    Assert.IsNull(other.Sim.Lab);
                    Assert.IsFalse(other.Restore(faction,endless,true));
                    Assert.IsFalse(Gate(other,0,CellEdge.West));
                    Assert.IsFalse(Set(other,LabCircuit.Gravity,true));
                    Assert.AreEqual(0,other.commands.Count);
                    if (!endless) Assert.AreEqual(6,other.Sim.TotalWaves);
                }
        }

        [Test]
        public void PreparationDoesNotFarmEnergyOrAdvanceCombat()
        {
            var r=NewRun();
            var s=r.Sim;
            Assert.IsFalse(s.Lab.NeedsStep);
            Assert.IsTrue(r.Issue(Order.Deploy,2,0,card:"observer"));
            Assert.IsTrue(s.Lab.NeedsStep);
            double energy=s.Energy;
            for (int i=0;i<500;i++) r.Step();
            Assert.IsFalse(s.Lab.NeedsStep);
            Assert.AreEqual(energy,s.Energy);
            Assert.AreEqual(0,s.Time);
            Assert.AreEqual(SimPhase.Prep,s.Phase);
            Assert.AreEqual(0,s.Lab.Wave.EnergySpent);
            Assert.AreEqual(0,s.Motes.Count);
            Assert.IsTrue(r.Issue(Order.EarlyStart));
            Assert.AreEqual(energy,s.Energy);
            for (int i=0;i<10;i++) r.Step();
            Assert.AreEqual(2,s.Lab.Wave.GateEnergy,1e-8);
            Assert.AreEqual(energy-1.45,s.Energy,1e-8);
            Assert.IsFalse(r.Issue(Order.EarlyStart));
        }

        [Test]
        public void PairingHasNoRandomFallbackOrChargeForAnUnpairedGate()
        {
            var r=NewRun();
            var lab=r.Sim.Lab;
            Assert.IsTrue(lab.Linked);
            Assert.IsFalse(Gate(r,0,CellEdge.North));
            Assert.IsFalse(Gate(r,1,CellEdge.South));
            Assert.IsFalse(Gate(r,0,CellEdge.East,0));
            Assert.IsFalse(Gate(r,0,CellEdge.East,SpatialLab.Channels+1));
            Assert.IsFalse(Gate(r,2,CellEdge.West));
            Assert.IsFalse(Gate(r,0,(CellEdge)9));
            Assert.IsFalse(Set(r,LabCircuit.Mirror,true));
            Assert.IsFalse(Set(r,LabCircuit.Gravity,true));
            Assert.IsFalse(Set(r,(LabCircuit)3,false));
            Assert.IsFalse(r.Issue(Order.SetCircuit,0,2));
            Assert.IsEmpty(r.commands);
            Assert.IsTrue(Gate(r,1,CellEdge.West,4));
            Assert.AreEqual(LinkState.Unpaired,lab.State);
            Assert.IsFalse(Set(r,LabCircuit.Gates,true));
            Assert.AreEqual(0,lab.Load);
            Assert.IsTrue(Gate(r,0,CellEdge.East,4));
            Assert.AreEqual(LinkState.Open,lab.State);
            Assert.AreEqual(4,lab.Load);
            Assert.AreEqual(2,r.commands.Count);
            Assert.IsTrue(r.Restore("third",false,true));
            Assert.AreEqual(4,r.Sim.Lab.A.Number);
        }

        [Test]
        public void CrossingKeepsIdentityAndSnapsModelWithoutWalkingAcrossRows()
        {
            var r=Encounter(1);
            var s=r.Sim;
            var lab=s.Lab;
            var e=s.SpawnEnemyAt("crawler",0,6.52,400);
            e.Speed=1;
            e.MarkTimer=3;
            var view=new ViewState();
            view.Sync(s,.05f);
            int hops=0;
            lab.Presented += cue => { if (cue.Kind==SpatialEventKind.Transit && cue.Source==e.Id) hops++; };
            r.Step();
            view.Sync(s,.05f);
            Assert.AreEqual(1,hops);
            Assert.AreSame(e,s.Enemies[0]);
            Assert.AreEqual(4,e.Row);
            Assert.AreEqual(7.44,e.ColF,1e-7);
            Assert.Greater(e.MarkTimer,2);
            Assert.AreEqual(400,e.Hp);
            Assert.AreEqual(view.Enemies[e.Id].TargetPos,view.Enemies[e.Id].SmoothPos);
            Assert.AreEqual(0,view.Enemies[e.Id].Animation.Walking);
            e.Row=0; e.PosRow=0; e.ColF=6.52;
            r.Step();
            Assert.AreEqual(1,hops);
            Assert.AreEqual(0,e.Row);
        }

        [TestCase(1,CellEdge.East,1)]
        [TestCase(0,CellEdge.South,1)]
        [TestCase(0,CellEdge.East,2)]
        public void OnlyAnActualInboundCrossingOfTheNumberedEdgeTriggers(int row,CellEdge edge,int number)
        {
            var r=Encounter(1);
            if (edge!=CellEdge.East || number!=1) Assert.IsTrue(Gate(r,0,edge,number));
            var e=r.Sim.SpawnEnemyAt("crawler",row,6.52);
            e.Speed=1;
            r.Step();
            Assert.IsFalse(e.Transited);
            Assert.AreEqual(0,r.Sim.Lab.Wave.Crossings);
        }

        [Test]
        public void NodeLossClosesBothEndsAndReplacementRequiresManualRestart()
        {
            var r=Encounter(1);
            var s=r.Sim;
            var lab=s.Lab;
            int original=lab.B.Node.Id;
            Assert.IsTrue(r.Issue(Order.Recall,4,8));
            Assert.AreEqual(LinkState.Missing,lab.State);
            Assert.AreEqual(0,lab.Load);
            Assert.AreEqual(1,lab.Wave.NodeLosses);
            Assert.IsTrue(r.Issue(Order.Redeploy,0,7,original));
            Assert.AreEqual(LinkState.Off,lab.State);
            Assert.IsFalse(Gate(r,1,CellEdge.West),"Shared boundary must be rejected");
            Assert.IsTrue(Set(r,LabCircuit.Gates,true));
            Assert.IsTrue(lab.Linked);
            lab.A.Node.Hp=0;
            r.Step();
            Assert.AreEqual(LinkState.Missing,lab.State);
            Assert.AreEqual(2,lab.Wave.NodeLosses);
            Assert.AreEqual(0,lab.Wave.GateEnergy);
            Assert.IsFalse(Set(r,LabCircuit.Gates,true));
        }

        [Test]
        public void EitherEndCanReceiveAndTheExitFollowsItsOwnNormal()
        {
            var r=Encounter(1);
            var lab=r.Sim.Lab;
            var id=lab.B.Node.Id;
            Assert.IsTrue(r.Issue(Order.Recall,4,8));
            Assert.IsTrue(r.Issue(Order.Redeploy,4,5,id));
            Assert.IsTrue(Gate(r,0,CellEdge.South));
            Assert.IsTrue(Gate(r,1,CellEdge.East));
            Assert.IsTrue(Set(r,LabCircuit.Gates,true));
            var e=r.Sim.SpawnEnemyAt("crawler",4,5.52);
            e.Speed=1;
            r.Step();
            Assert.IsTrue(e.Transited);
            Assert.AreEqual(1,e.Row);
            Assert.AreEqual(.56,e.PosRow,1e-7);
            Assert.AreEqual(6,e.ColF);
            Assert.AreEqual(2,lab.Wave.PairChanges);
        }

        [TestCase("protocol_tower",0,6)]
        [TestCase("phase_anchor",3,3)]
        [TestCase("overclock",2,5)]
        public void DeviceLimitsApplyToCardsAndReturningBenchUnits(string card,int row,int col)
        {
            var r=NewRun();
            int id=r.Sim.UnitAtCell(row,col).Id;
            Assert.IsFalse(r.Sim.GetCardAvailability(card).Available);
            Assert.IsFalse(r.Issue(Order.Deploy,1,1,card:card));
            Assert.IsTrue(r.Issue(Order.Recall,row,col));
            Assert.IsTrue(r.Sim.GetCardAvailability(card).Available,card);
            Assert.IsTrue(r.Issue(Order.Deploy,1,1,card:card));
            Assert.IsFalse(r.Issue(Order.Redeploy,row,col,id));
            Assert.AreEqual(1,r.Sim.Bench.Count);
        }

        [Test]
        public void InsufficientBudgetShedsMirrorFirstAndDoesNotChatterAtZero()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var lab=s.Lab;
            Assert.AreEqual(6,lab.Load);
            s.Energy=.19;
            r.Step();
            Assert.IsTrue(lab.MirrorTripped);
            Assert.IsEmpty(lab.Images);
            Assert.IsTrue(lab.Linked);
            Assert.AreEqual(.045,s.Energy,1e-8);
            r.Step();
            Assert.AreEqual(LinkState.NoPower,lab.State);
            Assert.IsFalse(Set(r,LabCircuit.Gates,true));
            for (int i=0;i<100;i++) r.Step();
            Assert.GreaterOrEqual(s.Energy,4);
            Assert.IsFalse(lab.Linked);
            Assert.IsFalse(lab.Reflecting);
            Assert.AreEqual(1,lab.Wave.PowerTrips);
            Assert.AreEqual(1,lab.Wave.MirrorTrips);
            Assert.AreEqual(.2,lab.Wave.EnergySpent,1e-7);
            Assert.IsTrue(Set(r,LabCircuit.Gates,true));
            Assert.IsTrue(Set(r,LabCircuit.Mirror,true));
            Assert.AreEqual(6,lab.Load);
        }

        [Test]
        public void BothSidesReflectOnceAndStayInsideTheMirrorSpan()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var lab=s.Lab;
            Assert.AreEqual(3.5,lab.MirrorRow);
            Assert.IsTrue(r.Issue(Order.Deploy,3,2,card:"observer"));
            var front=s.SpawnEnemyAt("crawler",3,.25,1000);
            var back=s.SpawnEnemyAt("crawler",4,.5,1000);
            var far=s.SpawnEnemyAt("crawler",4,7.5,1000);
            front.StunTimer=back.StunTimer=far.StunTimer=5;
            r.Step();
            Assert.AreEqual(4,lab.Images.Count);
            Assert.AreEqual(3,s.Enemies.Count);
            Assert.AreEqual(7,s.Units.Count);
            Assert.IsNull(lab.ImageOf(far.Id));
            Assert.AreEqual(4,lab.ImageOf(front.Id).Lane);
            Assert.AreEqual(3,lab.ImageOf(back.Id).Lane);
            Assert.AreEqual(2,lab.Wave.EnemyCopies);
            foreach (var image in lab.Images)
            {
                double row=image.Hostile ? image.Enemy.PosRow : image.Friend.Row;
                Assert.AreEqual(2*lab.MirrorRow,row+image.Row,1e-8);
                Assert.AreEqual(image.Hostile ? image.Enemy.ColF : image.Friend.Col,image.Col,1e-8);
            }
            Assert.IsTrue(r.Issue(Order.Recall,3,3));
            Assert.IsFalse(lab.Reflecting);
            Assert.IsEmpty(lab.Images);
        }

        [TestCase(2,true)]
        [TestCase(3,false)]
        [TestCase(4,false)]
        public void SpellHittingEitherOrBothSidesResolvesOneDamageAndKill(int row,bool viaCopy)
        {
            var r=Encounter(2);
            var s=r.Sim;
            var lab=s.Lab;
            var enemy=s.SpawnEnemyAt("crawler",4,.1,80);
            enemy.StunTimer=10;
            r.Step();
            var copy=lab.ImageOf(enemy.Id);
            var cells=s.SpellArea(GameData.Card("emp_beacon"),row,0);
            Assert.IsNotNull(copy);
            Assert.AreEqual(!viaCopy,CanonicalSimulation.SpellHits(enemy,cells));
            Assert.IsTrue(s.AffectsEnemy(enemy,cells));
            int before=s.StatKills;
            double energy=s.Energy;
            Assert.IsTrue(r.Issue(Order.Deploy,row,0,card:"emp_beacon"));
            Assert.AreEqual(energy-50,s.Energy,1e-6);
            Assert.IsFalse(enemy.Alive);
            Assert.IsFalse(copy.Alive);
            Assert.IsNull(lab.ImageOf(enemy.Id));
            Assert.AreEqual(1,enemy.Signals.Hits);
            Assert.AreEqual(viaCopy ? 1 : 0,lab.Wave.LinkedKills);
            for (int i=0;i<4;i++) r.Step();
            Assert.AreEqual(before+1,s.StatKills);
            Assert.IsTrue(enemy.DeathProcessed);
        }

        [Test]
        public void EnemyImageHitsProjectionWithNoFreeHealingOnSwitchOrRecall()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var source=s.UnitAtCell(4,1);
            var lab=s.Lab;
            var attacker=s.SpawnEnemyAt("crawler",4,1.2,2000);
            attacker.Damage=21;
            attacker.Interval=10;
            attacker.AttackCooldown=10;
            r.Step();
            var image=lab.ImageOf(source.Id);
            Assert.AreEqual(image.Maximum-21,image.Health,1e-6);
            Assert.AreEqual(source.MaxHp,source.Hp);
            Assert.IsTrue(Set(r,LabCircuit.Mirror,false));
            Assert.IsTrue(Set(r,LabCircuit.Mirror,true));
            Assert.AreEqual(image.Maximum-21,lab.ImageOf(source.Id).Health,1e-6);
            Assert.IsTrue(r.Issue(Order.Recall,4,1));
            Assert.IsTrue(r.Issue(Order.Redeploy,4,1,source.Id));
            Assert.AreEqual(image.Maximum-21,lab.ImageOf(source.Id).Health,1e-6);
        }

        [Test]
        public void ShatteredProjectionPhasesTheOriginalAndEventuallyReforms()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var source=s.UnitAtCell(4,1);
            var attacker=s.SpawnEnemyAt("crawler",4,1.2,2000);
            attacker.Damage=150;
            attacker.Interval=10;
            attacker.AttackCooldown=10;
            r.Step();
            Assert.IsNull(s.Lab.ImageOf(source.Id));
            Assert.AreEqual(1,s.Lab.Wave.ImagesLost);
            Assert.IsTrue(source.ImmuneReality);
            Assert.AreEqual(SpatialLab.Recovery,source.ImageRecovery);
            Assert.IsTrue(r.Issue(Order.Recall,4,1));
            Assert.IsTrue(r.Issue(Order.Redeploy,4,1,source.Id));
            Assert.IsTrue(source.ImmuneReality);
            for (int i=0;i<55;i++) r.Step();
            Assert.IsNull(s.Lab.ImageOf(source.Id));
            for (int i=0;i<7;i++) r.Step();
            Assert.IsFalse(source.ImmuneReality);
            var replacement=s.Lab.ImageOf(source.Id);
            Assert.IsNotNull(replacement);
            Assert.AreEqual(replacement.Maximum,replacement.Health,1e-7);
        }

        [Test]
        public void ProjectedGuardCannotPinARealEnemy()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var enemy=s.SpawnEnemyAt("crawler",3,1.28,5000);
            enemy.Speed=1;
            Assert.IsNotNull(s.Lab.ImageOf(s.UnitAtCell(4,1).Id));
            for (int i=0;i<10;i++) r.Step();
            Assert.Less(enemy.ColF,1);
            Assert.AreEqual(0,enemy.BlockedTime);
        }

        [Test]
        public void EqualSpeedAndDistanceGiveMassDependentDeflection()
        {
            var r=Encounter(3);
            var s=r.Sim;
            var light=s.SpawnEnemyAt("crawler",1,6,2000);
            var heavy=s.SpawnEnemyAt("gearhost",3,6,2000);
            light.Speed=heavy.Speed=1;
            Assert.AreEqual(1,light.Mass);
            Assert.AreEqual(3,heavy.Mass);
            Assert.AreEqual(10,s.Lab.A.Node.Mass);
            s.FieldAcceleration(1,6,light.Mass,out var a,out var horizontal);
            s.FieldAcceleration(3,6,heavy.Mass,out var b,out _);
            Assert.Greater(a,0);
            Assert.AreEqual(0,horizontal);
            Assert.AreEqual(-a/3,b,1e-7);
            for (int i=0;i<20;i++) r.Step();
            Assert.AreEqual(light.ColF,heavy.ColF,1e-7);
            Assert.Greater(3-heavy.PosRow,0);
            Assert.Greater(light.PosRow-1,3-heavy.PosRow);
            Assert.AreEqual(1,s.Lab.Wave.LightCount);
            Assert.AreEqual(1,s.Lab.Wave.HeavyCount);
            Assert.IsTrue(Set(r,LabCircuit.Gravity,false));
            s.FieldAcceleration(1,6,1,out var off,out _);
            Assert.AreEqual(0,off);
        }

        [Test]
        public void EnemiesGatherBehindOneDefenderAndAdvanceWhenTheFrontClears()
        {
            var r=Encounter(3);
            var s=r.Sim;
            Assert.IsTrue(r.Issue(Order.Deploy,2,2,card:"observer"));
            var first=s.SpawnEnemyAt("crawler",2,2.45,5000);
            var second=s.SpawnEnemyAt("gearhost",2,3.9,5000);
            var last=s.SpawnEnemyAt("crawler",2,5.1,5000);
            first.Damage=0;
            first.Speed=second.Speed=last.Speed=1;
            for (int i=0;i<40;i++) r.Step();
            Assert.AreEqual(1,second.ColF-first.ColF,1e-6);
            Assert.AreEqual(1,last.ColF-second.ColF,1e-6);
            double before=last.ColF;
            first.Hp=0;
            r.Step();
            Assert.Less(last.ColF,before);
        }

        [Test]
        public void InterruptedExposureDoesNotCountAsOneSecondOfAttraction()
        {
            var r=Encounter(3);
            var s=r.Sim;
            var enemy=s.SpawnEnemyAt("crawler",1,5,2000);
            enemy.Speed=.1;
            for (int i=0;i<10;i++) r.Step();
            Assert.IsTrue(Set(r,LabCircuit.Gravity,false));
            r.Step();
            Assert.IsTrue(Set(r,LabCircuit.Gravity,true));
            for (int i=0;i<14;i++) r.Step();
            Assert.AreEqual(0,s.Lab.Wave.LightCount);
            for (int i=0;i<6;i++) r.Step();
            Assert.AreEqual(1,s.Lab.Wave.LightCount);
        }

        static void AdvanceMatch(CampaignRun r,bool reinforce)
        {
            for (int tick=0;tick<3000 && r.Active;tick++)
            {
                var s=r.Sim;
                if (s.Phase == SimPhase.Prep)
                {
                    if (s.ActiveWaveId==3 && reinforce)
                        Assert.IsTrue(r.Issue(Order.Deploy,2,1,card:"observer"));
                    Assert.IsTrue(r.Issue(Order.EarlyStart));
                }
                if (reinforce && s.ActiveWaveId==3 && s.UnitCount("observer")==2 &&
                    s.GetCardAvailability("observer").Available)
                    Assert.IsTrue(r.Issue(Order.Deploy,2,2,card:"observer"));
                r.Step();
            }
            Assert.IsFalse(r.Active);
        }

        [TestCase(42,true)]
        [TestCase(1741,true)]
        [TestCase(42,false)]
        public void ThreeWaveMatchSerializesReplaysAndArchivesEveryExperiment(int seed,bool reinforce)
        {
            var r=NewRun((uint)seed);
            Assert.IsTrue(Gate(r,0,CellEdge.East,3));
            Assert.IsTrue(Gate(r,1,CellEdge.West,3));
            AdvanceMatch(r,reinforce);
            var s=r.Sim;
            Assert.AreEqual(reinforce ? SimPhase.Won : SimPhase.Lost,s.Phase);
            Assert.AreEqual(3,s.Reports.Count);
            string packed=WaveReport.Pack(s.Reports);
            var reports=WaveReport.Unpack(packed);
            Assert.AreEqual(3,reports.Count);
            var first=reports[0].Spatial;
            var second=reports[1].Spatial;
            var last=reports[2].Spatial;
            Assert.AreEqual(3,first.NumberA);
            Assert.AreEqual(CellEdge.West,first.EdgeB);
            Assert.AreEqual(3,first.Crossings);
            Assert.AreEqual(first.GateEnergy,first.EnergySpent);
            Assert.AreEqual(4,first.PeakLoad);
            Assert.AreEqual(6,second.PeakLoad);
            Assert.Greater(second.LinkedKills,0);
            Assert.Greater(second.MirrorShots,0);
            Assert.Greater(last.LightShift/last.LightCount,last.HeavyShift/last.HeavyCount);
            if (reinforce)
            {
                Assert.AreEqual(2,last.SafeClosures);
                Assert.AreEqual(2,last.LightCount);
                Assert.AreEqual(2,last.HeavyCount);
            }
            var copy=JsonUtility.FromJson<CampaignRun>(JsonUtility.ToJson(r));
            Assert.IsTrue(copy.Restore("third",false,true));
            Assert.AreEqual(s.Phase,copy.Sim.Phase);
            Assert.AreEqual(s.StatKills,copy.Sim.StatKills);
            Assert.AreEqual(s.Core,copy.Sim.Core);
            Assert.AreEqual(s.Energy,copy.Sim.Energy);
            Assert.AreEqual(s.Lab.ReplayState(),copy.Sim.Lab.ReplayState());
            Assert.AreEqual(packed,WaveReport.Pack(copy.Sim.Reports));
        }

        [Test]
        public void LiveImagesAndMidWaveControlChangesRoundTripInTheirOwnProfile()
        {
            string root=Path.Combine(Application.temporaryCachePath,"gglf-space-"+Guid.NewGuid().ToString("N"));
            try
            {
                CampaignSave Open(int id=2,string mode=CampaignSave.LabMode) =>
                    new CampaignSave(root,id,mode,"gglf-space-test.");
                var r=NewRun();
                Assert.IsTrue(r.Issue(Order.EarlyStart));
                while (r.Sim.Phase==SimPhase.Wave && r.ticks<1500) r.Step();
                Assert.AreEqual(2,r.Sim.ActiveWaveId);
                Assert.IsTrue(r.Issue(Order.EarlyStart));
                for (int i=0;i<73;i++) r.Step();
                Assert.IsTrue(r.Sim.Lab.Images.Count>=2);
                Assert.IsTrue(Gate(r,0,CellEdge.East,2));
                Assert.IsTrue(Gate(r,1,CellEdge.West,2));
                var save=Open();
                Assert.IsFalse(Open(2,"third").Save(r));
                Assert.IsFalse(save.Save(new CampaignRun("third",false,42)));
                Assert.IsTrue(save.Save(r,true));
                Assert.IsTrue(save.Flush());
                Assert.IsFalse(Open(3).HasRun);
                Assert.IsFalse(Open(2,"third").HasRun);
                Assert.IsTrue(Open().TryResume(out var resumed,out _));
                Assert.IsNotNull(resumed);
                Assert.AreEqual(r.Sim.Lab.ReplayState(),resumed.Sim.Lab.ReplayState());
                AdvanceMatch(r,true);
                AdvanceMatch(resumed,true);
                var packed=WaveReport.Pack(r.Sim.Reports);
                Assert.AreEqual(packed,WaveReport.Pack(resumed.Sim.Reports));
                Assert.IsTrue(save.Settle(resumed,"lab"));
                var history=Open();
                Assert.IsFalse(history.HasRun);
                Assert.AreEqual(1,history.Wins);
                Assert.AreEqual(0,Open(2,"third").Wins);
                Assert.AreEqual(packed,history.History[0].waves);
                Assert.IsTrue(history.Restart(NewRun()));
                Assert.IsTrue(Open().TryResume(out var fresh,out _));
                Assert.AreEqual(1,fresh.Sim.Lab.A.Number);
                Assert.AreEqual(1,fresh.Sim.ActiveWaveId);
                Assert.AreEqual(1,Open().History.Count);
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root,true); }
        }

        [TestCase(1024,768)]
        [TestCase(1280,720)]
        [TestCase(1440,600)]
        public void FullLabViewKeepsBothGatePlatesBetweenTheHudStrips(int width,int height)
        {
            var original=Camera.main;
            var previous=original ? new UnityEngine.Pose(original.transform.position,original.transform.rotation) : UnityEngine.Pose.identity;
            var board=new GameObject("SpatialFrameTest").AddComponent<BoardView3D>();
            try
            {
                var run=NewRun();
                board.Init(run.Sim);
                var cam=Camera.main;
                cam.aspect=(float)width/height;
                board.ResizeBattleFrame();
                board.Refresh(0);
                foreach (string name in new[]{"Gate A","Gate B"})
                {
                    var tag=board.transform.Find(name);
                    Assert.IsNotNull(tag,name);
                    Assert.IsNotEmpty(tag.GetComponent<TextMesh>().text);
                    // Include the coloured underline. The standalone check also
                    // compares glyphs against UI Toolkit's live control rectangles.
                    var top=cam.WorldToViewportPoint(tag.position+tag.up*.14f);
                    var bottom=cam.WorldToViewportPoint(tag.position-tag.up*.16f);
                    Assert.Greater(bottom.z,0);
                    Assert.Greater(bottom.y,.07f,name);
                    Assert.Less(top.y,.8f,name);
                }
                Assert.AreEqual(0,run.ticks);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (original)
                {
                    original.ResetAspect();
                    original.transform.SetPositionAndRotation(previous.position,previous.rotation);
                }
                else if (Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void HologramHasItsOwnRigAndPickingMapsBackToTheSource()
        {
            var r=Encounter(2);
            var s=r.Sim;
            var source=s.UnitAtCell(4,1);
            var board=new GameObject("SpatialPickTest").AddComponent<BoardView3D>();
            var original=Camera.main;
            try
            {
                board.Init(s);
                board.Refresh(.35f);
                var ghost=board.transform.Find("Projection_"+source.Id);
                Assert.IsNotNull(ghost);
                Assert.IsNotNull(ghost.GetComponent<ModelRig3D>());
                var renderer=ghost.GetComponent<SkinnedMeshRenderer>();
                Assert.AreEqual("GeneGear/SpatialImage",renderer.sharedMaterial.shader.name);
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off,renderer.shadowCastingMode);
                Vector2 point=Camera.main.WorldToScreenPoint(ghost.position+Vector3.up*.36f);
                Assert.IsTrue(board.PickEntity(point,out var id,out var hostile,out var image));
                Assert.IsTrue(image);
                Assert.IsFalse(hostile);
                Assert.AreEqual(source.Id,id);
                Assert.Less(ghost.localScale.x,0,"the image must retain the reflected model");
                // A mirrored model behind a body cannot win the depth comparison.
                var rig=ghost.GetComponent<ModelRig3D>();
                var originalPosition=ghost.position;
                var body=ViewState.CellToWorld(source.Row,source.Col,s.Rows,s.Cols)+Vector3.up*.36f;
                var overlap=Camera.main.WorldToScreenPoint(body);
                ghost.position+=body+Camera.main.transform.forward*2-ghost.TransformPoint(rig.PickBounds.center);
                Assert.IsTrue(board.PickEntity(overlap,out id,out hostile,out image));
                Assert.IsFalse(image);
                Assert.IsFalse(hostile);
                Assert.AreEqual(source.Id,id);
                ghost.position=originalPosition;
                Assert.IsTrue(Set(r,LabCircuit.Mirror,false));
                board.Refresh(.05f);
                Assert.IsFalse(ghost.gameObject.activeSelf);
                Assert.IsFalse(board.PickEntity(point,out _,out _,out _));
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }
    }
}
