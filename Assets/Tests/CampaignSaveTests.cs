using System;
using System.IO;
using GeneGearSim.Canonical;
using NUnit.Framework;
using UnityEngine;

namespace GeneGearTests
{
    public class CampaignSaveTests
    {
        string root, prefix;
        string Key => prefix + "plant";
        string Bank(int i) => Path.Combine(root,"defender-1","plant."+i+".json");
        CampaignSave Open(int slot=1, string mode="plant") => new CampaignSave(root,slot,mode,prefix);

        [SetUp]
        public void Setup()
        {
            prefix = "gglf3d.test."+Guid.NewGuid().ToString("N")+".";
            root = Path.Combine(Application.temporaryCachePath,prefix+"saves");
        }

        [TearDown]
        public void Cleanup()
        {
            foreach (string suffix in new[] { ".run",".run.backup",".wins",".losses",".best",".recap" })
                PlayerPrefs.DeleteKey(Key+suffix);
            if (Directory.Exists(root)) Directory.Delete(root,true);
        }

        static CampaignRun Example()
        {
            var run = new CampaignRun("plant",false,42);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"));
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,1,card:"sprout"));
            for (int i=0;i<80;i++) run.Step();
            return run;
        }

        [Test]
        public void AllProjectedCardsHaveSimulationSupport()
        {
            foreach (string id in GeneGearSim.GameData.Cards.Keys)
                Assert.IsTrue(CanonicalSimulation.IsSupported(id),id);
        }

        [Test]
        public void LegacyCommandsWithoutRulesUpgradeOnlyAfterReplay()
        {
            PlayerPrefs.SetString(Key+".run","{\"version\":1,\"faction\":\"plant\",\"ticks\":7,\"seed\":22,\"endless\":false,\"commands\":[]}");
            var save = Open();
            Assert.IsTrue(save.TryResume(out var run,out _),save.Error);
            Assert.AreEqual(7,run.ticks);
            Assert.AreEqual(CampaignRun.Rules,run.rules);
            Assert.AreEqual(CampaignRun.Version,run.version);
            Assert.IsTrue(Open().TryResume(out var again,out _));
            Assert.AreEqual(22,again.seed);
        }

        [Serializable] sealed class FileData { public int format; public string payload,checksum; }

        static void ChangeFile(string path,int format,Func<string,string> edit)
        {
            var file = JsonUtility.FromJson<FileData>(File.ReadAllText(path));
            file.format = format;
            file.payload = edit(file.payload);
            using (var sha = System.Security.Cryptography.SHA256.Create())
                file.checksum = Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(file.payload)));
            File.WriteAllText(path,JsonUtility.ToJson(file));
        }

        [Test]
        public void PreviousEnvelopeLoadsAndUnknownRulesProtectBothBanks()
        {
            var run = Example();
            Assert.IsTrue(Open().Save(run));
            // Remove all fields introduced with the v3 envelope and v2 commands.
            string old = JsonUtility.ToJson(run).Replace("\"version\":2","\"version\":1")
                .Replace("\"rules\":\""+CampaignRun.Rules+"\",","")
                .Replace("\"checkpointTick\":0,","").Replace("\"checkpoint\":\"\",","");
            string Escape(string text) => text.Replace("\"","\\\"");
            ChangeFile(Bank(0),2,x => x.Replace(Escape(JsonUtility.ToJson(run)),Escape(old))
                .Replace(",\"history\":[]",""));
            StringAssert.DoesNotContain(CampaignRun.Rules,File.ReadAllText(Bank(0)));
            File.WriteAllText(Bank(1),"{");
            Assert.IsTrue(Open().TryResume(out var loaded,out _));
            Assert.AreEqual(80,loaded.ticks);
            Assert.AreEqual(CampaignRun.Version,loaded.version);
            ChangeFile(Bank(1),CampaignSave.Format,x => x.Replace(CampaignRun.Rules,"different"));
            string raw = File.ReadAllText(Bank(1));
            var save = Open();
            Assert.IsTrue(save.Blocked);
            Assert.IsFalse(save.Save(run));
            Assert.AreEqual(raw,File.ReadAllText(Bank(1)));
        }

        [TestCase(0)]
        [TestCase(1)]
        public void FutureRecordingProtectsBothBanksAfterSettlement(int bank)
        {
            var file=Open();
            Assert.IsTrue(file.Settle(Lost(12),"settled"));
            Assert.IsFalse(file.HasRun);
            StringAssert.Contains(CampaignRun.Rules,file.LastReplay);
            ChangeFile(Bank(bank),CampaignSave.Format,x=>x.Replace(CampaignRun.Rules,"future-replay"));
            var before=new[]{File.ReadAllText(Bank(0)),File.ReadAllText(Bank(1))};
            var reopened=Open();
            Assert.IsTrue(reopened.Blocked);
            StringAssert.Contains("录像",reopened.Error);
            Assert.IsFalse(reopened.Save(Example()));
            Assert.IsFalse(reopened.Restart(new CampaignRun("plant",false,9)));
            for(int i=0;i<2;i++) Assert.AreEqual(before[i],File.ReadAllText(Bank(i)));
            Assert.IsFalse(Open(2).Blocked);
            Assert.IsFalse(Open(1,"human").Blocked);
        }

        [Test]
        public void DamagedOptionalRecordingCannotRollBackAValidRun()
        {
            var file=Open();
            Assert.IsTrue(file.Settle(Lost(14),"settled"));
            Assert.IsTrue(file.Save(Example()));
            string tape=file.LastReplay.Replace("\"","\\\"");
            for(int i=0;i<2;i++)
                ChangeFile(Bank(i),CampaignSave.Format,x=>x.Replace(tape,"{"));
            var reopened=Open();
            Assert.AreEqual("{",reopened.LastReplay);
            Assert.IsFalse(reopened.Blocked);
            Assert.IsNull(reopened.OpenRecording());
            Assert.IsTrue(reopened.TryResume(out var continued,out _));
            Assert.AreEqual(80,continued.ticks);
        }

        static void FinishEmptyWave(CampaignRun run)
        {
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            run.Sim.SpawnQueue.Clear();
            run.Step();
            Assert.AreEqual(SimPhase.Prep,run.Sim.Phase);
        }

        [Test]
        public void OldMixedRunRetainsTenWaveLayoutAcrossSubsequentSaves()
        {
            var json = "{\"version\":2,\"rules\":\"1-"+CampaignRun.DataHash+
                "\",\"faction\":\"chaos\",\"seed\":42,\"ticks\":12,\"commands\":[]}";
            var run = JsonUtility.FromJson<CampaignRun>(json);
            Assert.IsTrue(run.Restore("chaos",false));
            Assert.AreEqual(10,run.Sim.TotalWaves);
            Assert.AreEqual(5,run.Sim.Rows);
            Assert.IsTrue(Open(1,"chaos").Save(run));
            Assert.IsTrue(Open(1,"chaos").TryResume(out var loaded,out _));
            Assert.AreEqual(10,loaded.Sim.TotalWaves);
            Assert.AreEqual(5,loaded.Sim.Rows);
        }

        [TestCase("plant")]
        [TestCase("human")]
        [TestCase("third")]
        [TestCase("chaos")]
        public void EachProtocolStartsWithSixThenPersistsIndependentEndlessBoundaries(string id)
        {
            string key = CampaignSave.Mode(id,true);
            var first = Open(1,id);
            var survival = Open(1,key);
            var run = new CampaignRun(id,false,42);
            Assert.AreEqual(6,run.Sim.TotalWaves);
            Assert.AreEqual(1,run.Sim.Rows);
            Assert.IsFalse(CampaignSave.NextEndless(first,survival));
            Assert.IsTrue(first.Save(run));
            Assert.IsFalse(CampaignSave.NextEndless(Open(1,id),survival));
            for (int i=1;i<6;i++)
            {
                FinishEmptyWave(run);
                Assert.AreEqual(Math.Min(1+i*2,5),run.Sim.Rows);
            }
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            run.Sim.SpawnQueue.Clear();
            run.Step();
            Assert.AreEqual(SimPhase.Won,run.Sim.Phase);
            Assert.IsTrue(first.Settle(run,"six"));
            Assert.IsTrue(CampaignSave.NextEndless(Open(1,id),survival));
            var more = new CampaignRun(id,true,49);
            Assert.IsTrue(more.Sim.Endless);
            Assert.AreEqual(5,more.Sim.Rows);
            for (int i=0;i<17;i++) FinishEmptyWave(more);
            Assert.IsTrue(survival.Save(more));
            Assert.IsTrue(Open(1,key).TryResume(out var copy,out _));
            Assert.AreEqual(id,copy.Sim.FactionId);
            Assert.AreEqual(18,copy.Sim.ActiveWaveId);
            Assert.AreEqual(7,copy.Sim.Rows);
            Assert.AreEqual(9,copy.Sim.Cols);
            Assert.AreEqual(more.Sim.Cards.Count,copy.Sim.Cards.Count);
            Assert.IsTrue(CampaignSave.Qualified(Open(2,id),Open(1,key)));
            Assert.IsFalse(CampaignSave.NextEndless(Open(2,id),Open(2,key)));
            FinishEmptyWave(copy);
            FinishEmptyWave(more);
            Assert.AreEqual(more.checkpoint,copy.checkpoint);
        }

        [Test]
        public void LossAndExplicitRestartAdvanceButResumingDoesNot()
        {
            var first = Open();
            var survival = Open(1,"plant-endless");
            var run = Example();
            Assert.IsTrue(first.Save(run));
            Assert.IsTrue(first.TryResume(out var restored,out _));
            Assert.IsFalse(CampaignSave.NextEndless(first,survival));
            Assert.IsTrue(survival.Restart(new CampaignRun("plant",true,42)));
            Assert.IsTrue(CampaignSave.NextEndless(first,survival));
            restored.Sim.Phase = SimPhase.Lost;
            Assert.IsTrue(first.Settle(restored,"loss"));
            Assert.IsTrue(CampaignSave.NextEndless(first,Open(2,"plant-endless")));
        }

        [Test]
        public void SquadOrdersDistributeAndReplayAtOneTick()
        {
            var run = new CampaignRun("human",true,42);
            var s = run.Sim;
            s.Energy = 3000;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"ark_oil"),s.LastError);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,1,1,card:"ark_infantry"),s.LastError);
            s.Slot("ark_infantry").Cooldown = 0;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,2,1,card:"ark_infantry"),s.LastError);
            FinishEmptyWave(run);
            int[] ids = { s.Units[0].Id,s.Units[1].Id,s.Units[2].Id };
            Assert.AreEqual(2,run.MoveSquad(ids,3,4));
            Assert.AreEqual(2,run.commands.Count);
            Assert.AreEqual(run.commands[0].tick,run.commands[1].tick);
            Assert.AreEqual(3,run.commands[0].row);
            Assert.AreEqual(4,run.commands[0].col);
            Assert.IsFalse(run.commands[1].row == 3 && run.commands[1].col == 4);
            Assert.AreEqual(0,run.MoveSquad(ids,2,6));
            var copy = JsonUtility.FromJson<CampaignRun>(JsonUtility.ToJson(run));
            Assert.IsTrue(copy.Restore("human",true));
            Assert.AreEqual(s.Units[2].MoveDuration,copy.Sim.Units[2].MoveDuration);
        }

        [Test]
        public void LegacyBoundaryResumesWithoutHeadIndex()
        {
            var run = new CampaignRun("chaos",true,42);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"));
            var unit = run.Sim.Units[0];
            run.Sim.PendingShots.Add(new PendingShot { Unit=unit, Head=6, Delay=3, Damage=17.25 });
            FinishEmptyWave(run);
            // Reconstruct the previous wire format by dropping the index before delay and damage.
            var bytes = Convert.FromBase64String(run.checkpoint);
            int index = 12;
            while (index+20 <= bytes.Length && (BitConverter.ToInt32(bytes,index) != 6 ||
                BitConverter.ToDouble(bytes,index+12) != 17.25)) index++;
            Assert.LessOrEqual(index+20,bytes.Length);
            Array.Copy(bytes,index+4,bytes,index,bytes.Length-index-4);
            bytes[0] = 1;
            run.checkpoint = Convert.ToBase64String(bytes,0,bytes.Length-4);
            Assert.IsTrue(run.Restore("chaos",true));
            Assert.AreEqual(0,run.Sim.PendingShots[0].Head);
            Assert.AreEqual(17.25,run.Sim.PendingShots[0].Damage);
        }

        [Test]
        public void BoundaryKeepsEffectsAndExpansionBeyondOriginalTickLimit()
        {
            var run = new CampaignRun("chaos",true,42);
            run.ticks = CampaignRun.MaxTicks;
            for (int i=0;i<36;i++) FinishEmptyWave(run);
            var sim = run.Sim;
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"),sim.LastError);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,1,0,card:"sprout"),sim.LastError);
            var u = sim.Units[1];
            u.MovePath.Add(new MovePoint(.3,1));
            u.RadWaves.Add(new RadianceWave { Duration=5, Damage=3, MaxRadius=3 });
            u.RadWaves[0].Hit.Add(25);
            sim.PendingShots.Add(new PendingShot { Unit=u, Delay=3, Damage=7, Head=5 });
            sim.Projectiles.Add(new CanonicalProjectile { Id=99, RowF=1, Col=1, DirCol=1, MaxTravel=5, Damage=7 });
            FinishEmptyWave(run);
            Assert.AreEqual(0,run.commands.Count);
            Assert.Greater(run.checkpointTick,CampaignRun.MaxTicks);
            Assert.IsTrue(Open(1,"endless").Save(run));
            Assert.IsTrue(Open(1,"endless").TryResume(out var copy,out _));
            var restored = copy.Sim;
            Assert.AreEqual(32,restored.Reports.Count);
            Assert.AreEqual(37,restored.Reports[31].Wave);
            Assert.AreEqual(9,restored.Rows);
            Assert.AreEqual(11,restored.Cols);
            Assert.AreEqual(sim.Projectiles[0].Col,restored.Projectiles[0].Col);
            Assert.AreSame(restored.Units[1],restored.PendingShots[0].Unit);
            Assert.AreEqual(5,restored.PendingShots[0].Head);
            Assert.AreEqual(.3,restored.Units[1].MovePath[0].Row);
            Assert.IsTrue(restored.Units[1].RadWaves[0].Hit.Contains(25));
            FinishEmptyWave(run);
            FinishEmptyWave(copy);
            Assert.AreEqual(run.checkpoint,copy.checkpoint);
        }

        [Test]
        public void RealWaveReplaysOnlyCommandsAfterSnapshotAndRecoversOnDamage()
        {
            var run = new CampaignRun("chaos",true,198);
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            for (int i=0;i<6000 && run.Sim.ClearedWave==0;i++) run.Step();
            Assert.Greater(run.checkpointTick,0);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp"),run.Sim.LastError);
            Assert.IsTrue(run.Issue(CampaignRun.Action.Deploy,1,0,card:"sprout"),run.Sim.LastError);
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            for (int i=0;i<45;i++) run.Step();
            var save = Open(2,"endless");
            Assert.IsTrue(save.Save(run));
            Assert.IsTrue(Open(2,"endless").TryResume(out var copy,out _));
            Assert.AreEqual(3,copy.commands.Count);
            Assert.AreEqual(copy.checkpointTick,copy.commands[0].tick);
            Assert.AreEqual(run.Sim.Time,copy.Sim.Time);
            Assert.AreEqual(run.Sim.Core,copy.Sim.Core);
            Assert.AreEqual(run.Sim.Energy,copy.Sim.Energy);
            run.Step();
            Assert.IsTrue(save.Save(run));
            string path = Path.Combine(root,"defender-2","endless.1.json");
            ChangeFile(path,CampaignSave.Format,x => x.Replace(run.checkpoint,"AAAA"));
            Assert.IsTrue(Open(2,"endless").TryResume(out var repaired,out string notice));
            StringAssert.Contains("备用",notice);
            Assert.AreEqual(copy.ticks,repaired.ticks);
            copy = repaired;
            copy.Step();
            for (int i=0;i<6000 && run.Sim.ClearedWave==1 && run.Active;i++) { run.Step(); copy.Step(); }
            Assert.AreEqual(2,run.Sim.ClearedWave);
            Assert.AreEqual(run.checkpoint,copy.checkpoint);
        }

        static CampaignRun Lost(uint seed)
        {
            var run = new CampaignRun("plant",false,seed);
            run.Issue(CampaignRun.Action.EarlyStart);
            run.Sim.Core = 2;
            run.Sim.SpawnEnemyAt("crawler",0,-.55);
            run.Step();
            Assert.AreEqual(SimPhase.Lost,run.Sim.Phase);
            return run;
        }

        [Test]
        public void RecentResultsPersistIndependentlyAcrossRestarts()
        {
            for (uint i=1;i<=7;i++) Assert.IsTrue(Open().Settle(Lost(i),"lost"));
            Assert.IsTrue(Open().Restart(new CampaignRun("plant",false,8)));
            var history = Open().History;
            Assert.AreEqual(5,history.Count);
            Assert.AreEqual(7,history[0].seed);
            Assert.AreEqual(3,history[4].seed);
            var w = WaveReport.Unpack(history[0].waves)[0];
            Assert.AreEqual(2,w.Breaches[0].CoreLoss);
            Assert.AreEqual("1",w.Breaches[0].Route);
            Assert.IsTrue(w.Lost);
            Assert.AreEqual(0,Open(2).History.Count);
            Assert.AreEqual(0,Open(1,"human").History.Count);
        }

        [Test]
        public void FailedSettlementDoesNotInsertResultTwice()
        {
            var save = Open();
            Assert.IsTrue(save.Save(Example()));
            Directory.CreateDirectory(Bank(1)+".tmp");
            var run = Lost(9);
            Assert.IsFalse(save.Settle(run,"lost"));
            Assert.AreEqual(0,save.History.Count);
            Directory.Delete(Bank(1)+".tmp");
            Assert.IsTrue(save.Settle(run,"lost"));
            Assert.AreEqual(1,Open().History.Count);
        }

        [Test]
        public void BackgroundSaveCapturesOnlyIssuedCommandsAndAcknowledgesOnce()
        {
            var save = Open();
            var run = Example();
            Assert.IsTrue(save.Save(run,background:true));
            Assert.IsFalse(save.HasRun);
            run.Step();
            Assert.IsTrue(run.Issue(CampaignRun.Action.EarlyStart));
            Assert.IsTrue(save.Flush(),save.Error);
            Assert.IsTrue(save.Flush());
            Assert.IsTrue(save.HasRun);
            Assert.IsTrue(Open().TryResume(out var copy,out _));
            Assert.AreEqual(80,copy.ticks);
            Assert.AreEqual(2,copy.commands.Count);
            Assert.AreEqual(SimPhase.Prep,copy.Sim.Phase);
            Assert.IsTrue(save.Save(run,background:true));
            run.Step();
            Assert.IsTrue(save.Save(run));
            Assert.IsTrue(Open().TryResume(out var latest,out _));
            Assert.AreEqual(82,latest.ticks);
            Assert.AreEqual(SimPhase.Wave,latest.Sim.Phase);
        }

        [Test]
        public void BackgroundWriteFailureKeepsPreviousBankAndAllowsRetry()
        {
            var save = Open();
            var run = Example();
            Assert.IsTrue(save.Save(run));
            Directory.CreateDirectory(Bank(1)+".tmp");
            run.Step();
            Assert.IsTrue(save.Save(run,background:true));
            Assert.IsFalse(save.Flush());
            Assert.IsNotEmpty(save.Error);
            Assert.IsTrue(Open().TryResume(out var old,out _));
            Assert.AreEqual(80,old.ticks);
            Directory.Delete(Bank(1)+".tmp");
            Assert.IsTrue(save.Save(run,background:true));
            Assert.IsTrue(save.TryResume(out var retried,out _));
            Assert.AreEqual(81,retried.ticks);
            Assert.IsNull(save.Error);
        }

        [Test]
        public void BackgroundSettlementThenImmediateRestartPreservesSingleResult()
        {
            var save = Open();
            Assert.IsTrue(save.Save(Example(),background:true));
            Assert.IsTrue(save.Settle(Lost(7),"战报",background:true));
            Assert.AreEqual(0,save.Losses);
            Assert.IsEmpty(save.History);
            Assert.IsTrue(save.Restart(new CampaignRun("plant",false,91)));
            Assert.IsTrue(save.Flush());
            var next = Open();
            Assert.AreEqual(1,next.Losses);
            Assert.AreEqual(1,next.History.Count);
            Assert.AreEqual(7,next.History[0].seed);
            Assert.IsTrue(next.TryResume(out var fresh,out _));
            Assert.AreEqual(91,fresh.seed);
            Assert.AreEqual(0,fresh.ticks);
        }

        [Test]
        public void FailedAsyncSettlementDoesNotClearResumeOrCountTwice()
        {
            var save = Open();
            Assert.IsTrue(save.Save(Example()));
            Directory.CreateDirectory(Bank(1)+".tmp");
            var run = Lost(8);
            Assert.IsTrue(save.Settle(run,"战报",background:true));
            Assert.IsFalse(save.Flush());
            Assert.IsTrue(save.HasRun);
            Assert.AreEqual(0,save.Losses);
            Assert.IsEmpty(save.History);
            Directory.Delete(Bank(1)+".tmp");
            Assert.IsTrue(save.Settle(run,"战报",background:true));
            Assert.IsTrue(save.Flush());
            Assert.IsTrue(save.Flush());
            var reopened = Open();
            Assert.AreEqual(1,reopened.Losses);
            Assert.AreEqual(1,reopened.History.Count);
            Assert.IsFalse(reopened.HasRun);
        }

        [Test]
        public void IgnorePartialWriteAndRecoverPreviousGeneration()
        {
            var s = Open();
            var run = Example();
            Assert.IsTrue(s.Save(run),s.Error);
            run.Step();
            Assert.IsTrue(s.Save(run),s.Error);
            File.WriteAllText(Bank(0)+".tmp","interrupted");
            Assert.IsTrue(Open().TryResume(out var newest,out _));
            Assert.AreEqual(81,newest.ticks);
            File.WriteAllText(Bank(1),"{");
            var fallback = Open();
            Assert.IsTrue(fallback.TryResume(out var restored,out string notice),fallback.Error);
            Assert.AreEqual(80,restored.ticks);
            StringAssert.Contains("备用",notice);
            Assert.IsFalse(Open().NeedsRecovery);
            Assert.AreEqual(2,restored.Sim.Units.Count);
        }

        [Test]
        public void ChecksumMismatchAndFailedReplayBothFallBack()
        {
            var s = Open();
            var run = Example();
            Assert.IsTrue(s.Save(run));
            run.Step();
            Assert.IsTrue(s.Save(run));
            var raw = File.ReadAllText(Bank(1));
            File.WriteAllText(Bank(1),raw.Replace("sprout","bogus"));
            Assert.AreNotEqual(raw,File.ReadAllText(Bank(1)));
            Assert.IsTrue(Open().TryResume(out var first,out _));
            Assert.AreEqual(80,first.ticks);
            s = Open();
            first.Sim.Core -= 1; // Cannot be reproduced from the stored commands.
            Assert.IsTrue(s.Save(first));
            Assert.IsTrue(Open().TryResume(out var restored,out string notice));
            StringAssert.Contains("备用",notice);
            Assert.AreEqual(run.Sim.Core,restored.Sim.Core);
        }

        [Test]
        public void FailedWriteDoesNotDiscardLastCommit()
        {
            var s = Open();
            var run = Example();
            Assert.IsTrue(s.Save(run));
            run.Step();
            Directory.CreateDirectory(Bank(1)+".tmp");
            Assert.IsFalse(s.Save(run));
            Assert.IsTrue(Open().TryResume(out var old,out _));
            Assert.AreEqual(80,old.ticks);
            Directory.Delete(Bank(1)+".tmp");
            Assert.IsTrue(s.Save(run));
            Assert.IsTrue(Open().TryResume(out var next,out _));
            Assert.AreEqual(81,next.ticks);
        }

        [Test]
        public void DoubleCorruptionAndNewerFormatNeverGetOverwritten()
        {
            var run = Example();
            Assert.IsTrue(Open().Save(run));
            File.WriteAllText(Bank(1),"{\"format\":99}");
            var newer = Open();
            Assert.IsFalse(newer.TryResume(out _,out _));
            Assert.IsFalse(newer.Save(run));
            Assert.AreEqual("{\"format\":99}",File.ReadAllText(Bank(1)));
            File.WriteAllText(Bank(0),"");
            File.WriteAllText(Bank(1),"broken");
            var broken = Open();
            Assert.IsTrue(broken.Blocked);
            Assert.IsFalse(broken.Restart(new CampaignRun("plant",false,1)));
            Assert.AreEqual("broken",File.ReadAllText(Bank(1)));
        }

        [Test]
        public void MigrateLegacyOncePreservingStatsAndCommandOrder()
        {
            var run = Example();
            string json = JsonUtility.ToJson(run);
            PlayerPrefs.SetString(Key+".run",json);
            PlayerPrefs.SetInt(Key+".wins",3);
            PlayerPrefs.SetInt(Key+".losses",4);
            PlayerPrefs.SetInt(Key+".best",6);
            PlayerPrefs.SetString(Key+".recap","旧复盘");
            var s = Open();
            Assert.IsTrue(s.Legacy);
            Assert.IsFalse(Directory.Exists(root));
            Assert.IsTrue(s.TryResume(out var copy,out _),s.Error);
            Assert.AreEqual(run.Sim.RngState,copy.Sim.RngState);
            Assert.AreEqual(run.Sim.MoteRngState,copy.Sim.MoteRngState);
            Assert.AreEqual("sprout",copy.commands[1].card);
            Assert.AreEqual(json,PlayerPrefs.GetString(Key+".run"));
            PlayerPrefs.SetInt(Key+".wins",99);
            s = Open();
            Assert.IsFalse(s.Legacy);
            Assert.AreEqual(3,s.Wins);
            Assert.AreEqual(4,s.Losses);
            Assert.AreEqual(6,s.Best);
            Assert.AreEqual("旧复盘",s.Recap);
            Assert.AreEqual(0,Open(2).Wins);
        }

        [TestCase("{")]
        [TestCase("")]
        public void LegacyBackupOnlyWhenPrimaryIsPresentAndInvalid(string bad)
        {
            PlayerPrefs.SetString(Key+".run.backup",JsonUtility.ToJson(Example()));
            Assert.IsFalse(Open().HasRun);
            PlayerPrefs.SetString(Key+".run",bad);
            var s = Open();
            Assert.IsTrue(s.TryResume(out var copy,out string notice),s.Error);
            Assert.AreEqual(80,copy.ticks);
            StringAssert.Contains("备用",notice);
            Assert.AreEqual(bad,PlayerPrefs.GetString(Key+".run"));
        }

        [Test]
        public void NewerLegacyVersionBlocksMigration()
        {
            var run = Example();
            run.version++;
            PlayerPrefs.SetString(Key+".run",JsonUtility.ToJson(run));
            var s = Open();
            Assert.IsFalse(s.TryResume(out _,out _));
            Assert.IsTrue(s.Blocked);
            Assert.IsFalse(Directory.Exists(root));
        }

        [Test]
        public void RestartAndSettlementNeverReviveOldRunOrAffectOtherSlots()
        {
            var s = Open();
            Assert.IsTrue(s.Save(Example()));
            Assert.IsTrue(Open(2).Save(Example()));
            var fresh = new CampaignRun("plant",false,7);
            Assert.IsTrue(s.Restart(fresh));
            Assert.IsTrue(Open().TryResume(out var copy,out _));
            Assert.AreEqual(0,copy.ticks);
            for (int i=0;i<30000 && fresh.Active;i++) fresh.Step();
            Assert.IsTrue(s.Settle(fresh,"败北"));
            File.WriteAllText(Bank(0),"broken");
            var result = Open();
            Assert.IsFalse(result.HasRun);
            Assert.AreEqual(1,result.Losses);
            Assert.AreEqual("败北",result.Recap);
            Assert.IsTrue(Open(2).TryResume(out var other,out _));
            Assert.AreEqual(80,other.ticks);
            Assert.IsFalse(Open(3).HasRun);
        }

        [Test]
        public void MigratedSettlementCannotBeReplacedByStalePlayerPrefs()
        {
            PlayerPrefs.SetInt(Key+".wins",2);
            PlayerPrefs.SetString(Key+".run",JsonUtility.ToJson(Example()));
            var save = Open();
            Assert.IsTrue(save.TryResume(out var run,out _));
            run.Sim.Phase = SimPhase.Won;
            run.Sim.ClearedWave = 6;
            Assert.IsTrue(save.Settle(run,"胜利"));
            var next = Open();
            Assert.IsTrue(next.TryResume(out var resumed,out _));
            Assert.IsNull(resumed);
            Assert.AreEqual(3,next.Wins);
            Assert.AreEqual(6,next.Best);
            Assert.IsTrue(PlayerPrefs.HasKey(Key+".run"));
        }

        [TestCase("plant",false)]
        [TestCase("human",false)]
        [TestCase("third",false)]
        [TestCase("chaos",false)]
        [TestCase("chaos",true)]
        public void SeparateModes(string faction,bool endless)
        {
            var run = new CampaignRun(faction,endless,51);
            string mode = endless ? "endless" : faction;
            Assert.IsTrue(Open(3,mode).Save(run));
            Assert.IsTrue(Open(3,mode).TryResume(out var loaded,out _));
            Assert.AreEqual(endless,loaded.endless);
            Assert.AreEqual(faction,loaded.faction);
            Assert.AreEqual(51,loaded.seed);
            string other = endless ? "chaos" : "endless";
            Assert.IsFalse(Open(3,other).Save(run));
            Assert.IsFalse(Open(3,other).HasRun);
        }
    }
}
