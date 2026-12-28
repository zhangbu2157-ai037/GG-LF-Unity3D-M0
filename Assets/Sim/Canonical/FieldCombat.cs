using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        bool VineSealed(int r,int c)
        {
            var owner=Cells[r,c].VineOwner;
            if (string.IsNullOrEmpty(owner) || !int.TryParse(owner,out int id)) return false;
            var u=UnitById(id);
            return u!=null && u.Alive && u.Ability=="sym_weaver" && u.SynergyLevel>=8;
        }

        int PreferSingularity(List<int[]> candidates,int initial)
        {
            double min=double.MaxValue;
            foreach(var u in Units)
            {
                if (!u.Alive || !u.EnergyActive || u.Ability!="obs_gravity") continue;
                double radius=(u.Def.GravityRadius>0 ? u.Def.GravityRadius : 3)+Math.Min(2,u.Level);
                for(int i=0;i<candidates.Count;i++)
                {
                    double dr=candidates[i][0]-u.Row, dc=candidates[i][1]-u.Col;
                    if (dr*dr+dc*dc>radius*radius || dr*dr+dc*dc>=min) continue;
                    min=dr*dr+dc*dc; initial=i;
                }
            }
            return initial;
        }

        void Corrode(CanonicalEnemy victim,CanonicalUnit source,double power)
        {
            // Active corrosion refreshes as a single effect. The strongest dose owns the ticks.
            if (FieldRevision<3) victim.Corrosion=Math.Max(victim.Corrosion,power);
            else if (victim.CorrosionEnd<=Time || power>=victim.Corrosion)
            {
                victim.Corrosion=power;
                victim.CorrosionSource=source.Id;
            }
            victim.CorrosionEnd=Time+3;
        }

        void OnStrike(CanonicalUnit u,CanonicalEnemy e,ref double damage)
        {
            if (FieldRevision<3) e.LastUnit=u.Id;
            if (HasMod(u,"rootdrill") && (e.Gray || e.Inherited.Count>0)) damage*=2.2;
            if (HasMod(u,"blindspore"))
            {
                e.Blind=Math.Min(3,(e.BlindUntil>Time ? e.Blind : 0)+1); e.BlindUntil=Time+3;
                e.SlowTimer=Math.Max(3,e.SlowTimer); e.SlowFactor=Math.Max(e.SlowFactor,.45+.075*(e.Blind-1));
            }
            if (HasMod(u,"nerve"))
            {
                u.Streak=Time-u.LastCombo<3 ? Math.Min(5,u.Streak+1) : 1;
                u.LastCombo=Time;
            }
            bool graft=u.Def.Faction=="plant" && u.IsMetal && Cells[u.Row,u.Col].Terrain==WebTerrain.Root;
            bool spark=graft || HasMod(u,"arc_coil");
            bool spread=u.Fused && Role(u)==0 && (u.Lock<0 || u.Lock==2);
            if (spread) Corrode(e,u,damage*.12);
            if (!spark && !spread) return;
            CanonicalEnemy target=null;
            double best=4.001;
            foreach(var other in Enemies)
            {
                if (other==e || !other.Alive) continue;
                double dr=e.Row-other.Row, dc=e.ColF-other.ColF;
                if (dr*dr+dc*dc>=best) continue;
                target=other; best=dr*dr+dc*dc;
            }
            if (target==null) return;
            if (spread) Corrode(target,u,damage*(u.Lock<0 ? .15 : .08));
            if (spark)
            {
                Cue(BattleCueType.Arc,u.Id,u.CardId,target.Row,target.ColF,target.Id);
                if (FieldRevision<3) target.LastUnit=u.Id;
                DamageEnemy(target,damage*.35,u.CardId,effectOwner:u.Id);
            }
        }

        void UnitReaction(CanonicalUnit unit,bool broke)
        {
            bool spores=broke && unit.Def.Faction=="human" && unit.IsGene;
            bool revenge=unit.Fused && unit.Lock==2 && Role(unit)==1;
            if (!spores && !revenge) return;
            Cue(BattleCueType.Pulse,unit.Id,unit.CardId,unit.Row,unit.Col);
            foreach(var e in Enemies)
            {
                if (!e.Alive || Math.Abs(e.Row-unit.Row)>1 || Math.Abs(e.ColF-unit.Col)>1.5) continue;
                if (spores) { e.SlowTimer=Math.Max(3,e.SlowTimer); e.SlowFactor=Math.Max(.45,e.SlowFactor); }
                if (revenge) DamageEnemy(e,12,unit.CardId,unit);
            }
        }

        void ResolveKill(CanonicalEnemy e)
        {
            var killer=UnitById(e.LastUnit);
            if (killer!=null)
            {
                if (FieldRevision>=3 && killer.Alive && HasMod(killer,"spore_link"))
                {
                    killer.SymbiosisUntil=Time+8;
                    Cue(BattleCueType.Pulse,killer.Id,killer.CardId,killer.Row,killer.Col);
                }
                if (HasMod(killer,"selfgear") && NextRand()<.25)
                {
                    var pool=killer.Parts.FindAll(Workshop.BasicPart);
                    if (pool.Count>0 && AddModPart(pool[(int)(NextRand()*pool.Count)])) StatPartsCollected++;
                }
                if (killer.Fused && killer.Lock==2 && Role(killer)==0)
                {
                    int c=(int)Math.Round(e.ColF);
                    for(int r=e.Row-1;r<=e.Row+1;r++) for(int x=c-1;x<=c+1;x++) ClearPrion(r,x);
                }
                if (killer.Ability=="sym_trap" && e.Inherited.Count>0)
                    Cue(BattleCueType.Devour,killer.Id,killer.CardId,e.Row,e.ColF,e.Id);
            }
            var mark=UnitById(e.MarkSource);
            if (e.MarkTimer>0 && mark!=null && mark.IsGene) mark.SymbiosisUntil=Time+8;
            if (e.BlindUntil<=Time) return;
            foreach(var other in Enemies)
                if (other.Alive && Math.Abs(other.Row-e.Row)<=1 && Math.Abs(other.ColF-e.ColF)<=1.5)
                {
                    other.Blind=Math.Max(1,other.Blind); other.BlindUntil=Time+3;
                    other.SlowTimer=Math.Max(other.SlowTimer,3); other.SlowFactor=Math.Max(other.SlowFactor,.45);
                }
        }

        static double EatThreshold(CanonicalEnemy e,CanonicalUnit u) =>
            (e.Def.Threshold>0 ? e.Def.Threshold : .1)+((!string.IsNullOrEmpty(u.ModG) || !string.IsNullOrEmpty(u.ModM)) ? .044 : 0);
    }
}
