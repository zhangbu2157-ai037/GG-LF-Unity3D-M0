using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Keep the exported Web tables immutable. Old campaign replays still read those tables verbatim.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class Workshop
    {
        public const int Threshold = 30;
        public const string GeneShop = "gene_lab", MetalShop = "silicon_foundry", Mirror = "mirror_shard";
        public const string GeneTag = "tag_g", MetalTag = "tag_m";
        public static readonly string[] Basic = {
            "photoskin", "blindspore", "nerve", "root_lock", "spore_link", "chlorophyll",
            "rootdrill", "selfgear", "quarantine", "arc_coil", "servo", "coolant"
        };
        public static readonly string[] Products = { "frame_g", "frame_m", "crown_g", "crown_m", GeneTag, MetalTag };

        static ModDef Part(string id, string name, string slot, string effect, string cost, string inherit,
            double hp = 1, double damage = 1, double interval = 1, double regen = 0) =>
            new ModDef { Id=id, Name=name, Slot=slot, Effect=effect, Drawback=cost, Inherit=inherit,
                Desc=effect+"，"+cost, HpMul=hp, DamageMul=damage, IntervalMul=interval, Regen=regen };

        static readonly Dictionary<string, ModDef> extras = new Dictionary<string, ModDef> {
            { "root_lock", Part("root_lock","根须锚定","G","生命 +35%，根系上抵消 10 点外来降稳","攻击间隔 +15%","生命 +20%",1.35,1,1.15) },
            { "spore_link", Part("spore_link","孢子共生体","G","附近共生计数 +1，邻居每秒回复 3","伤害 −10%","每秒回复 4",1,.9) },
            { "chlorophyll", Part("chlorophyll","叶绿脉冲","G","每 5 秒回退自身与邻居 8 点进程","生命 −10%","接触推进加快",.9) },
            { "arc_coil", Part("arc_coil","电弧线圈","M","命中向两格内另一目标跳跃 35% 伤害","攻击间隔 +15%","伤害 +20%",1,1,1.15) },
            { "servo", Part("servo","伺服校准","M","射程 +1，伤害 +20%","生命 −10%","移动速度 +15%",.9,1.2) },
            { "coolant", Part("coolant","冷却液循环","M","攻击间隔 −18%，过载损伤减半","伤害 −10%","攻击间隔 −15%",1,.9,.82) },
            { GeneTag, Part(GeneTag,"共生标签","G","计入共生，异系嫁接","占用一个 G 槽","不可继承") },
            { MetalTag, Part(MetalTag,"方舟标签","M","接入 E 链，异系嫁接","占用一个 M 槽","不可继承") }
        };
        static readonly Dictionary<string, CardDef> facilities = new Dictionary<string, CardDef> {
            { GeneShop, Shop(GeneShop,"突变温室","plant","根系加速制备，灰腐侵蚀减速。", "芽") },
            { MetalShop, Shop(MetalShop,"硅基铸造厂","human","E 强化加速，断电暂停制备。","铸") },
            { Mirror, new CardDef { Id=Mirror, Ability=Mirror, Name="镜面碎片", Faction="third",
                Kind="spell", Category="tactic", Cost=45, Cooldown=12, Glyph="镜", Role="持久边线",
                Desc="在目标格指定边放置碎片，同一镜像空间内形成对称投影。", Detail="每格一片，重放可调整朝向。" } }
        };
        static CardDef Shop(string id,string name,string faction,string desc,string glyph) =>
            new CardDef { Id=id, Ability=id, Name=name, Faction=faction, Kind="unit", Category="build",
                Cost=65, Cooldown=5, Hp=320, Footprint=1, EnergyPerSecond=id==MetalShop ? -1 : 0,
                Glyph=glyph, Role="谱系制备", Desc=desc, Detail="每座可并行生产，最多等候两单。拆毁只退还未开工订单。" };

        public static CardDef Card(string id) => string.IsNullOrEmpty(id) ? null :
            facilities.TryGetValue(id,out var c) ? c : GameData.Card(id);
        public static ModDef Mod(string id) => string.IsNullOrEmpty(id) ? null :
            extras.TryGetValue(id,out var m) ? m : GameData.Mod(id);
        public static bool BasicPart(string id) => Array.IndexOf(Basic,id) >= 0;
        public static bool IsTag(string id) => id == GeneTag || id == MetalTag;
        public static bool IsShop(string id) => id == GeneShop || id == MetalShop;
        public static string Side(string id) => Mod(id)?.Slot ?? (id != null && id.EndsWith("_g",StringComparison.Ordinal) ? "G" : "M");
        public static int Tier(string id)
        {
            int i = Array.IndexOf(Products,id);
            return i < 0 ? -1 : i < 2 ? 1 : i < 4 ? 2 : 0;
        }
        public static int Ingredients(string product) => Tier(product) == 2 ? 4 : 2;
        public static int Seconds(string product) => Tier(product) == 2 ? 60 : Tier(product) == 1 ? 30 : 45;
        public static int Energy(string product) => Tier(product) == 2 ? 50 : Tier(product) == 1 ? 20 : 30;
        public static string Name(string id)
        {
            switch (id)
            {
                case "frame_g": return "根系支架 · 2G1M";
                case "frame_m": return "齿轮支架 · 1G2M";
                case "crown_g": return "共生突变 · 4 槽偏 G";
                case "crown_m": return "硅基融合 · 4 槽偏 M";
                default: return Mod(id)?.Name ?? Card(id)?.Name ?? id;
            }
        }
        public static string Effect(string id)
            => Effect(id,true);
        public static string Effect(string id,bool currentField,CardDef host=null)
        {
            // In the guide, compare recipients. In loadouts, describe the selected host only.
            if (id==GeneTag)
            {
                if (host==null) return "计入共生。方舟破盾时释放孢子，周围减速至少 45%，持续 3 秒。标记观察者的目标在标记期内死亡，额外贡献 1 点共生 8 秒。观测节点每级共生延长连线 0.25 格，取两端较高等级。";
                if (host.Faction=="plant") return "同系标签参与手性与稳定性计算，共生贡献不重复";
                if (host.Faction=="human") return "计入共生。破盾时释放孢子，周围减速至少 45%，持续 3 秒";
                if (host.Id=="observer") return "计入共生。标记期内目标死亡，额外贡献 1 点共生 8 秒";
                if (host.Id=="protocol_tower") return "计入共生。每级共生延长连线 0.25 格，取两端较高等级";
                return "计入共生，可为相邻单位贡献 1 点共生";
            }
            if (id==MetalTag)
            {
                if (host==null) return "异系获得局部 E +1。共生单位在根系上命中时，向两格内另一目标跳跃 35% 伤害。观测节点每 0.25 秒平分连线上方舟系最高与最低的护盾，差值须达到 1。";
                if (host.Faction=="human") return "同系标签参与手性与稳定性计算，E 等级不重复";
                if (host.Id=="protocol_tower") return "局部 E +1。沿线方舟系护盾相差至少 1 时，每 0.25 秒平分最高与最低值";
                if (host.Faction=="plant" && host.Dmg>0) return "局部 E +1。在根系上命中时向两格内另一目标跳跃 35% 伤害";
                return "局部 E +1。每级威力 +10%，生命 +6%，攻速 +5%";
            }
            if (currentField)
            {
                switch(id)
                {
                    case "root_lock": return "生命 +35%，根系上抵消 10 点外来降稳，相邻友军常规受伤减少 10%，不叠加";
                    case "spore_link": return "邻居共生计数 +1，每秒回复 3。击杀后额外提供 1 点临时共生，持续 8 秒";
                    case "chlorophyll": return "每 5 秒为自身和邻居回复 8 生命、回退 8 点进程，净化脚下一层灰腐";
                    case "servo": return "射程 +1，伤害 +20%，弹丸命中半径从 0.36 格增至 0.48 格";
                }
            }
            switch (id)
            {
                case "photoskin": return "每秒回复 6，干净草坪 +2，每级共生再 +1。满血时转化为能量";
                case "blindspore": return "命中减速 45% 持续 3 秒，每层再减速 7.5%，失手率每层 12%，上限三层，死亡扩散";
                case "nerve": return "攻速 +80%，连击逐层加速，过载烧血加快";
                case "rootdrill": return "对继承者和灰腐形态伤害 +120%，可多挖一份样本";
                case "selfgear": return "伤害 +40%，击杀有 25% 概率复制基础零件，死亡留灰腐";
                case "quarantine": return "生命 +60%，两次防食脑、一次防翻转，进程减半";
                default: return Mod(id)?.Effect ?? "";
            }
        }
        public static int Stability(int g,int m) => Math.Max(0,100-(g==m ? 35*(g+m) : 10*Math.Max(g,m)+35*Math.Min(g,m)));
        public static int Hand(int g,int m) => Math.Sign(m-g);
        public static string HandName(int hand) => hand==2 ? "双手性" : hand<0 ? "左旋" : hand>0 ? "右旋" : "中性";
        public static string Topology(string structure) => Tier(structure)>0 ? Name(structure) : "1G1M";
        // At tier two the fourth socket can be crossed. Two cross-links also permit the deeply overloaded 2G2M layout.
        public static bool Fits(string structure,int g,int m)
        {
            if (g<0 || m<0) return false;
            switch (structure)
            {
                case "frame_g": return g<=2 && m<=1;
                case "frame_m": return m<=2 && g<=1;
                case "crown_g": return g+m<=4 && m<=2;
                case "crown_m": return g+m<=4 && g<=2;
                default: return string.IsNullOrEmpty(structure) && g<=1 && m<=1;
            }
        }
    }

    [Serializable]
    public sealed class Blueprint
    {
        public string card, structure;
        public List<string> parts = new List<string>();
        // Base order on an empty host. The field also accounts for neighbours,
        // suppression and slots already used by the player.
        public string OrderWarning()
        {
            int g=0,m=0;
            for(int i=0;i<parts.Count-1;i++)
            {
                if (Workshop.Side(parts[i])=="G") g++; else m++;
                int value=Workshop.Stability(g,m);
                if (value<=Workshop.Threshold)
                    return $"从空槽依次装配，第 {i+1} 件后基础稳定 {value}。若已过载，继续加装不能解除，需拆件恢复。";
            }
            return "";
        }

        public bool Valid()
        {
            var def=Workshop.Card(card);
            if (def==null || def.Kind=="spell" || parts==null || parts.Count>4) return false;
            int g=0, m=0;
            foreach (string id in parts)
            {
                if (Workshop.Mod(id)==null || parts.IndexOf(id)!=parts.LastIndexOf(id)) return false;
                if (Workshop.Side(id)=="G") g++; else m++;
            }
            return Workshop.Fits(structure,g,m);
        }
    }

    public sealed class Fabrication
    {
        public string Product;
        public double Remaining;
        public List<string> Paid = new List<string>();
    }

    public sealed partial class CanonicalUnit
    {
        public readonly List<string> Parts = new List<string>(4);
        public readonly List<Fabrication> Jobs = new List<Fabrication>(3);
        public string Structure;
        public bool PlateUsed, Overloaded, Fused, Advancing, FlipGuard, VirusGuard, Flipped, Mutinied;
        public int Genes, Machines, Lock, Streak, PlateRemaining;
        public bool SavedGuard;
        public double Exposure, Instability, NextPulse, NextNeutralize, LastCombo, RefugeUntil, DormantUntil, SymbiosisUntil;
        public int Hand => (Flipped ? -1 : 1)*Workshop.Hand(Genes,Machines);
        public bool IsGene => Def.Faction=="plant" || Parts.Contains(Workshop.GeneTag);
        public bool IsMetal => Def.Faction=="human" || Parts.Contains(Workshop.MetalTag);
        public int BaseStability => Workshop.Stability(Genes,Machines);
        public string Configuration => Workshop.Topology(Structure)+"  ·  "+Genes+"G "+Machines+"M  ·  "+Workshop.HandName(Hand);
    }
}
