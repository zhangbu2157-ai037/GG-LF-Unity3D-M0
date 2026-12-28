// Compiled into the two isolated upgrade probes only. They share a unique product directory.
using System;
using System.Collections;
using System.IO;
using GeneGearSim.Canonical;
using UnityEngine;

public sealed partial class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ProbeUpgrade()
    {
        if (!Application.productName.StartsWith("UpgradeQA-",StringComparison.Ordinal))
        {
            Application.Quit(8);
            return;
        }
        Application.runInBackground=true;
        var bootstrap=FindAnyObjectByType<GameBootstrap>();
        bootstrap.StartCoroutine(bootstrap.VerifyUpgrade());
    }
    static void Demand(bool yes,string description)
    {
        if (!yes) throw new InvalidDataException(description);
    }

    static string Summary(CampaignRun r)
    {
        var result=string.Join("/",r.rules,r.seed,r.ticks,r.checkpointTick,r.commands.Count,r.Sim.ClearedWave,
            r.Sim.Rows,r.Sim.Cols,r.Sim.Core,r.Sim.Energy.ToString("R",System.Globalization.CultureInfo.InvariantCulture),
            r.Sim.Units.Count,r.Sim.Enemies.Count,r.Sim.Projectiles.Count,r.Sim.NextEntityId,
            r.Sim.StatKills,r.Sim.RngState,r.Sim.MoteRngState);
        if (r.checkpointTick>0) result+="/snapshot="+BitConverter.ToInt32(Convert.FromBase64String(r.checkpoint),0);
#if WITH_SIDE_GATES
        foreach(var port in r.Sim.Ports)
        {
            var target=r.Sim.Other(port);
            result+="/"+port.Node.Id+":"+port.Number+":"+port.Edge+":"+port.Flow+":"+port.Online+
                ":"+port.RetuneAt.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+
                "->"+(target==null ? "-" : target.Node.Id+":"+target.Edge);
        }
        foreach(var u in r.Sim.Bench)
            for(int i=0;i<4;i++)
                if (u.SideGate(i) is EdgePortal p)
                    result+="/reserve:"+u.Id+":"+p.Number+":"+p.Edge+":"+p.Flow+":"+
                        p.RetuneAt.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
#elif WITH_DIRECTED
        foreach (var p in r.Sim.Ports)
            result+="/"+p.Node.Id+":"+p.Number+":"+p.Edge+":"+p.Node.Flow+"->"+(r.Sim.Other(p)?.Node.Id ?? 0);
#endif
        return result;
    }

    void CheckSlot(int slot,string mode,CampaignRun expected)
    {
        var save=Defender(slot)[mode];
        // The original player records what continuing this very file should produce.
        var path=Path.Combine(Application.persistentDataPath,"Expected-"+slot+"-"+mode+".txt");
#if CURRENT_PLAYER
        var stages=File.ReadAllLines(path);
        Demand(save.HasRun,"missing "+mode);
        Demand(save.TryResume(out var b,out _) && !save.NeedsRecovery,"resume "+mode);
        Demand(stages[0]==Summary(b),"old rule playback "+stages[0]+" vs "+Summary(b));
        for(int j=0;j<45;j++) b.Step();
        Demand(stages[1]==Summary(b),"old continuation "+stages[1]+" vs "+Summary(b));
        Demand(save.Save(b),"resave "+mode);
        var reloaded=new CampaignSave(Path.Combine(Application.persistentDataPath,"Campaigns"),slot,mode);
        Demand(reloaded.TryResume(out var fresh,out _) && stages[1]==Summary(fresh),
            "resume after upgrade "+mode);
        if (mode==CampaignSave.FieldMode)
            Demand(fresh.Outside && fresh.Sim.OpenGates==2 && reloaded.Research()?.serial==fresh.deployment.serial,
                "lost research or active route");
        Debug.Log("UPGRADE read "+slot+" "+mode+" "+Summary(fresh));
#else
        bool ready=!save.HasProgress;
#if WITH_FIELD
        if (mode==CampaignSave.FieldMode) ready=save.HasRun;
#endif
        Demand(ready && save.Save(expected),"initial write "+mode);
        Debug.Log("UPGRADE saved "+slot+" "+mode+" "+Summary(expected));
        var first=Summary(expected);
        for(int j=0;j<45;j++) expected.Step();
        File.WriteAllLines(path,new[]{first,Summary(expected)});
#endif
    }

#if WITH_SIDE_GATES
    void CheckSideGateSave(int slot)
    {
        var mode=CampaignSave.Mode("third",true);
#if CURRENT_PLAYER
        CheckSlot(slot,mode,null);
#else
        var tape=CampaignRun.Start("third",true,42,new Deployment());
        var field=tape.Sim;
        void Place(string card,int row,int col)
        {
            while (!tape.Issue(CampaignRun.Action.Deploy,row,col,card:card))
            {
                Demand(tape.Active && tape.ticks<4000,"deploy "+card+" "+field.LastError);
                if (field.Motes.Count>0) tape.Issue(CampaignRun.Action.Collect,id:field.Motes[0].Id);
                tape.Step();
            }
        }
        Place("space_accumulator",0,0);
        Place("protocol_tower",1,1);
        Place("space_accumulator",4,0);
        Place("protocol_tower",4,1);
        Place("gravity_controller",2,1);
        if (slot==3) Place("curvature_amp",2,0);
        int a=field.UnitAtCell(1,1).Id,b=field.UnitAtCell(4,1).Id;
        Demand(tape.Issue(CampaignRun.Action.LinkGate,1,0,a) && tape.Issue(CampaignRun.Action.LinkGate,1,0,b) &&
            tape.Issue(CampaignRun.Action.SideEntrance,2,1,a) && tape.Issue(CampaignRun.Action.SideExit,2,3,b),
            "four openings "+field.LastError);
        if (slot==2) Demand(tape.Issue(CampaignRun.Action.Recall,4,1),"bench a node");
        while (tape.checkpointTick==0 && tape.Active && tape.ticks<4000) tape.Step();
        // Slots 1/2 store the edges in a checkpoint. Slot 3 opens them after the snapshot.
        int schema=field.FieldRevision>=4 ? 7 : slot==3 ? 5 : 6;
        Demand(tape.Active && tape.checkpointTick>0 &&
            BitConverter.ToInt32(Convert.FromBase64String(tape.checkpoint),0)==schema,
            "edge snapshot version");
        Demand(field.OpenGates==(slot==1 ? 2 : slot==2 ? 0 : 4),"open endpoints");
        CheckSlot(slot,mode,tape);
#endif
    }
#endif

    void Cases()
    {
        for(int slot=1;slot<=3;slot++)
        {
            var active=new CampaignRun("plant",false,(uint)(71+slot));
            Demand(active.Issue(CampaignRun.Action.Deploy,0,0,card:"sym_amp") &&
                active.Issue(CampaignRun.Action.Deploy,0,1,card:"sprout") &&
                active.Issue(CampaignRun.Action.EarlyStart),"first wave");
            for(int i=0;i<160+slot;i++) active.Step();
            CheckSlot(slot,"plant",active);
            var endless=new CampaignRun("human",true,(uint)(95+slot));
            Demand(endless.Issue(CampaignRun.Action.Deploy,2,0,card:"ark_oil") &&
                endless.Issue(CampaignRun.Action.EarlyStart),"endless");
            while(endless.Active && endless.Sim.ClearedWave==0 && endless.ticks<30000) endless.Step();
            Demand(endless.Active && endless.checkpointTick>0,"endless checkpoint");
            Demand(endless.Issue(CampaignRun.Action.EarlyStart),"second wave");
            for(int i=0;i<110+slot;i++) endless.Step();
            CheckSlot(slot,CampaignSave.Mode("human",true),endless);
#if WITH_SPACE
            var laboratory=new CampaignRun("third",false,(uint)(123+slot),true);
            Demand(laboratory.Issue(CampaignRun.Action.EarlyStart),"experiment");
            for(int i=0;i<185+slot;i++) laboratory.Step();
            CheckSlot(slot,CampaignSave.LabMode,laboratory);
#endif
#if WITH_FIELD
#if CURRENT_PLAYER
            CheckSlot(slot,CampaignSave.Mode("chaos",true),null);
            CheckSlot(slot,CampaignSave.FieldMode,null);
#else
            var firstField=CampaignRun.Start("chaos",true,(uint)(141+slot),new Deployment());
            Demand(firstField.Issue(CampaignRun.Action.EarlyStart),"modern endless");
            while(firstField.Active && firstField.Sim.ClearedWave==0 && firstField.ticks<30000) firstField.Step();
            Demand(firstField.Active && firstField.checkpointTick>0,"modern snapshot");
            Demand(firstField.Issue(CampaignRun.Action.EarlyStart),"modern second wave");
            for(int i=0;i<110+slot;i++) firstField.Step();
            CheckSlot(slot,CampaignSave.Mode("chaos",true),firstField);
            var desk=new ResearchLedger{outside=true,matter=9,data=23};
            desk.sites[0].clears=1;
            var mission=CampaignRun.Start("chaos",false,(uint)(162+slot),desk.Prepare(1));
            Demand(Defender(slot)[CampaignSave.FieldMode].UpdateResearch(desk,mission),"save departure");
            var ports=mission.Sim.Ports.ToArray();
            Demand(ports.Length==2,"mission ports");
            for(int i=0;i<ports.Length;i++)
            {
                var action=CampaignRun.Action.LinkGate;
#if WITH_DIRECTED
                if (slot>1) action=i==slot-2 ? CampaignRun.Action.GateEntrance : CampaignRun.Action.GateExit;
#endif
                Demand(mission.Issue(action,slot,0,ports[i].Node.Id),"pair gates");
            }
            Demand(mission.Issue(CampaignRun.Action.EarlyStart),"start expedition");
            for(int i=0;i<100+slot;i++) mission.Step();
            CheckSlot(slot,CampaignSave.FieldMode,mission);
#endif
#endif
#if WITH_SIDE_GATES
            CheckSideGateSave(slot);
#endif
#if CURRENT_PLAYER
            var newMode=Defender(slot)["third"];
            var ledger=Defender(slot)[CampaignSave.FieldMode].Research();
            Demand(ledger!=null && newMode!=null && !newMode.HasProgress,"isolated new profile");
            var next=CampaignRun.Start("third",false,322,ledger.Prepare());
            Demand(next.Sim.TotalWaves==6 && newMode.Save(next) && newMode.TryResume(out var current,out _) &&
                current.rules==CampaignRun.FrontierRules && !current.endless,"new rules");
#endif
        }
    }
    IEnumerator VerifyUpgrade()
    {
        for (int j=0;j<12;j++) yield return null;
        bool ok=false;
        try
        {
            enabled=false;
            Cases();
            ok=true;
        }
        catch(Exception e) { Debug.LogException(e); }
        Debug.Log("UPGRADE complete="+ok+" product="+Application.productName);
        Application.Quit(ok ? 0 : 9);
    }
}
