using System;
using GeneGearSim.Canonical;

// Run actual fixed steps. Inflate the core for survival and extend preparation
// to cross the old replay limit without requiring thousands of late-game waves.
static class Stress
{
    static CampaignRun Resume(CampaignRun run)
    {
        var copy = new CampaignRun(run.faction,true,run.seed) {
            rules = run.rules, deployment = run.deployment,
            checkpoint = run.checkpoint, checkpointTick = run.checkpointTick, ticks = run.ticks
        };
        copy.commands.AddRange(run.commands);
        if (!copy.Restore(run.faction,true) || copy.Sim.Modern!=run.Modern || copy.Sim.ClearedWave!=run.Sim.ClearedWave ||
            copy.Sim.Rows!=run.Sim.Rows || copy.Sim.Cols!=run.Sim.Cols || copy.Sim.RngState!=run.Sim.RngState ||
            copy.Sim.MoteRngState!=run.Sim.MoteRngState || copy.Sim.NextEntityId!=run.Sim.NextEntityId ||
            copy.Sim.StatKills!=run.Sim.StatKills || copy.Sim.Motes.Count!=run.Sim.Motes.Count ||
            copy.Sim.Core!=run.Sim.Core || copy.Sim.Energy!=run.Sim.Energy) throw new Exception("Resume failed at "+run.ticks);
        return copy;
    }

    static void Main(string[] args)
    {
        Exercise(new CampaignRun("chaos",true,42));
        if (args.Length>0 && args[0]=="1")
            foreach(string faction in ResearchLedger.Protocols)
                Exercise(CampaignRun.Start(faction,true,42,new Deployment()));
    }

    static void Exercise(CampaignRun run)
    {
        Console.WriteLine("{0} {1}",run.faction,run.rules);
        run.Sim.Core = run.Sim.CoreMax = 1e10;
        int peak = 0;
        for (int i=0; i<100; i++)
        {
            run.Sim.PrepRemaining = 1000;
            int from=run.ticks;
            while (run.Active && run.Sim.ClearedWave == i)
            {
                run.Step();
                if (run.ticks-from>50000) throw new Exception("Stuck at wave "+(i+1));
            }
            if (!run.Active || run.checkpointTick != run.ticks || run.commands.Count != 0)
                throw new Exception("Missing checkpoint at "+run.ticks);
            if (run.Modern && i>=86 && (run.Sim.Rows!=15 || run.Sim.Cols!=15))
                throw new Exception("Final board not reached at "+(i+1));
            peak = Math.Max(peak,run.checkpoint.Length);
            run = Resume(run);
            if (i%10 == 9) Console.WriteLine("wave={0} ticks={1} chars={2}",i+1,run.ticks,run.checkpoint.Length);
        }
        if (!run.Issue(CampaignRun.Action.EarlyStart)) throw new Exception("Cannot start wave");
        for (int i=0;i<75;i++) run.Step();
        var restored = Resume(run);
        int start=run.ticks;
        while (run.Active && run.Sim.ClearedWave == 100)
        {
            run.Step(); restored.Step();
            if (run.ticks-start>50000) throw new Exception("Stuck at wave 101");
        }
        if (run.ticks <= CampaignRun.MaxTicks || run.Sim.ClearedWave != 101 ||
            run.checkpoint != restored.checkpoint || restored.Sim.Reports.Count != 32)
            throw new Exception("Diverged after restore");
        Console.WriteLine("PASS ticks={0} peakBase64Chars={1} reports={2}",run.ticks,peak,run.Sim.Reports.Count);
    }
}
