using System;

namespace GeneGearSim.Canonical
{
    // Zero is the two-way mode used by the original commands and checkpoints.
    public enum GateFlow { Pair, Entrance, Exit }

    public sealed partial class CanonicalUnit
    {
        internal EdgePortal[] Sides;
        public EdgePortal SideGate(int edge) => Sides!=null && (uint)edge<4 ? Sides[edge] : null;
        public bool HasSideGates
        {
            get
            {
                if (Sides!=null) foreach(var p in Sides) if (p!=null && p.Number>0) return true;
                return false;
            }
        }
    }

    public sealed partial class CanonicalSimulation
    {
        // Build directed links from live nodes on every power or topology change. Each
        // entrance keeps its own edge. Several entrances may share one powered exit.
        readonly EdgePortal[] firstPort=new EdgePortal[MaxChannels+1];
        readonly EdgePortal[] lastPort=new EdgePortal[MaxChannels+1];
        readonly EdgePortal[] terminal=new EdgePortal[MaxChannels+1];
        readonly int[] entering=new int[MaxChannels+1];

        public bool CanAssign(CanonicalUnit node,int number,GateFlow flow) =>
            ChannelAvailable(node,-1,number,flow);

        public bool CanAssignSide(CanonicalUnit node,int edge,int number,GateFlow flow)
        {
            if (FieldRevision<3 || node==null || !node.Alive || node.Ability!="obs_node" ||
                (uint)edge>=4 || edge==node.Facing || (uint)flow>(uint)GateFlow.Exit) return false;
            var existing=node.SideGate(edge);
            if (existing!=null && SecondsUntil(existing.RetuneAt)>0) return false;
            if (number==0) return existing!=null && existing.Number>0;
            // A right-hand opening already built in space mode keeps its controls in silence.
            if (!node.ObsSpace && (edge!=0 || existing==null || existing.Number==0)) return false;
            return Room(node.Row,node.Col,edge) && ChannelAvailable(node,edge,number,flow);
        }

        public bool LinkSideGate(int id,int number,int edge,GateFlow flow=GateFlow.Pair)
        {
            var node=UnitById(id);
            if (!Live || !CanAssignSide(node,edge,number,flow)) return Reject("该边线未开放、调度冷却中或编号已占用");
            SetSideGate(node,edge,number,flow);
            RefreshPausedNetwork();
            LastError="";
            return true;
        }

        void SetSideGate(CanonicalUnit node,int edge,int number,GateFlow flow)
        {
            if (node.Sides==null) node.Sides=new EdgePortal[4];
            if (node.Sides[edge]==null)
                node.Sides[edge]=new EdgePortal { Node=node, Edge=(CellEdge)edge, Additional=true };
            var port=node.Sides[edge];
            port.Number=number;
            port.SideFlow=number==0 ? GateFlow.Pair : flow;
            port.SideRetune=Time+(node.ObsScatter ? .5 : 2);
        }

        public bool CanMoveSideGate(CanonicalUnit node,int from,int to) =>
            Live && node!=null && node.ObsSpace && from!=to && to!=node.Facing &&
            CanAssignSide(node,from,0,GateFlow.Pair) && FreeEdge(node,to);

        // Keep the same endpoint in the channel. A close followed by an open would briefly
        // reallocate power and could generate projections between two halves of a move.
        internal bool MoveSideGate(int id,int from,int to)
        {
            var node=UnitById(id);
            if (!CanMoveSideGate(node,from,to)) return Reject("请选择可调度的边线门和空闲格边");
            var source=node.SideGate(from);
            // Orders in flight refer to the opening object. Leave a cooling, empty slot behind.
            node.Sides[from]=node.Sides[to];
            node.Sides[to]=source;
            SetSideGate(node,from,0,GateFlow.Pair);
            node.Sides[from].Edge=(CellEdge)from;
            source.Edge=(CellEdge)to;
            source.SideRetune=node.Sides[from].RetuneAt;
            RefreshPausedNetwork();
            LastError="";
            return true;
        }

        // The primary control rotates into a free edge. An occupied or cooling
        // opening must never be overwritten by turning the primary gate.
        public bool FreeEdge(CanonicalUnit node,int edge)
        {
            if (node==null || !Room(node.Row,node.Col,edge)) return false;
            var side=node.SideGate(edge);
            return side==null || side.Number==0 && SecondsUntil(side.RetuneAt)==0;
        }

        bool ChannelAvailable(CanonicalUnit node,int replaceEdge,int number,GateFlow flow)
        {
            if (!Modern || node==null || !node.Alive || node.Ability!="obs_node" ||
                number<0 || number>MaxChannels || (uint)flow>(uint)GateFlow.Exit) return false;
            if (FirstField && flow!=GateFlow.Pair) return false;
            if (number==0) return true;
            int peers=0;
            bool Accept(GateFlow active)
            {
                if (flow==GateFlow.Pair) return active==GateFlow.Pair && ++peers<=1;
                return active!=GateFlow.Pair && (flow!=GateFlow.Exit || active!=GateFlow.Exit);
            }
            // Include all owned endpoints, including any temporarily shut down.
            foreach(var other in Units)
            {
                if (!other.Alive || other.Ability!="obs_node") continue;
                if ((other!=node || replaceEdge!=-1) && other.Channel==number && !Accept(other.Flow)) return false;
                if (other.Sides==null) continue;
                foreach(var side in other.Sides)
                    if (side!=null && side.Number==number && (other!=node || (int)side.Edge!=replaceEdge) &&
                        !Accept(side.Flow)) return false;
            }
            return true;
        }

        bool ValidChannels(CanonicalUnit node)
        {
            if (!CanAssign(node,node.Channel,node.Flow)) return false;
            if (node.Sides!=null) foreach(var p in node.Sides)
                if (p!=null && !ChannelAvailable(node,(int)p.Edge,p.Number,p.Flow)) return false;
            return true;
        }

        // A unit in reserve has no claim on a live channel. Restore its primary
        // opening first, then side openings clockwise, never displacing a live pair.
        void RestoreChannels(CanonicalUnit node)
        {
            int[] saved=null;
            if (node.Sides!=null)
            {
                saved=new int[4];
                foreach(var p in node.Sides) if (p!=null) { saved[(int)p.Edge]=p.Number; p.Number=0; }
            }
            if (node.Channel!=0 && !CanAssign(node,node.Channel,node.Flow)) node.Channel=0;
            if (saved==null) return;
            foreach(var p in node.Sides)
            {
                if (p==null) continue;
                int edge=(int)p.Edge;
                if (ChannelAvailable(node,edge,saved[edge],p.Flow)) p.Number=saved[edge];
            }
        }

        void ConnectPort(EdgePortal p)
        {
            var node=p.Node;
            int edge=(int)p.Edge;
            Ports.Add(p);
            if (p.Number==0 || !node.ObsSpace && edge!=0 || !Room(node.Row,node.Col,edge) ||
                Cells[node.Row,node.Col].JamUntil>Time ||
                Cells[node.Row+p.NormalRow,node.Col+p.NormalCol].JamUntil>Time) return;
            RegisterPort(p);
        }

        void ResetPorts()
        {
            foreach(var port in Ports)
            {
                port.Online=false;
                port.To=null;
                port.Next=null;
            }
            Ports.Clear();
            Array.Clear(firstPort,0,firstPort.Length);
            Array.Clear(lastPort,0,lastPort.Length);
            Array.Clear(terminal,0,terminal.Length);
            Array.Clear(entering,0,entering.Length);
        }

        void RegisterPort(EdgePortal port)
        {
            int n=port.Number;
            if (port.Flow==GateFlow.Exit || port.Flow==GateFlow.Pair && firstPort[n]!=null)
            {
                terminal[n]=port;
                return;
            }
            if (lastPort[n]==null) firstPort[n]=port;
            else lastPort[n].Next=port;
            lastPort[n]=port;
            entering[n]++;
        }

        int RequestedPorts(int capacity)
        {
            int demand=0;
            for(int n=1;n<=MaxChannels && capacity-demand>=2;n++)
                if (terminal[n]!=null && entering[n]>0)
                    demand+=Math.Min(1+entering[n],capacity-demand);
            return demand;
        }

        // Forecast and commit use the same allocation. Endpoints are powered before the
        // anchor and an unpaired entrance never consumes a spare unit of capacity.
        int AllocateNetworkPower(double balance,double step,bool anchor,out int stage,out bool mirror)
        {
            int requested=RequestedPorts(GateCapacity);
            stage=FeedStage(requested*2+(anchor ? 2 : 0),balance,step);
            int capacity=stage==0 ? 0 : stage==1 ? Math.Min(2,requested) : requested;
            double charge=2*Math.Max(step,.05);
            while (capacity>0 && balance<capacity*charge) capacity--;
            int open=capacity==requested ? requested : RequestedPorts(capacity);
            mirror=anchor && stage>0 && balance>=(open+1)*charge;
            return open;
        }

        void PowerPorts(int capacity)
        {
            OpenGates=0;
            for(int n=1;n<=MaxChannels && OpenGates+2<=capacity;n++)
            {
                var exit=terminal[n];
                if (exit==null || firstPort[n]==null) continue;
                exit.Online=true;
                OpenGates++;
                for(var port=firstPort[n];port!=null && OpenGates<capacity;port=port.Next)
                {
                    port.Online=true;
                    port.To=exit;
                    if (exit.Flow==GateFlow.Pair) exit.To=port;
                    OpenGates++;
                }
            }
        }

        // A one-way exit is powered, but walking across it cannot take a unit backwards.
        public EdgePortal Other(EdgePortal gate) =>
            gate!=null && gate.Online && gate.Present && gate.To!=null && gate.To.Present ? gate.To : null;
    }
}
