// Compiled only inside an isolated benchmark copy. Never load a save or alter global display settings.
using System;
using System.Collections;
using System.Diagnostics;
using UnityEngine;
using GeneGearSim.Canonical;
using Debug = UnityEngine.Debug;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartFrameProbe()
    {
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-gglf-check") < 0) return;
        var game = FindFirstObjectByType<GameBootstrap>();
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        game.StartCoroutine(game.MeasureBattle());
    }

    IEnumerator MeasureBattle()
    {
        for (int i=0; i<16; i++) yield return null;
        enabled = false;
        screen = UiScreen.Battle;
        ApplyBattleUiOpacity(1);
        Debug.Log($"PROBE Unity={Application.unityVersion} gpu={SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height} quality={QualitySettings.GetQualityLevel()}");
        foreach (int size in new[]{7,15})
        {
            sim.ExpandBoardTo(size,size);
            board.Refresh(.01f);
            board.FinishExpansion();
            sim.Units.Clear();
            sim.Enemies.Clear();
            string[] cards = { "sprout", "ark_infantry", "observer", "ark_rad" };
            int columns = size == 7 ? 2 : 4;
            for (int i=0;i<size*columns;i++)
            {
                var u = CanonicalSimulation.CreateSandbox(cards[i%cards.Length]).SandboxUnit;
                u.Id=sim.NextEntityId++;
                u.Row=i%size;
                u.Col=i/size;
                sim.Units.Add(u);
            }
            int count = size == 7 ? 21 : 150;
            for (int i=0;i<count;i++)
                sim.SpawnEnemyAt(i%3==0 ? "biter" : "crawler",i%size,columns+i/size,500);
            const int warm=80, samples=300;
            var frames = new double[samples];
            double frameSum=0, viewSum=0;
            double toMs=1000.0/Stopwatch.Frequency;
            for (int f=-warm; f<samples; f++)
            {
                long before=Stopwatch.GetTimestamp();
                float t=(f+warm)/60f;
                for (int i=0;i<count;i++)
                {
                    var e=sim.Enemies[i];
                    e.ColF=columns+i/size+.30*Math.Sin(2*t+i*.3);
                    e.AttackCooldown=1.2-(t+i*.075)%1.2;
                    e.Hp=320+150*Math.Sin(t+i);
                }
                for (int i=0;i<sim.Units.Count;i++) sim.Units[i].Cooldown=1.5-(t+i*.03)%1.5;
                long start=Stopwatch.GetTimestamp();
                board.Refresh(1f/60f);
                if (f%15==0) { hudTimer=1; UpdateHud(); }
                long viewTicks=Stopwatch.GetTimestamp()-start;
                yield return null;
                if (f<0) continue;
                frames[f]=(Stopwatch.GetTimestamp()-before)*toMs;
                frameSum+=frames[f]; viewSum+=viewTicks*toMs;
            }
            Array.Sort(frames);
            Debug.Log(FormattableString.Invariant($"PROBE size={size} models={sim.Units.Count+sim.Enemies.Count} n={samples} fps={1000*samples/frameSum:F1} mean_ms={frameSum/samples:F3} p95_ms={frames[samples*95/100-1]:F3} view_ms={viewSum/samples:F3}"));
        }
        Application.Quit(0);
    }
}
