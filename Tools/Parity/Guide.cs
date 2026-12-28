using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Globalization;
using GeneGearSim;
using GeneGearSim.Canonical;

// Read the same typed definitions and unit explanations as the game. No Unity or save files required.
static class Guide
{
    static readonly StringBuilder text=new StringBuilder();
    static void Line(string s="") => text.Append(s).Append('\n');
    static string Cell(object v)
    {
        if (v==null) return "—";
        string s=v is double d ? d.ToString("0.####") : v.ToString();
        return string.IsNullOrEmpty(s) ? "—" : s.Replace("|","\\|").Replace("\n","<br>");
    }
    static void Row(params object[] cells) => Line("| "+string.Join(" | ",cells.Select(Cell))+" |");
    static void Header(params string[] titles)
    {
        Line();
        Row(titles);
        Row(Enumerable.Repeat("---",titles.Length).ToArray());
    }
    static void Section(string title) { Line(); Line("## "+title); }
    static void Require(bool ok,string field) { if (!ok) throw new InvalidDataException("Missing or inconsistent rule: "+field); }
    static void Cards()
    {
        var cards=BattleManual.Cards().OrderBy(d=>Array.IndexOf(ResearchLedger.Protocols,d.Faction))
                 .ThenBy(d=>Array.IndexOf(GameData.Faction(d.Faction).Cards,d.Id)<0 ? 100 : Array.IndexOf(GameData.Faction(d.Faction).Cards,d.Id)).ToArray();
        var tech=Discovery.All.Select(x=>x.Key).ToArray();
        Require(cards.Length==GameData.Cards.Count+3 && cards.Select(c=>c.Id).Distinct().Count()==cards.Length,"card collection");
        Line("# 3D 本体战地手册");
        Line();
        Line("本手册与游戏内「研发实验室 → 作战图鉴」及战场「装配 → 作战图鉴」共用说明。"+cards.Length+" 张卡牌，"+Workshop.Basic.Length+" 件基础改造，"+Workshop.Products.Length+" 种制备物，"+
            Discovery.All.Length+" 项研发，"+Site.All.Length+" 个探索节点，"+Threat.All.Length+" 种敌人及 "+Threat.All.Sum(t=>t.Variants.Length)+" 个变体。");
        Line();
        Line("按新规则开局。卡表列出基础值，受地形、等级、供电和装配影响后的数值见战场详情。混沌表只列三系之外的专属卡。前置不满足时，战场卡栏会隐藏相关卡牌。");
        Line();
        Line("由 [Guide.ps1](../Tools/Parity/Guide.ps1) 生成。修改规则后运行该脚本，使用 `-Check` 只核对内容。规则标识为 `"+CampaignRun.FrontierRules+"`。旧档和独立空间实验室沿用各自的规则。");
        foreach(string protocol in ResearchLedger.Protocols)
        {
            Section(GameData.Faction(protocol).Name);
            Line();
            Line(BattleManual.Passive(protocol));
            var s=CampaignRun.Start(protocol,true,42,new Deployment {research=tech}).Sim;
            var pool=cards.Where(d=>d.Faction==protocol || protocol=="chaos").Select(d=>d.Id).ToHashSet();
            Require(pool.SetEquals(s.Cards.Select(slot=>slot.DefId)),protocol+" actual card pool");
            Header("卡牌","能量","冷却（秒）","前置","基础参数","作用");
            foreach(var d in cards.Where(d=>d.Faction==protocol))
            {
                Require(Workshop.Card(d.Id)==d && !string.IsNullOrEmpty(BattleManual.Rule(d)) && BattleManual.Rule(d)!=d.Desc && d.Requires.All(pool.Contains),d.Id);
                Row(d.Name+" `"+d.Id+"`",d.Cost,d.Cooldown,BattleManual.Requires(d),BattleManual.Stats(d),BattleManual.Rule(d));
            }
        }
    }
    static void Lab()
    {
        Section("基础件和继承");
        Line();
        Line("每继承一件基础件，敌人最大生命乘 1.18 后取整，回复新上限的 18%，伤害乘 1.12，速度乘 1.045，再应用下表专属效果。由敌人锻造的件不会计为继承掉落。");
        Header("谱系","基础件","来源","效果","代价","敌人继承");
        foreach(var key in Workshop.Basic)
        {
            var m=Workshop.Mod(key);
            Require(m!=null && !string.IsNullOrEmpty(BattleManual.Inherit(key)) && !string.IsNullOrEmpty(BattleManual.Drawback(key)),key);
            Row(m.Slot,m.Name+" `"+key+"`",GameData.Mod(key)!=null ? "初始" : "研发",Workshop.Effect(key),BattleManual.Drawback(key),BattleManual.Inherit(key));
        }
        Section("结构、标签和稳定性");
        Header("制备物","建筑","同谱系基础件","能量","基准秒数","可用配装与基础稳定性");
        foreach(var key in Workshop.Products)
        {
            bool gene=Workshop.Side(key)=="G";
            Row(Workshop.Name(key),Workshop.Name(gene ? Workshop.GeneShop : Workshop.MetalShop),
                Workshop.Ingredients(key),Workshop.Energy(key),Workshop.Seconds(key),BattleManual.ProductUses(key));
        }
        Line();
        Line("初始结构为 1G1M。只装一件时基础稳定性 90，两件全装为 "+Workshop.Stability(1,1)+"。计入邻居和降稳等因素后，稳定性降至 "+Workshop.Threshold+" 或以下会触发过载。");
        Section("研发清单");
        Header("项目","模拟数据","灰腐素材","研究前置","解锁内容");
        var l=new ResearchLedger {data=1000,matter=1000};
        foreach(var t in Discovery.All)
        {
            Require(l.Learn(t.Key),t.Key);
            Row(t.Title,t.Data,t.Matter,Array.Find(Discovery.All,x=>x.Key==t.Requires)?.Title,t.Detail);
        }
    }
    static void Sites()
    {
        Section("探索路线");
        Line();
        Line("第三列为需要先完成的节点，深层齿心还需要至少一种抗体。限制列表示在通用最早波次之外，该关额外排除的组合。每只敌人至多带一个变体维度。");
        Header("地点","路线","前置","波数","初始压力","素材上限（常规 / 接种通关）","关卡提示","额外禁配");
        foreach(var site in Site.All)
            Row(site.Name,site.Branch ? "支线" : "主线",site.Parent<0 ? "" : Site.All[site.Parent].Name,
                site.Waves,site.Blight,site.Cap+" / "+site.Capacity(1),site.Objective,string.Join("<br>",BattleManual.SiteRestrictions(site)));
    }
    static void Threats()
    {
        Section("敌人原型与变体");
        Line();
        Line("普通六波以基础敌人为主。探索按关卡限制安排出场，无尽从第 11 波引入变体。最早波次表示允许出现的波次，不保证遇到。数字来自混沌无尽开局的逐个生成结果，未叠加后续波次成长、探索压力、临时光环与交战修正。");
        Line();
        Line("每行依次给出单体生命、每秒移动格数、攻击威力、攻击间隔秒数和漏防扣除的核心值。常规攻击以外的效果见强化与代价两列。");
        foreach(var threat in Threat.All)
        {
            Line(); Line("### "+threat.Name+" · "+Threat.Types[(int)threat.Species]+" · "+threat.Role);
            Line();
            var role=BattleManual.Prototype(threat.Key);
            Require(role.Length>0 && threat.Variants.Length+1==Threat.Axes.Length,threat.Key);
            Line("`"+threat.Key+"`　"+role);
            Header("变体","最早波次","生命 / 移速 / 威力 / 间隔 / 漏防","强化","代价","应对");
            for(int i=0;i<Threat.Axes.Length;i++)
            {
                var mode=(Strain)i;
                var v=threat.At(mode);
                var sim=CampaignRun.Start("chaos",true,42,new Deployment()).Sim;
                var e=sim.SpawnVariant(threat.Key,mode,2,5);
                Require(e!=null && e.Profile==threat && e.Variant==mode && e.Hp>0 && (i==0 ||
                    !string.IsNullOrEmpty(v?.Benefit) && !string.IsNullOrEmpty(v?.Cost) && !string.IsNullOrEmpty(v?.Counter)),threat.Key+" "+mode);
                var stats=new object[]{e.Hp,e.Speed,e.Damage,e.Interval,e.CoreDmg};
                Row(Threat.Axes[i],Threat.From[i],string.Join(" / ",stats.Select(Cell)),v?.Benefit,v?.Cost,v?.Counter);
            }
        }
    }
    static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Cards(); Lab(); Sites(); Threats();
        string expected=text.ToString();
        if (args[1]=="check")
        {
            if (!File.Exists(args[0]) || File.ReadAllText(args[0]).Replace("\r\n","\n")!=expected)
            {
                Console.Error.WriteLine("Out of date: "+args[0]); return 1;
            }
            Console.WriteLine("Verified "+args[0]);
        }
        else
        {
            File.WriteAllText(args[0],expected,new UTF8Encoding(false));
            Console.WriteLine("Generated "+args[0]);
        }
        return 0;
    }
}
