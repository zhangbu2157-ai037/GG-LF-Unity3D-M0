using System;
using System.Collections.Generic;
using System.Linq;
using GeneGearSim;
using GeneGearSim.Canonical;
using NUnit.Framework;

namespace GeneGearTests
{
    public class FieldGuideTests
    {
        CanonicalSimulation s;
        readonly List<BattleCue> cues=new List<BattleCue>();
        void Setup()
        {
            s=CampaignRun.Start("chaos",false,107,new Deployment {site=0,serial=1}).Sim;
            s.PrepRemaining=500; s.Energy=5000;
            cues.Clear(); s.Presented+=cues.Add;
        }
        void Step(int count=1) { for(int i=0;i<count;i++) s.Step(); }
        CanonicalUnit Spawn(string id,int r,int c,bool infected=false)
        {
            var def=Workshop.Card(id);
            var u=new CanonicalUnit {Id=s.NextEntityId++,CardId=id,Def=def,Ability=def.Ability,Row=r,Col=c,
                Size=Math.Max(1,(int)def.Footprint),Hp=def.Hp,MaxHp=def.Hp,Interval=def.Interval,Range=def.Range,
                Damage=def.Dmg,Cooldown=60,Genes=infected ? 1 : 0,Exposure=infected ? 100 : 0};
            if (infected) u.Parts.Add("root_lock");
            s.Units.Add(u); return u;
        }

        [TestCase(-4,"0","0")]
        [TestCase(0,"0","0")]
        [TestCase(.0001,"不足0.01","不足1")]
        [TestCase(.01,"0.01","不足1")]
        [TestCase(.4,"0.4","不足1")]
        [TestCase(.97224,"0.97","不足1")]
        [TestCase(1,"1","1")]
        [TestCase(224.63,"224.63","225")]
        public void LivingHealthNeverReadsAsZero(double amount,string detail,string label)
        {
            Assert.AreEqual(detail,BattleManual.HealthText(amount));
            Assert.AreEqual(label,BattleManual.HealthText(amount,true));
        }

        [Test]
        public void GuideExactlyCoversTheFourLivePoolsAndSpells()
        {
            var cards=BattleManual.Cards().ToArray();
            Assert.AreEqual(43,cards.Length);
            Assert.AreEqual(34,cards.Count(d=>d.Kind=="unit"));
            foreach(string key in ResearchLedger.Protocols)
            {
                Assert.IsNotEmpty(BattleManual.Passive(key));
                var l=new ResearchLedger {data=100,matter=100};
                foreach(var tech in Discovery.All) Assert.IsTrue(l.Learn(tech.Key));
                var pool=CampaignRun.Start(key,true,54,l.Prepare()).Sim.Cards.Select(x=>x.DefId);
                CollectionAssert.AreEquivalent(cards.Where(x=>key=="chaos" || x.Faction==key).Select(x=>x.Id),pool);
            }
            foreach(var card in cards)
            {
                Assert.IsNotEmpty(BattleManual.Rule(card));
                Assert.AreNotEqual(card.Desc,BattleManual.Rule(card),card.Id);
                Assert.IsTrue(card.Requires.All(id=>BattleManual.Requires(card).Contains(Workshop.Name(id))));
            }
            Assert.AreEqual("引力控制器须通电",BattleManual.Requires(Workshop.Card("gravity_lens")));
            Assert.IsFalse(BattleManual.Stats(Workshop.Card("gravity_well")).Contains("威力"));
            StringAssert.Contains("护盾 300",BattleManual.Stats(Workshop.Card("ark_shieldman")));
            foreach(var t in Threat.All) Assert.IsNotEmpty(BattleManual.Prototype(t.Key));
        }

        [Test]
        public void ProductGuideShowsEveryAllowedCombinationAndNoInvalidFitting()
        {
            foreach (var key in Workshop.Products)
            {
                var text=BattleManual.ProductUses(key);
                Assert.IsNotEmpty(text);
                if (Workshop.IsTag(key))
                {
                    Assert.AreEqual(Workshop.Effect(key),text);
                    continue;
                }
                int count=0;
                for(int g=0;g<=4;g++)
                for(int m=0;m<=4;m++)
                {
                    if(g+m==0) continue;
                    string entry=g+"G"+m+"M · "+Workshop.Stability(g,m);
                    bool fits=Workshop.Fits(key,g,m);
                    Assert.AreEqual(fits,text.Split('，').Contains(entry),key+" "+entry);
                    if(fits) count++;
                }
                Assert.AreEqual(count,text.Split('，').Length,key);
            }
        }

        [Test]
        public void GuideSeparatesSiteRestrictionsFromGlobalUnlockWaves()
        {
            var all=Site.All.Select(site=>string.Join("/",BattleManual.SiteRestrictions(site))).ToArray();
            CollectionAssert.AreEqual(new[] {
                "全程排除以下原型及所有变体 · 指挥首脑、飞行幻翼",
                "第 4 波 · 空间 · 齿轮宿主、电磁腐根、飞行幻翼",
                "第 2、3、4 波 · 手性 · 静默异常、隐形暗影",
                "第 3、4 波 · 稳定性 · 静默异常",
                "第 3、4、5 波 · 经济 · 融腐之抚",
                "第 4、5 波 · 空间 · 全部",
                "第 4、5、6 波 · 极端 · 隐形暗影、飞行幻翼",
                "第 3 波 · 经济 · 全部",
                ""
            },all);
        }

        [Test]
        public void InheritedSporesActuallySuppressTheirVictim()
        {
            Setup(); var u=Spawn("wood_wall",2,1);
            var a=s.SpawnVariant("crawler",Strain.Base,2,1.2);
            a.Inherited.Add("blindspore"); Step();
            Assert.AreEqual(2,u.SuppressTimer,.0001);
            a.Hp=0; Step(41); Assert.AreEqual(0,u.SuppressTimer);
        }

        [Test]
        public void ChainPrioritizesAnInheritedPartOnLaterJumps()
        {
            Setup(); var u=Spawn("arc_scatterer",2,0); u.Cooldown=0;
            var first=s.SpawnVariant("crawler",Strain.Base,2,1.5);
            var closer=s.SpawnVariant("crawler",Strain.Base,2,1.7);
            var priority=s.SpawnVariant("crawler",Strain.Base,2,2.6);
            first.Inherited.Add("quarantine"); priority.Inherited.Add("nerve"); Step();
            CollectionAssert.AreEqual(new[]{first.Id,priority.Id,closer.Id},cues.Where(c=>c.Type==BattleCueType.Arc).Select(x=>x.Target));
        }

        [Test]
        public void HostileRoundsTravelBeforeImpactAndCanBeIntercepted()
        {
            Setup();
            var defender=Spawn("wood_wall",2,1);
            var gun=Spawn("ark_infantry",2,3,true);
            Step(); Assert.AreEqual(1,s.Projectiles.Count);
            Assert.AreEqual(gun.CardId,s.Projectiles[0].Rogue.Origin);
            var wall=Spawn("ark_wall",2,2);
            Step(10);
            Assert.Less(wall.Hp,wall.MaxHp);
            Assert.AreEqual(defender.MaxHp,defender.Hp);
            Assert.IsTrue(cues.Exists(x=>x.Hostile && x.Type==BattleCueType.Impact && x.Target==wall.Id));
            Assert.IsEmpty(s.Projectiles);
        }

        [Test]
        public void TurnedMultiShooterRevalidatesEveryMuzzleAndKeepsItsSevenHeads()
        {
            Setup();
            var front=Spawn("wood_wall",2,3);
            var flank=Spawn("wood_wall",0,3);
            var host=Spawn("multi_shooter",2,5,true); host.SynergyLevel=8;
            Step(); front.Hp=0; Step(18);
            var launches=cues.Where(x=>x.Hostile && x.Type==BattleCueType.Launch).ToList();
            CollectionAssert.AreEqual(Enumerable.Range(0,7),launches.Select(x=>x.Head));
            Assert.AreEqual(front.Id,launches[0].Target);
            Assert.IsTrue(launches.Skip(1).All(x=>x.Target==flank.Id));
            Assert.AreEqual(7,s.Enemies.Single().GrayCount);
            StringAssert.Contains("7 头",BattleManual.HostileRule(s.Enemies.Single()));
        }
        [Test]
        public void ReflectedTargetsKeepOneIdentityThroughAChainAndALaterVolley()
        {
            Setup();
            s.Cells[1,3].Shard=2;
            var arc=Spawn("arc_scatterer",0,1); arc.Cooldown=0;
            var onlyEcho=s.SpawnVariant("gearhost",Strain.Base,2,3);
            var next=s.SpawnVariant("gearhost",Strain.Base,2,4);
            onlyEcho.Speed=next.Speed=0;
            Step();
            var chain=cues.Where(c=>c.Type==BattleCueType.Arc).ToArray();
            Assert.AreEqual(2,chain.Length);
            Assert.IsTrue(chain[0].AtImage); Assert.AreEqual(onlyEcho.Id,chain[0].Target);
            Assert.IsTrue(chain[1].FromImage); Assert.AreEqual(next.Id,chain[1].Target);
            var multi=Spawn("multi_shooter",0,0); multi.Cooldown=0;
            Step(5);
            var shots=cues.Where(c=>c.Type==BattleCueType.Launch).ToList();
            Assert.AreEqual(2,shots.Count);
            Assert.IsTrue(shots.All(x=>x.Target==onlyEcho.Id && x.AtImage));
            Step(17);
            Assert.AreEqual(2,cues.Count(c=>c.Type==BattleCueType.Impact && c.AtImage));
        }

        [Test]
        public void OnePulseCrossingTheBodyAndItsImageLowersStabilityOnce()
        {
            foreach(int sourceRow in new[]{0,1})
            {
                Setup(); s.Cells[1,3].Shard=2;
                var rad=Spawn("ark_rad",sourceRow,2);
                rad.Cooldown=0;
                var enemy=s.SpawnVariant("gearhost",Strain.Base,2,3);
                enemy.Speed=0;
                Step(12);
                Assert.AreEqual(95,enemy.Stability);
                Assert.Less(enemy.Hp,enemy.MaxHp);
                Assert.AreEqual(1,cues.Count(c=>c.Type==BattleCueType.Pulse));
            }
        }

        [Test]
        public void AReflectedShieldOrRewindNeverBecomesAnAttack()
        {
            foreach(string key in new[]{"ark_shieldman","chrono_anchor"})
            {
                Setup(); s.Cells[1,2].Shard=2;
                var help=Spawn(key,1,2);
                var enemy=s.SpawnVariant("gearhost",Strain.Base,2,4);
                enemy.Speed=0;
                Step(20);
                Assert.IsNotNull(s.ImageOf(help.Id));
                Assert.AreEqual(enemy.MaxHp,enemy.Hp,key);
            }
        }

        [Test]
        public void HostileFieldUsesTheTravelTimeAndOnlyHitsOncePerDefender()
        {
            Setup(); var near=Spawn("wood_wall",2,4); var far=Spawn("wood_wall",2,2);
            var source=Spawn("ark_rad",2,5,true); source.Range=3;
            Step(4); Assert.AreEqual(1,s.HostileWaves.Count);
            Assert.AreEqual(near.MaxHp,near.Hp);
            var wave=s.HostileWaves.Single().Wave;
            Step(); Assert.Less(near.Hp,near.MaxHp);
            Step(19); Assert.AreEqual(far.MaxHp,far.Hp);
            Step(); Assert.Less(far.Hp,far.MaxHp);
            Assert.AreEqual(2,wave.Hit.Count);
            Assert.AreEqual(1,cues.Count(c=>c.Target==near.Id && c.Type==BattleCueType.Impact));
            Assert.IsEmpty(s.HostileWaves);
        }

        [Test]
        public void RogueFrequencyDropsStabilityWithoutDoingDirectDamage()
        {
            Setup(); var target=Spawn("wood_wall",1,1);
            var source=Spawn("gravity_well",2,5,true); source.ObsSpace=true;
            Step();
            Assert.AreEqual(target.MaxHp,target.Hp);
            Assert.AreEqual(5,target.Instability);
            Assert.IsTrue(cues.Exists(c=>c.Type==BattleCueType.Beam && c.Hostile && c.Target==target.Id));
            double before=s.Enemies[0].ColF; Step(12); Assert.Less(s.Enemies[0].ColF,before);
        }

        [Test]
        public void GrayShieldIsSupportAndGrayObservationMarksRealTargets()
        {
            Setup();
            var defender=Spawn("wood_wall",2,1);
            var ally=s.SpawnVariant("crawler",Strain.Base,1,5);
            ally.Hp=50;
            Spawn("ark_shieldman",2,5,true);
            Spawn("observer",2,4,true);
            Step();
            Assert.Greater(ally.Hp,50);
            Assert.Less(s.Enemies.Single(e=>e.Origin=="ark_shieldman").Damage,30);
            Assert.Greater(defender.GrayMarkUntil,s.Time);
            Assert.IsTrue(cues.Exists(x=>x.Hostile && x.Type==BattleCueType.Heal && x.Target==ally.Id));
        }

        [Test]
        public void FirstBattleGuidanceReflectsPrerequisitesAndActualReadiness()
        {
            var battle=CampaignRun.Start("third",false,42,new Deployment());
            s=battle.Sim;
            StringAssert.Contains("空间蓄能器",Adjutant.Front(s));
            Assert.IsTrue(battle.Issue(CampaignRun.Action.Deploy,0,0,card:"space_accumulator"));
            StringAssert.Contains("观测节点",Adjutant.Front(s));
            Assert.IsTrue(battle.Issue(CampaignRun.Action.Deploy,0,1,card:"protocol_tower"));
            StringAssert.Contains("标记观察者",Adjutant.Front(s));
            Assert.IsTrue(battle.Issue(CampaignRun.Action.EarlyStart));
            for (int i=0;i<500 && s.Enemies.Count==0;i++) battle.Step();
            StringAssert.Contains("电磁震荡",Adjutant.Front(s));
            Assert.IsTrue(battle.Issue(CampaignRun.Action.Deploy,0,5,card:"emp_beacon"));
            StringAssert.DoesNotContain("电磁震荡",Adjutant.Front(s));
            Assert.IsEmpty(Adjutant.Front(CampaignRun.Start("third",true,42,new Deployment()).Sim));
        }

        [Test]
        public void LiveBriefingUsesSupportActionsAndPostureModifiers()
        {
            Setup();
            var caster=Spawn("observer",1,1);
            caster.ObsScatter=true;
            caster.HasteTimer=1; caster.HasteBonus=.5;
            caster.SuppressTimer=2;
            Assert.AreEqual(caster.Interval*1.2/1.5*.5,s.ActionInterval(caster),1e-6);
            Assert.AreEqual(caster.Interval*1.2/1.5,s.ActionInterval(caster,true),1e-6);
            Assert.That(BattleManual.Activity(s,Spawn("ark_shieldman",1,2)),Does.Contain("授盾"));
            Assert.That(BattleManual.Activity(s,Spawn("gravity_well",2,1)),Does.Contain("降稳"));
            Assert.That(BattleManual.Activity(s,Spawn("chrono_anchor",2,2)),Does.Contain("回溯"));
            var gravity=Spawn("overclock",2,3);
            Assert.AreEqual(0,s.ActionInterval(gravity));
            Assert.AreEqual(0,s.ActionInterval(gravity,true));
            Assert.That(BattleManual.Activity(s,gravity),Does.Contain("引力"));
            Assert.That(BattleManual.Activity(s,Spawn("ark_oil",4,0)),Is.Empty);
        }

        [Test]
        public void ReadoutPredictsActualFireAndNeverAdvancesTheClock()
        {
            Setup();
            var rifle=Spawn("ark_infantry",1,1);
            rifle.Cooldown=0;
            s.Cells[1,1].Prion=false;
            var target=s.SpawnVariant("crawler",Strain.Base,1,3.1);
            target.Speed=0;
            var rng=s.RngState;
            double t=s.Time;
            double power=s.ActionStrength(rifle);
            Assert.AreEqual(1.2*rifle.Damage,power,.001);
            Assert.AreEqual(rifle.Damage*SpatialLab.MirrorPower,s.ActionStrength(rifle,true),.001);
            Assert.AreEqual(rng,s.RngState); Assert.AreEqual(t,s.Time);
            Step();
            Assert.AreEqual(power,s.Projectiles.Single().Damage,.001);
            Assert.AreEqual(s.ActionInterval(rifle),rifle.Cooldown,.001);
            s.Cells[1,1].Prion=true;
            Assert.AreEqual(rifle.Damage,s.ActionStrength(rifle),.001);
        }

        [Test]
        public void AcidNumbersUseTheVariantRangeAndRealRangedCooldown()
        {
            Setup();
            var wall=Spawn("wood_wall",1,1);
            var e=s.SpawnVariant("acid_spitter",Strain.Scale,1,3);
            e.AttackCooldown=0;
            Assert.Less(e.Reach,e.Def.Range);
            double hp=wall.Hp;
            Step();
            Assert.AreEqual(s.ShotDelay(e),e.AttackCooldown,.001);
            var pool=s.AcidCells.Single();
            Assert.AreEqual(CanonicalSimulation.AcidLifetime(e),pool.ExpiresAt-s.Time,.001);
            Assert.AreEqual(hp-CanonicalSimulation.ShotPower(e)-pool.Dps*CanonicalSimulation.DefaultStep,wall.Hp,.001);
            e.SlowTimer=3; e.SlowFactor=.45;
            Assert.Less(s.WalkSpeed(e),e.Speed);
        }

        [Test]
        public void GraySniperAndArcRetainSeparateReachAndTargetCounts()
        {
            Setup();
            var first=Spawn("wood_wall",2,3); var second=Spawn("wood_wall",2,2);
            var third=Spawn("wood_wall",2,1);
            var sniper=Spawn("ark_sniper",2,5,true); sniper.Level=1;
            Step();
            Assert.AreEqual(1,cues.Count(c=>c.Hostile && c.Type==BattleCueType.Pierce));
            Assert.Less(second.Hp,second.MaxHp); Assert.AreEqual(first.MaxHp,first.Hp);
            Step(9); Assert.Less(first.Hp,first.MaxHp); Assert.AreEqual(third.MaxHp,third.Hp);
            Spawn("arc_scatterer",2,5,true);
            Step();
            Assert.AreEqual(3,cues.Count(c=>c.Hostile && c.Type==BattleCueType.Arc));
            Assert.Less(third.Hp,third.MaxHp);
        }
    }
}
