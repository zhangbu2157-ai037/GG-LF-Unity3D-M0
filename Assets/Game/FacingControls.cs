using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    VisualElement facingPanel, gateTabs, edgeRow, flowRow, numberGrid, numberActions;
    Label facingTitle, facingValue, facingNote;
    Button mainTab, addSide, editNumber, removeGate;
    readonly Button[] edgeButtons = new Button[4], flowButtons = new Button[3], sideTabs = new Button[4];
    readonly Button[] gateNumbers = new Button[CanonicalSimulation.MaxChannels+1];

    // New openings and number changes stay local until the player picks a number.
    enum GateEdit { None, Number, Add }
    GateEdit gateEdit;
    int inspectorSide = -1, newSide = -1;
    GateFlow pendingFlow;

    void BuildFacingControl()
    {
        facingPanel = new VisualElement { name="InspectorFacing" };
        facingPanel.style.display = DisplayStyle.None;
        inspector.Add(facingPanel);
        VisualElement Row(VisualElement parent)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            parent.Add(row);
            return row;
        }
        Button Key(VisualElement row,string name,string label,System.Action<CanonicalUnit> action)
        {
            var button = new Button(()=>{
                var u=selectedUnit;
                if (!CanInteract || !pinned || inspectedImage || !HasFacingControl(u) || !sim.Units.Contains(u)) return;
                blockPointerFrame=Time.frameCount;
                action(u);
                nextInspectorUpdate=0;
                RefreshInspector();
            }) { name=name, text=label, focusable=false };
            row.Add(button);
            return button;
        }
        var title=Row(facingPanel);
        facingTitle=TextBlock(title,"",15,Muted);
        facingValue=TextBlock(title,"",15,PortalInk);
        gateTabs=Row(facingPanel);
        gateTabs.name="InspectorGateTabs";
        mainTab=Key(gateTabs,"InspectorMain","主门",_=>SelectOpening());
        edgeRow=Row(facingPanel);
        foreach (int edge in new[]{2,3,1,0})
        {
            sideTabs[edge]=Key(gateTabs,"InspectorSide"+edge,EdgeNames[edge][0]+"门",_=>SelectOpening(edge));
            edgeButtons[edge]=Key(edgeRow,"InspectorEdge"+edge,EdgeNames[edge],u=>ChangeFacing(u,edge));
        }
        addSide=Key(gateTabs,"InspectorAddSide","+ 增开",u=>{
            if (!sim.CurrentField || !u.ObsSpace) return;
            gateEdit=GateEdit.Add;
            newSide=-1;
            pendingFlow=GateFlow.Pair;
        });
        flowRow=Row(facingPanel);
        for (int i=0;i<flowButtons.Length;i++)
        {
            var flow=(GateFlow)i;
            flowButtons[i]=Key(flowRow,"InspectorFlow"+i,FlowLabel(flow),u=>{
                if (gateEdit!=GateEdit.None) pendingFlow=flow;
                else ApplyGate(u,OpeningNumber(u),flow);
            });
        }
        numberGrid=new VisualElement { name="InspectorNumbers" };
        facingPanel.Add(numberGrid);
        VisualElement numbers=null;
        for (int i=1;i<gateNumbers.Length;i++)
        {
            int number=i;
            if ((i-1)%4==0) numbers=Row(numberGrid);
            gateNumbers[i]=Key(numbers,"InspectorNumber"+i,i.ToString("00"),u=>{
                if (sim.Lab!=null) SetLabGate(u,number,OpeningEdge(u));
                else if (gateEdit!=GateEdit.None) ApplyGate(u,number,pendingFlow);
            });
        }
        numberActions=Row(facingPanel);
        editNumber=Key(numberActions,"InspectorSetNumber","设置门号",u=>{
            if (gateEdit!=GateEdit.None) SelectOpening(inspectorSide);
            else
            {
                gateEdit=GateEdit.Number;
                pendingFlow=OpeningFlow(u);
            }
        });
        removeGate=Key(numberActions,"InspectorRemoveGate","",u=>ApplyGate(u,0,OpeningFlow(u)));
        facingNote=TextBlock(facingPanel,"",14,Muted,6);
        facingNote.name="FacingNote";
    }

    void SelectOpening(int side=-1)
    {
        inspectorSide=side;
        gateEdit=GateEdit.None;
        newSide=-1;
    }

    bool HasFacingControl(CanonicalUnit u) => u!=null && u.Alive &&
        (u.Ability=="obs_node" && (sim.Modern || sim.Lab!=null && LabOpening(u)!=null) ||
         u.Ability=="obs_phase" && sim.Modern);

    EdgePortal LabOpening(CanonicalUnit u) =>
        u==sim.Lab.A.Node ? sim.Lab.A : u==sim.Lab.B.Node ? sim.Lab.B : null;

    int OpeningEdge(CanonicalUnit u)
    {
        if (sim.Lab!=null) return (int)LabOpening(u).Edge;
        if (gateEdit==GateEdit.Add) return newSide;
        if (inspectorSide>=0) return inspectorSide;
        // Silence can temporarily force a lone main opening east. Keep its saved facing intact.
        return u.Ability=="obs_node" && !u.ObsSpace && !u.HasSideGates ? 0 : u.Facing;
    }

    int OpeningNumber(CanonicalUnit u) => gateEdit==GateEdit.Add ? 0 :
        inspectorSide<0 ? u.Channel : u.SideGate(inspectorSide)?.Number ?? 0;

    GateFlow OpeningFlow(CanonicalUnit u) => inspectorSide<0 ? u.Flow :
        u.SideGate(inspectorSide)?.Flow ?? GateFlow.Pair;

    double OpeningWait(CanonicalUnit u) => gateEdit==GateEdit.Add ? 0 :
        sim.SecondsUntil(inspectorSide<0 ? u.RetuneAt : u.SideGate(inspectorSide)?.RetuneAt ?? 0);

    bool SideAvailable(CanonicalUnit u,int edge) =>
        sim.CurrentField && u.ObsSpace && edge!=u.Facing && sim.FreeEdge(u,edge);

    bool CanTurn(CanonicalUnit u,int edge)
    {
        if (edge==OpeningEdge(u)) return false;
        if (sim.Lab!=null) return sim.Lab.CanFace(LabOpening(u),(CellEdge)edge);
        if (u.Ability=="obs_phase") return sim.Room(u.Row,u.Col,edge);
        if (gateEdit==GateEdit.Add) return SideAvailable(u,edge);
        if (inspectorSide>=0) return sim.CanMoveSideGate(u,inspectorSide,edge);
        return u.ObsSpace && OpeningWait(u)==0 && sim.FreeEdge(u,edge);
    }

    void SetLabGate(CanonicalUnit u,int number,int edge)
    {
        var port=LabOpening(u);
        if (number==port.Number && edge==(int)port.Edge) return;
        CommitDevice(run.Issue(Order.ConfigureGate,port==sim.Lab.A ? 0 : 1,edge,id:number));
    }

    void ChangeFacing(CanonicalUnit u,int edge)
    {
        if (!CanTurn(u,edge)) return;
        if (sim.Lab!=null) { SetLabGate(u,LabOpening(u).Number,edge); return; }
        if (gateEdit==GateEdit.Add) { newSide=edge; return; }
        bool applied;
        if (u.Ability=="obs_phase")
            applied=run.Issue(Order.TurnEdge,col:edge,id:u.Id);
        else if (inspectorSide>=0)
        {
            applied=run.Issue(Order.MoveSideGate,row:inspectorSide,col:edge,id:u.Id);
            if (applied) SelectOpening(edge);
        }
        else
            applied=run.Issue(GateAction(u.Flow,false),row:u.Channel,col:edge,id:u.Id);
        if (applied) dirty=true;
        else status.text=sim.LastError;
    }

    bool CanSetGate(CanonicalUnit u,int number,GateFlow flow)
    {
        if (OpeningWait(u)>0) return false;
        bool adding=gateEdit==GateEdit.Add;
        int edge=OpeningEdge(u);
        if (adding && !SideAvailable(u,edge)) return false;
        if (number==OpeningNumber(u) && (number==0 || flow==OpeningFlow(u))) return false;
        if (!adding && inspectorSide<0 && number>0 && edge!=u.Facing) return false;
        return RouteAllowed(u,edge,adding || inspectorSide>=0,number,flow);
    }

    void ApplyGate(CanonicalUnit u,int number,GateFlow flow)
    {
        if (!sim.Modern || u.Ability!="obs_node" || !CanSetGate(u,number,flow)) return;
        bool side=gateEdit==GateEdit.Add || inspectorSide>=0;
        int edge=side ? OpeningEdge(u) : u.Facing;
        if (!run.Issue(GateAction(flow,side),row:number,col:edge,id:u.Id))
        {
            status.text=sim.LastError;
            return;
        }
        dirty=true;
        SelectOpening(side && number>0 ? edge : -1);
    }

    static void MarkOpening(Button button,bool current,bool enabled)
    {
        button.EnableInClassList("current",current);
        button.SetEnabled(!current && enabled);
    }

    // A matching number suggests a peer, not a promise of power. Count the other
    // doors on this node, but never the endpoint whose number is being edited.
    int PeerNumbers(CanonicalUnit u,GateFlow flow)
    {
        int mask=0;
        GateFlow peer=flow==GateFlow.Pair ? GateFlow.Pair :
            flow==GateFlow.Entrance ? GateFlow.Exit : GateFlow.Entrance;
        foreach(var port in sim.Ports)
        {
            if (port.Number==0 || port.Flow!=peer) continue;
            if (gateEdit!=GateEdit.Add && port.Node==u &&
                (port.Additional ? (int)port.Edge : -1)==inspectorSide) continue;
            mask |= 1<<port.Number;
        }
        return mask;
    }

    void RefreshGateTabs(CanonicalUnit u)
    {
        MarkOpening(mainTab,inspectorSide<0,true);
        int used=0;
        bool available=false;
        for (int i=0;i<sideTabs.Length;i++)
        {
            bool present=u.SideGate(i)?.Number>0;
            if (present) used++;
            sideTabs[i].style.display=present ? DisplayStyle.Flex : DisplayStyle.None;
            MarkOpening(sideTabs[i],inspectorSide==i,true);
            available |= SideAvailable(u,i);
        }
        addSide.style.display=used<3 ? DisplayStyle.Flex : DisplayStyle.None;
        addSide.SetEnabled(available);
    }

    void RefreshFacing(CanonicalUnit u)
    {
        bool anchor=u.Ability=="obs_phase", lab=sim.Lab!=null;
        bool node=!anchor && !lab;
        if (inspectorSide>=0 && !(u.SideGate(inspectorSide)?.Number>0)) SelectOpening();
        bool adding=gateEdit==GateEdit.Add, editing=gateEdit!=GateEdit.None;
        bool side=inspectorSide>=0 && !adding;
        int edge=OpeningEdge(u);
        int number=lab ? LabOpening(u).Number : OpeningNumber(u);
        var flow=editing ? pendingFlow : OpeningFlow(u);
        bool tabs=node && sim.CurrentField && !editing;
        gateTabs.style.display=tabs ? DisplayStyle.Flex : DisplayStyle.None;
        if (tabs) RefreshGateTabs(u);
        edgeRow.style.display=gateEdit==GateEdit.Number ? DisplayStyle.None : DisplayStyle.Flex;
        bool canTurn=false;
        for (int i=0;i<edgeButtons.Length;i++)
        {
            bool enabled=CanTurn(u,i);
            MarkOpening(edgeButtons[i],edge==i,enabled);
            canTurn |= enabled;
        }
        bool showFlow=node && !sim.FirstField && (editing || number>0);
        flowRow.style.display=showFlow ? DisplayStyle.Flex : DisplayStyle.None;
        if (showFlow) for (int i=0;i<flowButtons.Length;i++)
            MarkOpening(flowButtons[i],(int)flow==i,editing || CanSetGate(u,number,(GateFlow)i));

        numberGrid.style.display=editing || lab ? DisplayStyle.Flex : DisplayStyle.None;
        int peers=editing ? PeerNumbers(u,flow) : 0;
        bool canNumber=false, hasMatch=false;
        if (editing || lab) for (int i=1;i<gateNumbers.Length;i++)
        {
            bool visible=!lab || i<=SpatialLab.Channels;
            gateNumbers[i].style.display=visible ? DisplayStyle.Flex : DisplayStyle.None;
            bool enabled=lab ? visible && sim.Lab.CanFace(LabOpening(u),(CellEdge)edge) : CanSetGate(u,i,flow);
            MarkOpening(gateNumbers[i],number==i && (lab || flow==OpeningFlow(u)),enabled);
            bool match=enabled && (peers & (1<<i))!=0;
            gateNumbers[i].EnableInClassList("peer",match);
            hasMatch |= match;
            canNumber |= enabled;
        }
        numberActions.style.display=node ? DisplayStyle.Flex : DisplayStyle.None;
        if (anchor)
        {
            facingTitle.text="镜面朝向";
            facingValue.text=EdgeNames[edge]+(edge%2==0 ? " · 竖直" : " · 水平");
            bool active=sim.Anchor==u && sim.FieldLoad>sim.OpenGates*2;
            facingNote.text=active ? "双面镜已开启  ·  2 能量 / 秒" : "等待供能 · 已保留镜面朝向";
            return;
        }
        if (lab)
        {
            facingTitle.text=LabOpening(u)==sim.Lab.A ? "A 门朝向" : "B 门朝向";
            facingValue.text=EdgeNames[edge]+" · "+number+" 号";
            facingNote.text=sim.Lab.Linked ? "实验门已连接" : "实验门未连接";
            return;
        }
        double wait=OpeningWait(u);
        editNumber.text=editing ? "取消" : "设置门号";
        editNumber.SetEnabled(editing || wait==0);
        // Deleting a secondary returns to the main tab. A second tap must not close the main gate.
        bool remove=number>0 && (side || gateEdit==GateEdit.Number);
        removeGate.style.display=remove ? DisplayStyle.Flex : DisplayStyle.None;
        removeGate.text=side ? "删除"+EdgeNames[edge][0]+"门" : "关闭主门";
        removeGate.SetEnabled(remove && CanSetGate(u,0,OpeningFlow(u)));
        facingTitle.text=adding ? "增开边线门" : (side ? "边线门" : "主门")+(editing ? "编号" : "朝向");
        facingValue.text=edge<0 ? "请选择空边" : EdgeNames[edge]+" · "+(number==0 ? "未编号" : number.ToString("00")+" 号");
        if (editing)
        {
            facingNote.text=adding && !u.ObsSpace ? "恢复空间态后可增开" :
                edge<0 ? "先选空边，再选类型和门号" :
                !u.ObsSpace && (edge!=0 || !side && edge!=u.Facing) ? "恢复空间态后可改号" :
                !sim.Room(u.Row,u.Col,edge) ? "当前边朝向场外，请先转向" :
                !canNumber ? "暂无可用门号" :
                hasMatch ? "绿框有配对端 · 点门号生效" :
                sim.FirstField ? "点击可用门号生效" : "先选类型，点击门号生效";
            return;
        }
        string route=null;
        if (number>0 && wait==0)
        {
            foreach(var p in sim.Ports)
                if (p.Node==u && p.Additional==side && (int)p.Edge==edge) { route=RouteStatus(p); break; }
        }
        facingNote.text=wait>0 ? $"调度冷却  {System.Math.Max(.1,wait):0.0} 秒" :
            !u.EnergyActive ? "节点未供电" :
            route!=null && (u.ObsSpace || edge==0) ? route :
            !u.ObsSpace ? "静默仅通右边 · 空间态可转向" :
            !canTurn ? "没有可转向的空闲边线" :
            "点设置门号，选择 01–08";
    }
}
