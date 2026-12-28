using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalEnemy
    {
        public int GrayLevel, GrayRows, GrayHead;
        public bool GrayHigh, GrayBloom;
        internal double NextHead;
        internal List<int> Volley;
    }

    // Only expeditions produce these objects. They replay from commands and cannot enter an endless boundary.
    public sealed class HostilePulse
    {
        public readonly CanonicalEnemy Source;
        public readonly RadianceWave Wave;
        public HostilePulse(CanonicalEnemy source)
        {
            Source=source;
            Wave=new RadianceWave { Row=source.Row, Col=source.ColF, Damage=source.Damage, MaxRadius=source.GrayRange,
                Duration=RadianceWave.TravelTime(source.GrayRange), TickTimer=RadianceWave.TickInterval };
        }
    }

    public sealed partial class CanonicalSimulation
    {
        public readonly List<HostilePulse> HostileWaves=new List<HostilePulse>();
        readonly List<CanonicalUnit> rogueTargets=new List<CanonicalUnit>();
        static bool Mortal(CanonicalUnit u) => u!=null && u.Alive && !u.ImmuneReality && u.PhaseTimer<=0;
        static double Clamped(double x,int first,int size) => Math.Min(first+Math.Max(1,size)-1,Math.Max(first,x));
        static double GapSquared(double row,double col,CanonicalUnit u)
        {
            double dr=Clamped(row,u.Row,u.Size)-row, dc=Clamped(col,u.Col,u.Size)-col;
            return dr*dr+dc*dc;
        }

        // Locate a point on the nearest occupied cell, including the far edge of multi-cell buildings.
        void GrayTargets(CanonicalEnemy e,string mode)
        {
            rogueTargets.Clear();
            bool radial=mode=="ark_rad" || mode=="sym_weaver" || mode=="sym_trap" || mode=="obs_space" || mode=="obs_gravity";
            foreach(var u in Units)
            {
                if (!Mortal(u)) continue;
                double dr=Clamped(e.Row,u.Row,u.Size)-e.Row;
                double gap=e.ColF-Clamped(e.ColF,u.Col,u.Size);
                if (radial ? dr*dr+gap*gap>e.GrayRange*e.GrayRange : Math.Abs(dr)>e.GrayRows || gap<-.5 || gap>e.GrayRange) continue;
                rogueTargets.Add(u);
            }
            if (rogueTargets.Count>1) rogueTargets.Sort((a,b)=>{
                int order=GapSquared(e.Row,e.ColF,a).CompareTo(GapSquared(e.Row,e.ColF,b));
                return order!=0 ? order : a.Id.CompareTo(b.Id);
            });
        }

        void GrayRound(CanonicalEnemy e,CanonicalUnit target,int head)
        {
            double row=Clamped(e.Row,target.Row,target.Size), col=Clamped(e.ColF,target.Col,target.Size);
            double dr=row-e.Row,dc=col-e.ColF;
            double d=Math.Max(.01,Math.Sqrt(dr*dr+dc*dc));
            var p=new CanonicalProjectile { Id=NextEntityId++, Rogue=e, Row=e.Row, RowF=e.Row, Col=e.ColF,
                DirRow=dr/d,DirCol=dc/d,MaxTravel=d,Damage=e.Damage,SourceCard=e.Origin,SourceUnitId=e.Id };
            Projectiles.Add(p);
            Cue(BattleCueType.Launch,0,e.Origin,e.Row,e.ColF,target.Id,p.Id,e,head,aimRow:row,aimCol:col);
            EmitSound(Workshop.Card(e.Origin).Faction=="plant" ? "spore" : "shot");
        }

        bool HitDefender(CanonicalProjectile p,double row,double col)
        {
            CanonicalUnit hit=null;
            double hitAt=double.MaxValue;
            foreach(var u in Units)
            {
                if (!Mortal(u)) continue;
                for(int dr=0;dr<Math.Max(1,u.Size);dr++)
                for(int dc=0;dc<Math.Max(1,u.Size);dc++)
                {
                    if (PointSegmentDistance(u.Row+dr,u.Col+dc,p.RowF,p.Col,row,col,out double t)>.36+1e-9 ||
                        t<0 || t>=hitAt) continue;
                    hitAt=t; hit=u;
                }
            }
            if (hit==null) return false;
            Cue(BattleCueType.Impact,0,p.SourceCard,p.RowF+(row-p.RowF)*hitAt,p.Col+(col-p.Col)*hitAt,hit.Id,p.Id,p.Rogue);
            DamageUnit(hit,p.Damage,p.SourceCard);
            return true;
        }

        void UpdateHostileWaves(double dt)
        {
            for(int i=HostileWaves.Count-1;i>=0;i--)
            {
                var pulse=HostileWaves[i];
                var w=pulse.Wave;
                w.Age=Math.Min(w.Duration,w.Age+dt);
                while(w.TickTimer<=w.Age+1e-9)
                {
                    double range=w.RadiusAt(w.TickTimer)+.12;
                    foreach(var u in Units)
                    {
                        if (!Mortal(u) || w.Hit.Contains(u.Id) || GapSquared(w.Row,w.Col,u)>range*range) continue;
                        w.Hit.Add(u.Id);
                        u.Instability=Math.Min(100,u.Instability+5);
                        DamageUnit(u,w.Damage,pulse.Source.Origin);
                        Cue(BattleCueType.Impact,0,pulse.Source.Origin,u.Row,u.Col,u.Id,fromEnemy:pulse.Source);
                    }
                    w.TickTimer+=RadianceWave.TickInterval;
                }
                if (w.Age>=w.Duration-1e-9) HostileWaves.RemoveAt(i);
            }
        }

        void GrayVolley(CanonicalEnemy e)
        {
            // Revalidate each shot after deaths, movement, phasing or a portal traversal.
            if (Time+1e-8<e.NextHead || e.GrayHead>=e.Volley.Count) return;
            int head=e.GrayHead++;
            var target=UnitById(e.Volley[head]);
            if (target==null || !rogueTargets.Contains(target)) target=rogueTargets[0];
            e.NextHead=Time+.15;
            e.Signals.Attacks++;
            GrayRound(e,target,head);
        }

        void GrayArc(CanonicalEnemy e,CanonicalUnit target)
        {
            var struck=new HashSet<int>();
            var def=Workshop.Card(e.Origin);
            var scale=e.GrayLevel>=def.ChainFalloffUpgradeAt ? def.ChainUpgradedFalloff : def.ChainBaseFalloff;
            int cap=(int)def.ChainTargets+(e.GrayLevel>=def.ChainTargetBonusAt ? 1 : 0);
            CanonicalUnit last=null;
            for(int i=0;i<cap && target!=null;i++)
            {
                Cue(BattleCueType.Arc,last?.Id ?? 0,e.Origin,target.Row,target.Col,target.Id,fromEnemy:last==null ? e : null,hostile:true);
                struck.Add(target.Id);
                DamageUnit(target,e.Damage*scale[Math.Min(i,scale.Length-1)],e.Origin);
                last=target; target=null;
                double distance=double.MaxValue;
                foreach(var u in Units)
                {
                    if (struck.Contains(u.Id) || !Mortal(u)) continue;
                    double d=GapSquared(last.Row,last.Col,u);
                    if (d>def.ChainRadius*def.ChainRadius) continue;
                    if (u.Parts.Count>0) d-=100;
                    if (d>=distance) continue;
                    distance=d; target=u;
                }
            }
        }

        bool GrayAttack(CanonicalEnemy e,double dt)
        {
            var def=Workshop.Card(e.Origin);
            string mode=def.Ability;
            e.AttackCooldown=Math.Max(0,e.AttackCooldown-dt);
            if (mode=="ark_shieldman" || mode=="ark_guard" || mode=="obs_chrono")
            {
                if (e.AttackCooldown<=0)
                {
                    CanonicalEnemy ally=null;
                    foreach(var a in Enemies)
                    {
                        if (a==e || !a.Alive || a.Hp>=a.MaxHp || Math.Abs(a.Row-e.Row)>e.GrayRange || Math.Abs(a.ColF-e.ColF)>e.GrayRange) continue;
                        if (ally==null || a.Hp/a.MaxHp<ally.Hp/ally.MaxHp) ally=a;
                    }
                    if (ally!=null)
                    {
                        ally.Hp=Math.Min(ally.MaxHp,ally.Hp+Math.Min(ally.MaxHp*.2,Math.Max(12,e.Damage)));
                        Cue(BattleCueType.Heal,0,e.Origin,ally.Row,ally.ColF,ally.Id,fromEnemy:e);
                        e.Signals.Attacks++; e.AttackCooldown=e.Interval;
                    }
                }
                // A support host can still march and be blocked. Its shield value is not melee damage.
                if (mode!="obs_chrono") return false;
            }
            GrayTargets(e,mode);
            if (rogueTargets.Count==0) { e.Volley?.Clear(); e.GrayHead=0; return false; }
            e.DriftCol=0; e.DriftRow=0;
            if (mode=="sym_multi")
            {
                if (e.GrayHead>=e.Volley.Count && e.AttackCooldown<=0)
                {
                    e.Volley.Clear(); e.GrayHead=0;
                    for(int i=0;i<e.GrayCount;i++) e.Volley.Add(rogueTargets[i%rogueTargets.Count].Id);
                    e.AttackCooldown=e.Interval; e.NextHead=Time;
                }
                GrayVolley(e);
                return true;
            }
            bool stand=mode!="obs_freq" && mode!="obs_chrono";
            if (e.AttackCooldown>0) return stand;
            e.AttackCooldown=e.Interval; e.Signals.Attacks++;
            var first=rogueTargets[0];
            switch(mode)
            {
                case "sym_shooter": case "sym_reclaim": case "ark_infantry": case "obs_phase": case "ark_sniper":
                    GrayRound(e,first,0);
                    if (mode=="ark_sniper" && e.GrayLevel>0)
                    {
                        int extra=e.GrayLevel==1 ? 1 : e.GrayLevel==2 ? 3 : int.MaxValue;
                        for(int i=1;i<rogueTargets.Count && i<=extra;i++)
                        {
                            var target=rogueTargets[i];
                            Cue(BattleCueType.Pierce,0,e.Origin,target.Row,target.Col,target.Id,fromEnemy:e);
                            DamageUnit(target,e.Damage,e.Origin);
                        }
                    }
                    break;
                case "ark_rad":
                    HostileWaves.Add(new HostilePulse(e));
                    Cue(BattleCueType.Pulse,0,e.Origin,e.Row,e.ColF,fromEnemy:e);
                    break;
                case "ark_arc": GrayArc(e,first); break;
                case "sym_weaver": case "obs_space": case "obs_gravity":
                    foreach(var v in rogueTargets)
                    {
                        v.SuppressTimer=Math.Max(v.SuppressTimer,2);
                        if (mode!="sym_weaver") v.Instability=Math.Min(100,v.Instability+5);
                        Cue(BattleCueType.Vine,0,e.Origin,v.Row,v.Col,v.Id,fromEnemy:e);
                        DamageUnit(v,e.Damage,e.Origin);
                    }
                    break;
                case "obs_freq": case "obs_ranger": case "obs_chrono": case "obs_node":
                    for(int i=0;i<Math.Min(rogueTargets.Count,e.GrayHigh ? 3 : 1);i++)
                    {
                        var v=rogueTargets[i];
                        Cue(BattleCueType.Beam,0,e.Origin,v.Row,v.Col,v.Id,fromEnemy:e);
                        if (mode=="obs_freq") v.Instability=Math.Min(100,v.Instability+5);
                        else if (mode=="obs_chrono") v.SuppressTimer=Math.Max(3,v.SuppressTimer);
                        else
                        {
                            DamageUnit(v,e.Damage,e.Origin);
                            if (mode=="obs_ranger") v.GrayMarkUntil=Time+3;
                        }
                    }
                    break;
                case "sym_trap":
                    Cue(BattleCueType.Devour,0,e.Origin,first.Row,first.Col,first.Id,fromEnemy:e);
                    DamageUnit(first,e.Damage,e.Origin);
                    if (!first.Alive && e.GrayBloom) e.Hp=Math.Min(e.MaxHp,e.Hp+first.MaxHp*.5);
                    break;
                default:
                    Cue(BattleCueType.Acid,0,e.Origin,first.Row,first.Col,first.Id,fromEnemy:e);
                    DamageUnit(first,e.Damage,e.Origin);
                    break;
            }
            // Frequency/chrono emitters move between pulses. They cannot hold a wave open indefinitely.
            return stand;
        }
    }

    public sealed partial class CanonicalUnit { public double GrayMarkUntil; }
}
