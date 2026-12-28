using System.Collections.Generic;
using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public sealed class GateEncounterTests
    {
        CampaignRun battle;
        CanonicalSimulation sim;
        CanonicalUnit inlet, outlet;
        readonly List<BattleCue> events=new List<BattleCue>();

        CanonicalUnit Put(string key,int r,int c)
        {
            sim.Slot(key).Cooldown=0;
            Assert.IsTrue(battle.Issue(Order.Deploy,r,c,card:key),key+" "+sim.LastError);
            return sim.UnitAtCell(r,c);
        }

        void Prepare(string rules=CampaignRun.FrontierRules)
        {
            battle=CampaignRun.Start("chaos",true,42,new Deployment());
            battle.rules=rules;
            Assert.IsTrue(battle.Restore("chaos",true));
            sim=battle.Sim;
            sim.Energy=5000; sim.PrepRemaining=200;
            Put("space_accumulator",0,0);
            events.Clear();
            sim.Presented+=events.Add;
        }

        void Step(int n=1)
        {
            for(int i=0;i<n;i++) battle.Step();
        }

        void Connect(bool directed=false,bool reverse=false)
        {
            inlet=Put("protocol_tower",1,4);
            outlet=Put("protocol_tower",3,1);
            var first=directed ? reverse ? Order.GateExit : Order.GateEntrance : Order.LinkGate;
            var second=directed ? reverse ? Order.GateEntrance : Order.GateExit : Order.LinkGate;
            Assert.IsTrue(battle.Issue(first,2,0,inlet.Id),sim.LastError);
            Assert.IsTrue(battle.Issue(second,2,0,outlet.Id),sim.LastError);
            Step(24);
            Assert.AreEqual(2,sim.OpenGates);
            events.Clear();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SpaceCapacitorCrossesAnActiveEntranceAndDetonatesOnTheExitStep(bool directed)
        {
            Prepare(); Connect(directed);
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,5.4);
            double before=inlet.Hp,after=outlet.Hp;
            Step(18);
            StringAssert.Contains("出口",e.Profile.At(e.Variant,sim).Benefit);
            int tick=battle.ticks;
            Assert.IsFalse(sim.FuseContact(e,out var gate));
            Assert.IsNotNull(gate);
            Assert.AreEqual(outlet,sim.Other(gate).Node);
            Assert.AreEqual(tick,battle.ticks);
            for(int i=0;i<42 && !e.Transited;i++) Step();
            Assert.IsTrue(e.Transited);
            Assert.IsTrue(e.Detonated);
            Assert.AreEqual(1,sim.StatCrossings);
            Assert.AreEqual(3,e.Row);
            Assert.AreEqual(2,e.ColF);
            Assert.AreEqual(before,inlet.Hp);
            Assert.AreEqual(after-135,outlet.Hp,1e-6);
            Assert.AreEqual(1,events.Count(x=>x.Type==BattleCueType.Gate));
            Assert.AreEqual(1,events.Count(x=>x.Type==BattleCueType.Pulse));
            Assert.Less(events.FindIndex(x=>x.Type==BattleCueType.Gate),events.FindIndex(x=>x.Type==BattleCueType.Pulse));
            var burst=events.Single(x=>x.Type==BattleCueType.Pulse);
            Assert.IsTrue(burst.Hostile);
            Assert.AreEqual(1,burst.BlastRadius);
            Assert.AreEqual(-1,burst.X);
            Assert.AreEqual(-1,burst.Z);
            double hp=outlet.Hp;
            Step(30);
            // Chaos includes plant healing at 3 HP/s. A spent fuse must not hit again.
            Assert.AreEqual(hp+4.5,outlet.Hp,1e-6);
            Assert.AreEqual(1,events.Count(x=>x.Type==BattleCueType.Pulse));
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        public void ExistingTapesKeepTheEarlierDetonationPoint(string rules)
        {
            Prepare(rules); Connect();
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,5.4);
            double before=inlet.Hp,after=outlet.Hp;
            StringAssert.Contains("原地蓄压",e.Profile.At(e.Variant,sim).Benefit);
            Step(60);
            Assert.IsFalse(e.Transited);
            Assert.IsTrue(e.Detonated);
            Assert.Less(inlet.Hp,before);
            Assert.AreEqual(after,outlet.Hp);
        }

        [TestCase(false,false)]
        [TestCase(false,true)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void ExitReflectionUsesTheDestinationSurfaceOnlyAndNeverStacks(bool inletShard,bool outletShard)
        {
            Prepare(); Connect(true);
            var secondary=Put("protocol_tower",1,2);
            if (inletShard) sim.Cells[1,4].Shard=1;
            if (outletShard) sim.Cells[2,2].Shard=2;
            Step();
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,4.505);
            events.Clear();
            Assert.IsTrue(sim.PredictBlast(e,out var target));
            Assert.AreEqual(3,target.Row);
            Assert.AreEqual(2,target.Col);
            Assert.AreEqual(2,target.Channel);
            Assert.AreEqual(outletShard,target.Reflected);
            if (outletShard)
            {
                Assert.AreEqual(2,target.MirrorRow);
                Assert.AreEqual(2,target.MirrorCol);
            }
            Step();
            Assert.IsTrue(e.Detonated);
            Assert.IsTrue(e.Transited);
            Assert.AreEqual(165,outlet.Hp,1e-6);
            Assert.AreEqual(300,inlet.Hp,1e-6);
            Assert.AreEqual(outletShard ? 266.25 : 300,secondary.Hp,1e-6);
            Assert.AreEqual(1,events.Count(c=>c.BlastRadius!=0 && !c.FromImage));
            Assert.AreEqual(outletShard ? 1 : 0,events.Count(c=>c.BlastRadius!=0 && c.FromImage));
            if (outletShard)
            {
                var wave=events.Single(c=>c.BlastRadius!=0 && c.FromImage);
                Assert.IsTrue(wave.Hostile && wave.EnemySource);
                Assert.AreEqual(e.Id,wave.Source);
                Assert.AreEqual(-1,wave.X);
                Assert.AreEqual(0,wave.Z);
                Assert.AreEqual(wave.X,wave.FromX);
                Assert.AreEqual(wave.Z,wave.FromZ);
            }
            Assert.IsFalse(sim.PredictBlast(e,out _));
        }

        [TestCase(CampaignRun.FrontierRules,true,true)]
        [TestCase(CampaignRun.FrontierRules,true,false)]
        [TestCase(CampaignRun.FrontierRules,false,true)]
        [TestCase(CampaignRun.SecondFieldRules,true,true)]
        [TestCase(CampaignRun.FirstFieldRules,true,true)]
        public void OrdinaryFuseRechecksTheMirrorWhenItExpires(string rules,bool atStart,bool onImpact)
        {
            Prepare(rules);
            var main=Put("protocol_tower",1,4);
            var side=Put("protocol_tower",3,5);
            sim.Cells[1,5].Shard=atStart ? 2 : 0;
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,4.98);
            Step(7);
            bool current=rules==CampaignRun.FrontierRules;
            Assert.IsTrue(sim.PredictBlast(e,out var early));
            Assert.AreEqual(atStart && current,early.Reflected);
            Assert.AreEqual(0,early.Channel);
            sim.Cells[1,5].Shard=onImpact ? 2 : 0;
            Step(3);
            Assert.IsTrue(sim.PredictBlast(e,out var late));
            Assert.AreEqual(onImpact && current,late.Reflected);
            for(int i=0;i<20 && !e.Detonated;i++) Step();
            Assert.IsTrue(e.Detonated);
            Assert.AreEqual(165,main.Hp,1e-6);
            Assert.AreEqual(onImpact && current ? 266.25 : 300,side.Hp,1e-6);
            Assert.AreEqual(onImpact && current ? 2 : 1,events.Count(c=>c.BlastRadius>0));
        }

        [Test]
        public void OtherFusesRemainSingleAndKillingTheSourceCancelsBothWarnings()
        {
            Prepare();
            Put("protocol_tower",1,4);
            sim.Cells[1,5].Shard=2;
            var baseCharge=sim.SpawnVariant("capacitor",Strain.Base,1,4.98);
            var space=sim.SpawnVariant("capacitor",Strain.Space,1,4.98);
            Step(2);
            Assert.IsTrue(sim.PredictBlast(baseCharge,out var original));
            Assert.IsFalse(original.Reflected);
            Assert.IsTrue(sim.PredictBlast(space,out var reflected));
            Assert.IsTrue(reflected.Reflected);
            space.Hp=0;
            Assert.IsFalse(sim.PredictBlast(space,out _));
            Step(23);
            Assert.IsFalse(space.Detonated);
            Assert.IsTrue(baseCharge.Detonated);
            Assert.AreEqual(1,events.Count(x=>x.BlastRadius>0));
        }

        [TestCase("prototype")]
        [TestCase("jam")]
        [TestCase("reverse")]
        [TestCase("defender")]
        public void AClosedRouteOrAnotherDefenderStillTriggersLocalDetonation(string mode)
        {
            Prepare(); Connect(true,mode=="reverse");
            if(mode=="jam") sim.Cells[inlet.Row,inlet.Col].JamUntil=sim.Time+8;
            if(mode=="defender") Put("ark_oil",2,5);
            var e=sim.SpawnVariant("capacitor",mode=="prototype" ? Strain.Base : Strain.Space,1,5.4);
            double after=outlet.Hp;
            Step(60);
            Assert.IsTrue(e.Detonated);
            Assert.IsFalse(e.Transited);
            Assert.AreEqual(after,outlet.Hp);
            Assert.AreEqual(0,sim.StatCrossings);
        }

        [TestCase("crawler",.4)]
        [TestCase("gearhost",.4)]
        [TestCase("wallbreaker",.5)]
        [TestCase("biter",1)]
        public void ProjectionDamageUsesTheSpecificResistanceAndNeverKillsASpaceExecutioner(string type,double factor)
        {
            Prepare();
            var first=Put("protocol_tower",2,1);
            Put("protocol_tower",2,5);
            Assert.IsTrue(battle.Issue(Order.TurnEdge,0,1));
            Put(Workshop.Mirror,2,3);
            var e=sim.SpawnVariant(type,Strain.Space,3,3);
            e.Speed=0;
            double start=e.Hp;
            Step(5);
            var copy=sim.ImageOf(e.Id);
            Assert.IsNotNull(copy);
            Assert.AreEqual(2,copy.Lane);
            Assert.AreEqual(sim.BeamPower(first,false)*factor,start-e.Hp,1e-6);
            Assert.AreEqual(e.Damage*.25,sim.EchoPower(copy),1e-6);
            e.Hp=2;
            Step(5);
            if (type=="wallbreaker")
            {
                Assert.AreEqual(1,e.Hp);
                Assert.AreEqual(0,sim.StatLinkedKills);
            }
            else
            {
                Assert.IsFalse(e.Alive);
                Assert.AreEqual(1,sim.StatLinkedKills);
            }
        }

        [Test]
        public void JammingTheEntranceWhileApproachingCancelsThePrediction()
        {
            Prepare(); Connect(true);
            var e=sim.SpawnVariant("capacitor",Strain.Space,1,5.4);
            Step(20);
            Assert.IsFalse(sim.FuseContact(e,out var gate));
            Assert.AreEqual(2,gate.Number);
            sim.Cells[1,4].JamUntil=sim.Time+3;
            Step(2);
            Assert.AreEqual(0,sim.OpenGates);
            Assert.Greater(e.ArmAt,sim.Time);
            Step(30);
            Assert.IsTrue(e.Detonated);
            Assert.IsFalse(e.Transited);
        }

        [Test]
        public void FlightBypassesTheOpeningWhileTheVirusGainsSpeedAndTheExecutionerTakesPower()
        {
            double Energy(string key)
            {
                Prepare(); Connect(true);
                var e=sim.SpawnVariant(key,Strain.Space,1,4.505);
                double speed=sim.WalkSpeed(e);
                Step();
                if (key=="wing")
                {
                    Assert.AreEqual(1,e.Row);
                    Assert.IsFalse(e.Transited);
                }
                else
                {
                    Assert.AreEqual(3,e.Row);
                    Assert.IsTrue(e.Transited);
                    Assert.AreEqual(2,e.ColF);
                    if (key=="biter") Assert.AreEqual(speed*1.9,sim.WalkSpeed(e),1e-6);
                }
                return sim.Energy;
            }
            Energy("wing");
            Assert.AreEqual(5,Energy("biter")-Energy("wallbreaker"),1e-6);
        }

        [Test]
        public void ABlockedPortRecoversAfterItsLocalJam()
        {
            Prepare(); Connect(true);
            var root=sim.SpawnVariant("blightlord",Strain.Space,1,5.4);
            Step();
            Assert.AreEqual(0,sim.OpenGates);
            Assert.AreEqual(sim.Time+25,sim.Cells[1,4].JamUntil,1e-6);
            root.Hp=0;
            Step(498);
            Assert.AreEqual(0,sim.OpenGates);
            Step(3);
            Assert.AreEqual(2,sim.OpenGates);
        }

        [Test]
        public void ForgingIsLimitedToTheLifetimeOfTheCopy()
        {
            Prepare();
            sim.Cells[1,3].Shard=2;
            var e=sim.SpawnVariant("crawler",Strain.Base,2,3);
            var master=sim.SpawnVariant("mod_forger",Strain.Space,1,5);
            e.Speed=master.Speed=0;
            master.ForgeTimer=0;
            Step();
            var copy=sim.ImageOf(e.Id);
            Assert.IsNotNull(copy);
            Assert.AreEqual("arc_coil",copy.TemporaryPart);
            Assert.AreEqual(e.Damage*.65*1.4,sim.EchoPower(copy),1e-6);
            Assert.IsEmpty(e.Inherited);
            sim.Cells[1,3].Shard=0;
            Step(2);
            Assert.IsNull(sim.ImageOf(e.Id));
            sim.Cells[1,3].Shard=2;
            Step(2);
            var next=sim.ImageOf(e.Id);
            Assert.IsNotNull(next);
            Assert.IsNull(next.TemporaryPart);
            Assert.AreEqual(e.Damage*.65,sim.EchoPower(next),1e-6);
        }

        [Test]
        public void MirrorSwapWaitsTwelveSecondsAndStealthIsExposedByItsCopy()
        {
            Prepare();
            sim.Cells[1,3].Shard=2;
            var mimic=sim.SpawnVariant("mimic",Strain.Space,2,3);
            var shade=sim.SpawnVariant("shade",Strain.Space,2,3);
            mimic.Speed=shade.Speed=0;
            Step();
            Assert.AreEqual(1,mimic.Row);
            Assert.AreEqual(2,sim.ImageOf(mimic.Id).Lane);
            Assert.AreEqual(sim.Time+12,mimic.MirrorSwapped,1e-6);
            Assert.Greater(shade.RevealUntil,sim.Time);
            Assert.IsFalse(shade.Cloaked(sim.Time));
            Step(238);
            Assert.AreEqual(1,mimic.Row);
            Step(4);
            Assert.AreEqual(2,mimic.Row);
        }

        [TestCase(CampaignRun.SecondFieldRules,.65)]
        [TestCase(CampaignRun.FrontierRules,.25)]
        public void SplittingAtThePairSendsBothChildrenToTheExitWithoutAddingResistance(string rules,double scale)
        {
            Prepare(rules); Connect(true);
            sim.Cells[2,2].Shard=2;
            var mother=sim.SpawnVariant("fission",Strain.Space,1,4.8);
            StringAssert.Contains(scale==.65 ? "65%" : "25%",mother.Profile.At(mother.Variant,sim).Cost);
            mother.Hp=0;
            Step();
            Assert.AreEqual(2,sim.Enemies.Count);
            Assert.AreEqual(2,sim.StatCrossings);
            foreach (var child in sim.Enemies)
            {
                Assert.AreEqual(3,child.Row);
                Assert.AreEqual(2,child.ColF);
                Assert.AreEqual(Strain.Base,child.Variant);
                var copy=sim.ImageOf(child.Id);
                Assert.IsNotNull(copy);
                Assert.AreEqual(scale*child.Damage,sim.EchoPower(copy),1e-6);
            }
        }

        [TestCase(CampaignRun.SecondFieldRules,3,5)]
        [TestCase(CampaignRun.FrontierRules,4,6)]
        public void ABlastBetweenTileCentersRemembersEachVersionsTerrainRule(string version,int first,int last)
        {
            Prepare(version);
            Put("protocol_tower",1,4);
            var bomb=sim.SpawnVariant("capacitor",Strain.Terrain,1,4.98);
            Step(28);
            Assert.IsTrue(bomb.Detonated);
            for(int col=0;col<sim.Cols;col++)
                Assert.AreEqual(col>=first && col<=last,sim.Cells[1,col].JamUntil>sim.Time,"column "+col);
        }

        [TestCase(CampaignRun.SecondFieldRules,3,5)]
        [TestCase(CampaignRun.FrontierRules,4,6)]
        public void RightHandedResidueMatchesTheSavedBlastFootprint(string version,int first,int last)
        {
            Prepare(version);
            Put("protocol_tower",1,4);
            var charge=sim.SpawnVariant("capacitor",Strain.Chirality,1,4.998);
            for(int i=0;i<30 && !charge.Detonated;i++) Step();
            Assert.IsTrue(charge.Detonated);
            for(int col=0;col<sim.Cols;col++)
            {
                bool covered=col>=first && col<=last;
                Assert.AreEqual(covered,sim.Cells[1,col].Prion,"column "+col);
                Assert.AreEqual(covered ? 1 : 0,sim.Cells[1,col].Chirality,"column "+col);
            }
        }

        [TestCase(CampaignRun.SecondFieldRules,.65)]
        [TestCase(CampaignRun.FrontierRules,.25)]
        public void SpaceChildrenDealTheirOwnMirrorDamageEvenWithNoOpenGate(string version,double factor)
        {
            Prepare(version);
            var node=Put("protocol_tower",1,3);
            sim.Cells[1,3].Shard=2;
            var mother=sim.SpawnVariant("fission",Strain.Space,2,3);
            mother.Hp=0;
            Step();
            Assert.AreEqual(2,sim.Enemies.Count);
            Assert.AreEqual(0,sim.StatCrossings);
            var child=sim.Enemies.Single(x=>x.Row==2);
            var image=sim.ImageOf(child.Id);
            Assert.IsNotNull(image);
            Assert.AreEqual(1,image.Lane);
            Assert.AreEqual(child.Damage*factor,sim.EchoPower(image),1e-6);
            // Births occur after this step's mirror attacks. Isolate the first
            // reflected strike from the second child's ordinary melee attack.
            sim.Enemies.Single(x=>x!=child).StunTimer=1;
            Step();
            Assert.IsTrue(events.Any(x=>x.Type==BattleCueType.Mirror && x.FromImage &&
                x.Source==child.Id && x.Target==node.Id));
            Assert.AreEqual(node.MaxHp-child.Damage*factor,node.Hp,1e-6);
        }

        [Test]
        public void BurstBoundsIncludeHalfTilesAndClipAtTheBoardEdge()
        {
            Prepare();
            sim.BlastArea(0,2.5,1,out int top,out int left,out int bottom,out int right);
            Assert.AreEqual(0,top);
            Assert.AreEqual(1,left);
            Assert.AreEqual(1,bottom);
            Assert.AreEqual(4,right);
            sim.BlastArea(4,6.01,2,out top,out left,out bottom,out right);
            Assert.AreEqual(2,top);
            Assert.AreEqual(4,left);
            Assert.AreEqual(4,bottom);
            Assert.AreEqual(6,right);
        }
    }
}
