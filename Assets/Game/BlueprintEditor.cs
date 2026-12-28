using System.Collections.Generic;
using System.Linq;
using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine.UIElements;

public sealed partial class GameBootstrap
{
    Blueprint blueprintDraft;
    bool resetBlueprint;

    void DiscardBlueprintDraft()
    {
        blueprintDraft=null;
        resetBlueprint=false;
    }

    void PrintsPage()
    {
        if (!ledger.Has("blueprint"))
        {
            DeskInfo(deskBody,"构筑蓝图尚未研发","在研发图纸中消耗 4 份模拟数据解锁。可提前配置结构、零件与标签，再到战场装配。",GoldInk);
            return;
        }
        if (blueprintDraft!=null) { EditBlueprint(); return; }
        DeskHeading("构筑蓝图    /    已保存 "+ledger.prints.Count+" 份",
            "每种单位可以保存一份配置。套用时使用战场库存。新局缺少结构或标签时，可预览开销并分配多座建筑制备。");
        var tabs=DeskRow(deskBody);
        for(int i=0;i<ResearchLedger.Protocols.Length;i++)
        {
            int index=i;
            var key=ResearchLedger.Protocols[i];
            DeskButton(tabs,GameData.Faction(key).Name,()=>{
                deskFilter=index; deskMessage=""; DrawDesk(true);
            },deskFilter==i,0).name="PrintGroup"+i;
        }
        var group=ResearchLedger.Protocols[deskFilter];
        foreach(var def in BattleManual.Cards().Where(card=>card.Kind=="unit" && card.Faction==group))
        {
            var current=ledger.prints.Find(p=>p.card==def.Id);
            var row=DeskInfo(deskBody,def.Name,current==null ? def.Role :
                Workshop.Topology(current.structure)+"    "+ModList(current.parts),current==null ? DeskEdge : Mint);
            row.Insert(0,IconElement(ArtMap.CardIcon(def.Id),42));
            DeskButton(row,current==null ? "新建蓝图" : "编辑蓝图",()=>{
                blueprintDraft=new Blueprint{card=def.Id,structure=current?.structure,
                    parts=current==null ? new List<string>() : new List<string>(current.parts)};
                resetBlueprint=false;
                deskMessage="保存前的修改只在草稿里。离开此页会丢弃草稿。";
                DrawDesk(true);
            },current!=null,104).name="Plan_"+def.Id;
        }
    }

    void EditBlueprint()
    {
        var draft=blueprintDraft;
        var def=Workshop.Card(draft.card);
        var saved=ledger.prints.Find(p=>p.card==draft.card);
        int g=draft.parts.Count(key=>Workshop.Side(key)=="G");
        int m=draft.parts.Count-g;
        int stability=Workshop.Stability(g,m);
        int hand=Workshop.Hand(g,m);
        var entry=ledger.book.Find(item=>item.card==draft.card);
        string matched=hand==0 ? "中性不转化" : entry!=null && entry.Has(hand) ?
            (entry.Has(-hand) ? "双锁匹配" : "单锁匹配") : "无对应抗体";
        bool overload=stability<=Workshop.Threshold;
        string risk=draft.OrderWarning();
        var header=DeskInfo(deskBody,def.Name+"    /    "+Workshop.Topology(draft.structure),
            $"{g}G {m}M    ·    {Workshop.HandName(hand)}    ·    {matched}    ·    基础稳定 {stability}"+
            (overload ? "    过载风险" : "")+"\n"+ModList(draft.parts)+
            (risk.Length>0 ? "\n"+risk : ""),overload || risk.Length>0 ? Coral : Mint);
        header.Insert(0,IconElement(ArtMap.CardIcon(draft.card),46));
        DeskButton(header,"返回列表",()=>{
            DiscardBlueprintDraft(); deskMessage=""; DrawDesk(true);
        },false,94).name="PrintBack";
        DeskButton(header,"保存蓝图",()=>{
            if (!ledger.SavePrint(draft)) { deskNote.text="请检查研发进度和槽位。"; return; }
            resetBlueprint=false;
            DeskChanged(true,"已保存 "+def.Name+" 蓝图。可在战场套用。");
        },true,94).name="PrintSave";

        void Refresh(string message)
        {
            resetBlueprint=false; deskMessage=message; DrawDesk();
        }
        DeskHeading("结构    /    选用已研发的槽位","槽位不足时，先取消对应零件。战场的相邻单位和外来干扰还会改变实际稳定性。");
        var structures=DeskRow(deskBody); structures.style.flexWrap=Wrap.Wrap;
        void Structure(string key,string title)
        {
            var button=DeskButton(structures,title,()=>{
                draft.structure=key;
                Refresh("已选 "+Workshop.Topology(key));
            },(draft.structure ?? "")==key,148);
            button.name="PrintFrame_"+key;
            button.SetEnabled((key=="" || ledger.Has(key)) && Workshop.Fits(key,g,m));
        }
        Structure("","标准  1G1M");
        foreach(var key in Workshop.Products) if (Workshop.Tier(key)>0)
            Structure(key,Workshop.Name(key).Replace(" · "," "));

        foreach(string side in new[]{"G","M"})
        {
            TextBlock(deskBody,side=="G" ? "G    共生谱系" : "M    方舟谱系",16,side=="G" ? Mint : PortalInk,10);
            var parts=DeskRow(deskBody); parts.style.flexWrap=Wrap.Wrap;
            foreach(string part in Workshop.Basic.Concat(Workshop.Products.Where(Workshop.IsTag)))
            {
                if (Workshop.Side(part)!=side) continue;
                bool selected=draft.parts.Contains(part);
                bool fits=Workshop.Fits(draft.structure,g+(side=="G" ? 1 : 0),m+(side=="M" ? 1 : 0));
                var button=DeskButton(parts,Workshop.Name(part),()=>{
                    if (selected) draft.parts.Remove(part); else draft.parts.Add(part);
                    Refresh(selected ? "已移除 "+Workshop.Name(part) : Workshop.Name(part)+"    "+Workshop.Effect(part,true,def));
                },selected,124);
                button.name="PrintPart_"+part;
                button.SetEnabled(ledger.Has(part) && (selected || fits));
            }
        }
        TextBlock(deskBody,"再点已选零件即可移除。暗色表示未研发或槽位不足。共生与方舟标签只能在混合协议嫁接。",14,Muted,10);
        var actions=DeskRow(deskBody);
        DeskButton(actions,"清空草稿",()=>{
            draft.parts.Clear(); draft.structure="";
            Refresh("只清空了草稿，已保存的蓝图保持不变。");
        },false,108).name="PrintClear";
        if (saved==null) return;
        DeskButton(actions,resetBlueprint ? "确认移除蓝图" : "免费重置",()=>{
            if (!resetBlueprint)
            {
                resetBlueprint=true; deskMessage="再次确认会移除这份蓝图，已装零件和已付订单不变。";
                DrawDesk(); return;
            }
            DiscardBlueprintDraft();
            DeskChanged(ledger.ResetPrint(draft.card),"已移除 "+def.Name+" 蓝图，未消耗资源。");
        },false,136).name="PrintReset";
        if (resetBlueprint) DeskButton(actions,"取消",()=>Refresh("已取消重置。"),false,80).name="PrintCancel";
    }
}
