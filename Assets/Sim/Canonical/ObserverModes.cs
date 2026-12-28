using System;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        void Observe(CanonicalUnit u,double dt)
        {
            u.Cooldown=Math.Max(0,u.Cooldown-dt);
            if (u.Cooldown>0) return;
            bool field=u.Ability=="obs_space", chrono=u.Ability=="obs_chrono";
            double delay=ActionInterval(u);
            if (field)
            {
                if (u.ObsHigh)
                    foreach(var victim in ObsSpaceVictims(u)) if (victim.Alive) LowerStability(victim,3,u);
                u.Cooldown=1;
                return;
            }
            var targets=ObserveLine(u);
            if (chrono)
            {
                foreach(var a in Units)
                    if (a.Alive && a.Overloaded && Math.Abs(u.Row-a.Row)<=(u.ObsSpace ? 1 : 0) &&
                        Math.Abs(u.Col-a.Col)<=u.Range && a.RefugeUntil<=Time)
                    {
                        a.RefugeUntil=Time+5;
                        Cue(BattleCueType.Heal,u.Id,u.CardId,a.Row,a.Col,a.Id);
                        if (targets.Count==0) { u.FinishAttack(delay); EmitSound("chrono"); return; }
                        break;
                    }
            }
            if (targets.Count==0)
            {
                if (chrono && TryReviveFromGraveyard(u,u.ObsHigh))
                { u.FinishAttack(delay); EmitSound("chrono"); }
                else u.Cooldown=.15;
                return;
            }
            u.FinishAttack(delay);
            EmitSound(chrono ? "chrono" : "beam");
            int count=u.ObsHigh ? 3 : 1;
            foreach(var sight in targets)
            {
                var e=sight.Body;
                if (!e.Alive) continue;
                Cue(BattleCueType.Beam,u.Id,u.CardId,sight.Row,sight.Col,e.Id,atImage:sight.Image!=null);
                if (chrono)
                {
                    if (!e.Def.ControlImmune && !e.Has(Strain.Time))
                        TemporalWarpEnemy(e,false,(u.Def.RewindTime>0 ? u.Def.RewindTime : 5)*ControlFactor(e,u,target:sight.Image));
                    else Cue(BattleCueType.Resist,u.Id,u.CardId,e.Row,e.ColF,e.Id);
                }
                else if (u.Ability=="obs_freq")
                {
                    if (sight.Image!=null && e.TypeId=="silencer" && e.Has(Strain.Space))
                        Cue(BattleCueType.Resist,u.Id,u.CardId,sight.Row,sight.Col,e.Id,atImage:sight.Image!=null);
                    else LowerStability(e,5,u,target:sight.Image);
                }
                else
                {
                    if (sight.Image==null) DamageEnemy(e,u.Damage,u.CardId,u);
                    else HitEcho(sight.Image,u.Damage,u.CardId,u);
                    if (e.Alive && !e.Def.MarkImmune && !(Armored(e) && e.TypeId=="shade"))
                    {
                        e.MarkTimer=Math.Max(e.MarkTimer,(u.Def.MarkTime>0 ? u.Def.MarkTime : 2.8)*1.3);
                        e.MarkSource=u.Id; e.MarkAmount=.30;
                    }
                }
                if (--count<=0) break;
            }
        }

        void BeamShield(CanonicalUnit a,CanonicalUnit b)
        {
            if (!a.IsMetal && !b.IsMetal) return;
            CanonicalUnit high=null, low=null;
            foreach(var u in Units)
            {
                if (!u.Alive || !u.IsMetal || PointSegmentDistance(u.Row,u.Col,a.Row,a.Col,b.Row,b.Col,out _)>.38) continue;
                if (high==null || u.ShieldHp>high.ShieldHp) high=u;
                if (low==null || u.ShieldHp<low.ShieldHp) low=u;
            }
            if (high==null || high==low || high.ShieldHp-low.ShieldHp<1) return;
            double half=(high.ShieldHp+low.ShieldHp)/2;
            high.ShieldHp=low.ShieldHp=half;
            low.ShieldMax=Math.Max(half,low.ShieldMax);
            Cue(BattleCueType.Shield,a.Id,a.CardId,low.Row,low.Col,low.Id);
        }
    }
}
