using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        // The holder owns the actual reserve in the save. These two workspaces contain
        // only temporary connectivity, and inspection can run even inside a presentation callback.
        sealed class VineZone
        {
            public readonly List<CanonicalUnit> Weavers = new List<CanonicalUnit>();
            public int Tiles;
            public double Spring, Cap;
            public void Clear()
            {
                Weavers.Clear();
                Tiles=0;
                Spring=Cap=0;
            }
        }

        sealed class VineMap
        {
            public int[,] Region;
            public readonly List<VineZone> Zones = new List<VineZone>();
            public readonly List<CanonicalUnit> Patients = new List<CanonicalUnit>();
            int[] queue;
            int count;

            public int Build(CanonicalSimulation sim)
            {
                Patients.Clear();
                for (int i=0;i<count;i++) Zones[i].Clear();
                count=0;
                int rows=sim.Rows, cols=sim.Cols;
                if (Region==null || Region.GetLength(0)!=rows || Region.GetLength(1)!=cols)
                {
                    Region=new int[rows,cols];
                    queue=new int[rows*cols];
                }
                for (int r=0;r<rows;r++) for (int c=0;c<cols;c++) Region[r,c]=-1;
                for (int r=0;r<rows;r++)
                for (int c=0;c<cols;c++)
                {
                    if (sim.Cells[r,c].VineOwner==null || Region[r,c]>=0) continue;
                    if (count==Zones.Count) Zones.Add(new VineZone());
                    int rid=count++, end=1;
                    queue[0]=r*cols+c;
                    Region[r,c]=rid;
                    for (int i=0;i<end;i++)
                    {
                        int y=queue[i]/cols, x=queue[i]%cols;
                        for (int dr=-1;dr<=1;dr++)
                        for (int dc=-1;dc<=1;dc++)
                        {
                            int rr=y+dr, cc=x+dc;
                            if (!InBounds(rr,cc,rows,cols) || Region[rr,cc]>=0 || sim.Cells[rr,cc].VineOwner==null) continue;
                            Region[rr,cc]=rid;
                            queue[end++]=rr*cols+cc;
                        }
                    }
                    Zones[rid].Tiles=end;
                }
                foreach (var w in sim.Units)
                {
                    if (!w.Alive || w.Ability!="sym_weaver" || Region[w.Row,w.Col]<0) continue;
                    var zone=Zones[Region[w.Row,w.Col]];
                    zone.Weavers.Add(w);
                    zone.Spring+=w.VineSpring;
                    zone.Cap=Math.Max(zone.Cap,w.MaxHp);
                }
                return count;
            }
        }

        readonly VineMap combatVines=new VineMap();
        readonly VineMap inspectedVines=new VineMap();

        public bool ReadVines(int r,int c,out int tiles,out int weavers,out double spring,out double cap)
        {
            tiles=weavers=0;
            spring=cap=0;
            if (!InBounds(r,c,Rows,Cols) || Cells[r,c].VineOwner==null) return false;
            inspectedVines.Build(this);
            var zone=inspectedVines.Zones[inspectedVines.Region[r,c]];
            tiles=zone.Tiles; weavers=zone.Weavers.Count;
            spring=zone.Spring; cap=zone.Cap;
            return true;
        }

        private void UpdateVineNetwork(double step)
        {
            bool active=false;
            foreach (var u in Units)
                if (u.Alive && u.Ability=="sym_weaver") { active=true; break; }
            var map=combatVines;
            int count=active ? map.Build(this) : 0;
            if (count==0)
            {
                foreach (var e in Enemies) e.VineAttackTimer=0;
                return;
            }
            var regionOf=map.Region;
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                int rr = e.Row;
                int cc = Math.Max(0, Math.Min(Cols - 1, (int)Math.Round(e.ColF)));
                if (!InBounds(rr, cc, Rows, Cols) || regionOf[rr, cc] < 0 || map.Zones[regionOf[rr, cc]].Weavers.Count == 0)
                {
                    e.VineAttackTimer = 0;
                    continue;
                }
                var zone = map.Zones[regionOf[rr, cc]];
                CanonicalUnit nearest = null;
                double nearestDistance = double.MaxValue;
                foreach (var w in zone.Weavers)
                {
                    double d = Math.Sqrt((w.Row - e.Row) * (w.Row - e.Row) + (w.Col - e.ColF) * (w.Col - e.ColF));
                    if (d < nearestDistance - 1e-9 || (Math.Abs(d - nearestDistance) <= 1e-9 && nearest != null && w.Id < nearest.Id))
                    { nearest = w; nearestDistance = d; }
                }
                e.VineAttackTimer -= step;
                if (e.VineAttackTimer > 1e-9) continue;
                double before = e.Hp;
                nearest.Signals.Attacks++;
                DamageEnemy(e, nearest.Damage, nearest.CardId,nearest);
                if (e.Hp < before)
                    Cue(BattleCueType.Vine,nearest.Id,nearest.CardId,e.PosRow,e.ColF,e.Id);
                // A marked or resistant target can lose more or less than the base strike.
                // Preserve the nominal-damage calculation for existing Web-era replays.
                double dealt = FieldRevision>=2 ? Math.Max(0, before-Math.Max(0,e.Hp)) :
                    Math.Min(nearest.Damage, Math.Max(0, before));
                if (dealt > 0 && zone.Spring < zone.Cap)
                {
                    double ratio = Math.Min(1, (nearest.Def.VineSpringRatio > 0 ? nearest.Def.VineSpringRatio : 0.5)
                        + nearest.Def.SynergySpringRatio * nearest.SynergyLevel);
                    zone.Spring = Math.Min(zone.Cap, zone.Spring + dealt * ratio);
                }
                e.VineAttackTimer = AttackDelay(nearest);
            }
            for (int rid = 0; rid < count; rid++)
            {
                var zone=map.Zones[rid];
                if (zone.Spring <= 1e-9 || zone.Weavers.Count == 0) continue;
                var patients = map.Patients;
                patients.Clear();
                foreach (var u in Units)
                {
                    if (!u.Alive || u.Hp >= u.MaxHp) continue;
                    bool onRegion = false;
                    for (int dr = 0; dr < u.Size && !onRegion; dr++)
                        for (int dc = 0; dc < u.Size; dc++)
                        {
                            int rr = u.Row + dr, cc = u.Col + dc;
                            if (InBounds(rr, cc, Rows, Cols) && regionOf[rr, cc] == rid) { onRegion = true; break; }
                        }
                    if (onRegion) patients.Add(u);
                }
                patients.Sort((a, b) =>
                {
                    int cmp = (a.Hp / a.MaxHp).CompareTo(b.Hp / b.MaxHp);
                    if (cmp != 0) return cmp;
                    cmp = a.MaxHp.CompareTo(b.MaxHp);
                    return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
                });
                foreach (var ally in patients)
                {
                    if (zone.Spring <= 1e-9) break;
                    double missing = ally.MaxHp - ally.Hp;
                    if (missing <= 1e-9) continue;
                    double heal = Math.Min(missing, zone.Spring);
                    ally.Hp += heal;
                    zone.Spring -= heal;
                    if (heal > 0) Cue(BattleCueType.Heal,zone.Weavers[0].Id,zone.Weavers[0].CardId,ally.Row,ally.Col,ally.Id);
                }
            }
            for (int rid=0;rid<count;rid++)
            {
                var zone=map.Zones[rid];
                for (int i=0;i<zone.Weavers.Count;i++)
                    zone.Weavers[i].VineSpring=i==0 ? zone.Spring : 0;
            }
        }
    }
}
