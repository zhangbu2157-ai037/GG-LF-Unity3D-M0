// Injected only into a uniquely named Windows benchmark project by Measure.ps1 -Combat.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;
using GeneGearSim.Canonical;
using Debug = UnityEngine.Debug;

public sealed partial class GameBootstrap
{
    struct Sample
    {
        public string phase;
        public int wave, tick, models, shots, cues, collections;
        public double frame, logic, view, save;
        public long allocated, managed;
    }

    readonly List<Sample> samples = new List<Sample>(24000);
    static double Elapsed(long start) => (Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartCombatProbe()
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args,"-gglf-combat");
        if (at < 0 || at+1 >= args.Length || args[at+1] != Application.productName ||
            !Application.productName.StartsWith("Perf-",StringComparison.Ordinal))
        {
            Application.Quit(7);
            return;
        }
        Application.runInBackground = true;
        Application.logMessageReceived+=(m,t,k)=>{ if(k==LogType.Exception) Application.Quit(7); };
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        var game = FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.ProbeCampaign());
    }

    void DenseSetup()
    {
        sim.ExpandBoardTo(15,15);
        sim.PrepRemaining = 10000;
        sim.Energy = 1e7;
        string[] cards = { "multi_shooter","ark_sniper","ark_shieldman","arc_scatterer",
            "ark_rad","observer","ark_infantry","sprout","ark_amp" };
        for (int i=0; i<60; i++)
        {
            var u = CanonicalSimulation.CreateSandbox(cards[i%cards.Length]).SandboxUnit;
            u.Id = sim.NextEntityId++;
            u.Row = i%15;
            u.Col = 3-i/15;
            u.Cooldown = .1*(i%7);
            sim.Units.Add(u);
        }
        for (int i=0; i<150; i++)
        {
            var e = sim.SpawnEnemyAt(i%11 == 0 ? "acid_spitter" : "crawler",i%15,4+i/15,1e7);
            e.Speed = 0;
            e.Damage = 0;
        }
        board.Refresh(.01f);
        board.FinishExpansion();
    }

    IEnumerator ProbeCampaign()
    {
        for (int i=0; i<24; i++) yield return null;
        EnterBenchmarkScene();
        if (Screen.width!=1280 || Screen.height!=720) { Application.Quit(8); yield break; }
        Debug.Log($"COMBAT Unity={Application.unityVersion} gpu={SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} quality={QualitySettings.GetQualityLevel()} tier={GeneGearView.PresentationOptions.Tier} rules={run.rules} brightness=50 title=hidden");
        foreach (bool dense in new[] {false,true})
        {
            battleStarted = false;
            if (!NewGame(dense ? "chaos" : "human",endless:dense)) { Application.Quit(2); yield break; }
            if (!run.Modern || run.seed!=42 || !board.gameObject.activeInHierarchy) { Application.Quit(9); yield break; }
            Relight(50);
            if (dense) DenseSetup();
            battleStarted = !dense;
            for (int i=0; i<60; i++) { board.Refresh(.016f); yield return null; }
            int cues = 0;
            sim.Presented += _ => cues++;
            int max = dense ? 1800 : 40000;
            for (int f=0; f<max && run.Active; f++)
            {
                var sample = new Sample { wave=sim.ActiveWaveId, phase=dense ? "dense" : "campaign" };
                int beforeGC = GC.CollectionCount(0);
                long start = Stopwatch.GetTimestamp();
                PollSave();
                bool expanding = board.IsExpanding;
                if (!expanding)
                {
                    int rows = sim.Rows, cols = sim.Cols;
                    var phase = sim.Phase;
                    if (!dense) Program.IssueOrders(run,"base");
                    run.Step();
                    sample.logic = Elapsed(start);
                    expanding = rows != sim.Rows || cols != sim.Cols;
                    if (!dense && (phase != sim.Phase || run.ticks-lastSaved >= 300))
                    {
                        long write = Stopwatch.GetTimestamp();
                        dirty = true;
                        if (!SaveRun(background:true)) { Application.Quit(3); yield break; }
                        sample.save = Elapsed(write);
                    }
                }
                if (expanding) sample.phase = "expand";
                long viewStart = Stopwatch.GetTimestamp();
                board.Refresh(expanding ? 1f/60 : .05f);
                if (f%5 == 0) { hudTimer=1; UpdateHud(); }
                sample.view = Elapsed(viewStart);
                sample.models = sim.Units.Count+sim.Enemies.Count;
                sample.shots = sim.Projectiles.Count;
                sample.tick = run.ticks;
                sample.cues = cues;
                cues = 0;
                yield return null;
                sample.frame = Elapsed(start);
                sample.collections = GC.CollectionCount(0)-beforeGC;
                if (f%30 == 0)
                {
                    sample.allocated = Profiler.GetTotalAllocatedMemoryLong();
                    sample.managed = GC.GetTotalMemory(false);
                }
                samples.Add(sample);
            }
            if (!dense && (!FinishSave() || !resultSaved || sim.Phase != SimPhase.Won || sim.ClearedWave != 6))
            {
                Debug.LogError($"Unexpected outcome {sim.Phase} wave {sim.ActiveWaveId}");
                Application.Quit(4);
                yield break;
            }
            if (!dense)
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Waves.txt"),
                    WaveReport.Pack(sim.Reports));
        }
        using (var csv = new StreamWriter(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Frames.csv")))
        {
            csv.WriteLine("phase,wave,tick,models,projectiles,cues,frameMs,logicMs,viewMs,saveMs,gc0,unityBytes,managedBytes");
            foreach (var s in samples)
                csv.WriteLine(FormattableString.Invariant($"{s.phase},{s.wave},{s.tick},{s.models},{s.shots},{s.cues},{s.frame:F4},{s.logic:F4},{s.view:F4},{s.save:F4},{s.collections},{s.allocated},{s.managed}"));
        }
        foreach (var group in samples.GroupBy(s => s.phase))
        {
            var sorted = group.Select(s => s.frame).OrderBy(t => t).ToArray();
            int n = sorted.Length;
            Debug.Log(FormattableString.Invariant($"COMBAT {group.Key} n={n} mean={sorted.Average():F3} p95={sorted[(int)Math.Ceiling(.95*n)-1]:F3} p99={sorted[(int)Math.Ceiling(.99*n)-1]:F3} over16={sorted.Count(t => t>1000.0/60)} events={group.Sum(s => s.cues)}"));
        }
        Application.Quit(0);
    }
}
