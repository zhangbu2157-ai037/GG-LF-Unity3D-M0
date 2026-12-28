using System;
using System.Collections.Generic;
using System.Linq;
using GeneGearSim;
using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;
using Action = System.Action;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    static readonly Color DeskEdge=new Color(.16f,.36f,.37f), DeskPaper=new Color(.054f,.116f,.136f);
    VisualElement deskLayer, deskTabs;
    ScrollView deskBody;
    Label deskTitle, deskStock, deskNote;
    Button deskEntry, unitDesk;
    int deskTab, focusUnit, deskFilter;
    bool deskOpen, deskBattle;
    string deskMessage;
    const string TipsKey="gglf3d.tips";
    bool Tips => PlayerPrefs.GetInt(TipsKey+"."+profileId,1)!=0;

    static VisualElement DeskRow(VisualElement parent)
    {
        var row=new VisualElement();
        row.style.flexDirection=FlexDirection.Row;
        row.style.flexShrink=0;
        row.style.alignItems=Align.Center;
        parent.Add(row);
        return row;
    }
    static void Inset(VisualElement box,int x,int y)
    {
        box.style.paddingLeft=box.style.paddingRight=x;
        box.style.paddingTop=box.style.paddingBottom=y;
    }
    static Button DeskButton(VisualElement row,string label,Action click,bool accent=false,int width=126)
    {
        var btn=MenuAction(row,label,click,accent);
        btn.style.minHeight=38;
        btn.style.height=40;
        btn.style.fontSize=15;
        btn.style.marginTop=4;
        btn.style.marginBottom=4;
        btn.style.flexShrink=0;
        if (width>0) btn.style.width=width;
        else { btn.style.flexBasis=0; btn.style.flexGrow=1; }
        return btn;
    }
    static VisualElement DeskInfo(VisualElement body,string title,string text,Color accent)
    {
        var row=DeskRow(body);
        row.style.backgroundColor=DeskPaper;
        row.style.borderLeftColor=accent; row.style.borderLeftWidth=3;
        row.style.marginTop=8;
        Inset(row,14,10);
        var left=new VisualElement();
        left.style.flexGrow=1; left.style.flexBasis=0;
        left.style.minWidth=0; left.style.marginRight=10;
        row.Add(left);
        TextBlock(left,title,17,Color.white);
        if (!string.IsNullOrEmpty(text)) TextBlock(left,text,14,Muted,5);
        return row;
    }
    void BuildDesk(VisualElement root)
    {
        deskEntry=MenuAction(root,"研发实验室   /   灰腐探索",()=>OpenDesk(false));
        deskEntry.name="ResearchHub";
        deskEntry.style.position=Position.Absolute;
        deskEntry.style.top=18; deskEntry.style.left=Length.Percent(50);
        deskEntry.style.marginLeft=-123; deskEntry.style.width=246;
        deskEntry.style.borderBottomColor=Mint; deskEntry.style.borderBottomWidth=2;
        deskEntry.style.color=Mint;
        UpdateResearchTitle();
        unitDesk=DeskButton(inspector,"装配与指令",()=>{
            if (!CanInteract || selectedUnit==null) return;
            focusUnit=selectedUnit.Id;
            OpenDesk(true,Workshop.IsShop(selectedUnit.CardId) ? 1 : 0);
        },true,0);
        unitDesk.style.flexBasis=40; unitDesk.style.flexGrow=0;
        unitDesk.style.display=DisplayStyle.None;
        deskLayer=new VisualElement { name="ResearchDesk" };
        deskLayer.style.position=Position.Absolute;
        deskLayer.style.left=deskLayer.style.top=deskLayer.style.right=deskLayer.style.bottom=0;
        deskLayer.style.alignItems=Align.Center;
        deskLayer.style.justifyContent=Justify.Center;
        deskLayer.style.backgroundColor=new Color(.003f,.015f,.027f,.82f);
        deskLayer.style.display=DisplayStyle.None;
        root.Add(deskLayer);
        var sheet=new VisualElement();
        sheet.style.width=Length.Percent(94); sheet.style.maxWidth=1120;
        sheet.style.height=Length.Percent(92); sheet.style.maxHeight=764;
        sheet.style.borderTopColor=Mint; sheet.style.borderTopWidth=3;
        sheet.style.backgroundColor=Ink;
        Inset(sheet,22,16); deskLayer.Add(sheet);
        var head=DeskRow(sheet);
        deskTitle=TextBlock(head,"",24,Color.white);
        deskTitle.style.flexGrow=1;
        deskStock=TextBlock(head,"",16,GoldInk);
        deskStock.style.marginRight=14;
        var close=DeskButton(head,"返回   Esc",CloseDesk,false,112);
        close.name="DeskBack";
        deskTabs=DeskRow(sheet); deskTabs.style.marginTop=8;
        deskBody=new ScrollView(ScrollViewMode.Vertical) { name="DeskScroll" };
        deskBody.style.minHeight=0; deskBody.style.flexGrow=1; deskBody.style.flexBasis=0;
        deskBody.style.marginTop=8;
        deskBody.horizontalScrollerVisibility=ScrollerVisibility.Hidden;
        sheet.Add(deskBody);
        deskNote=TextBlock(sheet,"",15,Mint,10);
        deskNote.style.minHeight=22;
    }

    void OpenDesk(bool battle,int tab=0)
    {
        routeNode=0;
        if (transitioning || archiveOpen || (battle && (!run.Active || !run.Modern)) ||
            (battle ? screen!=UiScreen.Battle : screen!=UiScreen.Select)) return;
        if (!FinishSave()) return;
        if (!SyncJournal() && ledger==null && !battle) { ShowArchiveError(Journal.Error); return; }
        deskOpen=true; deskBattle=battle; deskTab=tab; deskFilter=0; deskMessage="";
        DiscardBlueprintDraft();
        if (battle && selectedUnit!=null) focusUnit=selectedUnit.Id;
        deskLayer.style.display=DisplayStyle.Flex;
        CancelDrag();
        DrawDesk(true);
    }
    void CloseDesk()
    {
        if (!deskOpen) return;
        if (!deskBattle && deskTab==6) deskBody.Clear();
        deskOpen=false;
        DiscardBlueprintDraft();
        deskLayer.style.display=DisplayStyle.None;
        blockPointerFrame=Time.frameCount; hudTimer=1; nextInspectorUpdate=0;
        if (factionWall!=null) factionWall.SetMixedUnlocked(IsFactionUnlocked("chaos"));
        if (deskBattle && dirty) SaveRun();
    }
    void DeskChanged(bool success,string msg)
    {
        deskMessage=success ? msg : "条件不足，未更改记录";
        if (success && !PersistJournal()) deskMessage=Journal.Error ?? "写入失败，已保留原记录";
        DrawDesk();
    }
    void DrawDesk(bool reset=false)
    {
        // The normal HUD update is suspended while this panel is open, but
        // issuing an order can still change the balance, inventory and cards.
        if (deskBattle) { hudTimer=1; UpdateHud(); }
        Vector2 offset=reset ? Vector2.zero : deskBody.scrollOffset;
        deskTabs.Clear(); deskBody.Clear();
        deskTitle.text=deskBattle ? (OnExpedition ? sim.Plan.Site.Name : "战地装配") : "研发实验室    /    "+Adjutant.Name(ledger,profileId)+"    ·    "+Adjutant.Lawn(profileId);
        deskStock.text=deskBattle ? $"能量  {sim.Energy:0}   ·   库存  {sim.Warehouse.Count}/{sim.WarehouseCap}" :
            $"模拟数据  {ledger.data}    素材  {ledger.matter}";
        string[] labels=deskBattle ? new[]{"手动装配","谱系制备","战场处理","空间调度","作战图鉴"} :
            new[]{"实验进度","研发图纸","灰腐探索","抗体样本","构筑蓝图","作战图鉴","设置"};
        for(int t=0;t<labels.Length;t++)
        {
            int index=t;
            var tab=DeskButton(deskTabs,labels[t],()=>{
                DiscardBlueprintDraft();
                deskTab=index; deskFilter=0; deskMessage=""; DrawDesk(true);
            },deskTab==index,0);
            tab.name="DeskTab"+t;
        }
        if (deskBattle)
        {
            if (deskTab==0) AssemblyPage();
            else if (deskTab==1) ProductionPage();
            else if (deskTab==2) RecoveryPage();
            else if (deskTab==3) NetworkPage();
            else FieldGuide();
        }
        else switch(deskTab)
        {
            case 0: ProgressPage(); break;
            case 1: ResearchPage(); break;
            case 2: MapPage(); break;
            case 3: ImmunityPage(); break;
            case 4: PrintsPage(); break;
            case 5: FieldGuide(); break;
            case 6: Preferences(); break;
        }
        deskNote.text=deskMessage;
        if (string.IsNullOrEmpty(deskMessage) && Tips)
            deskNote.text=ResearchLedger.Assistant+"   /   "+(deskBattle ? "查阅期间模拟暂停。装配和指令由你确认。" :
                !string.IsNullOrEmpty(ledger.memory) ? ledger.memory : "每个协议的无尽纪录增加一波，获得三份模拟数据。");
        deskBody.scrollOffset=offset;
        var numbers=deskBattle && deskTab==3 && routeNode!=0 ? deskBody.Q("RouteNumbers") : null;
        if (numbers==null)
        {
            deskBody.schedule.Execute(()=>deskBody.scrollOffset=offset);
            return;
        }
        // The new row has no bounds until the wrapping layout has run.
        void RevealNumbers(GeometryChangedEvent evt)
        {
            if (evt.newRect.height<=0) return;
            numbers.UnregisterCallback<GeometryChangedEvent>(RevealNumbers);
            deskBody.ScrollTo(numbers);
            numbers.schedule.Execute(()=>deskBody.ScrollTo(numbers));
        }
        numbers.RegisterCallback<GeometryChangedEvent>(RevealNumbers);
    }

    void DeskHeading(string title,string note)
    {
        TextBlock(deskBody,title,19,Mint,8);
        if (!string.IsNullOrEmpty(note)) TextBlock(deskBody,note,15,Muted,5);
    }
    void ProgressPage()
    {
        DeskHeading("阶段 0"+(ledger.Stage+1)+"    "+ResearchLedger.Stages[ledger.Stage],
            "首场六波，随后直接无尽。每次刷新协议纪录，按新增波数发放模拟数据。研发成果从下一场新对局开始生效。");
        for(int i=0;i<4;i++)
        {
            int bit=1<<i;
            string id=ResearchLedger.Protocols[i];
            string result=i==3 ? $"连续有效失守  {ledger.mixedStreak} / 3" :
                (ledger.failedMask&bit)!=0 ? "已记录有效失守" : "尚无有效失守";
            var row=DeskInfo(deskBody,GameData.Faction(id).Name+"    ·    "+((ledger.understood&bit)!=0 ? "已理解" : "待验证"),
                "无尽最高  "+ledger.best[i]+" 波    /    "+result,ProtocolColor(id));
            var go=DeskButton(row,NextEndless(id) ? "进入无尽" : "六波模拟",()=>{ CloseDesk(); EnterBattle(id); });
            go.SetEnabled(IsFactionUnlocked(id));
        }
        var skip=DeskInfo(deskBody,"协议理解    →    混合初步    →    灰腐试探",
            "三协议各通过六波，解锁混沌。混沌无尽守过十波完成混合教学。跳过本阶段须无尽纪录达 "+
            (ledger.Stage==0 ? 6 : 10)+" 波，消耗 6 数据。",GoldInk);
        if (ledger.Stage<2) DeskButton(skip,"跳过本阶段",()=>DeskChanged(ledger.Skip(),"已跳过实验阶段")).SetEnabled(ledger.CanSkip);
        DeskInfo(deskBody,ledger.outside ? "灰腐探索已开放" : "取得外出许可",
            "无尽守住至少十波后失守，记为一次有效失守。共生、方舟、观测各一次，或混沌连续三次。探索节点不可跳过。",Mint);
        var tips=DeskInfo(deskBody,"副官    /    "+ResearchLedger.Assistant,
            Tips ? Adjutant.Journal(ledger,profileId) : "提示已关闭，记录、预览和所有战斗操作仍可使用。",Muted);
        var badge=IconElement(ArtMap.Assistant,42);
        badge.style.marginRight=12;
        tips.Insert(0,badge);
        DeskButton(tips,Tips ? "关闭提示" : "开启提示",()=>{
            PlayerPrefs.SetInt(TipsKey+"."+profileId,Tips ? 0 : 1); PlayerPrefs.Save(); DrawDesk();
        }).name="AdjutantTips";
    }
    void ResearchPage()
    {
        DeskHeading("基因齿轮    /    永久研发","基础六件已开放。制备建筑使用模拟数据研发，结构和标签还需要从探索带回的灰腐素材。");
        foreach(var d in Discovery.All)
        {
            bool known=ledger.Has(d.Key);
            string cost=d.Data>0 ? d.Data+" 数据" : d.Matter+" 素材";
            string need=d.Requires!=null && !ledger.Has(d.Requires) ? "   ·   需要"+Workshop.Name(d.Requires) : "";
            var row=DeskInfo(deskBody,d.Title,d.Detail+need,known ? Mint : DeskEdge);
            var b=DeskButton(row,known ? "已研发" : cost,()=>DeskChanged(ledger.Learn(d.Key),"已研发 "+d.Title),!known && ledger.CanLearn(d));
            b.name="Tech_"+d.Key;
            b.SetEnabled(!known && ledger.CanLearn(d));
        }
    }
    void MapPage()
    {
        DeskHeading("外出节点  /  "+(ledger.outside ? "已获许可" : "尚未开放"),
            "残留达到 8 后，每在线 180 秒向相邻节点传播 2 点。离线停计。失守时记录改造单位的错齿痕迹，最多三道。");
        if (!ledger.outside) { TextBlock(deskBody,"切回实验进度查看外出许可条件。",15,GoldInk,10); }
        if (Journal.HasRun)
        {
            var resume=DeskInfo(deskBody,"一份待返回的外出记录","第 "+Journal.Wave+" 波  ·  结算或撤离后才能选择新节点。",GoldInk);
            DeskButton(resume,"返回现场",()=>TryDepart(0),true).name="ResumeField";
        }
        var tools=DeskRow(deskBody);
        for(int t=-1;t<=1;t++)
        {
            int n=t;
            var b=DeskButton(tools,n<0 ? "预清理  −12" : n==0 ? "常规出发" : "主动接种  +15",()=>{
                chosenTool=n; DrawDesk();
            },chosenTool==n,0);
            b.SetEnabled(!Journal.HasRun && (n==0 || ledger.Has(n<0 ? "clean" : "culture")));
        }
        for(int i=0;i<Site.All.Length;i++)
        {
            int n=i;
            var d=Site.All[i]; var s=ledger.sites[i];
            bool open=ledger.Open(i);
            string chain=d.Parent<0 ? "起点" : (d.Branch ? "支线" : "主线")+" · 接 "+(d.Parent+1).ToString("00");
            string note=$"{chain}    {d.Waves} 波    初始 {ledger.Pressure(i,chosenTool)}    残留 {s.residue}    通关上限 {d.Capacity(chosenTool)}";
            if (s.failures+s.clears+s.infections>0)
                note+=$"\n通过 {s.clears}    失守 {s.failures}    感染 {s.infections}"+
                    (string.IsNullOrEmpty(s.traceCard) ? "" : "   错齿 ×"+s.Marks+"   最近 "+Workshop.Name(s.traceCard)+" "+s.traceParts+" "+Workshop.HandName(s.traceHand));
            if (ledger.SpreadsTo(i)) note+="    传播预警 +2";
            var line=DeskInfo(deskBody,(i+1).ToString("00")+"    "+d.Name,note+"\n"+d.Objective,
                s.residue>=8 ? Coral : open ? Mint : DeskEdge);
            var jump=DeskButton(line,!open ? "待解锁" : "出发",()=>TryDepart(n),open && !Journal.HasRun);
            jump.name="Site"+i; jump.SetEnabled(open && !Journal.HasRun);
        }
    }
    void ImmunityPage()
    {
        DeskHeading("抗体与手性","每个单锁消耗对应手性样本一份、素材三份。同一单位的左右单锁合为双锁。无匹配抗体的宿主进程满时会叛变。");
        if (ledger.book.Count==0) DeskInfo(deskBody,"尚未采到样本","击破灰腐形态、猎取支线样本，或完成废齿保管局，都能带回样本。",GoldInk);
        foreach(var s in ledger.book)
        {
            var row=DeskInfo(deskBody,Workshop.Name(s.card)+(s.locks==3 ? " · 双锁融合" : ""),
                $"左旋样本  {s.left}      右旋样本  {s.right}",s.locks==3 ? GoldInk : Mint);
            for(int h=-1;h<=1;h+=2)
            {
                int hand=h;
                bool owned=s.Has(h);
                var b=DeskButton(row,Workshop.HandName(h)+(owned ? "已锁定" : "研发"),
                    ()=>DeskChanged(ledger.Unlock(s.card,hand),"已录入抗体"),false,112);
                b.name="Lock"+s.card+h;
                b.SetEnabled(!owned && s.Count(h)>0 && ledger.matter>=3);
            }
        }
        DeskInfo(deskBody,"单锁专精","左旋提高攻击与攻速，右旋增加耐久、回复并抑制脚下灰腐向外扩散。",DeskEdge);
        DeskInfo(deskBody,"双锁异化","输出造成腐蚀并在击杀时中和灰腐，前排以孢子反击并锁定地块，辅助治疗时增加共生并延缓进程，经济单位吸收灰腐转为能量。",DeskEdge);
    }
    CanonicalUnit DeskTarget(bool production)
    {
        var list=sim.Units.FindAll(x=>x.Alive && (!production || Workshop.IsShop(x.CardId)));
        if (list.Count==0)
        {
            DeskHeading(production ? "尚未部署制备建筑" : "尚未部署友军",
                production ? "在研发图纸中解锁突变温室或硅基铸造厂，新开对应协议对局后从建筑栏部署。" : "关闭面板，在战场选卡部署后回来装配。");
            return null;
        }
        int index=Math.Max(0,list.FindIndex(x=>x.Id==focusUnit));
        var u=list[index]; focusUnit=u.Id;
        void Switch(int step) { focusUnit=list[(index+list.Count+step)%list.Count].Id; deskMessage=""; DrawDesk(true); }
        var header=DeskRow(deskBody);
        DeskButton(header,"上一位",()=>Switch(-1),false,88);
        var unit=TextBlock(header,$"{index+1} / {list.Count}     {u.Def.Name}    ·    {u.Row+1} 行  {u.Col+1} 列",18,Mint);
        unit.style.flexGrow=1; unit.style.unityTextAlign=TextAnchor.MiddleCenter;
        DeskButton(header,"下一位",()=>Switch(1),false,88);
        if (u.DormantUntil>sim.Time)
        {
            var seal=DeskInfo(deskBody,"换齿权查封中",$"剩余 {u.DormantUntil-sim.Time:0} 秒"+(sim.Outside ? "，可消耗 30 能量解除。" : "，到期自动解除。"),Coral);
            if (sim.Outside) DeskButton(seal,"解除查封",()=>IssueDesk(Order.Unseal,u,"已解除查封")).SetEnabled(sim.Energy>=30);
        }
        return u;
    }
    void IssueDesk(Order order,CanonicalUnit u,string success,string card=null,int? col=null,int? row=null,int? id=null)
    {
        bool ok=run.Issue(order,row ?? u?.Row ?? 0,col ?? u?.Col ?? 0,id ?? u?.Id ?? 0,card);
        dirty|=ok;
        deskMessage=ok ? success : string.IsNullOrEmpty(sim.LastError) ? "当前无法执行" : sim.LastError;
        DrawDesk();
    }
    void AssemblyPage()
    {
        var u=DeskTarget(false);
        if (u==null) return;
        var row=DeskInfo(deskBody,u.Configuration+"    ·    稳定 "+Number(u.Stability)+(u.Overloaded ? "  过载" : ""),
            "已装配    "+ModList(u.Parts)+(u.Fused ? "    融合完成" : "")+(OnExpedition ? $"    灰腐  {u.Exposure:0}%" : ""),u.Overloaded ? Coral : Mint);
        if (ledger!=null && sim.Plan.Has("blueprint"))
        {
            var print=ledger.prints.Find(x=>x.card==u.CardId);
            var save=DeskButton(row,"保存构筑",()=>DeskChanged(ledger.SavePrint(new Blueprint{card=u.CardId,structure=u.Structure,parts=u.Parts}),"已保存当前构筑"),false,100);
            save.name="SaveBlueprint"; save.SetEnabled(!u.Fused);
            if (print!=null)
            {
                var apply=DeskButton(row,"套用蓝图",()=>{
                    int n=run.Assemble(print,u.Row,u.Col);
                    dirty|=n>0; deskMessage="装配 "+n+" 件。缺件、重复项和手动占用槽位已略过。"; DrawDesk();
                },true,100);
                // A compatible structure can make room for later parts. Only
                // the first viable order needs to be possible before applying.
                bool ready=(!string.IsNullOrEmpty(print.structure) && sim.Forecast(u,print.structure).Allowed) ||
                    print.parts.Exists(part=>sim.Forecast(u,part).Allowed);
                apply.name="ApplyBlueprint"; apply.SetEnabled(ready);
                TextBlock(deskBody,"图纸目标    "+Workshop.Topology(print.structure)+"   "+ModList(print.parts),14,GoldInk,4);
                string risk=print.OrderWarning();
                if (risk.Length>0) TextBlock(deskBody,risk,14,Coral,4);
                if (sim.CurrentField) BlueprintProduction(print,u);
            }
        }
        if (OnExpedition && !u.Fused)
        {
            int match=u.Hand==0 ? 0 : sim.Plan.Immunity(u.CardId,u.Hand);
            var a=DeskInfo(deskBody,u.Hand==0 ? "中性 · 无匹配手性" : match==2 ? "双锁抗体" : match==0 ? "没有匹配抗体" : "单锁匹配",
                u.Hand==0 ? "中性配装不会灰腐化。" : "主动推进每秒基础 +5，进程满后融合零件，配装将冻结。",GoldInk);
            DeskButton(a,u.Advancing ? "停止推进" : "主动灰腐化",()=>IssueDesk(u.Advancing ? Order.CancelAdvance : Order.AdvanceBlight,u,"已更新进程")).SetEnabled(u.Advancing || match!=0 && u.Hand!=0);
        }
        if (u.Parts.Count>0 || !string.IsNullOrEmpty(u.Structure))
        {
            void Remove(string key)
            {
                var check=sim.Forecast(u,key,true);
                var entry=DeskInfo(deskBody,Workshop.Name(key),check.Allowed ? "拆下后    "+check.Text : check.Obstacle,
                    !check.Allowed ? Muted : check.Overload ? Coral : Mint);
                var b=DeskButton(entry,"拆下",()=>IssueDesk(Order.Unequip,u,"已卸下"+Workshop.Name(key),key),false,98);
                b.SetEnabled(check.Allowed); b.name="Remove_"+key;
            }
            if (!string.IsNullOrEmpty(u.Structure)) Remove(u.Structure);
            foreach(string p in u.Parts) Remove(p);
        }
        DeskHeading("库存   /   "+sim.Warehouse.Count+" 件",sim.Warehouse.Count==0 ? "每次清波后获得基础零件。结构和标签需制备。" :
            "多数谱系每件 −10，少数谱系 −35。数量相同均按 −35。稳定性 ≤30 进入过载。");
        foreach(var g in sim.Warehouse.GroupBy(x=>x))
        {
            string item=g.Key;
            var f=sim.Forecast(u,item);
            string text=Workshop.Effect(item,sim.CurrentField,u.Def);
            if (Workshop.Mod(item)!=null) text+=" · "+BattleManual.Drawback(item);
            if (!f.Allowed) text+="\n"+f.Obstacle;
            else if (Tips) text+="\n装配后    "+f.Text;
            var card=DeskInfo(deskBody,Workshop.Side(item)+"   /   "+Workshop.Name(item)+"  × "+g.Count(),text,f.Overload ? Coral : Mint);
            var btn=DeskButton(card,"装配",()=>IssueDesk(Order.Equip,u,"装配完成",item));
            btn.name="Install_"+item; btn.SetEnabled(f.Allowed);
        }
    }
    void BlueprintProduction(Blueprint print,CanonicalUnit target)
    {
        var orders=sim.PreviewProduction(print,target);
        if (orders.Count==0) return;
        int count=0, energy=0;
        var lines=new List<string>();
        foreach(var job in orders)
        {
            string name=Workshop.Name(job.Product);
            if (!job.Ready) { lines.Add(name+"    "+job.Reason); continue; }
            count++;
            energy+=Workshop.Energy(job.Product);
            lines.Add($"{name}    {job.Shop.Def.Name}  {job.Shop.Row+1} 行 {job.Shop.Col+1} 列    约 {job.Seconds:0.#} 秒"+
                "\n消耗    "+ModList(job.Materials));
        }
        string title=count>0 ? $"可制备 {count} 件    ·    共需 {energy} 能量" : "蓝图缺件";
        var row=DeskInfo(deskBody,title,string.Join("\n",lines),count>0 ? Mint : GoldInk);
        if (count==0) return;
        var queue=DeskButton(row,"排产缺件",()=>{
            int queued=run.QueueBlueprint(print,target.Row,target.Col);
            dirty|=queued>0;
            deskMessage=queued>0 ? $"已排产 {queued} 件。入库后再点「套用蓝图」。" : "库存或队列已变化，请重新查看。";
            DrawDesk();
        },true,100);
        queue.name="QueueBlueprint";
        TextBlock(deskBody,"已预留待装配的基础件。预计时间按当前供能与队列计算，满仓时等待空位。",14,Muted,4);
    }

    void ProductionPage()
    {
        var u=DeskTarget(true);
        if (u==null) return;
        double rate=sim.FabricationRate(u);
        DeskHeading("进度倍率    ×"+Number(rate),"从库存按顺序扣除同谱系基础零件。开工后中断不退，等候中的订单可退回。");
        for (int i=0;i<u.Jobs.Count;i++)
        {
            int pos=i; var job=u.Jobs[i];
            var row=DeskInfo(deskBody,Workshop.Name(job.Product),i>0 ? "等候制备" : job.Remaining<=0 ? "仓库已满" :
                rate<=0 ? "已暂停" : $"制备中    还需 {job.Remaining/rate:0.0} 秒",GoldInk);
            if (i>0) DeskButton(row,"撤销退料",()=>IssueDesk(Order.CancelJob,u,"已退回整单",col:pos));
        }
        string side=u.CardId==Workshop.GeneShop ? "G" : "M";
        foreach(var key in Workshop.Products)
        {
            if (Workshop.Side(key)!=side) continue;
            string reason=sim.ProductionReason(u,key);
            var row=DeskInfo(deskBody,Workshop.Name(key),
                $"{Workshop.Ingredients(key)} 件 {side}   ·   {Workshop.Energy(key)} 能量   ·   基础 {Workshop.Seconds(key)} 秒  "+reason,DeskEdge);
            var btn=DeskButton(row,"制备",()=>IssueDesk(Order.Fabricate,u,"已排入制备队列",key));
            btn.name="Make_"+key; btn.SetEnabled(reason=="");
        }
    }

    void RecoveryPage()
    {
        if (!OnExpedition)
        {
            DeskHeading("模拟对局","实验室不生成探索残骸。只有外出时才可回收、切除和撤离。");
            return;
        }
        var c=sim.Cargo;
        DeskHeading($"素材   {c.material} / {sim.CargoCapacity}    ·    样本   {c.SampleCount}    ·    灰腐格   {sim.PrionTotal}",
            sim.Plan.Site.Objective+(sim.CurrentField ? "   失守后只能带回撤离格内的收获，有改造记录才会留下错齿。" : "   失守将失去本次收获。"));
        DeskInfo(deskBody,"现场记录",sim.MissionProgress(),Mint);
        var leave=new ExtractionPreview(sim.Plan,c,Extraction.Retreat,sim.PrionTotal);
        var retreat=DeskInfo(deskBody,"提前撤离",$"本次最多可带回 {leave.Matter} 素材、{leave.Samples} 样本，留下 {leave.Residue} 残留。"+
            (sim.Plan.Has("pack") ? "上限 6 素材、1 样本。" : "上限 2 素材，样本不保留。"),Coral);
        if (CanRecoverCargo) OfferRetreat(DeskRow(deskBody));
        else DeskButton(retreat,"确认撤离",()=>ChooseExtraction(Extraction.Retreat)).name="Evacuate";
        foreach(var sample in c.samples) DeskInfo(deskBody,Workshop.Name(sample.card),$"左旋 {sample.left}    右旋 {sample.right}",Mint);
        DeskHeading("战场残骸","回收取回零件和素材。切除消耗 18 能量，封锁该格 15 秒。灰腐覆盖时先使用净化粉末。");
        for(int r=0;r<sim.Rows;r++) for(int col=0;col<sim.Cols;col++)
        {
            var tile=sim.Cells[r,col];
            if (tile.OutpostUntil<=sim.Time) continue;
            int rr=r,cc=col;
            var row=DeskInfo(deskBody,$"敌方临时工坊    ·    {r+1} 行 {col+1} 列",
                $"剩余 {tile.OutpostUntil-sim.Time:0.0} 秒    每 4 秒改造周围敌人，可用净化粉末或火力摧毁。",Coral);
            DeskButton(row,"拆除 18",()=>IssueDesk(Order.Excise,null,"已拆除",row:rr,col:cc),false,98).SetEnabled(sim.Energy>=18);
        }
        foreach(var body in sim.Corpses)
        {
            string take=sim.RemainsObstacle(body,false),cut=sim.RemainsObstacle(body,true);
            int target=sim.FieldRevision>=4 ? body.Id : 0;
            string sample=body.Sample && body.Hand!=0 && !string.IsNullOrEmpty(body.Card) ?
                "   ·   "+Workshop.HandName(body.Hand)+Workshop.Name(body.Card)+"样本 ×1" : "";
            string reward=(c.material<sim.CargoCapacity ? "素材 +1" : "素材已满")+"   ·   零件 "+ModList(body.Mods)+sample;
            string warning=sim.ExposedParts(body) ? "病毒可继承   " : "";
            if (take.Length>0) warning+=take;
            if (cut.Length>0 && cut!=take) warning+=(warning.Length==0 ? "" : "   ")+cut;
            var row=DeskInfo(deskBody,$"{body.Name}    ·    {body.Row+1} 行 {body.Col+1} 列    ·    剩余 {body.Life:0.0} 秒",
                "回收    "+reward+"\n切除    放弃回收，消耗 18 能量，封锁 15 秒"+(warning.Length>0 ? "\n"+warning : ""),
                warning.Length>0 ? Coral : Mint);
            row.name="Remains"+body.Id;
            DeskButton(row,"回收",()=>IssueDesk(Order.Salvage,null,"已回收",row:body.Row,col:body.Col,id:target),true,98).SetEnabled(take=="");
            DeskButton(row,"切除",()=>IssueDesk(Order.Excise,null,"已切除",row:body.Row,col:body.Col,id:target),false,98).SetEnabled(cut=="");
        }
    }
}
