using System;
using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using GeneGearSim.Canonical;
using UnityEngine;

// One mode of one defender. Never rewrite the last readable generation in place.
public sealed class CampaignSave
{
    public const int Format = 4;
    public const string FieldMode = "frontier";
    public const int HistoryLimit = 5;
    public const string LabMode = "space-lab";

    [Serializable]
    public sealed class Result
    {
        public long utc;
        public uint seed;
        public bool won, retreat;
        public string waves;
    }
    public const int ProfileCount = 3;
    public const string LegacyPrefix = "gglf3d.v1.";

    [Serializable]
    sealed class Envelope
    {
        public int format;
        public string payload, checksum;
    }

    [Serializable]
    sealed class Data
    {
        public int profile, wins, losses, best, wave, lastCleared;
        public string ledger, lastReplay;
        public long generation, utc;
        public string mode, recap, runJson, state;
        public Result[] history;

        public Data Copy() => (Data)MemberwiseClone();
    }

    readonly string directory, mode, legacy;
    readonly int profile;
    Data current, previous;
    int activeBank = -1;
    Task<string> pending;
    Data staged;
    public bool Writing => pending != null && !pending.IsCompleted;
    bool migrated, recovered, checkedExpedition;
    public string Error { get; private set; }
    public bool Blocked { get; private set; }
    public IReadOnlyList<Result> History => current.history ?? Array.Empty<Result>();
    public int Wins => current.wins;
    public int LastCleared => current.lastCleared;
    public string LastReplay => current.lastReplay;
    public CampaignRun.Playback OpenRecording()
    {
        if (!Flush() || Blocked || string.IsNullOrEmpty(LastReplay)) return null;
        try
        {
            var record=JsonUtility.FromJson<CampaignRun>(LastReplay);
            if (record==null || record.Outside!=(mode==FieldMode)) return null;
            return record.Watch(Protocol(mode),Infinite(mode),mode==LabMode);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
            ex is FormatException || ex is ArgumentException || ex is OverflowException) { return null; }
    }
    public int Losses => current.losses;
    public int Best => current.best;
    public string Recap => current.recap;
    public bool HasRun => !string.IsNullOrEmpty(current.runJson);
    public int Wave => current.wave;
    public long LastWrite => current.utc;
    public bool HasProgress => HasRun || Wins > 0 || Losses > 0 || Best > 0 || mode==FieldMode && !string.IsNullOrEmpty(current.ledger);
    public bool NeedsRecovery => recovered;
    public bool Legacy => migrated;

    // Keep the existing chaos endless filename so an older run can be resumed in place.
    public static string Mode(string faction, bool endless, bool spatialLab = false) => spatialLab ? LabMode :
        !endless ? faction : faction == "chaos" ? "endless" : faction+"-endless";
    public static bool Infinite(string key) => key == "endless" || key.EndsWith("-endless",StringComparison.Ordinal);
    public static string Protocol(string key) => key == LabMode ? "third" : key == "endless" || key == FieldMode ? "chaos" :
        Infinite(key) ? key.Substring(0,key.Length-8) : key;
    public static bool NextEndless(CampaignSave first, CampaignSave survival) =>
        survival.HasProgress || (!first.HasRun && first.HasProgress);
    public static bool Qualified(CampaignSave first, CampaignSave survival) =>
        first.Wins > 0 || survival.Best >= 6;

    public CampaignSave(string root, int profile, string mode, string legacyPrefix = LegacyPrefix)
    {
        if (profile < 1 || profile > ProfileCount) throw new ArgumentOutOfRangeException(nameof(profile));
        if (mode != FieldMode && mode != LabMode && mode != "plant" && mode != "human" && mode != "third" && mode != "chaos" && mode != "endless" &&
            mode != "plant-endless" && mode != "human-endless" && mode != "third-endless")
            throw new ArgumentException(nameof(mode));
        this.profile = profile;
        this.mode = mode;
        directory = Path.Combine(root,"defender-"+profile);
        legacy = legacyPrefix+mode;
        current = new Data { profile = profile, mode = mode };
        try
        {
            for (int bank=0; bank<2; bank++)
            {
                var data = Read(bank);
                if (data == null) continue;
                if (data.generation > current.generation)
                {
                    previous = activeBank < 0 ? null : current;
                    current = data;
                    activeBank = bank;
                }
                else previous = data;
            }
            if (activeBank < 0 && recovered) Block("两份进度均无法读取，文件已保留。");
            if (!Blocked && activeBank < 0 && profile == 1 && mode != LabMode && mode != FieldMode) ReadLegacy();
        }
        catch (Exception ex) { Block("读取存档失败，原文件已保留。",ex); }
    }

    void Block(string reason, Exception ex = null)
    {
        Blocked = true;
        Error = reason;
        if (ex != null) Debug.LogWarning(reason+ex.Message);
    }

    string Bank(int bank) => Path.Combine(directory,mode+"."+bank+".json");

    static string Checksum(string text)
    {
        using (var hash = SHA256.Create())
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(text)));
    }

    Data Read(int bank)
    {
        string raw;
        try { raw = File.ReadAllText(Bank(bank)); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        try
        {
            var e = JsonUtility.FromJson<Envelope>(raw);
            if (e != null && e.format > Format)
            {
                Block("存档来自更新版本，请更新游戏后再读取。");
                return null;
            }
            if (e != null && (e.format >= 2 && e.format <= Format) && !string.IsNullOrEmpty(e.payload) && Checksum(e.payload) == e.checksum)
            {
                var data = JsonUtility.FromJson<Data>(e.payload);
                if (data != null && data.profile == profile && data.mode == mode && data.generation > 0 &&
                    data.wins >= 0 && data.losses >= 0 && data.best >= 0 &&
                    data.utc > 0 && data.utc <= DateTime.MaxValue.Ticks)
                {
                    if (Incompatible(data.runJson)) Block("对局规则版本不兼容，已禁止覆盖。");
                    else if (NewerRecording(data.lastReplay)) Block("结算录像使用不兼容的规则，已禁止覆盖。");
                    else if (ValidHistory(data.history) && ValidLedger(data)) return data;
                }
            }
        }
        catch (ArgumentException) { }
        recovered = true;
        return null;
    }

    bool ValidLedger(Data data)
    {
        if (mode!=FieldMode) return true;
        if (string.IsNullOrEmpty(data.ledger)) return false;
        var ledger=JsonUtility.FromJson<ResearchLedger>(data.ledger);
        if (ledger!=null && ledger.format>ResearchLedger.Format)
            Block("研发记录来自新版本，已停止写入。");
        return ledger!=null && ledger.Valid();
    }

    // Previewing a different profile never replays its expedition, repairs its banks or touches its clock.
    public ResearchLedger ResearchSummary()
    {
        if (mode!=FieldMode || Blocked) return null;
        return string.IsNullOrEmpty(current.ledger) ? new ResearchLedger() :
            JsonUtility.FromJson<ResearchLedger>(current.ledger);
    }

    public ResearchLedger Research()
    {
        if (mode!=FieldMode || !Flush() || Blocked) return null;
        // Check a resumed generation once before allowing a ledger-only change to propagate it.
        if (HasRun && !checkedExpedition && !SelectReplay(out _)) return null;
        return ResearchSummary();
    }

    // Ledger and current expedition share the same atomic commit. Updating a blueprint must not clear a run.
    public bool UpdateResearch(ResearchLedger ledger, CampaignRun start=null)
    {
        if (mode!=FieldMode || !Flush() || Blocked) return false;
        if (ledger==null || !ledger.Valid())
        {
            Error="研发记录未通过校验，已保留上一份进度。";
            return false;
        }
        var saved=Research();
        if (saved==null) return false;
        if (saved.Web!=null && (ledger.Web==null || JsonUtility.ToJson(saved.Web)!=JsonUtility.ToJson(ledger.Web))) return false;
        if (start==null && (saved.serial!=ledger.serial || saved.settled!=ledger.settled)) return false;
        if (start!=null && (HasRun || !start.Outside || !start.Active || start.deployment.serial!=ledger.serial ||
            saved.settled!=ledger.settled || saved.serial!=ledger.serial-1 ||
            ledger.settled>=ledger.serial || start.ticks!=0)) return false;
        var data=current.Copy();
        data.ledger=JsonUtility.ToJson(ledger);
        return Write(data,start,mirror:start!=null || !HasRun,preserveRun:start==null);
    }

    public bool Extract(CampaignRun run, ResearchLedger ledger, string report, bool retreat=false)
    {
        if (!Flush() || Blocked || mode!=FieldMode || !HasRun || run==null || !Matches(run) ||
            run.Active!=retreat || ledger==null || !ledger.Valid() || ledger.settled!=run.deployment.serial) return false;
        var prior=Research();
        if (prior==null || prior.serial!=ledger.serial || prior.settled>=ledger.serial ||
            prior.Web!=null && (ledger.Web==null || JsonUtility.ToJson(prior.Web)!=JsonUtility.ToJson(ledger.Web))) return false;
        return FinishMatch(run,report,false,ledger,retreat);
    }

    [Serializable] sealed class VersionInfo { public int version = 0; public string rules = ""; }

    bool Incompatible(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        var info = JsonUtility.FromJson<VersionInfo>(json);
        return info != null && info.version > 0 && !CampaignRun.Compatible(info.version,info.rules,mode == LabMode);
    }

    bool NewerRecording(string json)
    {
        // An optional damaged recording must not throw away a usable current
        // run. A known incompatible version, however, protects both banks.
        try { return Incompatible(json); }
        catch (ArgumentException) { return false; }
    }

    static bool ValidHistory(Result[] history)
    {
        if (history == null) return true;
        if (history.Length > HistoryLimit) return false;
        try
        {
            foreach (var match in history)
                if (match == null || match.utc <= 0 || match.utc > DateTime.MaxValue.Ticks ||
                    WaveReport.Unpack(match.waves).Count == 0) return false;
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
            ex is FormatException || ex is ArgumentException) { return false; }
    }

    // No writes during the title screen, and no resurrection of old .backup keys after settlement.
    void ReadLegacy()
    {
        current.wins = PlayerPrefs.GetInt(legacy+".wins",0);
        current.losses = PlayerPrefs.GetInt(legacy+".losses",0);
        current.best = PlayerPrefs.GetInt(legacy+".best",0);
        current.recap = PlayerPrefs.GetString(legacy+".recap","");
        bool hasKey = PlayerPrefs.HasKey(legacy+".run");
        current.runJson = PlayerPrefs.GetString(legacy+".run","");
        migrated = HasProgress || hasKey || current.recap.Length > 0;
        if (hasKey && !HasRun)
        {
            current.runJson = PlayerPrefs.GetString(legacy+".run.backup","");
            if (HasRun) recovered = true;
            else Block("旧存档为空，原记录已保留。");
        }
    }

    static string State(CampaignRun run)
    {
        var s = run.Sim;
        string state = FormattableString.Invariant($"{run.ticks}/{run.commands.Count}/{s.ActiveWaveId}/{s.Phase}/{s.StatKills}/{s.Core:0.###}/{s.Energy:0.###}/{s.NextEntityId}/{s.RngState}/{s.MoteRngState}");
        if (s.Modern) return state+"/"+Checksum(JsonUtility.ToJson(run.deployment))+
            "/"+s.StatOverloads+"/"+s.StatConversions+"/"+s.StatBetrayals+"/"+s.Cargo.material+"/"+s.Cargo.SampleCount;
        return s.Lab == null ? state : state+"/"+Checksum(s.Lab.ReplayState());
    }

    bool Replay(Data data, out CampaignRun run)
    {
        run = null;
        if (string.IsNullOrEmpty(data.runJson)) return true;
        try
        {
            if (Incompatible(data.runJson)) { Block("对局规则版本不兼容，已禁止覆盖。"); return false; }
            var loaded = JsonUtility.FromJson<CampaignRun>(data.runJson);
            if (loaded == null || !loaded.Restore(Protocol(mode),Infinite(mode),mode == LabMode) ||
                loaded.Outside!=(mode==FieldMode) || (!loaded.Active && !loaded.Outside) || (data.generation > 0 && data.state != State(loaded))) return false;
            if (loaded.Outside && JsonUtility.FromJson<ResearchLedger>(data.ledger).serial!=loaded.deployment.serial) return false;
            run = loaded;
            return true;
        }
        catch (Exception ex) { Debug.LogWarning("对局重放失败 "+ex.Message); return false; }
    }

    bool SelectReplay(out CampaignRun run)
    {
        if (!Replay(current,out run))
        {
            if (Blocked) return false;
            if (migrated && PlayerPrefs.HasKey(legacy+".run.backup"))
            {
                previous = current.Copy();
                previous.runJson = PlayerPrefs.GetString(legacy+".run.backup");
                if (string.IsNullOrEmpty(previous.runJson)) previous = null;
            }
            if (previous == null || !Replay(previous,out run))
            {
                if (!Blocked) Block("进度无法重放，已保留原档。请切换守备者档案。");
                return false;
            }
            current = previous;
            previous = null;
            if (activeBank >= 0) activeBank = 1-activeBank;
            recovered = true;
        }
        if (mode==FieldMode) checkedExpedition=true;
        return true;
    }

    public bool TryResume(out CampaignRun run, out string notice)
    {
        run=null; notice="";
        if (!Flush() || Blocked || !SelectReplay(out run)) return false;
        bool repair = recovered || migrated;
        notice = recovered ? "已校验进度并修复备用存档。" : migrated ? "已将旧档迁入档案 01。" :
            run == null ? "" : "已恢复上次对局。";
        if (repair && !Write(current.Copy(),run)) return false;
        return true;
    }

    public bool Save(CampaignRun run, bool background = false)
    {
        if (Blocked || run == null || (!run.Active && !run.Outside) || !Flush()) return false;
        if (mode==FieldMode && (!HasRun || !run.Outside || Research()?.serial!=run.deployment.serial)) return false;
        return Write(current.Copy(),run,background:background);
    }

    public bool Restart(CampaignRun fresh)
    {
        if (mode==FieldMode || fresh == null || !fresh.Active || fresh.ticks != 0 || fresh.commands.Count != 0 || !Flush()) return false;
        return Write(current.Copy(),fresh,true);
    }

    public bool Settle(CampaignRun run, string recap, bool background = false)
    {
        if (mode==FieldMode || Blocked || run == null || run.Active || !Matches(run) || !Flush()) return false;
        return FinishMatch(run,recap,background,null,false);
    }

    bool FinishMatch(CampaignRun run,string recap,bool background,ResearchLedger ledger,bool retreat)
    {
        var data = current.Copy();
        if (ledger!=null) data.ledger=JsonUtility.ToJson(ledger);
        if (run.Sim.Phase == SimPhase.Won) data.wins++;
        else if (!retreat) data.losses++;
        data.lastCleared=run.Sim.ClearedWave;
        data.lastReplay=JsonUtility.ToJson(run);
        data.best = Math.Max(data.best,run.Sim.ClearedWave);
        data.recap = recap;
        WaveReport[] finished = null;
        if (run.Sim.Reports.Count > 0)
        {
            // A finished report is never mutated by the simulation. Detach the list
            // from the run so the worker has no link to live units or commands.
            finished = new List<WaveReport>(run.Sim.Reports).ToArray();
            var results = new List<Result>(History);
            results.Insert(0,new Result {
                utc = DateTime.UtcNow.Ticks, seed = run.seed, won = run.Sim.Phase == SimPhase.Won, retreat=retreat
            });
            if (results.Count > HistoryLimit) results.RemoveAt(HistoryLimit);
            data.history = results.ToArray();
        }
        return Write(data,null,true,background,finished);
    }

    bool Matches(CampaignRun run) => mode == (run.Outside ? FieldMode : Mode(run.faction,run.endless,run.spatialLab)) &&
        run.version == CampaignRun.Version && run.rules == (run.spatialLab ? CampaignRun.LabRules :
            run.Sim.FieldRules ?? CampaignRun.Rules);

    bool Write(Data data, CampaignRun run, bool mirror = false, bool background = false,
               WaveReport[] finished = null, bool preserveRun = false)
    {
        if (Blocked) return false;
        if (run!=null && run.Modern && (run.deployment==null || !run.deployment.Valid(run.faction,run.endless)))
        {
            Error="出发记录未通过校验，原存档已保留。";
            return false;
        }
        if (run != null && (!Matches(run) || !run.ValidRange))
        {
            Error = "对局模式不符或超出回放上限，原存档已保留。";
            return false;
        }
        try
        {
            data.generation = checked(current.generation + 1);
            data.utc = DateTime.UtcNow.Ticks;
            if (!preserveRun) data.wave = run == null ? 0 : run.Sim.ActiveWaveId;
            if (run != null && run.endless) data.best = Math.Max(data.best,run.Sim.ClearedWave);
            if (!preserveRun)
            {
                data.runJson = run == null ? "" : JsonUtility.ToJson(run);
                data.state = run == null ? "" : State(run);
            }
            string dir = directory;
            string path = Bank(activeBank == 0 ? 1 : 0);
            string backup = mirror || activeBank < 0 ? Bank(activeBank == 0 ? 0 : 1) : null;
            if (background)
            {
                pending = Task.Run(() => Publish(dir,path,backup,data,finished));
                staged = data;
            }
            else Accept(data,Publish(dir,path,backup,data,finished));
            return true;
        }
        catch (Exception ex) { return Failed(ex); }
    }

    // One writer per mode. Poll Writing in the battle loop. Explicit saves, restart
    // and exit must wait for acknowledgement before advancing the bank or profile.
    public bool Flush()
    {
        if (pending == null) return true;
        try
        {
            Accept(staged,pending.GetAwaiter().GetResult());
            return true;
        }
        catch (Exception ex) { return Failed(ex); }
        finally { pending = null; staged = null; }
    }

    bool Failed(Exception ex)
    {
        Error = "保存失败，已保留上次进度。请检查磁盘空间或写入权限后重试。";
        Debug.LogWarning(Error+ex.Message);
        return false;
    }

    void Accept(Data data, string warning)
    {
        previous = activeBank < 0 ? null : current;
        current = data;
        if (mode==FieldMode) checkedExpedition=true;
        activeBank = activeBank == 0 ? 1 : 0;
        recovered = migrated = false;
        Error = null;
        if (warning != null) Debug.LogWarning("主档已保存，备用副本未更新 "+warning);
    }

    static string Publish(string directory, string path, string backup, Data data, WaveReport[] finished)
    {
        // JsonUtility only receives detached, plain serializable objects here.
        if (finished != null) data.history[0].waves = WaveReport.Pack(finished);
        string payload = JsonUtility.ToJson(data);
        var envelope = new Envelope { format = Format, payload = payload, checksum = Checksum(payload) };
        byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope));
        Directory.CreateDirectory(directory);
        Commit(path,bytes);
        if (backup != null)
        {
            try { Commit(backup,bytes); }
            catch (Exception ex) { return ex.Message; }
        }
        return null;
    }

    static void Commit(string path, byte[] bytes)
    {
        string temp = path+".tmp";
        using (var stream = new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
        {
            stream.Write(bytes,0,bytes.Length);
            stream.Flush(true);
        }
        if (File.Exists(path)) File.Replace(temp,path,null);
        else File.Move(temp,path);
    }
}
