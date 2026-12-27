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
    public const int Format = 3;
    public const int HistoryLimit = 5;

    [Serializable]
    public sealed class Result
    {
        public long utc;
        public uint seed;
        public bool won;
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
        public int profile, wins, losses, best, wave;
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
    bool migrated, recovered;
    public string Error { get; private set; }
    public bool Blocked { get; private set; }
    public IReadOnlyList<Result> History => current.history ?? Array.Empty<Result>();
    public int Wins => current.wins;
    public int Losses => current.losses;
    public int Best => current.best;
    public string Recap => current.recap;
    public bool HasRun => !string.IsNullOrEmpty(current.runJson);
    public int Wave => current.wave;
    public long LastWrite => current.utc;
    public bool HasProgress => HasRun || Wins > 0 || Losses > 0 || Best > 0;
    public bool NeedsRecovery => recovered;
    public bool Legacy => migrated;

    // Keep the existing chaos endless filename so an older run can be resumed in place.
    public static string Mode(string faction, bool endless) =>
        !endless ? faction : faction == "chaos" ? "endless" : faction+"-endless";
    public static bool Infinite(string key) => key == "endless" || key.EndsWith("-endless",StringComparison.Ordinal);
    public static string Protocol(string key) => key == "endless" ? "chaos" :
        Infinite(key) ? key.Substring(0,key.Length-8) : key;
    public static bool NextEndless(CampaignSave first, CampaignSave survival) =>
        survival.HasProgress || (!first.HasRun && first.HasProgress);
    public static bool Qualified(CampaignSave first, CampaignSave survival) =>
        first.Wins > 0 || survival.Best >= 6;

    public CampaignSave(string root, int profile, string mode, string legacyPrefix = LegacyPrefix)
    {
        if (profile < 1 || profile > ProfileCount) throw new ArgumentOutOfRangeException(nameof(profile));
        if (mode != "plant" && mode != "human" && mode != "third" && mode != "chaos" && mode != "endless" &&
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
            if (!Blocked && activeBank < 0 && profile == 1) ReadLegacy();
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
            if (e != null && (e.format == 2 || e.format == Format) && !string.IsNullOrEmpty(e.payload) && Checksum(e.payload) == e.checksum)
            {
                var data = JsonUtility.FromJson<Data>(e.payload);
                if (data != null && data.profile == profile && data.mode == mode && data.generation > 0 &&
                    data.wins >= 0 && data.losses >= 0 && data.best >= 0 &&
                    data.utc > 0 && data.utc <= DateTime.MaxValue.Ticks)
                {
                    if (Incompatible(data.runJson)) Block("对局规则版本不兼容，已禁止覆盖。");
                    else if (ValidHistory(data.history)) return data;
                }
            }
        }
        catch (ArgumentException) { }
        recovered = true;
        return null;
    }

    [Serializable] sealed class VersionInfo { public int version = 0; public string rules = ""; }

    static bool Incompatible(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        var info = JsonUtility.FromJson<VersionInfo>(json);
        return info != null && info.version > 0 && !CampaignRun.Compatible(info.version,info.rules);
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
        return FormattableString.Invariant($"{run.ticks}/{run.commands.Count}/{s.ActiveWaveId}/{s.Phase}/{s.StatKills}/{s.Core:0.###}/{s.Energy:0.###}/{s.NextEntityId}/{s.RngState}/{s.MoteRngState}");
    }

    bool Replay(Data data, out CampaignRun run)
    {
        run = null;
        if (string.IsNullOrEmpty(data.runJson)) return true;
        try
        {
            if (Incompatible(data.runJson)) { Block("对局规则版本不兼容，已禁止覆盖。"); return false; }
            var loaded = JsonUtility.FromJson<CampaignRun>(data.runJson);
            if (loaded == null || !loaded.Restore(Protocol(mode),Infinite(mode)) ||
                !loaded.Active || (data.generation > 0 && data.state != State(loaded))) return false;
            run = loaded;
            return true;
        }
        catch (Exception ex) { Debug.LogWarning("对局重放失败 "+ex.Message); return false; }
    }

    public bool TryResume(out CampaignRun run, out string notice)
    {
        run = null;
        notice = "";
        if (!Flush() || Blocked) return false;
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
        bool repair = recovered || migrated;
        notice = recovered ? "已校验进度并修复备用存档。" : migrated ? "已将旧档迁入档案 01。" :
            run == null ? "" : "已恢复上次对局。";
        if (repair && !Write(current.Copy(),run)) return false;
        return true;
    }

    public bool Save(CampaignRun run, bool background = false)
    {
        if (Blocked || run == null || !run.Active || !Flush()) return false;
        return Write(current.Copy(),run,background:background);
    }

    public bool Restart(CampaignRun fresh)
    {
        if (fresh == null || !fresh.Active || fresh.ticks != 0 || fresh.commands.Count != 0 || !Flush()) return false;
        return Write(current.Copy(),fresh,true);
    }

    public bool Settle(CampaignRun run, string recap, bool background = false)
    {
        if (Blocked || run == null || run.Active || !Matches(run) || !Flush()) return false;
        var data = current.Copy();
        if (run.Sim.Phase == SimPhase.Won) data.wins++;
        else data.losses++;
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
                utc = DateTime.UtcNow.Ticks, seed = run.seed, won = run.Sim.Phase == SimPhase.Won
            });
            if (results.Count > HistoryLimit) results.RemoveAt(HistoryLimit);
            data.history = results.ToArray();
        }
        return Write(data,null,true,background,finished);
    }

    bool Matches(CampaignRun run) => mode == Mode(run.faction,run.endless) &&
        run.version == CampaignRun.Version && run.rules == CampaignRun.Rules;

    bool Write(Data data, CampaignRun run, bool mirror = false, bool background = false,
               WaveReport[] finished = null)
    {
        if (Blocked) return false;
        if (run != null && (!Matches(run) || !run.ValidRange))
        {
            Error = "对局模式不符或超出回放上限，原存档已保留。";
            return false;
        }
        try
        {
            data.generation = checked(current.generation + 1);
            data.utc = DateTime.UtcNow.Ticks;
            data.wave = run == null ? 0 : run.Sim.ActiveWaveId;
            if (run != null && run.endless) data.best = Math.Max(data.best,run.Sim.ClearedWave);
            data.runJson = run == null ? "" : JsonUtility.ToJson(run);
            data.state = run == null ? "" : State(run);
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
