using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Read-only values for both the battle orders and the inspector.
    public sealed partial class CanonicalSimulation
    {
        public List<string> PreviewPartDrops(CanonicalEnemy source)
        {
            var result=new List<string>(source.Inherited.Count);
            RecoverParts(source,result,Warehouse.Count);
            return result;
        }

        public static bool ResistsMark(CanonicalEnemy e) => e.Def.MarkImmune || MarkResist(e);
        public static double MarkBonus(CanonicalEnemy e) =>
            e.MarkTimer>0 && !ResistsMark(e) ? e.MarkAmount : 0;

        public double ActionInterval(CanonicalUnit u,bool image=false)
        {
            if (u.Ability=="obs_space" && (Modern || Lab!=null)) return 0;
            if (u.Interval<=0) return 0;
            if (image && Modern) return AttackDelay(u);
            switch (u.Ability)
            {
                case "obs_ranger": case "obs_freq": case "obs_chrono":
                    if (Modern) return AttackDelay(u)*(u.ObsScatter ? .5 : 1);
                    return ObsAttackDelay(u,u.Ability!="obs_freq",u.Ability=="obs_chrono" ? .5 : 1);
                case "obs_space": return ObsAttackDelay(u,false,.4);
                default: return AttackDelay(u);
            }
        }

        // Target-specific bonuses are taken later, after an actual interception or hit.
        public double ActionStrength(CanonicalUnit u,bool image=false)
        {
            if (image) return u.Damage*SpatialLab.MirrorPower;
            switch (u.Ability)
            {
                case "sym_shooter": case "sym_reclaim": case "sym_multi": case "ark_infantry":
                case "ark_sniper": case "obs_phase": case "ark_rad": case "sym_trap":
                    if ((u.Ability=="sym_trap" || FactionHas("plant")) && !Cells[u.Row,u.Col].Prion)
                        return u.Damage*1.2;
                    break;
            }
            return u.Damage;
        }

        public double ContactDelay(CanonicalEnemy e) =>
            e.Interval/e.StrikeRate(Time)+(e.Has(Strain.Terrain) && e.TypeId=="wallbreaker" ? .5 : 0);

        public double DrainPower(CanonicalEnemy e) => e.Damage*HostAttackScale(e);

        public double ShotDelay(CanonicalEnemy e)
        {
            double period=e.Def.RangedInterval>0 ? e.Def.RangedInterval : e.Interval;
            if (Modern) period*=e.Interval/Math.Max(.1,e.Def.Interval)/e.StrikeRate(Time);
            return period+(e.Has(Strain.Terrain) && e.TypeId=="acid_spitter" ? .5 : 0);
        }

        public static double ShotPower(CanonicalEnemy e)
        {
            double damage=e.Damage*(e.Def.Dmg>0 ? e.Def.RangedDmg/e.Def.Dmg : 1)*(e.FirstField ? 1 : e.Power);
            return e.WeakenTimer>0 ? damage*.7 : damage;
        }

        public static double AcidLifetime(CanonicalEnemy e) =>
            (e.Def.AcidTime>0 ? e.Def.AcidTime : 3)*(e.Has(Strain.Scale) ? 1.5 : e.Has(Strain.Terrain) ? .5 : 1);

        public static double AcidRate(CanonicalEnemy e) => e.Def.AcidDps>0 ? e.Def.AcidDps : 6;

        // Acid resolves on the firing step. Integrate a single midpoint sample over the
        // equivalent flight time. A gate transports the shot directly to its exit target.
        void AcidLanding(CanonicalEnemy e,CanonicalUnit aim,EdgePortal gate,out int row,out int col)
        {
            row=aim.Row; col=aim.Col;
            if (FieldRevision<2 || gate!=null) return;
            double duration=Math.Min(.6,Math.Abs(e.ColF-aim.Col)/5);
            double mass=e.Has(Strain.Mass) ? e.Mass : 1;
            FieldAcceleration((e.PosRow+row)*.5,(e.ColF+col)*.5,mass,out double dr,out double dc);
            int Offset(double a) => (int)Math.Round(Math.Max(-1,Math.Min(1,.5*a*duration*duration)),MidpointRounding.AwayFromZero);
            row=Math.Max(0,Math.Min(Rows-1,row+Offset(dr)));
            col=Math.Max(0,Math.Min(Cols-1,col+Offset(dc)));
        }

        public bool ReadAcidAim(CanonicalEnemy e,out int row,out int col,out bool diverted,out int gate)
        {
            row=col=-1; gate=0; diverted=false;
            if (e==null || !e.Alive || e.Def.Range<=0) return false;
            int cell=(int)Math.Floor(e.ColF);
            if (e.Damage>0 && InBounds(e.Row,cell,Rows,Cols) && e.ColF-cell<.5 &&
                EnemyBlockerAt(e.Row,cell)!=null) return false;
            var target=SelectAcidTarget(e,Units,out var entrance);
            if (target==null) return false;
            gate=entrance?.Node.Id ?? 0;
            AcidLanding(e,target,entrance,out row,out col);
            diverted=row!=target.Row || col!=target.Col;
            return true;
        }

        public static double BlockedPower(CanonicalEnemy e) =>
            e.BlockedTime<=12 ? 1 : Math.Min(4,1+(e.BlockedTime-12)*.09);

        public static double ContactPower(CanonicalEnemy e)
        {
            double damage=e.Damage*Math.Max(0,1-Math.Max(0,Math.Min(.9,e.DamageDebuff)));
            return e.WeakenTimer>0 ? damage*.7 : damage;
        }

        public double EchoPower(MirrorImage image)
        {
            if (Lab!=null) return image.Enemy.Damage;
            var e=image.Enemy;
            double power=e.SplitThroughSpace || e.Has(Strain.Space) && e.TypeId!="mod_forger" ? WeakEcho : SpatialLab.MirrorPower;
            if (image.TemporaryPart=="arc_coil") power*=1.4;
            return e.Damage*power;
        }

        public double WalkSpeed(CanonicalEnemy e) => WalkSpeed(e,Units);

        double WalkSpeed(CanonicalEnemy e,List<CanonicalUnit> sources)
        {
            int cell=(int)Math.Floor(e.ColF);
            double speed=e.Speed;
            foreach(var u in sources)
                if (u.Alive && u.Ability=="chaos_singularity_device" && u.EnergyActive)
                {
                    if (!Modern || !e.Def.ControlImmune && !ImmuneSlow(e)) speed*=.5;
                    break;
                }
            if (Modern && e.Has(Strain.Space) && e.TypeId=="biter" && e.Transited) speed*=1.9;
            if (e.SlowTimer>0 && !ImmuneSlow(e) && (!Modern || !e.Def.ControlImmune))
                speed*=Math.Max(0,1-Math.Min(.6,e.SlowFactor*(Modern ? 1-e.Def.SlowResist : 1)));
            if (InBounds(e.Row,cell,Rows,Cols) && Cells[e.Row,cell].VineOwner!=null && !e.Def.ControlImmune && !e.Flying &&
                !ImmuneSlow(e) && !(e.TypeId=="shade" && e.Has(Strain.Terrain)))
            {
                double slow=Math.Min(.6,Cells[e.Row,cell].VineSlow*(1-e.Def.SlowResist));
                speed*=Math.Max(0,1-slow);
            }
            int rounded=Math.Max(0,Math.Min(Cols-1,(int)Math.Round(e.ColF)));
            if (e.Def.RotFeast && Cells[e.Row,rounded].Prion) speed*=1.3;
            return speed;
        }
    }
}
