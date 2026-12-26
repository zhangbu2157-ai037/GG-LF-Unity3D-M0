using System;
using GeneGearSim.Canonical;

// Run actual fixed steps. Inflate the core for survival and extend preparation
// to cross the old replay limit without requiring thousands of late-game waves.
static class Stress
{
    static CampaignRun Resume(CampaignRun run)
    {
        var copy = new CampaignRun(run.faction,true,run.seed) {
            checkpoint = run.checkpoint, checkpointTick = run.checkpointTick, ticks = run.ticks
        };
        copy.commands.AddRange(run.commands);
        if (!copy.Restore("chaos",true)) throw new Exception("Resume failed at "+run.ticks);
        return copy;
    }

    static void Main()
    {
        var run = new CampaignRun("chaos",true,42);
        run.Sim.Core = run.Sim.CoreMax = 1e10;
        int peak = 0;
        for (int i=0; i<100; i++)
        {
            run.Sim.PrepRemaining = 1000;
            while (run.Active && run.Sim.ClearedWave == i) run.Step();
            if (!run.Active || run.checkpointTick != run.ticks || run.commands.Count != 0)
                throw new Exception("Missing checkpoint at "+run.ticks);
            peak = Math.Max(peak,run.checkpoint.Length);
            run = Resume(run);
            if (i%10 == 9) Console.WriteLine("wave={0} ticks={1} chars={2}",i+1,run.ticks,run.checkpoint.Length);
        }
        if (!run.Issue(CampaignRun.Action.EarlyStart)) throw new Exception("Cannot start wave");
        for (int i=0;i<75;i++) run.Step();
        var restored = Resume(run);
        while (run.Active && run.Sim.ClearedWave == 100) { run.Step(); restored.Step(); }
        if (run.ticks <= CampaignRun.MaxTicks || run.Sim.ClearedWave != 101 ||
            run.checkpoint != restored.checkpoint || restored.Sim.Reports.Count != 32)
            throw new Exception("Diverged after restore");
        Console.WriteLine("PASS ticks={0} peakBase64Chars={1} reports={2}",run.ticks,peak,run.Sim.Reports.Count);
    }
}
