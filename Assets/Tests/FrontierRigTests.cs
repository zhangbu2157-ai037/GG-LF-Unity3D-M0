using System;
using System.Linq;
using GeneGearSim.Canonical;
using GeneGearView;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace GeneGearTests
{
    public sealed class FrontierRigTests
    {
        [TestCase(false,0)]
        [TestCase(true,0)]
        [TestCase(true,4)]
        [TestCase(true,8)]
        public void MultiShooterAndImageKeepTheirSocketsWhenAntibodiesBind(bool dual,int neighbours)
        {
            var plan=new Deployment { site=0,serial=1,locks=dual ?
                new[]{"multi_shooter-","multi_shooter+"} : new[]{"multi_shooter-"} };
            var run=CampaignRun.Start("chaos",false,42,plan);
            var sim=run.Sim;
            CanonicalUnit Add(string id,int r,int c)
            {
                var actor=CanonicalSimulation.CreateSandbox(id).SandboxUnit;
                actor.Id=sim.NextEntityId++; actor.Row=r; actor.Col=c;
                sim.Units.Add(actor);
                return actor;
            }
            var shooter=Add("multi_shooter",2,3);
            shooter.Parts.Add("photoskin");
            shooter.Genes=1;
            sim.Cells[2,3].Shard=1+(int)CellEdge.South;
            for(int n=0;n<neighbours;n++)
            {
                int cell=n<4 ? n : n+1;
                Add("sym_rooter",1+cell/3,2+cell%3);
            }
            run.Step();
            Assert.IsNotNull(sim.ImageOf(shooter.Id));
            var cam=Camera.main;
            var board=new GameObject("Head fusion").AddComponent<BoardView3D>();
            try
            {
                board.Init(sim); board.Refresh(.4f);
                var body=board.transform.Find("Unit3D_multi_shooter").GetComponent<SkinnedMeshRenderer>();
                var image=board.transform.Find("Projection_"+shooter.Id).GetComponent<SkinnedMeshRenderer>();
                var count=shooter.HeadCount;
                Assert.AreEqual(neighbours==0 ? 2 : neighbours==4 ? 4 : 7,count);
                var sockets=body.bones; var reflected=image.bones;
                var ordinary=body.sharedMesh;
                Assert.AreSame(ordinary,image.sharedMesh);
                Assert.IsFalse(shooter.Fused);
                shooter.Exposure=100;
                run.Step(); board.Refresh(.05f);
                Assert.IsTrue(shooter.Fused);
                Assert.AreEqual(dual ? 2 : -1,shooter.Lock);
                Assert.AreEqual(dual,ordinary!=body.sharedMesh);
                Assert.AreEqual(dual,ordinary.vertexCount<body.sharedMesh.vertexCount);
                Assert.AreSame(body.sharedMesh,image.sharedMesh);
                Assert.AreNotSame(body.sharedMaterial,image.sharedMaterial);
                CollectionAssert.AreEqual(sockets,body.bones);
                CollectionAssert.AreEqual(reflected,image.bones);
                Assert.AreEqual(2+3*count,body.bones.Length);
                var rig=body.GetComponent<ModelRig3D>();
                Assert.AreEqual(count,rig.HeadCount);
                for(int i=0;i<count;i++)
                {
                    var tip=sockets.Single(t=>t.name=="Spore_"+i);
                    Assert.Less(Vector3.Distance(tip.position,rig.Emitter("multi_shooter",i)),.08f);
                }
                shooter.ShieldHp=shooter.ShieldMax=100;
                board.Refresh(0);
                var bars=board.transform.Find("Health bars").GetComponent<MeshFilter>().sharedMesh;
                var v=bars.vertices;
                int track=Array.FindIndex(bars.colors32,c=>c.r==215 && c.g==139 && c.b==252)-4;
                Assert.GreaterOrEqual(track,16);
                Assert.Less(Vector3.Distance(v[1],v[8]),.0001f);
                Assert.Less(Vector3.Distance(v[2],v[11]),.0001f);
                var up=Camera.main.transform.up;
                for(int i=0;i<count;i++)
                    Assert.Greater(Vector3.Dot(v[track]-rig.Emitter("multi_shooter",i),up),.055f,"head "+i);
                if (neighbours==0) return;
                var joined=body.sharedMesh;
                var friends=sim.Units.Where(u=>u.CardId=="sym_rooter").ToArray();
                foreach(var u in friends) sim.Units.Remove(u);
                run.Step(); board.Refresh(.3f);
                Assert.AreEqual(2,rig.HeadCount);
                Assert.AreSame(sockets[4],body.bones[4]);
                sim.Units.AddRange(friends);
                run.Step(); board.Refresh(.3f);
                Assert.AreEqual(count,rig.HeadCount);
                Assert.AreSame(joined,body.sharedMesh);
                Assert.AreSame(joined,image.sharedMesh);
                Assert.AreSame(reflected[4],image.bones[4]);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!cam && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [TestCase(2,0,2,6,90)]
        [TestCase(0,3,4,3,-90)]
        [TestCase(0,1,4,5,180)]
        [TestCase(0,5,4,1,0)]
        public void ProjectedPoseUsesTheActualSurface(int r0,int c0,int r1,int c1,float expected)
        {
            var face=new MirrorSegment(r0,c0,r1,c1,4);
            var actor=ViewState.CellToWorld(1.4,3.25,5,7);
            var pose=ViewState.MirrorPose(face,actor,90,5,7,out var yaw);
            Assert.AreEqual(0,Mathf.DeltaAngle(expected,yaw),.001);
            Assert.IsTrue(face.Reflect(1.4,3.25,out double r,out double c));
            Assert.Less(Vector3.Distance(pose,ViewState.CellToWorld(r,c,5,7)),1e-5);
            var restore=ViewState.MirrorPose(face,pose,yaw,5,7,out var original);
            Assert.AreEqual(0,Mathf.DeltaAngle(90,original),.001);
            Assert.Less(Vector3.Distance(actor,restore),1e-5);
        }

        [TestCase(null,50)]
        [TestCase("",50)]
        [TestCase("0",0)]
        [TestCase(" 30\r\n",30)]
        [TestCase("100",100)]
        [TestCase("-1",50)]
        [TestCase("101",50)]
        [TestCase("2147483648",50)]
        [TestCase("75x",50)]
        public void LauncherAndPlayerUseTheSameBrightnessFallback(string text,int expected)
        {
            Assert.AreEqual(expected,DisplayBrightness.Parse(text));
        }

        [Test]
        public void MarkExposesConvertedEnemyUntilExpiryWithoutAssigningProgressToOrdinaryEnemies()
        {
            var b=CampaignRun.Start("chaos",false,42,new Deployment{site=0,serial=1});
            var s=b.Sim;
            var observer=CanonicalSimulation.CreateSandbox("observer").SandboxUnit;
            observer.Id=s.NextEntityId++; observer.Row=2; observer.Col=0; observer.Cooldown=0;
            s.Units.Add(observer);
            var host=CanonicalSimulation.CreateSandbox("ark_infantry").SandboxUnit;
            host.Id=s.NextEntityId++; host.Row=2; host.Col=3; host.Exposure=100;
            host.Parts.Add("nerve"); host.Genes=1;
            s.Units.Add(host);
            s.StartWave(); s.SpawnQueue.Clear();
            var ordinary=s.SpawnEnemyAt("crawler",4,7);
            b.Step();
            var gray=s.Enemies.Single(e=>e.Gray);
            Assert.AreEqual(observer.Id,gray.MarkSource);
            ordinary.MarkTimer=1;
            var view=new ViewState();
            view.Sync(s,.05f);
            var marked=view.Enemies[gray.Id];
            Assert.IsTrue(marked.Marked && marked.ShowHand);
            Assert.AreEqual(-1,marked.Hand);
            Assert.AreEqual(1,marked.Exposure);
            Assert.AreEqual(0,view.Enemies[ordinary.Id].Exposure);
            gray.MarkTimer=0;
            view.Sync(s,.05f);
            Assert.IsFalse(marked.Marked);
            Assert.AreEqual(0,marked.Exposure);
            Assert.AreEqual("双手性",Workshop.HandName(2));
        }

        [Test]
        public void ConstructionStartsOnPlacementAndNeverDuringRestoreOrExpansion()
        {
            var sim=CanonicalSimulation.CreateSandbox("sym_core",42,7);
            var u=sim.SandboxUnit;
            var initial=new ViewState();
            initial.Sync(sim,.01f);
            Assert.AreEqual(1,initial.Units[u.Id].Animation.Assembly);
            var view=new ViewState();
            sim.Units.Remove(u);
            view.Sync(sim,0);
            sim.Units.Add(u);
            view.Sync(sim,.1f);
            var state=view.Units[u.Id];
            Assert.That(state.Animation.Assembly,Is.InRange(.12f,.15f));
            view.Sync(sim,0);
            Assert.AreEqual(.1f/.74f,state.Animation.Assembly,.0001f);
            view.Sync(sim,.65f);
            Assert.AreEqual(1,state.Animation.Assembly);
            Assert.IsTrue(sim.ExpandBoardTo(9));
            view.Sync(sim,.01f);
            Assert.AreEqual(1,state.Animation.Assembly);
        }

        [Test]
        public void AllBuildingsSpreadAtTheBaseThenSeatTheirPartsWithoutMovingTheFootprint()
        {
            var buildings=BattleManual.Cards().Where(d=>d.Category=="build").ToList();
            Assert.AreEqual(17,buildings.Count);
            foreach(var d in buildings)
            {
                var rig=ModelFactory3D.BuildRig(d.Id,d.Faction,false);
                try
                {
                    var anchor=rig.GetComponent<SkinnedMeshRenderer>().bones[0];
                    var pose=RigPose.Rest(0);
                    pose.Assembly=.25f;
                    rig.Sample(pose);
                    Assert.Greater(anchor.localScale.x,anchor.localScale.y,d.Id);
                    var oldHeight=anchor.localScale.y;
                    pose.Assembly=.6f;
                    rig.Sample(pose);
                    Assert.Greater(anchor.localScale.y,oldHeight,d.Id);
                    pose.Assembly=1;
                    rig.Sample(pose);
                    Assert.Less(Vector3.Distance(anchor.localScale,Vector3.one),.0001f,d.Id);
                    Assert.AreEqual(Vector3.zero,rig.transform.position,d.Id);
                }
                finally { Object.DestroyImmediate(rig.gameObject); }
            }
        }

        [TestCase("sprout")]
        [TestCase("ark_infantry")]
        [TestCase("ark_sniper")]
        [TestCase("observer")]
        [TestCase("acid_spitter")]
        [TestCase("arc_scatterer")]
        public void EmitterTurnsWithoutMovingRootAndRecovers(string id)
        {
            var d=Workshop.Card(id);
            var r=ModelFactory3D.BuildRig(id,d?.Faction ?? "enemy",d==null);
            try
            {
                r.transform.position=new Vector3(2,0,-.5f);
                r.Sample(RigPose.Rest(1));
                var start=r.Emitter(id);
                r.AimAt(r.transform.position+new Vector3(2,.6f,3));
                Assert.Greater(r.Emitter(id).x,start.x+.02f,id);
                Assert.AreEqual(Quaternion.identity,r.transform.rotation);
                r.Sample(RigPose.Rest(1.6f));
                Vector3 recovered=r.Emitter(id);
                r.Sample(RigPose.Rest(1.6f));
                Assert.Less(Vector3.Distance(recovered,r.Emitter(id)),1e-5f);
                var blank=ModelFactory3D.BuildRig(id,d?.Faction ?? "enemy",d==null);
                try
                {
                    blank.Sample(RigPose.Rest(1.6f));
                    Assert.Less(Vector3.Distance(recovered-r.transform.position,blank.Emitter(id)),.0001f);
                }
                finally { Object.DestroyImmediate(blank.gameObject); }
            }
            finally { Object.DestroyImmediate(r.gameObject); }
        }

        [Test]
        public void EachBudTracksItsOwnTargetWithoutMovingTheThird()
        {
            var r=ModelFactory3D.BuildRig("multi_shooter","plant",false,3);
            try
            {
                r.Sample(RigPose.Rest(1));
                var first=r.Emitter("multi_shooter",0);
                var second=r.Emitter("multi_shooter",1);
                var quiet=r.Emitter("multi_shooter",2);
                r.AimAt(new Vector3(3,.55f,3),0);
                var fired=r.Emitter("multi_shooter",0);
                r.AimAt(new Vector3(-3,.55f,3),1);
                Assert.Greater(fired.x,first.x+.04f);
                Assert.Less(r.Emitter("multi_shooter",1).x,second.x-.04f);
                Assert.AreEqual(fired,r.Emitter("multi_shooter",0));
                Assert.AreEqual(quiet,r.Emitter("multi_shooter",2));
            }
            finally { Object.DestroyImmediate(r.gameObject); }
        }
        [Test]
        public void EntireDeckUsesDistinctCachedAtlasTiles()
        {
            var all=BattleManual.Cards().Select(d=>ArtMap.CardIcon(d.Id)).ToList();
            Assert.AreEqual(43,all.Count);
            all.AddRange(new[]{"regular","elite","build","tactic"}.Select(ArtMap.CategoryIcon));
            all.Add(ArtMap.Assistant);
            Assert.IsTrue(all.All(s=>s && s.rect.width==128 && s.rect.height==128));
            Assert.AreEqual(48,all.Select(s=>s.rect).Distinct().Count());
            Assert.AreEqual(1,all.Select(s=>s.texture).Distinct().Count());
            Assert.AreSame(ArtMap.CardIcon(Workshop.Mirror),ArtMap.CardIcon(Workshop.Mirror));
            Assert.IsNull(ArtMap.CardIcon("missing"));
        }
        [TestCase("gene_lab")]
        [TestCase("silicon_foundry")]
        [TestCase("parasite")]
        [TestCase("fission")]
        [TestCase("mimic")]
        [TestCase("commander")]
        [TestCase("capacitor")]
        [TestCase("mender")]
        [TestCase("shade")]
        [TestCase("wing")]
        public void NewActorsUseWeightedJointsAndDistinctHitAndExitPoses(string id)
        {
            var d=Workshop.Card(id);
            var rig=ModelFactory3D.BuildRig(id,d?.Faction ?? "enemy",d==null);
            var skin=rig.GetComponent<SkinnedMeshRenderer>();
            var mesh=new Mesh();
            try
            {
                Assert.AreEqual(id,skin.sharedMesh.name);
                Assert.AreEqual(skin.bones.Length,skin.sharedMesh.bindposes.Length);
                Assert.Greater(skin.bones.Length,2);
                Assert.AreEqual(skin.sharedMesh.vertexCount,skin.sharedMesh.boneWeights.Length);
                Assert.Greater(skin.sharedMesh.boneWeights.Select(w=>w.boneIndex0).Distinct().Count(),1);
                var p=RigPose.Rest(.52f);
                rig.Sample(p);
                skin.BakeMesh(mesh);
                var before=mesh.vertices;
                p.HitAge=.045f;
                rig.Sample(p); skin.BakeMesh(mesh);
                Assert.IsTrue(mesh.vertices.Where((v,i)=>(v-before[i]).sqrMagnitude>1e-6).Any(),"hit");
                p.HitAge=1; p.Death=.92f;
                rig.Sample(p); skin.BakeMesh(mesh);
                Assert.IsTrue(mesh.vertices.Where((v,i)=>(v-before[i]).sqrMagnitude>.01f).Any(),"exit");
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(rig.gameObject); }
        }

        [Test]
        public void AllCrestsHaveBoundBonesAndRetainSelectionAtLowerDetail()
        {
            var s=CampaignRun.Start("chaos",true,77,new Deployment()).Sim;
            s.ExpandBoardTo(15,15);
            int n=0,first=-1;
            foreach(var t in Threat.All)
                for(int i=1;i<=11;i++)
                {
                    var e=s.SpawnVariant(t.Key,(Strain)i,n%15,2+n/15);
                    if(n==0) first=e.Id;
                    n++;
                }
            for(int i=0;i<200;i++) s.SpawnVariant("crawler",Strain.Base,i%15,i%14);
            var cam=Camera.main;
            var board=new GameObject("LOD probe").AddComponent<BoardView3D>();
            try
            {
                board.Init(s); board.Refresh(.3f);
                var rigs=board.GetComponentsInChildren<ModelRig3D>();
                Assert.AreEqual(376,rigs.Length);
                int crests=0;
                foreach(var rig in rigs)
                {
                    var skin=rig.GetComponent<SkinnedMeshRenderer>();
                    Assert.AreEqual(skin.bones.Length,skin.sharedMesh.bindposes.Length);
                    if (skin.bones.Any(j=>j.name.StartsWith("Variant_",StringComparison.Ordinal))) crests++;
                }
                Assert.AreEqual(176,crests);
                var template=ModelFactory3D.BuildRig(Threat.All[0].Key,"enemy",true,0,Strain.Scale);
                try
                {
                    var sample=rigs.Single(x=>x.name==template.name && x.GetComponent<SkinnedMeshRenderer>().bones.Any(j=>j.name=="Variant_Scale"));
                    var low=sample.GetComponent<SkinnedMeshRenderer>();
                    int reduced=low.sharedMesh.vertexCount;
                    bool hasGraphics=SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null;
                    if (hasGraphics)
                    {
                        Assert.AreEqual("GeneGear/CrowdSurface",low.sharedMaterial.shader.name);
                        Assert.AreEqual(SkinQuality.Bone1,low.quality);
                        Assert.AreEqual(reduced,low.sharedMesh.colors32.Length);
                    }
                    Assert.AreEqual(template.PickBounds,sample.PickBounds);
                    Assert.AreEqual(template.LabelOffset,sample.LabelOffset);
                    board.SetSelection(first,true,true);
                    board.Refresh(.04f);
                    Assert.AreEqual(template.GetComponent<SkinnedMeshRenderer>().sharedMesh,low.sharedMesh);
                    Assert.Greater(low.sharedMesh.vertexCount,reduced);
                    if (hasGraphics) Assert.AreEqual("GeneGear/UnitPalette",low.sharedMaterial.shader.name);
                }
                finally { Object.DestroyImmediate(template.gameObject); }
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!cam && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void CrowdedSelectionRetainsItsOwnShadowAndHitVolume()
        {
            var sim=CampaignRun.Start("chaos",true,42,new Deployment()).Sim;
            for(int i=0;i<360;i++) sim.SpawnEnemyAt("crawler",2,3,500);
            int last=sim.Enemies[359].Id;
            var cam=Camera.main;
            var board=new GameObject("Crowd shadow probe").AddComponent<BoardView3D>();
            try
            {
                board.Init(sim);
                board.Refresh(.3f);
                var models=board.GetComponentsInChildren<ModelRig3D>();
                var renderers=models.Select(x=>x.GetComponent<SkinnedMeshRenderer>()).ToArray();
                int Count()=>renderers.Count(r=>r.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On);
                int ordinary=PresentationOptions.Tier==2 ? 1 : 0;
                Assert.AreEqual(360,models.Length);
                Assert.AreEqual(ordinary,Count());
                var bounds=models[0].PickBounds;
                var small=renderers[0].sharedMesh;
                board.SetSelection(last,true,true);
                board.Refresh(0);
                Assert.AreEqual(ordinary+1,Count());
                Assert.IsTrue(models.All(m=>m.PickBounds==bounds));
                Assert.AreEqual(1,renderers.Count(r=>r.sharedMesh!=small));
                board.SetSelection(-1);
                board.Refresh(0);
                Assert.AreEqual(ordinary,Count());
                Assert.IsTrue(renderers.All(r=>r.sharedMesh==small));
                Assert.AreEqual(360,sim.Enemies.Count);
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!cam && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        static CampaignRun PairedGates(string rules)
        {
            var run=CampaignRun.Start("chaos",true,42,new Deployment());
            run.rules=rules;
            Assert.IsTrue(run.Restore("chaos",true));
            var s=run.Sim; s.Energy=5000;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"space_accumulator"));
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,1,4,card:"protocol_tower"));
            s.Slot("protocol_tower").Cooldown=0;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,3,1,card:"protocol_tower"));
            Assert.IsTrue(s.LinkGate(s.UnitAtCell(1,4).Id,2,0));
            Assert.IsTrue(s.LinkGate(s.UnitAtCell(3,1).Id,2,0));
            for(int i=0;i<24;i++) run.Step();
            return run;
        }

        [Test]
        public void GateExplosionWarningHasTwoSeparateWingsAboveTheExit()
        {
            var s=PairedGates(CampaignRun.FrontierRules).Sim;
            var charge=s.SpawnVariant("capacitor",Strain.Space,1,4.9);
            Assert.IsTrue(s.PredictBlast(charge,out var hit));
            Assert.AreEqual(2,hit.Channel);
            var cam=Camera.main;
            var board=new GameObject("Explosion warning").AddComponent<BoardView3D>();
            try
            {
                board.Init(s); board.Refresh(0);
                var v=board.transform.Find("Battle effects").GetComponent<MeshFilter>().sharedMesh.vertices;
                var tip=ViewState.CellToWorld(hit.Row,hit.Col,s.Rows,s.Cols)+Vector3.up*.76f;
                bool left=false,right=false;
                for(int i=0;i<v.Length;i+=4)
                {
                    if (Vector3.Distance((v[i]+v[i+1])*.5f,tip)>.001f) continue;
                    var wing=(v[i+2]+v[i+3])*.5f-tip;
                    if (wing.y<.2f) continue;
                    float span=Vector3.Dot(wing,Camera.main.transform.right);
                    left|=span<-.12f;
                    right|=span>.12f;
                }
                Assert.IsTrue(left && right,"A downward warning must not collapse into a vertical bar.");
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!cam && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [TestCase(CampaignRun.FirstFieldRules)]
        [TestCase(CampaignRun.SecondFieldRules)]
        [TestCase(CampaignRun.ThirdFieldRules)]
        [TestCase(CampaignRun.FrontierRules)]
        public void RemoteVineUsesBothPortalEdgesUntilTheRouteCloses(string rules)
        {
            var run=PairedGates(rules);
            var s=run.Sim;
            var vine=s.SpawnVariant("parasite",Strain.Space,1,4.9);
            BattleCue grip=default,drain=default;
            s.Presented+=x=>{
                if (x.Source!=vine.Id) return;
                if (x.Type==BattleCueType.Gate) grip=x;
                if (x.Type==BattleCueType.Vine) drain=x;
            };
            run.Step();
            Assert.IsTrue(s.ReadRemoteGrip(vine,out var entry,out var exit));
            Assert.AreEqual(0,vine.HostMass);
            Assert.AreEqual(s.UnitAtCell(3,1).Id,vine.Captive);
            var a=ViewState.CellToWorld(entry.Row,entry.Col,s.Rows,s.Cols)+Vector3.up*.55f;
            var b=ViewState.CellToWorld(exit.Row,exit.Col,s.Rows,s.Cols)+Vector3.up*.55f;
            for(int i=0;i<10;i++) run.Step();
            foreach(var cue in new[]{grip,drain})
            {
                Assert.IsTrue(cue.ThroughGate);
                Assert.AreEqual(a.x,cue.AimX);
                Assert.AreEqual(a.z,cue.AimZ);
                Assert.AreEqual(b.x,cue.ExitX);
                Assert.AreEqual(b.z,cue.ExitZ);
            }

            // Create the board after both cues to isolate the persistent tether.
            var cam=Camera.main;
            var board=new GameObject("Remote vine").AddComponent<BoardView3D>();
            try
            {
                board.Init(s); board.Refresh(.4f);
                var mesh=board.transform.Find("Battle effects").GetComponent<MeshFilter>().sharedMesh;
                bool Touches(Vector3 edge)
                {
                    var points=mesh.vertices; var colors=mesh.colors32;
                    Color32 warning=new Color(1,.33f,.22f);
                    for(int i=0;i<points.Length;i+=2)
                        if (colors[i].Equals(warning) &&
                            Vector3.Distance(edge,(points[i]+points[i+1])*.5f)<.001f) return true;
                    return false;
                }
                Assert.IsTrue(Touches(a) && Touches(b));
                s.Cells[1,4].JamUntil=s.Time+5;
                run.Step(); run.Step(); board.Refresh(.05f);
                Assert.AreEqual(0,vine.Captive);
                Assert.IsFalse(s.ReadRemoteGrip(vine,out _,out _));
                Assert.IsFalse(Touches(a) || Touches(b));
            }
            finally
            {
                Object.DestroyImmediate(board.gameObject);
                if (!cam && Camera.main) Object.DestroyImmediate(Camera.main.gameObject);
            }
        }

        [Test]
        public void SoundCuesContinueAfterBoundedTraceAndDoNotResetOnPlayback()
        {
            var b=CampaignRun.Start("human",false,42,new Deployment());
            int cues=0;
            b.Sim.Sound+=_=>cues++;
            for(int i=0;i<256;i++) b.Sim.SoundEvents.Add("history");
            Assert.IsTrue(b.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil"));
            Assert.AreEqual(256,b.Sim.SoundEvents.Count);
            Assert.AreEqual(1,cues);
            Assert.NotNull(b.Watch("human",false));
            Assert.AreEqual(1,cues);
            foreach(string key in new[]{"Pod","Latch","Droplet","Gravel","Discharge"})
            {
                var clip=Resources.Load<AudioClip>("Sfx"+key);
                Assert.NotNull(clip,key);
                Assert.Greater(clip.length,.2f);
                Assert.AreEqual(1,clip.channels);
            }
        }
    }
}
