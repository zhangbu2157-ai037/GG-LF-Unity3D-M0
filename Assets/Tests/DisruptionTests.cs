using System;
using System.Collections.Generic;
using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public class DisruptionTests
    {
        CampaignRun b;
        CanonicalSimulation s;
        void Start(bool outside=false)
        {
            var lab=new ResearchLedger { outside=true, data=150, matter=100 };
            foreach(var t in Discovery.All) lab.Learn(t.Key);
            b=CampaignRun.Start("chaos",!outside,128,lab.Prepare(outside ? 0 : -1));
            s=b.Sim; s.Energy=5000; s.PrepRemaining=200;
        }
        CanonicalUnit Put(string id,int row,int col)
        {
            s.Slot(id).Cooldown=0;
            Assert.IsTrue(b.Issue(Order.Deploy,row,col,card:id),id+" "+s.LastError);
            return s.UnitAtCell(row,col);
        }
        void Step(int n=1)
        {
            for(int i=0;i<n;i++) b.Step();
        }

        CanonicalUnit Fixture(string card,int row,int col)
        {
            var u=CanonicalSimulation.CreateSandbox(card).SandboxUnit;
            u.Id=s.NextEntityId++; u.Row=row; u.Col=col; s.Units.Add(u);
            return u;
        }

        void Crowd()
        {
            for(int i=0;i<12;i++) s.SpawnEnemyAt("crawler",0,6.45).StunTimer=10;
        }

        [Test]
        public void IndexedDefendersSeeSameStepDeathsAcrossAFootprintAndTheNextBoardSize()
        {
            Start();
            var device=Fixture("chaos_singularity_device",1,0);
            Assert.AreEqual(3,device.Size);
            Fixture("ark_oil",0,0); Fixture("ark_oil",0,1); Fixture("ark_oil",0,2);
            var killer=s.SpawnEnemyAt("crawler",3,2.21);
            var next=s.SpawnEnemyAt("crawler",2,2.21);
            Crowd();
            killer.AttackCooldown=0; killer.Damage=device.MaxHp*4;
            double before=next.ColF;
            Assert.AreEqual(next.Speed*.5,s.WalkSpeed(next));
            Step();
            Assert.Greater(killer.BlockedTime,0);
            Assert.IsFalse(device.Alive);
            Assert.AreEqual(0,next.BlockedTime);
            Assert.AreEqual(before-next.Speed*.05,next.ColF,1e-9);
            Assert.IsTrue(s.ExpandBoardTo(9,9));
            Fixture("wood_wall",8,3);
            var last=s.SpawnEnemyAt("crawler",8,3.22);
            Step();
            Assert.Greater(last.BlockedTime,0);
        }

        [Test]
        public void SpatialSamplesAndRangedHitsMatchWithAndWithoutCrowds()
        {
            double[] Measurements(bool many)
            {
                Start();
                var tower=Fixture("gravity_controller",2,4);
                var shield=Fixture("ark_wall",1,3);
                Fixture("space_accumulator",0,0); Fixture("space_accumulator",0,1);
                var pulled=s.SpawnEnemyAt("crawler",3,5.63);
                var shooter=s.SpawnEnemyAt("acid_spitter",1,5.2);
                shooter.AttackCooldown=0;
                if (many) Crowd();
                Step(10);
                Assert.Less(pulled.PosRow,3);
                Assert.Less(shield.Hp,shield.MaxHp);
                tower.Hp=0;
                Step();
                return new[]{pulled.PosRow,pulled.ColF,pulled.DriftCol,pulled.DriftRow,shield.Hp,shooter.ColF};
            }
            CollectionAssert.AreEqual(Measurements(false),Measurements(true));
        }

        [TestCase(CampaignRun.FirstFieldRules,false)]
        [TestCase(CampaignRun.SecondFieldRules,false)]
        [TestCase(CampaignRun.ThirdFieldRules,false)]
        [TestCase(CampaignRun.FrontierRules,true)]
        public void HighEnergyResistanceIncludesLaterSourcesAndTemporaryLenses(string rules,bool combined)
        {
            Start();
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",true));
            s=b.Sim;
            var eye=Fixture("overclock",1,3);
            var tower=Fixture("gravity_controller",2,4);
            eye.EnergyActive=tower.EnergyActive=true;
            eye.ObsHigh=false;
            s.FieldAcceleration(2,3,1,out double row,out double full);
            Assert.Greater(full,0);
            Assert.Less(row,0);
            eye.ObsHigh=true;
            s.FieldAcceleration(2,3,1,out double vertical,out double after);
            Assert.AreEqual(row,vertical,1e-8);
            Assert.AreEqual(combined ? full*.5 : full,after,1e-8);
            s.Units.Reverse();
            s.FieldAcceleration(2,3,1,out _,out double before);
            Assert.AreEqual(full*.5,before,1e-8);

            tower.EnergyActive=false;
            s.GravityLensFields.Add(new GravityLensField{Row=2,Col=4,NextTick=999,ExpiresAt=10});
            s.FieldAcceleration(2,3,1,out _,out double lens);
            Assert.AreEqual(combined ? 1.8 : 3.6,lens,1e-8);
        }

        [Test]
        public void OverlappingHighEnergyFieldsDampenOnlyNetOutwardPull()
        {
            Start();
            var first=Fixture("overclock",1,3);
            var second=Fixture("overclock",3,3);
            first.EnergyActive=second.EnergyActive=true;
            first.ObsHigh=second.ObsHigh=true;
            var amp=Fixture("curvature_amp",2,5);
            amp.EnergyActive=true; amp.CurveDrain=16;
            s.GravityLensFields.Add(new GravityLensField{Row=2,Col=2,NextTick=999,ExpiresAt=10});
            // The amplifier adds 4 and the lens subtracts 3.6 before the two fields and mass.
            s.FieldAcceleration(2,3,2,out _,out double outward);
            Assert.AreEqual((4-3.6)*.5*.5/2,outward,1e-8);
            amp.EnergyActive=false;
            s.FieldAcceleration(2,3,2,out _,out double inward);
            Assert.AreEqual(-3.6/2,inward,1e-8);
        }

        [Test]
        public void RightHandedFlightAndExecutionResistLeftControlUnlessDualLocked()
        {
            Start();
            var source=Fixture("observer",1,1);
            source.Genes=1;
            foreach(string id in new[]{"wing","wallbreaker"})
            {
                var e=s.SpawnVariant(id,Strain.Chirality,2,4);
                source.Flipped=false;
                source.Lock=-1;
                Assert.AreEqual(-1,source.Hand);
                Assert.AreEqual(1,e.Hand);
                s.LowerStability(e,10,source);
                Assert.AreEqual(95,e.Stability);
                source.Flipped=true;
                s.LowerStability(e,10,source);
                Assert.AreEqual(85,e.Stability);
                source.Flipped=false; source.Lock=2;
                s.LowerStability(e,10,source);
                Assert.AreEqual(75,e.Stability);
                e.Hand=-1; source.Lock=-1;
                s.LowerStability(e,10,source);
                Assert.AreEqual(65,e.Stability);
            }
        }

        [Test]
        public void TerrainMenderReinforcesBlightOnlyWhenStopped()
        {
            Start();
            var nurse=s.SpawnVariant("mender",Strain.Terrain,1,3.2);
            nurse.SkillAt=0;
            var victim=s.SpawnVariant("crawler",Strain.Base,1,4.6);
            victim.Hp=42;
            Step();
            Assert.AreEqual(42,victim.Hp);
            Assert.AreEqual(0,s.PrionTotal);
            Fixture("wood_wall",1,3);
            Step();
            nurse.SkillAt=0;
            Step();
            Assert.AreEqual(74,victim.Hp);
            Assert.Greater(s.PrionTotal,1);
            Assert.AreEqual(2,s.Cells[1,3].BlightLayers);
        }

        [Test]
        public void ShotDelayAndPowerMatchTheBoostedTerrainSpitter()
        {
            Start();
            var target=Fixture("wood_wall",1,1);
            var leader=s.SpawnVariant("commander",Strain.Base,1,4.5);
            var shooter=s.SpawnVariant("acid_spitter",Strain.Terrain,1,3.6);
            leader.SkillAt=shooter.AttackCooldown=0;
            double basePower=CanonicalSimulation.ShotPower(shooter);
            double before=target.Hp;
            Step();
            Assert.AreEqual(1.25*basePower,CanonicalSimulation.ShotPower(shooter),.001);
            Assert.AreEqual(s.ShotDelay(shooter),shooter.AttackCooldown,1e-9);
            Assert.AreEqual(before-basePower*1.25-CanonicalSimulation.AcidRate(shooter)*.05,target.Hp,.001);
            Assert.AreEqual(1.5,CanonicalSimulation.AcidLifetime(shooter));
        }

        [Test]
        public void MultipleEntrancesShareOnlyOneExitAndPreserveFriendlyState()
        {
            Start();
            Put("space_accumulator",0,0);
            var a=Put("protocol_tower",0,4);
            var other=Put("protocol_tower",4,4);
            var end=Put("protocol_tower",2,1);
            var amp=Fixture("curvature_amp",4,0);
            amp.CurveDrain=12;
            Assert.IsTrue(b.Issue(Order.GateEntrance,1,0,a.Id));
            Assert.IsTrue(b.Issue(Order.GateEntrance,1,0,other.Id));
            Assert.IsFalse(b.Issue(Order.LinkGate,1,0,end.Id));
            Assert.AreEqual(0,s.OpenGates);
            Assert.IsTrue(b.Issue(Order.GateExit,1,0,end.Id));
            Assert.AreEqual(3,s.OpenGates);
            Assert.AreEqual(6,s.FieldLoad);
            var exit=s.Ports.Single(x=>x.Node==end);
            Assert.IsTrue(exit.Online);
            Assert.IsNull(s.Other(exit));
            Assert.AreEqual(2,s.Ports.Count(x=>s.Other(x)==exit));
            var spare=Put("protocol_tower",1,1);
            Assert.IsFalse(b.Issue(Order.GateExit,1,0,spare.Id));
            Assert.IsFalse(b.Issue(Order.LinkGate,1,0,spare.Id));
            Assert.IsFalse(s.LinkGate(spare.Id,1,0,(GateFlow)5));
            var first=Fixture("ark_infantry",0,3);
            var second=Fixture("ark_infantry",4,3);
            first.Genes=1; first.ImmuneReality=true;
            Assert.IsTrue(b.Issue(Order.Transit,a.Id,0,first.Id));
            Assert.AreEqual(2,first.Row);
            Assert.AreEqual(2,first.Col);
            Assert.IsTrue(first.ImmuneReality);
            Assert.AreEqual(-1,first.Hand);
            Assert.IsFalse(b.Issue(Order.Transit,other.Id,0,second.Id),"exit occupied");
            first.NextTransit=0;
            Assert.IsFalse(b.Issue(Order.Transit,end.Id,0,first.Id),"no return trip through exit");
            Assert.AreEqual(1,s.StatCrossings);
        }

        [Test]
        public void DirectedPortalsHandleJammingPowerLossAndCrossingFromEitherEntrance()
        {
            Start();
            Put("space_accumulator",0,0);
            var exit=Put("protocol_tower",2,1);
            var a=Put("protocol_tower",0,4);
            var second=Put("protocol_tower",4,4);
            Assert.IsTrue(b.Issue(Order.GateExit,3,0,exit.Id));
            Assert.IsTrue(b.Issue(Order.GateEntrance,3,0,a.Id));
            Assert.IsTrue(b.Issue(Order.GateEntrance,3,0,second.Id));
            Assert.AreEqual(2,s.OpenGates);
            Assert.IsFalse(s.Ports.Single(x=>x.Node==second).Online);
            var amp=Fixture("curvature_amp",3,0);
            amp.CurveDrain=0;
            Step();
            Assert.AreEqual(3,s.OpenGates);
            var left=s.SpawnEnemyAt("crawler",0,4.505);
            var right=s.SpawnEnemyAt("crawler",4,4.505);
            var reverse=s.SpawnEnemyAt("crawler",2,1.505);
            Step();
            Assert.IsTrue(left.Transited && right.Transited);
            Assert.IsFalse(reverse.Transited);
            Assert.AreEqual(2,left.Row); Assert.AreEqual(2,right.ColF);
            s.Cells[0,4].JamUntil=s.Time+.5;
            Step();
            Assert.AreEqual(2,s.OpenGates);
            Assert.AreSame(exit,s.Other(s.Ports.Single(x=>x.Node==second)).Node);
            s.Cells[2,1].JamUntil=s.Time+.5;
            Step();
            Assert.AreEqual(0,s.OpenGates);
            Assert.AreEqual(0,s.FieldLoad);
            Step(11);
            Assert.AreEqual(3,s.OpenGates);
            s.Energy=0;
            Assert.IsTrue(s.TurnEdge(0,0));
            Assert.AreEqual(0,s.OpenGates);
            Assert.IsTrue(s.Ports.All(x=>!x.Online && s.Other(x)==null));
        }

        [Test]
        public void RemoteOrdersEndWhenAPairClosesAndDoNotEraseLocalPower()
        {
            foreach(bool local in new[]{false,true})
            {
                Start();
                Put("space_accumulator",0,0);
                var a=Put("protocol_tower",0,4);
                var d=Put("protocol_tower",4,1);
                Assert.IsTrue(s.LinkGate(a.Id,2,0));
                Assert.IsTrue(s.LinkGate(d.Id,2,0));
                Step(44);
                var leader=s.SpawnVariant("commander",Strain.Space,0,5.1);
                var scout=s.SpawnVariant("crawler",Strain.Base,4,1.85);
                var nurse=s.SpawnVariant("mender",Strain.Space,0,5.1);
                scout.Hp=50; scout.MaxHp=500; scout.Speed=nurse.Speed=leader.Speed=0;
                leader.SkillAt=nurse.SkillAt=0;
                Step();
                Assert.AreEqual(82,scout.Hp);
                Assert.AreEqual(1.25,scout.Power);
                Assert.AreEqual(2,scout.SupportChannel);
                if (local)
                {
                    var ally=s.SpawnVariant("commander",Strain.Scale,4,2.2);
                    ally.SkillAt=0;
                    Step();
                    Assert.AreEqual(1.5,scout.Power);
                }
                Assert.IsTrue(s.LinkGate(a.Id,0,0));
                Assert.AreEqual(0,s.OpenGates);
                Assert.AreEqual(local ? 1.5 : 1,scout.Power);
                Assert.AreEqual(0,scout.SupportChannel);
                nurse.SkillAt=leader.SkillAt=0;
                Step();
                Assert.AreEqual(82,scout.Hp);
                Assert.AreEqual(local ? 1.5 : 1,scout.Power);
            }
        }

        [Test]
        public void AWeakerOrderDoesNotExtendAStrongerOrderAndBothCanExpire()
        {
            Start();
            var strong=s.SpawnVariant("commander",Strain.Extreme,0,4.6);
            var scout=s.SpawnVariant("crawler",Strain.Base,1,4.8);
            strong.Speed=scout.Speed=0;
            strong.SkillAt=0;
            Step();
            Assert.AreEqual(2,scout.Power);
            strong.SkillAt=500;
            Step(19);
            var normal=s.SpawnVariant("commander",Strain.Base,2,4.6);
            normal.Speed=normal.SkillAt=0;
            Step();
            normal.SkillAt=500;
            Assert.AreEqual(2,scout.Power);
            Step(30);
            Assert.AreEqual(1.25,scout.Power);
            Step(20);
            Assert.AreEqual(1,scout.Power);
            Assert.AreEqual(0,scout.AuraUntil);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void VineAndHostSharePullMassOnlyUntilTheTetherBreaks(bool crowded)
        {
            double Pair(string card,Strain variant,bool breaks)
            {
                Start();
                var host=Fixture(card,1,3);
                host.Cooldown=15;
                if (crowded)
                {
                    Fixture("ark_oil",4,0); Fixture("ark_oil",4,1); Fixture("ark_oil",4,2);
                    Crowd();
                }
                var vine=s.SpawnVariant("parasite",variant,1,3.1);
                int body=vine.Mass;
                s.GravityLensFields.Add(new GravityLensField{Row=3,Col=3,NextTick=999,ExpiresAt=99});
                Step();
                int total=body+host.Mass;
                Assert.AreEqual(host.Id,vine.Captive);
                Assert.AreEqual(total,vine.Mass);
                s.FieldAcceleration(vine.PosRow,vine.ColF,total,out double acc,out _);
                Step();
                Assert.AreEqual(1+acc*.05*.05,vine.PosRow,1e-7);
                Step(33);
                double distance=vine.PosRow-1;
                Assert.Greater(distance,0);
                Step(24);
                Assert.AreEqual(breaks ? 0 : host.Id,vine.Captive);
                Assert.AreEqual(breaks ? body : total,vine.Mass);
                Assert.AreSame(host,s.UnitAtCell(1,3));
                Assert.IsTrue(s.LowerStability(vine,100));
                Assert.AreEqual(0,vine.HostMass);
                Assert.AreEqual(body,vine.Mass);
                return distance;
            }
            double normal=Pair("ark_infantry",Strain.Base,true);
            double heavy=Pair("ark_infantry",Strain.Mass,false);
            double fixedHost=Pair("protocol_tower",Strain.Mass,false);
            Assert.Greater(normal,heavy);
            Assert.Greater(heavy,fixedHost);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        public void EarlierVinesRemainStationaryDuringLocalGrips(string rules)
        {
            Start();
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",true));
            s=b.Sim; s.Energy=5000;
            var host=Fixture("wood_wall",1,3);
            var vine=s.SpawnVariant("parasite",Strain.Mass,1,3.1);
            s.GravityLensFields.Add(new GravityLensField{Row=3,Col=3,NextTick=999,ExpiresAt=99});
            Step(40);
            Assert.AreEqual(host.Id,vine.Captive);
            Assert.AreEqual(6,vine.Mass);
            Assert.AreEqual(0,vine.HostMass);
            Assert.AreEqual(1,vine.PosRow);
        }

        [Test]
        public void AllOuterCellsOfOneLargeBuildingCanHoldTheSameVine()
        {
            Start();
            var host=Fixture("chaos_singularity_device",1,0);
            var vine=s.SpawnVariant("parasite",Strain.Mass,3,2.21);
            Step(9);
            Assert.AreEqual(host.Id,vine.Captive);
            Assert.AreEqual(16,vine.Mass);
            host.PhaseTimer=1;
            Step();
            Assert.AreEqual(0,vine.Captive);
            Assert.AreEqual(6,vine.Mass);
        }

        [TestCase(1,0.6,true)]
        [TestCase(3,2.6,true)]
        [TestCase(4,2.9,true)]
        [TestCase(3,3.01,false)]
        public void ABlastHitsTheWholeBuildingOnlyOnceEvenAtItsFarCorner(int row,double col,bool contact)
        {
            Start();
            var host=Fixture("chaos_singularity_device",1,0);
            var bomb=s.SpawnVariant("capacitor",Strain.Base,row,col);
            bomb.Speed=0;
            Assert.AreEqual(contact,s.FuseContact(bomb,out _));
            double before=host.Hp;
            for(int i=0;i<25 && !bomb.Detonated;i++) Step();
            Assert.AreEqual(contact,bomb.Detonated);
            Assert.AreEqual(contact ? CanonicalSimulation.BlastPower(bomb) : 0,before-host.Hp,1e-6);
        }

        [Test]
        public void FormationPullNeedsAStoppedLeaderButNoObserverBuildings()
        {
            Start();
            var leader=s.SpawnVariant("commander",Strain.Terrain,2,3.2);
            var scout=s.SpawnVariant("crawler",Strain.Base,1,3.8);
            var heavy=s.SpawnVariant("crawler",Strain.Mass,3,3.8);
            leader.SkillAt=0;
            Step();
            Assert.AreEqual(1,scout.PosRow);
            Assert.AreEqual(3,heavy.PosRow);
            Fixture("wood_wall",2,3);
            leader.SkillAt=0;
            Step(2);
            Assert.Greater(leader.BlockedTime,0);
            leader.SkillAt=0;
            Step(30);
            Assert.Greater(scout.PosRow,1.5);
            Assert.AreEqual(2,scout.Row);
            Assert.Greater(heavy.PosRow,2.5);
            Assert.Greater(scout.PosRow-1,3-heavy.PosRow);
            Assert.AreEqual(2,heavy.RallyLane);
            Assert.IsTrue(s.ExpandBoardTo(9,9));
            Assert.AreEqual(4,heavy.RallyLane);
        }

        [Test]
        public void ExtremeFissionCanBeInterruptedBetweenGenerationsAndStopsAfterTwo()
        {
            foreach(int killed in new[]{0,1,2})
            {
                Start();
                var mother=s.SpawnVariant("fission",Strain.Extreme,2,5);
                mother.Hp=0;
                Step();
                Assert.AreEqual(2,s.Enemies.Count);
                Assert.IsTrue(s.Enemies.All(x=>x.DivisionAt>s.Time));
                Step(9);
                Assert.AreEqual(2,s.Enemies.Count);
                for(int k=0;k<killed;k++) s.Enemies[k].Hp=0;
                Step();
                Assert.AreEqual(4-2*killed,s.Enemies.Count);
                Step(70);
                Assert.AreEqual(4-2*killed,s.Enemies.Count);
                Assert.IsTrue(s.Enemies.All(x=>x.DivisionAt==0 && x.Child==2));
            }
        }

        CanonicalUnit RegeneratingAmplifier()
        {
            var wall=Fixture("sym_amp",2,0);
            wall.Parts.Add("photoskin");
            wall.Parts.Add("quarantine");
            Fixture("sym_amp",1,0);
            Fixture("sym_amp",3,0);
            return wall;
        }

        [TestCase(Strain.Base)]
        [TestCase(Strain.Time)]
        public void RepairedAcidTargetEventuallyForcesARealMeleeFight(Strain variant)
        {
            Start();
            var wall=RegeneratingAmplifier();
            var e=s.SpawnVariant("acid_spitter",variant,2,2.99);
            e.AttackCooldown=0;
            Step(256);
            Assert.AreEqual(480,wall.MaxHp);
            Assert.AreEqual(10,wall.Regen);
            Assert.AreEqual(8,e.Signals.Attacks);
            Assert.AreEqual(7,e.StalledShots);
            Assert.AreEqual(2.99,e.ColF);
            Step();
            Assert.IsTrue(e.AdvancingFire);
            Assert.IsFalse(e.CloseAfterMiss);
            Assert.Less(e.ColF,2.99);
            Step(32);
            Assert.AreEqual(10,e.Signals.Attacks,"keep firing on the same cooldown");
            Assert.Greater(e.AttackCooldown,0);
            Step(200);
            Assert.Greater(e.BlockedTime,0);
            Assert.AreEqual(0,e.StalledShots);
            Assert.AreEqual(1,CanonicalSimulation.BlockedPower(e));
            Assert.IsTrue(wall.Alive);
            Step(950);
            Assert.AreEqual(4,CanonicalSimulation.BlockedPower(e));
            Assert.Less(wall.Hp,wall.MaxHp*.75);
            Step(800);
            Assert.IsFalse(wall.Alive);
            Assert.IsTrue(e.Leaked);
            Assert.AreEqual(1,s.StatLeaks);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        public void EarlierReplaysKeepTheirOriginalAcidReloads(string rules)
        {
            Start();
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",true));
            s=b.Sim; s.PrepRemaining=200;
            var wall=RegeneratingAmplifier();
            var e=s.SpawnEnemyAt("acid_spitter",2,2.99);
            e.AttackCooldown=0;
            Step(600);
            Assert.Greater(e.Signals.Attacks,15);
            Assert.AreEqual(2.99,e.ColF);
            Assert.AreEqual(0,e.StalledShots);
            Assert.IsTrue(wall.Alive);
            StringAssert.DoesNotContain("边射边推进",BattleManual.Prototype(e.TypeId,true));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SteadyAcidDamageToLifeOrShieldIsProgress(bool shield)
        {
            Start();
            var wall=Fixture("ark_wall",2,0);
            if (shield) wall.ShieldHp=wall.ShieldMax=600;
            var e=s.SpawnEnemyAt("acid_spitter",2,2.99);
            e.AttackCooldown=0;
            Step(321);
            Assert.IsTrue(wall.Alive);
            Assert.Greater(e.Signals.Attacks,9);
            Assert.AreEqual(0,e.StalledShots);
            Assert.AreEqual(2.99,e.ColF);
            if (shield)
            {
                Assert.AreEqual(wall.MaxHp,wall.Hp);
                Assert.Greater(wall.ShieldHp,0);
                Assert.Less(wall.ShieldHp,600);
            }
            else Assert.Less(wall.Hp,wall.MaxHp);
        }

        [Test]
        public void AcidProgressRestartsOnLastingDamageTargetLossAndReplacement()
        {
            Start();
            var wall=RegeneratingAmplifier();
            var e=s.SpawnEnemyAt("acid_spitter",2,2.99);
            e.AttackCooldown=0;
            Step(225);
            Assert.AreEqual(7,e.StalledShots);
            wall.Hp-=120;
            Step(32);
            Assert.AreEqual(0,e.StalledShots);
            Step(96);
            Assert.AreEqual(3,e.StalledShots);
            wall.Hp=0;
            var replacement=Fixture("sym_amp",2,0);
            replacement.Parts.Add("photoskin");
            replacement.Parts.Add("quarantine");
            Step(32);
            Assert.AreEqual(0,e.StalledShots);
            Step(64);
            Assert.AreEqual(2,e.StalledShots);
            replacement.Hp=0;
            Step();
            Assert.AreEqual(0,e.StalledShots);
            Assert.Less(e.ColF,2.99);
        }

        [Test]
        public void AcidUsesThePreviewedImpactForDamagePoolAndCueEvenWhenItMisses()
        {
            foreach(bool heavy in new[]{false,true})
            foreach(bool occupied in new[]{false,true})
            {
                Start();
                var aimed=Fixture("ark_oil",2,2);
                var other=occupied ? Fixture("ark_oil",3,2) : null;
                var tower=Fixture("gravity_controller",3,4);
                var e=s.SpawnVariant("acid_spitter",heavy ? Strain.Mass : Strain.Base,2,5);
                e.AttackCooldown=0;
                uint state=s.RngState;
                int row=heavy ? 2 : 3;
                for(int i=0;i<2;i++)
                {
                    Assert.IsTrue(s.ReadAcidAim(e,out int r,out int c,out bool diverted,out int gate));
                    Assert.AreEqual(row,r);
                    Assert.AreEqual(2,c);
                    Assert.AreEqual(!heavy,diverted);
                    Assert.AreEqual(0,gate);
                    Assert.AreEqual(0,e.GateShot);
                    Assert.AreEqual(state,s.RngState);
                    Assert.AreEqual(0,s.AcidCells.Count);
                }
                var events=new List<BattleCue>();
                s.Presented+=cue=>{ if (cue.Type==BattleCueType.Acid) events.Add(cue); };
                Step();
                Assert.AreEqual(heavy,aimed.Hp<aimed.MaxHp);
                if (other!=null) Assert.AreEqual(!heavy,other.Hp<other.MaxHp);
                Assert.AreEqual(heavy ? aimed.Id : other?.Id ?? 0,events.Single().Target);
                Assert.AreEqual(2-row,events.Single().Z);
                Assert.AreEqual(0,events.Single().AimZ);
                Assert.AreEqual(row,s.AcidCells.Single().Row);
                Assert.AreEqual(2,s.AcidCells.Single().Col);
                Assert.AreEqual(!heavy && !occupied,e.CloseAfterMiss);
                if (e.CloseAfterMiss)
                {
                    Step(8);
                    Assert.Less(e.ColF,4.95);
                    Assert.Greater(e.AttackCooldown,0);
                    Step(110);
                    Assert.Greater(e.BlockedTime,0);
                    Assert.Less(tower.Hp,tower.MaxHp);
                    Assert.IsFalse(e.CloseAfterMiss);
                    Assert.IsFalse(s.ReadAcidAim(e,out _,out _,out _,out _),"melee does not show a ranged landing");
                    Step(95);
                    Assert.IsFalse(e.Alive);
                }
            }
        }

        [Test]
        public void WeaverConvertsActualDamageAndIgnoresExcessOverkill()
        {
            Start();
            var w=CanonicalSimulation.CreateSandbox("weaver").SandboxUnit;
            w.Id=s.NextEntityId++; w.Row=2; w.Col=2; w.VineCooldown=0;
            s.Units.Add(w);
            var e=s.SpawnEnemyAt("crawler",2,3,200);
            e.Speed=0; e.MarkAmount=.3; e.MarkTimer=5;
            double hp=e.Hp;
            Step();
            Assert.Greater(hp-e.Hp,w.Damage);
            Assert.AreEqual((hp-e.Hp)*.5,w.VineSpring,.0001);
            double old=w.VineSpring;
            e.Hp=2; e.VineAttackTimer=0;
            Step();
            Assert.IsFalse(e.Alive);
            Assert.AreEqual(old+1,w.VineSpring,.0001);
            for(int i=0;i<4;i++)
            {
                Assert.IsTrue(s.ReadVines(2,2,out int cells,out int count,out double spring,out double cap));
                Assert.AreEqual(25,cells);
                Assert.AreEqual(1,count);
                Assert.AreEqual(old+1,spring,.0001);
                Assert.AreEqual(w.MaxHp,cap);
            }
            Assert.IsFalse(s.ReadVines(-1,2,out _,out _,out _,out _));
            Assert.AreEqual(old+1,w.VineSpring,.0001);
        }

        [Test]
        public void ForgeUsesTimedRemainsAndCanBeDemolished()
        {
            Start(true);
            var smith=s.SpawnVariant("mod_forger",Strain.Terrain,2,4);
            smith.ForgeTimer=.01; smith.Speed=0;
            var body=new Corpse {Row=2,Col=3,Life=20,MaxLife=20};
            s.Corpses.Add(body); Step();
            Assert.IsEmpty(s.Corpses);
            Assert.Greater(s.Cells[2,3].OutpostUntil,s.Time);
            var m=s.SpawnVariant("crawler",Strain.Base,2,3.45);
            m.Speed=0;
            Step(5);
            Assert.IsNotEmpty(m.ForgedMods);
            Assert.AreEqual("M",Workshop.Side(m.ForgedMods[0]));
            double before=s.Energy;
            Assert.IsTrue(b.Issue(Order.Excise,2,3));
            Assert.AreEqual(0,s.Cells[2,3].OutpostUntil);
            Assert.AreEqual(18,before-s.Energy,.0001);
            Assert.IsFalse(b.Issue(Order.Excise,2,3));
        }

        [Test]
        public void ForgeArmorContinuesDuringStunAndEconomyOnlyStealsBasics()
        {
            Start();
            var quick=s.SpawnVariant("mod_forger",Strain.Scale,0,3);
            var instant=s.SpawnVariant("mod_forger",Strain.Extreme,0,3);
            Assert.Less(instant.ForgeTimer,quick.ForgeTimer);
            Assert.AreEqual(3,quick.ForgeCapacity);
            var tank=s.SpawnVariant("mod_forger",Strain.Armor,2,4);
            var thief=s.SpawnVariant("mod_forger",Strain.Economy,4,4);
            var a=s.SpawnVariant("crawler",Strain.Base,2,4);
            tank.StunTimer=thief.StunTimer=2;
            tank.ForgeTimer=thief.ForgeTimer=.01;
            s.Warehouse.Clear(); s.Warehouse.AddRange(new[]{"frame_g",Workshop.GeneTag,"arc_coil"});
            Step();
            Assert.IsTrue(a.ForgedBirth);
            Assert.AreEqual(3,s.Warehouse.Count);
            thief.StunTimer=0;
            Step();
            CollectionAssert.AreEqual(new[]{"frame_g",Workshop.GeneTag},s.Warehouse);
            CollectionAssert.Contains(thief.Inherited,"arc_coil");
        }

        [Test]
        public void ForgeOverloadsTheMinorityAndRecyclingRequiresACorpse()
        {
            Start();
            var mixed=s.SpawnVariant("mod_forger",Strain.Stability,0,3);
            var recipient=s.SpawnVariant("crawler",Strain.Base,0,4);
            recipient.Inherited.Add("photoskin");
            var recycler=s.SpawnVariant("mod_forger",Strain.Process,4,4);
            mixed.ForgeTimer=recycler.ForgeTimer=.01;
            Step();
            Assert.AreEqual(2,recipient.Inherited.Count);
            Assert.AreEqual("M",Workshop.Side(recipient.Inherited.Last()));
            Assert.Greater(recipient.StunTimer,0);
            Assert.AreEqual(0,recycler.InfusedUntil);
            s.Corpses.Add(new Corpse{Row=4,Col=3,Life=20,MaxLife=20});
            recycler.ForgeTimer=.01; Step();
            Assert.Greater(recycler.InfusedUntil,s.Time);
            Assert.IsTrue(s.Cells[4,3].Prion);
        }

        [Test]
        public void ArmoredRootsReigniteOnlyAfterClearingAndRespectSeals()
        {
            Start();
            Put("sym_amp",0,0);
            var root=s.SpawnVariant("blightlord",Strain.Armor,2,4);
            root.RotTimer=0; root.Speed=0; Step();
            var cell=s.Cells[1,4]; Assert.IsTrue(cell.Prion);
            root.RotTimer=100; Step(130);
            Assert.Less(cell.Rekindle,0);
            Put("purge_spore",1,4);
            Assert.IsFalse(cell.Prion);
            Assert.AreEqual(s.Time+3,cell.Rekindle,.00001);
            Step(70); Assert.IsTrue(cell.Prion);
            root.RotTimer=0; Step();
            Put("ark_oil",2,0);
            Put("ark_barrage",3,4); Step(70);
            Assert.IsFalse(s.Cells[3,4].Prion);
        }

        [Test]
        public void DiveUsesCooldownEvenAcrossMultipleFrames()
        {
            Start(); Put("ark_oil",0,0);
            var a=Put("ark_infantry",2,3); a.Cooldown=50;
            var wing=s.SpawnVariant("wing",Strain.Stability,2,3.4);
            wing.Speed=.1; wing.SkillAt=0;
            double hp=a.Hp;
            Step();
            Assert.AreEqual(hp-wing.Damage,a.Hp,.001);
            Assert.AreEqual(22,a.Instability,.01);
            Step(11);
            Assert.AreEqual(1,wing.Signals.Attacks);
            Assert.Greater(a.Hp,hp-wing.Damage);
        }

        [Test]
        public void ShadeHasAVisibleWindowAndMimicBlocksUntilItsPoseEnds()
        {
            Start(); Put("ark_oil",0,0);
            var shade=s.SpawnVariant("shade",Strain.Mass,3,5); shade.Speed=0;
            Assert.IsTrue(shade.Cloaked(.5));
            Assert.IsFalse(shade.Cloaked(2.1));
            var echo=s.SpawnVariant("mimic",Strain.Terrain,0,1.2); echo.SkillAt=0;
            Step();
            Assert.IsTrue(echo.MimicBlock(s.Time));
            Assert.IsFalse(s.CanPlay("ark_infantry",0,1).Ok);
            Step(42);
            Assert.IsFalse(echo.MimicBlock(s.Time));
            Assert.IsTrue(s.CanPlay("ark_infantry",0,1).Ok,s.CanPlay("ark_infantry",0,1).ToString());
        }

        [Test]
        public void GateClosingBreaksRemoteParasitismAndCutsOffShots()
        {
            Start();
            Put("space_accumulator",0,0);
            var a=Put("protocol_tower",1,4);
            var d=Put("protocol_tower",3,1);
            Assert.IsTrue(s.LinkGate(a.Id,2,0));
            Assert.IsTrue(s.LinkGate(d.Id,2,0));
            Step(24);
            var e=s.SpawnVariant("parasite",Strain.Space,1,4.9);
            var acid=s.SpawnVariant("acid_spitter",Strain.Space,1,4.9);
            Fixture("ark_oil",4,0);
            Crowd();
            acid.AttackCooldown=0; acid.Speed=0;
            Assert.IsTrue(s.ReadAcidAim(acid,out int r,out int c,out bool shifted,out int gate));
            Assert.AreEqual(3,r);
            Assert.AreEqual(1,c);
            Assert.AreEqual(a.Id,gate);
            Assert.IsFalse(shifted);
            Assert.AreEqual(0,acid.GateShot);
            BattleCue shot=default;
            s.Presented+=x=>{ if(x.Type==BattleCueType.Acid) shot=x; };
            Step();
            Assert.IsTrue(shot.ThroughGate);
            Assert.AreEqual(1.5,shot.AimX);
            Assert.AreEqual(1,shot.AimZ);
            Assert.AreEqual(-1.5,shot.ExitX);
            Assert.AreEqual(-1,shot.ExitZ);
            Assert.AreEqual(d.Id,e.Captive);
            Assert.AreEqual(0,e.HostMass);
            Assert.IsTrue(s.AcidCells.Exists(x=>x.Row==3));
            s.Cells[1,4].JamUntil=s.Time+5;
            Step(2);
            Assert.AreEqual(0,s.OpenGates);
            Assert.AreEqual(0,e.Captive);
        }

        [Test]
        public void MarkAndResistanceAreAppliedExactlyOnce()
        {
            double Damage(Strain strain,bool marked)
            {
                Start(); Put("ark_oil",0,0);
                var e=s.SpawnVariant("wallbreaker",strain,2,4.1);
                e.Hp=e.MaxHp=5000;
                if (marked) { e.MarkTimer=10; e.MarkAmount=.3; }
                Assert.AreEqual(marked && strain!=Strain.Armor ? .3 : 0,CanonicalSimulation.MarkBonus(e),.0001);
                Put("ark_barrage",2,4);
                return 5000-e.Hp;
            }
            var baseline=Damage(Strain.Base,false);
            Assert.Greater(baseline,0);
            Assert.AreEqual(1.3*baseline,Damage(Strain.Base,true),.001);
            Assert.AreEqual(baseline,Damage(Strain.Armor,true),.001);
        }

        [Test]
        public void StunCannotInterruptTheSilencerAndViralContactResumesAfterDisengaging()
        {
            Start(true);
            Put("space_accumulator",0,0);
            var silent=s.SpawnVariant("silencer",Strain.Armor,2,4);
            silent.Hp=3000;
            Put("emp_beacon",2,4);
            Assert.AreEqual(0,silent.StunTimer);
            var biter=s.SpawnVariant("biter",Strain.Base,0,3);
            biter.Guarded=27;
            Step();
            Assert.AreEqual(0,biter.Guarded);
        }

        [Test]
        public void MirrorPreviewFollowsTheAnchorAndNeverCreatesAnExtraUnit()
        {
            Start(); Put("space_accumulator",0,0);
            Put("protocol_tower",1,2);
            var path=new List<MirrorSegment>();
            double before=s.Energy; int count=s.Units.Count;
            Assert.AreEqual(1,s.PreviewMirror(path,2,2,false));
            Assert.AreEqual(count,s.Units.Count);
            Assert.AreEqual(before,s.Energy);
            Assert.IsEmpty(s.Mirrors);
            Put("phase_anchor",2,2);
            CollectionAssert.AreEqual(path,s.Mirrors);
            Assert.AreEqual(3,s.Mirrors[0].Depth);
            Assert.IsFalse(s.CanPlay("phase_anchor",1,1).Ok);
        }

        [Test]
        public void AProjectileCanHitOnlyTheReflectionAndUsesItsActualCoordinates()
        {
            Start();
            Put("ark_oil",0,0);
            var shooter=Put("ark_infantry",1,1);
            Assert.IsTrue(s.TurnEdge(0,1));
            Put(Workshop.Mirror,1,3);
            var victim=s.SpawnVariant("crawler",Strain.Base,2,3);
            victim.Hp=victim.MaxHp=1; victim.Speed=0;
            var cues=new List<BattleCue>(); s.Presented+=cues.Add;
            shooter.Cooldown=0; Step(12);
            var launch=cues.First(x=>x.Type==BattleCueType.Launch);
            var hit=cues.First(x=>x.Type==BattleCueType.Impact);
            Assert.IsTrue(launch.AtImage && hit.AtImage);
            Assert.AreEqual(1,launch.AimZ);
            Assert.AreEqual(launch.AimZ,hit.Z);
            Assert.AreEqual(launch.Projectile,hit.Projectile);
            Assert.AreEqual(1,s.StatLinkedKills);
            Assert.AreEqual(1,s.StatKills);
            Assert.IsFalse(s.Enemies.Contains(victim));
            Assert.IsNull(s.ImageOf(victim.Id));
        }

        [Test]
        public void NodeDamageAndPreviewUsePowerRangeAndTheActualImage()
        {
            Start(); Put("space_accumulator",0,0);
            var a=Put("protocol_tower",2,1);
            var bNode=Put("protocol_tower",2,5);
            var cues=new List<BattleCue>();
            s.Presented+=c=>{ if (c.Type==BattleCueType.NodeHit) cues.Add(c); };
            s.Cells[2,3].Shard=2;
            var target=s.SpawnVariant("gearhost",Strain.Base,3,3);
            target.Speed=0;
            double hp=target.Hp;
            Step(4);
            Assert.AreEqual(0,cues.Count);
            Step();
            Assert.AreEqual(0,s.OpenGates);
            Assert.IsTrue(s.NodeLink(a,bNode));
            Assert.AreEqual(1,cues.Count);
            Assert.AreEqual(a.Id,cues[0].Source);
            Assert.AreEqual(target.Id,cues[0].Target);
            Assert.IsTrue(cues[0].AtImage);
            Assert.AreEqual(s.BeamPower(a,a.ObsScatter || bNode.ObsScatter),hp-target.Hp,.0001);
            Assert.AreEqual(6.5,s.BeamPower(a,false));
            Assert.AreEqual(15,s.BeamPower(bNode,true));
            Step(4);
            Assert.AreEqual(1,cues.Count);
            Step();
            Assert.AreEqual(2,cues.Count);
            bNode.EnergyActive=false;
            Assert.IsFalse(s.NodeLink(a,bNode));
            bNode.EnergyActive=true;
            bNode.Col=10;
            Assert.IsFalse(s.NodeLink(a,bNode));
            a.SynergyLevel=4;
            Assert.IsTrue(s.NodeLink(a,bNode));
            bNode.Hp=0;
            Assert.IsFalse(s.NodeLink(a,bNode));
        }

        [Test]
        public void HighEnergyRequiresAnotherNodeOrAnExternalSource()
        {
            Start(); Put("space_accumulator",0,0);
            var first=Put("protocol_tower",2,0);
            Step(); Assert.IsFalse(first.ObsHigh);
            var second=Put("protocol_tower",2,1);
            Step(); Assert.IsTrue(first.ObsHigh && second.ObsHigh);
            second.Hp=0;
            Step(2); Assert.IsFalse(first.ObsHigh);
        }

        [Test]
        public void ReflectedHandsFollowTheLiveSourceAndChangeOnlyThePointOfContact()
        {
            Start(); Put("space_accumulator",0,0); Put("protocol_tower",0,2);
            var observer=Put("gravity_well",2,1);
            observer.Genes=1; observer.Cooldown=0;
            Assert.IsTrue(s.TurnEdge(0,1));
            Put(Workshop.Mirror,2,4);
            var e=s.SpawnVariant("wallbreaker",Strain.Chirality,3,4);
            e.Speed=0; e.Hand=1;
            Step();
            var copy=s.ImageOf(e.Id);
            Assert.IsNotNull(copy);
            Assert.AreEqual(1,copy.Depth);
            Assert.AreEqual(1,copy.SourceHand);
            Assert.AreEqual(-1,copy.Hand);
            Assert.AreEqual(2,copy.Lane);
            Assert.IsTrue(copy.Surface.Fragment);
            Assert.AreEqual(.5,CanonicalSimulation.ControlFactor(e,observer));
            Assert.AreEqual(1,CanonicalSimulation.ControlFactor(e,observer,target:copy));
            Assert.AreEqual(100-5*e.Resistance,e.Stability,1e-6);
            e.Hand=-1;
            Assert.AreEqual(1,copy.Hand);
            Assert.AreEqual(.5,CanonicalSimulation.ControlFactor(e,observer,target:copy));
            e.Hand=2; Assert.AreEqual(2,copy.Hand);
            e.Hand=0; Assert.AreEqual(0,copy.Hand);
        }

        [Test]
        public void SingleLockUsesTheHandAtTheImageAndDualLockKeepsBoth()
        {
            double Shot(int lockLevel,int hand)
            {
                Start(); Put("space_accumulator",0,0); Put("protocol_tower",0,2);
                var eye=Put("observer",2,1);
                eye.Genes=1; eye.Lock=lockLevel; eye.Fused=true; eye.Cooldown=0;
                Assert.IsTrue(s.TurnEdge(0,1));
                Put(Workshop.Mirror,2,4);
                var e=s.SpawnVariant("crawler",Strain.Base,3,4);
                e.Speed=0; e.Hand=hand; e.Hp=e.MaxHp=2000;
                Step();
                Assert.IsNotNull(s.ImageOf(e.Id));
                Assert.AreEqual(1,eye.Signals.Attacks);
                Assert.AreEqual(hand,e.Hand);
                return 2000-e.Hp;
            }
            double match=Shot(1,1),miss=Shot(1,-1);
            Assert.Greater(miss,0);
            Assert.AreEqual(miss*1.55,match,1e-5);
            Assert.AreEqual(Shot(2,-1),Shot(2,1),1e-5);
        }

        [Test]
        public void ProjectionSilencerResistsFrequencyAndOtherTargetsLoseFiveOnce()
        {
            Start(); Put("space_accumulator",0,0); Put("protocol_tower",0,2);
            var observer=Put("gravity_well",2,1);
            Assert.IsTrue(s.TurnEdge(0,1));
            Put(Workshop.Mirror,2,4);
            var e=s.SpawnVariant("silencer",Strain.Space,3,4);
            e.Speed=0; observer.Cooldown=0;
            Step();
            Assert.AreEqual(100,e.Stability);
            e.Hp=0;
            var next=s.SpawnVariant("crawler",Strain.Base,3,4);
            observer.Cooldown=0; Step();
            Assert.AreEqual(95,next.Stability);
        }

        [Test]
        public void ProjectedFrequencyShotDistinguishesBodyFromImage()
        {
            ShotFromImage(CampaignRun.FrontierRules,false,95,false);
            ShotFromImage(CampaignRun.FrontierRules,true,100,true);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.ThirdFieldRules)]
        public void EarlierProjectedFrequencyShotsKeepSilencerBodyImmunity(string rules)
        {
            ShotFromImage(rules,false,100,false);
            ShotFromImage(rules,true,100,false);
        }

        void ShotFromImage(string rules,bool targetImage,int stability,bool showResistance)
        {
            Start();
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",true));
            s=b.Sim; s.Energy=5000;
            Put("space_accumulator",0,0);
            Put("protocol_tower",0,2);
            var observer=Put("gravity_well",2,1);
            observer.Cooldown=10; // Only the reflected observer can shoot on this step.
            Assert.IsTrue(s.TurnEdge(0,1));
            Put(Workshop.Mirror,2,1);
            Put(Workshop.Mirror,2,5);
            var e=s.SpawnVariant("silencer",Strain.Space,targetImage ? 2 : 3,5);
            e.Speed=0;
            var cues=new List<BattleCue>();
            s.Presented+=cues.Add;
            Step();
            Assert.AreEqual(3,s.ImageOf(observer.Id).Lane);
            Assert.AreEqual(targetImage ? 3 : 2,s.ImageOf(e.Id).Lane);
            var shot=cues.Single(x=>x.Type==BattleCueType.Mirror && x.Source==observer.Id && x.Target==e.Id);
            Assert.IsTrue(shot.FromImage);
            Assert.AreEqual(targetImage,shot.AtImage);
            Assert.AreEqual(stability,e.Stability,1e-6);
            Assert.AreEqual(showResistance ? 1 : 0,cues.Count(x=>x.Type==BattleCueType.Resist &&
                x.Source==observer.Id && x.Target==e.Id && x.FromImage && x.AtImage));
        }

        [Test]
        public void CrossingAFragmentFlipsAnInfantryUnitExactlyOnce()
        {
            Start(); Put("ark_oil",0,0);
            var a=Put("ark_infantry",2,1);
            s.Warehouse.Add("nerve");
            Assert.IsTrue(b.Issue(Order.Equip,2,1,card:"nerve"),s.LastError);
            Put(Workshop.Mirror,2,2);
            int before=a.Hand; Assert.AreNotEqual(0,before);
            Assert.IsTrue(s.OrderUnitMove(a.Id,2,4),s.LastError);
            Step(100);
            Assert.AreEqual(-before,a.Hand);
            Assert.AreEqual(1,s.StatFlips);
        }

        [Test]
        public void EveryAxisHasAReachableEncounter()
        {
            var kinds=new HashSet<string>();
            for(uint seed=0;seed<26;seed++)
            {
                var ledger=new ResearchLedger { outside=true };
                var run=CampaignRun.Start("chaos",true,seed,ledger.Prepare());
                var sim=run.Sim;
                for(int wave=1;wave<=34;wave++)
                {
                    Assert.IsTrue(run.Issue(Order.EarlyStart));
                    foreach(var x in sim.SpawnQueue)
                    {
                        if (wave<=10) Assert.AreEqual(Strain.Base,x.Strain);
                        if (x.Strain!=Strain.Base) kinds.Add(x.Type+"/"+x.Strain);
                    }
                    sim.SpawnQueue.Clear(); sim.Enemies.Clear(); run.Step();
                }
            }
            foreach(var t in Threat.All)
                for(int i=1;i<=11;i++) Assert.IsTrue(kinds.Contains(t.Key+"/"+(Strain)i),t.Key+"/"+(Strain)i);
        }
    }
}
