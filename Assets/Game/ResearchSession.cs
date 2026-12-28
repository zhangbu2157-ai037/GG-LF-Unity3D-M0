using System;
using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    ResearchLedger ledger;
    int journalProfile;
    int departing=-1, chosenTool;
    double pendingOnline;
    CampaignSave Journal => Defender(profileId)[CampaignSave.FieldMode];
    bool OnExpedition => run!=null && run.Outside;

    bool SyncJournal()
    {
        if (journalProfile!=profileId || ledger==null)
        {
            chosenTool=0;
            focusUnit=0;
            ledger=Journal.Research();
            journalProfile=profileId;
            pendingOnline=0;
        }
        if (ledger==null) return false;
        if (chosenTool!=0 && !ledger.Has(chosenTool<0 ? "clean" : "culture")) chosenTool=0;
        bool changed=false;
        for(int i=0;i<ResearchLedger.Protocols.Length;i++)
        {
            var id=ResearchLedger.Protocols[i];
            var s=SaveFor(id,true);
            var first=SaveFor(id,false);
            if (s.Blocked || first.Blocked) continue;
            changed|=ledger.Observe(i,s.Best,first.Wins>0,s.Wins+s.Losses,s.LastCleared,s.Losses>0);
        }
        UpdateResearchTitle();
        return !changed || PersistJournal();
    }

    bool PersistJournal(CampaignRun start=null)
    {
        if (ledger==null || !Journal.UpdateResearch(ledger,start))
        {
            ledger=Journal.Research();
            return false;
        }
        pendingOnline=0;
        UpdateResearchTitle();
        return true;
    }

    void TickJournal()
    {
        if (journalProfile!=profileId || ledger==null || !ledger.outside || !Application.isFocused || !ledger.Spreading) return;
        double dt=Math.Min(1,Time.unscaledDeltaTime);
        pendingOnline+=dt;
        bool changed=ledger.Advance(dt);
        if (changed || pendingOnline>=30)
        {
            if (!PersistJournal() && status!=null) status.text="在线残留未保存，已保留旧记录";
            if (changed && deskOpen && !deskBattle) DrawDesk();
        }
    }
    void FlushJournal()
    {
        if (ledger!=null && profileId==journalProfile && pendingOnline>0) PersistJournal();
    }

    bool TryDepart(int site)
    {
        if (transitioning || !SyncJournal() || (!Journal.HasRun && !ledger.Open(site))) return false;
        departing=site;
        CloseDesk();
        EnterBattle("chaos");
        departing=-1;
        return screen==UiScreen.Battle;
    }

    bool CommitSortie(Extraction action,RetreatLoad? load=null)
    {
        if (!OnExpedition || resultSaved || !FinishSave() || !SyncJournal()) return false;
        bool won=sim.Phase==SimPhase.Won, lost=sim.Phase==SimPhase.Lost;
        if (load.HasValue && !sim.CurrentField) return false;
        if (!ledger.Settle(run.deployment,sim.Cargo,action,won,lost,sim.PrionTotal,sim.TraceCard,sim.TraceParts,sim.TraceHand,load))
            return false;
        string text=ledger.memory+"\n"+sim.MissionProgress()+"\n"+ResearchLedger.Assistant+"    过载 "+sim.StatOverloads+
            "    转化 "+sim.StatConversions+"    叛变 "+sim.StatBetrayals+"    继承 "+sim.StatInherited;
        if (Tips && sim.Reports.Count>0) text+="\n"+Adjutant.Debrief(sim.Reports,false);
        if (!Journal.Extract(run,ledger,text,run.Active))
        {
            ledger=Journal.Research();
            recap.text=Journal.Error ?? "未能结算，已保留原进度";
            return false;
        }
        ResultCommitted(text);
        UpdateResearchTitle();
        pendingOnline=0;
        return true;
    }

    bool AwaitExtraction()
    {
        if (resultSaved) return true;
        if (sim.Phase==SimPhase.Lost && !CanRecoverCargo) return CommitSortie(Extraction.Retreat);
        if (!Journal.Save(run)) { recap.text=Journal.Error; return false; }
        dirty=false;
        if (sim.Phase==SimPhase.Lost)
        {
            var value=new ExtractionPreview(sim.Plan,sim.Cargo,Extraction.Retreat,sim.PrionTotal,true);
            recap.text=$"失守残留 {value.Residue}    ·    现场素材 {sim.Cargo.material}    ·    样本 {sim.Cargo.SampleCount}"+
                "\n点按切换带回数量与样本。先返回可稍后结算。";
            return true;
        }
        recap.text="已守住节点   ·   素材 "+sim.Cargo.material+" / "+sim.CargoCapacity+"   ·   样本 "+sim.Cargo.SampleCount+
            "\n"+sim.MissionProgress()+"\n选择撤离方式，或先保存战场并返回。";
        return true;
    }
    void ChooseExtraction(Extraction choice,RetreatLoad? load=null)
    {
        if (!OnExpedition || !CommitSortie(choice,load)) return;
        CloseDesk(); EnterSelect();
    }

    bool CanRecoverCargo => sim.CurrentField && RetreatLoad.Available(sim.Plan,sim.Cargo);
    void OfferRetreat(VisualElement row)
    {
        // Rebuild from the current cargo on every entry. The player can cycle down
        // to zero, return to the menu without payment, or confirm this exact load.
        int limit=Math.Min(sim.Cargo.material,RetreatLoad.Capacity(sim.Plan));
        int amount=limit, index=0;
        var specimens=new List<RetreatLoad>();
        if (sim.Plan.Has("pack"))
            foreach(var sample in sim.Cargo.samples)
            {
                if (sample.left>0) specimens.Add(new RetreatLoad(0,sample.card,-1));
                if (sample.right>0) specimens.Add(new RetreatLoad(0,sample.card,1));
            }
        specimens.Add(new RetreatLoad(0));
        Button matter=null, specimen=null, confirm=null;
        matter=DeskButton(row,"",()=>{ amount=amount>0 ? amount-1 : limit; Refresh(); },false,0);
        specimen=DeskButton(row,"",()=>{ index=(index+1)%specimens.Count; Refresh(); },false,0);
        confirm=DeskButton(row,"",()=>{
            var pick=specimens[index];
            ChooseExtraction(Extraction.Retreat,new RetreatLoad(amount,pick.Card,pick.Hand));
        },true,0);
        matter.name="EvacuationMatter"; specimen.name="EvacuationSample"; confirm.name="Evacuate";
        matter.SetEnabled(limit>0);
        specimen.SetEnabled(specimens.Count>1);
        foreach(var button in new[]{matter,specimen,confirm})
        {
            button.style.height=button.style.minHeight=54;
            button.style.whiteSpace=WhiteSpace.Normal;
        }
        void Refresh()
        {
            var pick=specimens[index];
            matter.text=$"素材  {amount} / {limit}"+(limit>0 ? "\n点击切换" : "");
            specimen.text=pick.Hand!=0 ? Workshop.Name(pick.Card)+"\n"+Workshop.HandName(pick.Hand)+" × 1" :
                specimens.Count>1 ? "不带样本\n点击切换" : sim.Plan.Has("pack") ? "暂无样本" : "样本格未扩容";
            confirm.text=amount==0 && pick.Hand==0 ? "空手撤离" : "确认撤离";
        }
        Refresh();
    }

    readonly Button[] exitChoices=new Button[3];

    void SetupResultButtons(VisualElement root)
    {
        exitOptions=DeskRow(root);
        void Add(Extraction choice)
        {
            var b=MenuAction(exitOptions,"",()=>ChooseExtraction(choice),choice==Extraction.Clean);
            b.style.flexBasis=0; b.style.flexGrow=1; b.style.fontSize=15;
            b.style.height=b.style.minHeight=58;
            b.style.whiteSpace=WhiteSpace.Normal;
            b.name="Extract"+choice;
            exitChoices[(int)choice]=b;
        }
        Add(Extraction.Clean);
        Add(Extraction.Return);
        Add(Extraction.Cultivate);
        exitOptions.style.display=DisplayStyle.None;
        retreatOptions=DeskRow(root);
        retreatOptions.style.display=DisplayStyle.None;
    }
    VisualElement exitOptions, retreatOptions;
    Button pauseRestart;

    void ResultOptions()
    {
        again.style.display=OnExpedition ? DisplayStyle.None : DisplayStyle.Flex;
        retreatOptions.Clear();
        bool recover=OnExpedition && !resultSaved && sim.Phase==SimPhase.Lost && CanRecoverCargo;
        if (recover) OfferRetreat(retreatOptions);
        retreatOptions.style.display=recover ? DisplayStyle.Flex : DisplayStyle.None;
        bool choose=OnExpedition && sim.Phase==SimPhase.Won && !resultSaved;
        exitOptions.style.display=choose ? DisplayStyle.Flex : DisplayStyle.None;
        if (!choose) return;
        for(int i=0;i<exitChoices.Length;i++)
        {
            var choice=(Extraction)i;
            var value=new ExtractionPreview(sim.Plan,sim.Cargo,choice,sim.PrionTotal);
            int added=value.Matter-sim.Cargo.material;
            string name=choice==Extraction.Clean ? "清理后撤离" : choice==Extraction.Return ? "直接撤离" :
                added>0 ? "加重  +"+added : "加重  ·  已满";
            exitChoices[i].text=name+"\n残留 "+value.Residue;
        }
    }
}
