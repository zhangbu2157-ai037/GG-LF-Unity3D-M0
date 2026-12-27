using GeneGearSim.Canonical;
using NUnit.Framework;
using UnityEngine;

namespace GeneGearTests
{
    public class WaveReportTests
    {
        static CanonicalSimulation EmptyWave()
        {
            var sim = new CanonicalSimulation("chaos",42,campaign:true,legacyMixedCampaign:true);
            Assert.IsTrue(sim.StartWave());
            sim.SpawnQueue.Clear();
            return sim;
        }

        [Test]
        public void ChargeOnlyRemainingCoreAndKeepLeakRoute()
        {
            var sim = EmptyWave();
            sim.Core = 3;
            var e = sim.SpawnEnemyAt("crawler",0,-.47,50);
            e.Speed = 1;
            e.PosRow = .499;
            sim.GravityLensFields.Add(new GravityLensField { Row=2, Col=0, NextTick=2, ExpiresAt=3 });
            sim.SpawnEnemyAt("biter",3,6);
            sim.Step();
            Assert.AreEqual(SimPhase.Lost,sim.Phase);
            var w = sim.Reports[0];
            Assert.IsTrue(w.Lost);
            Assert.AreEqual(1,w.Remaining["biter"]);
            Assert.AreEqual(1,w.Breaches.Count);
            Assert.AreEqual("1>2",w.Breaches[0].Route);
            Assert.AreEqual(3,w.Breaches[0].CoreLoss);
            Assert.AreEqual(50,w.Breaches[0].Hp);
            sim.Step();
            Assert.AreEqual(1,sim.Reports.Count);
        }

        [Test]
        public void ProjectileOverkillDoesNotInflateTotalsAndRepairIsSeparate()
        {
            var sim = EmptyWave();
            sim.SpawnEnemyAt("crawler",2,3,5);
            sim.SpawnEnemyAt("crawler",1,-.55);
            sim.Projectiles.Add(new CanonicalProjectile {
                RowF = 2, Row = 2, Col = 2.9, DirCol = 1, MaxTravel = 4,
                SourceCard = "sprout", Damage = 1000
            });
            sim.Step();
            var w = sim.Reports[0];
            Assert.AreEqual(5,w.Dealt["sprout"]);
            Assert.AreEqual(1,w.Kills);
            Assert.AreEqual(2,w.Spawned["crawler"]);
            Assert.AreEqual(6,w.Repair);
            Assert.AreEqual(w.StartCore-w.Breaches[0].CoreLoss+w.Repair,w.EndCore);
            Assert.IsTrue(sim.StartWave());
            Assert.AreEqual(1,sim.Reports.Count);
        }

        [Test]
        public void BarragePreviewUsesActualAreaWithoutSpendingOrChangingErrors()
        {
            var sim = EmptyWave();
            sim.Energy = 1000;
            Assert.IsTrue(sim.TryDeploy("ark_oil",0,1));
            var inside = sim.SpawnEnemyAt("crawler",3,5.85,2000);
            var outside = sim.SpawnEnemyAt("crawler",3,5.91,2000);
            var def = GeneGearSim.GameData.Card("ark_barrage");
            double energy = sim.Energy;
            uint seed = sim.RngState;
            sim.LastError = "preserve";
            Assert.AreEqual(4,sim.SpellArea(def,0,0).Count);
            var area = sim.SpellArea(def,2,4);
            Assert.AreEqual(9,area.Count);
            Assert.IsTrue(CanonicalSimulation.SpellHits(inside,area));
            Assert.IsFalse(CanonicalSimulation.SpellHits(outside,area));
            Assert.AreEqual(energy,sim.Energy);
            Assert.AreEqual(seed,sim.RngState);
            Assert.AreEqual("preserve",sim.LastError);
            Assert.IsTrue(sim.TryDeploy(def.Id,2,4));
            Assert.AreEqual(2000-def.Damage,inside.Hp);
            Assert.AreEqual(2000,outside.Hp);
        }

        [Test]
        public void SaveReplayRebuildsReportsWithoutAppendingDuplicates()
        {
            var run = new CampaignRun("plant",false,42);
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            while (run.ticks < 4000 && run.Sim.Reports.Count == 0) run.Step();
            var before = run.Sim.Reports[0];
            string save = JsonUtility.ToJson(run);
            Assert.IsFalse(save.Contains("Breaches"));
            var copy = JsonUtility.FromJson<CampaignRun>(save);
            for (int i=0; i<2; i++)
            {
                Assert.IsTrue(copy.Restore("plant",false));
                Assert.AreEqual(1,copy.Sim.Reports.Count);
                var after = copy.Sim.Reports[0];
                Assert.AreEqual(before.EndCore,after.EndCore);
                Assert.AreEqual(before.Breaches[0].Seconds,after.Breaches[0].Seconds);
                Assert.AreEqual(before.Breaches[0].Id,after.Breaches[0].Id);
                Assert.AreEqual(before.Breaches.Count,after.Breaches.Count);
            }
        }
    }
}
