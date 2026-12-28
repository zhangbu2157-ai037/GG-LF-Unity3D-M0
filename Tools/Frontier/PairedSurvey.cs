using System;
using System.Globalization;
using System.IO;
using System.Linq;
using GeneGearSim.Canonical;
using A=GeneGearSim.Canonical.CampaignRun.Action;

static partial class Progression
{
    // Paired fresh starts. No prior technology, stage skips or manually inserted units.
    static void Tactics(uint sample,bool distinct=false)
    {
        foreach(var protocol in ResearchLedger.Protocols)
        foreach(var arm in protocol=="third" ? new[]{"base","bare","pulse","network","network-pulse"} : new[]{"base","bare"})
        {
            if (distinct && arm!=(protocol=="third" ? "pulse" : "bare")) continue;
            uint seed=distinct ? 2001u+(uint)Array.IndexOf(ResearchLedger.Protocols,protocol)*100u+sample-42 : sample;
            var run=SampleRules.Start(protocol,false,seed,new Deployment());
            var s=run.Sim;
            int visuals=0,audio=0;
            if (distinct)
            {
                s.Presented+=cue=>visuals++;
                s.Sound+=name=>audio++;
            }
            while (run.Active && run.ticks<60000)
            {
                if (arm=="network" || arm=="network-pulse")
                {
                    if (s.Motes.Count>0) run.Issue(A.Collect,id:s.Motes[0].Id);
                    Observers(run,arm=="network-pulse");
                }
                else
                {
                    Program.IssueOrders(run,protocol=="chaos" ? "cluster" : "base",arm=="base");
                    if (arm=="pulse" && run.ticks%10==0 && s.Enemies.Count>0)
                        run.Issue(A.Deploy,s.Enemies[0].Row,Math.Min(s.Cols-1,(int)s.Enemies[0].ColF),card:"emp_beacon");
                }
                if (s.Phase==SimPhase.Prep && s.PrepRemaining<2.5) run.Issue(A.EarlyStart);
                run.Step();
            }
            Require(!run.Active,"Unfinished tactics trial");
            if (distinct)
            {
                Require(visuals>0 && audio>0,"Missing active presentation "+protocol+" "+seed);
                journal.WriteLine($"{protocol} {seed} distinct, visuals {visuals}, sounds {audio}");
            }
            // Playback constructs a new simulation with neither presentation listener attached.
            Verify(run,run,protocol+" "+seed+" "+arm);
            Record(run,run.commands.Count,arm);
        }
        Console.WriteLine(distinct ? "Distinct batch "+(sample-41) : "Compared tactics on seed "+sample);
    }

    // A fixed infrastructure-only policy provides a control for the mixed policy and its three loadouts.
    static void Outpost(CampaignRun b)
    {
        var s=b.Sim;
        if (s.Motes.Count>0) b.Issue(A.Collect,id:s.Motes[0].Id);
        if (b.ticks%8!=0) return;
        for(int r=0;r<s.Rows;r++)
        {
            if (s.UnitCount("ark_oil")<3) b.Issue(A.Deploy,r,0,card:"ark_oil");
            if (r==3) b.Issue(A.Deploy,r,0,card:"space_accumulator");
            if (r==4) b.Issue(A.Deploy,r,0,card:"sym_amp");
            if (s.UnitCount("protocol_tower")==0) b.Issue(A.Deploy,r,1,card:"protocol_tower");
        }
        for(int col=1;col<=4;col++)
        for(int row=0;row<s.Rows;row++)
        {
            if (s.UnitAtCell(row,col)!=null) continue;
            if (s.Cells[row,col].Prion) b.Issue(A.Deploy,row,col,card:"purge_spore");
            b.Issue(A.Deploy,row,col,card:col==4 ? "ark_infantry" : col==3 ? "protocol_tower" : "observer");
        }
        if (s.Phase==SimPhase.Prep && s.PrepRemaining<2) b.Issue(A.EarlyStart);
    }

    // Use the unlocked campaign's research without changing it between arms. No simulated awards or carry-over.
    static void Survey(ResearchLedger ledger,int count,string root)
    {
        if (count<=0) return;
        using(var sheet=new StreamWriter(Path.Combine(root,"survey.csv")))
        {
            sheet.WriteLine("site,seed,policy,tool,pressure,initialTiles,result,cleared,core,ticks,commands,energy,leaks,kills,variants,covered,cargo,harvested,recovered,samples,overloads,burn,conversions,betrayals,passes,copies,linked,diagonal,stable,unsealed,dispersed");
            for(int n=0;n<count;n++)
            for(int i=0;i<Site.All.Length;i++)
            {
                uint seed=(uint)(101+n);
                for(int test=0;test<4;test++)
                {
                    int tool=test==0 ? 0 : test-2;
                    var plan=ledger.Prepare(i,tool);
                    Require(plan!=null,"Survey route "+i);
                    var b=SampleRules.Start("chaos",false,seed,plan);
                    var s=b.Sim;
                    int initial=s.PrionTotal;
                    for(int j=0;j<90000 && b.Active;j++)
                    {
                        if (test==0) Outpost(b); else Explore(b,ledger,false);
                        b.Step();
                    }
                    string tag=$"survey {i}/{seed}/{test}";
                    Require(!b.Active,"Timeout "+tag);
                    Verify(b,b,tag);
                    Require(s.Cargo.material<=s.CargoCapacity && s.CargoCapacity<=plan.Capacity &&
                        s.Cargo.harvested<=s.Cargo.material,"Material cap "+tag);
                    sheet.WriteLine(string.Join(",",i,seed,test==0 ? "outpost" : "mixed",tool,plan.pressure,initial,s.Phase,s.ClearedWave,
                        s.Core,b.ticks,b.commands.Count,s.Energy.ToString("F2"),s.StatLeaks,s.StatKills,s.StatStrains,s.PrionTotal,
                        s.Cargo.material,s.Cargo.harvested,s.Cargo.recovered,s.Cargo.SampleCount,s.StatOverloads,
                        s.OverloadDamage.ToString("F3"),s.StatConversions,s.StatBetrayals,s.StatCrossings,s.StatImages,
                        s.StatLinkedKills,s.StatDiagonalHits,s.StatStablePulses,s.StatUnsealed,s.StatPrionsCleared));
                    games++;
                }
                sheet.Flush();
                if (i==Site.All.Length-1) Console.WriteLine($"Survey seed {seed} verified in all sites");
            }
        }
    }
}
