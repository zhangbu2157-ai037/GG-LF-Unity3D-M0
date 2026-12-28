using GeneGearSim.Canonical;
using UnityEngine;
using UnityEngine.UIElements;
using Order = GeneGearSim.Canonical.CampaignRun.Action;

public sealed partial class GameBootstrap
{
    VisualElement facingPanel, flowRow;
    Label facingTitle, facingValue, facingNote;
    readonly Button[] edgeButtons = new Button[4], flowButtons = new Button[3];

    void BuildFacingControl()
    {
        facingPanel = new VisualElement { name="InspectorFacing" };
        facingPanel.style.display = DisplayStyle.None;
        inspector.Add(facingPanel);
        VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            facingPanel.Add(row);
            return row;
        }
        var title = Row();
        facingTitle = TextBlock(title,"",15,Muted);
        facingValue = TextBlock(title,"",15,PortalInk);
        var sides = Row();
        foreach (int edge in new[]{2,3,1,0})
        {
            var button = new Button(()=>ChangeFacing(edge)) {
                name="InspectorEdge"+edge, text=EdgeNames[edge], focusable=false
            };
            sides.Add(button);
            edgeButtons[edge] = button;
        }
        flowRow = Row();
        for (int i=0;i<flowButtons.Length;i++)
        {
            var flow = (GateFlow)i;
            var button = new Button(()=>ChangeFacing(-1,flow)) {
                name="InspectorFlow"+i, text=FlowLabel(flow), focusable=false
            };
            flowRow.Add(button);
            flowButtons[i] = button;
        }
        facingNote = TextBlock(facingPanel,"",14,Muted,6);
        facingNote.name = "FacingNote";
    }

    bool HasFacingControl(CanonicalUnit u) => u!=null && u.Alive &&
        (u.Ability=="obs_node" && (sim.Modern || sim.Lab!=null) ||
         u.Ability=="obs_phase" && sim.Modern);

    EdgePortal MainOpening(CanonicalUnit u)
    {
        if (sim.Lab!=null) return u==sim.Lab.A.Node ? sim.Lab.A : u==sim.Lab.B.Node ? sim.Lab.B : null;
        foreach (var p in sim.Ports) if (p.Node==u && !p.Additional) return p;
        return null;
    }

    // A lone node can temporarily face east in silence without changing its saved orientation.
    static int FacingEdge(CanonicalUnit u,EdgePortal port) => port!=null ? (int)port.Edge :
        u.Ability=="obs_node" && !u.ObsSpace && !u.HasSideGates ? 0 : u.Facing;

    bool CanTurn(CanonicalUnit u,EdgePortal port,int edge)
    {
        if (edge==FacingEdge(u,port)) return false;
        if (sim.Lab!=null) return port!=null && sim.Lab.CanFace(port,(CellEdge)edge);
        if (u.Ability=="obs_phase") return sim.Room(u.Row,u.Col,edge);
        return u.ObsSpace && sim.SecondsUntil(u.RetuneAt)==0 && sim.FreeEdge(u,edge);
    }

    bool CanChangeFlow(CanonicalUnit u,int edge,GateFlow flow) =>
        sim.Modern && !sim.FirstField && u.Ability=="obs_node" && u.Channel>0 &&
        flow!=u.Flow && u.Facing==edge && sim.SecondsUntil(u.RetuneAt)==0 && RouteAllowed(u,edge,false,u.Channel,flow);

    void ChangeFacing(int edge,GateFlow? flow=null)
    {
        var u=selectedUnit;
        if (!CanInteract || !pinned || inspectedImage || !HasFacingControl(u) || !sim.Units.Contains(u)) return;
        blockPointerFrame=Time.frameCount;
        var port=MainOpening(u);
        if (flow.HasValue) edge=FacingEdge(u,port);
        if (flow.HasValue ? !CanChangeFlow(u,edge,flow.Value) : !CanTurn(u,port,edge))
        {
            RefreshFacing(u);
            return;
        }
        bool applied;
        if (sim.Lab!=null)
        {
            applied=run.Issue(Order.ConfigureGate,port==sim.Lab.A ? 0 : 1,edge,id:port.Number);
            CommitDevice(applied);
        }
        else if (u.Ability=="obs_phase")
            applied=run.Issue(Order.TurnEdge,col:edge,id:u.Id);
        else
            applied=run.Issue(GateAction(flow ?? u.Flow,false),row:u.Channel,col:edge,id:u.Id);
        if (applied) dirty=true;
        else status.text=sim.LastError;
        nextInspectorUpdate=0;
        RefreshInspector();
    }

    void RefreshFacing(CanonicalUnit u)
    {
        var port=MainOpening(u);
        int edge=FacingEdge(u,port);
        bool anchor=u.Ability=="obs_phase";
        bool showFlow=!anchor && sim.Modern && !sim.FirstField && u.Channel>0;
        flowRow.style.display=showFlow ? DisplayStyle.Flex : DisplayStyle.None;
        bool canTurn=false, canSwitch=false;
        for (int i=0;i<edgeButtons.Length;i++)
        {
            bool enabled=CanTurn(u,port,i);
            edgeButtons[i].EnableInClassList("current",edge==i);
            edgeButtons[i].SetEnabled(enabled);
            canTurn |= enabled;
        }
        if (showFlow) for (int i=0;i<flowButtons.Length;i++)
        {
            bool enabled=CanChangeFlow(u,edge,(GateFlow)i);
            flowButtons[i].EnableInClassList("current",(int)u.Flow==i);
            flowButtons[i].SetEnabled(enabled);
            canSwitch |= enabled;
        }
        if (anchor)
        {
            facingTitle.text="镜面朝向";
            facingValue.text=EdgeNames[edge]+(edge%2==0 ? " · 竖直" : " · 水平");
            bool active=sim.Anchor==u && sim.FieldLoad>sim.OpenGates*2;
            facingNote.text=active ? "双面镜已开启  ·  2 能量 / 秒" : "等待供能 · 已保留镜面朝向";
            return;
        }
        if (sim.Lab!=null)
        {
            facingTitle.text=port==sim.Lab.A ? "A 门朝向" : "B 门朝向";
            facingValue.text=EdgeNames[edge]+" · "+port?.Number+" 号";
            facingNote.text=sim.Lab.Linked ? "实验门已连接" : "实验门未连接";
            return;
        }
        double wait=sim.SecondsUntil(u.RetuneAt);
        facingTitle.text="主门朝向";
        facingValue.text=EdgeNames[edge]+" · "+(u.Channel==0 ? "未编号" : u.Channel.ToString("00")+" 号");
        facingNote.text=wait>0 ? $"调度冷却  {System.Math.Max(.1,wait):0.0} 秒" :
            !u.ObsSpace ? "静默仅通右边 · 空间态可转向" :
            !canTurn ? "没有可转向的空闲边线" :
            u.Channel==0 ? "可先选方向，再到空间调度编号" :
            showFlow && !canSwitch ? "同号配对限制通行类型" :
            u.HasSideGates ? "只调主门，保留独立边线" : "转向保留门号和通行类型";
    }
}
