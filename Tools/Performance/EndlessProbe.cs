// Compiled only into Measure.ps1's isolated Windows player.
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using GeneGearSim.Canonical;
using GeneGearView;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void RunEnduranceCheck()
    {
        string[] args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"-gglf-endless");
        if (at<0 || at+2>=args.Length || args[at+1]!=Application.productName ||
            !Application.productName.StartsWith("Perf-",StringComparison.Ordinal) ||
            !int.TryParse(args[at+2],out var rounds) || rounds<1 || rounds>20)
        { Application.Quit(7); return; }
        Application.runInBackground=true;
        Application.logMessageReceived+=(m,t,k)=>{ if (k==LogType.Exception) Application.Quit(8); };
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        var game=FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.EnduranceCheck(rounds));
    }

    static void NeedEndless(bool ok,string activity)
    {
        if (!ok) throw new InvalidOperationException("Endurance test failed during "+activity);
    }

    IEnumerator EnduranceCheck(int rounds)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        for(int i=0;i<24;i++) yield return null;
        EnterBenchmarkScene();
        NeedEndless(Screen.width==1280 && Screen.height==720 && PresentationOptions.Tier==1,"display");
        Debug.Log($"ENDLESS engine={Application.unityVersion} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} cpu={SystemInfo.processorType} 1280x720 rounds={rounds} tier=1");
        string original=null;
        int count=0;
        var clock=Stopwatch.StartNew();
        using(var process=Process.GetCurrentProcess())
        using(var frames=new StreamWriter("EndlessFrames.csv"))
        using(var memory=new StreamWriter("EndlessMemory.csv"))
        using(var boundaries=new StreamWriter("Boundaries.csv"))
        {
            frames.WriteLine("round,frame,tick,wave,rows,cols,models,shots,cues,expanding,saved,gc0,ms");
            memory.WriteLine("round,frame,tick,seconds,unityBytes,reservedBytes,monoBytes,workingSet,mesh,material,texture,target,sound");
            boundaries.WriteLine("round,frame,tick,cleared,stepMs,requestMs,frameMs,chars");
            for(int round=1;round<=rounds;round++)
            {
                battleStarted=false;
                NeedEndless(NewGame("plant",endless:true) && run.rules==CampaignRun.FrontierRules &&
                    run.seed==42 && run.ticks==0 && sim.Rows==5 && sim.Cols==7,"new battle");
                Relight(50);
                battleStarted=dirty=true;
                NeedEndless(SaveRun(),"initial save");
                int cues=0, saves=0, frame=0;
                sim.Presented+=_=>cues++;
                for(int i=0;i<30;i++) { board.Refresh(.016f); yield return null; }
                while (run.Active && frame<100000)
                {
                    // One fixed step per rendered frame. While expanding, only the view advances.
                    int gc=GC.CollectionCount(0);
                    long start=Stopwatch.GetTimestamp();
                    PollSave();
                    bool expanding=board.IsExpanding, saved=false;
                    int cleared=sim.ClearedWave;
                    double stepMs=0,requestMs=0;
                    if (!expanding)
                    {
                        int rows=sim.Rows, cols=sim.Cols;
                        var phase=sim.Phase;
                        if(sim.ClearedWave<10) Program.IssueOrders(run,"base");
                        if(sim.Phase==SimPhase.Prep && sim.PrepRemaining<2.5)
                            run.Issue(CampaignRun.Action.EarlyStart);
                        long beforeStep=Stopwatch.GetTimestamp();
                        run.Step();
                        stepMs=(Stopwatch.GetTimestamp()-beforeStep)*1000.0/Stopwatch.Frequency;
                        expanding=rows!=sim.Rows || cols!=sim.Cols;
                        dirty=true;
                        if(!run.Active || sim.Phase!=phase || run.ticks-lastSaved>=300)
                        {
                            long request=Stopwatch.GetTimestamp();
                            NeedEndless(SaveRun(background:true),"periodic write");
                            requestMs=(Stopwatch.GetTimestamp()-request)*1000.0/Stopwatch.Frequency;
                            saved=true;
                            saves++;
                        }
                    }
                    board.Refresh(expanding ? 1f/60 : .05f);
                    if (frame%5==0) { hudTimer=1; UpdateHud(); }
                    if (frame%4==0) board.PickEntity(new Vector2(Screen.width*.65f,Screen.height*.52f),out _,out _);
                    yield return null;
                    double ms=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
                    if(cleared!=sim.ClearedWave)
                    {
                        NeedEndless(saved && run.checkpointTick==run.ticks,"checkpoint time");
                        boundaries.WriteLine($"{round},{frame},{run.ticks},{sim.ClearedWave},{stepMs:F4},{requestMs:F4},{ms:F4},{run.checkpoint.Length}");
                        boundaries.Flush();
                    }
                    frames.WriteLine($"{round},{frame},{run.ticks},{sim.ActiveWaveId},{sim.Rows},{sim.Cols},{sim.Units.Count+sim.Enemies.Count},{sim.Projectiles.Count},{cues},{(expanding?1:0)},{(saved?1:0)},{GC.CollectionCount(0)-gc},{ms:F4}");
                    cues=0;
                    if(frame%600==0 || !run.Active)
                    {
                        process.Refresh();
                        memory.WriteLine($"{round},{frame},{run.ticks},{clock.Elapsed.TotalSeconds:F3},{Profiler.GetTotalAllocatedMemoryLong()},{Profiler.GetTotalReservedMemoryLong()},{Profiler.GetMonoUsedSizeLong()},{process.WorkingSet64},"+
                            $"{Resources.FindObjectsOfTypeAll<Mesh>().Length},{Resources.FindObjectsOfTypeAll<Material>().Length},{Resources.FindObjectsOfTypeAll<Texture2D>().Length},{Resources.FindObjectsOfTypeAll<RenderTexture>().Length},{Resources.FindObjectsOfTypeAll<AudioSource>().Length}");
                        frames.Flush();
                        memory.Flush();
                    }
                    frame++;
                }
                NeedEndless(!run.Active && sim.ClearedWave>=10 && FinishSave() && resultSaved &&
                    CurrentSave.Losses==round && CurrentSave.History.Count==Math.Min(round,CampaignSave.HistoryLimit),"settlement");
                var tape=CurrentSave.OpenRecording();
                NeedEndless(tape!=null && tape.StartTick>0,"checkpoint");
                while(tape.Advance()) { }
                string waves=WaveReport.Pack(sim.Reports);
                NeedEndless(tape.Done && !tape.Diverged && tape.EndTick==run.ticks &&
                    tape.Battle.Sim.RngState==sim.RngState && tape.Battle.Sim.MoteRngState==sim.MoteRngState &&
                    WaveReport.Pack(tape.Battle.Sim.Reports)==waves && CurrentSave.History[0].waves==waves,"read back");
                NeedEndless(round==1 || original==waves,"identical reports across games");
                original=waves;
                File.WriteAllText("Waves"+round+".txt",waves);
                count+=frame;
                Debug.Log($"ENDLESS round={round} frames={frame} ticks={run.ticks} cleared={sim.ClearedWave} saves={saves} replay={tape.StartTick}-{tape.EndTick} seconds={clock.Elapsed.TotalSeconds:F3}");
            }
        }
        Debug.Log($"ENDLESS ok=True frames={count} seconds={clock.Elapsed.TotalSeconds:F3} rules={CampaignRun.FrontierRules}");
        Application.Quit(0);
    }
}
