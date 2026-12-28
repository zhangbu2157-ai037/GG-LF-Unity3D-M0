using GeneGearSim.Canonical;
using UnityEngine.UIElements;
using Order=GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    int guideIndex;
    void EnemyGlossary()
    {
        var nav=DeskRow(deskBody);
        nav.style.flexWrap=Wrap.Wrap;
        for(int i=0;i<Threat.All.Length;i++)
        {
            int index=i;
            var b=DeskButton(nav,Threat.All[index].Name,()=>{guideIndex=index; DrawDesk(true);},guideIndex==index,110);
            b.name="Threat"+i;
        }
        var t=Threat.All[guideIndex];
        DeskHeading(t.Name+"    /    "+Threat.Types[(int)t.Species]+"    ·    "+t.Role,
            BattleManual.Prototype(t.Key,deskBattle && !sim.CurrentField)+"\n探索从第一波起可遇见变体。无尽从第十一波开始引入变体。每个个体至多一个维度，专项关有额外限制。");
        for(int i=1;i<Threat.Axes.Length;i++)
        {
            var x=t.At((Strain)i,deskBattle ? sim : null);
            DeskInfo(deskBody,Threat.Axes[i]+"    /    "+x.Benefit+"    ·    第 "+Threat.From[i]+" 波起",
                "代价    "+x.Cost+"      应对    "+x.Counter,i==5 || i==9 ? PortalInk : DeskEdge);
        }
    }
    int routeNode,routeSide=-1;
    GateFlow routeMode;
    static string FlowLabel(GateFlow flow) =>
        flow==GateFlow.Entrance ? "单向入口" : flow==GateFlow.Exit ? "单向出口" : "双向";
    static Order GateAction(GateFlow flow,bool additional)
    {
        if (additional)
            return flow==GateFlow.Entrance ? Order.SideEntrance : flow==GateFlow.Exit ? Order.SideExit : Order.SidePair;
        return flow==GateFlow.Entrance ? Order.GateEntrance : flow==GateFlow.Exit ? Order.GateExit : Order.LinkGate;
    }

    bool RouteAllowed(CanonicalUnit u,int edge,bool additional,int number,GateFlow flow)
    {
        if (additional) return sim.CanAssignSide(u,edge,number,flow);
        if (number==0) return true;
        return (u.ObsSpace || edge==0) && sim.FreeEdge(u,edge) && sim.CanAssign(u,number,flow);
    }

    void EditRoute(VisualElement routes,CanonicalUnit u,int edge,EdgePortal port)
    {
        bool additional=routeSide>=0;
        var modes=DeskInfo(routes,EdgeNames[edge]+"    ·    选择方向，再点编号生效",
            "同号可配一对双向门，或多个入口与一个出口。冲突的编号不可选。",PortalInk);
        for(int i=0;i<3;i++)
        {
            var mode=(GateFlow)i;
            DeskButton(modes,FlowLabel(mode),()=>{ routeMode=mode; DrawDesk(); },mode==routeMode,92).name="GateChoice"+i;
        }
        var channels=DeskRow(routes);
        channels.name="RouteNumbers";
        channels.style.flexWrap=Wrap.Wrap;
        for(int i=0;i<=CanonicalSimulation.MaxChannels;i++)
        {
            int number=i;
            var pick=DeskButton(channels,i==0 ? "关闭" : i.ToString("00"),()=>{
                routeNode=0;
                IssueDesk(GateAction(routeMode,additional),u,EdgeNames[edge]+"  ·  "+
                    (number==0 ? "门已关闭" : FlowLabel(routeMode)+"    "+number+" 号"),row:number,col:edge);
            },port!=null && port.Flow==routeMode && port.Number==i,66);
            pick.name="RouteNumber"+number;
            pick.SetEnabled(RouteAllowed(u,edge,additional,number,routeMode));
        }
    }

    void OfferSideGates(VisualElement routes,CanonicalUnit u)
    {
        if (!sim.CurrentField || !u.ObsSpace) return;
        VisualElement row=null;
        for(int i=0;i<4;i++)
        {
            int edge=i;
            if (edge==u.Facing || !sim.Room(u.Row,u.Col,edge) || u.SideGate(edge)?.Number>0) continue;
            if (row==null) row=DeskInfo(routes,"增开边线门","每条边独立编号和冷却。失去空间态时，多门节点仅保留右边通行。",PortalInk);
            bool selected=routeNode==u.Id && routeSide==edge;
            bool ready=sim.FreeEdge(u,edge);
            var add=DeskButton(row,ready ? (selected ? "收起" : "+ "+EdgeNames[edge]) : "冷却中",()=>{
                routeNode=selected ? 0 : u.Id;
                routeSide=edge; routeMode=GateFlow.Pair;
                DrawDesk();
            },selected,88);
            add.name="AddGate"+u.Id+"_"+edge;
            add.SetEnabled(ready);
            if (selected && ready) EditRoute(routes,u,edge,null);
        }
    }

    string RouteStatus(EdgePortal port)
    {
        if (port.Number==0) return "未编号";
        if (!port.Node.ObsSpace && (int)port.Edge!=0) return "等待空间态";
        if (!sim.Room(port.Node.Row,port.Node.Col,(int)port.Edge)) return "朝向场外";
        if (!port.Online) return "待配对或供能";
        var dest=sim.Other(port);
        if (dest!=null) return $"连接至 {dest.Node.Row+1} 行 {dest.Node.Col+1} 列 · {EdgeNames[(int)dest.Edge]}";
        int count=0;
        foreach(var p in sim.Ports) if (sim.Other(p)==port) count++;
        return $"已接入 {count} 个入口";
    }

    void GatePlanner(VisualElement routes)
    {
        if (!sim.Modern || sim.Slot(Workshop.Mirror)==null)
        {
            DeskInfo(routes,"空间设施","观测与混合协议可设置边线门、相位锚和镜面碎片。",DeskEdge);
            return;
        }
        string stage=sim.SupplyStage==3 ? "满载可用" : sim.SupplyStage==2 ? "失去手性保护" :
            sim.SupplyStage==1 ? "限制通道与投影" : "断能保护";
        DeskInfo(routes,"门与镜面负载    "+Number(sim.FieldLoad)+" / 秒    ·    "+stage,
            $"开放 {sim.OpenGates} 扇    持续上限 {sim.GateCapacity} 扇    镜面 {sim.Mirrors.Count} 段    投影 {sim.Copies.Count} 个    通过 {sim.StatCrossings} 次",PortalInk).name="NetworkLoad";
        foreach(var p in sim.Ports)
        {
            var u=p.Node;
            var mate=sim.Other(p);
            int edge=(int)p.Edge, side=p.Additional ? edge : -1;
            bool editing=routeNode==u.Id && routeSide==side;
            string key=u.Id+(p.Additional ? "_"+edge : "");
            string name="节点    "+(u.Row+1)+" 行 "+(u.Col+1)+" 列    ·    "+EdgeNames[edge];
            double delay=sim.SecondsUntil(p.RetuneAt);
            bool ready=delay==0;
            var row=DeskInfo(routes,name+"    ·    "+RouteStatus(p),
                ready ? (p.Additional ? "独立边线" : u.ObsSpace ? "主门可旋转" : "静默仅朝右")+"   "+(u.ObsHigh ? "高能增益" : "") :
                $"调度冷却 {System.Math.Max(.1,delay):0.0} 秒    ·    返回战场后继续计时",p.Online ? Mint : Muted);
            var type=DeskButton(row,editing ? "收起" : FlowLabel(p.Flow),()=>{
                routeNode=editing ? 0 : u.Id;
                routeSide=side; routeMode=p.Flow;
                DrawDesk();
            },editing,96);
            type.name="GateStyle"+key; type.SetEnabled(ready);
            if (sim.FirstField) type.style.display=DisplayStyle.None;
            var next=DeskButton(row,"编号   "+(p.Number==0 ? "关" : p.Number.ToString("00")),()=>{
                int n=(p.Number+1)%(CanonicalSimulation.MaxChannels+1);
                while(n>0 && !RouteAllowed(u,edge,p.Additional,n,p.Flow)) n=(n+1)%(CanonicalSimulation.MaxChannels+1);
                routeNode=0;
                IssueDesk(GateAction(p.Flow,p.Additional),u,n==0 ? "门已关闭" : "已设置节点编号",row:n,col:edge);
            },false,110);
            next.name="GateNumber"+key;
            next.SetEnabled(ready && (p.Number>0 || (u.ObsSpace || edge==0) && sim.Room(u.Row,u.Col,edge)));
            if (!p.Additional)
            {
                int turn=edge;
                for(int i=1;i<4;i++)
                {
                    int target=(edge+i)%4;
                    if (sim.FreeEdge(u,target)) { turn=target; break; }
                }
                var rotate=DeskButton(row,EdgeNames[edge],()=>{
                    routeNode=0;
                    IssueDesk(GateAction(p.Flow,false),u,"已旋转开口",row:u.Channel,col:turn);
                },false,86);
                rotate.name="GateTurn"+key;
                rotate.SetEnabled(u.ObsSpace && ready && turn!=edge);
            }
            if (editing && ready) EditRoute(routes,u,edge,p);
            if (!p.Additional) OfferSideGates(routes,u);
            if (mate!=null)
            {
                foreach(var m in sim.Units)
                    if (m.Alive && m.Def.MoveSpeed>0 && System.Math.Abs(u.Row-m.Row)<=1 && System.Math.Abs(u.Col-m.Col)<=1)
                    {
                        double wait=sim.SecondsUntil(m.NextTransit);
                        string reason=m.MoveDuration>0 ? "移动中" : wait>0 ? $"通行冷却 {System.Math.Max(.1,wait):0.0} 秒" :
                            sim.ExitBlocked(m,mate) ? "出口受阻" : "";
                        var route=DeskInfo(routes,m.Def.Name+"  ·  "+(m.Row+1)+" 行 "+(m.Col+1)+" 列",
                            "出口    "+(mate.Node.Row+1+mate.NormalRow)+" 行 "+(mate.Node.Col+1+mate.NormalCol)+" 列    "+reason,
                            reason.Length==0 ? Mint : Muted);
                        var transit=DeskButton(route,"穿越",()=>IssueDesk(p.Additional ? Order.TransitEdge : Order.Transit,
                            m,"已完成传送",row:u.Id,col:p.Additional ? edge : 0));
                        transit.name="Transit"+key+"_"+m.Id;
                        transit.SetEnabled(reason.Length==0);
                    }
            }
        }
        void Turn(CanonicalUnit a)
        {
            int n=a==null ? sim.ShardEdge : a.Facing;
            var label=a==null ? "镜面碎片   /   下次施放" : "相位锚   /   镜面朝向";
            var row=DeskInfo(routes,label,a==null ? "先选边，再从战术栏施放。每格保留一道边线。" :
                "旋转后立即改变投影。双面镜经过奇点时转折 90°。",PortalInk);
            DeskButton(row,EdgeNames[n],()=>{
                int edge=n;
                for(int k=0;k<4;k++) { edge=(edge+1)%4; if (a==null || sim.Room(a.Row,a.Col,edge)) break; }
                IssueDesk(Order.TurnEdge,a,"镜面已转向"+EdgeNames[edge],col:edge);
            }).name=a==null ? "ShardSide" : "AnchorSide";
        }
        if (sim.Anchor!=null) Turn(sim.Anchor);
        Turn(null);
        if (sim.UnitCount("overclock")>0)
            foreach(var u in sim.Units)
                if (u.Hand!=0 && u.Alive)
                {
                    var row=DeskInfo(routes,u.Def.Name+"   ·   "+Workshop.HandName(u.Hand),
                        u.FlipGuard ? "隔离装甲会消耗一次抵挡。" : "需要两格内的空间观察者，消耗 12 能量。",GoldInk);
                    DeskButton(row,"翻转手性",()=>IssueDesk(Order.FlipHand,u,"手性干预完成"));
                }
    }
}
