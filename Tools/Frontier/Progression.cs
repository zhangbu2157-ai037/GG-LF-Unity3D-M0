using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GeneGearSim;
using GeneGearSim.Canonical;
using A=GeneGearSim.Canonical.CampaignRun.Action;

// Uses only accepted player orders and a fresh ledger. No direct state writes, grants or debug spawns.
// Retain a second complete tape in memory to independently check the endless prefix and the saved tail.
static partial class Progression
{
    static StreamWriter outcomes, waves, leaks, journal;
    static int games, checks;
    static void Require(bool pass,string message)
    {
        if (!pass) throw new InvalidDataException(message);
    }
    static string Counts<T>(Dictionary<string,T> map) => string.Join("|",map.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Select(p=>p.Key+"="+p.Value));
    static void Verify(CampaignRun recorded,CampaignRun source,string tag)
    {
        var cursor=recorded.Watch(source.faction,source.endless);
        Require(cursor!=null,"No playback "+tag);
        while(!cursor.Done) Require(cursor.Advance(),"Divergence "+tag+" tick "+cursor.Battle.ticks);
        var actual=cursor.Battle.Sim; var expected=source.Sim;
        Require(!cursor.Diverged && actual.RngState==expected.RngState && actual.Phase==expected.Phase &&
            actual.StatKills==expected.StatKills && actual.StatLeaks==expected.StatLeaks && actual.Core==expected.Core &&
            actual.Energy==expected.Energy && actual.Cargo.material==expected.Cargo.material &&
            actual.Cargo.SampleCount==expected.Cargo.SampleCount &&
            WaveReport.Pack(actual.Reports)==WaveReport.Pack(expected.Reports),"State mismatch "+tag);
        checks++;
    }
    static void Record(CampaignRun b,int inputs,string trial=null)
    {
        var s=b.Sim;
        string key=string.Join(",",trial ?? (b.Outside ? "site" : b.endless ? "endless" : "campaign"),b.faction,b.seed,b.deployment.site);
        outcomes.WriteLine(string.Join(",",key,s.Phase,s.ClearedWave,b.ticks,inputs,s.StatKills,s.StatLeaks,s.Core,s.Energy.ToString("F2"),
            s.Cargo.material,s.Cargo.SampleCount,s.Cargo.recovered,s.StatForges,s.StatModsInstalled,s.StatOverloads,
            s.StatConversions,s.StatBetrayals,s.StatStrains,s.StatCrossings,s.StatLinkedKills,s.StatFlips,s.RngState,s.OverloadDamage.ToString("F3"),
            s.StatDiagonalHits,s.StatStablePulses,s.StatUnsealed,s.Cargo.harvested,s.StatImages));
        foreach(var w in s.Reports)
        {
            var f=w.Field;
            waves.WriteLine(string.Join(",",key,w.Wave,w.Lost ? "lost" : "clear",w.Kills,w.StartCore,w.EndCore,w.Repair,w.EndEnergy.ToString("F2"),w.Breaches.Count,
                Counts(w.Initial),Counts(w.Surviving),Counts(w.Spawned),Counts(w.Remaining),Counts(w.Dealt),Counts(w.Taken),
                f.Overloads,f.Conversions,f.Betrayals,f.Variants,f.Stunned,f.Crossings,f.PeakLoad,f.Consumption.ToString("F2"),
                f.Copies,f.Linked,f.Lost,f.Flips,f.Fabricated,f.Installed,f.Recovered,f.Inherited,f.Cleansed,f.Burn.ToString("F3")));
            foreach(var hit in w.Breaches)
                leaks.WriteLine(string.Join(",",key,w.Wave,hit.Id,hit.Enemy,hit.Route,hit.Lane,hit.Seconds.ToString("F2"),
                    hit.Hp.ToString("F2"),hit.CoreLoss));
        }
        outcomes.Flush(); waves.Flush(); leaks.Flush();
        games++;
    }

    static void Observers(CampaignRun b,bool cast=true)
    {
        var s=b.Sim;
        if (b.ticks%10!=0) return;
        for(int r=0;r<s.Rows;r++) if(s.UnitCount("space_accumulator")<3)b.Issue(A.Deploy,r,0,card:"space_accumulator");
        for(int col=1;col<6;col++) for(int r=0;r<s.Rows;r++)
            b.Issue(A.Deploy,r,col,card:col==1 || col==5 ? "protocol_tower" : "observer");
        if(cast && s.Enemies.Count>0) b.Issue(A.Deploy,s.Enemies[0].Row,Math.Min(s.Cols-1,(int)s.Enemies[0].ColF),card:"emp_beacon");
    }

    static CampaignRun Play(ResearchLedger l,int index,uint seed,bool endless=false,int site=-1,StreamWriter advances=null)
    {
        string id=ResearchLedger.Protocols[index];
        Require(index!=3 || l.Mixed,"Locked protocol");
        var mission=l.Prepare(site,site>=0 && l.sites[site].failures>0 && l.Has("clean") ? -1 : 0);
        Require(mission!=null,"Locked site "+site);
        var b=SampleRules.Start(id,endless,seed,mission);
        var s=b.Sim;
        var tape=new List<CampaignRun.Command>();
        var seen=advances==null ? null : new HashSet<int>();
        for(int i=0;i<90000 && b.Active;i++)
        {
            int count=b.commands.Count;
            if (site>=0) Explore(b,l);
            else
            {
                // Stop reinforcing after ten cleared waves so the loss-dependent route can be tested.
                if (s.ClearedWave<10)
                {
                    if (index==2 && endless) Observers(b);
                    else Program.IssueOrders(b,index==3 ? "cluster" : "base");
                }
                if (s.Phase==SimPhase.Prep && s.PrepRemaining<2.5) b.Issue(A.EarlyStart);
            }
            for(int n=count;n<b.commands.Count;n++) tape.Add(b.commands[n]);
            b.Step();
            if (advances!=null)
                foreach(var e in s.Enemies)
                    if (e.AdvancingFire && seen.Add(e.Id))
                        advances.WriteLine($"{id},{seed},{s.ActiveWaveId},{b.ticks},{e.Id},{e.Variant},{e.Row+1},{e.ColF:F3}");
        }
        string tag=id+" "+seed+" "+(site>=0 ? "site "+site : endless ? "endless" : "first");
        Require(!b.Active,"Timeout "+tag+" W"+s.ActiveWaveId+" "+string.Join(" ",s.Enemies.Take(6).Select(x=>x.TypeId+"/"+x.Variant+"/"+x.Hp+"/"+x.ColF)));
        Verify(b,b,tag);
        if (endless && b.checkpointTick>0)
        {
            var full=SampleRules.Start(id,true,b.seed,mission);
            full.ticks=b.ticks; full.commands=tape;
            Verify(full,b,tag+" from zero");
        }
        Record(b,tape.Count);
        bool won=s.Phase==SimPhase.Won;
        if (site<0)
            l.Observe(index,endless ? s.ClearedWave : 0,!endless && won,endless ? l.resultCount[index]+1 : 0,s.ClearedWave,!won);
        else
        {
            Require(l.Settle(mission,s.Cargo,won ? Extraction.Clean : Extraction.Retreat,won,!won,
                s.PrionTotal,s.TraceCard,s.TraceParts,s.TraceHand),"Extraction "+tag);
            Require(!l.Settle(mission,s.Cargo,won ? Extraction.Clean : Extraction.Retreat,won,!won,0,null,null,0),"Repeated "+tag);
        }
        Require(l.Valid(),"Invalid ledger "+tag);
        journal.WriteLine($"{tag} {s.Phase} W{s.ClearedWave}   data {l.data} matter {l.matter} field {l.outside} tech {l.tech.Count} {l.memory}");
        journal.Flush();
        return b;
    }

    static void Explore(CampaignRun b,ResearchLedger l,bool saveBlueprint=true)
    {
        var s=b.Sim;
        if (s.Motes.Count>0) b.Issue(A.Collect,id:s.Motes[0].Id);
        if (b.ticks%8!=0) return;
        bool Put(string card,int row,int col) => b.Issue(A.Deploy,row,col,card:card);
        if (s.UnitCount("ark_oil")<3)
            foreach(int r in new[]{2,0,1,3,4}) if(Put("ark_oil",r,0)) break;
        if (s.UnitCount("sym_amp")==0)
            for(int r=4;r>=0;r--) if(Put("sym_amp",r,0)) break;
        if (s.UnitCount("space_accumulator")<1)
            for(int r=3;r>=0;r--) if(Put("space_accumulator",r,0)) break;
        if (s.Enemies.Count>0)
        {
            var group=s.Enemies.Where(x=>x.Alive && x.ColF<s.Cols-.25).OrderBy(x=>x.ColF).FirstOrDefault();
            if (s.Plan.site==8 && s.Slot("ark_barrage").Cooldown<=0 && s.Energy>=100 && group!=null)
            {
                // Compare the actual affected bodies, including reflections. Do not cast into an empty cell.
                double peak=-1; int rr=-1,cc=-1;
                for(int r=0;r<s.Rows;r++) for(int c=0;c<s.Cols;c++)
                {
                    var area=s.SpellArea(Workshop.Card("ark_barrage"),r,c);
                    double value=0;
                    foreach(var e in s.Enemies) if (e.Alive && s.AffectsEnemy(e,area))
                        value+=Math.Min(e.Hp,1000)*(1+1/Math.Max(1,e.ColF));
                    if (value>peak) { peak=value; rr=r; cc=c; }
                }
                if (peak>0) Put("ark_barrage",rr,cc);
            }
            else if (group!=null && s.Plan.site!=8) Put("ark_barrage",group.Row,Math.Max(0,(int)group.ColF));
        }
        for(int i=s.Corpses.Count-1;i>=0;i--)
        {
            var c=s.Corpses[i];
            if (s.Cells[c.Row,c.Col].Prion) Put("purge_spore",c.Row,c.Col);
            b.Issue(A.Salvage,c.Row,c.Col);
        }
        if (s.UnitCount("protocol_tower")==0) Put("protocol_tower",2,1);
        if (s.Plan.site==1 || s.Plan.site==7)
        {
            var shop=s.Units.Find(x=>x.CardId==Workshop.GeneShop);
            if (shop==null) Put(Workshop.GeneShop,3,1);
            else if (shop.DormantUntil>s.Time) b.Issue(A.Unseal,id:shop.Id);
            else if (s.StatForges==0 && shop.Jobs.Count==0) b.Issue(A.Fabricate,id:shop.Id,card:"frame_g");
        }
        if (s.Plan.site==1 && s.Ports.Count>=2 && s.OpenGates==0)
            foreach(var p in s.Ports.ToArray()) if(p.Number==0) b.Issue(A.LinkGate,1,0,p.Node.Id);
        if (s.Plan.site==5) Put("phase_anchor",2,4);
        if (s.Plan.site==6)
        {
            Put("ark_accel",0,4);
            foreach(int r in new[]{2,3,4}) if(Put("ark_sniper",r,2)) break;
        }
        if (s.Plan.site==8 && s.ClearedWave>=3)
        {
            // Spend excess energy on a late mixed defence. No modification of the wave, income or combat stats.
            if (s.Cells[2,5].Prion) Put("purge_spore",2,5);
            Put("gravity_controller",2,5);
            if (s.Energy>=1150 && s.Enemies.Count>7)
            {
                var leading=s.Enemies.Where(e=>e.Alive && e.ColF<s.Cols).OrderBy(e=>e.ColF).FirstOrDefault();
                if (leading!=null)
                {
                    int c=Math.Max(0,(int)leading.ColF);
                    Put("gravity_lens",leading.Row,c);
                    Put("emp_beacon",leading.Row,c);
                }
            }
            if (s.Energy>400) Put("phase_anchor",2,4);
        }
        if (s.Plan.site>=3 && s.Plan.site<=4)
        {
            Put("sprout",4,1);
            var u=s.UnitAtCell(4,1);
            if(u!=null && u.CardId=="sprout" && u.Parts.Count==0)
            {
                var print=l.prints.Find(x=>x.card=="sprout");
                if (print!=null) b.Assemble(print,u.Row,u.Col);
                if (u.Parts.Count==0)
                {
                    string part=s.Warehouse.Find(x=>Workshop.BasicPart(x) && Workshop.Side(x)=="G");
                    if (part!=null && b.Issue(A.Equip,4,1,card:part) && saveBlueprint) l.SavePrint(new Blueprint {card="sprout",parts=u.Parts});
                }
            }
            if(u!=null && !u.Fused && !u.Advancing && u.Hand!=0) b.Issue(A.AdvanceBlight,id:u.Id);
        }
        for(int col=1;col<5;col++)
        foreach(int r in new[]{0,4,1,3,2})
        {
            if(s.UnitAtCell(r,col)!=null) continue;
            if(s.Cells[r,col].Prion) Put("purge_spore",r,col);
            if(s.NarrowFront && col==2 && r>=2) continue;
            if(col==3) { Put("protocol_tower",r,col); continue; }
            if(col==4) { if(!(s.Plan.site==8 && r==2)) Put("ark_infantry",r,col); continue; }
            if(!Put("observer",r,col) && col==1) Put("ark_infantry",r,col);
        }
        if(s.PrepRemaining<2 && s.Phase==SimPhase.Prep)b.Issue(A.EarlyStart);
    }

    static void Traverse(ResearchLedger l)
    {
        Require(l.outside,"No field licence");
        foreach(var d in Discovery.All) if(d.Data>0) Require(l.Learn(d.Key),"Data "+d.Key);
        int forges=0, recovered=0, mutations=0;
        for(int n=0;n<Site.All.Length;n++)
        {
            var b=Play(l,3,(uint)(43+l.serial),false,n);
            for(int attempt=1;b.Sim.Phase==SimPhase.Lost && attempt<=2;attempt++)
            {
                Console.WriteLine($"Site {n+1} lost W{b.Sim.ActiveWaveId}, saved residue {l.sites[n].residue}; revisit {attempt}");
                Require(l.sites[n].failures==attempt,"Revisit not recorded");
                b=Play(l,3,(uint)(43+l.serial),false,n);
            }
            var s=b.Sim;
            Console.WriteLine($"Site {n+1} {s.Phase} core {s.Core} loot {s.Cargo.material} samples {s.Cargo.SampleCount} recovered {s.Cargo.recovered}");
            Require(s.Phase==SimPhase.Won && s.ClearedWave==Site.All[n].Waves,"Mission "+n);
            forges+=s.StatForges;
            recovered+=s.Cargo.recovered;
            mutations+=s.StatConversions;
            if (n==0) Require(l.Learn("frame_g"),"Workshop unlock");
            if (n==2)
            {
                Require(l.Unlock("sprout",-1),"Single lock");
                Require(l.Prepare().Immunity("sprout",-1)==-1,"Wrong handedness");
                Require(l.Unlock("sprout",1),"Double lock");
                Require(l.Prepare().Immunity("sprout",-1)==2,"Both hands");
            }
            if (n>=2) foreach(var d in Discovery.All) if(l.CanLearn(d)) l.Learn(d.Key);
        }
        Require(l.tech.Count==Discovery.All.Length && l.prints.Count>0 && forges>0 && recovered>0 && mutations>0,
            $"Integration data={l.tech.Count} prints={l.prints.Count} forged={forges} salvaged={recovered} mutated={mutations}");
        journal.WriteLine($"Complete, {forges} jobs {mutations} changes {recovered} recoveries {l.tech.Count} tech, {l.prints.Count} prints");
    }

    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int count=int.Parse(args[1]);
        string root=args[0];
        using(outcomes=new StreamWriter(Path.Combine(root,"games.csv")))
        using(waves=new StreamWriter(Path.Combine(root,"waves.csv")))
        using(leaks=new StreamWriter(Path.Combine(root,"leaks.csv")))
        using(journal=new StreamWriter(Path.Combine(root,"research.txt")))
        {
            const string key="mode,protocol,seed,site";
            outcomes.WriteLine(key+",result,cleared,ticks,commands,kills,leaks,core,energy,matter,samples,salvage,forged,installed,overloads,conversions,betrayals,variants,crossings,linked,flips,rng,overloadHp,diagonal,stable,unsealed,harvested,copies");
            waves.WriteLine(key+",wave,result,kills,startCore,endCore,repair,energy,leaks,initial,surviving,spawned,remaining,dealt,taken,overloads,conversions,betrayals,variants,stuns,crossings,peakLoad,load,copies,linked,lost,flips,forged,installed,parts,inherited,cleansed,overloadHp");
            leaks.WriteLine(key+",wave,id,enemy,route,lane,time,hp,loss");
            journal.WriteLine("Rules "+SampleRules.Version+" step "+CanonicalSimulation.DefaultStep+" runtime "+Environment.Version);
            if (args.Length>3 && args[3]=="3")
            {
                using(var advances=new StreamWriter(Path.Combine(root,"advances.csv")){AutoFlush=true})
                {
                    advances.WriteLine("protocol,seed,wave,tick,id,variant,lane,column");
                    for(uint seed=1;seed<=count;seed++)
                    {
                        // No learned upgrades. Six cleared waves per protocol unlock the mixed run.
                        var ledger=new ResearchLedger();
                        for(int i=0;i<4;i++) Play(ledger,i,seed,true,advances:advances);
                        Console.WriteLine($"Endless seed {seed}, best {string.Join("/",ledger.best)}");
                    }
                }
                Console.WriteLine($"Passed {games} games, {checks} replays");
                return;
            }
            for(uint seed=42;seed<42+count;seed++)
            {
                if (args.Length>3 && args[3]=="1") { Tactics(seed); continue; }
                if (args.Length>3 && args[3]=="2") { Tactics(seed,true); continue; }
                var l=new ResearchLedger();
                for(int i=0;i<4;i++)
                {
                    var first=Play(l,i,seed);
                    Require(first.Sim.TotalWaves==6,"First campaign length");
                    Play(l,i,seed,true);
                }
                Console.WriteLine($"Seed {seed}, best {string.Join("/",l.best)}, data {l.data}, field {l.outside}");
                if(seed==42) { Traverse(l); Survey(l,args.Length>2 ? int.Parse(args[2]) : 0,root); }
            }
            Console.WriteLine($"Passed {games} games, {checks} replays");
        }
    }
}
