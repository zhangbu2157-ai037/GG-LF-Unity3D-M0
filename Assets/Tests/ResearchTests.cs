using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using GeneGearSim.Canonical;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public class ResearchTests
    {
        static ResearchLedger Developed()
        {
            var l=new ResearchLedger { outside=true, data=100, matter=100 };
            foreach(var d in Discovery.All) Assert.IsTrue(l.Learn(d.Key),d.Key);
            return l;
        }
        static CampaignRun Field(bool outside=false,bool endless=false,string[] locks=null)
        {
            var plan=Developed().Prepare(outside ? 0 : -1);
            if (locks!=null) plan.locks=locks;
            var r=CampaignRun.Start("chaos",endless,42,plan);
            r.Sim.PrepRemaining=1000;
            r.Sim.Energy=1000;
            r.Sim.Warehouse.Clear();
            return r;
        }
        static CanonicalUnit Shooter(CampaignRun r)
        {
            Assert.IsTrue(r.Issue(Order.Deploy,0,0,card:"ark_oil"));
            Assert.IsTrue(r.Issue(Order.Deploy,0,1,card:"ark_infantry"));
            return r.Sim.UnitAtCell(0,1);
        }
        static void Equip(CampaignRun r,string item)
        {
            r.Sim.Warehouse.Add(item);
            Assert.IsTrue(r.Issue(Order.Equip,0,1,card:item),r.Sim.LastError);
        }

        static CampaignRun PartBattle(string rules)
        {
            var b=Field(endless:true);
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",true));
            b.Sim.PrepRemaining=400;
            return b;
        }
        static CanonicalUnit PartHost(CanonicalSimulation s,string id,int row,int col,params string[] parts)
        {
            var u=CanonicalSimulation.CreateSandbox(id).SandboxUnit;
            u.Id=s.NextEntityId++; u.Row=row; u.Col=col; u.Cooldown=100;
            u.Parts.AddRange(parts);
            s.Units.Add(u);
            return u;
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void RootProtectionCoversOtherUnitsOnceAcrossFootprintEdges(string rules)
        {
            var b=PartBattle(rules); var s=b.Sim;
            var target=PartHost(s,"ark_oil",2,0);
            var n=PartHost(s,"sym_amp",1,0,"root_lock");
            var m=PartHost(s,"sym_amp",3,1,"root_lock");
            var enemy=s.SpawnEnemyAt("crawler",2,.15);
            enemy.Damage=100; enemy.AttackCooldown=0;
            b.Step();
            Assert.AreEqual(s.CurrentField ? 90 : 100,target.MaxHp-target.Hp,.0001);
            Assert.IsFalse(s.HasRootCover(n),"no self protection");
            Assert.AreEqual(s.CurrentField,s.HasRootCover(target));
            n.Hp=m.Hp=0;
            Assert.IsFalse(s.HasRootCover(target));
            var building=PartHost(s,"ark_accel",1,2,"root_lock");
            var edge=PartHost(s,"sym_amp",3,4);
            Assert.AreEqual(2,building.Size);
            Assert.AreEqual(s.CurrentField,s.HasRootCover(edge));
            edge.Col=5;
            Assert.IsFalse(s.HasRootCover(edge));
            Assert.AreEqual(s.CurrentField,Workshop.Effect("root_lock",s.CurrentField).Contains("相邻友军"));
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void LeafPulsesHealNeighborsRemoveOneLayerAndKeepProgressRelief(string rules)
        {
            var b=PartBattle(rules); var s=b.Sim;
            var leaf=PartHost(s,"sym_amp",1,1,"chlorophyll");
            var near=PartHost(s,"ark_oil",1,2);
            var far=PartHost(s,"ark_oil",2,4);
            foreach(var u in s.Units) { u.Hp-=60; u.Exposure=40; }
            var tile=s.Cells[1,1];
            tile.Prion=true; tile.BlightLayers=2; s.PrionTotal++;
            int pulses=0;
            s.Presented+=cue=>{ if (cue.Type==BattleCueType.Cleanse && cue.Source==leaf.Id) pulses++; };
            b.Step();
            // 240/300 before applying the part. The current rule keeps 80% of 270,
            // then the first pulse heals 8. Older replays only cap the absolute HP.
            Assert.AreEqual(270,leaf.MaxHp);
            Assert.AreEqual(s.CurrentField ? 216+8 : 240,leaf.Hp,.001);
            Assert.AreEqual(s.CurrentField ? 8 : 0,near.Hp-far.Hp,.001);
            Assert.AreEqual(s.CurrentField ? 1 : 2,tile.BlightLayers);
            Assert.IsTrue(tile.Prion);
            Assert.AreEqual(32,leaf.Exposure);
            Assert.AreEqual(32,near.Exposure);
            Assert.AreEqual(40,far.Exposure);
            for(int i=0;i<98;i++) b.Step();
            Assert.AreEqual(32,near.Exposure);
            for(int i=0;i<5;i++) b.Step();
            Assert.AreEqual(24,near.Exposure);
            Assert.AreEqual(s.CurrentField ? 16 : 0,near.Hp-far.Hp,.001);
            Assert.AreEqual(!s.CurrentField,tile.Prion);
            Assert.AreEqual(s.CurrentField ? 2 : 0,pulses);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void SporeKillTemporarilyAddsAnotherLinkThenFallsBackToPassive(string rules)
        {
            var b=PartBattle(rules); var s=b.Sim;
            var owner=PartHost(s,"ark_infantry",2,0,"spore_link");
            var neighbor=PartHost(s,"multi_shooter",1,1);
            var prey=s.SpawnEnemyAt("crawler",2,.8,20);
            prey.Speed=0; owner.Cooldown=0;
            b.Step();
            Assert.AreEqual(1,neighbor.SynergyLevel);
            for(int i=0;i<10;i++) b.Step();
            Assert.IsFalse(prey.Alive);
            Assert.AreEqual(owner.Id,prey.LastUnit);
            Assert.AreEqual(s.CurrentField ? 2 : 1,neighbor.SynergyLevel);
            Assert.AreEqual(s.CurrentField,owner.SymbiosisUntil>s.Time);
            for(int i=0;i<170;i++) b.Step();
            Assert.AreEqual(1,neighbor.SynergyLevel);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void ServoExtendsTheHitRadiusWithoutHittingTheNextLane(string rules)
        {
            foreach(double distance in new[]{.36,.361,.48,.481})
            foreach(bool fitted in new[]{false,true})
            {
                var b=PartBattle(rules); var s=b.Sim;
                var gun=PartHost(s,"ark_infantry",2,0);
                if (fitted) gun.Parts.Add("servo");
                var target=s.SpawnEnemyAt("crawler",2,1.2,200);
                target.Speed=0;
                s.Projectiles.Add(new CanonicalProjectile{Id=s.NextEntityId++,SourceUnitId=gun.Id,SourceCard=gun.CardId,
                    Row=2,RowF=2+distance,Col=1,DirCol=1,MaxTravel=1,Damage=90});
                b.Step();
                bool hit=distance<=(s.CurrentField && fitted ? .48 : .36);
                Assert.AreEqual(hit ? 90 : 0,target.MaxHp-target.Hp,.001,distance+" / "+fitted);
                Assert.AreEqual(gun.Def.Range+(fitted ? 1 : 0),gun.Range);
            }
        }

        [Test]
        public void ForecastUsesTheFutureRootAndPendingSuppression()
        {
            var r=Field(); var u=Shooter(r); var s=r.Sim;
            u.Instability=65; s.Cells[0,1].Terrain=WebTerrain.Root;
            s.Warehouse.Add("root_lock");
            var future=s.Forecast(u,"root_lock");
            Assert.AreEqual(35,future.Stability); Assert.IsFalse(future.Overload);
            Assert.IsTrue(r.Issue(Order.Equip,0,1,card:"root_lock"));
            Assert.AreEqual(future.Stability,u.Stability);
            var remove=s.Forecast(u,"root_lock",true);
            Assert.AreEqual(35,remove.Stability);
            Assert.IsTrue(r.Issue(Order.Unequip,0,1,card:"root_lock"));
            Assert.AreEqual(remove.Stability,u.Stability);
            u.Instability=72; r.Step(); Assert.IsTrue(u.Overloaded);
            for(int i=0;i<60;i++) r.Step();
            Assert.IsFalse(u.Overloaded);
        }

        [TestCase(CampaignRun.FirstFieldRules,false,30)]
        [TestCase(CampaignRun.SecondFieldRules,true,31)]
        [TestCase(CampaignRun.ThirdFieldRules,false,31)]
        [TestCase(CampaignRun.FrontierRules,false,31)]
        [TestCase(CampaignRun.FrontierRules,true,31)]
        public void EquipmentForecastUsesTheShootersLevelAtAssembly(string rules,bool shooterFirst,int expected)
        {
            foreach(string item in new[]{Workshop.GeneTag,"spore_link"})
            {
                var run=PartBattle(rules); var s=run.Sim;
                var sprout=shooterFirst ? PartHost(s,"sprout",2,0) : null;
                var host=PartHost(s,"ark_infantry",2,1);
                if (!shooterFirst) sprout=PartHost(s,"sprout",2,0);
                s.Warehouse.Add("rootdrill");
                Assert.IsTrue(run.Issue(Order.Equip,2,1,card:"rootdrill"));
                Assert.AreEqual(0,sprout.SynergyLevel);
                Assert.AreEqual(90,host.Stability);
                s.Warehouse.Add(item);
                var inventory=s.Warehouse.ToArray();
                uint rng=s.RngState, mote=s.MoteRngState;
                var plan=s.Forecast(host,item);
                Assert.IsTrue(plan.Allowed,plan.Obstacle);
                Assert.AreEqual(expected,plan.Stability);
                Assert.AreEqual(expected<=30,plan.Overload);
                Assert.AreEqual(0,sprout.SynergyLevel);
                Assert.AreEqual(90,host.Stability);
                Assert.IsFalse(host.Overloaded);
                Assert.AreEqual(0,s.StatOverloads);
                Assert.AreEqual(1,run.commands.Count);
                Assert.AreEqual(rng,s.RngState);
                Assert.AreEqual(mote,s.MoteRngState);
                CollectionAssert.AreEqual(inventory,s.Warehouse);
                Assert.IsTrue(run.Issue(Order.Equip,2,1,card:item));
                Assert.AreEqual(1,sprout.SynergyLevel);
                Assert.AreEqual(plan.Stability,host.Stability);
                Assert.AreEqual(plan.Overload,host.Overloaded);

                var removal=s.Forecast(host,item,true);
                Assert.IsTrue(removal.Allowed,removal.Obstacle);
                Assert.AreEqual(1,sprout.SynergyLevel);
                Assert.AreEqual(expected==30 ? 91 : 90,removal.Stability);
                Assert.IsTrue(run.Issue(Order.Unequip,2,1,card:item));
                Assert.AreEqual(removal.Stability,host.Stability);
                Assert.AreEqual(removal.Overload,host.Overloaded);
            }
        }

        [Test]
        public void SameLineageTagDoesNotDoubleANativePlantsStabilityBonus()
        {
            var s=Field(endless:true).Sim;
            var host=PartHost(s,"multi_shooter",2,1);
            PartHost(s,"sprout",2,0);
            s.Warehouse.Add(Workshop.GeneTag);
            var plan=s.Forecast(host,Workshop.GeneTag);
            Assert.AreEqual(91,plan.Stability);
            Assert.IsTrue(s.TryEquip(Workshop.GeneTag,2,1));
            Assert.AreEqual(plan.Stability,host.Stability);
        }

        [Test]
        public void RemovingALinkKeepsTheShootersCappedContributionWhenOtherLinksRemain()
        {
            var s=Field(endless:true).Sim;
            var host=PartHost(s,"ark_infantry",2,1);
            var sprout=PartHost(s,"sprout",2,2);
            for (int row=1;row<=3;row++) PartHost(s,"multi_shooter",row,3);
            PartHost(s,"multi_shooter",1,2);
            host.SymbiosisUntil=s.Time+8;
            s.Warehouse.AddRange(new[]{"rootdrill","spore_link"});
            Assert.IsTrue(s.TryEquip("rootdrill",2,1));
            Assert.IsTrue(s.TryEquip("spore_link",2,1));
            Assert.AreEqual(5,sprout.SynergyLevel);
            var plan=s.Forecast(host,"spore_link",true);
            Assert.AreEqual(94,plan.Stability);
            Assert.IsTrue(s.Unequip("spore_link",2,1));
            Assert.AreEqual(5,sprout.SynergyLevel);
            Assert.AreEqual(plan.Stability,host.Stability);
        }

        [Test]
        public void NeutralForecastDoesNotClaimEitherAntibodyEvenAfterDoubleUnlock()
        {
            var r=Field(true,locks:new[]{"ark_infantry-","ark_infantry+"});
            var u=Shooter(r);
            Equip(r,"rootdrill");
            r.Sim.Warehouse.Add("nerve");
            var neutral=r.Sim.Forecast(u,"nerve");
            Assert.AreEqual(0,neutral.Hand);
            Assert.AreEqual(0,neutral.Antibody);
            StringAssert.Contains("中性 不转化",neutral.Text);
            Assert.IsTrue(r.Issue(Order.Equip,0,1,card:"nerve"));
            Assert.IsFalse(r.Issue(Order.AdvanceBlight,id:u.Id));
            var active=r.Sim.Forecast(u,"nerve",true);
            Assert.AreEqual(1,active.Hand);
            Assert.AreEqual(2,active.Antibody);
            StringAssert.Contains("双锁",active.Text);
        }

        [TestCase(CampaignRun.ThirdFieldRules,false)]
        [TestCase(CampaignRun.FrontierRules,true)]
        public void ALastPartStolenByAVirusLeavesARecordButNoSecondPhysicalPart(string rules,bool keepsTrace)
        {
            var ledger=Developed(); var plan=ledger.Prepare(0);
            var run=CampaignRun.Start("chaos",false,42,plan);
            run.rules=rules;
            Assert.IsTrue(run.Restore("chaos",false));
            var s=run.Sim;
            s.Warehouse.Clear();
            var gun=Shooter(run);
            Equip(run,"rootdrill");
            gun.Hp=3; gun.Cooldown=20;
            var virus=s.SpawnEnemyAt("biter",0,1.15,500);
            virus.EatTarget=gun; virus.EatLeft=.01;
            s.Core=0;
            run.Step();
            Assert.AreEqual(SimPhase.Lost,s.Phase);
            Assert.AreEqual(1,s.StatInherited);
            CollectionAssert.AreEqual(new[]{"rootdrill"},virus.Inherited);
            Assert.IsEmpty(s.Remains(0,1).Mods);
            Assert.IsEmpty(s.Warehouse);
            Assert.IsTrue(ledger.Settle(plan,s.Cargo,Extraction.Retreat,false,true,s.PrionTotal,
                s.TraceCard,s.TraceParts,s.TraceHand));
            Assert.AreEqual(keepsTrace ? 1 : 0,ledger.sites[0].Marks);
            var next=CampaignRun.Start("chaos",false,43,ledger.Prepare(0)).Sim;
            Assert.AreEqual(keepsTrace ? 1 : 0,next.Corpses.Count);
            if (!keepsTrace) return;
            var mark=next.Corpses.Single();
            Assert.IsTrue(mark.Trace);
            Assert.AreEqual("ark_infantry",mark.Card);
            Assert.AreEqual(1,mark.Hand);
            Assert.AreEqual("0G 1M",ledger.sites[0].traceParts);
            Assert.IsEmpty(mark.Mods);
        }

        [TestCase("full")]
        [TestCase("duplicate")]
        [TestCase("armored")]
        [TestCase("charm")]
        public void BiteWarningsRespectProtectionAndCapacityWithoutSpendingThem(string scenario)
        {
            var r=Field(true); var s=r.Sim;
            var gun=Shooter(r);
            Equip(r,scenario=="armored" ? "quarantine" : "rootdrill");
            gun.Hp=3;
            var virus=s.SpawnEnemyAt("biter",0,1.15,500);
            virus.EatTarget=gun; virus.EatLeft=1;
            if (scenario=="full") virus.Inherited.Add("nerve");
            if (scenario=="duplicate") { virus.Elite=true; virus.Inherited.Add("rootdrill"); }
            if (scenario=="charm") gun.RewindCharm=true;
            var rng=s.RngState;
            var count=virus.Inherited.Count;
            var notice=Adjutant.Front(s);
            StringAssert.Contains("被锁定",notice);
            StringAssert.DoesNotContain("可能继承",notice);
            if (scenario=="armored")
            {
                StringAssert.Contains("隔离装甲可挡下",notice);
                virus.Variant=Strain.Armor;
                StringAssert.Contains("穿透隔离装甲",Adjutant.Front(s));
                StringAssert.Contains("可能继承 1 件",Adjutant.Front(s));
                Assert.AreEqual(2,gun.Shield);
                Assert.IsFalse(virus.PiercedPlate);
                virus.PiercedPlate=true;
                StringAssert.Contains("隔离装甲可挡下",Adjutant.Front(s));
            }
            if (scenario=="charm")
            {
                StringAssert.Contains("回溯护符",notice);
                Assert.IsFalse(gun.RewindCharmSpent);
            }
            Assert.AreEqual(count,virus.Inherited.Count);
            Assert.AreEqual(1,gun.Parts.Count);
            Assert.AreEqual(1,virus.EatLeft);
            Assert.AreEqual(0,s.StatInherited);
            Assert.AreEqual(rng,s.RngState);
            virus.StunTimer=2;
            StringAssert.Contains("吞食暂停",Adjutant.Front(s));
            gun.Hp=gun.MaxHp;
            StringAssert.DoesNotContain("被锁定",Adjutant.Front(s));
        }

        [Test]
        public void PartialPlateDoesNotRefillOrDisappearOnReinstall()
        {
            var r=Field(); var u=Shooter(r); Equip(r,"quarantine");
            Assert.AreEqual(2,u.Shield); Assert.IsTrue(u.FlipGuard);
            u.Shield=1; u.FlipGuard=false;
            Assert.IsTrue(r.Issue(Order.Unequip,0,1,card:"quarantine"));
            Assert.AreEqual(0,u.Shield);
            Assert.IsTrue(r.Issue(Order.Equip,0,1,card:"quarantine"));
            Assert.AreEqual(1,u.Shield); Assert.IsFalse(u.FlipGuard);
        }

        [Test]
        public void ForecastNeverTakesARollOrSpreadsThroughAProtectedEdge()
        {
            var s=Field(true).Sim;
            uint random=s.RngState; int infected=s.PrionTotal;
            Assert.IsTrue(s.ForecastSpread(out int r,out int c));
            int row=-1,col=-1;
            for(int i=0;i<30;i++) Assert.IsTrue(s.ForecastSpread(out row,out col));
            Assert.AreEqual(r,row); Assert.AreEqual(c,col);
            Assert.AreEqual(random,s.RngState); Assert.AreEqual(infected,s.PrionTotal);
            s.PrionTimer=.01; s.Step();
            Assert.IsTrue(s.Cells[r,c].Prion);
            Assert.AreEqual(infected+1,s.PrionTotal);
            for(int y=0;y<s.Rows;y++) for(int x=0;x<s.Cols;x++) if (!s.Cells[y,x].Prion)
                s.Cells[y,x].PrionBlockUntil=s.Time+10;
            Assert.IsFalse(s.ForecastSpread(out _,out _));
        }

        [Test]
        public void ThreeFailuresLeaveDistinctClonedTracesAndCleanExtractionRestoresTheSite()
        {
            var ledger=Developed();
            for(int i=0;i<4;i++)
            {
                var plan=ledger.Prepare(0);
                Assert.IsTrue(ledger.Settle(plan,new ExpeditionCargo(),Extraction.Retreat,false,true,2,
                    "ark_infantry",i+"G 1M",i%2==0 ? 1 : -1));
            }
            var deploy=ledger.Prepare(0);
            Assert.AreEqual(3,ledger.sites[0].Marks);
            Assert.AreEqual("1G 1M",deploy.earlier[1].parts);
            var run=CampaignRun.Start("chaos",false,65,deploy);
            Assert.AreEqual(3,run.Sim.Corpses.FindAll(x=>x.Trace).Count);
            Assert.AreEqual(-1,run.Sim.Remains(2,4).Hand);
            Assert.AreEqual(1,run.Sim.Remains(1,5).Hand);
            Assert.AreEqual(-1,run.Sim.Remains(3,5).Hand);
            Assert.AreEqual(90,run.Sim.Remains(3,5).Life);
            foreach(var c in run.Sim.Corpses) Assert.AreEqual(c.Hand,run.Sim.Cells[c.Row,c.Col].Chirality);
            Assert.IsTrue(ledger.Settle(deploy,new ExpeditionCargo(),Extraction.Clean,true,false,0,null,null,0));
            Assert.AreEqual(0,ledger.sites[0].Marks);
            Assert.AreEqual(4,ledger.sites[0].failures);
            Assert.AreEqual(2,deploy.earlier.Length);
            Assert.AreEqual(0,CampaignRun.Start("chaos",false,65,ledger.Prepare(0)).Sim.Corpses.Count);
        }

        [Test]
        public void FailureWithoutEquippedUnitsCountsButDoesNotInventOrReplaceATrace()
        {
            var ledger=Developed();
            var cargo=new ExpeditionCargo();
            Assert.IsTrue(ledger.Settle(ledger.Prepare(0),cargo,Extraction.Retreat,false,true,2,null,null,0));
            var site=ledger.sites[0];
            Assert.AreEqual(0,site.Marks);
            Assert.AreEqual(1,site.failures);
            Assert.AreEqual(1,site.infections);
            Assert.IsTrue(ledger.Settle(ledger.Prepare(0),cargo,Extraction.Retreat,false,true,2,"sprout","1G 0M",-1));
            var deploy=ledger.Prepare(0);
            var s=CampaignRun.Start("chaos",false,65,deploy).Sim;
            Assert.IsTrue(s.TryDeploy("ark_oil",0,0));
            s.Remember(s.UnitAtCell(0,0));
            Assert.IsTrue(string.IsNullOrEmpty(s.TraceCard));
            Assert.IsTrue(ledger.Settle(deploy,cargo,Extraction.Retreat,false,true,2,s.TraceCard,s.TraceParts,s.TraceHand));
            Assert.AreEqual(1,site.Marks);
            Assert.AreEqual("sprout",site.traceCard);
            Assert.AreEqual(3,site.failures);
            Assert.AreEqual(3,site.infections);
            Assert.IsTrue(ledger.Settle(ledger.Prepare(0),cargo,Extraction.Clean,true,false,0,null,null,0));
            Assert.AreEqual(0,site.Marks);
            Assert.AreEqual(0,site.residue);
            Assert.AreEqual(3,site.infections);
        }

        [TestCase(0,0,100,0)]
        [TestCase(4,0,60,-1)]
        [TestCase(0,4,60,1)]
        [TestCase(2,1,45,-1)]
        [TestCase(1,2,45,1)]
        [TestCase(3,1,35,-1)]
        [TestCase(1,3,35,1)]
        [TestCase(1,1,30,0)]
        [TestCase(2,2,0,0)]
        public void CountsDetermineChiralityAndStability(int g,int m,int score,int hand)
        {
            Assert.AreEqual(score,Workshop.Stability(g,m));
            Assert.AreEqual(hand,Workshop.Hand(g,m));
            Assert.IsTrue(Workshop.Fits(m>g ? "crown_m" : "crown_g",g,m));
        }

        [Test]
        public void InvalidPrerequisitesAndDuplicateInventoryEntriesAreRejected()
        {
            var l=Developed();
            Assert.IsTrue(l.Valid());
            l.tech.Remove("frame_m");
            Assert.IsFalse(l.Valid());
            l=Developed();
            l.prints.Add(new Blueprint{card="sprout"});
            Assert.IsTrue(l.Valid());
            l.prints.Add(new Blueprint{card="sprout"});
            Assert.IsFalse(l.Valid());
            l=Developed();
            l.book.Add(new Specimen{card="ark_heal"});
            Assert.IsFalse(l.Valid());
            l.book.Clear();
            l.book.Add(new Specimen{card="sprout",locks=1});
            l.book.Add(new Specimen{card="sprout",locks=2});
            Assert.IsFalse(l.Valid());
            l=Developed();
            l.best[0]=-1;
            Assert.IsFalse(l.Valid());
            var plan=Developed().Prepare(0);
            foreach(var key in new[]{null,"","?","sprout*","none-","gravity_lens-"})
            {
                plan.locks=new[]{key};
                Assert.IsFalse(plan.Valid("chaos",false));
            }
            plan.locks=new[]{"sprout-","sprout+"};
            Assert.IsTrue(plan.Valid("chaos",false));
            Assert.AreEqual(2,plan.Immunity("sprout",1));
            Assert.AreEqual(0,plan.Immunity("spr",1));
            plan.research=new[]{"frame_g"};
            Assert.IsFalse(plan.Valid("chaos",false));
            plan.research=Array.Empty<string>();
            plan.tool=1;
            Assert.IsFalse(plan.Valid("chaos",false));
        }

        [Test]
        public void RecordsOnlyPayOnceAndFailuresRequireTenClearedWaves()
        {
            var l=new ResearchLedger();
            Assert.IsTrue(l.Valid());
            Assert.IsFalse(l.Learn("blueprint"));
            for(int i=0;i<3;i++)
            {
                l.Observe(i,9,true,1,9,true);
                Assert.IsFalse(l.Observe(i,9,true,1,9,true));
                l.Observe(i,10,true,2,10,true);
                Assert.AreEqual(i==2,l.outside);
            }
            Assert.AreEqual(90,l.data);
            Assert.IsTrue(l.Learn("blueprint"));
            Assert.IsFalse(l.Learn("blueprint"));
            Assert.AreEqual(86,l.data);
            var m=new ResearchLedger();
            m.Observe(3,10,false,1,10,true); m.Observe(3,10,false,2,9,true);
            for(int i=3;i<=5;i++)
            {
                m.Observe(3,10,false,i,10,true);
                Assert.AreEqual(i==5,m.outside);
            }
        }

        [Test]
        public void ResetLeavesOtherBlueprintsAndResearchFundsIntact()
        {
            var ledger=Developed();
            int data=ledger.data,matter=ledger.matter;
            var infantry=new Blueprint {card="ark_infantry",parts=new List<string>{"nerve"}};
            Assert.IsTrue(ledger.SavePrint(infantry));
            Assert.IsTrue(ledger.SavePrint(new Blueprint{card="sprout",parts=new List<string>{"servo"}}));
            Assert.IsFalse(ledger.ResetPrint("unknown"));
            Assert.IsTrue(ledger.ResetPrint("ark_infantry"));
            Assert.IsFalse(ledger.ResetPrint("ark_infantry"));
            Assert.AreEqual("sprout",ledger.prints.Single().card);
            CollectionAssert.AreEqual(new[]{"servo"},ledger.prints.Single().parts);
            Assert.IsTrue(ledger.SavePrint(infantry));
            Assert.AreEqual(data,ledger.data);
            Assert.AreEqual(matter,ledger.matter);
        }

        [TestCase(CampaignRun.FirstFieldRules,1.0)]
        [TestCase(CampaignRun.SecondFieldRules,1.0)]
        [TestCase(CampaignRun.FrontierRules,.5)]
        public void RootTerrainOnlySlowsEnvironmentalExposure(string rules,double environment)
        {
            var b=Field(outside:true,locks:new[]{"ark_infantry-"});
            b.rules=rules;
            Assert.IsTrue(b.Restore("chaos",false));
            var s=b.Sim;
            s.Energy=5000; s.PrionTimer=500;
            var gun=Shooter(b); Equip(b,"nerve");
            var cell=s.Cells[0,1];
            if (!cell.Prion) { cell.Prion=true; s.PrionTotal++; }
            cell.Chirality=gun.Hand;
            cell.Terrain=WebTerrain.Root;
            Assert.AreEqual(environment,s.EnvironmentalExposure(gun),.00001);
            Assert.IsTrue(b.Issue(Order.AdvanceBlight,id:gun.Id));
            b.Step();
            Assert.AreEqual((environment+4)*CanonicalSimulation.DefaultStep,gun.Exposure,.00001);
            PartHost(s,"ark_wall",1,1);
            Assert.AreEqual(0,s.EnvironmentalExposure(gun));
            double initial=gun.Exposure;
            b.Step();
            Assert.AreEqual(4*CanonicalSimulation.DefaultStep,gun.Exposure-initial,.00001);
        }

        [Test]
        public void VirusContactKeepsFullSpeedOnRoots()
        {
            var b=Field(outside:true); var s=b.Sim;
            var gun=Shooter(b); Equip(b,"nerve");
            s.PrionTimer=500;
            s.Cells[0,1].Terrain=WebTerrain.Root;
            double ambient=s.EnvironmentalExposure(gun);
            var virus=s.SpawnEnemyAt("biter",0,1.15);
            b.Step();
            Assert.Greater(virus.BlockedTime,0);
            Assert.AreEqual((10+ambient)*CanonicalSimulation.DefaultStep,gun.Exposure,.00001);
        }

        [TestCase(false,.075)]
        [TestCase(true,.0375)]
        public void DisplayedBurnIncludesPowerAndOnlyCountsDamageAboveTheFloor(bool guard,double rate)
        {
            var b=Field(endless:true); var s=b.Sim;
            var gun=Shooter(b); Equip(b,"nerve"); Equip(b,"coolant");
            if (guard)
            {
                Assert.IsTrue(b.Issue(Order.Deploy,2,0,card:"ark_accel"));
                Assert.IsTrue(b.Issue(Order.Deploy,1,1,card:"ark_guard"));
            }
            s.PrionTimer=500;
            Assert.AreEqual(30,gun.Stability);
            Assert.AreEqual(gun.MaxHp*rate,s.OverloadBurnRate(gun),.00001);
            Assert.IsFalse(Adjutant.Front(s).Contains("仅计烧灼"));
            gun.Hp=gun.MaxHp*(.1+rate*2);
            Assert.AreEqual(2,s.OverloadBurnSeconds(gun),.00001);
            StringAssert.Contains("仅计烧灼",Adjutant.Front(s));
            double before=s.OverloadDamage;
            b.Step();
            Assert.AreEqual(gun.MaxHp*rate*CanonicalSimulation.DefaultStep,s.OverloadDamage-before,.00001);
            gun.Hp=gun.MaxHp*.1;
            Assert.AreEqual(0,s.OverloadBurnRate(gun));
            Assert.AreEqual(0,s.OverloadBurnSeconds(gun));
            Assert.IsFalse(Adjutant.Front(s).Contains("仅计烧灼"));
        }

        [TestCase(false,10)]
        [TestCase(true,8)]
        public void MarkReadsOnlyTheContactedHostAndDoesNotAdvanceOrSpendProtection(bool antibody,double expected)
        {
            var b=Field(outside:true,locks:antibody ? new[]{"ark_infantry-"} : null);
            var s=b.Sim; var gun=Shooter(b); Equip(b,"nerve");
            s.PrionTimer=500;
            var virus=s.SpawnEnemyAt("biter",0,1.15);
            b.Step();
            Assert.IsNull(s.MarkedContact(virus,out _));
            virus.MarkTimer=3;
            double before=gun.Exposure;
            var rng=s.RngState;
            Assert.AreSame(gun,s.MarkedContact(virus,out double rate));
            Assert.AreEqual(expected,rate,.000001);
            Assert.AreEqual(before,gun.Exposure); Assert.AreEqual(rng,s.RngState);
            Assert.IsFalse(gun.VirusGuard); Assert.AreEqual(0,virus.Guarded);
            virus.Guarded=gun.Id;
            Assert.AreSame(gun,s.MarkedContact(virus,out rate));
            Assert.AreEqual(0,rate);
            virus.Guarded=0; virus.StunTimer=1;
            Assert.AreSame(gun,s.MarkedContact(virus,out rate));
            Assert.AreEqual(0,rate);
            virus.StunTimer=0; virus.ColF=2.1;
            Assert.IsNull(s.MarkedContact(virus,out _));
            virus.EatTarget=gun; virus.EatLeft=1;
            virus.Inherited.Add("chlorophyll"); virus.InfusedUntil=s.Time+2;
            Assert.AreSame(gun,s.MarkedContact(virus,out rate));
            Assert.AreEqual(expected*1.5*1.6,rate,.000001);
            gun.Hp=0;
            Assert.IsNull(s.MarkedContact(virus,out rate));
            Assert.AreEqual(0,rate);
        }

        [Test]
        public void OverloadStopsAtTenPercentAndSurvivesHealingUntilRemoved()
        {
            var r=Field();
            var u=Shooter(r);
            Equip(r,"nerve"); Equip(r,"rootdrill");
            Assert.AreEqual(30,u.Stability); Assert.IsTrue(u.Overloaded);
            for(int i=0;i<400;i++) r.Step();
            Assert.AreEqual(.1,u.Hp/u.MaxHp,.002);
            u.Hp=u.MaxHp;
            Assert.IsFalse(r.Issue(Order.Recall,0,1));
            Assert.IsTrue(r.Issue(Order.Unequip,0,1,card:"nerve"));
            Assert.IsFalse(u.Overloaded);
            Assert.IsTrue(r.Issue(Order.Recall,0,1));
            Assert.IsTrue(r.Issue(Order.Redeploy,0,1,u.Id));
            Assert.AreEqual(90,u.Stability);
            Assert.AreEqual("rootdrill",u.ModM);
            Assert.AreEqual(1,r.Sim.StatOverloads);
        }

        [Test]
        public void ABlueprintSpendsOnlyPresentPartsAndKeepsManualEdits()
        {
            var r=Field();
            var u=Shooter(r);
            var b=new Blueprint {card=u.CardId, structure="frame_g", parts=new List<string> {"nerve","tag_g","servo"}};
            Assert.IsTrue(Developed().SavePrint(b));
            r.Sim.Warehouse.AddRange(new[]{"frame_g","nerve","tag_g"});
            Assert.AreEqual(3,r.Assemble(b,0,1));
            Assert.AreEqual(0,r.Assemble(b,0,1));
            Assert.AreEqual(0,r.Sim.Warehouse.Count);
            Equip(r,"coolant");
            Assert.AreEqual(45,u.Stability);
            r.Sim.Warehouse.Add("servo");
            Assert.AreEqual(0,r.Assemble(b,0,1));
            Assert.IsTrue(u.Parts.Contains("coolant"));
            Assert.IsTrue(r.Issue(Order.Unequip,0,1,card:"coolant"));
            Assert.AreEqual(1,r.Assemble(b,0,1));
            Assert.IsTrue(u.IsGene);
        }

        [Test]
        public void BlueprintSpreadsWorkAndProtectsTheLastRequiredBasicPart()
        {
            var b=Field(endless:true); var s=b.Sim;
            var host=PartHost(s,"sym_amp",2,1);
            var a=PartHost(s,Workshop.GeneShop,0,2);
            var c=PartHost(s,Workshop.GeneShop,1,2);
            var d=PartHost(s,Workshop.MetalShop,2,2);
            var print=new Blueprint{card=host.CardId,structure="frame_g",parts={"photoskin","tag_g","tag_m"}};
            s.Cells[0,2].Terrain=WebTerrain.Root;
            s.Warehouse.AddRange(new[]{"photoskin","nerve","nerve","spore_link","chlorophyll","rootdrill","servo"});
            double energy=s.Energy;
            var before=s.Warehouse.ToArray();
            var pending=s.PreviewProduction(print,host);
            CollectionAssert.AreEqual(new[]{a,c,d},pending.Select(p=>p.Shop));
            CollectionAssert.AreEqual(new[]{24d,45d,45d},pending.Select(p=>p.Seconds));
            CollectionAssert.AreEqual(before,s.Warehouse);
            Assert.AreEqual(energy,s.Energy);
            Assert.AreEqual(0,b.commands.Count);
            Assert.AreEqual(3,b.QueueBlueprint(print,2,1));
            Assert.AreEqual(energy-80,s.Energy);
            Assert.AreEqual("photoskin",s.Warehouse.Single());
            Assert.IsTrue(b.commands.All(cmd=>cmd.action==Order.FabricateBlueprint));
            Assert.AreEqual("frame_g|nerve|nerve",b.commands[0].card);
            Assert.AreEqual(0,b.QueueBlueprint(print,2,1));
            Assert.AreEqual(3,b.commands.Count);
            Assert.AreEqual(3,s.PreviewProduction(print,host).Count(p=>p.Reason.Contains("已排入")));
            Assert.AreEqual(0,host.Parts.Count);
            Assert.AreEqual(1,b.Assemble(print,2,1));
            Assert.AreEqual("photoskin",host.Parts.Single());
            Assert.AreEqual(3,a.Jobs.Count+c.Jobs.Count+d.Jobs.Count);
        }

        [Test]
        public void BlueprintRefundUsesTheRecordedBillAndDoesNotReuseSpentMaterials()
        {
            var b=Field(endless:true); var s=b.Sim;
            var host=PartHost(s,"sym_amp",2,1);
            var shop=PartHost(s,Workshop.GeneShop,0,2);
            var print=new Blueprint{card=host.CardId,structure="frame_g",parts={"tag_g","nerve"}};
            s.Warehouse.AddRange(new[]{"nerve","chlorophyll","nerve","root_lock","photoskin"});
            s.Energy=49;
            var plan=s.PreviewProduction(print,host);
            Assert.IsTrue(plan[0].Ready);
            StringAssert.Contains("能量不足",plan[1].Reason);
            s.Energy=50;
            Assert.AreEqual(2,b.QueueBlueprint(print,2,1));
            Assert.AreEqual(0,s.Energy);
            Assert.AreEqual("nerve",s.Warehouse.Single());
            Assert.AreEqual("frame_g",shop.Jobs[0].Product);
            Assert.AreEqual("tag_g",shop.Jobs[1].Product);
            Assert.IsFalse(b.Issue(Order.CancelJob,id:shop.Id,col:0));
            Assert.IsTrue(b.Issue(Order.CancelJob,id:shop.Id,col:1));
            CollectionAssert.AreEquivalent(new[]{"nerve","root_lock","photoskin"},s.Warehouse);
            Assert.AreEqual(30,s.Energy);
            Assert.AreEqual(1,b.QueueBlueprint(print,2,1));
            Assert.AreEqual("nerve",s.Warehouse.Single());
        }

        [Test]
        public void BlueprintSkipsUnpoweredSealedAndBusyWorkshopsAndReportsShortages()
        {
            var b=Field(endless:true); var s=b.Sim;
            var host=PartHost(s,"ark_oil",2,1);
            var shop=PartHost(s,Workshop.GeneShop,0,2);
            var other=PartHost(s,Workshop.GeneShop,1,2);
            var print=new Blueprint{card=host.CardId,structure="frame_g",parts={"photoskin"}};
            s.Warehouse.AddRange(new[]{"photoskin","nerve"});
            shop.EnergyActive=false; other.DormantUntil=5;
            Assert.AreEqual(0,b.QueueBlueprint(print,2,1));
            other.DormantUntil=0;
            StringAssert.Contains("还缺 1 个 G",s.PreviewProduction(print,host).Single().Reason);
            s.Warehouse.Add("nerve");
            for(int i=0;i<3;i++) other.Jobs.Add(new Fabrication{Product="tag_g",Remaining=20});
            Assert.AreEqual(0,b.QueueBlueprint(print,2,1));
            shop.EnergyActive=true;
            s.Cells[0,2].RustUntil=10;
            Assert.AreEqual(0,b.QueueBlueprint(print,2,1));
            s.Cells[0,2].RustUntil=0;
            Assert.AreEqual(1,b.QueueBlueprint(print,2,1));
            Assert.AreEqual("frame_g",shop.Jobs.Single().Product);
            Assert.AreEqual(1,b.commands.Count);
            host.Fused=true;
            Assert.IsEmpty(s.PreviewProduction(print,host));
        }

        [Test]
        public void BlueprintReplaysTheActualPaymentAfterThePlanIsReset()
        {
            var ledger=Developed();
            var b=CampaignRun.Start("chaos",false,44,ledger.Prepare(0));
            Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"sym_amp"));
            Assert.IsTrue(b.Issue(Order.Deploy,0,1,card:Workshop.GeneShop));
            var p=new Blueprint{card="sym_amp",structure="frame_g",parts={"root_lock"}};
            Assert.IsTrue(ledger.SavePrint(p));
            Assert.AreEqual(1,b.QueueBlueprint(p,0,0));
            Assert.AreEqual("frame_g|spore_link|photoskin",b.commands[2].card);
            p.parts.Clear(); ledger.prints.Clear();
            for(int i=0;i<20;i++) b.Step();
            double remaining=b.Sim.UnitAtCell(0,1).Jobs.Single().Remaining;
            var stock=b.Sim.Warehouse.ToArray();
            Assert.IsTrue(stock.Contains("root_lock"));
            Assert.IsTrue(b.Restore("chaos",false));
            CollectionAssert.AreEqual(stock,b.Sim.Warehouse);
            Assert.AreEqual(remaining,b.Sim.UnitAtCell(0,1).Jobs.Single().Remaining);
            var replay=b.Watch("chaos",false);
            while(!replay.Done) Assert.IsTrue(replay.Advance());
            CollectionAssert.AreEqual(stock,replay.Battle.Sim.Warehouse);
            Assert.AreEqual(remaining,replay.Battle.Sim.UnitAtCell(0,1).Jobs.Single().Remaining);
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void BlueprintOrdersValidateEveryMaterialBeforeCharging(string rules)
        {
            var b=PartBattle(rules); var s=b.Sim;
            var shop=PartHost(s,Workshop.GeneShop,0,2);
            s.Warehouse.AddRange(new[]{"nerve","photoskin","servo"});
            double energy=s.Energy;
            foreach(string ticket in new[]{null,"","frame_g","frame_g|nerve","frame_g|nerve|nerve",
                "frame_g|nerve|servo","frame_g|nerve|photoskin|servo","frame_g|nerve|unknown","tag_m|servo|servo"})
                Assert.IsFalse(b.Issue(Order.FabricateBlueprint,id:shop.Id,card:ticket),ticket);
            Assert.AreEqual(0,b.commands.Count);
            Assert.AreEqual(3,s.Warehouse.Count);
            Assert.AreEqual(energy,s.Energy);
            Assert.IsEmpty(shop.Jobs);
            Assert.AreEqual(s.CurrentField,b.Issue(Order.FabricateBlueprint,id:shop.Id,card:"frame_g|photoskin|nerve"));
        }

        [Test]
        public void ProductionConsumesLineageAndOnlyRefundsUnstartedOrders()
        {
            var r=Field();
            Assert.IsTrue(r.Issue(Order.Deploy,0,0,card:Workshop.GeneShop));
            var s=r.Sim; var shop=s.UnitAtCell(0,0);
            s.Warehouse.AddRange(new[]{"nerve","root_lock","photoskin","nerve","blindspore","nerve"});
            double energy=s.Energy;
            Assert.IsTrue(r.Issue(Order.Fabricate,id:shop.Id,card:"frame_g"));
            Assert.IsTrue(r.Issue(Order.Fabricate,id:shop.Id,card:"tag_g"));
            Assert.IsFalse(r.Issue(Order.Fabricate,id:shop.Id,card:"frame_m"));
            Assert.AreEqual(energy-50,s.Energy);
            Assert.IsFalse(r.Issue(Order.Recall,0,0));
            shop.Hp=0; r.Step();
            CollectionAssert.AreEquivalent(new[]{"photoskin","nerve","blindspore","nerve"},s.Warehouse);
            Assert.AreEqual(0,s.Corpses.Count);
            Assert.AreEqual(energy-20,s.Energy,.1);
        }
        [Test]
        public void WorkshopRatesAndReadyTimesAreOperational()
        {
            var r=Field(); var s=r.Sim;
            r.Issue(Order.Deploy,0,0,card:Workshop.GeneShop);
            var shop=s.UnitAtCell(0,0);
            s.Warehouse.AddRange(new[]{"nerve","photoskin"});
            r.Issue(Order.Fabricate,id:shop.Id,card:"frame_g");
            Assert.AreEqual(1.25,s.FabricationRate(shop));
            for(int i=0;i<479;i++) r.Step();
            Assert.AreEqual(0,s.Warehouse.Count);
            r.Step();
            Assert.AreEqual("frame_g",s.Warehouse.Single());
            Assert.AreEqual(1,s.StatForges);
        }

        [TestCase(1,false)]
        [TestCase(1,true)]
        [TestCase(2,false)]
        [TestCase(2,true)]
        [TestCase(3,false)]
        [TestCase(3,true)]
        public void SelfGearOnlyRollsForItsOwnKillInCurrentRules(int revision,bool barrage)
        {
            var r=CampaignRun.Start("chaos",true,42,new Deployment());
            if (revision<3)
            {
                r.rules=revision==1 ? CampaignRun.FirstFieldRules : CampaignRun.SecondFieldRules;
                Assert.IsTrue(r.Restore("chaos",true));
            }
            var s=r.Sim; s.Warehouse.Clear(); s.Energy=2000;
            var gun=Shooter(r);
            Equip(r,"selfgear");
            s.StartWave(); s.SpawnQueue.Clear();
            var target=s.SpawnEnemyAt("crawler",0,2.8,500);
            // Leave a second lane active so clearing the wave cannot award a spare part.
            target.Speed=s.SpawnEnemyAt("crawler",3,6,1500).Speed=0;
            gun.Cooldown=0;
            for(int i=0;i<30 && target.Hp==500;i++) r.Step();
            Assert.Less(target.Hp,500);
            target.Hp=.1;
            s.RngState=7; // The next self-gear roll succeeds.
            if (barrage) Assert.IsTrue(r.Issue(Order.Deploy,0,3,card:"ark_barrage"));
            for(int i=0;i<60 && !target.DeathProcessed;i++) r.Step();
            Assert.AreEqual(1,s.StatKills);
            bool awarded=revision<3 || !barrage;
            Assert.AreEqual(awarded ? gun.Id : 0,target.LastUnit);
            Assert.AreEqual(awarded ? 1 : 0,s.StatPartsCollected);
            Assert.AreEqual(awarded ? 1 : 0,s.Warehouse.Count);
            if (awarded) Assert.AreEqual("selfgear",s.Warehouse[0]);
            else Assert.AreEqual(7u,s.RngState);
        }

        static CampaignRun CorrosionScene(int revision,string part,out CanonicalUnit shooter,
            out CanonicalEnemy main,out CanonicalEnemy other)
        {
            var r=Field(true,false,new[]{"ark_infantry-","ark_infantry+"});
            if (revision<3)
            {
                r.rules=revision==1 ? CampaignRun.FirstFieldRules : CampaignRun.SecondFieldRules;
                Assert.IsTrue(r.Restore("chaos",false));
            }
            var s=r.Sim;
            s.Energy=1000;
            shooter=Shooter(r);
            Equip(r,part);
            Assert.IsTrue(r.Issue(Order.AdvanceBlight,id:shooter.Id));
            shooter.Exposure=100; r.Step();
            Assert.AreEqual(2,shooter.Lock);
            s.StartWave();
            s.SpawnQueue.Clear();
            main=s.SpawnEnemyAt("crawler",0,2.8,2000);
            other=s.SpawnEnemyAt("crawler",1,2.8,1500);
            main.Speed=other.Speed=0;
            shooter.Cooldown=0;
            if (!s.Cells[1,3].Prion) { s.Cells[1,3].Prion=true; s.PrionTotal++; }
            return r;
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void OnlyCurrentRulesCreditTheSecondaryCorrosionKillToTheFusedShooter(int revision)
        {
            var r=CorrosionScene(revision,"nerve",out var shooter,out var main,out var other);
            other.Hp=.01;
            for(int i=0;i<20 && other.Alive;i++) r.Step();
            Assert.IsTrue(main.Alive);
            Assert.IsFalse(other.Alive);
            Assert.AreEqual(1,r.Sim.StatKills);
            Assert.AreEqual(revision==3 ? shooter.Id : 0,other.LastUnit);
            Assert.AreEqual(revision<3,r.Sim.Cells[1,3].Prion);
            Assert.AreEqual(1,shooter.Streak,"A tick must not start a second on-hit effect");
        }

        [TestCase(3,true)]
        [TestCase(3,false)]
        [TestCase(2,false)]
        public void CorrosionKeepsOnlyTheStrongestActiveDoseAndItsOwner(int revision,bool active)
        {
            var r=CorrosionScene(revision,"nerve",out var shooter,out var main,out var other);
            other.Corrosion=200; other.CorrosionSource=1;
            other.CorrosionEnd=r.Sim.Time+(active ? 2 : -.1);
            for(int i=0;i<20 && main.Corrosion==0;i++) r.Step();
            Assert.Greater(main.Corrosion,0);
            Assert.AreEqual(r.Sim.Time+3,other.CorrosionEnd,.0001);
            bool renewed=!active && revision==3;
            Assert.AreEqual(renewed ? main.Corrosion*.08/.12 : 200,other.Corrosion,.0001);
            Assert.AreEqual(renewed ? shooter.Id : 1,other.CorrosionSource);
        }

        [TestCase(2)]
        [TestCase(3)]
        public void AnIndependentGravityLensCannotUseTheLastAttackersEquipment(int revision)
        {
            var r=CorrosionScene(revision,"nerve",out var gun,out var primary,out _);
            for(int i=0;i<20 && primary.Corrosion==0;i++) r.Step();
            Assert.Greater(primary.Corrosion,0);
            primary.Hp=30;
            r.Sim.GravityLensFields.Add(new GravityLensField{Row=0,Col=3,NextTick=0,ExpiresAt=3});
            r.Step();
            Assert.IsFalse(primary.Alive);
            Assert.AreEqual(revision==3 ? 0 : gun.Id,primary.LastUnit);
            Assert.AreEqual(revision==3,r.Sim.Cells[1,3].Prion);
        }

        [Test]
        public void CoilCanTriggerTheShootersKillEffectButDoesNotChainAgain()
        {
            var r=CorrosionScene(3,"arc_coil",out var gun,out var primary,out var other);
            other.Hp=1;
            for(int i=0;i<20 && other.Alive;i++) r.Step();
            Assert.AreEqual(gun.Id,other.LastUnit);
            Assert.IsTrue(primary.Alive);
            Assert.AreEqual(1,r.Sim.StatKills);
            Assert.IsFalse(r.Sim.Cells[1,3].Prion);
            Assert.AreEqual((primary.MaxHp-primary.Hp)*.12,primary.Corrosion,.0001);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void GrayFormsRespectHostAndExactAntibody(int locks)
        {
            var r=Field(true,false,locks==0 ? new[]{"sprout+"} :
                locks==1 ? new[]{"ark_infantry+"} : new[]{"ark_infantry-","ark_infantry+"});
            var u=Shooter(r);
            Equip(r,"servo");
            Assert.AreEqual(locks>0,r.Issue(Order.AdvanceBlight,id:u.Id));
            u.Exposure=100;
            r.Step();
            Assert.AreEqual(locks,u.Lock);
            Assert.AreEqual(1,r.Sim.StatConversions);
            Assert.AreEqual(locks==0,r.Sim.Enemies.Exists(e=>e.Origin==u.CardId));
            Assert.IsFalse(r.Issue(Order.Unequip,0,1,card:"servo"));
            Assert.AreEqual(0,r.Sim.Corpses.Count);
        }
        [Test]
        public void RemainsAreExclusiveToExplorationAndContaminationBlocksRemoval()
        {
            foreach(bool field in new[]{false,true})
            {
                var r=Field(field);
                var u=Shooter(r); Equip(r,"rootdrill"); u.Hp=0; r.Step();
                var s=r.Sim;
                Assert.AreEqual(field ? 1 : 0,s.Corpses.Count);
                if (!field) continue;
                s.Cells[0,1].Prion=true; s.PrionTotal++;
                Assert.IsFalse(r.Issue(Order.Salvage,0,1));
                Assert.IsFalse(r.Issue(Order.Excise,0,1));
                s.Cells[0,1].Prion=false; s.PrionTotal--;
                Assert.IsTrue(r.Issue(Order.Salvage,0,1));
                Assert.AreEqual(1,s.Cargo.recovered);
                Assert.AreEqual("rootdrill",s.Warehouse.Single());
            }
        }
        [Test]
        public void ResiduesAdvanceOneEdgeAtATimeAndLootCannotBeRedeemedTwice()
        {
            var l=Developed();
            Assert.AreEqual(0,l.SpreadCountdown);
            var p=l.Prepare(0);
            Assert.IsNull(l.Prepare(1));
            var loot=new ExpeditionCargo {material=4};
            loot.Item("sprout").Add(-1);
            Assert.IsTrue(l.Settle(p,loot,Extraction.Cultivate,true,false,0,null,null,0));
            Assert.IsFalse(l.Settle(p,loot,Extraction.Cultivate,true,false,0,null,null,0));
            Assert.IsTrue(l.Open(1));
            Assert.IsTrue(l.Unlock("sprout",-1));
            Assert.IsFalse(l.Unlock("sprout",-1));
            Assert.IsFalse(l.Advance(0));
            Assert.AreEqual(180,l.SpreadCountdown);
            Assert.IsFalse(l.Advance(179.9));
            Assert.AreEqual(1,l.SpreadCountdown);
            StringAssert.Contains("1 秒后",Adjutant.Journal(l,1));
            Assert.IsTrue(l.Advance(.11));
            Assert.AreEqual(180,l.SpreadCountdown);
            Assert.AreEqual(2,l.sites[1].residue);
            Assert.AreEqual(1,l.sites[1].infections);
            Assert.AreEqual(0,l.sites[2].residue);
            l.Advance(180);
            Assert.AreEqual(4,l.sites[1].residue);
            Assert.AreEqual(1,l.sites[1].infections);
            var b=l.Prepare(1);
            Assert.AreEqual(-1,b.Immunity("sprout",-1));
            Assert.AreEqual(0,b.Immunity("sprout",1));
            Assert.IsTrue(l.Settle(b,loot,Extraction.Retreat,false,true,5,"sprout","2G 1M",-1));
            var replay=l.Prepare(1);
            Assert.Greater(replay.pressure,b.pressure);
            Assert.AreEqual("sprout",replay.traceCard);
            var r=CampaignRun.Start("chaos",false,22,replay);
            Assert.IsTrue(r.Sim.Corpses.Exists(c=>c.Trace));
        }
    }
}
