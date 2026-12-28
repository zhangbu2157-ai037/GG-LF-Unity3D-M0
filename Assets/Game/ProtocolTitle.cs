using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    VisualElement titleLockup;
    Label gameTitle, titleStatus;

    void BuildProtocolTitle(VisualElement root)
    {
        titleLockup=new VisualElement { name="ProtocolTitle",pickingMode=PickingMode.Ignore };
        titleLockup.style.position=Position.Absolute;
        titleLockup.style.left=titleLockup.style.right=0;
        titleLockup.style.top=Length.Percent(10.7f);
        titleLockup.style.alignItems=Align.Center;
        root.Add(titleLockup);
        gameTitle=TextBlock(titleLockup,"草坪碎片",47,Color.white);
        gameTitle.style.letterSpacing=10;
        gameTitle.style.paddingLeft=10;
        gameTitle.style.unityFontStyleAndWeight=FontStyle.Bold;
        gameTitle.style.unityTextAlign=TextAnchor.MiddleCenter;
        gameTitle.style.textShadow=new TextShadow { offset=new Vector2(0,2),blurRadius=5,color=new Color(.015f,.035f,.04f,1) };
        titleStatus=TextBlock(titleLockup,"",17,Muted,-6);
        titleStatus.style.letterSpacing=1;
        titleStatus.style.textShadow=new TextShadow { offset=new Vector2(0,1),blurRadius=4,color=Color.black };
        titleStatus.style.unityTextAlign=TextAnchor.MiddleCenter;
    }

    void RefreshProtocolTitle()
    {
        if (titleLockup==null) return;
        int total=0, peak=0;
        bool active=journalProfile==profileId && ledger!=null;
        if (active)
        {
            foreach(var area in ledger.sites) total+=area.residue;
            peak=ledger.best[3];
        }
        float stain=Mathf.Clamp01(total/80f);
        var ivory=new Color(.985f,.923f,.76f);
        gameTitle.style.color=Color.Lerp(ivory,new Color(1,.53f,.43f),Mathf.Sqrt(stain));
        titleStatus.style.color=Color.Lerp(new Color(.81f,.92f,.88f),new Color(1,.82f,.69f),stain);
        string record="混沌纪录 "+peak+" 波";
        string trace=!active ? "记录不可用" : total>0 ? "灰腐残留 "+total : "草坪稳定";
        titleStatus.text=Adjutant.Lawn(profileId)+"    /    "+record+"    /    "+trace;
        if (factionWall!=null) factionWall.SetResidue(stain);
    }
}
