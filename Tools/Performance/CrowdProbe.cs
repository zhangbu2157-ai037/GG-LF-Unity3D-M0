// Compiled only inside the disposable Windows player from Measure.ps1 -Crowd.
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Profiling;
using GeneGearSim.Canonical;
using GeneGearView;
using Debug=UnityEngine.Debug;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CrowdProbe()
    {
        string[] args=Environment.GetCommandLineArgs();
        int at=Array.IndexOf(args,"-gglf-crowd");
        if(at<0 || at+1>=args.Length || args[at+1]!=Application.productName ||
            !Application.productName.StartsWith("Perf-",StringComparison.Ordinal))
        { Application.Quit(7); return; }
        Application.logMessageReceived+=(m,t,k)=>{if(k==LogType.Exception) Application.Quit(7);};
        Application.runInBackground=true;
        QualitySettings.vSyncCount=0;
        Application.targetFrameRate=-1;
        var game=FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.MeasureCrowd());
    }

    void Populate()
    {
        battleStarted=false;
        if(!NewGame("chaos",endless:true)) throw new InvalidOperationException("cannot construct benchmark");
        sim.ExpandBoardTo(15,15);
        sim.PrepRemaining=900;
        sim.Energy=1e7;
        string[] cards={"multi_shooter","observer","ark_sniper","ark_rad","arc_scatterer","ark_infantry",
            "sprout","ark_shieldman","ark_amp","space_accumulator","protocol_tower","observer"};
        for(int i=0;i<60;i++)
        {
            var u=CanonicalSimulation.CreateSandbox(cards[i%cards.Length]).SandboxUnit;
            u.Id=sim.NextEntityId++; u.Row=i%15; u.Col=3-i/15;
            u.Cooldown=.08*(i%9); sim.Units.Add(u);
        }
        string[] mobs={"crawler","gearhost","biter","acid_spitter","crawler","crawler","wallbreaker",
            "silencer","crawler","biter","mod_forger"};
        for(int i=0;i<1000;i++)
        {
            var e=sim.SpawnEnemyAt(mobs[i%mobs.Length],i%15,5.12+(i/15)*.138,1e7);
            e.Speed=.058; e.Damage=0; e.Child=2;
            e.AttackCooldown=(i%23)*.06;
        }
        board.Refresh(.01f);
        board.FinishExpansion();
        board.BattleCameraPose(out var position,out var rotation);
        Camera.main.transform.SetPositionAndRotation(position,rotation);
        Relight(50);
    }

    struct Frame
    {
        public double elapsed, logic, view, cpu, gpu;
        public long alloc,managed;
        public int gc,models,enemies,shots,hits;
    }
    static double MS(long start)=>(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
    IEnumerator MeasureCrowd()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        for(int i=0;i<24;i++) yield return null;
        EnterBenchmarkScene();
        Screen.SetResolution(1280,700,FullScreenMode.Windowed);
        yield return new WaitForSeconds(.5f);
        Screen.SetResolution(1280,720,FullScreenMode.Windowed);
        yield return new WaitForSeconds(.5f);
        Debug.Log($"CROWD engine={Application.unityVersion} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} cpu={SystemInfo.processorType} {Screen.width}x{Screen.height} dtSim={CanonicalSimulation.DefaultStep} rules={run.rules} title=hidden");
        if (Screen.width!=1280 || Screen.height!=720) { Application.Quit(7); yield break; }
        const int n=600,warm=120;
        var timing=new FrameTiming[1];
        foreach(int tier in new[]{1,0,2})
        {
            PlayerPrefs.SetInt(PresentationOptions.TierKey,tier);
            PresentationOptions.Apply();
            Populate();
            if(!board.gameObject.activeInHierarchy || sim.Rows!=15 || sim.Cols!=15) { Application.Quit(8); yield break; }
            int count=0;
            sim.Presented+=_=>count++;
            hudTimer=1; UpdateHud();
            var samples=new Frame[n];
            for(int f= -warm;f<n;f++)
            {
                int gc=GC.CollectionCount(0);
                long t=Stopwatch.GetTimestamp();
                count=0;
                if (f%3==0) run.Step();
                double logic=MS(t);
                int sub=(f+warm)%3;
                board.Refresh(1f/60,sub/60f);
                if (f%15==0) { hudTimer=1; UpdateHud(); }
                if (f%4==0) board.PickEntity(new Vector2(Screen.width*.7f,Screen.height*.55f),out _,out _);
                double view=MS(t)-logic;
                FrameTimingManager.CaptureFrameTimings();
                yield return null;
                double elapsed=MS(t);
                if(f<0) continue;
                bool timed=FrameTimingManager.GetLatestTimings(1,timing)>0;
                samples[f]=new Frame { elapsed=elapsed,logic=logic,view=view,gc=GC.CollectionCount(0)-gc,
                    cpu=timed ? timing[0].cpuFrameTime : 0,gpu=timed ? timing[0].gpuFrameTime : 0,
                    alloc=f%30==0 ? Profiler.GetTotalAllocatedMemoryLong() : 0,managed=f%30==0 ? Profiler.GetMonoUsedSizeLong() : 0,
                    models=sim.Units.Count+sim.Enemies.Count,enemies=sim.Enemies.Count,shots=sim.Projectiles.Count,hits=count };
            }
            Report(tier,samples);
            yield return new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            File.WriteAllBytes("Crowd"+tier+".png",image.EncodeToPNG());
            Destroy(image);
            yield return null;
            CheckBankLighting(tier);
            if (tier==2) CheckShadowChanges();
        }
        Application.Quit(0);
    }

    void CheckBankLighting(int tier)
    {
        // Older comparison players have neither the contact mesh nor a bank probe.
        if (!board.transform.Find("Contact shadows")) return;
        var probe=board.GetComponentInChildren<ReflectionProbe>(true);
        var fern=board.transform.Find("SceneDetail/Fern").GetComponent<Renderer>();
        bool enabled=probe && probe.enabled;
        if (enabled!=(tier>0) || (enabled && probe.resolution!=(tier==2 ? 256 : 128)) ||
            (fern.shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On)!=(tier==2))
            throw new InvalidOperationException("Bank lighting does not match quality "+tier);
        Debug.Log($"BANK tier={tier} reflections={(enabled ? probe.resolution : 0)} foliage={fern.shadowCastingMode}");
    }

    void CheckShadowChanges()
    {
        var rigs=board.GetComponentsInChildren<ModelRig3D>();
        int Casters()
        {
            int active=0;
            foreach(var rig in rigs)
                if(rig.GetComponent<SkinnedMeshRenderer>().shadowCastingMode==UnityEngine.Rendering.ShadowCastingMode.On)
                    active++;
            return active;
        }
        int Toggle(int tier)
        {
            PlayerPrefs.SetInt(PresentationOptions.TierKey,tier);
            PresentationOptions.Apply();
            Relight(50);
            board.Refresh(0);
            CheckBankLighting(tier);
            return Casters();
        }
        int oldTick=run.ticks, fine=Casters(), medium=Toggle(1), light=Toggle(0), restored=Toggle(2);
        if(rigs.Length<1000 || run.ticks!=oldTick) throw new InvalidOperationException("Invalid frozen workload");
        bool correct=fine<rigs.Length && fine>medium && light==medium && medium>0 && restored==fine;
        Debug.Log($"SHADOW models={rigs.Length} high={fine} balanced={medium} fast={light} restored={restored} ok={correct}");
    }

    static void Report(int tier,Frame[] frames)
    {
        int n=frames.Length,min=int.MaxValue,cues=0,collections=0,over=0,maxShots=0;
        long alloc=0,managed=0;
        double sum=0,logic=0,view=0,cpu=0,gpu=0;
        double[] times=new double[n];
        using(var file=new StreamWriter("Crowd"+tier+".csv"))
        {
            file.WriteLine("frame,ms,logicMs,viewMs,cpuMs,gpuMs,models,projectiles,cues,gc,unityBytes,monoBytes,enemies");
            for(int i=0;i<n;i++)
            {
                var f=frames[i];
                times[i]=f.elapsed; sum+=f.elapsed; logic+=f.logic; view+=f.view;
                alloc=Math.Max(alloc,f.alloc); managed=Math.Max(managed,f.managed);
                min=Math.Min(min,f.models); cues+=f.hits; collections+=f.gc; maxShots=Math.Max(maxShots,f.shots);
                if(f.elapsed>1000.0/60) over++;
                file.WriteLine(string.Join(",",i,f.elapsed,f.logic,f.view,f.cpu,f.gpu,f.models,f.shots,f.hits,f.gc,f.alloc,f.managed,f.enemies));
                if(f.enemies<1000) throw new InvalidOperationException("Fewer than 1000 enemies");
            }
        }
        // Keep raw readings in the CSV. Reject missing or impossible counters independently.
        int cpuSamples=0,gpuSamples=0;
        foreach(var f in frames)
        {
            if(f.cpu>0 && f.cpu<=sum) {cpu+=f.cpu; cpuSamples++;}
            if(f.gpu>0 && f.gpu<=sum) {gpu+=f.gpu; gpuSamples++;}
        }
        cpu=cpuSamples>0 ? cpu/cpuSamples : double.NaN;
        gpu=gpuSamples>0 ? gpu/gpuSamples : double.NaN;
        Array.Sort(times);
        Debug.Log($"CROWD tier={tier} models={min} n={n} fps={n*1000/sum:F1} mean_ms={sum/n:F3} p95={times[n*95/100-1]:F3} p99={times[n*99/100-1]:F3} slow={over} logic={logic/n:F3} view={view/n:F3} cpu={cpu:F3} gpu={gpu:F3} cpuSamples={cpuSamples} gpuSamples={gpuSamples} mem={alloc/1048576.0:F1} managed={managed/1048576.0:F1} gc={collections} projectiles={maxShots} cues={cues}");
        if (min<1000 || cues==0 || maxShots==0) throw new InvalidOperationException("Incomplete workload");
    }
}
