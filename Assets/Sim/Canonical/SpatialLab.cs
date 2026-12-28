using System;
using System.Collections.Generic;
using System.Text;

namespace GeneGearSim.Canonical
{
    public enum CellEdge { East, South, West, North }
    public enum LabCircuit { Gates, Mirror, Gravity }
    public enum LinkState { Open, Off, Missing, Unpaired, NoPower }
    public enum SpatialEventKind { Transit, Shutdown, MirrorShot, MirrorStrike, ImageLost, LinkedKill }

    // Coordinates refer to cell centres. The edge and its outward normal also drive the renderer.
    public sealed class EdgePortal
    {
        public CanonicalUnit Node { get; internal set; }
        public int Number { get; internal set; } = 1;
        public CellEdge Edge { get; internal set; }
        // A normal opening follows the node's existing controls. Additional openings
        // keep their own number, direction and cooldown, even while power is lost.
        public bool Additional { get; internal set; }
        internal GateFlow SideFlow;
        internal double SideRetune;
        public GateFlow Flow => Additional ? SideFlow : Node?.Flow ?? GateFlow.Pair;
        public double RetuneAt => Additional ? SideRetune : Node?.RetuneAt ?? 0;
        // Live routes in a full campaign. The lab continues to use its fixed circuit.
        public bool Online { get; internal set; }
        internal EdgePortal Next, To;
        public bool Present => Node != null && Node.Alive;
        public int NormalRow => Edge == CellEdge.South ? 1 : Edge == CellEdge.North ? -1 : 0;
        public int NormalCol => Edge == CellEdge.East ? 1 : Edge == CellEdge.West ? -1 : 0;
        public double Row => Node.Row + .5 * NormalRow;
        public double Col => Node.Col + .5 * NormalCol;
        // Clockwise quarter turns from the inward normal of this edge to the exit's outward normal.
        internal int TurnsTo(EdgePortal exit) => ((int)exit.Edge-(int)Edge+2)&3;

        internal bool Approaching(CanonicalEnemy enemy,double walkSpeed)
        {
            double dr=enemy.PosRow-Row, dc=enemy.ColF-Col;
            if (dr*NormalRow+dc*NormalCol<0 || Math.Abs(dr*NormalCol-dc*NormalRow)>.5) return false;
            return enemy.DriftRow*NormalRow+(enemy.DriftCol-walkSpeed)*NormalCol<0;
        }

        // Test the actual movement segment against the finite edge, from the exterior.
        internal bool Crossed(double r0,double c0,double r1,double c1)
        {
            double start = (r0-Row)*NormalRow + (c0-Col)*NormalCol;
            double end = (r1-Row)*NormalRow + (c1-Col)*NormalCol;
            if (start < 0 || end > 0 || start <= end) return false;
            double t = start/(start-end);
            double along = (r0+(r1-r0)*t-Row)*NormalCol - (c0+(c1-c0)*t-Col)*NormalRow;
            return Math.Abs(along) <= .5;
        }
    }

    public readonly struct SpatialEvent
    {
        public readonly SpatialEventKind Kind;
        public readonly double Row, Col, EndRow, EndCol;
        public readonly int Source, Target;
        public SpatialEvent(SpatialEventKind kind, double row, double col, double endRow, double endCol,
                            int source = 0, int target = 0)
        {
            Kind = kind; Row = row; Col = col; EndRow = endRow; EndCol = endCol;
            Source = source; Target = target;
        }
    }

    // A projection is a shallow view of its source. It never enters Units, Enemies or a spawn batch.
    public sealed class MirrorImage
    {
        public readonly CanonicalUnit Friend;
        public readonly CanonicalEnemy Enemy;
        public string TemporaryPart { get; internal set; }
        public int SourceId => Friend?.Id ?? Enemy.Id;
        // An image references the live source. No second combatant or recursive copy is created.
        public int Depth => 1;
        public int SourceHand => Friend?.Hand ?? Enemy.Hand;
        public int Hand => SourceHand==2 ? 2 : -SourceHand;
        public MirrorSegment Surface { get; internal set; }
        public double AimYaw { get; private set; }
        public bool Aimed { get; private set; }
        internal void Aim(double time,double r,double c)
        {
            LastShot=time;
            Aimed=Math.Abs(c-Col)+Math.Abs(r-Row)>1e-6;
            if (Aimed) AimYaw=Math.Atan2(c-Col,Row-r)*(180/Math.PI);
        }
        public bool Hostile => Enemy != null;
        public bool Alive => Hostile ? Enemy.Alive : Friend.Alive && Integrity > 0;
        public double Health => Hostile ? Enemy.Hp : Integrity;
        internal static double MaxIntegrity(double hp) => hp * .35;
        public double Maximum => Hostile ? Enemy.MaxHp : MaxIntegrity(Friend.MaxHp);
        public double Row { get; internal set; }
        public double Col { get; internal set; }
        public double LastShot { get; internal set; } = -10;
        public double LastHit { get; internal set; } = -10;
        public double CooldownAt(double time) => Math.Max(0,(Hostile ? Enemy.NextImageAttack : Friend.NextImageAttack)-time);
        public int Lane => (int)Math.Floor(Row + .5);
        // Damage belongs to the source. Cycling power or recalling the source cannot heal the image.
        internal double Integrity { get => Friend.ImageIntegrity; set => Friend.ImageIntegrity = value; }
        internal MirrorImage(CanonicalUnit friend)
        {
            Friend = friend;
            if (Integrity <= 0) Integrity = Maximum;
        }
        internal MirrorImage(CanonicalEnemy enemy) { Enemy = enemy; }
    }

    // Kept with completed wave reports. Mass samples measure the first second inside the field.
    public sealed class SpatialReport
    {
        public int NumberA, NumberB, Crossings, PairChanges, MirrorShots, EnemyCopies, LinkedKills, ImagesLost;
        public CellEdge EdgeA, EdgeB;
        public int NodeLosses, PowerTrips, MirrorTrips;
        public int SafeClosures => NodeLosses + PowerTrips + MirrorTrips;
        public double PeakLoad, EnergySpent, GateEnergy;
        public int LightCount, HeavyCount;
        public double LightShift, HeavyShift;
        public string Route = "";
        internal SpatialReport Snapshot() => (SpatialReport)MemberwiseClone();
    }

    public sealed class SpatialLab
    {
        public const int Waves = 3, Channels = 4;
        public const double GateCost = 2, MirrorCost = 2;
        public const int MirrorReach = 3;
        public const double Recovery = 3, MirrorPower = .65;
        public readonly EdgePortal A = new EdgePortal { Edge = CellEdge.East };
        public readonly EdgePortal B = new EdgePortal { Edge = CellEdge.West };
        readonly CanonicalSimulation sim;
        public CanonicalUnit Anchor { get; private set; }
        public CanonicalUnit Collector { get; private set; }
        public bool LinkEnabled { get; private set; } = true;
        public bool MirrorEnabled { get; private set; } = true;
        public bool FieldEnabled { get; private set; } = true;
        public bool LinkTripped { get; private set; }
        public bool MirrorTripped { get; private set; }
        public bool Paired => A.Present && B.Present && A.Number == B.Number;
        public LinkState State => !A.Present || !B.Present ? LinkState.Missing :
            A.Number != B.Number ? LinkState.Unpaired : !LinkEnabled ? LinkState.Off :
            LinkTripped || !A.Node.EnergyActive || !B.Node.EnergyActive ? LinkState.NoPower : LinkState.Open;
        public bool Linked => State == LinkState.Open;
        public bool MirrorReady => sim.ActiveWaveId >= 2;
        public bool FieldReady => sim.ActiveWaveId >= 3;
        public bool Reflecting => MirrorReady && MirrorEnabled && !MirrorTripped && Anchor != null && Anchor.Alive;
        public bool Pulling => FieldReady && FieldEnabled && Collector != null && Collector.Alive;
        public double Load => (Linked ? 2*GateCost : 0) + (Reflecting ? MirrorCost : 0);
        public double MirrorRow => Anchor.Row + (Anchor.Row+1 < sim.Rows ? .5 : -.5);
        public int MirrorStart => Math.Max(0,Anchor.Col-MirrorReach);
        public int MirrorEnd => Math.Min(sim.Cols-1,Anchor.Col+MirrorReach);
        public SpatialReport Wave { get; private set; } = new SpatialReport();
        readonly List<MirrorImage> images = new List<MirrorImage>();
        public IReadOnlyList<MirrorImage> Images => images;
        public event Action<SpatialEvent> Presented;
        internal void Present(SpatialEvent cue) => Presented?.Invoke(cue);

        internal SpatialLab(CanonicalSimulation simulation) { sim = simulation; }

        // Only combat and card cooldowns need fixed ticks. Idle preparation is unbounded.
        public bool NeedsStep
        {
            get
            {
                if (sim.Phase != SimPhase.Prep) return true;
                foreach (var slot in sim.Cards) if (slot.Cooldown > 0) return true;
                return false;
            }
        }

        // Stable, locale-independent checks for a replay that has the correct score but wrong spatial state.
        public string ReplayState()
        {
            var text = new StringBuilder();
            void Add(FormattableString line) => text.Append(FormattableString.Invariant(line));
            Add($"{A.Node?.Id}:{A.Number}:{A.Edge}/{B.Node?.Id}:{B.Number}:{B.Edge}/{LinkEnabled}/{LinkTripped}");
            Add($"/{Anchor?.Id}:{MirrorEnabled}:{MirrorTripped}/{Collector?.Id}:{FieldEnabled}/{sim.Time:F6}");
            Add($"/{Wave.Crossings}:{Wave.PairChanges}:{Wave.Route}:{Wave.NodeLosses}:{Wave.PowerTrips}:{Wave.MirrorTrips}");
            Add($"/{Wave.EnergySpent:F6}:{Wave.GateEnergy:F6}/{Wave.LightCount}:{Wave.LightShift:F6}/{Wave.HeavyCount}:{Wave.HeavyShift:F6}");
            Add($"/{Wave.EnemyCopies}:{Wave.MirrorShots}:{Wave.LinkedKills}:{Wave.ImagesLost}");
            void Unit(CanonicalUnit u)
            {
                Add($"|{u.Id}:{u.CardId},{u.Row},{u.Col},{u.Hp:F6},{u.Cooldown:F6},{u.EnergyActive}");
                Add($",{u.ImageRecovery:F6},{u.ImageIntegrity:F6},{u.NextImageAttack:F6},{u.PhaseTimer:F6}");
            }
            foreach (var u in sim.Units) Unit(u);
            text.Append("/bench");
            foreach (var u in sim.Bench) Unit(u);
            foreach (var e in sim.Enemies)
            {
                Add($"|{e.Id}:{e.TypeId},{e.Mass},{e.ComparisonPair},{e.PosRow:F6},{e.ColF:F6},{e.Hp:F6},{e.DriftRow:F6},{e.Transited}");
                Add($",{e.SampleTime:F6},{e.SampleStart:F6},{e.NextImageAttack:F6}");
            }
            foreach (var image in images) Add($"|i{image.SourceId},{image.Row:F6},{image.Col:F6},{image.Health:F6}");
            foreach (var slot in sim.Cards) Add($"|{slot.DefId}:{slot.Cooldown:F6}");
            return text.ToString();
        }

        public string Limit(CardDef def)
        {
            if (def.Ability == "obs_node" && A.Present && B.Present) return "实验限一对节点";
            if (def.Ability == "obs_phase" && Anchor != null && Anchor.Alive) return "实验限一座相位锚";
            if (def.Ability == "obs_space" && Collector != null && Collector.Alive) return "实验限一名空间观察者";
            return "";
        }

        bool Fail(string message)
        {
            sim.LastError = message;
            return false;
        }

        internal bool Configure(int end,int number,int side)
        {
            if ((end != 0 && end != 1) || number < 1 || number > Channels || side < 0 || side > 3)
                return Fail("请选择节点、编号和边线");
            var port = end == 0 ? A : B;
            if (!port.Present) return Fail("先补建缺失的观测节点");
            var edge = (CellEdge)side;
            if (!CanFace(port,edge)) return Fail("边线朝向场外或与另一扇门重合");
            if (port.Number == number && port.Edge == edge) return false;
            port.Number = number;
            port.Edge = edge;
            if (sim.Phase == SimPhase.Wave) Wave.PairChanges++;
            sim.LastError = "";
            return true;
        }

        public bool CanFace(EdgePortal port,CellEdge edge) =>
            (port == A || port == B) && port.Present && (uint)edge <= (uint)CellEdge.North &&
            ValidEdge(port.Node,edge,port == A ? B : A);

        bool ValidEdge(CanonicalUnit node,CellEdge edge,EdgePortal peer)
        {
            int nr = node.Row + (edge == CellEdge.South ? 1 : edge == CellEdge.North ? -1 : 0);
            int nc = node.Col + (edge == CellEdge.East ? 1 : edge == CellEdge.West ? -1 : 0);
            return nr >= 0 && nr < sim.Rows && nc >= 0 && nc < sim.Cols &&
                (!peer.Present || peer.Row != (node.Row+nr)*.5 || peer.Col != (node.Col+nc)*.5);
        }

        internal bool Switch(int circuit,int value)
        {
            if (value != 0 && value != 1) return Fail("无效开关");
            bool on = value == 1;
            switch ((LabCircuit)circuit)
            {
                case LabCircuit.Gates:
                    if (on && !Paired) return Fail("两座观测节点需要使用相同编号");
                    if (on && (!A.Node.EnergyActive || !B.Node.EnergyActive || sim.Energy < 2*GateCost))
                        return Fail("节点需供电且至少保留 4 能量");
                    if (on == LinkEnabled && !LinkTripped) return false;
                    LinkEnabled = on;
                    LinkTripped = false;
                    break;
                case LabCircuit.Mirror:
                    if (!MirrorReady || Anchor == null) return Fail("第二波起需要一座相位锚");
                    if (on && sim.Energy < MirrorCost) return Fail("至少保留 2 能量");
                    if (on == MirrorEnabled && !MirrorTripped) return false;
                    MirrorEnabled = on;
                    MirrorTripped = false;
                    SyncImages();
                    break;
                case LabCircuit.Gravity:
                    if (!FieldReady || Collector == null) return Fail("第三波起需要空间观察者");
                    if (on == FieldEnabled) return false;
                    FieldEnabled = on;
                    break;
                default: return Fail("无效装置");
            }
            sim.LastError = "";
            return true;
        }

        // Slots stay attached to a particular node even if a different device is removed.
        internal void SyncDevices()
        {
            bool lostA = A.Node != null && (!A.Present || !sim.Units.Contains(A.Node));
            bool lostB = B.Node != null && (!B.Present || !sim.Units.Contains(B.Node));
            if ((lostA || lostB) && A.Node != null && B.Node != null && LinkEnabled &&
                !LinkTripped && A.Number == B.Number) CloseLink(false);
            if (lostA) A.Node = null;
            if (lostB) B.Node = null;
            Anchor = Collector = null;
            foreach (var u in sim.Units)
            {
                if (!u.Alive) continue;
                if (u.Ability == "obs_phase") Anchor = u;
                if (u.Ability == "obs_space") Collector = u;
                if (u.Ability != "obs_node" || u == A.Node || u == B.Node) continue;
                var port = A.Node == null ? A : B;
                var peer = port == A ? B : A;
                port.Node = u;
                for (int n=0; n<4 && !ValidEdge(u,port.Edge,peer); n++)
                    port.Edge = (CellEdge)(((int)port.Edge+1)%4);
            }
            SyncImages();
        }

        void CloseLink(bool tripped)
        {
            if (tripped) { LinkTripped = true; Wave.PowerTrips++; }
            else { LinkEnabled = false; Wave.NodeLosses++; }
            Present(new SpatialEvent(SpatialEventKind.Shutdown,A.Row,A.Col,B.Row,B.Col));
        }

        internal void Supply(double step,double netBeforeLab)
        {
            // A pair is atomic. Drop the mirror first, then latch both gates shut until manual restart.
            double budget = sim.Energy + netBeforeLab*step;
            if (Reflecting && budget + 1e-9 < Load*step)
            {
                MirrorTripped = true;
                Wave.MirrorTrips++;
                Present(new SpatialEvent(SpatialEventKind.Shutdown,MirrorRow,MirrorStart,MirrorRow,MirrorEnd));
                SyncImages();
            }
            if (Paired && LinkEnabled && !LinkTripped &&
                (!A.Node.EnergyActive || !B.Node.EnergyActive || budget + 1e-9 < Load*step)) CloseLink(true);
            Wave.PeakLoad = Math.Max(Wave.PeakLoad,Load);
            Wave.EnergySpent += Load*step;
            if (Linked) Wave.GateEnergy += 2*GateCost*step;
        }

        internal void BeginStaging()
        {
            Wave = new SpatialReport();
            SyncDevices();
        }

        internal void StartWave()
        {
            Wave.NumberA=A.Number; Wave.NumberB=B.Number;
            Wave.EdgeA=A.Edge; Wave.EdgeB=B.Edge;
        }

        // The final wave compresses several lanes onto a single defender. Keep actual bodies a
        // cell apart in the queue, so each remains visible and targetable. Projections do not block.
        internal double Advance(CanonicalEnemy enemy,double distance)
        {
            if (!FieldReady) return distance;
            foreach (var other in sim.Enemies)
            {
                if (other == enemy || !other.Alive || Math.Abs(other.PosRow-enemy.PosRow) >= .7) continue;
                double gap = enemy.ColF-other.ColF;
                if (gap < 0 || (gap == 0 && other.Id > enemy.Id)) continue;
                distance = Math.Min(distance,Math.Max(0,gap-1));
            }
            return distance;
        }

        internal void MoveThrough(CanonicalEnemy e,double row,double col)
        {
            if (!Linked || e.Transited) return;
            var from = A.Crossed(row,col,e.PosRow,e.ColF) ? A : B.Crossed(row,col,e.PosRow,e.ColF) ? B : null;
            if (from == null) return;
            var to = from == A ? B : A;
            // Each enemy may use this experimental pair once. Crossing is completed within one tick.
            e.Transited = true;
            if (e.SampleTime < 1) e.SampleTime = 0;
            e.PosRow = to.Row + to.NormalRow*.06;
            e.ColF = to.Col + to.NormalCol*.06;
            e.ChangeLane((int)Math.Floor(e.PosRow+.5));
            e.DriftRow = e.DriftCol = 0;
            Wave.Crossings++;
            Wave.Route = (from == A ? "A" : "B") + "#" + from.Number + "  " +
                ((int)Math.Floor(row+.5)+1) + " → " + (e.Row+1);
            Present(new SpatialEvent(SpatialEventKind.Transit,from.Row,from.Col,e.PosRow,e.ColF,e.Id));
        }

        public MirrorImage ImageOf(int id)
        {
            foreach (var image in images) if (image.SourceId == id && image.Alive) return image;
            return null;
        }

        bool Covered(double row,double col) =>
            Math.Abs(row-MirrorRow) <= 1 && col >= MirrorStart-.5 && col <= MirrorEnd+.5;

        internal void SyncImages()
        {
            if (!Reflecting) { images.Clear(); return; }
            for (int i=images.Count-1;i>=0;i--)
            {
                var image = images[i];
                if (!image.Alive || (image.Hostile ? !Covered(image.Enemy.PosRow,image.Enemy.ColF) :
                    !sim.Units.Contains(image.Friend) || !Covered(image.Friend.Row,image.Friend.Col) ||
                    image.Friend.ImmuneReality || image.Friend.ImageRecovery > 0)) images.RemoveAt(i);
            }
            foreach (var u in sim.Units)
            {
                if (!u.Alive || u.Ability != "obs_ranger" || u.ImmuneReality ||
                    u.ImageRecovery > 0 || !Covered(u.Row,u.Col)) continue;
                var image = ImageOf(u.Id);
                if (image == null) { image = new MirrorImage(u); images.Add(image); }
                image.Row = 2*MirrorRow - u.Row; image.Col = u.Col;
                image.Surface=new MirrorSegment(MirrorRow,MirrorStart-.5,MirrorRow,MirrorEnd+.5,1);
            }
            foreach (var e in sim.Enemies)
            {
                if (!e.Alive || !Covered(e.PosRow,e.ColF)) continue;
                var image = ImageOf(e.Id);
                if (image == null)
                {
                    image = new MirrorImage(e);
                    images.Add(image);
                    Wave.EnemyCopies++;
                }
                image.Row = 2*MirrorRow-e.PosRow; image.Col = e.ColF;
                image.Surface=new MirrorSegment(MirrorRow,MirrorStart-.5,MirrorRow,MirrorEnd+.5,1);
            }
        }
    }
}
