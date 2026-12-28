// Compile against Assets/Sim only. All changes to the experiment go through the player's command stream.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using GeneGearSim.Canonical;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

static class SpatialProbe
{
    enum Trial { Standard, Unpaired, NoMirror, NoGravity, MorePower, Rewire, NoReinforcements }
    static int matches, snapshots;
    static StreamWriter waves, paths, events;

    static void Require(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    static void Compare(CampaignRun live)
    {
        var replay = new CampaignRun("third",false,live.seed,true) {
            commands=new List<CampaignRun.Command>(live.commands), ticks=live.ticks
        };
        Require(replay.Restore("third",false,true),"Command rejected on restore");
        var a=live.Sim;
        var b=replay.Sim;
        Require(a.Lab.ReplayState()==b.Lab.ReplayState() && a.Phase==b.Phase && a.Core==b.Core &&
            a.Energy==b.Energy && a.StatKills==b.StatKills && a.StatLeaks==b.StatLeaks &&
            a.RngState==b.RngState && a.MoteRngState==b.MoteRngState &&
            WaveReport.Pack(a.Reports)==WaveReport.Pack(b.Reports),"Replay diverged at tick "+live.ticks);
        snapshots++;
    }

    static void Run(Trial trial,uint seed)
    {
        var run=new CampaignRun("third",false,seed,true);
        var s=run.Sim;
        var lab=s.Lab;
        string tag=$"{trial},{seed}";
        lab.Presented += e => events.WriteLine($"{tag},{s.ActiveWaveId},{s.Time:F3},{e.Kind},{e.Source},{e.Target},"+
            $"{e.Row:F4},{e.Col:F4},{e.EndRow:F4},{e.EndCol:F4},{lab.A.Number},{lab.B.Number},{lab.State}");
        void Issue(Order command,int row=0,int col=0,int id=0,string card=null)
        {
            Require(run.Issue(command,row,col,id,card),$"{tag} {command} {s.LastError}");
        }

        if (trial==Trial.Unpaired) Issue(Order.ConfigureGate,0,(int)CellEdge.East,2);
        if (trial==Trial.MorePower) Issue(Order.Deploy,0,0,card:"space_accumulator");
        if (trial==Trial.Rewire)
        {
            int id=lab.B.Node.Id;
            Issue(Order.Recall,lab.B.Node.Row,lab.B.Node.Col);
            Require(!lab.Linked && lab.Load==0,"Gate remained live after removal");
            Issue(Order.Redeploy,4,8,id);
            Issue(Order.SetCircuit,(int)LabCircuit.Gates,1);
            Issue(Order.ConfigureGate,0,(int)CellEdge.South,3);
            Compare(run);
            Issue(Order.ConfigureGate,1,(int)CellEdge.West,3);
            Issue(Order.ConfigureGate,0,(int)CellEdge.East,3);
        }
        int elapsed=0;
        bool rearmed=false;
        for (int i=0;i<5000 && run.Active;i++)
        {
            if (s.Phase==SimPhase.Prep)
            {
                elapsed=0;
                if (s.ActiveWaveId==2 && trial==Trial.NoMirror) Issue(Order.SetCircuit,(int)LabCircuit.Mirror,0);
                if (s.ActiveWaveId==3)
                {
                    if (trial==Trial.NoGravity) Issue(Order.SetCircuit,(int)LabCircuit.Gravity,0);
                    if (trial!=Trial.NoReinforcements) Issue(Order.Deploy,2,1,card:"observer");
                }
                Issue(Order.EarlyStart);
                Compare(run);
            }
            if (s.ActiveWaveId==3 && s.UnitCount("observer")==2 && s.GetCardAvailability("observer").Available)
                Issue(Order.Deploy,2,2,card:"observer");
            if (trial==Trial.Rewire && !rearmed && lab.LinkTripped && s.Energy>=4)
            {
                Issue(Order.SetCircuit,(int)LabCircuit.Gates,1);
                rearmed=true;
            }
            run.Step();
            elapsed++;
            if (elapsed==73 || elapsed==206 || s.Phase==SimPhase.Prep) Compare(run);
            foreach (var enemy in s.Enemies)
            {
                if (!enemy.Alive) continue;
                var image=lab.ImageOf(enemy.Id);
                s.FieldAcceleration(enemy.PosRow,enemy.ColF,enemy.Mass,out var pull,out _);
                paths.WriteLine($"{tag},{s.ActiveWaveId},{run.ticks},{s.Time:F3},{enemy.Id},{enemy.TypeId},"+
                    $"{enemy.Mass},{enemy.ComparisonPair},{enemy.PosRow:F6},{enemy.ColF:F6},{enemy.DriftRow:F6},"+
                    $"{pull:F6},{enemy.Transited},{image?.Row:F6},{lab.State},{lab.Load},{s.Energy:F4}");
            }
        }
        Require(!run.Active,"Stalled "+tag);
        Compare(run);
        var reports=WaveReport.Unpack(WaveReport.Pack(s.Reports));
        foreach (var report in reports)
        {
            var w=report.Spatial;
            Require(w!=null && w.EnergySpent+1e-7>=w.GateEnergy && w.PeakLoad<=6,"Invalid load "+tag);
            waves.WriteLine($"{tag},{report.Wave},{(report.Lost?"lost":"clear")},{report.EndCore},{report.EndEnergy:F2},"+
                $"{w.NumberA},{w.EdgeA},{w.NumberB},{w.EdgeB},{w.Crossings},{w.Route},{w.PeakLoad:F2},"+
                $"{w.EnergySpent:F3},{w.GateEnergy:F3},{w.PowerTrips},{w.NodeLosses},{w.MirrorTrips},"+
                $"{w.EnemyCopies},{w.MirrorShots},{w.LinkedKills},{w.ImagesLost},"+
                $"{w.LightCount},{w.LightShift/Math.Max(1,w.LightCount):F6},{w.HeavyCount},{w.HeavyShift/Math.Max(1,w.HeavyCount):F6}");
        }
        var first=reports[0].Spatial;
        Require(first.Crossings==(trial==Trial.Unpaired ? 0 : 3),"Route "+tag);
        if (trial==Trial.Unpaired) Require(first.GateEnergy==0,"Charged unmatched gates");
        if (trial==Trial.NoMirror) Require(reports[1].Spatial.EnemyCopies==0 && reports[1].Spatial.LinkedKills==0,"Phantom image");
        if (trial==Trial.NoGravity) Require(reports[2].Spatial.LightCount==0 && reports[2].Spatial.HeavyCount==0,"Phantom pull");
        if (trial==Trial.MorePower) Require(reports[2].Spatial.SafeClosures==0,"Unexpected shutdown");
        if (trial==Trial.Rewire) Require(first.NodeLosses==1 && rearmed,"Restart failed");
        if (trial==Trial.Standard)
        {
            var mirror=reports[1].Spatial;
            var field=reports[2].Spatial;
            Require(mirror.EnemyCopies>0 && mirror.MirrorShots>0 && mirror.LinkedKills>0,"Mirror "+tag);
            Require(s.Phase==SimPhase.Won && field.LightCount==2 && field.HeavyCount==2 &&
                field.LightShift>field.HeavyShift && field.HeavyShift>0,"Mass comparison "+tag);
            Require(field.PowerTrips==1 && field.MirrorTrips==1,"Safety "+tag);
        }
        matches++;
    }

    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using (waves=new StreamWriter(Path.Combine(args[0],"Waves.csv")))
        using (paths=new StreamWriter(Path.Combine(args[0],"Trajectories.csv")))
        using (events=new StreamWriter(Path.Combine(args[0],"Events.csv")))
        {
            waves.WriteLine("trial,seed,wave,outcome,core,energy,numberA,edgeA,numberB,edgeB,transits,lastRoute,peakLoad,spent,gateEnergy,gateTrips,nodeLosses,mirrorTrips,copies,shots,linkedKills,imagesLost,lightCount,lightShift,heavyCount,heavyShift");
            paths.WriteLine("trial,seed,wave,tick,seconds,id,type,mass,comparisonPair,row,col,rowSpeed,acceleration,transited,mirrorRow,gateState,load,energy");
            events.WriteLine("trial,seed,wave,seconds,event,source,target,row,col,endRow,endCol,numberA,numberB,gateState");
            foreach (Trial trial in Enum.GetValues(typeof(Trial)))
                foreach (uint seed in new uint[]{42,1741,6007}) Run(trial,seed);
        }
        Console.WriteLine($"PASS spatial matches={matches} replays={snapshots}");
    }
}
