using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        public int DefaultMirrorEdge(int row,int col) =>
            row+1<Rows ? 1 : row>0 ? 3 : col+1<Cols ? 0 : 2;

        // A preview takes no energy, assigns no ids and never inserts a temporary unit into the simulation.
        public int PreviewMirror(List<MirrorSegment> path,int row,int col,bool fragment)
        {
            if (path==null) return -1;
            path.Clear();
            if (!Modern || !InBounds(row,col,Rows,Cols)) return -1;
            int edge=fragment ? ShardEdge : DefaultMirrorEdge(row,col);
            if (fragment) TraceMirror(path,row,col,edge,0,1,true);
            else
            {
                var virtualAnchor=new CanonicalUnit { Row=row,Col=col,Ability="obs_phase",Def=Workshop.Card("phase_anchor") };
                ObserverState(virtualAnchor);
                AllocateNetworkPower(Energy-EffectiveCost(virtualAnchor.Def),0,true,out int stage,out bool mirror);
                if (mirror) AnchorPath(path,virtualAnchor,edge,stage);
            }
            return edge;
        }

        void AnchorPath(List<MirrorSegment> path,CanonicalUnit u,int edge,int stage)
        {
            int width=stage<2 ? 1 : (u.ObsSpace ? 3 : 1)+Math.Min(2,u.Level);
            int depth=stage<2 ? 1 : u.ObsHigh ? 3 : 2;
            TraceMirror(path,u.Row,u.Col,edge,width,depth,false);
        }
        int FeedStage(double demand,double balance,double step) => demand<=0 || InfiniteEnergyActive || balance>=demand ? 3 :
            balance>=demand*.5 ? 2 : balance>=Math.Max(step,.05)*2 ? 1 : 0;

        void CrossFriendly(CanonicalUnit u,int row,int col)
        {
            if (!Modern || u.Hand==0 || u.Fused && u.Lock!=2 || PreserveHand(row,col)) return;
            foreach(var m in Mirrors)
            {
                if (!m.Crosses(u.Row,u.Col,row,col)) continue;
                if (u.FlipGuard) u.FlipGuard=false;
                else { u.Flipped=!u.Flipped; StatFlips++; }
                if (Plan.Immunity(u.CardId,u.Hand)==0) u.Advancing=false;
                Cue(BattleCueType.Mirror,u.Id,u.CardId,row,col);
                break;
            }
        }

        MirrorImage ForwardImage(CanonicalUnit u,CanonicalEnemy physical)
        {
            if (!Modern || Copies.Count==0) return null;
            double last=physical==null ? u.Range+1e-8 : physical.ColF-u.Col;
            MirrorImage nearest=null;
            foreach(var copy in Copies)
            {
                if (!copy.Hostile || !copy.Alive || copy.Lane!=u.Row || copy.Col-u.Col<-.3 || copy.Col-u.Col>=last) continue;
                nearest=copy; last=copy.Col-u.Col;
            }
            return nearest;
        }

        // For multi-head fire and chained discharges, one body has at most one valid aim point.
        bool InVolley(CanonicalUnit u,CanonicalEnemy e,out MirrorImage image)
        {
            image=null;
            if (e==null || !e.Alive) return false;
            int lanes=u.SynergyLevel>=8 ? 2 : 1;
            bool Covers(int r,double c) => Math.Abs(r-u.Row)<=lanes && c>=u.Col-.3 && c<=u.Col+u.Range;
            bool physical=Covers(e.Row,e.ColF);
            var copy=ImageOf(e.Id);
            if (copy!=null && Covers(copy.Lane,copy.Col) && (!physical || copy.Col<e.ColF)) image=copy;
            return physical || image!=null;
        }

        double ReachSquare(CanonicalEnemy e,double row,double col,out MirrorImage image)
        {
            double x=e.ColF-col,z=e.Row-row;
            double d=x*x+z*z;
            image=null;
            if (Modern && Copies.Count>0 && ImageOf(e.Id) is MirrorImage copy)
            {
                x=copy.Col-col; z=copy.Row-row;
                if (x*x+z*z<d) { image=copy; return x*x+z*z; }
            }
            return d;
        }

        void Scatter(CanonicalUnit u)
        {
            var def=u.Def;
            int rows=Math.Max(0,((int)def.ArcRows-1)/2);
            int limit=(int)def.ChainTargets+(u.Level>=def.ChainTargetBonusAt ? 1 : 0);
            var scale=u.Level>=def.ChainFalloffUpgradeAt ? def.ChainUpgradedFalloff : def.ChainBaseFalloff;
            CanonicalEnemy previous=null; MirrorImage origin=null;
            double r=u.Row,c=u.Col;
            var hit=new HashSet<int>();
            for(int i=0;i<limit;i++)
            {
                CanonicalEnemy chosen=null; MirrorImage aim=null;
                double best=double.MaxValue;
                foreach(var e in Enemies)
                {
                    if (!e.Alive || hit.Contains(e.Id)) continue;
                    void Compare(int lane,double row,double col,MirrorImage candidate)
                    {
                        double dc=col-c,dr=row-r;
                        double distance=i==0 ? dc : dr*dr+dc*dc;
                        if (i==0 ? Math.Abs(lane-r)>rows || dc<-.3 || dc>u.Range : distance>def.ChainRadius*def.ChainRadius) return;
                        if (e.Inherited.Count>0) distance-=100;
                        if (distance>=best) return;
                        best=distance; chosen=e; aim=candidate;
                    }
                    Compare(e.Row,e.Row,e.ColF,null);
                    if (ImageOf(e.Id) is MirrorImage image) Compare(image.Lane,image.Row,image.Col,image);
                }
                if (chosen==null) break;
                r=aim?.Row ?? chosen.Row; c=aim?.Col ?? chosen.ColF;
                Cue(BattleCueType.Arc,u.Id,u.CardId,r,c,chosen.Id,fromEnemy:previous,atImage:aim!=null,fromImage:origin);
                double damage=u.Damage*scale[Math.Min(i,scale.Length-1)];
                if (aim==null) DamageEnemy(chosen,damage,u.CardId,u);
                else HitEcho(aim,damage,u.CardId,u);
                hit.Add(chosen.Id); previous=chosen; origin=aim;
            }
            if (hit.Count>0) u.FinishAttack(AttackDelay(u));
        }

        // One candidate per source even when both the real body and its reflection are in the beam.
        readonly struct Observation
        {
            public readonly CanonicalEnemy Body;
            public readonly MirrorImage Image;
            public double Row => Image?.Row ?? Body.PosRow;
            public double Col => Image?.Col ?? Body.ColF;
            public Observation(CanonicalEnemy body,MirrorImage image) { Body=body; Image=image; }
        }
        readonly List<Observation> sights=new List<Observation>();
        List<Observation> ObserveLine(CanonicalUnit u)
        {
            sights.Clear();
            bool InSight(int row,double col) => Math.Abs(row-u.Row)<=(u.ObsSpace ? 1 : 0) &&
                col>=u.Col+.02 && col<=u.Col+u.Range+.08;
            foreach(var e in Enemies)
            {
                if (!e.Alive) continue;
                if (InSight(e.Row,e.ColF)) sights.Add(new Observation(e,null));
                else if (ImageOf(e.Id) is MirrorImage image && InSight(image.Lane,image.Col))
                    sights.Add(new Observation(e,image));
            }
            sights.Sort((a,b)=>a.Col==b.Col ? a.Body.Id.CompareTo(b.Body.Id) : a.Col.CompareTo(b.Col));
            return sights;
        }
        double PullRadius(CanonicalUnit u) =>
            (u.Def.GravityRadius>0 ? u.Def.GravityRadius : 2)+(Modern ? Math.Min(2,u.Level) : 0);
        readonly List<CanonicalUnit> pulseNodes=new List<CanonicalUnit>();
        public bool BeamNode(CanonicalUnit u) => u!=null && u.Alive && u.Ability=="obs_node" &&
            FactionHas("third") && ((Lab==null && !Modern) || u.EnergyActive);
        public bool NodeLink(CanonicalUnit a,CanonicalUnit b)
        {
            if (a==b || !BeamNode(a) || !BeamNode(b)) return false;
            double dr=a.Row-b.Row, dc=a.Col-b.Col, range=BeamSpan(a,b);
            return dr*dr+dc*dc<=range*range;
        }
        public double BeamPower(CanonicalUnit u,bool scatter) =>
            (u.Def.BeamDamage>0 ? u.Def.BeamDamage : 10)*(Modern ? scatter ? 1.5 : .65 : 1);
        double BeamSpan(CanonicalUnit a,CanonicalUnit b) =>
            Math.Min(a.Def.BeamRadius>0 ? a.Def.BeamRadius : 8,b.Def.BeamRadius>0 ? b.Def.BeamRadius : 8)
                +(Modern ? .25*Math.Max(a.SynergyLevel,b.SynergyLevel) : 0);
    }
}
