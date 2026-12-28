using System;

namespace GeneGearSim.Canonical
{
    // Frontier forging uses combat time. No changes to the v2 drop pool or its random stream.
    public sealed partial class CanonicalEnemy
    {
        public double InfusedUntil, StolenUntil;
        public int ForgeCapacity => TypeId=="mod_forger" && Has(Strain.Scale) ? 3 :
            Elite || Def.Elite || TypeId=="gearhost" ? 2 : 1;
        public double ForgePeriod => Has(Strain.Extreme) ? 1.8 : Has(Strain.Scale) ? 3 :
            Def.ForgeInterval>0 ? Def.ForgeInterval : 6;
    }

    public sealed partial class CanonicalSimulation
    {
        static string PartFor(CanonicalEnemy target,int offset,string slot=null)
        {
            for(int i=0;i<Workshop.Basic.Length;i++)
            {
                string key=Workshop.Basic[(i+offset)%Workshop.Basic.Length];
                if ((slot==null || Workshop.Side(key)==slot) && !target.Inherited.Contains(key)) return key;
            }
            return null;
        }

        CanonicalEnemy Apprentice(CanonicalEnemy master,int row,double col,double radius,bool mix=false)
        {
            CanonicalEnemy winner=null;
            double best=radius*radius+1e-7;
            foreach(var a in Enemies)
            {
                if (!a.Alive || a.Gray || a==master || ((a.Elite || a.Def.Elite) && !mix) ||
                    a.Inherited.Count>=(mix ? 2 : a.ForgeCapacity) || a.ForgedBirth && !mix) continue;
                double d=(row-a.PosRow)*(row-a.PosRow)+(col-a.ColF)*(col-a.ColF);
                if (d>=best) continue;
                winner=a; best=d;
            }
            return winner;
        }

        void FinishPart(CanonicalEnemy master,CanonicalEnemy target,string key)
        {
            if (key==null || target.Inherited.Contains(key)) return;
            GiveOne(target,key);
            if (master!=null) master.Signals.Attacks++;
            // Self-made pieces do not go back into the player's warehouse.
            if (target!=master) target.ForgedBirth=true;
            StatInherited++;
            EmitSound("mod");
            Cue(BattleCueType.Inherit,0,"mod_forger",target.PosRow,target.ColF,target.Id,fromEnemy:master);
        }

        void Workbench(int r,int c,double dt)
        {
            double remaining=Cells[r,c].OutpostUntil-Time;
            if (remaining<=0 || Math.Floor((remaining+dt)/4)==Math.Floor(remaining/4)) return;
            var a=Apprentice(null,r,c+.5,1.5);
            if (a!=null) FinishPart(null,a,PartFor(a,6,"M"));
        }

        void Forge(CanonicalEnemy e,double dt)
        {
            e.ForgeTimer-=dt;
            if (e.ForgeTimer>0) return;
            e.ForgeTimer+=e.ForgePeriod;
            double range=e.Has(Strain.Mass) ? 1.25 : 2.5;
            int randomStart() => Math.Min(11,(int)(NextRand()*12));
            if (e.Has(Strain.Space))
            {
                foreach(var image in Copies)
                {
                    if (!image.Hostile || !image.Alive || image.TemporaryPart!=null ||
                        Math.Abs(image.Row-e.PosRow)>range || Math.Abs(image.Col-e.ColF)>range) continue;
                    image.TemporaryPart="arc_coil";
                    Cue(BattleCueType.Mirror,0,e.TypeId,image.Row,image.Col,image.SourceId,fromEnemy:e);
                    e.Signals.Attacks++; EmitSound("mod"); return;
                }
            }
            if (e.Has(Strain.Economy))
            {
                var target=Apprentice(e,e.Row,e.ColF,range) ?? e;
                if (target.Inherited.Count>=target.ForgeCapacity) return;
                int index=Warehouse.FindIndex(id=>Workshop.BasicPart(id) && !target.Inherited.Contains(id));
                if (index<0) return;
                FinishPart(e,target,Warehouse[index]); Warehouse.RemoveAt(index); return;
            }
            if (e.Has(Strain.Extreme) || e.Has(Strain.Stability))
            {
                bool mix=e.Has(Strain.Stability);
                var a=Apprentice(e,e.Row,e.ColF,range,true) ?? e;
                if (a.Inherited.Count>=2) return;
                if (a.Inherited.Count==0) FinishPart(e,a,PartFor(a,randomStart(),"M"));
                var side=Workshop.Side(a.Inherited[0]);
                FinishPart(e,a,PartFor(a,randomStart(),mix ? side=="M" ? "G" : "M" : side));
                if (mix) LowerStability(a,75);
                else { a.ExtraMass+=2; a.MaxHp*=1.2; a.Hp*=1.2; }
                return;
            }
            bool terrain=e.Has(Strain.Terrain), recycle=e.Has(Strain.Process);
            Corpse chosen=null;
            double best=range*range+1e-7;
            foreach(var body in Corpses)
            {
                if (body.Life<=0 || !InBounds(body.Row,body.Col,Rows,Cols)) continue;
                double d=(body.Row-e.PosRow)*(body.Row-e.PosRow)+(body.Col-e.ColF)*(body.Col-e.ColF);
                if (d>=best) continue;
                if (!terrain && !recycle && (e.Inherited.Count>=e.ForgeCapacity ||
                    !body.Mods.Exists(id=>Workshop.BasicPart(id) && !e.Inherited.Contains(id)))) continue;
                best=d; chosen=body;
            }
            if (chosen!=null)
            {
                if (terrain || recycle)
                {
                    int r=chosen.Row,c=chosen.Col;
                    if (terrain) Cells[r,c].OutpostUntil=Time+16;
                    else
                    {
                        AddPrion(r,c);
                        foreach(var a in Enemies)
                            if (a.Alive && Math.Abs(a.PosRow-r)<=2 && Math.Abs(a.ColF-c)<=2)
                                a.InfusedUntil=Time+8;
                    }
                    Cue(BattleCueType.Inherit,0,e.TypeId,r,c,fromEnemy:e);
                    e.Signals.Attacks++;
                }
                else
                {
                    var pool=chosen.Mods.FindAll(id=>Workshop.BasicPart(id) && !e.Inherited.Contains(id));
                    if (e.Has(Strain.Chirality) && pool.Exists(id=>Workshop.Side(id)=="M"))
                        pool.RemoveAll(id=>Workshop.Side(id)!="M");
                    FinishPart(e,e,pool[Math.Min(pool.Count-1,(int)(NextRand()*pool.Count))]);
                }
                chosen.Life=0;
                return;
            }
            if (terrain || recycle) return;
            var other=Apprentice(e,e.Row,e.ColF,e.Has(Strain.Mass) ? .65 : 1);
            if (other!=null) FinishPart(e,other,PartFor(other,randomStart(),e.Has(Strain.Chirality) ? "M" : null));
        }

        void ClearHazard(int r,int c,string source)
        {
            var cell=Cells[r,c];
            if (cell.OutpostUntil>Time) Cue(BattleCueType.Split,0,source,r,c);
            cell.OutpostUntil=cell.RustUntil=cell.JamUntil=0;
            foreach(var e in Enemies)
            {
                if (!e.Alive || e.Row!=r || (int)Math.Round(e.ColF)!=c) continue;
                if (e.TypeId=="shade") e.RevealUntil=Time+4;
                if (e.TypeId=="parasite" && !Armored(e)) ReleaseHost(e);
            }
        }
    }
}
