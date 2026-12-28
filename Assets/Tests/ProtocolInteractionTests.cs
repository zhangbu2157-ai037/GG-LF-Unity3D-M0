using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public class ProtocolInteractionTests
    {
        CampaignRun run;
        CanonicalSimulation s;

        void Start(string rules=CampaignRun.FrontierRules,bool coolant=false)
        {
            var plan=new Deployment { site=0,serial=1 };
            if (coolant) plan.research=new[]{"coolant"};
            run=CampaignRun.Start("chaos",false,42,plan);
            run.rules=rules;
            Assert.IsTrue(run.Restore("chaos",false));
            s=run.Sim;
            s.PrepRemaining=s.PrionTimer=500;
            s.Energy=5000;
            s.Warehouse.Clear();
        }
        void Step(int steps=1)
        {
            for(int i=0;i<steps;i++) run.Step();
        }
        CanonicalUnit Put(string id,int r,int c)
        {
            s.Slot(id).Cooldown=0;
            Assert.IsTrue(run.Issue(Order.Deploy,r,c,card:id),id+" "+s.LastError);
            return s.UnitAtCell(r,c);
        }
        void Fit(CanonicalUnit u,string part)
        {
            s.Warehouse.Add(part);
            Assert.IsTrue(run.Issue(Order.Equip,u.Row,u.Col,card:part),s.LastError);
        }
        void Ark(string rules=CampaignRun.FrontierRules)
        {
            Start(rules,true);
            Put("ark_oil",0,0);
            Put("ark_accel",1,0);
            Put("ark_guard",0,1);
            Put("ark_amp",3,0);
        }
        void Plant(string rules=CampaignRun.FrontierRules)
        {
            Start(rules,true);
            Put("sym_amp",0,0);
            Put("sym_converter",1,0);
            for(int row=0;row<5;row++) for(int col=0;col<5;col++) s.Cells[row,col].Terrain=WebTerrain.Root;
        }

        [TestCase(2)]
        [TestCase(3)]
        public void ArchiveSealsExistingShopsAndFittedUnitsWithoutDisarmingThem(int wave)
        {
            var plan=new Deployment { site=7,serial=1,research=new[]{Workshop.GeneShop,"frame_g"} };
            run=CampaignRun.Start("chaos",false,42,plan);
            s=run.Sim;
            s.Energy=5000;
            s.PrepRemaining=s.PrionTimer=500;
            s.Warehouse.Clear();
            var shop=Put(Workshop.GeneShop,0,0);
            var oil=Put("ark_oil",1,0);
            var gun=Put("ark_infantry",1,2);
            Fit(gun,"nerve");
            s.Warehouse.AddRange(new[]{"nerve","root_lock"});
            Assert.IsTrue(run.Issue(Order.Fabricate,id:shop.Id,card:"frame_g"),s.LastError);
            var job=shop.Jobs.Single();
            double duration=job.Remaining;
            s.WaveIndex=wave-1;
            Assert.IsTrue(run.Issue(Order.EarlyStart));
            bool sealedNow=wave==3;
            double release=sealedNow ? s.Time+25 : 0;
            Assert.AreEqual(sealedNow,s.Embargo);
            Assert.AreEqual(0,oil.DormantUntil);
            Assert.AreEqual(release,shop.DormantUntil);
            Assert.AreEqual(release,gun.DormantUntil);
            var enemy=s.SpawnEnemyAt("crawler",1,3,1000);
            gun.Cooldown=0;
            Step(10);
            Assert.Less(enemy.Hp,1000);
            Assert.AreEqual(duration-(sealedNow ? 0 : .625),job.Remaining,1e-6);
            s.Energy=29;
            Assert.IsFalse(run.Issue(Order.Unseal,id:shop.Id));
            Assert.AreEqual(release,shop.DormantUntil);
            Assert.AreEqual(29,s.Energy);
            s.Energy=300;
            Assert.AreEqual(sealedNow,run.Issue(Order.Unseal,id:shop.Id));
            Assert.IsFalse(run.Issue(Order.Unseal,id:shop.Id));
            Assert.AreEqual(sealedNow ? 270 : 300,s.Energy);
            Assert.AreEqual(sealedNow ? 1 : 0,s.StatUnsealed);
            Assert.AreEqual(release,gun.DormantUntil);
            Assert.AreEqual(1.25,s.FabricationRate(shop),1e-6);
            double remaining=job.Remaining;
            Step();
            Assert.Less(job.Remaining,remaining);
        }

        [TestCase(Order.Salvage)]
        [TestCase(Order.Excise)]
        public void StackedBodiesUseIdentityAndNeverDismantleTheWorkshop(Order order)
        {
            Start();
            Put("ark_oil",0,0);
            var first=Put("ark_infantry",1,4);
            Fit(first,"nerve");
            first.Hp=0;
            Step();
            var older=s.Remains(1,4);
            var second=Put("ark_infantry",1,4);
            second.Hp=0;
            Step();
            var target=s.Corpses.Last();
            Assert.AreNotSame(older,target);
            Assert.AreEqual(2,s.Corpses.Count);
            s.Cells[1,4].OutpostUntil=s.Time+15;
            double balance=s.Energy;
            int n=run.commands.Count;
            Assert.IsFalse(run.Issue(order,1,3,target.Id));
            Assert.IsTrue(run.Issue(order,1,4,target.Id),s.LastError);
            Assert.IsFalse(run.Issue(order,1,4,target.Id));
            Assert.AreEqual(n+1,run.commands.Count);
            Assert.AreEqual(target.Id,run.commands.Last().id);
            Assert.AreEqual(balance-(order==Order.Excise ? 18 : 0),s.Energy);
            Assert.AreSame(older,s.Corpses.Single());
            Assert.AreEqual("nerve",older.Mods.Single());
            Assert.Greater(s.Cells[1,4].OutpostUntil,s.Time);
            Assert.AreEqual(order==Order.Excise ? 1 : 0,s.Cargo.excised);
            Assert.AreEqual(order==Order.Salvage ? 1 : 0,s.Cargo.recovered);
            Assert.IsTrue(run.Issue(Order.Excise,1,4));
            Assert.AreSame(older,s.Corpses.Single());
            Assert.AreEqual(0,s.Cells[1,4].OutpostUntil);
        }

        [TestCase(CampaignRun.FrontierRules,Order.Excise)]
        [TestCase(CampaignRun.FrontierRules,Order.Salvage)]
        [TestCase(CampaignRun.ThirdFieldRules,Order.Excise)]
        [TestCase(CampaignRun.ThirdFieldRules,Order.Salvage)]
        public void ReplayKeepsTargetedRemainsAndLegacyTileOrders(string rules,Order order)
        {
            var plan=new Deployment {site=0,serial=1,traceCard="sprout",traceHand=-1,traceParts="1G 0M"};
            var b=CampaignRun.Start("chaos",false,42,plan);
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",false));
            var trace=b.Sim.Corpses.Single();
            Assert.IsTrue(b.Issue(Order.Deploy,1,0,card:"sym_amp"),b.Sim.LastError);
            Assert.IsTrue(b.Issue(Order.Deploy,trace.Row,trace.Col,card:"purge_spore"),b.Sim.LastError);
            int id=rules==CampaignRun.FrontierRules ? trace.Id : 0;
            Assert.IsTrue(b.Issue(order,trace.Row,trace.Col,id),b.Sim.LastError);
            double balance=b.Sim.Energy;
            Assert.IsTrue(b.Restore("chaos",false));
            Assert.AreEqual(balance,b.Sim.Energy);
            Assert.IsEmpty(b.Sim.Corpses);
            var replay=b.Watch("chaos",false);
            Assert.IsTrue(replay.Done && !replay.Diverged);
            Assert.AreEqual(balance,replay.Battle.Sim.Energy);
            Assert.IsEmpty(replay.Battle.Sim.Corpses);
        }

        [Test]
        public void BodyPreviewMatchesCapacityAndOldCellPriority()
        {
            var body=Contaminated(CampaignRun.ThirdFieldRules);
            Put("purge_spore",1,4);
            var other=new Corpse { Id=9001,Row=1,Col=4,Life=10 };
            s.Corpses.Add(other);
            s.Cells[1,4].OutpostUntil=s.Time+15;
            StringAssert.Contains("工坊",s.RemainsObstacle(body,true));
            StringAssert.Contains("第一具",s.RemainsObstacle(other,false));
            while (s.Warehouse.Count<s.WarehouseCap-1) s.Warehouse.Add("root_lock");
            StringAssert.Contains("仓库",s.RemainsObstacle(body,false));
            Assert.IsFalse(run.Issue(Order.Salvage,1,4));
            Assert.AreEqual(2,body.Mods.Count);
            s.Warehouse.RemoveAt(0);
            Assert.IsEmpty(s.RemainsObstacle(body,false));
            Assert.IsTrue(run.Issue(Order.Salvage,1,4));
            Assert.AreSame(other,s.Corpses.Single());
        }

        [Test]
        public void AssemblyOrderWarnsBeforeAnIntermediateOverload()
        {
            var b=new Blueprint {card="sprout",structure="frame_g"};
            b.parts.AddRange(new[]{"nerve","coolant","root_lock"});
            Assert.IsTrue(b.Valid());
            Assert.AreEqual(45,Workshop.Stability(2,1));
            StringAssert.Contains("第 2 件后基础稳定 30",b.OrderWarning());
            b.parts.Reverse(1,2);
            Assert.IsEmpty(b.OrderWarning());
        }

        Corpse Contaminated(string rules)
        {
            Start(rules,true);
            Put("ark_oil",0,0); Put("sym_amp",1,0);
            var unit=Put("ark_infantry",1,4);
            Fit(unit,"nerve"); Fit(unit,"coolant");
            unit.Hp=0; Step();
            var body=s.Remains(1,4);
            Assert.IsNotNull(body);
            CollectionAssert.AreEqual(new[]{"nerve","coolant"},body.Mods);
            s.Cells[1,4].Prion=true; s.PrionTotal++;
            return body;
        }

        [TestCase(CampaignRun.FirstFieldRules,false,0)]
        [TestCase(CampaignRun.SecondFieldRules,false,0)]
        [TestCase(CampaignRun.FrontierRules,false,1)]
        [TestCase(CampaignRun.FrontierRules,true,2)]
        public void RemainsAndVirusNeverPayTheSamePartTwice(string rules,bool elite,int expected)
        {
            var body=Contaminated(rules);
            var virus=s.SpawnEnemyAt("biter",1,4.13);
            virus.Elite=elite;
            Assert.AreEqual(s.CurrentField,s.ExposedParts(body));
            Assert.AreEqual(s.CurrentField,Adjutant.Front(s).Contains("病毒继承"));
            Assert.AreEqual(s.CurrentField,BattleManual.Prototype("biter",!s.CurrentField).Contains("灰腐残骸"));
            Assert.IsFalse(run.Issue(Order.Salvage,1,4));
            Assert.IsFalse(run.Issue(Order.Excise,1,4));
            int before=s.StatInherited,cues=0;
            s.Presented+=cue=>{ if (cue.Type==BattleCueType.Inherit) cues++; };
            Step(2);
            Assert.AreEqual(expected>0 ? 1 : 0,cues);
            Assert.AreEqual(expected,s.StatInherited-before);
            Assert.AreEqual(expected,virus.Inherited.Count);
            Assert.AreEqual(2-expected,body.Mods.Count);
            if (expected>0) Assert.AreEqual("nerve",virus.Inherited[0]);
            Assert.IsEmpty(virus.ForgedMods);
            Put("purge_spore",1,4);
            Assert.IsFalse(s.ExposedParts(body));
            Assert.IsTrue(run.Issue(Order.Salvage,1,4));
            Assert.AreEqual(2-expected,s.Warehouse.Count);
            virus.Hp=0; Step(2);
            CollectionAssert.AreEquivalent(new[]{"nerve","coolant"},s.Warehouse);
            Assert.AreEqual(1,s.Cargo.recovered);
        }

        [TestCase("cleansed")]
        [TestCase("trace")]
        [TestCase("sample")]
        [TestCase("expired")]
        [TestCase("stunned")]
        [TestCase("distant")]
        [TestCase("wrong-row")]
        [TestCase("other-species")]
        public void OnlyActiveVirusesOnContaminatedOrdinaryRemainsCanInherit(string kind)
        {
            var body=Contaminated(CampaignRun.FrontierRules);
            if (kind=="cleansed") Put("purge_spore",1,4);
            if (kind=="trace") body.Trace=true;
            if (kind=="sample") body.Sample=true;
            if (kind=="expired") body.Life=0;
            var enemy=s.SpawnEnemyAt(kind=="other-species" ? "crawler" : "biter",
                kind=="wrong-row" ? 2 : 1,kind=="distant" ? 4.8 : 4.13);
            if (kind=="stunned") enemy.StunTimer=1;
            Step();
            Assert.IsEmpty(enemy.Inherited);
            Assert.AreEqual(2,body.Mods.Count);
        }

        [Test]
        public void TwoVirusesOnTheSameTileTransferDistinctPartsInSimulationOrder()
        {
            var body=Contaminated(CampaignRun.FrontierRules);
            var first=s.SpawnEnemyAt("biter",1,4.13);
            var second=s.SpawnEnemyAt("biter",1,4.16);
            Step();
            CollectionAssert.AreEqual(new[]{"nerve"},first.Inherited);
            CollectionAssert.AreEqual(new[]{"coolant"},second.Inherited);
            Assert.IsEmpty(body.Mods);
            Assert.IsFalse(s.ExposedParts(body));
            Assert.AreEqual(0,s.Cargo.recovered);
        }

        [TestCase(0,false,0)]
        [TestCase(1,false,1)]
        [TestCase(2,false,2)]
        [TestCase(2,true,0)]
        public void DropPreviewRespectsTheWarehouseAndDoesNotGrantParts(int slots,bool leaked,int count)
        {
            Contaminated(CampaignRun.FrontierRules);
            var virus=s.SpawnEnemyAt("biter",1,4.13);
            virus.Elite=true;
            Step();
            Assert.AreEqual(2,virus.Inherited.Count);
            while(s.Warehouse.Count<s.WarehouseCap-slots) s.Warehouse.Add("root_lock");
            int start=s.Warehouse.Count, prior=s.StatPartsCollected;
            virus.Leaked=leaked;
            var drops=s.PreviewPartDrops(virus);
            CollectionAssert.AreEqual(new[]{"nerve","coolant"}.Take(count),drops);
            drops.Clear();
            Assert.AreEqual(2,virus.Inherited.Count);
            Assert.AreEqual(start,s.Warehouse.Count);
            Assert.AreEqual(prior,s.StatPartsCollected);
            drops=s.PreviewPartDrops(virus);
            virus.Hp=0; Step();
            CollectionAssert.AreEqual(drops,s.Warehouse.Skip(start));
            Assert.AreEqual(prior+count,s.StatPartsCollected);
        }

        [TestCase("mod_forger",Strain.Base)]
        [TestCase("mod_forger",Strain.Economy)]
        [TestCase("biter",Strain.Economy)]
        [TestCase("gearhost",Strain.Base)]
        public void ForgedItemsFromTheftOrProductionNeverAppearInDrops(string species,Strain kind)
        {
            var body=Contaminated(CampaignRun.FrontierRules);
            Put("purge_spore",1,4);
            var enemy=s.SpawnEnemyAt(species,1,4.13);
            enemy.Variant=kind;
            enemy.SkillAt=enemy.ForgeTimer=0;
            if (kind==Strain.Economy) s.Warehouse.Add("nerve");
            Step(6);
            Assert.IsEmpty(s.Warehouse);
            Assert.AreEqual(1,enemy.Inherited.Count);
            CollectionAssert.AreEqual(enemy.ForgedMods,enemy.Inherited);
            Assert.AreEqual(species=="mod_forger" && kind==Strain.Base,body.Life<=0);
            Assert.IsEmpty(s.PreviewPartDrops(enemy));
            enemy.Hp=0; Step();
            Assert.IsEmpty(s.Warehouse);
        }

        [Test]
        public void ExistingInheritanceSkipsTheSamePartAndUsesOnlyFreeSlots()
        {
            var body=Contaminated(CampaignRun.FrontierRules);
            var virus=s.SpawnEnemyAt("biter",1,4.13);
            virus.Inherited.Add("nerve");
            Step();
            Assert.AreEqual(2,body.Mods.Count);
            virus.Elite=true;
            Step();
            CollectionAssert.AreEqual(new[]{"nerve","coolant"},virus.Inherited);
            CollectionAssert.AreEqual(new[]{"nerve"},body.Mods);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void WallProtectionFollowsTheUnitEvenIfMovedWhilePaused(string rules)
        {
            Ark(rules);
            var wall=Put("ark_wall",1,3);
            int tick=run.ticks;
            Assert.IsTrue(s.PrionBlocked(1,3));
            Assert.IsTrue(run.Issue(Order.Recall,1,3),s.LastError);
            Assert.AreEqual(!s.CurrentField,s.PrionBlocked(1,3));
            Assert.IsTrue(run.Issue(Order.Redeploy,2,4,wall.Id),s.LastError);
            Assert.IsTrue(s.PrionBlocked(2,4));
            Assert.AreEqual(tick,run.ticks);
        }

        [TestCase(false,false)]
        [TestCase(true,false)]
        [TestCase(false,true)]
        [TestCase(true,true)]
        public void RemovingAWallDoesNotCancelAnArtillerySeal(bool recall,bool artilleryFirst)
        {
            Ark();
            Step(60);
            if (artilleryFirst) Put("ark_barrage",1,3);
            var wall=Put("ark_wall",1,3);
            if (!artilleryFirst) Put("ark_barrage",1,3);
            double end=s.Time+15;
            Step();
            Assert.AreEqual(end,s.Cells[1,3].PrionBlockUntil);
            if (recall) Assert.IsTrue(run.Issue(Order.Recall,1,3));
            else wall.Hp=0;
            Step(298);
            Assert.IsNull(s.UnitAtCell(1,3));
            Assert.IsTrue(s.PrionBlocked(1,3));
            Assert.IsFalse(s.Cells[1,3].Prion);
            Step();
            Assert.IsFalse(s.PrionBlocked(1,3));
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void CleaningTheSecondLayerKeepsTheLongerSealInNewGames(string rules)
        {
            Ark(rules);
            Put("ark_amp",0,6);
            var wall=Put("ark_wall",1,3);
            Step();
            Assert.AreEqual(2,wall.Level);
            var cell=s.Cells[1,4];
            cell.Prion=true; cell.BlightLayers=2; s.PrionTotal++;
            double end=s.Time+15;
            Put("ark_barrage",1,4);
            Assert.AreEqual(1,cell.BlightLayers);
            Assert.IsTrue(cell.Prion);
            Assert.AreEqual(end,cell.PrionBlockUntil);
            wall.AbilityTimer=0;
            Step();
            Assert.IsFalse(cell.Prion);
            Assert.AreEqual(s.CurrentField ? end : s.Time+2,cell.PrionBlockUntil,.00001);
        }

        [Test]
        public void WallPausesOnlyAdjacentAmbientExposure()
        {
            Ark();
            var gun=Put("ark_infantry",1,4);
            Fit(gun,"nerve");
            gun.Cooldown=500;
            s.Cells[1,4].Prion=true; s.PrionTotal++;
            Assert.AreEqual(1,s.EnvironmentalExposure(gun));
            Put("ark_wall",1,3);
            Assert.AreEqual(0,s.EnvironmentalExposure(gun));
            s.SpawnEnemyAt("biter",1,4.15);
            Step();
            Assert.AreEqual(.5,gun.Exposure,.00001);
            Assert.IsTrue(run.Issue(Order.Recall,1,3));
            Assert.AreEqual(1,s.EnvironmentalExposure(gun));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ShieldResistsOneContinuousContactPerHost(bool replaceVirus)
        {
            Ark();
            var gun=Put("ark_infantry",1,4);
            Fit(gun,"nerve");
            gun.Cooldown=500;
            Put("ark_shieldman",2,3);
            var virus=s.SpawnEnemyAt("biter",1,4.15);
            Step(4);
            Assert.Greater(virus.BlockedTime,0);
            Assert.AreEqual(gun.Id,virus.Guarded);
            Assert.IsTrue(gun.VirusGuard);
            Assert.AreEqual(0,gun.Exposure);
            if (replaceVirus)
            {
                virus.Hp=0; Step();
                virus=s.SpawnEnemyAt("biter",1,4.15);
            }
            else
            {
                virus.Row=4; virus.ColF=7; Step();
                virus.Row=1; virus.ColF=4.15;
            }
            Step();
            Assert.AreEqual(0,virus.Guarded);
            Assert.AreEqual(.5,gun.Exposure,.00001);
        }

        [Test]
        public void EmergencyCareHalvesProgressButDoesNotCureOverload()
        {
            Ark();
            var gun=Put("ark_infantry",1,4);
            Fit(gun,"nerve"); Fit(gun,"coolant");
            s.Cells[1,4].Prion=true; s.PrionTotal++;
            gun.Hp=60; gun.Exposure=50;
            Assert.IsTrue(gun.Overloaded);
            double rate=s.EnvironmentalExposure(gun);
            Put("ark_heal",1,4);
            Assert.AreEqual(60+System.Math.Round(.6*gun.MaxHp),gun.Hp);
            Assert.AreEqual(50,gun.Exposure);
            Assert.AreEqual(8,gun.RefugeUntil-s.Time);
            Assert.AreEqual(.5*rate,s.EnvironmentalExposure(gun));
            Assert.IsTrue(gun.Overloaded);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void StabilityOfAnEarlierUnitUsesTheNewShooterLevelOnTheSameTick(string rules)
        {
            Plant(rules);
            Put("sym_rooter",0,4); Put("ark_oil",4,0);
            var gun=Put("ark_infantry",3,1);
            Fit(gun,"nerve"); Fit(gun,"coolant");
            var shoot=Put("sprout",3,2);
            Put("wood_wall",4,2);
            Assert.AreEqual(1,shoot.SynergyLevel);
            Assert.AreEqual(s.CurrentField ? 39 : 38,gun.Stability);
            Step();
            Assert.AreEqual(39,gun.Stability);
            Assert.IsTrue(run.Issue(Order.Recall,4,2));
            Assert.AreEqual(0,shoot.SynergyLevel);
            Assert.AreEqual(s.CurrentField ? 30 : 31,gun.Stability);
            Step();
            Assert.AreEqual(30,gun.Stability);
        }

        [Test]
        public void DevouringAnInheritorRecoversEachNonForgedPartOnce()
        {
            Plant();
            var trap=Put("devourer",3,1);
            trap.Cooldown=0;
            var victim=s.SpawnEnemyAt("crawler",3,1.1);
            victim.Hp=1;
            victim.Inherited.Add("nerve"); victim.Inherited.Add("coolant");
            victim.ForgedMods.Add("coolant");
            int before=s.StatPartsCollected;
            Step(2);
            Assert.IsFalse(victim.Alive);
            Assert.AreEqual(trap.Id,victim.LastUnit);
            CollectionAssert.AreEqual(new[]{"nerve"},s.Warehouse);
            Assert.AreEqual(before+1,s.StatPartsCollected);
        }

        [Test]
        public void ReclaimerSkipsContaminatedRemainsAndMayDoubleTheirSamples()
        {
            Plant();
            var collector=Put("spore_reclaimer",3,1);
            s.Cells[3,2].Prion=true; s.PrionTotal++;
            var first=new Corpse { Row=3,Col=2,Life=28,MaxLife=28,Sample=true,Hand=-1,Card="sprout" };
            s.Corpses.Add(first);
            collector.AbilityTimer=0; Step();
            Assert.AreEqual(0,s.Cargo.recovered);
            Assert.IsTrue(s.Corpses.Contains(first));
            s.Cells[3,2].Prion=false; s.PrionTotal--;
            for(int i=0;i<7;i++)
            {
                if (i>0) s.Corpses.Add(new Corpse { Row=3,Col=2,Life=28,MaxLife=28,Sample=true,Hand=-1,Card="sprout" });
                collector.AbilityTimer=0; Step();
                Assert.AreEqual(i+1,s.Cargo.recovered);
            }
            Assert.AreEqual(s.CargoCapacity,s.Cargo.material);
            Assert.That(s.Cargo.SampleCount,Is.InRange(8,13));
        }

        [Test]
        public void PowderOnlyCollectsClearedTilesWithinThreeByThree()
        {
            Plant();
            var shoot=Put("sprout",3,1);
            shoot.Exposure=42; shoot.Hp=1;
            for(int j=1;j<=3;j++) { s.Cells[3,j].Prion=true; s.PrionTotal++; }
            Put("purge_spore",3,1);
            Assert.AreEqual(51,shoot.Hp);
            Assert.AreEqual(17,shoot.Exposure);
            Assert.AreEqual(2,s.Cargo.material);
            Assert.AreEqual(1,s.PrionTotal);
            Assert.IsTrue(s.Cells[3,3].Prion);
        }

        void Solar(string rules)
        {
            Start(rules);
            Put("sym_amp",0,0);
            Put("sym_converter",1,0);
            Put("sym_core",2,0);
        }
        CanonicalEnemy FallenInfantry()
        {
            Put("ark_oil",4,0);
            var gun=Put("ark_infantry",1,4);
            Fit(gun,"nerve");
            gun.Exposure=100;
            Step();
            var enemy=s.Enemies.Single(e=>e.Gray);
            Assert.AreEqual("ark_infantry",enemy.Origin);
            Assert.IsTrue(run.Issue(Order.TurnEdge,col:1));
            Put(Workshop.Mirror,1,4);
            Assert.AreEqual(2,s.ImageOf(enemy.Id).Lane);
            return enemy;
        }

        [TestCase(CampaignRun.FirstFieldRules,1)]
        [TestCase(CampaignRun.SecondFieldRules,1)]
        [TestCase(CampaignRun.FrontierRules,2)]
        public void SolarBlastCountsBodyAndProjectionOnceAndChecksTheHostNotItsTile(string rules,int multiplier)
        {
            Solar(rules);
            var gray=FallenInfantry();
            gray.Hp=gray.MaxHp=3000;
            var enemy=s.SpawnEnemyAt("crawler",2,5,3000);
            s.Cells[2,5].Prion=true;
            var card=Workshop.Card("solar_strike");
            Assert.AreEqual(multiplier==2,BattleManual.Description(card,s).Contains("灰腐形态基础威力翻倍"));
            for(int i=1;i<=3;i++)
            {
                double hp=gray.Hp, normal=enemy.Hp, energy=s.Energy;
                Assert.AreEqual(i*100,s.SolarStrikePower(false));
                Assert.AreEqual(i*100*multiplier,s.SolarStrikePower(true));
                // Only the projection, both together, then only the source.
                Put("solar_strike",i==1 ? 3 : i==2 ? 2 : 0,4);
                Assert.AreEqual(9*(1<<(i-1)),energy-s.Energy,1e-8);
                Assert.AreEqual(i*100*multiplier,hp-gray.Hp,1e-8);
                Assert.AreEqual(gray.Hp,s.ImageOf(gray.Id).Health);
                Assert.AreEqual(i==3 ? 0 : i*100,normal-enemy.Hp,1e-8);
            }
        }

        [Test]
        public void SolarKillOfAnEchoDeliversOnlyOneSample()
        {
            Solar(CampaignRun.FrontierRules);
            var gray=FallenInfantry();
            gray.Hp=170;
            Put("solar_strike",3,4);
            Step(2);
            Assert.IsFalse(gray.Alive);
            Assert.IsNull(s.ImageOf(gray.Id));
            Assert.AreEqual(1,s.Cargo.SampleCount);
            Assert.AreEqual(1,s.Cargo.Item("ark_infantry").left);
        }

        [TestCase(CampaignRun.FirstFieldRules,0,false)]
        [TestCase(CampaignRun.SecondFieldRules,0,false)]
        [TestCase(CampaignRun.FrontierRules,0,true)]
        [TestCase(CampaignRun.FrontierRules,400,true)]
        [TestCase(CampaignRun.FrontierRules,4000,true)]
        public void SolarWindowIncludesTheThreeHundredthTickInNewGames(string rules,int offset,bool chained)
        {
            Solar(rules);
            Step(offset);
            Put("solar_strike",2,4);
            Step(299);
            Assert.AreEqual(1,s.SolarChain);
            Step();
            Assert.AreEqual(chained ? 1 : 0,s.SolarChain);
            Assert.AreEqual(chained ? 18 : 9,s.EffectiveCost(Workshop.Card("solar_strike")));
            Step();
            Assert.AreEqual(0,s.SolarChain);
            Assert.AreEqual(100,s.SolarStrikePower(false));
        }
    }
}
