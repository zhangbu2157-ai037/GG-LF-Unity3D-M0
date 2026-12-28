using GeneGearSim.Canonical;
using NUnit.Framework;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public sealed class GraftingTests
    {
        CampaignRun run;
        CanonicalSimulation s;

        void Start(string version=CampaignRun.FrontierRules,string faction="chaos")
        {
            var plan=new Deployment {
                site=faction=="chaos" ? 0 : -1, serial=1,
                research=new[]{Workshop.GeneShop,Workshop.GeneTag,Workshop.MetalShop,Workshop.MetalTag}
            };
            bool endless=faction!="chaos";
            run=CampaignRun.Start(faction,endless,42,plan);
            run.rules=version;
            Assert.IsTrue(run.Restore(faction,endless));
            s=run.Sim;
            s.Warehouse.Clear();
            s.Energy=5000; s.PrepRemaining=500; s.PrionTimer=500;
        }
        CanonicalUnit Deploy(string id,int row,int col)
        {
            s.Slot(id).Cooldown=0;
            Assert.IsTrue(run.Issue(Order.Deploy,row,col,card:id),id+" "+s.LastError);
            return s.UnitAtCell(row,col);
        }
        void Fit(CanonicalUnit u,string part,bool remove=false)
        {
            if (!remove && !s.Warehouse.Contains(part)) s.Warehouse.Add(part);
            Assert.IsTrue(run.Issue(remove ? Order.Unequip : Order.Equip,u.Row,u.Col,card:part),s.LastError);
        }
        void Step(int count=1)
        {
            for(int i=0;i<count;i++) run.Step();
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void AnUntaggedNodeLosesTheExtraBeamReachOnlyInNewGames(string rules)
        {
            Start(rules);
            Deploy("space_accumulator",4,1);
            var a=Deploy("protocol_tower",0,0);
            Deploy("sym_amp",1,1);
            var b=Deploy("protocol_tower",1,8);
            Step();
            Assert.IsFalse(s.NodeLink(a,b));
            Fit(a,Workshop.GeneTag);
            Assert.AreEqual(1,a.SynergyLevel); Assert.IsTrue(s.NodeLink(a,b));
            Fit(a,Workshop.GeneTag,true);
            Assert.IsFalse(a.IsGene);
            Assert.AreEqual(s.CurrentField ? 0 : 1,a.SynergyLevel);
            Assert.AreEqual(!s.CurrentField,s.NodeLink(a,b));
            Step(100);
            Assert.AreEqual(!s.CurrentField,s.NodeLink(a,b));
        }

        [TestCase(CampaignRun.FirstFieldRules,"nerve",60,285)]
        [TestCase(CampaignRun.SecondFieldRules,"nerve",60,285)]
        [TestCase(CampaignRun.FrontierRules,"nerve",45,60)]
        [TestCase(CampaignRun.FirstFieldRules,"quarantine",240,300)]
        [TestCase(CampaignRun.SecondFieldRules,"quarantine",240,300)]
        [TestCase(CampaignRun.FrontierRules,"quarantine",96,60)]
        public void RepeatedRefitsCannotCreateHealthInNewGames(string rules,string part,int first,int final)
        {
            Start(rules);
            Deploy("ark_oil",0,0);
            var gun=Deploy("ark_infantry",0,1);
            gun.Hp=60;
            for(int i=0;i<3;i++)
            {
                Fit(gun,part);
                if (i==0) Assert.AreEqual(first,gun.Hp,.000001);
                Assert.AreEqual(part=="nerve" ? 225 : 480,gun.MaxHp);
                Fit(gun,part,true);
            }
            Assert.AreEqual(300,gun.MaxHp);
            Assert.AreEqual(final,gun.Hp,.000001);
            CollectionAssert.AreEqual(new[]{part},s.Warehouse);
        }

        CanonicalUnit MirroredInfantry(string rules,double damage,out CanonicalUnit anchor,bool scatter=false)
        {
            Start(rules);
            Deploy("ark_oil",0,0);
            var gun=Deploy("ark_infantry",1,1);
            Deploy("space_accumulator",4,0);
            Deploy("protocol_tower",0,1);
            anchor=Deploy("phase_anchor",1,2);
            Assert.IsTrue(run.Issue(Order.TurnEdge,col:1,id:anchor.Id),s.LastError);
            if (scatter) s.ShockFields.Add(new ShockField { Row=1,Col=2,Radius=1,ExpiresAt=30 });
            if (damage>0)
            {
                var enemy=s.SpawnEnemyAt("crawler",1,1.18,2000);
                enemy.Speed=0; enemy.Damage=damage;
                enemy.AttackCooldown=enemy.Interval=10;
            }
            Step();
            Assert.AreEqual(300,gun.Hp);
            return gun;
        }

        [TestCase(CampaignRun.FirstFieldRules,"nerve",92)]
        [TestCase(CampaignRun.SecondFieldRules,"nerve",92)]
        [TestCase(CampaignRun.FrontierRules,"nerve",69)]
        [TestCase(CampaignRun.FirstFieldRules,"quarantine",92)]
        [TestCase(CampaignRun.SecondFieldRules,"quarantine",92)]
        [TestCase(CampaignRun.FrontierRules,"quarantine",147.2)]
        public void WoundedProjectionKeepsItsOwnShareWhenHostRefits(string rules,string part,double expected)
        {
            var gun=MirroredInfantry(rules,20,out _);
            Assert.AreEqual(92,s.ImageOf(gun.Id).Health,1e-9);
            for(int i=0;i<3;i++)
            {
                Fit(gun,part);
                var copy=s.ImageOf(gun.Id);
                Assert.AreEqual(gun.MaxHp*.35,copy.Maximum);
                Assert.AreEqual(expected,copy.Health,1e-9);
                Assert.AreEqual(gun.MaxHp,gun.Hp);
                Fit(gun,part,true);
                Assert.AreEqual(92,s.ImageOf(gun.Id).Health,1e-9);
            }
        }

        [TestCase(0,78.75)]
        [TestCase(20,69)]
        public void RefittingWithPowerOffKeepsProjectedIntegrity(double damage,double expected)
        {
            var gun=MirroredInfantry(CampaignRun.FrontierRules,damage,out var anchor);
            Assert.NotNull(s.ImageOf(gun.Id));
            s.Energy=0;
            Assert.IsTrue(run.Issue(Order.TurnEdge,col:1,id:anchor.Id));
            Assert.IsNull(s.ImageOf(gun.Id));
            Fit(gun,"nerve");
            Assert.IsNull(s.ImageOf(gun.Id));
            s.Energy=5000;
            Assert.IsTrue(run.Issue(Order.TurnEdge,col:1,id:anchor.Id));
            Assert.AreEqual(expected,s.ImageOf(gun.Id).Health,1e-9);
        }

        [TestCase(CampaignRun.FirstFieldRules,false,61)]
        [TestCase(CampaignRun.SecondFieldRules,false,61)]
        [TestCase(CampaignRun.FrontierRules,false,60)]
        [TestCase(CampaignRun.FrontierRules,true,30)]
        public void ChangingHealthDoesNotEndProjectionRecoveryEarly(string rules,bool scatter,int steps)
        {
            var gun=MirroredInfantry(rules,200,out _,scatter);
            Assert.AreEqual(scatter ? 1.5 : 3,gun.ImageRecovery);
            Fit(gun,"nerve");
            Step(steps-1);
            Assert.Greater(gun.ImageRecovery,0);
            Assert.IsNull(s.ImageOf(gun.Id));
            Step();
            Assert.AreEqual(0,gun.ImageRecovery);
            Assert.AreEqual(78.75,s.ImageOf(gun.Id).Health);
        }

        [Test]
        public void ReversibleNeighbourBonusesPreserveSubunitHealth()
        {
            Start();
            var oil=Deploy("ark_oil",0,0);
            Deploy("sym_amp",1,1);
            var plant=Deploy("sprout",0,1);
            Assert.AreEqual(1,plant.SynergyLevel);
            plant.Hp=.4;
            double ratio=plant.Hp/plant.MaxHp;
            for(int n=0;n<20;n++)
            {
                Fit(oil,Workshop.GeneTag);
                Assert.AreEqual(2,plant.SynergyLevel);
                Assert.AreEqual(ratio,plant.Hp/plant.MaxHp,1e-10);
                Fit(oil,Workshop.GeneTag,true);
                Assert.AreEqual(.4,plant.Hp,1e-9);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BrokenShieldReleasesSporesOnlyOnGeneGraftedArkUnits(bool graft)
        {
            Start();
            Deploy("ark_oil",0,0);
            var gun=Deploy("ark_infantry",1,1);
            if (graft) Fit(gun,Workshop.GeneTag);
            gun.ShieldHp=gun.ShieldMax=3;
            var attacker=s.SpawnEnemyAt("crawler",1,1.12);
            var near=s.SpawnEnemyAt("crawler",2,2.3);
            var far=s.SpawnEnemyAt("crawler",3,2.3);
            attacker.Damage=10; attacker.AttackCooldown=0;
            Step();
            Assert.AreEqual(0,gun.ShieldHp);
            Assert.AreEqual(graft,attacker.SlowTimer>0);
            Assert.AreEqual(graft,near.SlowTimer>0);
            Assert.AreEqual(0,far.SlowTimer);
            if (graft) Assert.AreEqual(.45,near.SlowFactor,.0001);
        }

        [TestCase(false,true)]
        [TestCase(true,false)]
        [TestCase(true,true)]
        public void MetalGraftAddsOneLocalLevelAndOnlyArcsFromRoots(bool graft,bool root)
        {
            Start();
            Deploy("sym_amp",2,0);
            var plant=Deploy("sprout",2,1);
            if (graft) Fit(plant,Workshop.MetalTag);
            s.Cells[2,1].Terrain=root ? WebTerrain.Root : WebTerrain.Undefined;
            Assert.AreEqual(graft ? 1 : 0,plant.Level);
            Assert.AreEqual(0,s.ELevel);
            plant.Cooldown=0;
            var first=s.SpawnEnemyAt("crawler",2,2.4,1000);
            var near=s.SpawnEnemyAt("crawler",3,2.4,1000);
            var far=s.SpawnEnemyAt("crawler",4,3.5,1000);
            first.Speed=near.Speed=far.Speed=0;
            Step(25);
            Assert.Less(first.Hp,1000);
            Assert.AreEqual(graft && root,near.Hp<1000);
            Assert.AreEqual(1000,far.Hp);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ADeathDuringAGraftedMarkContributesForEightSeconds(bool expired)
        {
            Start();
            Deploy("space_accumulator",4,0);
            Deploy("protocol_tower",4,2);
            var observer=Deploy("observer",1,0);
            Fit(observer,Workshop.GeneTag);
            Deploy("sym_amp",2,0);
            var plant=Deploy("sprout",2,1);
            var enemy=s.SpawnEnemyAt("crawler",1,3,500);
            observer.Cooldown=0;
            Step();
            Assert.AreEqual(observer.Id,enemy.MarkSource);
            Assert.AreEqual(2,plant.SynergyLevel);
            if (expired) enemy.MarkTimer=0;
            enemy.Hp=0; Step(2);
            Assert.AreEqual(expired ? 2 : 3,plant.SynergyLevel);
            Step(160);
            Assert.AreEqual(2,plant.SynergyLevel);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ABeamWithAMetalEndpointSharesOnlyExistingShieldOnItsLine(bool graft)
        {
            Start();
            Deploy("space_accumulator",4,0);
            var first=Deploy("protocol_tower",2,0);
            var second=Deploy("protocol_tower",2,5);
            Deploy("ark_oil",0,0);
            var high=Deploy("ark_infantry",2,1);
            var low=Deploy("ark_infantry",2,3);
            var outside=Deploy("ark_infantry",1,2);
            if (graft) Fit(first,Workshop.MetalTag);
            high.ShieldHp=90; low.ShieldHp=10; first.ShieldHp=50;
            Step(5);
            Assert.IsTrue(s.NodeLink(first,second));
            Assert.AreEqual(0,s.ELevel);
            Assert.AreEqual(graft ? 3 : 2,s.GateCapacity);
            Assert.AreEqual(graft ? 50 : 90,high.ShieldHp);
            Assert.AreEqual(graft ? 50 : 10,low.ShieldHp);
            Assert.AreEqual(150,high.ShieldHp+low.ShieldHp+first.ShieldHp);
            Assert.AreEqual(0,outside.ShieldHp);
            if (graft)
            {
                Fit(first,Workshop.MetalTag,true);
                Step();
                Assert.AreEqual(2,s.GateCapacity);
            }
        }

        [Test]
        public void SameProtocolTagsOccupyASlotButDoNotAddAnotherLevel()
        {
            Start();
            var oil=Deploy("ark_oil",0,0);
            var amp=Deploy("sym_amp",1,0);
            var plant=Deploy("sprout",1,1);
            int count=plant.SynergyLevel;
            Fit(amp,Workshop.GeneTag);
            Fit(oil,Workshop.MetalTag);
            Assert.AreEqual(count,plant.SynergyLevel);
            Assert.AreEqual(0,oil.Level);
            Assert.AreEqual(1,oil.Hand);
            Assert.AreEqual(-1,amp.Hand);
        }

        [TestCase("ark_infantry",Workshop.GeneTag,"破盾","连线")]
        [TestCase("ark_infantry",Workshop.MetalTag,"不重复","局部 E")]
        [TestCase("sprout",Workshop.GeneTag,"不重复","破盾")]
        [TestCase("sprout",Workshop.MetalTag,"35%","平分")]
        [TestCase("sym_amp",Workshop.MetalTag,"局部 E","跳跃")]
        [TestCase("protocol_tower",Workshop.GeneTag,"0.25 格","标记期")]
        [TestCase("protocol_tower",Workshop.MetalTag,"0.25 秒","根系")]
        [TestCase("observer",Workshop.GeneTag,"8 秒","连线")]
        [TestCase("observer",Workshop.MetalTag,"局部 E","平分")]
        public void FittingPreviewOnlyDescribesTheSelectedHost(string host,string tag,string show,string omit)
        {
            var text=Workshop.Effect(tag,true,Workshop.Card(host));
            StringAssert.Contains(show,text);
            StringAssert.DoesNotContain(omit,text);
        }

        [Test]
        public void SingleProtocolCannotUseAResearchedTagOrConsumeItsInventory()
        {
            Start(faction:"human");
            var oil=Deploy("ark_oil",0,0);
            s.Warehouse.Add(Workshop.GeneTag);
            Assert.IsFalse(s.Forecast(oil,Workshop.GeneTag).Allowed);
            Assert.IsFalse(run.Issue(Order.Equip,0,0,card:Workshop.GeneTag));
            Assert.IsFalse(oil.IsGene);
            CollectionAssert.AreEqual(new[]{Workshop.GeneTag},s.Warehouse);
        }
    }
}
