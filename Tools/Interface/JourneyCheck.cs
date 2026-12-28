// Only injected into a uniquely named Windows test project by Check.ps1 -Journey.
using System;
using System.Collections;
using System.IO;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void LaunchJourney()
    {
        if (!Application.productName.StartsWith("RailQA-",StringComparison.Ordinal) ||
            Array.IndexOf(Environment.GetCommandLineArgs(),"-gglf-check")<0)
        { Application.Quit(8); return; }
        Application.runInBackground=true;
        Application.logMessageReceived+=(m,t,k)=>{ if (k==LogType.Exception) Application.Quit(9); };
        var game=FindAnyObjectByType<GameBootstrap>();
        game.StartCoroutine(game.Journey());
    }

    static void ExpectJourney(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Journey failed at "+message);
    }

    static string TraceJourney(CampaignRun battle)
    {
        var s=battle.Sim;
        return FormattableString.Invariant($"{battle.ticks}/{s.ActiveWaveId}/{s.Phase}/{s.ClearedWave}/{s.Core:R}/{s.Energy:R}/{s.StatKills}/{s.RngState}/{s.MoteRngState}/{s.NextEntityId}/{s.Units.Count}/{s.Enemies.Count}/{s.Projectiles.Count}");
    }

    IEnumerator Journey()
    {
        for(int i=0;i<12;i++) yield return null;
        enabled=false;
        ExpectJourney(checkDirectory!=null && profileId==1 && screen==UiScreen.Select,"isolated title");
        // Normal smoke checks allocate a fresh folder each time. Use a shared folder
        // only for the three starts of this disposable player. Reopen files through
        // the actual archive, journal, selection, pause and settlement code paths.
        checkDirectory=Path.Combine(Application.temporaryCachePath,"Journey-"+Application.productName);
        defenders.Clear();
        journalProfile=0;
        ExpectJourney(SyncJournal(),"journal");
        int stage=int.Parse(File.ReadAllText("Journey.txt"));
        var first=SaveFor("plant",false);
        ExpectJourney(!first.Blocked && !SaveFor("plant",true).HasProgress && !NextEndless("human"),"slots");
        ExpectJourney(stage==1 ? !first.HasProgress : stage==2 ? first.HasRun :
            stage==3 && !first.HasRun && first.Wins==1 && first.History.Count==1,"progress");
        EnterBattle("plant");
        while(transitioning) { UpdateTransition(1f/30); yield return null; }
        ExpectJourney(screen==UiScreen.Battle && board.gameObject.activeSelf && currentFaction=="plant" &&
            run.rules==CampaignRun.FrontierRules && run.endless==(stage==3),"selected rules");
        if (stage==3)
        {
            ExpectJourney(sim.Rows==5 && sim.Cols==7 && run.ticks==0 && CurrentSave.HasRun,"endless");
            var tape=first.OpenRecording();
            ExpectJourney(tape!=null && tape.StartTick==0,"recording");
            while(tape.Advance()) { }
            ExpectJourney(tape.Done && !tape.Diverged && TraceJourney(tape.Battle)==File.ReadAllText("Victory.txt") &&
                WaveReport.Pack(tape.Battle.Sim.Reports)==first.History[0].waves,"replay state");
            Debug.Log($"JOURNEY stage=3 ok=True endless={sim.Rows}x{sim.Cols} replay={tape.EndTick} wins={first.Wins}");
            Application.Quit(0);
            yield break;
        }
        if (stage==1) ExpectJourney(run.ticks==0 && sim.Rows==1 && sim.Cols==7,"opening");
        else ExpectJourney(TraceJourney(run)==File.ReadAllText("Pause.txt") && run.commands.Count>0,"exact resume");
        // Advance the regular commands faster than real time to keep each launch
        // within the normal launcher's forty second smoke test limit.
        while (run.Active && run.ticks<40000 &&
            (stage==2 || sim.ActiveWaveId<2 || sim.Phase!=SimPhase.Wave || sim.Enemies.Count==0))
        {
            PollSave();
            for(int j=0;j<24 && run.Active && !board.IsExpanding;j++)
            {
                var phase=sim.Phase;
                int rows=sim.Rows;
                Program.IssueOrders(run,"base");
                run.Step();
                dirty=true;
                if (run.Active && (sim.Phase!=phase || run.ticks-lastSaved>=300))
                    ExpectJourney(SaveRun(background:true),"periodic save");
                if (sim.Rows!=rows || stage==1 && sim.ActiveWaveId==2 && sim.Phase==SimPhase.Wave && sim.Enemies.Count>0) break;
            }
            board.Refresh(.05f);
            hudTimer=1; UpdateHud();
            yield return null;
        }
        if (stage==1)
        {
            ExpectJourney(run.Active && sim.ActiveWaveId==2 && sim.Enemies.Count>0 && sim.Rows==3,"wave two");
            SetPaused(true);
            ExpectJourney(paused && FinishSave() && !dirty && first.HasRun,"pause save");
            File.WriteAllText("Pause.txt",TraceJourney(run));
            EnterSelect();
            ExpectJourney(screen==UiScreen.Select,"title after pause");
        }
        else
        {
            ExpectJourney(!run.Active && sim.Phase==SimPhase.Won && sim.ClearedWave==6,"victory");
            Update();
            ExpectJourney(settlePanel.style.display==DisplayStyle.Flex && FinishSave() && resultSaved &&
                first.Wins==1 && first.History.Count==1 && NextEndless("plant"),"settlement");
            File.WriteAllText("Victory.txt",TraceJourney(run));
        }
        yield return null;
        Debug.Log($"JOURNEY stage={stage} ok=True state={TraceJourney(run)} orders={run.commands.Count} wins={first.Wins}");
        Application.Quit(0);
    }
}
