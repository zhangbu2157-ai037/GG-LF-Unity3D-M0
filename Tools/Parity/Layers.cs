using System;
using System.IO;
using System.Linq;
using System.Globalization;
using GeneGearSim.Canonical;
using A=GeneGearSim.Canonical.CampaignRun.Action;

// Six independent player choices in a fixed mission. Only the enemy baseline needs a test build switch.
// The archive fixture belongs to this executable. Never modify a player's data or a running battle.
static class LayerCheck
{
    const int Gear=1, Research=2, Fusion=4, Portals=8, Gravity=16, Matrix=32;
    static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }

    static Deployment Prepare(int mask)
    {
        // A returning player has visited the first site and stored samples.
        var ledger=new ResearchLedger { matter=12 };
        for(int i=0;i<3;i++) ledger.Observe(i,10,true,1,10,true);
        ledger.sites[0].clears=1;
        ledger.book.Add(new Specimen{card="sprout",left=1,right=1});
        if ((mask&Research)!=0)
            Check(ledger.Learn("blueprint") && ledger.Learn(Workshop.GeneShop) && ledger.Learn("frame_g"),"research");
        if ((mask&Fusion)!=0) Check(ledger.Unlock("sprout",-1) && ledger.Unlock("sprout",1),"antibodies");
        var departure=ledger.Prepare(1);
        Check(departure!=null && ledger.Valid(),"departure");
        departure.BaseRoster=(mask&Matrix)==0;
        return departure;
    }

    static string Run(int mask)
    {
        bool On(int layer) => (mask&layer)!=0;
        var b=SampleRules.Start("chaos",false,42,Prepare(mask));
        var s=b.Sim;
        bool Put(string id,int r,int c) => b.Issue(A.Deploy,r,c,card:id);
        Check(Put("ark_oil",0,0) && Put("sym_amp",4,0) && Put("sprout",4,1),"foundation");
        string gene=s.Warehouse.First(x=>Workshop.Side(x)=="G");
        string item=s.Warehouse.First(x=>Workshop.Side(x)=="M");
        var print=new Blueprint {card="sym_amp",parts={item}};
        if (On(Gear))
        {
            bool equipped=On(Research) ? b.Assemble(print,4,0)==1 : b.Issue(A.Equip,4,0,card:item);
            Check(equipped && s.UnitAtCell(4,0).Stability<100,"gear");
        }
        if (On(Fusion))
            Check(b.Issue(A.Equip,4,1,card:gene) && b.Issue(A.AdvanceBlight,id:s.UnitAtCell(4,1).Id),"fusion");
        Check((s.Slot(Workshop.GeneShop)!=null)==On(Research),"shop prerequisite");
        if (On(Research)) Check(Put(Workshop.GeneShop,3,1),"workshop");
        if (On(Portals))
        {
            foreach(var p in s.Ports.ToArray()) Check(b.Issue(A.LinkGate,1,0,p.Node.Id),"pair");
            Check(Put(Workshop.Mirror,1,1),"shard");
        }
        bool connected=false, bent=false, gravity=false, dual=false;
        int maxVariants=0;
        while (b.Active && b.ticks<30000)
        {
            connected|=s.OpenGates==2;
            bent|=s.Mirrors.Any(seg=>seg.Diagonal);
            dual|=s.Units.Any(u=>u.CardId=="sprout" && u.Fused && u.Lock==2);
            if (s.Motes.Count>0) b.Issue(A.Collect,id:s.Motes[0].Id);
            if (b.ticks%10==0)
            {
                if (s.UnitCount("ark_oil")<3) foreach(int row in new[]{1,2}) if (Put("ark_oil",row,0)) break;
                if (On(Research) && s.StatForges==0)
                {
                    var shop=s.Units.Find(u=>u.CardId==Workshop.GeneShop);
                    if (shop!=null && shop.Jobs.Count==0) b.Issue(A.Fabricate,id:shop.Id,card:"frame_g");
                }
                if (On(Gravity) && !gravity)
                {
                    if (s.Energy>=500 && s.Cells[1,1].Prion) Put("purge_spore",1,1);
                    gravity=Put("gravity_controller",1,1);
                }
                else foreach(int row in new[]{2,3,0,1,4}) if (Put("observer",row,2)) break;
                if (s.Enemies.Count>3)
                {
                    var first=s.Enemies.First();
                    Put("ark_barrage",first.Row,(int)Math.Min(first.ColF,s.Cols-1));
                }
            }
            b.Step();
            maxVariants=Math.Max(maxVariants,s.StatStrains);
        }
        if (b.Active)
            throw new InvalidDataException("not terminal at wave "+s.ActiveWaveId+", tick "+b.ticks+" : "+
                string.Join(", ",s.Enemies.Take(6).Select(e=>e.TypeId+"#"+e.Id+" "+e.PosRow.ToString("0.00")+
                    "/"+e.ColF.ToString("0.00")+" hp="+e.Hp+" attacks="+e.Signals.Attacks+" advance="+e.CloseAfterMiss)));
        var watch=b.Watch("chaos",false);
        Check(watch!=null,"watch");
        while(!watch.Done) Check(watch.Advance(),"command at "+watch.Battle.ticks);
        var r=watch.Battle.Sim;
        Check(!watch.Diverged && r.Phase==s.Phase && r.RngState==s.RngState &&
            s.Core==r.Core && s.Energy==r.Energy && r.StatKills==s.StatKills &&
            r.StatOverloads==s.StatOverloads && r.StatConversions==s.StatConversions && r.StatForges==s.StatForges &&
            r.StatCrossings==s.StatCrossings && r.StatImages==s.StatImages && r.StatStrains==s.StatStrains &&
            WaveReport.Pack(s.Reports)==WaveReport.Pack(r.Reports),"replay");
        Check(dual==On(Fusion),"dual lock");
        Check(connected==On(Portals),"channel");
        Check(gravity==On(Gravity),"gravity");
        Check(bent==(On(Portals) && On(Gravity)),"bend");
        Check((maxVariants>0)==On(Matrix),"variants");
        return string.Join(",",mask,b.ticks,b.commands.Count,s.Phase,s.ClearedWave,s.Core,s.Energy,s.StatModsInstalled,
            s.StatForges,s.StatConversions,s.StatCrossings,s.StatImages,gravity?1:0,bent?1:0,s.StatStrains,"verified");
    }
    static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int wanted=int.Parse(args[1]),count=0;
        File.WriteAllText(Path.ChangeExtension(args[0],".rules"),SampleRules.Version);
        using(var output=new StreamWriter(args[0]))
        {
            output.WriteLine("mask,ticks,commands,phase,cleared,core,energy,mods,forges,conversions,crossings,images,gravity,bend,variants,playback");
            for(int i=0;i<64;i++)
            {
                if (wanted!=-1 && wanted!=i) continue;
                try {
                    string line=Run(i); output.WriteLine(line); output.Flush(); count++;
                    if (wanted!=-1 || i%8==7) Console.WriteLine(line);
                }
                catch(Exception e) { throw new InvalidDataException("Mask "+i+": "+e.Message,e); }
            }
        }
        Console.WriteLine("PASS runs={0} replays={0}",count);
    }
}
