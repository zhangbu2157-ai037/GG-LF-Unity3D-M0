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
            u.Cooldown = .2;
            view.Sync(sim, .1f);
            var s = view.Units[u.Id];
            Assert.Greater(s.Animation.AttackAge, 1);
            Assert.AreEqual(0f, s.Animation.HitAge);
            u.Cooldown = .45;
            view.Sync(sim, .05f);
            Assert.AreEqual(0f, s.Animation.AttackAge);
            Assert.Greater(s.Animation.Injury, 0);
            u.Cooldown = .4;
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
