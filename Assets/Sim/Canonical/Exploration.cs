using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class WebCell
    {
        public int Chirality;
        public double Rekindle;
    }

    public sealed partial class Corpse
    {
        public string Card;
        public int Hand;
        public bool Trace, Sample;
    }

    public sealed partial class CanonicalEnemy
    {
        public string Origin;
        public double GrayRange;
        public int GrayCount;
        public int Hand, Blind, LastUnit, MarkSource, CorrosionSource;
        public double BlindUntil, Corrosion, CorrosionEnd;
        public bool Gray => !string.IsNullOrEmpty(Origin);
    }

    public sealed partial class CanonicalSimulation
    {
        public double NextHarvest, NextDiffusion;
        public bool Embargo;

        void BeginExploration()
        {
            Rows=5; Cols=9; Cells=CreateBoard(2);
            Energy=420; PrepRemaining=PrepDuration=35;
            Supply(4);
            PrepareFixtures();
            NextHarvest=10; NextDiffusion=3;
            int n=Math.Max(0,(int)Math.Round(Plan.pressure*Rows*(Cols-2)/125.0));
            for (int i=0;i<n;i++)
            {
                int slot=(i*13+Plan.site*7+3)%(Rows*(Cols-2));
                int r=slot%Rows, c=slot/Rows+2;
                if (UnitAtCell(r,c)==null && AddPrion(r,c)) Cells[r,c].Chirality=(i%2==0 ? -1 : 1);
            }
            if (!string.IsNullOrEmpty(Plan.traceCard))
            {
                TraceAt(2,4,Plan.traceCard,Plan.traceHand,Plan.traceParts);
                if (Plan.earlier!=null) for(int j=0;j<Plan.earlier.Length;j++)
                {
                    var mark=Plan.earlier[j];
                    TraceAt(j==0 ? 1 : 3,5,mark.card,mark.hand,mark.parts);
                }
            }
        }

        void TraceAt(int row,int col,string card,int hand,string parts)
        {
            AddPrion(row,col);
            if (Cells[row,col].Prion) Cells[row,col].Chirality=hand;
            Corpses.Add(new Corpse { Id=NextEntityId++,Row=row,Col=col,Trace=true,Card=card,Hand=hand,
                Name="错齿 · "+Workshop.Name(card)+" "+parts+" "+Workshop.HandName(hand),Life=90,MaxLife=90 });
        }

        public bool AdvanceBlight(int id,bool on)
        {
            var u=UnitById(id);
            if (!Live || !Outside || u==null || !u.Alive || u.Fused || u.Advancing==on)
                return Reject("当前无法改变灰腐进程");
            if (on && (u.Hand==0 || Plan.Immunity(u.CardId,u.Hand)==0)) return Reject("主动灰腐化需要非中性手性和对应抗体");
            u.Advancing=on; LastError=""; return true;
        }

        public bool Unseal(int id)
        {
            var u=UnitById(id);
            if (!Live || !Outside || u==null || u.DormantUntil<=Time || Energy<30)
                return Reject("解除查封需要 30 能量");
            Energy-=30; u.DormantUntil=0; StatUnsealed++; LastError=""; return true;
        }

        public void Remember(CanonicalUnit u)
        {
            if (!Outside || u==null) return;
            // An eater takes the physical items before Fallen runs. The slot
            // counts retain the victim's loadout, including a stolen last part.
            if (u.Parts.Count==0 && (FieldRevision<4 || u.Genes+u.Machines==0)) return;
            TraceCard=u.CardId; TraceHand=u.Hand; TraceParts=u.Genes+"G "+u.Machines+"M";
        }
        void Fallen(CanonicalUnit u)
        {
            for (int j=1;j<u.Jobs.Count;j++) Refund(u.Jobs[j]);
            u.Jobs.Clear();
            Remember(u);
            if (!Outside || u.Mutinied) return;
            var corpse=new Corpse { Id=NextEntityId++,Row=u.Row,Col=u.Col,Name=u.Def.Name,Card=u.CardId,
                Life=28,MaxLife=28,Hand=u.Hand,Sample=u.Fused };
            if (!u.Fused) foreach (string p in u.Parts) if (Workshop.BasicPart(p)) corpse.Mods.Add(p);
            Corpses.Add(corpse);
            Cue(BattleCueType.Remains,u.Id,u.CardId,u.Row,u.Col);
        }

        public Corpse Remains(int row,int col,int id=0) =>
            Corpses.Find(c=>c.Row==row && c.Col==col && c.Life>0 && (id==0 || c.Id==id));

        // Old tapes address a tile. Their UI can only act on its first body.
        // New orders also bind the entity so a stale click cannot consume a neighbour.
        public string RemainsObstacle(Corpse body,bool excise)
        {
            if (!Outside || !Live || body==null || !InBounds(body.Row,body.Col,Rows,Cols) ||
                body.Life<=0 || !Corpses.Contains(body)) return "残骸已失效";
            var cell=Cells[body.Row,body.Col];
            if (cell.Prion) return "须先净化灰腐覆盖的残骸";
            if (FieldRevision<4)
            {
                if (Remains(body.Row,body.Col)!=body) return "旧局须先处理同格第一具残骸";
                if (excise && cell.OutpostUntil>Time) return "旧局须先拆除同格工坊";
            }
            if (excise) return Energy<ExciseCost ? "切除需要 18 能量" : "";
            return Warehouse.Count+body.Mods.Count>WarehouseCap ? "仓库空间不足，请先装配零件" : "";
        }

        public bool ExposedParts(Corpse body) =>
            FieldRevision>=3 && Outside && body!=null && body.Life>0 && !body.Trace && !body.Sample &&
            body.Mods.Count>0 && InBounds(body.Row,body.Col,Rows,Cols) && Cells[body.Row,body.Col].Prion;

        // A virus can carry real components from a contaminated tile. Transfer
        // ownership so later salvage and the carrier's drops cannot both pay.
        void InheritRemains(CanonicalEnemy virus)
        {
            int capacity=virus.ForgeCapacity;
            if (virus.Inherited.Count>=capacity) return;
            int col=(int)Math.Floor(virus.ColF+.5);
            foreach(var body in Corpses)
            {
                if (body.Row!=virus.Row || body.Col!=col || !ExposedParts(body)) continue;
                int taken=0;
                for(int i=0;i<body.Mods.Count && virus.Inherited.Count<capacity;)
                {
                    string part=body.Mods[i];
                    if (!Workshop.BasicPart(part) || virus.Inherited.Contains(part)) { i++; continue; }
                    body.Mods.RemoveAt(i);
                    virus.Inherited.Add(part);
                    ApplyInheritedMod(virus,part);
                    taken++;
                }
                if (taken==0) continue;
                StatInherited+=taken;
                EmitSound("inherit");
                Cue(BattleCueType.Inherit,0,virus.TypeId,body.Row,body.Col,virus.Id,fromEnemy:virus);
                return;
            }
        }

        public bool Salvage(int row,int col,int id=0)
        {
            if (!Outside || !Live || !InBounds(row,col,Rows,Cols)) return false;
            var c=Remains(row,col,id);
            if (c==null) return Reject("目标格没有可回收的残骸");
            string reason=RemainsObstacle(c,false);
            if (reason.Length>0) return Reject(reason);
            Salvage(c,false);
            LastError="";
            return true;
        }
        void Salvage(Corpse c,bool collector)
        {
            foreach(string item in c.Mods) if (AddModPart(item)) StatPartsCollected++;
            if (c.Sample && c.Hand!=0 && !string.IsNullOrEmpty(c.Card))
                Cargo.Item(c.Card).Add(c.Hand,collector && NextRand()<.5 ? 2 : 1);
            Gather(collector ? 2 : 1);
            Cargo.recovered++;
            Corpses.Remove(c); EmitSound("collect");
            Cue(BattleCueType.Cleanse,0,c.Card,c.Row,c.Col);
        }

        public int CargoCapacity => Outside ? Plan.Site.Capacity(Plan.tool,ClearedWave) : 0;
        void Gather(int n)
        {
            if (!Outside) return;
            Cargo.material=Math.Min(CargoCapacity,Cargo.material+n);
        }
        void Exposure(CanonicalUnit u,double gain)
        {
            double amount=ExposureGain(u,gain);
            if (amount>0) u.Exposure=Math.Min(100,u.Exposure+amount);
        }
        double ExposureGain(CanonicalUnit u,double gain)
        {
            if (!Outside || u.Fused || u.Hand==0 || !u.Alive || gain<=0) return 0;
            if (HasMod(u,"quarantine")) gain*=.5;
            if (Plan.Immunity(u.CardId,u.Hand)!=0) gain*=.8;
            if (Cells[u.Row,u.Col].VineOwner!=null) gain*=.6;
            if (u.RefugeUntil>Time) gain*=.5;
            foreach(var v in Units)
                if (v!=u && v.Alive && v.Fused && v.Lock==2 && Role(v)==2 && Near(v,u,1)) { gain*=.75; break; }
            return gain;
        }
        double EnvironmentSource(CanonicalUnit u)
        {
            var cell=Cells[u.Row,u.Col];
            if (!cell.Prion || Isolated(u.Row,u.Col)) return 0;
            double rate=cell.Chirality==u.Hand ? 1.25 : cell.Chirality==0 ? 1 : .75;
            if (Role(u)==3) rate*=1+Math.Min(.5,PrionTotal*.02);
            if (FieldRevision>=3 && cell.Terrain==WebTerrain.Root) rate*=.5;
            return rate;
        }
        public double EnvironmentalExposure(CanonicalUnit u) =>
            !Outside || u==null || !u.Alive || u.Hand==0 || u.Fused ? 0 : ExposureGain(u,EnvironmentSource(u));
        // 0 offensive, 1 front line, 2 support, 3 economic.
        public static int Role(CanonicalUnit u)
        {
            if (u.Def.EnergyPerSecond>0 || u.CardId=="spore_reclaimer") return 3;
            switch (u.CardId)
            {
                case "wood_wall": case "ark_wall": case "phase_anchor": case "ark_shieldman": return 1;
                case "weaver": case "chrono_anchor": case "overclock": return 2;
                default: return u.Def.Category=="build" ? 2 : 0;
            }
        }

        void Transform(CanonicalUnit u)
        {
            if (u.Hand==0 || u.Fused || !u.Alive) return;
            StatConversions++;
            u.Fused=true; u.Advancing=false;
            u.Lock=Plan.Immunity(u.CardId,u.Hand);
            u.Overloaded=false;
            Cue(BattleCueType.Mutate,u.Id,u.CardId,u.Row,u.Col);
            EmitSound("transform");
            if (u.Lock!=0) { u.Hp=Math.Max(u.Hp,u.MaxHp*.6); return; }
            u.Mutinied=true; u.RewindCharm=false; u.Hp=0;
            StatBetrayals++;
            GrayEnemy(u.Def,u.Hand,u.Row,u.Col,u);
        }

        CanonicalEnemy GrayEnemy(CardDef def,int hand,int row,double col,CanonicalUnit host=null)
        {
            var source=new EnemyDef { Id=def.Id, Name="灰腐 · "+def.Name, Role=def.Role,
                Hp=Math.Max(100,host?.MaxHp ?? def.Hp), Dmg=Math.Max(8,(host?.Damage ?? def.Dmg)*.65),
                Speed=def.MoveSpeed>0 ? .48 : .26, Interval=Math.Max(.7,host?.Interval ?? def.Interval),
                CoreDmg=18, Elite=true, Desc="由"+def.Name+"转化的"+Workshop.HandName(hand)+"灰腐形态。击破可取样。" };
            var e=new CanonicalEnemy { Id=NextEntityId++, TypeId=def.Id, Def=source, Row=row,PosRow=row,ColF=col,
                Hp=source.Hp,MaxHp=source.Hp, Speed=source.Speed,Damage=source.Dmg,Interval=source.Interval,
                CoreDmg=18,Elite=true,Origin=def.Id,Hand=hand };
            e.GrayRange=Math.Max(.55,host?.Range ?? def.Range);
            string mode=def.Ability;
            e.GrayLevel=host?.Level ?? 0;
            e.GrayHigh=host?.ObsHigh==true;
            e.GrayBloom=mode=="sym_trap" && host?.SynergyLevel>=8;
            e.GrayRows=mode=="sym_multi" ? (host?.SynergyLevel==8 ? 2 : 1) :
                mode=="ark_arc" || host?.ObsSpace==true && def.Faction=="third" ? 1 : 0;
            if (mode=="sym_multi")
            {
                e.GrayCount=Math.Max(2,host?.HeadCount ?? 2);
                e.Volley=new List<int>(e.GrayCount);
            }
            if (mode=="sym_weaver") e.GrayRange=host?.SynergyLevel==8 ? 3 : 2;
            if (mode=="obs_gravity") e.GrayRange=def.SingularityRadius;
            if (mode=="obs_node") { e.GrayRange=def.BeamRadius; e.Damage=def.BeamDamage*.65; }
            if (mode=="ark_shieldman" || mode=="ark_guard") { e.Damage=source.Dmg=12; e.GrayRange=Math.Max(2,e.GrayRange); }
            if (host?.ObsScatter==true && (mode=="obs_ranger" || mode=="obs_freq" || mode=="obs_chrono")) e.Interval*=.5;
            Enemies.Add(e); currentReport?.Spawn(e);
            return e;
        }

        void ExplorationWave()
        {
            int wave=WaveIndex+1;
            if (Plan.Site.Mission==Mission.Archive && wave==3)
            {
                Embargo=true;
                foreach(var u in Units) if (Workshop.IsShop(u.CardId) || u.Parts.Count>0) u.DormantUntil=Time+25;
                EmitSound("overload");
            }
            if ((Plan.Site.Mission==Mission.Hunt && wave%2==0) ||
                (Plan.Site.Mission==Mission.Archive && wave==2) || (Plan.Site.Mission==Mission.Heart && wave%3==0))
            {
                int side=wave%4==0 ? 1 : -1;
                GrayEnemy(Workshop.Card(wave==3 ? "ark_infantry" : "sprout"),side,wave%Rows,Cols+.15);
            }
        }

        void ExplorationReward()
        {
            Gather(1+Plan.pressure/40+(Plan.tool>0 && ClearedWave%2==0 ? 1 : 0));
            if (Plan.Site.Mission==Mission.Archive && WaveIndex+1==Plan.Site.Waves && Cargo.SampleCount==0)
                Cargo.Item("sprout").Add(-1);
        }

        void UpdateExposure(double dt)
        {
            foreach(var u in Units)
            {
                if (!u.Alive) continue;
                if (u.Fused) { MaintainMutation(u,dt); continue; }
                if (u.Hand==0) { u.Advancing=false; continue; }
                if (u.Advancing && Plan.Immunity(u.CardId,u.Hand)==0) u.Advancing=false;
                if (u.Advancing) Exposure(u,5*dt);
                double rate=EnvironmentSource(u);
                if (rate>0) Exposure(u,rate*dt);
                if (u.Exposure>=100-1e-7) Transform(u);
            }
            if (Time>=NextHarvest)
            {
                NextHarvest=Time+10;
                if (Plan.Site.Mission==Mission.Farming && PrionTotal>=4 && Cargo.material<CargoCapacity)
                { Gather(1); Cargo.harvested++; }
                if (Plan.Site.Mission==Mission.Stability && Phase==SimPhase.Wave)
                {
                    bool stable=false;
                    foreach(var u in Units) if (u.Alive && !u.Fused)
                    {
                        u.Instability=Math.Min(85,u.Instability+22);
                        if (!u.Overloaded && u.Parts.Count>0 && EffectiveStability(u,u.Genes,u.Machines,u.Parts.Contains("root_lock"))>Workshop.Threshold)
                            stable=true;
                    }
                    if (stable) StatStablePulses++;
                }
            }
            if (Time>=NextDiffusion)
            {
                NextDiffusion=Time+3;
                foreach(var c in Corpses) if (c.Life>0 && c.MaxLife-c.Life>=5) AddPrion(c.Row,c.Col);
                NormalizeOpposites();
            }
        }

        void MaintainMutation(CanonicalUnit u,double dt)
        {
            var cell=Cells[u.Row,u.Col];
            if (cell.Prion && cell.Chirality==u.Hand) u.Hp=Math.Min(u.MaxHp,u.Hp+dt*6);
            if (cell.Prion && cell.Chirality==-u.Hand && u.Hand!=0 && u.NextNeutralize<=Time)
            { u.NextNeutralize=Time+3; ClearPrion(u.Row,u.Col); }
            if (Math.Abs(u.Lock)==1 || (u.Lock==2 && Role(u)==1)) cell.PrionBlockUntil=Math.Max(cell.PrionBlockUntil,Time+.25);
            if (u.Lock!=2) return;
            if (Role(u)==2)
            {
                foreach(var ally in Units) if (ally!=u && ally.Alive && Near(ally,u,1))
                {
                    ally.Hp=Math.Min(ally.MaxHp,ally.Hp+3*dt);
                    ally.SymbiosisUntil=FieldRevision>=3 ? Math.Max(ally.SymbiosisUntil,Time+.5) : Time+.5;
                }
            }
            if (Role(u)==3 && Time>=u.NextAbsorb)
            {
                u.NextAbsorb=Time+4;
                for(int r=Math.Max(0,u.Row-1);r<=Math.Min(Rows-1,u.Row+1);r++)
                for(int c=Math.Max(0,u.Col-1);c<=Math.Min(Cols-1,u.Col+1);c++)
                    if (ClearPrion(r,c)) { Energy+=4+PrionTotal*.5; Gather(1); return; }
            }
        }
        bool Isolated(int r,int c)
        {
            foreach(var wall in Units)
                if (wall.Alive && wall.CardId=="ark_wall" && Math.Abs(r-wall.Row)<=1 && Math.Abs(c-wall.Col)<=1)
                    return true;
            return false;
        }

        void NormalizeOpposites()
        {
            for(int r=0;r<Rows;r++)
            for(int c=0;c<Cols;c++)
            {
                var x=Cells[r,c];
                if (!x.Prion || x.Chirality==0) continue;
                bool Cancel(int rr,int cc)
                {
                    if (!InBounds(rr,cc,Rows,Cols)) return false;
                    var y=Cells[rr,cc];
                    if (!y.Prion || x.Chirality!=-y.Chirality) return false;
                    ClearPrion(r,c); ClearPrion(rr,cc); return true;
                }
                if (!Cancel(r,c+1)) Cancel(r+1,c);
            }
        }

        double ContactDose(CanonicalEnemy e,double dt) =>
            dt*(e.Inherited.Contains("chlorophyll") ? 15 : 10)*e.EffectiveContact(Time);

        // Inspect only the current contact. Never run attack, guard or movement logic from the UI.
        public CanonicalUnit MarkedContact(CanonicalEnemy e,out double rate)
        {
            rate=0;
            if (!Outside || e==null || !e.Alive || !e.Def.Eat || e.MarkTimer<=0) return null;
            var host=e.EatTarget;
            if (host==null)
            {
                int col=(int)Math.Floor(e.ColF);
                if (e.BlockedTime<=0 || !InBounds(e.Row,col,Rows,Cols) || e.ColF-col>=.5) return null;
                host=EnemyBlockerAt(e.Row,col);
            }
            if (host==null || !host.Alive || host.ImmuneReality) return null;
            if (e.StunTimer<=0 && e.Guarded!=host.Id) rate=ExposureGain(host,ContactDose(e,1));
            return host;
        }

        void Infect(CanonicalEnemy e,CanonicalUnit u,double dt)
        {
            if (!Outside || u.Hand==0 || u.Fused || e.StunTimer>0 || !e.Def.Eat) return;
            if (!u.VirusGuard && e.BlockedTime<.001)
            {
                foreach(var ally in Units) if (ally.Alive && ally.CardId=="ark_shieldman" && Near(ally,u,Math.Max(1,(int)ally.Range)))
                { u.VirusGuard=true; e.Guarded=u.Id; break; }
            }
            if (e.Guarded==u.Id) return;
            if (e.Guarded!=0) e.Guarded=0;
            Exposure(u,ContactDose(e,dt));
        }

        void ExploreKill(CanonicalEnemy e)
        {
            if (e.Gray && e.Hand!=0)
            {
                var u=UnitById(e.LastUnit);
                Cargo.Item(e.Origin).Add(e.Hand,u!=null && HasMod(u,"rootdrill") ? 2 : 1);
                Gather(2);
            }
            if (e.Elite || e.Def.Elite) Gather(1);
        }
    }

    public sealed partial class CanonicalUnit { public double NextAbsorb; }
    public sealed partial class CanonicalEnemy { public double ContactMultiplier=1; public int Guarded; }
}
