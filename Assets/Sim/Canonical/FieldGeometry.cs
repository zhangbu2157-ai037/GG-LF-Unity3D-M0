using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalUnit
    {
        public int Facing, Channel, ExitTurns;
        public GateFlow Flow;
        public double RetuneAt, NextShield, NextTransit;
        internal EdgePortal Gate;
    }
    public sealed partial class WebCell { public int Shard; }
    public sealed partial class CanonicalEnemy
    {
        public int Visited, ExitTurns;
        public double NextFlip, TransitUntil;
    }

    // One geometric representation is used for preview, drawing, projection and actual crossing tests.
    public readonly struct MirrorSegment
    {
        public readonly double R0,C0,R1,C1,Depth;
        public readonly bool Fragment;
        public bool Diagonal => R0!=R1 && C0!=C1;
        public MirrorSegment(double r0,double c0,double r1,double c1,double depth,bool fragment=false)
        { R0=r0; C0=c0; R1=r1; C1=c1; Depth=depth; Fragment=fragment; }

        public bool Reflect(double row,double col,out double r,out double c)
        {
            r=c=0;
            double dr=R1-R0, dc=C1-C0, length=dr*dr+dc*dc;
            if (length<1e-9) return false;
            double t=((row-R0)*dr+(col-C0)*dc)/length;
            if (t<0 || t>1) return false;
            double pr=R0+t*dr,pc=C0+t*dc;
            double d=(pr-row)*(pr-row)+(pc-col)*(pc-col);
            if (d<1e-8 || d>Depth*Depth+1e-8) return false;
            r=2*pr-row; c=2*pc-col;
            return true;
        }
        public bool Crosses(double r0,double c0,double r1,double c1)
        {
            double sr=R1-R0,sc=C1-C0,dr=r1-r0,dc=c1-c0;
            double det=dr*sc-dc*sr;
            if (Math.Abs(det)<1e-9) return false;
            double t=((R0-r0)*sc-(C0-c0)*sr)/det;
            double u=((R0-r0)*dc-(C0-c0)*dr)/det;
            return t>0 && t<=1 && u>=0 && u<=1;
        }
    }

    public sealed partial class CanonicalSimulation
    {
        public const int MaxChannels=8;
        public readonly List<EdgePortal> Ports=new List<EdgePortal>();
        public readonly List<MirrorSegment> Mirrors=new List<MirrorSegment>();
        public readonly List<MirrorImage> Copies=new List<MirrorImage>();
        readonly Dictionary<int,MirrorImage> reflections=new Dictionary<int,MirrorImage>();
        public CanonicalUnit Anchor { get; private set; }
        public int GateCapacity { get; private set; }
        public int OpenGates { get; private set; }
        public int StatCrossings, StatImages, StatLinkedKills, StatLostImages, StatFlips;
        public double FieldLoad { get; private set; }
        public int SupplyStage { get; private set; }=3;
        public int ShardEdge;
        public double PeakFieldLoad;
        public bool Reflecting => Lab?.Reflecting ?? Mirrors.Count>0;
        public IReadOnlyList<MirrorImage> Images => Lab==null ? Copies : Lab.Images;
        public MirrorImage ImageOf(int id) => Lab!=null ? Lab.ImageOf(id) :
            reflections.TryGetValue(id,out var image) && image.Alive ? image : null;

        // Orders can be issued back to back with the board paused. Refresh topology without
        // charging another tick of energy. Earlier tapes saw these changes on the next step.
        void RefreshPausedNetwork()
        {
            if (FieldRevision<3 || !FactionHas("third")) return;
            RefreshNetwork(0);
            SyncCopies();
        }

        public bool LinkGate(int id,int channel,int edge,GateFlow flow=GateFlow.Pair)
        {
            var node=UnitById(id);
            if (!Modern || !Live || node==null || !node.Alive || node.Ability!="obs_node" ||
                edge<0 || edge>3 || channel<0 || channel>MaxChannels) return Reject("只有观测节点能改配边线门");
            if (channel!=0 && !node.ObsSpace && edge!=0) return Reject("静默仅朝右，空间态可开放四向");
            if (SecondsUntil(node.RetuneAt)>0) return Reject("调度冷却中");
            if (channel!=0 && !Room(node.Row,node.Col,edge)) return Reject("开口必须指向地图内");
            if (node.SideGate(edge)!=null && !FreeEdge(node,edge)) return Reject("这条边已有门或仍在冷却");
            if (!CanAssign(node,channel,flow)) return Reject("同号限一对双向门，或多个单向入口和一个出口");
            if (node.Sides!=null) node.Sides[edge]=null;
            node.Facing=edge; node.Channel=channel; node.Flow=flow;
            node.RetuneAt=Time+(node.ObsScatter ? .5 : 2);
            RefreshNetwork(0);
            if (FieldRevision>=3) SyncCopies();
            LastError=""; return true;
        }
        public bool TurnEdge(int id,int edge)
        {
            if (!Live || !Modern || edge<0 || edge>3 || !FactionHas("third")) return false;
            var a=UnitById(id);
            if (id==0) ShardEdge=edge;
            else if (a!=null && a.Alive && a.Ability=="obs_phase" && Room(a.Row,a.Col,edge)) a.Facing=edge;
            else return Reject("镜面须朝向地图内");
            RefreshNetwork(0); SyncCopies(); LastError=""; return true;
        }
        public bool Room(int r,int c,int edge) => edge>=0 && edge<=3 &&
            InBounds(r+(edge==1 ? 1 : edge==3 ? -1 : 0),c+(edge==0 ? 1 : edge==2 ? -1 : 0),Rows,Cols);

        static double MaxCurve(CanonicalUnit u) => u.Def.MaxDrain>0 ? u.Def.MaxDrain : 16;
        public bool Disturbed(CanonicalUnit target)
        {
            foreach(var u in Units)
            {
                if (u==target || !u.Alive || !u.EnergyActive) continue;
                if ((u.Ability=="obs_gravity" || u.Ability=="obs_space" ||
                    u.Ability=="obs_curvature" && u.CurveDrain>=MaxCurve(u)) && Near(u,target,2)) return true;
            }
            foreach(var field in GravityLensFields)
                if (field.ExpiresAt>Time && Math.Abs(field.Row-target.Row)<=2 && Math.Abs(field.Col-target.Col)<=2) return true;
            return false;
        }

        void RefreshNetwork(double step)
        {
            if (!Modern) return;
            if (!FactionHas("third")) { RefreshOrders(); return; }
            ResetPorts(); Mirrors.Clear(); Anchor=null;
            int baseLevel=ELevel, level=baseLevel, reserve=0;
            foreach(var u in Units)
            {
                if (!u.Alive || !u.EnergyActive) continue;
                if (u.Ability=="obs_phase") Anchor=u;
                if (u.Ability=="obs_curvature") reserve+=(int)((MaxCurve(u)-u.CurveDrain)/4);
                if (u.Ability!="obs_node") continue;
                // EMP can amplify the host itself, but a tag adds at most one gate.
                level=Math.Max(level,FieldRevision>=3 ? Math.Min(baseLevel+1,u.Level) : u.Level);
                if (u.Gate==null) u.Gate=new EdgePortal { Node=u };
                var port=u.Gate;
                // Single-opening nodes keep their classic fallback. On a node with
                // several numbers only the actual right-hand edge works in silence.
                int edge=u.ObsSpace || u.HasSideGates ? u.Facing : 0;
                port.Number=u.Channel; port.Edge=(CellEdge)edge;
                ConnectPort(port);
                if (u.Sides!=null) foreach(var side in u.Sides)
                    if (side!=null && side.Number>0) ConnectPort(side);
            }
            GateCapacity=Math.Min(MaxChannels*2,2+level+reserve);
            double balance=Energy+Math.Max(0,EnergyPerSecond(true))*step;
            int capacity=AllocateNetworkPower(balance,step,Anchor!=null,out int stage,out bool mirror);
            SupplyStage=stage;
            PowerPorts(capacity);
            FieldLoad=OpenGates*2;
            RefreshOrders();
            if (mirror)
            {
                FieldLoad+=2;
                AnchorPath(Mirrors,Anchor,Anchor.Facing,SupplyStage);
            }
            PeakFieldLoad=Math.Max(PeakFieldLoad,FieldLoad);
            for(int r=0;r<Rows;r++)
            for(int c=0;c<Cols;c++)
                if (Cells[r,c].Shard>0) AddMirror(r,c,Cells[r,c].Shard-1,0,1,true);
        }

        bool Singular(int row,int col)
        {
            var u=UnitAtCell(row,col);
            if (u!=null && u.Ability=="obs_gravity" && u.EnergyActive) return true;
            foreach(var lens in GravityLensFields) if (lens.ExpiresAt>Time && lens.Row==row && lens.Col==col) return true;
            return false;
        }
        public void TraceMirror(List<MirrorSegment> path,int row,int col,int edge,int span,int depth,bool fragment)
        {
            if (path==null || !Room(row,col,edge) || span<0 || span>15 || depth<=0) return;
            int nr=edge==1 ? 1 : edge==3 ? -1 : 0, nc=edge==0 ? 1 : edge==2 ? -1 : 0;
            int tr=nc, tc=-nr;
            double r=row+nr*.5, c=col+nc*.5;
            void Line(double a,double b,double x,double y)
            {
                x=Math.Min(Rows-.5,Math.Max(-.5,x)); y=Math.Min(Cols-.5,Math.Max(-.5,y));
                a=Math.Min(Rows-.5,Math.Max(-.5,a)); b=Math.Min(Cols-.5,Math.Max(-.5,b));
                if (x!=a || y!=b) path.Add(new MirrorSegment(a,b,x,y,depth,fragment));
            }
            double start=span+.5;
            for(int k=-span;k<=span;k++)
            {
                int rr=row+k*tr, cc=col+k*tc;
                if (!InBounds(rr,cc,Rows,Cols) || !Singular(rr,cc)) continue;
                double tipR=rr+tr*.5, tipC=cc+tc*.5;
                Line(r-tr*start,c-tc*start,r+k*tr,c+k*tc);
                Line(r+k*tr,c+k*tc,tipR,tipC);
                Line(tipR,tipC,tipR-nr*(span-k),tipC-nc*(span-k));
                return;
            }
            Line(r-tr*start,c-tc*start,r+tr*start,c+tc*start);
        }
        void AddMirror(int r,int c,int edge,int span,int depth,bool shard) =>
            TraceMirror(Mirrors,r,c,edge,span,depth,shard);

        public bool Projection(double row,double col,out double r,out double c) =>
            Projection(row,col,out r,out c,out _);
        bool Projection(double row,double col,out double r,out double c,out MirrorSegment surface)
        {
            // The first matching surface owns an image. Fragments cannot multiply an existing projection.
            foreach(var wall in Mirrors)
                // Lane uses floor(x + .5). A point beyond the outer half-cell is already off the board.
                if (wall.Reflect(row,col,out r,out c) && r>=-.5 && c>=-.5 && r<Rows-.5 && c<Cols-.5)
                { surface=wall; return true; }
            surface=default;
            r=c=0; return false;
        }
        bool PreserveHand(double r,double c)
        {
            if (SupplyStage<3) return false;
            foreach(var u in Units)
                if (u.Alive && u.Ability=="obs_space" && u.EnergyActive &&
                    Math.Abs(r-u.Row)<=2 && (u.ObsSpace || Math.Abs(c-u.Col)<=2)) return true;
            return false;
        }
        void Flip(CanonicalEnemy e)
        {
            if (e.NextFlip>Time || PreserveHand(e.PosRow,e.ColF)) return;
            e.Hand=e.Hand==2 ? 2 : -e.Hand;
            e.NextFlip=Time+.25; StatFlips++;
            if (e.Profile?.Species==Species.Agent)
            { e.WeakenTimer=3; LowerStability(e,20); }
        }
        public bool ReverseHand(int id)
        {
            var u=UnitById(id);
            if (!Modern || !Live || u==null || u.Hand==0 || Energy<12 ||
                !Units.Exists(x=>x.Alive && x.EnergyActive && x.CardId=="overclock" && Near(x,u,2)))
                return Reject("需要 12 能量和两格内的空间观察者");
            if (u.Fused && u.Lock!=2) return Reject("单锁形态已定型");
            Energy-=12;
            if (u.FlipGuard) u.FlipGuard=false; else { u.Flipped=!u.Flipped; StatFlips++; }
            if (Plan.Immunity(u.CardId,u.Hand)==0) u.Advancing=false;
            LastError=""; return true;
        }

        bool Pass(CanonicalEnemy e,EdgePortal port)
        {
            var dest=Other(port);
            if (dest==null || (e.Visited&(1<<port.Number))!=0 || e.Has(Strain.Space) && e.Flying) return false;
            e.Visited|=1<<port.Number; e.Transited=true;
            e.ExitTurns=port.TurnsTo(dest);
            e.TransitUntil=Time+.22;
            e.PosRow=dest.Node.Row+dest.NormalRow;
            e.ColF=dest.Node.Col+dest.NormalCol;
            e.ChangeLane((int)e.PosRow);
            e.DriftRow=e.DriftCol=0;
            if (port.Node.ObsHigh || dest.Node.ObsHigh) LowerStability(e,12,port.Node.ObsHigh ? port.Node : dest.Node);
            if (e.MarkTimer>0 && UnitById(e.MarkSource) is CanonicalUnit marker && marker.ObsHigh) LowerStability(e,5,marker);
            if (e.Has(Strain.Space) && e.TypeId=="wallbreaker") Energy=Math.Max(0,Energy-5);
            if (e.Has(Strain.Space) && e.TypeId=="parasite") e.WeakenTimer=2;
            StatCrossings++;
            Cue(BattleCueType.Gate,port.Node.Id,port.Node.CardId,e.Row,e.ColF,e.Id);
            if (FieldRevision>=3 && e.TypeId=="capacitor" && e.Has(Strain.Space)) Detonate(e);
            return true;
        }
        void ThroughNearestGate(CanonicalEnemy e)
        {
            foreach(var port in Ports)
                if (Math.Abs(e.PosRow-port.Row)<=1.5 && Math.Abs(e.ColF-port.Col)<=2 && Pass(e,port)) return;
        }
        EdgePortal SupportGate(CanonicalEnemy e,CanonicalEnemy friend)
        {
            foreach(var port in Ports)
            {
                var other=Other(port);
                if (other!=null && Math.Abs(port.Row-e.PosRow)<=2 && Math.Abs(port.Col-e.ColF)<=2 &&
                    Math.Abs(other.Row-friend.PosRow)<=2 && Math.Abs(other.Col-friend.ColF)<=2) return port;
            }
            return null;
        }
        void CrossField(CanonicalEnemy e,double r,double c)
        {
            foreach(var port in Ports)
                if (port.Crossed(r,c,e.PosRow,e.ColF) && Pass(e,port)) return;
            foreach(var wall in Mirrors)
                if (wall.Crosses(r,c,e.PosRow,e.ColF)) { Flip(e); break; }
        }

        public bool ExitBlocked(CanonicalUnit u,EdgePortal dest) =>
            dest==null || MoveDestinationBlocked(u,dest.Node.Row+dest.NormalRow,dest.Node.Col+dest.NormalCol);

        public bool TransitFriend(int id,int node,int edge=-1)
        {
            var u=UnitById(id);
            if (edge< -1 || edge>3 || edge>=0 && FieldRevision<3) return Reject("无效的入口边线");
            if (!Modern || !Live || u==null || !u.Alive || u.Def.MoveSpeed<=0 || SecondsUntil(u.NextTransit)>0 || u.MoveDuration>0)
                return Reject("选择可移动且未在移动中的友军");
            foreach(var port in Ports)
            {
                var dest=Other(port);
                if (dest==null || port.Node.Id!=node || !Near(u,port.Node,1) ||
                    (edge<0 ? port.Additional : (int)port.Edge!=edge)) continue;
                int r=dest.Node.Row+dest.NormalRow,c=dest.Node.Col+dest.NormalCol;
                if (ExitBlocked(u,dest)) return Reject("出口已被占用");
                u.Row=r; u.Col=c; u.NextTransit=Time+2;
                u.ExitTurns=port.TurnsTo(dest);
                if (port.Node.ObsHigh || dest.Node.ObsHigh)
                { u.HasteTimer=Math.Max(u.HasteTimer,6); u.HasteBonus=Math.Max(u.HasteBonus,.5); }
                if (FieldRevision>=3)
                {
                    RefreshPlantSynergy();
                    RefreshPausedNetwork();
                }
                StatCrossings++; Cue(BattleCueType.Gate,port.Node.Id,port.Node.CardId,r,c,id);
                LastError=""; return true;
            }
            return Reject("友军须靠近已配对的入口");
        }

        readonly HashSet<int> activeCopies=new HashSet<int>();
        readonly List<int> expiredCopies=new List<int>();
        void SyncCopies()
        {
            if (!Modern) return;
            Copies.Clear(); activeCopies.Clear();
            void Add(CanonicalUnit friend,CanonicalEnemy enemy,double row,double col)
            {
                if (!Projection(row,col,out double r,out double c,out var surface)) return;
                int id=friend?.Id ?? enemy.Id;
                if (!reflections.TryGetValue(id,out var image))
                {
                    image=enemy==null ? new MirrorImage(friend) : new MirrorImage(enemy);
                    reflections.Add(id,image);
                    if (enemy!=null) StatImages++;
                }
                image.Row=r; image.Col=c; image.Surface=surface; activeCopies.Add(id); Copies.Add(image);
            }
            if (Mirrors.Count>0)
            {
                foreach(var u in Units)
                    if (u.Alive && u!=Anchor && u.Def.Category!="build" && u.ImageRecovery<=0 &&
                        !u.ImmuneReality && u.PhaseTimer<=0) Add(u,null,u.Row,u.Col);
                foreach(var e in Enemies) if (e.Alive) Add(null,e,e.PosRow,e.ColF);
            }
            expiredCopies.Clear();
            foreach(var pair in reflections) if (!activeCopies.Contains(pair.Key)) expiredCopies.Add(pair.Key);
            foreach(int id in expiredCopies) reflections.Remove(id);
        }

        void HitEcho(MirrorImage target,double damage,string card,CanonicalUnit attacker=null,MirrorImage origin=null)
        {
            if (target==null || !target.Hostile || !target.Alive) return;
            var e=target.Enemy;
            if (e.Has(Strain.Space))
            {
                if (e.TypeId=="wallbreaker") damage=Math.Min(damage*.5,Math.Max(0,e.Hp-1));
                else if (e.TypeId=="crawler" || e.TypeId=="gearhost") damage*=.4;
            }
            target.LastHit=Time;
            DamageEnemy(e,damage,card,attacker,e.Has(Strain.Space) && e.TypeId=="wallbreaker",origin,target);
            if (!e.Alive) StatLinkedKills++;
        }

        bool EchoSupport(MirrorImage source,CanonicalUnit u)
        {
            if (u.Ability!="ark_shieldman" && u.Ability!="obs_chrono") return false;
            // A support projection restores nearby projected integrity, never turns a shield value into damage.
            MirrorImage pick=null;
            foreach(var ally in Copies)
            {
                if (ally.Hostile || !ally.Alive || ally==source || ally.Integrity>=ally.Maximum ||
                    Math.Abs(ally.Row-source.Row)>u.Range || Math.Abs(ally.Col-source.Col)>u.Range) continue;
                if (pick==null || ally.Integrity/ally.Maximum<pick.Integrity/pick.Maximum) pick=ally;
            }
            if (pick!=null)
            {
                double restore=u.Ability=="ark_shieldman" ? u.Damage*SpatialLab.MirrorPower : pick.Maximum*(u.ObsHigh ? 1 : .5);
                pick.Integrity=Math.Min(pick.Maximum,pick.Integrity+restore);
                u.NextImageAttack=Time+AttackDelay(u); source.Aim(Time,pick.Row,pick.Col);
                Cue(BattleCueType.Shield,u.Id,u.CardId,pick.Row,pick.Col,pick.SourceId,atImage:true,fromImage:source);
            }
            return true;
        }

        void EchoBattle()
        {
            if (Copies.Count==0) return;
            foreach(var image in Copies)
            {
                if (!image.Alive) continue;
                if (image.Hostile)
                {
                    var e=image.Enemy;
                    if (e.Has(Strain.Space) && e.TypeId=="shade") e.RevealUntil=Time+.25;
                    if (e.Has(Strain.Space) && e.TypeId=="mimic" && e.MirrorSwapped<=Time)
                    {
                        double r=e.PosRow,c=e.ColF;
                        e.PosRow=image.Row; e.ColF=image.Col; e.ChangeLane(image.Lane); e.MirrorSwapped=Time+12; Flip(e);
                        image.Row=r; image.Col=c;
                    }
                    if (e.StunTimer>0 || e.NextImageAttack>Time) continue;
                    MirrorImage guard=null;
                    foreach(var copy in Copies)
                        if (copy.Alive && !copy.Hostile && copy.Lane==image.Lane && Math.Abs(copy.Col-image.Col)<=.65)
                        { guard=copy; break; }
                    var unit=guard?.Friend ?? UnitAtCell(image.Lane,(int)Math.Floor(image.Col+.5));
                    if (unit==null || !unit.Alive) continue;
                    image.Aim(Time,guard?.Row ?? unit.Row,guard?.Col ?? unit.Col);
                    e.NextImageAttack=Time+e.Interval;
                    double power=EchoPower(image);
                    Cue(BattleCueType.Mirror,0,e.TypeId,guard?.Row ?? unit.Row,guard?.Col ?? unit.Col,unit.Id,
                        fromEnemy:e,atImage:guard!=null,fromImage:image);
                    if (guard==null) DamageUnit(unit,power,e.TypeId);
                    else
                    {
                        guard.Integrity=Math.Max(0,guard.Integrity-power);
                        guard.LastHit=Time;
                        if (guard.Integrity<=0)
                        {
                            unit.ImageRecovery=Anchor?.ObsScatter==true ? 1.5 : 3;
                            unit.ImmuneReality=true; StatLostImages++;
                            Cue(BattleCueType.Mirror,unit.Id,unit.CardId,guard.Row,guard.Col);
                        }
                    }
                    continue;
                }
                var u=image.Friend;
                if (u.NextImageAttack>Time || ActionInterval(u,true)<=0 || EchoSupport(image,u) || u.Damage<=0) continue;
                CanonicalEnemy victim=null; MirrorImage echo=null; double nearest=u.Range+.05;
                if (FieldRevision>=2 && NarrowFront && u.Ability=="ark_sniper") victim=ConeTarget(u,out echo,image);
                else foreach(var e in Enemies)
                {
                    if (!e.Alive) continue;
                    var other=ImageOf(e.Id);
                    if (image.Lane==e.Row && e.ColF>=image.Col && e.ColF-image.Col<nearest)
                    { victim=e; echo=null; nearest=e.ColF-image.Col; }
                    if (other!=null && image.Lane==other.Lane && other.Col>=image.Col && other.Col-image.Col<nearest)
                    { victim=e; echo=other; nearest=other.Col-image.Col; }
                }
                if (victim==null) continue;
                if (FieldRevision>=2 && NarrowFront && u.Ability=="ark_sniper" && image.Lane!=(echo?.Lane ?? victim.Row))
                    StatDiagonalHits++;
                u.NextImageAttack=Time+AttackDelay(u);
                image.Aim(Time,echo?.Row ?? victim.PosRow,echo?.Col ?? victim.ColF);
                Cue(BattleCueType.Mirror,u.Id,u.CardId,echo?.Row ?? victim.PosRow,echo?.Col ?? victim.ColF,victim.Id,
                    atImage:echo!=null,fromImage:image);
                if (u.CardId=="gravity_well")
                {
                    // Resistance belongs to the target image. Older replays also
                    // resisted a projected observer hitting the original body.
                    bool resists=victim.TypeId=="silencer" && victim.Has(Strain.Space) &&
                        (FieldRevision<4 || echo!=null);
                    if (!resists) LowerStability(victim,5,u,image,echo);
                    else if (FieldRevision>=4)
                        Cue(BattleCueType.Resist,u.Id,u.CardId,echo.Row,echo.Col,victim.Id,
                            atImage:true,fromImage:image);
                }
                else if (echo!=null) HitEcho(echo,u.Damage*SpatialLab.MirrorPower,u.CardId,u,image);
                else DamageEnemy(victim,u.Damage*SpatialLab.MirrorPower,u.CardId,u,origin:image);
            }
        }
    }
}
