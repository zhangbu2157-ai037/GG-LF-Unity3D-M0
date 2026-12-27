using System.Collections;
using System.Collections.Generic;
using GeneGearSim;
using GeneGearSim.Canonical;
using GeneGearView;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GeneGearTests
{
    public class BattleRigTests
    {
        [Test]
        public void SharedTileStyleIsolatedOnHoverAndTerrainChange()
        {
            var sim = new CanonicalSimulation("plant",42);
            var board = new GameObject("TileStyleTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                var a = board.transform.Find("Tile_0_0").GetComponent<Renderer>();
                var b = board.transform.Find("Tile_0_1").GetComponent<Renderer>();
                var root = a.sharedMaterial;
                Assert.AreSame(root,b.sharedMaterial);
                board.HoverRow = board.HoverCol = 0;
                board.Refresh(.016f);
                Assert.AreNotSame(root,a.sharedMaterial);
                Assert.AreSame(root,b.sharedMaterial);
                board.HoverRow = -1;
                board.Refresh(.016f);
                Assert.AreSame(root,a.sharedMaterial);
                sim.Cells[0,0].Prion = true;
                board.Refresh(.016f);
                Assert.AreNotSame(root,a.sharedMaterial);
                Assert.AreEqual(.1f,a.transform.localScale.y,.001f);
                Assert.AreSame(root,b.sharedMaterial);
                Assert.AreEqual(.22f,b.transform.localScale.y,.001f);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void ShieldSharesHealthBorderAndDisappearsAtZero()
        {
            var sim = CanonicalSimulation.CreateSandbox("sprout");
            var u = sim.SandboxUnit;
            var board = new GameObject("ShieldTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                u.ShieldHp = 250;
                u.ShieldMax = 1000;
                board.Refresh(.02f);
                var mesh = board.transform.Find("Health bars").GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                Assert.AreEqual(16,mesh.vertexCount);
                Assert.Less(Vector3.Distance(v[1],v[8]),.0001f);
                Assert.Less(Vector3.Distance(v[2],v[11]),.0001f);
                Assert.AreEqual(.2f,Vector3.Distance(v[12],v[15]),.001f);
                u.ShieldHp = u.ShieldMax;
                board.Refresh(.02f);
                v = mesh.vertices;
                Assert.AreEqual(.8f,Vector3.Distance(v[12],v[15]),.001f);
                u.ShieldHp = 0;
                u.Shield = 2; // Quarantine charges are not shield HP.
                board.Refresh(.02f);
                Assert.AreEqual(8,mesh.vertexCount);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void HealthGeometryShrinksOnDeathAndClearsOnRecall()
        {
            var sim = CanonicalSimulation.CreateSandbox("sprout");
            var foe = sim.SpawnEnemyAt("crawler",2,4,500);
            var board = new GameObject("BarTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                board.Refresh(.016f);
                var mesh = board.transform.Find("Health bars").GetComponent<MeshFilter>().sharedMesh;
                Assert.AreEqual(16,mesh.vertexCount);
                Assert.AreEqual(24,mesh.triangles.Length);
                foe.Hp = 250;
                board.Refresh(.016f);
                var v = mesh.vertices;
                Assert.AreEqual(.4f,Vector3.Distance(v[12],v[15]),.001f);
                foe.Hp = 0;
                board.Refresh(.016f);
                Assert.AreEqual(8,mesh.vertexCount);
                Assert.AreEqual(12,mesh.triangles.Length);
                Assert.IsTrue(sim.BenchUnit(sim.SandboxUnit.Id));
                board.Refresh(.016f);
                Assert.AreEqual(0,mesh.vertexCount);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [TestCase(1,7,3,7)]
        [TestCase(7,7,7,9)]
        [TestCase(7,7,9,9)]
        public void ExpansionRetainsOldCellsAndStagesConstruction(int rows,int cols,int nextRows,int nextCols)
        {
            var sim = new CanonicalSimulation("plant",42,campaign: true);
            sim.ExpandBoardTo(rows,cols);
            var board = new GameObject("RisingBoard").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                board.Refresh(.01f);
                var kept = board.transform.Find("Tile_0_0");
                var center = kept.position;
                var scene = board.transform.Find("SceneDetail");
                var platform = scene.Find("PlatformBase");
                var water = scene.Find("Water");
                Assert.IsTrue(sim.ExpandBoardTo(nextRows,nextCols));
                board.Refresh(.05f);
                Assert.IsTrue(board.IsExpanding);
                Assert.IsFalse(board.PickTile(Vector2.zero,out _,out _));
                var strip = scene.Find("RisingFoundation/PlatformBaseExtension");
                Assert.Less(strip.position.y+strip.localScale.y*.5f,water.position.y);
                var pos = strip.position;
                board.Refresh(0);
                Assert.AreEqual(pos,strip.position);
                board.Refresh(1.4f);
                Assert.Greater(strip.position.y+strip.localScale.y*.5f,water.position.y);
                var corner = board.transform.Find("Tile_0_0");
                Assert.IsFalse(corner.gameObject.activeSelf);
                board.Refresh(.45f);
                Assert.IsFalse(corner.gameObject.activeSelf);
                var first = board.transform.Find(rows < nextRows ? "Tile_0_"+(nextCols/2) : "Tile_"+(nextRows/2)+"_0");
                Assert.IsTrue(first.gameObject.activeSelf);
                Assert.Less(first.localScale.x,.96f);
                board.Refresh(1.2f);
                Assert.IsFalse(board.IsExpanding);
                Assert.AreEqual(center,kept.position);
                Assert.AreEqual((nextRows-rows)/2,kept.GetComponent<TileMarker>().Row);
                Assert.AreEqual((nextCols-cols)/2,kept.GetComponent<TileMarker>().Col);
                Assert.AreEqual(.96f,corner.localScale.x,.001f);
                Assert.AreEqual(nextRows+.7f,platform.localScale.z,.001f);
                Assert.AreEqual(nextCols+.7f,platform.localScale.x,.001f);
                Assert.AreEqual(nextRows*nextCols,board.GetComponentsInChildren<TileMarker>().Length);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void EntityPickingUsesRenderedModelsAndIgnoresRetiredEnemy()
        {
            var sim = CanonicalSimulation.CreateSandbox("sprout");
            var enemy = sim.SpawnEnemyAt("crawler",2,4,500);
            var board = new GameObject("PickTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                board.Refresh(.01f);
                board.Refresh(.4f);
                var shooter = board.transform.Find("Unit3D_sprout");
                var crawler = board.transform.Find("Enemy3D_crawler");
                var click = Camera.main.WorldToScreenPoint(shooter.position+Vector3.up*.6f);
                Assert.IsTrue(board.PickEntity(click,out int id,out bool foe));
                Assert.IsFalse(foe);
                Assert.AreEqual(sim.SandboxUnit.Id,id);
                click = Camera.main.WorldToScreenPoint(crawler.position+Vector3.up*.32f);
                Assert.IsTrue(board.PickEntity(click,out id,out foe));
                Assert.IsTrue(foe);
                Assert.AreEqual(enemy.Id,id);
                enemy.Hp = 0;
                board.Refresh(.05f);
                Assert.IsFalse(board.PickEntity(click,out _,out _));
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void RecallAndRedeploySurviveCampaignReplay()
        {
            var run = new CampaignRun("plant",false,42);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"));
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,1,card:"sprout"));
            int id = run.Sim.UnitAtCell(0,1).Id;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Recall,0,1));
            Assert.IsFalse(run.Issue(CampaignRun.Action.Redeploy,0,0,id));
            Assert.IsTrue(run.Issue(CampaignRun.Action.Redeploy,0,2,id));
            Assert.IsTrue(run.Restore("plant",false));
            Assert.AreEqual(0,run.Sim.Bench.Count);
            Assert.AreEqual(id,run.Sim.UnitAtCell(0,2).Id);
        }

        [Test]
        public void SaveRoundTripPreservesSameTickOrderAndMotes()
        {
            var run = new CampaignRun("plant", false, 42u);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy, 0, 0, card:"sym_amp"));
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy, 0, 1, card:"sprout"));
            for (int i = 0; i < 80; i++) run.Step();
            Assert.IsTrue(run.Issue(CampaignRun.Action.Collect,id:run.Sim.Motes[0].Id));
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            for (int i = 0; i < 60; i++) run.Step();
            var copy = JsonUtility.FromJson<CampaignRun>(JsonUtility.ToJson(run));
            Assert.IsFalse(copy.Restore("human", false));
            Assert.IsTrue(copy.Restore("plant", false));
            Assert.AreEqual(run.Sim.Energy,copy.Sim.Energy);
            Assert.AreEqual(run.Sim.NextEntityId,copy.Sim.NextEntityId);
            Assert.AreEqual(run.Sim.MoteRngState,copy.Sim.MoteRngState);
            Assert.AreEqual(run.Sim.Units.Count,copy.Sim.Units.Count);
            Assert.AreEqual(run.Sim.Phase,copy.Sim.Phase);
            copy.version++;
            Assert.IsFalse(copy.Restore("plant", false));
        }

        [TestCase("sprout", BattleCueType.Launch)]
        [TestCase("ark_sniper", BattleCueType.Launch)]
        [TestCase("multi_shooter", BattleCueType.Launch)]
        [TestCase("arc_scatterer", BattleCueType.Arc)]
        [TestCase("ark_infantry", BattleCueType.Launch)]
        [TestCase("ark_rad", BattleCueType.Pulse)]
        [TestCase("observer", BattleCueType.Beam)]
        public void AttackDrawsAtActualShotAndDoesNotChangeSimulation(string card, BattleCueType expected)
        {
            var sim = CanonicalSimulation.CreateSandbox(card);
            var reference = CanonicalSimulation.CreateSandbox(card);
            var enemy = sim.SpawnEnemyAt("crawler",2,3,500);
            var other = reference.SpawnEnemyAt("crawler",2,3,500);
            var board = new GameObject("EffectTest").AddComponent<BoardView3D>();
            var existingCamera = Camera.main;
            try
            {
                board.Init(sim);
                var fx = board.transform.Find("Battle effects");
                var mesh = fx.GetComponent<MeshFilter>().sharedMesh;
                Assert.IsNull(fx.GetComponent<Collider>());
                board.Refresh(.01f);
                Assert.AreEqual(0,mesh.vertexCount);
                bool fired = false, hit = false;
                sim.Presented += cue => {
                    if (cue.Type == expected && cue.Card == card) fired = true;
                    if (cue.Target == enemy.Id && cue.Type == BattleCueType.Impact) hit = true;
                };
                bool drawn = false;
                for (int i = 0; i < 30; i++)
                {
                    sim.StepSandbox(.05);
                    reference.StepSandbox(.05);
                    board.Refresh(.05f);
                    if (fired && mesh.vertexCount > 0) drawn = true;
                    Assert.AreEqual(other.Hp, enemy.Hp);
                }
                Assert.IsTrue(drawn);
                if (expected == BattleCueType.Launch) Assert.IsTrue(hit);
                if (expected == BattleCueType.Beam) Assert.Greater(enemy.MarkTimer,0);
                Assert.AreEqual(reference.RngState,sim.RngState);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (existingCamera == null && Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void NoTargetNoMuzzleAndPointBlankHitIsEmittedOnlyOnce()
        {
            var sim = CanonicalSimulation.CreateSandbox("ark_infantry");
            var cues = new List<BattleCue>();
            sim.Presented += cues.Add;
            sim.SandboxUnit.Cooldown = 0;
            sim.StepSandbox(.05);
            Assert.IsEmpty(cues);
            var u = sim.SandboxUnit;
            var enemy = sim.SpawnEnemyAt("crawler",u.Row,u.Col+.16,500);
            sim.StepSandbox(.05);
            Assert.AreEqual(2,cues.Count);
            Assert.AreEqual(BattleCueType.Launch,cues[0].Type);
            Assert.AreEqual(BattleCueType.Impact,cues[1].Type);
            Assert.AreEqual(cues[0].Projectile,cues[1].Projectile);
            Assert.AreEqual(enemy.Id,cues[1].Target);
            Assert.IsEmpty(sim.Projectiles);
            sim.StepSandbox(.05);
            Assert.AreEqual(2,cues.Count);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ProjectileAfterExpansionHitsInterceptorOrExpiresWithoutFalseImpact(bool intercept)
        {
            var sim = CanonicalSimulation.CreateSandbox("sprout");
            var cues = new List<BattleCue>();
            sim.Presented += cues.Add;
            var u = sim.SandboxUnit;
            var first = sim.SpawnEnemyAt("crawler",u.Row,u.Col+2,500);
            u.Cooldown = 0;
            sim.StepSandbox(.05);
            Assert.AreEqual(1,sim.Projectiles.Count);
            Assert.AreEqual(first.Id,cues[0].Target);
            first.Hp = 0;
            u.Cooldown = 50;
            Assert.IsTrue(sim.ExpandBoardTo(7,7));
            var blocker = intercept ? sim.SpawnEnemyAt("crawler",u.Row,u.Col+1,500) : null;
            if (blocker != null) blocker.Speed = 0;
            for (int i=0;i<12;i++) sim.StepSandbox(.05);
            Assert.IsEmpty(sim.Projectiles);
            Assert.AreEqual(intercept ? 2 : 1,cues.Count);
            if (intercept)
            {
                Assert.AreEqual(BattleCueType.Impact,cues[1].Type);
                Assert.AreEqual(blocker.Id,cues[1].Target);
                Assert.AreEqual(cues[0].Projectile,cues[1].Projectile);
                Assert.AreEqual(cues[0].X+1,cues[1].X,.001);
                Assert.AreEqual(cues[0].Z,cues[1].Z,.001);
            }
        }

        [Test]
        public void ArcFollowsPreviousVictimEvenWhenFirstHitKillsIt()
        {
            var s = CanonicalSimulation.CreateSandbox("arc_scatterer");
            var a = s.SpawnEnemyAt("crawler",2,3,1);
            var b = s.SpawnEnemyAt("crawler",2,3.6,500);
            var links = new List<BattleCue>();
            s.Presented += cue => { if (cue.Type == BattleCueType.Arc) links.Add(cue); };
            s.SandboxUnit.Cooldown = 0;
            s.StepSandbox(.05);
            Assert.IsFalse(a.Alive);
            Assert.AreEqual(2,links.Count);
            Assert.AreEqual(s.SandboxUnit.Id,links[0].Source);
            Assert.AreEqual(a.Id,links[0].Target);
            Assert.AreEqual(a.Id,links[1].Source);
            Assert.IsTrue(links[1].EnemySource);
            Assert.AreEqual(links[0].X,links[1].FromX);
            Assert.AreEqual(b.Id,links[1].Target);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SniperExtraHitUsesActualVictimAndLevel(bool suppressed)
        {
            var s = CanonicalSimulation.CreateSandbox("ark_sniper");
            var amp = CanonicalSimulation.CreateSandbox("ark_amp").SandboxUnit;
            amp.Id = s.NextEntityId++;
            amp.Row = 0;
            s.Units.Add(amp);
            s.SandboxUnit.Cooldown = 0;
            s.SpawnEnemyAt(suppressed ? "wallbreaker" : "crawler",2,3,500);
            var b = s.SpawnEnemyAt("crawler",2,3.6,500);
            s.SpawnEnemyAt("crawler",2,4,500);
            var hits = new List<int>();
            s.Presented += cue => { if (cue.Type == BattleCueType.Pierce) hits.Add(cue.Target); };
            s.StepSandbox(.05);
            Assert.AreEqual(suppressed ? 0 : 1,s.SandboxUnit.Level);
            if (suppressed)
            {
                Assert.IsEmpty(hits);
                Assert.AreEqual(500,b.Hp);
            }
            else
            {
                CollectionAssert.AreEqual(new[] { b.Id },hits);
                Assert.Less(b.Hp,500);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HealingFeedbackRequiresActualRecovery(bool damaged)
        {
            var s = new CampaignRun("plant",false,42).Sim;
            Assert.IsTrue(s.TryDeploy("sym_amp",0,0));
            if (damaged) s.Units[0].Hp -= 10;
            var heals = new List<int>();
            s.Presented += cue => { if (cue.Type == BattleCueType.Heal) heals.Add(cue.Target); };
            Assert.IsTrue(s.TryDeploy("purge_spore",0,0),s.LastError);
            Assert.AreEqual(damaged ? 1 : 0,heals.Count);
            if (damaged) Assert.AreEqual(s.Units[0].Id,heals[0]);
        }

        [Test]
        public void AcidAndShieldUseOppositeSourcesAndSameAlly()
        {
            var s = CanonicalSimulation.CreateSandbox("ark_shieldman");
            var ally = CanonicalSimulation.CreateSandbox("ark_infantry").SandboxUnit;
            ally.Id = s.NextEntityId++;
            ally.Col = 3;
            s.Units.Add(ally);
            var enemy = s.SpawnEnemyAt("acid_spitter",2,4,500);
            enemy.AttackCooldown = s.SandboxUnit.Cooldown = 0;
            BattleCue acid = default, shield = default;
            s.Presented += cue => {
                if (cue.Type == BattleCueType.Shield) shield = cue;
                if (cue.Type == BattleCueType.Acid) acid = cue;
            };
            s.StepSandbox(.05);
            Assert.AreEqual(s.SandboxUnit.Id,shield.Source);
            Assert.AreEqual(ally.Id,shield.Target);
            Assert.AreEqual(enemy.Id,acid.Source);
            Assert.IsTrue(acid.EnemySource);
            Assert.AreEqual(ally.Id,acid.Target);
            Assert.AreEqual(ally.Col,s.AcidCells[0].Col);
        }

        [Test]
        public void FastMoteSweepIsBoundedByEndpointsAndTouchHasMoreTolerance()
        {
            var run = new CampaignRun("plant",false,42);
            var board = new GameObject("SwipeTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(run.Sim);
                var m = new CanonicalMote { Id=5, Row=2, ColF=3, Value=22, MaxLife=6, Life=6 };
                run.Sim.Motes.Add(m);
                Vector2 p = Camera.main.WorldToScreenPoint(ViewState.CellToWorld(m.Row,m.ColF,
                    run.Sim.Rows,run.Sim.Cols)+Vector3.up*1.38f);
                float radius = Mathf.Max(18,Screen.height*.033f);
                Vector2 side = Vector2.right*radius*4;
                Assert.AreEqual(5,board.PickMote(p-side,p+side,false));
                Assert.AreEqual(-1,board.PickMote(p+side,p+side*2,true));
                p.y += radius*1.18f;
                Assert.AreEqual(-1,board.PickMote(p-side,p+side,false));
                Assert.AreEqual(5,board.PickMote(p+side,p-side,true));
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void MoteSelectionUsesScreenCoordinatesAndClearsAfterCollection()
        {
            var run = new CampaignRun("plant",false,42);
            var board = new GameObject("MoteTest").AddComponent<BoardView3D>();
            var existingCamera = Camera.main;
            try
            {
                board.Init(run.Sim);
                for (int i = 0; i < 80; i++) run.Step();
                var m = run.Sim.Motes[0];
                board.Refresh(.05f);
                var point = Camera.main.WorldToScreenPoint(ViewState.CellToWorld(0,m.ColF,1,7)+Vector3.up*1.38f);
                Assert.AreEqual(m.Id,board.PickMote(point));
                Assert.IsTrue(run.Issue(CampaignRun.Action.Collect,id:m.Id));
                Assert.AreEqual(-1,board.PickMote(point));
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (existingCamera == null && Camera.main != null) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        private static IEnumerable<string> Models()
        {
            foreach (var card in GameData.Cards.Values) if (card.Kind == "unit") yield return card.Id;
            foreach (var enemy in GameData.Enemies.Values) yield return enemy.Id;
        }

        [TestCaseSource(nameof(Models))]
        public void SkinBindsAndDeforms(string id)
        {
            var def = GameData.Card(id);
            var rig = ModelFactory3D.BuildRig(id, def?.Faction ?? "enemy", def == null);
            var baked = new Mesh();
            try
            {
                var skin = rig.GetComponent<SkinnedMeshRenderer>();
                var mesh = skin.sharedMesh;
                var bones = skin.bones;
                Assert.AreEqual(id, mesh.name);
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    Assert.AreEqual(1,mesh.subMeshCount);
                    Assert.AreEqual(1,skin.sharedMaterials.Length);
                    Assert.AreEqual("GeneGear/UnitPalette",skin.sharedMaterial.shader.name);
                    Assert.AreEqual(mesh.vertexCount,mesh.colors32.Length);
                }
                Assert.GreaterOrEqual(bones.Length, 3);
                Assert.AreEqual(bones.Length, mesh.bindposes.Length);
                Assert.AreEqual(mesh.vertexCount, mesh.boneWeights.Length);
                Assert.IsNull(rig.GetComponentInChildren<Collider>());
                foreach (var w in mesh.boneWeights)
                {
                    if (w.boneIndex0 < 0 || w.boneIndex0 >= bones.Length ||
                        w.boneIndex1 < 0 || w.boneIndex1 >= bones.Length ||
                        w.weight0 < w.weight1 || Mathf.Abs(w.weight0 + w.weight1 - 1f) > .0001f)
                        Assert.Fail("Invalid bone weights");
                }
                skin.BakeMesh(baked);
                var rest = baked.vertices;
                var source = mesh.vertices;
                for (int i = 0; i < source.Length; i++)
                    if (!((source[i] - rest[i]).sqrMagnitude < .000001f)) Assert.Fail("Bind pose mismatch");
                var pose = RigPose.Rest(.54f);
                pose.AttackAge = .08f;
                pose.Walking = 1f;
                pose.Stride = 1.4f;
                rig.Sample(pose);
                skin.BakeMesh(baked);
                var moved = baked.vertices;
                float maxDelta = 0;
                for (int i = 0; i < moved.Length; i++)
                {
                    if (!(moved[i].sqrMagnitude < 16f)) Assert.Fail("Non-finite or out-of-range position");
                    maxDelta = Mathf.Max(maxDelta, (moved[i] - rest[i]).sqrMagnitude);
                }
                Assert.Greater(maxDelta, .000001f);
                Assert.AreEqual(Vector3.one, rig.transform.localScale);
                Assert.AreEqual(Quaternion.identity, rig.transform.rotation);
            }
            finally
            {
                Object.DestroyImmediate(rig.gameObject);
                Object.DestroyImmediate(baked);
            }
        }

        [TestCaseSource(nameof(Models))]
        public void IdleIsSlowAndContinuousAcrossAllBones(string id)
        {
            var card = GameData.Card(id);
            var rig = ModelFactory3D.BuildRig(id,card?.Faction ?? "enemy",card == null);
            try
            {
                var bones = rig.GetComponent<SkinnedMeshRenderer>().bones;
                var rotations = new Quaternion[bones.Length];
                var positions = new Vector3[bones.Length];
                var scales = new Vector3[bones.Length];
                for (int frame=0;frame<=540;frame++)
                {
                    rig.Sample(RigPose.Rest(frame/60f));
                    for (int i=0;i<bones.Length;i++)
                    {
                        var bone = bones[i];
                        if (frame>0 && (Quaternion.Angle(rotations[i],bone.localRotation) > .40f ||
                            Vector3.Distance(positions[i],bone.localPosition) > .001f ||
                            Vector3.Distance(scales[i],bone.localScale) > .004f))
                            Assert.Fail($"{id}/{bone.name} idle discontinuity at frame {frame}");
                        rotations[i] = bone.localRotation;
                        positions[i] = bone.localPosition;
                        scales[i] = bone.localScale;
                    }
                }
                var hit = RigPose.Rest(9);
                hit.HitAge = .045f;
                rig.Sample(hit);
                Assert.Greater(Quaternion.Angle(rotations[1],bones[1].localRotation),1f);
                hit.HitAge = .4f;
                rig.Sample(hit);
                Assert.AreEqual(rotations[1],bones[1].localRotation);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void PassiveTimersAndUpkeepNeverStartAnAttackOrFlinch()
        {
            foreach (var card in GameData.Cards.Values)
            {
                if (card.Kind != "unit") continue;
                var sim = CanonicalSimulation.CreateSandbox(card.Id);
                var u = sim.SandboxUnit;
                var view = new ViewState();
                view.Sync(sim,.3f);
                for (int tick=0;tick<150;tick++)
                {
                    sim.StepSandbox(.05);
                    view.Sync(sim,.05f);
                    var pose = view.Units[u.Id].Animation;
                    Assert.Greater(pose.AttackAge,1f,card.Id);
                    Assert.Greater(pose.HitAge,1f,card.Id);
                }
            }
        }

        static CanonicalSimulation MakeShooter(int neighbours)
        {
            var sim = CanonicalSimulation.CreateSandbox("multi_shooter");
            for (int i=0;i<neighbours;i++)
            {
                var friend = CanonicalSimulation.CreateSandbox("sym_rooter").SandboxUnit;
                int slot = i<4 ? i : i+1;
                friend.Id = sim.NextEntityId++;
                friend.Row = 1+slot/3;
                friend.Col = 1+slot%3;
                sim.Units.Add(friend);
            }
            sim.StepSandbox(.05);
            return sim;
        }

        [Test]
        public void HeadSubtreesFollowAllSynergyLevelsAndSurviveShrinkAndRegrowth()
        {
            var sim = MakeShooter(8);
            var board = new GameObject("HeadsTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            try
            {
                board.Init(sim);
                var counts = new[] {2,3,3,4,4,5,5,6,7};
                Transform first = null;
                var friends = sim.Units.GetRange(1,8);
                for (int step=0;step<=16;step++)
                {
                    int n = Mathf.Abs(8-step);
                    if (step>0 && step<=8) sim.Units.Remove(friends[n]);
                    if (step>8) sim.Units.Add(friends[n-1]);
                    sim.StepSandbox(.05);
                    board.Refresh(.35f);
                    var rig = board.transform.Find("Unit3D_multi_shooter").GetComponent<ModelRig3D>();
                    var skin = rig.GetComponent<SkinnedMeshRenderer>();
                    Assert.AreEqual(n,sim.SandboxUnit.SynergyLevel);
                    Assert.AreEqual(counts[n],rig.HeadCount);
                    Assert.AreEqual(2+3*counts[n],skin.bones.Length);
                    Assert.AreEqual(skin.bones.Length,skin.sharedMesh.bindposes.Length);
                    for (int h=0;h<counts[n];h++)
                    {
                        var socket = System.Array.Find(skin.bones,b=>b.name=="Spore_"+h);
                        Assert.AreEqual("Bud_"+h,socket.parent.name);
                        Assert.AreEqual("Neck_"+h,socket.parent.parent.name);
                        Assert.Less(Vector3.Distance(socket.position,rig.Emitter("multi_shooter",h)),.06f);
                        if (h==0 && first==null) first = socket;
                        if (h==0) Assert.AreSame(first,socket);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        public void HeadsRestIndependentlyBelowTheirHealthBar(int count)
        {
            var rig = ModelFactory3D.BuildRig("multi_shooter","plant",false,count);
            try
            {
                rig.transform.rotation = Quaternion.Euler(0,90,0);
                var up = Quaternion.LookRotation(new Vector3(0,-1.15f,.95f))*Vector3.up;
                var tips = new Vector3[count];
                for (int frame=0;frame<=240;frame++)
                {
                    rig.Sample(RigPose.Rest(frame/30f));
                    for (int h=0;h<count;h++)
                    {
                        var pos = rig.Emitter("multi_shooter",h);
                        Assert.Greater(Vector3.Dot(rig.LabelOffset-pos,up),.12f);
                        if (frame==0) tips[h] = pos;
                        if (frame==60) Assert.Greater(Vector3.Distance(tips[h],pos),.001f);
                    }
                }
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void VolleyMovesOnlyTheHeadThatActuallyFired()
        {
            var sim = MakeShooter(8);
            sim.SandboxUnit.Cooldown = 0;
            sim.SpawnEnemyAt("crawler",2,4,5000).Speed = 0;
            var board = new GameObject("VolleyTest").AddComponent<BoardView3D>();
            var original = Camera.main;
            var idle = ModelFactory3D.BuildRig("multi_shooter","plant",false,7);
            try
            {
                board.Init(sim);
                board.Refresh(.4f);
                var rig = board.transform.Find("Unit3D_multi_shooter").GetComponent<ModelRig3D>();
                var bones = rig.GetComponent<SkinnedMeshRenderer>().bones;
                var comparison = idle.GetComponent<SkinnedMeshRenderer>().bones;
                int fired = 0;
                sim.Presented += cue => {
                    if (cue.Type != BattleCueType.Launch || cue.Source != sim.SandboxUnit.Id) return;
                    Assert.AreEqual(fired++,cue.Head);
                };
                for (int tick=0;tick<21;tick++)
                {
                    int before = fired;
                    sim.StepSandbox(.05);
                    board.Refresh(.05f);
                    if (before==fired) continue;
                    board.Refresh(.048f);
                    idle.Sample(RigPose.Rest(rig.Current.Time));
                    Assert.AreEqual(comparison[1].localRotation,bones[1].localRotation);
                    int bud = 3+3*before;
                    Assert.Greater(Quaternion.Angle(comparison[bud].localRotation,bones[bud].localRotation),10f);
                    for (int i=bud+3;i<bones.Length;i+=3)
                        Assert.AreEqual(comparison[i].localRotation,bones[i].localRotation);
                    var muzzle = rig.Emitter("multi_shooter",before);
                    board.Refresh(0);
                    Assert.AreEqual(muzzle,rig.Emitter("multi_shooter",before));
                }
                Assert.AreEqual(7,fired);
            }
            finally
            {
                Object.DestroyImmediate(idle.gameObject);
                Object.DestroyImmediate(board.gameObject);
                if (!original && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MidVolleyLossNeverFiresFromMissingHeadOrAtMissingTarget(bool targetLost)
        {
            var sim = MakeShooter(8);
            sim.SandboxUnit.Cooldown = 0;
            var target = sim.SpawnEnemyAt("crawler",2,4,5000);
            target.Speed = 0;
            var fired = new List<int>();
            sim.Presented += cue => {
                if (cue.Type==BattleCueType.Launch) fired.Add(cue.Head);
            };
            sim.StepSandbox(.05);
            sim.Units.RemoveRange(1,8);
            if (targetLost) target.Hp = 0;
            for (int i=0;i<20;i++) sim.StepSandbox(.05);
            Assert.AreEqual(2,sim.SandboxUnit.HeadCount);
            CollectionAssert.AreEqual(targetLost ? new[]{0} : new[]{0,1,0,1,0,1,0},fired);
        }

        [Test]
        public void PlantStalkReboundsAfterWindup()
        {
            var rig = ModelFactory3D.BuildRig("sprout","plant",false);
            try
            {
                var stem = rig.GetComponent<SkinnedMeshRenderer>().bones[1];
                var pose = RigPose.Rest(0);
                pose.AttackAge = .06f;
                rig.Sample(pose);
                Assert.Less(Mathf.DeltaAngle(0,stem.localEulerAngles.x),-10);
                pose.AttackAge = .17f;
                rig.Sample(pose);
                Assert.Greater(Mathf.DeltaAngle(0,stem.localEulerAngles.x),4);
                pose.AttackAge = .6f;
                rig.Sample(pose);
                Assert.AreEqual(Quaternion.identity,stem.localRotation);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void ArkGunRecoilsAndReturnsWithoutRootDrift()
        {
            var rig = ModelFactory3D.BuildRig("ark_infantry","human",false);
            try
            {
                var pose = RigPose.Rest(0);
                rig.Sample(pose);
                var muzzle = rig.Emitter("ark_infantry");
                pose.AttackAge = .038f;
                rig.Sample(pose);
                Assert.Less(rig.Emitter("ark_infantry").z,muzzle.z-.10f);
                pose.AttackAge = .32f;
                rig.Sample(pose);
                Assert.Less((rig.Emitter("ark_infantry")-muzzle).sqrMagnitude,.000001f);
                Assert.AreEqual(Vector3.zero,rig.transform.position);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void ObserverStabilizesAtBeamPeak()
        {
            var rig = ModelFactory3D.BuildRig("observer","third",false);
            try
            {
                var body = rig.GetComponent<SkinnedMeshRenderer>().bones[1];
                var pose = RigPose.Rest(.9f);
                rig.Sample(pose);
                var idle = body.localPosition;
                Assert.That(Mathf.Abs(idle.x),Is.InRange(.004f,.015f));
                Assert.That(Quaternion.Angle(Quaternion.identity,body.localRotation),Is.InRange(.5f,2.5f));
                pose.AttackAge = .07f;
                rig.Sample(pose);
                Assert.AreEqual(Quaternion.identity,body.localRotation);
                Assert.Greater(body.localPosition.y,idle.y);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void ChaosCounterRotationAndPulseFreezeWithPoseTime()
        {
            var rig = ModelFactory3D.BuildRig("chaos_infinite_energy","chaos",false);
            try
            {
                var bones = rig.GetComponent<SkinnedMeshRenderer>().bones;
                var a = System.Array.Find(bones,b => b.name == "Orbit_A");
                var b = System.Array.Find(bones,b => b.name == "Orbit_B");
                var core = System.Array.Find(bones,b => b.name == "Core");
                rig.Sample(RigPose.Rest(0));
                Assert.That(a.localScale.x,Is.InRange(.94f,.99f));
                Assert.That(core.localScale.x,Is.InRange(1.02f,1.06f));
                var pose = RigPose.Rest(.43f);
                rig.Sample(pose);
                Assert.That(Mathf.DeltaAngle(0,a.localEulerAngles.y),Is.InRange(2f,9f));
                Assert.That(Mathf.DeltaAngle(0,b.localEulerAngles.y),Is.InRange(-10f,-2f));
                var q = a.rotation;
                var p = core.position;
                rig.Sample(pose);
                Assert.AreEqual(q,a.rotation);
                Assert.AreEqual(p,core.position);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void SharedMeshIndependentSkeletons()
        {
            var a = ModelFactory3D.BuildRig("sprout", "plant", false);
            var b = ModelFactory3D.BuildRig("sprout", "plant", false);
            try
            {
                var first = a.GetComponent<SkinnedMeshRenderer>();
                var second = b.GetComponent<SkinnedMeshRenderer>();
                Assert.AreSame(first.sharedMesh, second.sharedMesh);
                Assert.AreNotSame(first.rootBone, second.rootBone);
                var attack = RigPose.Rest(0);
                attack.AttackAge = .055f;
                a.Sample(attack);
                Assert.AreNotEqual(first.bones[1].localRotation, second.bones[1].localRotation);
                Assert.AreEqual(Quaternion.identity, first.rootBone.localRotation);
                Assert.IsTrue(System.Array.Exists(first.sharedMesh.boneWeights, w => w.weight1 > 0f));
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }

        [Test]
        public void WoundsDoNotSuppressAttacksOrTriggerCooldownPolling()
        {
            var sim = CanonicalSimulation.CreateSandbox("observer");
            var view = new ViewState();
            var u = sim.SandboxUnit;
            u.Cooldown = 0;
            view.Sync(sim, .1f);
            u.Hp *= .2;
            u.Signals.Hits++;
            u.Cooldown = .2;
            view.Sync(sim, .1f);
            var s = view.Units[u.Id];
            Assert.Greater(s.Animation.AttackAge, 1);
            Assert.AreEqual(0f, s.Animation.HitAge);
            u.Cooldown = .04;
            sim.SpawnEnemyAt("crawler",2,3,500);
            sim.StepSandbox(.05);
            view.Sync(sim, .05f);
            Assert.AreEqual(0f, s.Animation.AttackAge);
            Assert.Greater(s.Animation.Injury, 0);
            view.Sync(sim, .05f);
            Assert.AreEqual(.05f, s.Animation.AttackAge);
            view.Sync(sim, 0);
            Assert.AreEqual(.05f, s.Animation.AttackAge);
        }

        [Test]
        public void MovementUsesPathAndStopsOnStun()
        {
            var sim = CanonicalSimulation.CreateSandbox("ark_infantry");
            var unit = sim.SandboxUnit;
            unit.MovePath.Add(new MovePoint(2, 2));
            unit.MovePath.Add(new MovePoint(1, 3));
            unit.MovePath.Add(new MovePoint(2, 4));
            unit.MoveDuration = 2;
            unit.MoveStartTime = 0;
            var foe = sim.SpawnEnemyAt("crawler", 1, 4);
            var view = new ViewState();
            view.Sync(sim, .1f);
            sim.Time = 1;
            foe.ColF -= .1;
            view.Sync(sim, .1f);
            Assert.AreEqual(ViewState.CellToWorld(1, 3, 5, 5), view.Units[unit.Id].TargetPos);
            var stride = view.Enemies[foe.Id].Animation.Stride;
            Assert.Greater(stride, 0f);
            foe.StunTimer = 1;
            view.Sync(sim, .15f);
            Assert.AreEqual(stride, view.Enemies[foe.Id].Animation.Stride);
            Assert.AreEqual(0, view.Enemies[foe.Id].Animation.Walking);
        }

        [UnityTest]
        public IEnumerator BoardRunsCombatAndRetiresSkeletonAndLabel()
        {
            var sim = CanonicalSimulation.CreateSandbox("sprout");
            var enemy = sim.SpawnEnemyAt("crawler", 2, 4, 500);
            var board = new GameObject("RigTestBoard").AddComponent<BoardView3D>();
            var existingCamera = Camera.main;
            try
            {
                board.Init(sim);
                board.Refresh(.3f);
                yield return null;
                var models = board.GetComponentsInChildren<ModelRig3D>();
                Assert.AreEqual(2, models.Length);
                var shooter = System.Array.Find(models, m => m.name == "Unit3D_sprout");
                var foe = System.Array.Find(models, m => m.name == "Enemy3D_crawler");
                var paused = foe.Current;
                board.Refresh(0f);
                Assert.AreEqual(paused, foe.Current);
                bool fired = false, walked = false;
                for (int i = 0; i < 30; i++)
                {
                    sim.StepSandbox(.05);
                    board.Refresh(.05f);
                    fired |= shooter.Current.AttackAge < .1f;
                    walked |= foe.Current.Walking > 0;
                }
                Assert.IsTrue(fired && walked);
                Assert.Greater(Vector3.Dot(shooter.transform.forward, Vector3.right), .9999f);
                Assert.Greater(Vector3.Dot(foe.transform.forward, Vector3.left), .9999f);
                Assert.AreEqual(2, board.GetComponentsInChildren<TextMesh>().Length);
                enemy.Hp = 0;
                board.Refresh(.05f);
                yield return null;
                Assert.AreEqual(1, board.GetComponentsInChildren<TextMesh>().Length);
                board.Refresh(.2f);
                Assert.Greater(foe.Current.Death, 0f);
                board.Refresh(.2f);
                yield return null;
                Assert.AreEqual(1, board.GetComponentsInChildren<ModelRig3D>().Length);
            }
            finally
            {
                Object.Destroy(board.gameObject);
                if (existingCamera == null && Camera.main != null) Object.Destroy(Camera.main.gameObject);
            }
        }

        [TestCase("crawler", 8)]
        [TestCase("ark_infantry", 2)]
        public void FeetAlternateSupportAndReturnToRest(string id, int count)
        {
            var card = GameData.Card(id);
            var rig = ModelFactory3D.BuildRig(id, card?.Faction ?? "enemy", card == null);
            try
            {
                var bones = rig.GetComponent<SkinnedMeshRenderer>().bones;
                var feet = System.Array.FindAll(bones, b => b.name.StartsWith("Foot_"));
                Assert.AreEqual(count, feet.Length);
                var pose = RigPose.Rest(.4f);
                pose.Walking = 1f;
                for (int step = 0; step < 2; step++)
                {
                    pose.Stride = (step + .5f) * Mathf.PI;
                    rig.Sample(pose);
                    for (int i = 0; i < feet.Length; i++)
                    {
                        if (i % 2 == step) Assert.AreEqual(.033f, feet[i].position.y, .002f);
                        else Assert.Greater(feet[i].position.y, .1f);
                    }
                }
                rig.Sample(RigPose.Rest(1f));
                foreach (var foot in feet) Assert.AreEqual(.033f, foot.position.y, .002f);
            }
            finally { Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void EatingTriggersOnceAndDoesNotDependOnAttackCooldown()
        {
            var sim = new CanonicalSimulation("plant", 42);
            var foe = sim.SpawnEnemyAt("biter", 2, 3);
            var view = new ViewState();
            view.Sync(sim, .05f);
            foe.EatLeft = 2;
            view.Sync(sim, .05f);
            Assert.AreEqual(0, view.Enemies[foe.Id].Animation.AttackAge);
            foe.EatLeft -= .05;
            view.Sync(sim, .05f);
            Assert.AreEqual(.05f, view.Enemies[foe.Id].Animation.AttackAge);
        }

        [Test]
        public void ExpandingBoardKeepsRigAtFootprintCenter()
        {
            var sim = CanonicalSimulation.CreateSandbox("sym_core", 42, 7);
            var unit = sim.SandboxUnit;
            var view = new ViewState();
            view.Sync(sim, .3f);
            var s = view.Units[unit.Id];
            var center = ViewState.CellToWorld(unit.Row + .5, unit.Col + .5, 7, 7);
            Assert.AreEqual(center, s.SmoothPos);
            Assert.IsTrue(sim.ExpandBoardTo(9));
            view.Sync(sim, .05f);
            Assert.AreSame(s, view.Units[unit.Id]);
            Assert.AreEqual(center, s.TargetPos);
            Assert.AreEqual(0f, s.Animation.Walking);
            Assert.AreEqual(1f, s.Animation.Spawn);
        }
    }
}
