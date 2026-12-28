using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public struct AssemblyForecast
    {
        public int Genes, Machines, Stability, Hand, Antibody;
        public bool Overload;
        public string Obstacle;
        public bool Allowed => string.IsNullOrEmpty(Obstacle);
        public string Text => Genes+"G "+Machines+"M · 稳定 "+Stability+(Overload ? " 过载" : "")+" · "+
            Workshop.HandName(Hand)+(Hand==0 ? " 不转化" : Antibody==2 ? " 双锁" : Antibody!=0 ? " 单锁匹配" : " 无对应抗体");
    }

    public sealed partial class CanonicalSimulation
    {
        public Deployment Plan { get; private set; }
        public bool Modern => Plan!=null;
        public string FieldRules { get; private set; }
        public int FieldRevision { get; private set; }
        public bool FirstField => FieldRevision==1;
        public bool CurrentField => FieldRevision>=3;
        public bool Outside => Plan!=null && Plan.Outside;
        public int StatOverloads, StatConversions, StatBetrayals, StatForges;
        public double OverloadDamage;
        public readonly ExpeditionCargo Cargo=new ExpeditionCargo();
        public int TraceHand;
        public string TraceCard, TraceParts;

        internal void BeginDeployment(Deployment plan,string rules=CampaignRun.FrontierRules)
        {
            int revision=CampaignRun.FieldRevision(rules);
            if (revision==0 || plan==null || !plan.Valid(FactionId,Endless) || Lab!=null || !Campaign || Modern)
                throw new ArgumentException(nameof(plan));
            FieldRules=rules;
            FieldRevision=revision;
            Plan=plan;
            void Add(string key)
            {
                var def=Workshop.Card(key);
                if (FactionHas(def.Faction)) Cards.Add(new CardSlot {DefId=key,Def=def});
            }
            if (plan.Has(Workshop.GeneShop)) Add(Workshop.GeneShop);
            if (plan.Has(Workshop.MetalShop)) Add(Workshop.MetalShop);
            Add(Workshop.Mirror);
            if (Outside) BeginExploration();
        }

        bool Reject(string reason) { LastError=reason; return false; }
        public bool Overload(CanonicalUnit u) => Modern ? u.Overloaded : u.Stability<OverloadThreshold;
        bool Live => Phase==SimPhase.Prep || Phase==SimPhase.Wave;
        public AssemblyForecast Forecast(CanonicalUnit u,string part,bool remove=false) =>
            CheckAssembly(u,part,remove,preview:true);

        // A preview describes the state after the neighbor refresh. The actual
        // order still uses the original pre-refresh check when clearing overload.
        AssemblyForecast CheckAssembly(CanonicalUnit u,string part,bool remove,bool preview)
        {
            var f=new AssemblyForecast();
            if (!Modern || u==null || !u.Alive || !Live) { f.Obstacle="当前不能装配"; return f; }
            bool frame=Workshop.Tier(part)>0;
            var def=Workshop.Mod(part);
            if (!frame && def==null) { f.Obstacle="未知零件"; return f; }
            int g=u.Genes, m=u.Machines;
            if (!frame) { if (def.Slot=="G") g+=remove ? -1 : 1; else m+=remove ? -1 : 1; }
            string to=frame ? remove ? "" : part : u.Structure;
            f.Genes=g; f.Machines=m;
            f.Hand=Workshop.Hand(g,m)*(u.Flipped ? -1 : 1);
            f.Antibody=f.Hand==0 ? 0 : Plan.Immunity(u.CardId,f.Hand);
            f.Stability=EffectiveStability(u,g,m,part=="root_lock" ? !remove : u.Parts.Contains("root_lock"),
                preview ? part : null,remove);
            f.Overload=f.Stability<=Workshop.Threshold || (!remove && u.Overloaded);
            bool installed=frame ? u.Structure==part : u.Parts.Contains(part);
            if (u.Fused) f.Obstacle="灰腐形态已融合，装配冻结";
            else if (u.DormantUntil>Time) f.Obstacle="换齿权暂被查封";
            else if (remove && !installed) f.Obstacle="未装配该零件";
            else if (!remove && installed) f.Obstacle="同一改造不能重复安装";
            else if (!remove && !Plan.Has(part)) f.Obstacle="尚未研发";
            else if (Workshop.IsTag(part) && FactionId!="chaos") f.Obstacle="只有混合协议可嫁接";
            else if (!Workshop.Fits(to,g,m)) f.Obstacle="槽位不匹配，先调整结构或卸下改造";
            else if (remove && Warehouse.Count>=WarehouseCap) f.Obstacle="库存已满";
            else if (!remove && !Warehouse.Contains(part)) f.Obstacle="库存缺少"+Workshop.Name(part);
            return f;
        }

        bool Fit(string part,int row,int col,bool remove)
        {
            var u=UnitAtCell(row,col);
            var f=CheckAssembly(u,part,remove,preview:false);
            if (!f.Allowed) return Reject(f.Obstacle);
            if (remove) Warehouse.Add(part); else Warehouse.Remove(part);
            if (Workshop.Tier(part)>0)
            {
                if (!remove && !string.IsNullOrEmpty(u.Structure)) Warehouse.Add(u.Structure);
                u.Structure=remove ? "" : part;
            }
            else
            {
                if (remove) u.Parts.Remove(part); else u.Parts.Add(part);
                if (part=="quarantine")
                {
                    // Reinstalling the same plate cannot replenish spent charges.
                    if (remove)
                    {
                        u.PlateRemaining=(int)u.Shield; u.SavedGuard=u.FlipGuard;
                        u.Shield=0; u.FlipGuard=false;
                    }
                    else
                    {
                        u.Shield=u.PlateUsed ? u.PlateRemaining : 2;
                        u.FlipGuard=!u.PlateUsed || u.SavedGuard;
                        u.PlateUsed=true;
                    }
                }
                u.ModG=u.Parts.Find(p=>Workshop.Side(p)=="G");
                u.ModM=u.Parts.Find(p=>Workshop.Side(p)=="M");
            }
            u.Genes=f.Genes; u.Machines=f.Machines;
            if (remove && f.Stability>Workshop.Threshold) u.Overloaded=false;
            if (!remove) StatModsInstalled++;
            if (u.Hand==0 || f.Antibody==0) u.Advancing=false;
            RefreshPlantSynergy();
            if (part==Workshop.MetalTag && (u.Ability=="obs_node" || u.Ability=="obs_phase" || u.Ability=="obs_gravity"))
                RefreshPausedNetwork();
            EmitSound("mod"); LastError="";
            return true;
        }
        public bool Unequip(string part,int row,int col) => Modern && Fit(part,row,col,true);

        public string ProductionReason(CanonicalUnit shop,string product)
        {
            if (!Modern || !Live || shop==null || !shop.Alive || !Workshop.IsShop(shop.CardId) ||
                Workshop.Tier(product)<0 || (shop.CardId==Workshop.GeneShop)!=(Workshop.Side(product)=="G"))
                return "请选择对应谱系的制备建筑";
            if (!Plan.Has(product)) return "请先在实验室研发";
            if (Workshop.IsTag(product) && FactionId!="chaos") return "混合协议专属";
            if (shop.DormantUntil>Time) return "制备建筑已封停";
            if (Cells[shop.Row,shop.Col].RustUntil>Time) return "地块受干扰，制备暂停";
            if (shop.Jobs.Count>=3) return "队列已满";
            if (Energy<Workshop.Energy(product)) return "制备能量不足";
            int count=0;
            foreach (var id in Warehouse) if (Workshop.BasicPart(id) && Workshop.Side(id)==Workshop.Side(product)) count++;
            return count<Workshop.Ingredients(product) ? "同谱系基础零件不足" : "";
        }
        public bool Produce(int id,string product)
        {
            var u=UnitById(id);
            string reason=ProductionReason(u,product);
            if (reason!="") return Reject(reason);
            var job=new Fabrication{ Product=product, Remaining=Workshop.Seconds(product) };
            foreach(string item in Warehouse)
                if (Workshop.BasicPart(item) && Workshop.Side(item)==Workshop.Side(product))
                {
                    job.Paid.Add(item);
                    if (job.Paid.Count==Workshop.Ingredients(product)) break;
                }
            return StartJob(u,job);
        }
        bool StartJob(CanonicalUnit u,Fabrication job)
        {
            foreach(string item in job.Paid) Warehouse.Remove(item);
            Energy-=Workshop.Energy(job.Product);
            u.Jobs.Add(job);
            EmitSound("mod"); LastError="";
            return true;
        }
        public bool CancelJob(int id,int slot)
        {
            var u=UnitById(id);
            if (!Modern || !Live || u==null || slot<=0 || slot>=u.Jobs.Count) return Reject("仅可撤销尚未开工的订单");
            Refund(u.Jobs[slot]);
            u.Jobs.RemoveAt(slot); LastError="";
            return true;
        }
        void Refund(Fabrication job)
        {
            // Refunds may briefly exceed the soft cap. Never destroy paid parts when a building falls.
            Energy+=Workshop.Energy(job.Product);
            Warehouse.AddRange(job.Paid);
        }
        public double FabricationRate(CanonicalUnit u)
        {
            if (!u.EnergyActive || u.DormantUntil>Time || Cells[u.Row,u.Col].RustUntil>Time) return 0;
            if (u.CardId==Workshop.MetalShop) return 1+.1*Math.Min(5,ELevel);
            var cell=Cells[u.Row,u.Col];
            return cell.Prion ? .5 : cell.Terrain==WebTerrain.Root ? 1.25 : 1;
        }
        void Fabricate(CanonicalUnit u,double step)
        {
            if (u.Jobs.Count==0) return;
            var job=u.Jobs[0];
            job.Remaining=Math.Max(0,job.Remaining-step*FabricationRate(u));
            if (job.Remaining>1e-8 || Warehouse.Count>=WarehouseCap) return;
            Warehouse.Add(job.Product); u.Jobs.RemoveAt(0);
            StatForges++; EmitSound("mod");
        }

        int EffectiveStability(CanonicalUnit u,int g,int m,bool anchored,string previewPart=null,bool remove=false)
        {
            int value=Workshop.Stability(g,m);
            if (u.Instability>0 || value<100)
            {
                int bonus=0;
                bool predict=previewPart!=null;
                foreach(var ally in Units)
                {
                    // In field-1/2 only earlier neighbors have refreshed when
                    // the host is processed. Later rules refresh all levels first.
                    if (ally==u && FieldRevision<3) predict=false;
                    if (ally==u || !ally.Alive || !Near(ally,u,1)) continue;
                    if (ally.CardId=="sprout")
                    {
                        int level=predict ? CountSynergy(ally,u,previewPart,remove) : ally.SynergyLevel;
                        bonus+=Math.Min(4,level);
                    }
                    if (ally.CardId=="wood_wall" && Cells[ally.Row,ally.Col].Terrain==WebTerrain.Root) bonus+=8;
                }
                if (Outside && Plan.Site.Mission==Mission.Cone && u.CardId=="ark_sniper") bonus+=10;
                double loss=u.Instability;
                if (anchored && Cells[u.Row,u.Col].Terrain==WebTerrain.Root) loss=Math.Max(0,loss-10);
                value+=Math.Min(20,bonus)-(int)Math.Ceiling(loss);
            }
            return Math.Max(0,Math.Min(100,value));
        }
        static bool Near(CanonicalUnit a,CanonicalUnit b,int radius) =>
            Math.Abs(a.Row-b.Row)<=radius && Math.Abs(a.Col-b.Col)<=radius;

        public bool HasRootCover(CanonicalUnit target)
        {
            if (FieldRevision<3 || target==null || !target.Alive) return false;
            // A large building can give or receive protection on any edge of its footprint.
            foreach(var u in Units)
                if (u!=target && u.Alive && u.Row<=target.Row+target.Size && target.Row<=u.Row+u.Size &&
                    u.Col<=target.Col+target.Size && target.Col<=u.Col+u.Size && HasMod(u,"root_lock"))
                    return true;
            return false;
        }

        void RefreshEquipment(CanonicalUnit u,ref double hp,ref double dmg,ref double haste,ref double interval,
            ref double regen,ref double range)
        {
            u.Stability=EffectiveStability(u,u.Genes,u.Machines,u.Parts.Contains("root_lock"));
            // A bare host has no equipment to remove. External suppression ends when stability recovers.
            if (u.Overloaded && u.Stability>Workshop.Threshold && u.Parts.Count==0 && string.IsNullOrEmpty(u.Structure))
                u.Overloaded=false;
            if (u.Stability<=Workshop.Threshold && !u.Overloaded && !u.Fused)
            { u.Overloaded=true; StatOverloads++; EmitSound("overload"); }
            foreach(string id in u.Parts) AccumulateMod(id,ref hp,ref dmg,ref haste,ref interval,ref regen);
            if (HasMod(u,"nerve") && Time-u.LastCombo<3) haste*=1+.06*u.Streak;
            if (HasMod(u,"servo")) range+=1;
            if (HasMod(u,"photoskin")) regen+=(Cells[u.Row,u.Col].Prion ? 0 : 2)+u.SynergyLevel;
            if (u.IsMetal && u.Def.Faction!="human" && u.Level>0)
            {
                dmg*=1+.1*u.Level; hp*=1+.06*u.Level; haste*=1+.05*u.Level;
            }
            if (u.CardId=="protocol_tower" && u.IsGene) range+=.25*u.SynergyLevel;
            if (u.Fused)
            {
                if (u.Lock<0) { dmg*=1.35; haste*=1.15; }
                if (u.Lock==1) { hp*=1.35; regen+=5; }
                if (u.Lock==2) { dmg*=1.12; hp*=1.12; }
            }
        }

        public double OverloadBurnRate(CanonicalUnit u)
        {
            if (!Modern || u==null || !u.Overloaded || u.Hp<=u.MaxHp*.1) return 0;
            double drain=.1;
            if (HasMod(u,"nerve")) drain*=1.5;
            if (HasMod(u,"coolant")) drain*=.5;
            if (ActiveUnitCountWith("ark_guard")>0) drain*=.5;
            return u.MaxHp*drain;
        }
        public double OverloadBurnSeconds(CanonicalUnit u)
        {
            double rate=OverloadBurnRate(u);
            return rate>0 ? (u.Hp-u.MaxHp*.1)/rate : 0;
        }

        void MaintainEquipment(CanonicalUnit u,double step)
        {
            Fabricate(u,step);
            u.Instability=Math.Max(0,u.Instability-1.5*step);
            if (u.Overloaded && u.Hp>u.MaxHp*.1)
            {
                double before=u.Hp;
                u.Hp=Math.Max(u.MaxHp*.1,u.Hp-OverloadBurnRate(u)*step);
                OverloadDamage+=before-u.Hp;
            }
            if (HasMod(u,"photoskin") && u.Hp>=u.MaxHp) Energy+=step*u.Regen/6;
            if (HasMod(u,"spore_link"))
                foreach(var ally in Units) if (ally!=u && ally.Alive && Near(ally,u,1))
                    ally.Hp=Math.Min(ally.MaxHp,ally.Hp+3*step);
            if (HasMod(u,"chlorophyll") && Time>=u.NextPulse)
            {
                u.NextPulse=Time+5;
                foreach(var ally in Units) if (ally.Alive && Near(ally,u,1))
                {
                    ally.Exposure=Math.Max(0,ally.Exposure-8);
                    if (FieldRevision>=3) ally.Hp=Math.Min(ally.MaxHp,ally.Hp+8);
                }
                if (FieldRevision>=3 && Cells[u.Row,u.Col].Prion)
                {
                    ClearPrion(u.Row,u.Col);
                    Cue(BattleCueType.Cleanse,u.Id,u.CardId,u.Row,u.Col);
                }
                Cue(BattleCueType.Heal,u.Id,u.CardId,u.Row,u.Col);
            }
        }

        void Supply(int count)
        {
            var pool=new List<string>();
            foreach(string id in Workshop.Basic) if (Plan.Has(id)) pool.Add(id);
            for(int i=0;i<count && pool.Count>0;i++)
            {
                string side=i==0 ? "G" : i==1 ? "M" : "";
                var options=side=="" ? pool : pool.FindAll(x=>Workshop.Side(x)==side);
                if (options.Count==0) continue;
                string item=options[Math.Min(options.Count-1,(int)(NextRand()*options.Count))];
                pool.Remove(item);
                if (AddModPart(item)) StatPartsCollected++;
            }
        }
    }
}
