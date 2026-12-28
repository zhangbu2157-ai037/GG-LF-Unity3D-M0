using System;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    Label fieldNote;
    float nextRead;
    void BuildNotice(VisualElement spacer)
    {
        fieldNote=new Label { name="FieldNote", pickingMode=PickingMode.Ignore };
        fieldNote.style.position=Position.Absolute;
        fieldNote.style.bottom=9;
        fieldNote.style.left=12;
        fieldNote.style.maxWidth=Length.Percent(72);
        fieldNote.style.fontSize=15;
        fieldNote.style.whiteSpace=WhiteSpace.Normal;
        fieldNote.style.color=GoldInk;
        fieldNote.style.backgroundColor=Ink;
        fieldNote.style.borderLeftColor=GoldInk;
        fieldNote.style.borderLeftWidth=3;
        fieldNote.style.display=DisplayStyle.None;
        Inset(fieldNote,10,6);
        spacer.Add(fieldNote);
    }

    void UpdateNotice()
    {
        if (fieldNote==null) return;
        if (screen!=UiScreen.Battle || transitioning || paused || watching!=null || sim==null || !sim.Modern ||
            sim.Phase==SimPhase.Won || sim.Phase==SimPhase.Lost || deskOpen)
        {
            if (fieldNote.style.display.value!=DisplayStyle.None) fieldNote.style.display=DisplayStyle.None;
            return;
        }
        if (Time.unscaledTime<nextRead) return;
        nextRead=Time.unscaledTime+.2f;
        string note=Tips ? Adjutant.Front(sim) : "";
        if (note.Length>0) fieldNote.text=ResearchLedger.Assistant+"    "+note;
        fieldNote.style.display=note.Length==0 ? DisplayStyle.None : DisplayStyle.Flex;
    }

    Label spreadClock;
    int shownSeconds=-1, shownProfile;
    void BuildSpreadClock(VisualElement root)
    {
        spreadClock=new Label { name="SpreadClock",pickingMode=PickingMode.Ignore };
        spreadClock.style.position=Position.Absolute;
        spreadClock.style.right=12;
        spreadClock.style.height=22;
        spreadClock.style.fontSize=15;
        spreadClock.style.unityTextAlign=TextAnchor.MiddleRight;
        spreadClock.style.color=Coral;
        spreadClock.style.backgroundColor=Ink;
        spreadClock.style.paddingLeft=spreadClock.style.paddingRight=6;
        root.Add(spreadClock);
        RefreshSpreadClock();
    }

    // This belongs to the active profile. It is independent of the optional combat tips.
    void RefreshSpreadClock()
    {
        if (spreadClock==null) return;
        int left=journalProfile==profileId && ledger!=null ? ledger.SpreadCountdown : 0;
        if (left!=shownSeconds || profileId!=shownProfile)
        {
            shownSeconds=left; shownProfile=profileId;
            string remaining=DisplayTime(left);
            deskEntry.text=left>0 ? "研发实验室   /   蔓延 "+remaining : "研发实验室   /   灰腐探索";
            deskEntry.style.borderBottomColor=deskEntry.style.color=left>0 ? Coral : Mint;
            spreadClock.text=left>0 ? Adjutant.Lawn(profileId)+"    灰腐传播   "+remaining : "";
            status.EnableInClassList("reserve-clock",left>0);
            if (left==0) spreadClock.style.display=DisplayStyle.None;
        }
        if (left==0) return;
        bool overlay=deskOpen || archiveOpen || paused || reviewLayer.style.display.value==DisplayStyle.Flex;
        bool visible=watching==null && !transitioning && (screen==UiScreen.Battle || overlay);
        var display=visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (spreadClock.style.display.value!=display) spreadClock.style.display=display;
        if (!visible) return;
        var root=spreadClock.parent;
        if (root[root.childCount-1]!=spreadClock) spreadClock.BringToFront();
        int bottom=overlay ? 1 : 8;
        if (spreadClock.style.bottom.value.value!=bottom) spreadClock.style.bottom=bottom;
    }

    void UpdateResearchTitle()
    {
        if (deskEntry==null) return;
        RefreshSpreadClock();
        if (profileButton!=null)
        {
            string name=Adjutant.Name(ledger,profileId);
            profileButton.text="档案   "+name;
            profileButton.style.width=Mathf.Max(184,88+name.Length*20);
        }
        RefreshProtocolTitle();
    }

    void IdentityOptions()
    {
        if (ledger==null) return;
        var id=DeskInfo(deskBody,"守备者    /    草坪 "+Adjutant.Lawn(profileId),
            "1 至 8 个汉字、字母或数字。三个本地档案的名字各自唯一。",Mint);
        var field=new TextField { name="DefenderName",maxLength=8 };
        field.value=Adjutant.Name(ledger,profileId);
        field.style.minWidth=176; field.style.height=38; field.style.fontSize=16;
        id.Add(field);
        DeskButton(id,"保存名字",()=>{
            if (!Adjutant.AcceptName(field.value,out var name)) { deskNote.text="请输入 1 至 8 个汉字、字母或数字。"; return; }
            for(int i=1;i<=CampaignSave.ProfileCount;i++)
            {
                if (i==profileId) continue;
                var other=Adjutant.Name(Defender(i)[CampaignSave.FieldMode].ResearchSummary(),i);
                if (string.Equals(name,other,StringComparison.OrdinalIgnoreCase))
                { deskNote.text="此名字已有守备者使用。"; return; }
            }
            ledger.callSign=name;
            if (!PersistJournal()) { deskNote.text="未能写入，请检查档案状态。"; return; }
            field.value=name;
            deskNote.text="已保存至草坪 "+Adjutant.Lawn(profileId);
            UpdateResearchTitle();
        },false,112).name="SaveName";
    }
}
