using System;
using System.IO;
using System.Linq;
using GeneGearSim.Canonical;
using NUnit.Framework;
using UnityEngine;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

namespace GeneGearTests
{
    public class FrontierTests
    {
        string root;
        [SetUp] public void Create() { root=Path.Combine(Application.temporaryCachePath,"FieldQA-"+Guid.NewGuid().ToString("N")); }
        [TearDown] public void Finish() { if (Directory.Exists(root)) Directory.Delete(root,true); }
        static ResearchLedger Ready()
        {
            var l=new ResearchLedger { outside=true, matter=100, data=150 };
            foreach (var t in Discovery.All) l.Learn(t.Key);
            return l;
        }
        static CampaignRun Field(string faction="chaos")
        {
            var battle=CampaignRun.Start(faction,true,128,Ready().Prepare());
            battle.Sim.Energy=5000; battle.Sim.PrepRemaining=200;
            return battle;
        }
        static CanonicalUnit Put(CampaignRun b,string id,int row,int col)
        {
            b.Sim.Slot(id).Cooldown=0;
            Assert.IsTrue(b.Issue(Order.Deploy,row,col,card:id),id+" "+b.Sim.LastError);
            return b.Sim.UnitAtCell(row,col);
        }
        static void Devices(CampaignRun b)
        {
            Put(b,"space_accumulator",0,0);
            var a=Put(b,"protocol_tower",1,4);
            var c=Put(b,"protocol_tower",3,1);
            Assert.IsTrue(b.Issue(Order.LinkGate,2,0,a.Id));
            Assert.IsTrue(b.Issue(Order.LinkGate,2,0,c.Id));
            Assert.AreEqual(2,b.Sim.OpenGates);
            Assert.AreEqual(4,b.Sim.FieldLoad);
        }
        [Test]
        public void BrokenLedgerOrDepartureCannotReplaceAnActiveSave()
        {
            var journal=new CampaignSave(root,1,CampaignSave.FieldMode);
            var ledger=Ready();
            ledger.callSign="榆树";
            var run=CampaignRun.Start("chaos",false,187,ledger.Prepare(0));
            Assert.IsTrue(journal.UpdateResearch(ledger,run));
            long stamp=journal.LastWrite;
            ledger.tech.Add("blueprint");
            Assert.IsFalse(journal.UpdateResearch(ledger));
            run.deployment.locks=new[]{"sprout+","sprout+"};
            Assert.IsFalse(journal.Save(run));
            var saved=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.AreEqual(stamp,saved.LastWrite);
            Assert.AreEqual("榆树",saved.Research().callSign);
            Assert.IsTrue(saved.TryResume(out var valid,out _));
            Assert.IsEmpty(valid.deployment.locks);
            Assert.AreEqual(1,valid.deployment.serial);
        }

        [Test]
        public void ADeskWriteCannotMirrorAnUnreplayableExplorationOverTheBackup()
        {
            var j=new CampaignSave(root,1,CampaignSave.FieldMode);
            var l=Ready();
            var b=CampaignRun.Start("chaos",false,45,l.Prepare(0));
            Assert.IsTrue(j.UpdateResearch(l,b));
            // Synthetic software fault. The JSON and its envelope are intact, but the live state diverged from its inputs.
            b.Sim.Energy+=700; b.Step();
            Assert.IsTrue(j.Save(b));
            var reloaded=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.IsFalse(reloaded.NeedsRecovery);
            var lab=reloaded.Research();
            Assert.IsTrue(reloaded.NeedsRecovery);
            lab.callSign="麦芽";
            Assert.IsTrue(reloaded.UpdateResearch(lab),reloaded.Error);
            var next=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.AreEqual("麦芽",next.Research().callSign);
            Assert.IsTrue(next.TryResume(out var recovered,out _),next.Error);
            Assert.AreEqual(0,recovered.ticks);
            Assert.AreEqual(1,recovered.deployment.serial);
            Assert.AreEqual("守备者02",Adjutant.Name(new CampaignSave(root,2,CampaignSave.FieldMode).Research(),2));
            Assert.IsFalse(next.UpdateResearch(new ResearchLedger()));
        }

        [Test]
        public void InvalidNamesAreRejectedAndAssistantReadsHaveNoSideEffects()
        {
            Assert.IsTrue(Adjutant.AcceptName("  青麦３ ",out string value));
            Assert.AreEqual("青麦3",value);
            Assert.IsFalse(Adjutant.AcceptName("<b>林",out _));
            Assert.IsFalse(Adjutant.AcceptName("谷\n雨",out _));
            Assert.IsFalse(Adjutant.AcceptName("ABCDEFGHI",out _));
            var l=Ready(); l.sites[0].residue=18;
            var b=CampaignRun.Start("chaos",false,5,l.Prepare(0));
            b.Sim.PrionTimer=1;
            var record=JsonUtility.ToJson(l);
            string before=JsonUtility.ToJson(b);
            uint state=b.Sim.RngState;
            StringAssert.Contains("蔓延",Adjutant.Journal(l,1));
            StringAssert.Contains("灰腐",Adjutant.Front(b.Sim));
            b.Sim.PrionTimer=.049;
            StringAssert.Contains("即将",Adjutant.Front(b.Sim));
            b.Sim.PrionTimer=1;
            Assert.AreEqual(record,JsonUtility.ToJson(l));
            Assert.AreEqual(before,JsonUtility.ToJson(b));
            Assert.AreEqual(state,b.Sim.RngState);
        }

        [Test]
        public void ADefeatCanBeResumedAndOneSelectedLoadIsSettledExactlyOnce()
        {
            var save=new CampaignSave(root,1,CampaignSave.FieldMode);
            var ledger=new ResearchLedger{outside=true};
            var b=CampaignRun.Start("chaos",false,44,ledger.Prepare(0));
            Assert.IsTrue(save.UpdateResearch(ledger,b));
            for(int n=0;n<20000 && b.Active;n++)
            {
                if (b.Sim.Phase==SimPhase.Prep) Assert.IsTrue(b.Issue(Order.EarlyStart));
                b.Step();
            }
            Assert.AreEqual(SimPhase.Lost,b.Sim.Phase);
            Assert.AreEqual(2,b.Sim.Cargo.material);
            Assert.IsTrue(save.Save(b));
            var reopen=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.IsTrue(reopen.TryResume(out var restored,out _),reopen.Error);
            Assert.AreEqual(SimPhase.Lost,restored.Sim.Phase);
            Assert.AreEqual(0,reopen.Losses);
            var recent=reopen.Research();
            Assert.AreEqual(0,recent.matter);
            var s=restored.Sim;
            Assert.IsTrue(recent.Settle(s.Plan,s.Cargo,Extraction.Retreat,false,true,s.PrionTotal,
                s.TraceCard,s.TraceParts,s.TraceHand,new RetreatLoad(1)));
            Assert.IsTrue(reopen.Extract(restored,recent,recent.memory));
            Assert.IsFalse(reopen.Extract(restored,recent,recent.memory));
            var settled=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.AreEqual(1,settled.Losses);
            Assert.AreEqual(1,settled.Research().matter);
            Assert.AreEqual(1,settled.Research().sites[0].failures);
            Assert.IsFalse(settled.HasRun);
            Assert.IsFalse(settled.History.Single().retreat);
        }

        [Test]
        public void CurrentRunAndJournalRoundTripStayIsolated()
        {
            var j=new CampaignSave(root,1,CampaignSave.FieldMode);
            var l=Ready();
            var b=CampaignRun.Start("chaos",false,45,l.Prepare(0));
            Assert.IsTrue(j.UpdateResearch(l,b),j.Error);
            Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"sym_amp"));
            Assert.IsTrue(b.Issue(Order.Deploy,0,1,card:"sprout"));
            string item=b.Sim.Warehouse.First();
            Assert.IsTrue(b.Issue(Order.Equip,0,1,card:item));
            for(int i=0;i<36;i++) b.Step();
            Assert.IsTrue(j.Save(b));
            l.memory="沉滩回访"; Assert.IsTrue(j.UpdateResearch(l));
            var reload=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.IsTrue(reload.TryResume(out var restored,out _),reload.Error);
            Assert.IsTrue(restored.Outside);
            Assert.AreEqual("沉滩回访",reload.Research().memory);
            Assert.AreEqual(item,restored.Sim.UnitAtCell(0,1).Parts.Single());
            Assert.AreEqual(b.Sim.Energy,restored.Sim.Energy);
            Assert.IsFalse(new CampaignSave(root,1,"chaos").HasRun);
            Assert.IsFalse(new CampaignSave(root,2,CampaignSave.FieldMode).Research().outside);
            Assert.IsTrue(l.Settle(restored.deployment,restored.Sim.Cargo,Extraction.Retreat,false,false,0,null,null,0));
            Assert.IsTrue(reload.Extract(restored,l,l.memory,true));
            Assert.IsFalse(reload.Extract(restored,l,l.memory,true));
            Assert.IsFalse(reload.HasRun);
        }

        [Test]
        public void WebImportUsesWinsOnlyAndKeepsLiveCampaignAndResearch()
        {
            const string json="{\"version\":1,\"saves\":[{\"id\":\"outer\",\"lawn\":4,\"name\":\"白鹭 03\","+
                "\"progress\":{\"wins\":{\"plant\":1,\"human\":3,\"third\":2},\"waves\":{\"chaos\":77},"+
                "\"best\":{\"third\":4124},\"fails\":{\"plant\":5}},\"run\":{\"factionId\":\"human\",\"phase\":\"prep\",\"wave\":3}}]}";
            Assert.IsTrue(WebRecordIndex.TryRead(json,out var rows,out var why),why);
            Assert.AreEqual(3,rows.Single().pending[1]);
            var j=new CampaignSave(root,1,CampaignSave.FieldMode);
            var l=new ResearchLedger{outside=true,matter=8,callSign="赤枫",data=3};
            var b=CampaignRun.Start("chaos",false,63,l.Prepare(0));
            Assert.IsTrue(j.UpdateResearch(l,b));
            for(int i=0;i<51;i++) b.Step();
            Assert.IsTrue(j.Save(b));
            var stale=j.Research();
            Assert.IsTrue(l.Import(rows[0]));
            Assert.IsFalse(l.Import(rows[0]));
            rows[0].reached[3]=0;
            Assert.IsTrue(j.UpdateResearch(l));
            Assert.IsFalse(j.UpdateResearch(stale));
            var fresh=new CampaignSave(root,1,CampaignSave.FieldMode);
            var after=fresh.Research();
            Assert.IsTrue(after.Mixed); Assert.AreEqual(7,after.understood);
            Assert.AreEqual(77,after.Web.reached[3]); Assert.AreEqual(4124L,after.Web.scores[2]);
            Assert.AreEqual(5,after.Web.fails[0]); Assert.AreEqual(0,after.failedMask); Assert.AreEqual(0,after.peak);
            Assert.AreEqual("赤枫",after.callSign);
            Assert.AreEqual(3,after.data); Assert.AreEqual(8,after.matter);
            Assert.IsTrue(fresh.TryResume(out var resumed,out _));
            Assert.AreEqual(b.ticks,resumed.ticks);
            Assert.AreEqual(b.Sim.RngState,resumed.Sim.RngState);
            Assert.IsNull(new CampaignSave(root,2,CampaignSave.FieldMode).Research().Web);
        }

        [Test]
        public void WebImportRejectsBrokenOrRepeatedRecordsAndDoesNotInventVictories()
        {
            const string data="{\"id\":\"one\",\"lawn\":9,\"name\":\"左岸\",\"progress\":{\"waves\":{\"human\":20}}}";
            string Wrap(string entries)=>"{\"version\":1,\"saves\":["+entries+"]}";
            foreach(string json in new[]{"", "{", "[]","{bad}",Wrap(""),Wrap(data+","+data),Wrap(data.Replace("20","-1")),
                Wrap(data.Replace("9","2")),Wrap(data).Replace("\"version\":1","\"version\":9"),new string('a',WebRecordIndex.TextLimit+1)})
            {
                Assert.IsFalse(WebRecordIndex.TryRead(json,out var bad,out var reason));
                Assert.IsEmpty(bad); Assert.IsNotEmpty(reason);
            }
            Assert.IsTrue(WebRecordIndex.TryRead(Wrap(data),out var valid,out _));
            var l=new ResearchLedger();
            Assert.IsTrue(l.Import(valid[0]));
            Assert.AreEqual(0,l.understood); Assert.IsFalse(l.Mixed); Assert.IsFalse(l.outside);
            l.Web.wins[2]=-1;
            Assert.IsFalse(l.Valid());
        }

        [Test]
        public void FieldSettlementSurvivesClosingBetweenVictoryAndExtraction()
        {
            var l=Ready();
            var j=new CampaignSave(root,1,CampaignSave.FieldMode);
            var b=CampaignRun.Start("chaos",false,43,l.Prepare(0));
            Assert.IsTrue(j.UpdateResearch(l,b));
            for(int i=0;b.Active && i<9000;i++)
            {
                var s=b.Sim;
                if (i==0) Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"ark_oil"));
                if (i%10==0)
                {
                    for(int lane=0;lane<5;lane++) b.Issue(Order.Deploy,lane,1,card:"ark_infantry");
                    var target=s.Enemies.Find(e=>e.Alive && e.ColF<7);
                    if (target!=null) b.Issue(Order.Deploy,target.Row,Math.Max(0,(int)target.ColF),card:"ark_barrage");
                }
                if (s.Phase==SimPhase.Prep && s.PrepRemaining<3) b.Issue(Order.EarlyStart);
                b.Step();
            }
            Assert.AreEqual(SimPhase.Won,b.Sim.Phase);
            Assert.IsTrue(j.Save(b));
            var restore=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.IsTrue(restore.TryResume(out var played,out _),restore.Error);
            Assert.AreEqual(SimPhase.Won,played.Sim.Phase);
            int before=l.matter;
            Assert.IsTrue(l.Settle(played.deployment,played.Sim.Cargo,Extraction.Clean,true,false,3,null,null,0));
            Assert.IsTrue(restore.Extract(played,l,l.memory));
            var last=new CampaignSave(root,1,CampaignSave.FieldMode);
            Assert.IsFalse(last.HasRun);
            Assert.IsTrue(last.Research().Open(1));
            Assert.Greater(last.Research().matter,before);
            Assert.IsTrue(JsonUtility.FromJson<CampaignRun>(last.LastReplay).Restore("chaos",false));
        }

        [Test]
        public void TwinAndOneWayGatesKeepTheirOriginalSaveRules()
        {
            string[] versions={CampaignRun.FirstFieldRules,CampaignRun.SecondFieldRules,CampaignRun.ThirdFieldRules,CampaignRun.FrontierRules};
            for(int i=0;i<versions.Length;i++)
            {
                bool old=i==0;
                var b=Field();
                if (versions[i]!=CampaignRun.FrontierRules)
                {
                    b.rules=versions[i];
                    Assert.IsTrue(b.Restore("chaos",true));
                    b.Sim.Energy=5000; b.Sim.PrepRemaining=200;
                }
                Put(b,"space_accumulator",0,0);
                var a=Put(b,"protocol_tower",1,4);
                var c=Put(b,"protocol_tower",3,1);
                if (old) Assert.IsFalse(b.Issue(Order.GateEntrance,4,0,a.Id));
                Assert.IsTrue(b.Issue(old ? Order.LinkGate : Order.GateEntrance,4,0,a.Id));
                Assert.IsTrue(b.Issue(old ? Order.LinkGate : Order.GateExit,4,0,c.Id));
                Assert.IsTrue(b.Issue(Order.EarlyStart));
                b.Sim.SpawnQueue.Clear();
                b.Step();
                Assert.Greater(b.checkpointTick,0);
                Assert.AreEqual(i==3 ? 7 : 3+i,BitConverter.ToInt32(Convert.FromBase64String(b.checkpoint),0));
                var mode=CampaignSave.Mode("chaos",true);
                int profile=i%CampaignSave.ProfileCount+1;
                Assert.IsTrue(new CampaignSave(root,profile,mode).Save(b));
                var next=new CampaignSave(root,profile,mode);
                Assert.IsTrue(next.TryResume(out var read,out _));
                Assert.AreEqual(b.rules,read.rules);
                Assert.AreEqual(versions[i],read.Sim.FieldRules);
                Assert.AreEqual(i+1,read.Sim.FieldRevision);
                Assert.AreEqual(old,read.Sim.FirstField);
                Assert.AreEqual(old ? GateFlow.Pair : GateFlow.Exit,read.Sim.Ports[1].Node.Flow);
                Assert.AreSame(read.Sim.Ports[1],read.Sim.Other(read.Sim.Ports[0]));
                Assert.AreEqual(old,read.Sim.Other(read.Sim.Ports[1])!=null);
                read.Step();
                Assert.IsTrue(next.Save(read));
                foreach(string other in versions)
                {
                    if (other==versions[i]) continue;
                    var copy=JsonUtility.FromJson<CampaignRun>(JsonUtility.ToJson(read));
                    copy.rules=other;
                    Assert.IsFalse(copy.Restore("chaos",true));
                }
            }
        }

        [Test]
        public void TransitSnapsThePoseAtTheExitAndReturnsToRest()
        {
            var b=Field(); Devices(b);
            var s=b.Sim;
            var soldier=CanonicalSimulation.CreateSandbox("ark_infantry").SandboxUnit;
            soldier.Id=9999; soldier.Row=1; soldier.Col=3; s.Units.Add(soldier);
            var view=new GeneGearView.ViewState();
            view.Sync(s,.016f);
            var before=view.Units[soldier.Id].SmoothPos;
            Assert.IsTrue(b.Issue(Order.Transit,s.Ports[0].Node.Id,0,soldier.Id));
            view.Sync(s,.016f);
            var appearance=view.Units[soldier.Id];
            Assert.AreNotEqual(before,appearance.SmoothPos);
            Assert.AreEqual(appearance.TargetPos,appearance.SmoothPos);
            Assert.AreEqual(0,appearance.Animation.Walking);
            Assert.AreEqual(0,Mathf.DeltaAngle(-90f,appearance.FacingYaw),.01);
            for(int i=0;i<16;i++) { b.Step(); view.Sync(s,.05f); }
            Assert.AreEqual(0,Mathf.DeltaAngle(90f,appearance.FacingYaw),.01);
        }

        [Test]
        public void EndlessSnapshotKeepsFabricationAndNumberedPorts()
        {
            var b=Field(); Devices(b);
            var shop=Put(b,Workshop.GeneShop,1,0);
            b.Sim.Warehouse.AddRange(new[]{"nerve","photoskin"});
            Assert.IsTrue(b.Issue(Order.Fabricate,id:shop.Id,card:"frame_g"));
            Assert.IsTrue(b.Issue(Order.TurnEdge,col:1));
            Assert.IsTrue(b.Issue(Order.Deploy,1,3,card:Workshop.Mirror));
            Assert.IsTrue(b.Issue(Order.EarlyStart));
            b.Sim.SpawnQueue.Clear();
            b.Step();
            Assert.Greater(b.checkpointTick,0);
            var copy=JsonUtility.FromJson<CampaignRun>(JsonUtility.ToJson(b));
            Assert.IsTrue(copy.Restore("chaos",true));
            Assert.AreEqual(shop.Jobs.Single().Remaining,copy.Sim.UnitAtCell(1,0).Jobs.Single().Remaining);
            Assert.AreEqual(2,copy.Sim.OpenGates);
            Assert.AreEqual(2,copy.Sim.Cells[1,3].Shard);
            for(int i=0;i<200;i++) { b.Step(); copy.Step(); }
            Assert.AreEqual(copy.Sim.Energy,b.Sim.Energy,1e-7);
            Assert.AreEqual(copy.Sim.Cards.Count,b.Sim.Cards.Count);
            Assert.IsTrue(copy.Sim.ExpandBoardTo(7,9));
            copy.Step();
            Assert.AreEqual(2,copy.Sim.Cells[2,4].Shard);
            Assert.AreEqual(2,copy.Sim.Ports[0].Node.Row);
        }
        [Test]
        public void GatesCloseAndDoNotTeleportOneEnemyRepeatedly()
        {
            var b=Field(); Devices(b); var s=b.Sim;
            var e=s.SpawnVariant("crawler",Strain.Mass,1,4.51);
            e.Hand=-1;
            b.Step();
            Assert.AreEqual(3,e.Row);
            Assert.AreEqual(-1,e.Hand);
            Assert.AreEqual(1,s.StatCrossings);
            e.Row=1; e.PosRow=1; e.ColF=4.51; b.Step();
            Assert.AreEqual(1,s.StatCrossings);
            s.UnitAtCell(3,1).Hp=0; b.Step();
            Assert.AreEqual(0,s.OpenGates);
        }

        [Test]
        public void SingularityPreviewMatchesBentProjectionAndDiagonalIsInvolutive()
        {
            var b=Field(); Devices(b); var s=b.Sim;
            s.GravityLensFields.Add(new GravityLensField {Row=2,Col=3,ExpiresAt=5});
            var a=Put(b,"phase_anchor",3,3);
            Assert.IsFalse(s.CanPlay("phase_anchor",4,3).Ok);
            Assert.IsTrue(b.Issue(Order.TurnEdge,col:2,id:a.Id));
            var preview=new System.Collections.Generic.List<MirrorSegment>();
            s.TraceMirror(preview,3,3,2,a.ObsSpace ? 3 : 1,a.ObsHigh ? 3 : 2,false);
            CollectionAssert.AreEqual(preview,s.Mirrors);
            var d=preview.Single(x=>x.Diagonal);
            Assert.IsTrue(d.Reflect(2,3,out double r,out double c));
            Assert.AreEqual(1.5,r,1e-6); Assert.AreEqual(2.5,c,1e-6);
            Assert.IsTrue(d.Reflect(r,c,out r,out c));
            Assert.AreEqual(2,r,1e-6); Assert.AreEqual(3,c,1e-6);
        }

        [Test]
        public void FrequencyThresholdNeverRemovesHitPoints()
        {
            var b=Field(); var s=b.Sim;
            Put(b,"space_accumulator",0,0);
            Put(b,"protocol_tower",1,0);
            var u=Put(b,"gravity_well",2,2);
            var e=s.SpawnVariant("crawler",Strain.Base,2,4);
            double hp=e.Hp;
            u.Cooldown=0; e.Stability=35;
            b.Step();
            Assert.Greater(e.StunTimer,.9);
            Assert.AreEqual(1,s.StatStuns);
            Assert.AreEqual(hp,e.Hp);
        }

        [Test]
        public void EveryProtocolUsesEndlessBudgetAcrossTheFormerTenthWaveCliff()
        {
            foreach(string id in ResearchLedger.Protocols)
            foreach(int wave in new[]{1,3,6,9,10,11,12,67,87,100})
            {
                var s=Field(id).Sim;
                s.WaveIndex=wave-1;
                Assert.IsTrue(s.StartWave());
                var counts=CanonicalSimulation.EndlessWaveCounts(wave);
                Assert.AreEqual(counts[0]+counts[1],s.SpawnQueue.Count,id+" "+wave);
                Assert.LessOrEqual(s.SpawnQueue.Count,1000);
                if (wave<=10) Assert.AreEqual(counts[1],s.SpawnQueue.Count(x=>x.Elite));
            }
            var legacy=new CampaignRun("human",true,42);
            legacy.Sim.WaveIndex=9; legacy.Sim.StartWave();
            Assert.AreEqual(64,legacy.Sim.SpawnQueue.Count(x=>x.Elite));
        }
        [Test]
        public void PlaybackIncludesCommandsAtStopWithoutWritingOrConsumingTheRecording()
        {
            var l=Ready();
            var j=new CampaignSave(root,1,CampaignSave.FieldMode);
            var b=CampaignRun.Start("chaos",false,97,l.Prepare(0));
            Assert.IsTrue(j.UpdateResearch(l,b));
            Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"sym_amp"));
            Assert.IsTrue(b.Issue(Order.Deploy,0,1,card:"sprout"));
            for(int i=0;i<37;i++) b.Step();
            Assert.IsTrue(b.Issue(Order.Equip,0,1,card:b.Sim.Warehouse.First()));
            Assert.IsTrue(l.Settle(b.deployment,b.Sim.Cargo,Extraction.Retreat,false,false,0,null,null,0));
            Assert.IsTrue(j.Extract(b,l,"test",true));
            var json=j.LastReplay;
            var stamp=j.LastWrite;
            for(int i=0;i<2;i++)
            {
                var recording=j.OpenRecording();
                Assert.NotNull(recording);
                Assert.AreEqual(2,recording.Battle.Sim.Units.Count);
                Assert.AreEqual(0,recording.Battle.Sim.StatModsInstalled);
                while (!recording.Done) Assert.IsTrue(recording.Advance());
                Assert.IsFalse(recording.Advance());
                Assert.IsFalse(recording.Diverged);
                Assert.AreEqual(1,recording.Battle.Sim.StatModsInstalled);
                Assert.AreEqual(b.Sim.Energy,recording.Battle.Sim.Energy);
                Assert.AreEqual(json,j.LastReplay);
                Assert.AreEqual(stamp,j.LastWrite);
                Assert.AreEqual(0,j.Losses);
            }
        }
        [Test]
        public void PlaybackDetectsInvalidInputOrderAndFailedCommands()
        {
            var b=CampaignRun.Start("plant",false,31,new Deployment());
            b.Step();
            Assert.IsTrue(b.Issue(Order.Deploy,0,0,card:"sym_amp"));
            b.commands.Add(new CampaignRun.Command { tick=0, action=Order.EarlyStart });
            Assert.IsNull(b.Watch("plant",false));
            b.commands[1]=b.commands[0];
            Assert.IsNull(b.Watch("third",false));
            var p=b.Watch("plant",false);
            Assert.IsFalse(p.Advance());
            Assert.IsTrue(p.Diverged);
            Assert.AreEqual(2,b.commands.Count);
            Assert.AreEqual(1,b.Sim.Units.Count);
        }
        [Test]
        public void FieldReportDeltasIncludePrepAndSurviveBoundaryReplay()
        {
            var b=Field(); Devices(b);
            b.Sim.OverloadDamage=48.125;
            b.Sim.StatOverloads=2;
            b.Sim.StatConversions=1;
            b.Sim.StatBetrayals=1;
            Assert.IsTrue(b.Issue(Order.EarlyStart));
            b.Sim.SpawnQueue.Clear();
            b.Step();
            Assert.AreEqual(2,b.Sim.Reports.Single().Field.Overloads);
            Assert.AreEqual(1,b.Sim.Reports.Single().Field.Conversions);
            Assert.AreEqual(1,b.Sim.Reports.Single().Field.Betrayals);
            Assert.AreEqual(4,b.Sim.Reports.Single().Field.PeakLoad);
            Assert.AreEqual(CanonicalSimulation.DefaultStep*4,b.Sim.Reports.Single().Field.Consumption,1e-6);
            int start=b.ticks;
            Assert.IsTrue(b.Issue(Order.EarlyStart));
            for(int i=0;i<28;i++) b.Step();
            var p=b.Watch("chaos",true);
            Assert.AreEqual(start,p.StartTick);
            while(!p.Done) Assert.IsTrue(p.Advance());
            Assert.AreEqual(b.Sim.Energy,p.Battle.Sim.Energy,1e-7);
            var next=p.Battle;
            next.Sim.StatOverloads++;
            next.Sim.OverloadDamage+=2;
            next.Sim.SpawnQueue.Clear();
            foreach(var e in next.Sim.Enemies) e.Hp=0;
            next.Step();
            Assert.AreEqual(2,next.Sim.Reports.Count);
            var waves=WaveReport.Unpack(WaveReport.Pack(next.Sim.Reports));
            Assert.AreEqual(48.125,waves[0].Field.Burn);
            Assert.AreEqual(2,waves[1].Field.Burn);
            StringAssert.Contains("50.1",Adjutant.Debrief(waves,false));
            Assert.AreEqual(1,waves.Last().Field.Overloads);
            Assert.AreEqual(0,waves.Last().Field.Conversions);
            Assert.AreEqual(0,waves.Last().Field.Betrayals);
            Assert.AreEqual(4,waves.Last().Field.PeakLoad);
        }
        [Test]
        public void EntireMatrixSpawnsAndExecutesWithCompleteCounterText()
        {
            Assert.AreEqual(16,Threat.All.Length);
            Assert.AreEqual(6,Threat.All.Select(x=>x.Species).Distinct().Count());
            int n=0;
            foreach(var t in Threat.All)
            {
                Assert.AreEqual(11,t.Variants.Length);
                for(int k=1;k<=11;k++)
                {
                    var b=Field();
                    Put(b,"ark_oil",0,0);
                    Put(b,"ark_infantry",1,2);
                    var x=t.At((Strain)k);
                    Assert.IsFalse(string.IsNullOrWhiteSpace(x.Cost));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(x.Benefit));
                    Assert.IsFalse(string.IsNullOrWhiteSpace(x.Counter));
                    var e=b.Sim.SpawnVariant(t.Key,(Strain)k,1,3.8);
                    Assert.AreEqual(k,(int)e.Variant);
                    Assert.AreEqual(t.Key,e.Def.Id);
                    for(int i=0;i<140;i++) b.Step();
                    Assert.IsFalse(double.IsNaN(b.Sim.Energy));
                    n++;
                }
            }
            Assert.AreEqual(176,n);
            Assert.IsFalse(Threat.Allowed(Mission.Gates,5,"wing",Strain.Space));
            Assert.IsFalse(Threat.Allowed(Mission.Twins,4,"crawler",Strain.Space));
            Assert.IsTrue(Threat.Allowed(Mission.Twins,6,"crawler",Strain.Space));
        }
    }
}
