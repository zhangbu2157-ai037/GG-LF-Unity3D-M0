using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public enum Strain { Base, Scale, Armor, Extreme, Terrain, Mass, Chirality, Stability, Process, Space, Economy, Time }
    public enum Species { Bacterium, Virus, Bug, System, Network, Agent }

    public sealed class Variant
    {
        public readonly string Benefit, Cost, Counter;
        public Variant(string gain,string cost,string counter) { Benefit=gain; Cost=cost; Counter=counter; }
    }

#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class Threat
    {
        public readonly string Key, Name, Role;
        public readonly Species Species;
        public readonly EnemyDef Definition;
        public readonly Variant[] Variants;
        Threat(string id,string name,Species family,string role,EnemyDef def,params Variant[] variants)
        {
            Key=id; Name=name; Species=family; Role=role;
            Definition=def; Variants=variants;
        }
        static readonly Variant oldFuse=new Variant("旧规则下接近门塔也会原地蓄压","投影威力为本体的 25%","蓄压时集火");
        static readonly Variant oldSplit=new Variant("子体可从附近的门口裂出","投影按普通子体的 65% 威力攻击","改编号");
        static readonly Variant oldGrip=new Variant("质量提高，靠近宿主时不易被聚行","自身移速慢","远离宿主");
        public Variant At(Strain strain,CanonicalSimulation battle=null)
        {
            if (strain==Strain.Space && battle!=null && battle.FieldRevision<3)
            {
                if (Key=="capacitor") return oldFuse;
                if (Key=="fission") return oldSplit;
            }
            if (strain==Strain.Mass && Key=="parasite" && battle!=null && battle.FieldRevision<3) return oldGrip;
            return strain>0 && (int)strain<=Variants.Length ? Variants[(int)strain-1] : null;
        }
        public static readonly string[] Types={"生物细菌","生物病毒","计算机异常","系统病毒","网络病毒","失控智能体"};
        public static readonly string[] Axes={"原型","数值","防护","极端","地形","质量引力","手性","稳定性","进程","空间","经济","时间"};
        public static readonly int[] From={1,1,2,4,2,3,2,3,4,4,3,5};
        static EnemyDef New(string id,string name,string role,double hp,double speed,double damage,double interval,double loss) =>
            new EnemyDef {Id=id,Name=name,Short=name,Role=role,Hp=hp,Speed=speed,Dmg=damage,Interval=interval,
                Radius=hp>=400 ? 18 : 13,CoreDmg=loss,Elite=hp>=400,Desc=role};

        public static bool Allowed(Mission mission,int wave,string id,Strain kind)
        {
            if (Find(id)==null || (int)kind<0 || (int)kind>=From.Length || wave<From[(int)kind]) return false;
            if (mission==Mission.Survey && (kind==Strain.Process || id=="commander" || id=="wing")) return false;
            if (mission==Mission.Gates && kind==Strain.Space && (id=="wing" || id=="blightlord" || id=="gearhost")) return false;
            if (mission==Mission.Hunt && kind==Strain.Chirality && (id=="silencer" || id=="shade")) return false;
            if (mission==Mission.Stability && kind==Strain.Stability && id=="silencer" && wave<5) return false;
            if (mission==Mission.Farming && kind==Strain.Economy && id=="mender") return false;
            if (mission==Mission.Twins && kind==Strain.Space && wave<6) return false;
            if (mission==Mission.Cone && (kind==Strain.Extreme && (id=="wing" || id=="shade"))) return false;
            if (mission==Mission.Archive && wave==3 && kind==Strain.Economy) return false;
            return true;
        }

        public static readonly Threat[] All={
            new Threat("crawler","朊粒幂虫",Species.Bacterium,"成群繁殖",GameData.Enemy("crawler"),
                new Variant("群量翻倍","单体更脆","范围火力"),
                new Variant("抗单锁抗体","繁殖较慢","双锁压制"),
                new Variant("极速突破","生命极低","藤网减速"),
                new Variant("死亡留下额外灰腐","移速下降","净化粉末"),
                new Variant("增重抗聚行","繁殖减少","高能降稳"),
                new Variant("右旋污染","怕右旋抗体","对应单锁"),
                new Variant("干扰邻居稳定性","自身易过载","扎根安全区"),
                new Variant("加快环境同化","短寿命","叶绿脉冲"),
                new Variant("抗投影打击","本体脆弱","攻击本体"),
                new Variant("入侵时偷能量","攻击低","隔离墙"),
                new Variant("抗回溯","移速慢","空间聚行")),
            new Threat("biter","噬脑病毒",Species.Virus,"食脑继承",GameData.Enemy("biter"),
                new Variant("食脑额外回血","出手较慢","打断锁定"),
                new Variant("可穿透一次隔离防食脑","生命下降","强盾分摊"),
                new Variant("极攻突击","生命极低","先手击杀"),
                new Variant("接触感染格子","停留才生效","火炮封边"),
                new Variant("重质量抗聚行","速度下降","频域降稳"),
                new Variant("抗双锁伤害","怕对应单锁","单锁专精"),
                new Variant("接触降低宿主稳定性","自身稳定性低","护盾兵"),
                new Variant("病毒接触推进加速","伤害下降","电磁震荡"),
                new Variant("穿门后追击","穿门前速度慢","改门编号"),
                new Variant("偷取基础零件","伤害低","及时装配"),
                new Variant("抗回溯","攻击间隔增加","时域复活")),
            new Threat("gearhost","齿轮宿主",Species.System,"自体改造",GameData.Enemy("gearhost"),
                new Variant("增加自改造层数","制备时减速","根钻臂"),
                new Variant("降低降稳效果","移速下降","物理攻击"),
                new Variant("极高生命","攻击缓慢","持续火力"),
                new Variant("堵住经过的门边线","停留生效","改门编号"),
                new Variant("超重抗聚行","失去机动","远程射手"),
                new Variant("右旋护体","怕右旋抗体","手性翻转"),
                new Variant("自我稳定","攻击下降","电磁辐射兵"),
                new Variant("再生延寿","同化减慢","高伤害集火"),
                new Variant("抗投影打击","本体更脆","击杀本体"),
                new Variant("吸取能量","伤害下降","隔离保护"),
                new Variant("抗回溯","移速下降","引力牵制")),
            new Threat("blightlord","电磁腐根",Species.Network,"灰腐扩散",GameData.Enemy("blightlord"),
                new Variant("扩散半径与根须生命提高","移动更慢","净化粉末/根系对冲"),
                new Variant("抗净化，灰腐格被清后延迟复燃","本体更脆","火炮封锁"),
                new Variant("极速扩散但根须一触即断","攻击近乎为零","孢囊回收者"),
                new Variant("走过留下灰腐格并拆毁相邻根系","停留才扩散","藤网封边"),
                new Variant("根系锚定增重，抗引力聚行","扩散速度下降","频域降稳"),
                new Variant("右旋腐根，抗左旋抗体净化","怕右旋抗体","抗体匹配"),
                new Variant("根须网络降低邻近友军稳定性","自身稳定性低","稳定性光环"),
                new Variant("灰腐格环境同化进程加快","寿命缩短","叶绿脉冲回退"),
                new Variant("根须堵住一条门边线","只能堵固定边","改编号/换门"),
                new Variant("吸收光合产能转灰腐素材","不造成直接伤害","优先击杀"),
                new Variant("抗时域回溯，根须位置保留","移速下降","空间聚行")),
            new Threat("wallbreaker","处刑之刃",Species.Agent,"破壁处刑",GameData.Enemy("wallbreaker"),
                new Variant("对阻挡与建筑伤害提高","攻速下降","多层阻挡"),
                new Variant("抗标记增伤","血量下降","频域降稳"),
                new Variant("极攻破壁，一击重创前排","生命与移速大降","远程集火"),
                new Variant("斩断根系与镜面碎片边线","斩击后停顿","镜面碎片补位"),
                new Variant("超重抗聚行与外推","数量少、移速慢","降稳/输出"),
                new Variant("右旋处刑，抗左旋控制","怕右旋抗体","手性翻转"),
                new Variant("处刑命中大幅降目标稳定性","自身易过载","护盾挡接触"),
                new Variant("击杀加速周围灰腐进程","无击杀时无收益","保护脆皮"),
                new Variant("投影受击减半且本体至少保留 1 生命，穿门另扣守军 5 能量","投影威力仅为本体的 25%","攻击本体"),
                new Variant("斩毁建筑产能节点","对单位伤害下降","分散产能"),
                new Variant("抗回溯，处刑位置锁定","转身慢","限角绕后")),
            new Threat("silencer","静默异常",Species.Bug,"静默降稳",GameData.Enemy("silencer"),
                new Variant("静默场范围与降稳量提高","生命下降","标记定位"),
                new Variant("抗频域降稳","移速下降","物理输出"),
                new Variant("极端降稳，快速逼近过载阈值","几乎无伤害","拆改造退出"),
                new Variant("使脚下格冷却/充能停滞","停留才生效","重部署"),
                new Variant("质量增大，静默场不易被聚走","范围缩小","空间外推"),
                new Variant("无手性异常，抗体锁不住","怕双锁异化","双锁形态"),
                new Variant("自身稳定性高，持续降邻居","攻击低","隔离墙"),
                new Variant("静默区内灰腐进程加速","离开区域失效","净化回退"),
                new Variant("抗投影，投影降稳无效","本体更脆","杀本体"),
                new Variant("干扰产能建筑输出","不偷资源","分散建筑"),
                new Variant("抗回溯，静默场保留","移速慢","时域多目标")),
            new Threat("acid_spitter","酸蚀毒液",Species.Bacterium,"远程腐蚀",GameData.Enemy("acid_spitter"),
                new Variant("酸液伤害与腐蚀持续提高","射程缩短","隔离装甲"),
                new Variant("抗隔离装甲削减","血量下降","根钻臂"),
                new Variant("极攻酸爆，范围腐蚀","生命极低","先手击杀"),
                new Variant("酸液池改变地形并腐蚀根系","酸池持续短","净化粉末"),
                new Variant("液滴增重，抗引力偏转","攻速下降","空间聚行"),
                new Variant("左旋酸液，抗右旋抗体","怕左旋抗体","抗体匹配"),
                new Variant("腐蚀降低目标稳定性","直伤下降","护盾兵"),
                new Variant("酸蚀加速灰腐进程","寿命短","叶绿脉冲"),
                new Variant("酸液可穿过门边线溅射","投影伤害低","关门/改编号"),
                new Variant("腐蚀产能建筑减产","对单位威胁下降","修复/分散"),
                new Variant("抗回溯，酸池不回退","移速慢","时域复活")),
            new Threat("mod_forger","改造匠魂",Species.Agent,"残骸制备",GameData.Enemy("mod_forger"),
                new Variant("制备速度与可装改造层数提高","本体脆弱","优先击杀"),
                new Variant("抗标记，制备不被打断","移速慢","电磁震荡"),
                new Variant("极速制备结构改造","生命极低","远程集火"),
                new Variant("用残骸在格边线搭临时工坊","工坊可被摧毁","火炮打击"),
                new Variant("工坊增重抗聚行","制备范围缩小","引力外推"),
                new Variant("右旋匠魂，偏机械改造","怕右旋抗体","手性翻转"),
                new Variant("给敌军装少数谱系改造逼过载","自身稳定性低","降稳反制"),
                new Variant("回收残骸加速敌方灰腐化","无残骸时停工","孢囊回收"),
                new Variant("可给投影装临时改造","投影消失改造失效","杀投影"),
                new Variant("偷基础零件供敌方制备","攻击低","保护零件"),
                new Variant("抗回溯，工坊进度保留","转场慢","时域回溯本体")),
            new Threat("parasite","寄生腐藤",Species.Bacterium,"附着吸血",New("parasite","寄生腐藤","附着吸血",210,0.51,12,1.4,12),
                new Variant("附着吸血与缠绕时间提高","未附着时脆弱","净化粉末"),
                new Variant("抗孢子减速与净化","移速下降","火炮清场"),
                new Variant("极速附着，迅速锁住后排","生命极低","护盾挡接触"),
                new Variant("藤蔓跨格连地形并封根系","连线可被斩断","处刑/火炮"),
                new Variant("自身质量加 5，附着后再加宿主质量，更难受牵引脱落","自身移速慢","空间外推或电磁震荡"),
                new Variant("左旋寄生，抗右旋抗体","怕左旋抗体","抗体匹配"),
                new Variant("附着持续降宿主稳定性","脱落后衰弱","拆改造"),
                new Variant("附着加速宿主灰腐进程","吸血量下降","电磁震荡打断"),
                new Variant("可沿门边线寄生到另一端","穿门后短暂虚弱","关门"),
                new Variant("吸取宿主产能转素材","不直接偷能量","优先解除"),
                new Variant("抗回溯，附着不脱落","攻速下降","时域复活")),
            new Threat("fission","裂解胞球",Species.Bacterium,"死亡分裂",New("fission","裂解胞球","死亡分裂",220,0.4,12,1.3,12),
                new Variant("分裂数量与子体生命提高","母体移速慢","范围伤害"),
                new Variant("抗范围伤害，分裂更完整","单体伤害下降","单点集火"),
                new Variant("先分裂成两个子体，0.5 秒后各再分出一个","子体极脆","第一次分裂后用光能打击清场"),
                new Variant("裂解液留下灰腐格","母体停留才裂解","净化"),
                new Variant("母体增重抗聚行","分裂数量减少","频域降稳"),
                new Variant("左旋胞球，子体同手性","怕左旋抗体","抗体清场"),
                new Variant("分裂时降周围友军稳定性","母体稳定性低","稳定性光环"),
                new Variant("子体加速环境同化","子体寿命短","叶绿脉冲"),
                new Variant("子体可从门另一端裂出","子体的投影威力仅有 25%","改编号"),
                new Variant("子体偷小额能量","攻击低","范围清场"),
                new Variant("抗回溯，分裂不撤销","母体移速慢","时域多目标")),
            new Threat("mimic","拟态镜影",Species.Agent,"模仿火力",New("mimic","拟态镜影","模仿火力",430,0.36,18,1.5,18),
                new Variant("复制攻击倍率提高","复制冷却变长","换攻击类型"),
                new Variant("抗标记识别","血量下降","标记显示手性"),
                new Variant("极攻复制精英攻击","生命极低","先手击杀"),
                new Variant("拟态地形单位改变阻挡","拟态期间不能移动","破壁单位"),
                new Variant("复制重单位质量抗聚行","复制轻单位时更脆","引力聚行"),
                new Variant("复制目标手性并抗对应抗体","怕相反手性","镜像翻转"),
                new Variant("复制降稳攻击","自身稳定性低","护盾挡接触"),
                new Variant("复制灰腐进程推进","复制窗口短","净化回退"),
                new Variant("投影与本体可互换位置","互换冷却长","杀投影"),
                new Variant("复制产能单位偷能量","无产能目标时弱","分散产能"),
                new Variant("抗回溯，复制状态保留","移速慢","时域回溯")),
            new Threat("commander","指挥首脑",Species.Agent,"群体指挥",New("commander","指挥首脑","群体指挥",475,0.27,12,1.4,22),
                new Variant("增益范围与幅度提高","本体脆弱","优先击杀"),
                new Variant("抗标记与降稳","移速慢","频域多目标"),
                new Variant("极端增益，敌群攻速暴涨","生命极低","斩首"),
                new Variant("改变敌群路线，吸引同伴向指挥行集结 2 秒","受阻停留才生效","门网改道"),
                new Variant("首脑增重抗聚行","增益范围缩小","空间外推"),
                new Variant("双手性指挥，左右敌群都吃增益","怕双锁抗体","双锁形态"),
                new Variant("给敌群加稳定性","自身攻击低","静默异常对冲"),
                new Variant("指挥灰腐进程同步推进","无敌群时无用","清小怪"),
                new Variant("增益可穿门传递","门关则中断","关门/改编号"),
                new Variant("指挥偷能量效率提高","不直接攻击","优先击杀"),
                new Variant("抗回溯，增益不回退","转场慢","时域多目标")),
            new Threat("capacitor","高压核心",Species.System,"蓄压自爆",New("capacitor","高压核心","蓄压自爆",210,0.56,45,1.4,15),
                new Variant("爆炸伤害与半径提高","引爆延迟变长","远程击杀"),
                new Variant("抗减速与缠绕","血量下降","隔离墙"),
                new Variant("极速冲锋自爆","生命极低","藤网控制"),
                new Variant("爆炸破坏根系与门边线","爆炸后消失","镜面碎片补位"),
                new Variant("核心增重抗聚行","冲锋速度下降","引力外推"),
                new Variant("右旋核心，爆炸带右旋污染","怕右旋抗体","抗体净化"),
                new Variant("爆炸大幅降稳定性","未爆时威胁低","护盾挡爆"),
                new Variant("爆炸加速灰腐进程","引爆更慢","电磁震荡"),
                new Variant("正对有效入口时穿门，在出口立即自爆","投影接触与自爆均为本体的 25%，重合处只受本体伤害","关门或用其他单位拦截"),
                new Variant("爆炸毁产能建筑","对单位伤害下降","分散建筑"),
                new Variant("抗回溯，引爆倒计时保留","移速慢","时域回溯")),
            new Threat("mender","融腐之抚",Species.Agent,"灰腐治疗",New("mender","融腐之抚","灰腐治疗",290,0.32,10,1.5,16),
                new Variant("治疗量与范围提高","本体脆弱","优先击杀"),
                new Variant("抗标记增伤","移速慢","频域降稳"),
                new Variant("极速群疗","生命极低","集火斩首"),
                new Variant("加固脚下灰腐格并向相邻格扩散根须","受阻停留才治疗","净化粉末"),
                new Variant("增重抗聚行，治疗圈稳定","范围缩小","空间外推"),
                new Variant("双手性治疗，左右灰腐都治","怕双锁抗体","双锁形态"),
                new Variant("给敌军加稳定性防过载","攻击近乎为零","静默异常"),
                new Variant("治疗同时推进友军灰腐化","治疗量下降","净化回退"),
                new Variant("治疗可穿门传递","门关中断","关门"),
                new Variant("把灰腐素材转敌军能量","不偷玩家资源","优先击杀"),
                new Variant("抗回溯，治疗不撤销","转场慢","时域多目标")),
            new Threat("shade","隐形暗影",Species.Bug,"隐形背刺",New("shade","隐形暗影","隐形背刺",180,0.68,24,1.1,12),
                new Variant("隐形持续与背刺伤害提高","显形后脆弱","标记观察者"),
                new Variant("抗标记显形","移速下降","范围伤害"),
                new Variant("极速潜行直达后排","生命极低","藤网/护盾"),
                new Variant("潜行穿过根系与灰腐格不受阻","攻击即显形","净化显形"),
                new Variant("质量增大，潜行中抗聚行","隐形时间缩短","空间聚行"),
                new Variant("无手性暗影，抗体难锁","怕双锁异化","双锁形态"),
                new Variant("背刺大幅降目标稳定性","正面伤害低","护盾兵"),
                new Variant("潜行接触加速灰腐进程","接触即显形","电磁震荡"),
                new Variant("可穿门保持隐形","投影会暴露位置","关门/标记"),
                new Variant("偷能量后隐形撤退","攻击低","标记追踪"),
                new Variant("抗回溯，潜行位置保留","攻速下降","时域回溯")),
            new Threat("wing","飞行幻翼",Species.Network,"飞行绕防",New("wing","飞行幻翼","飞行绕防",138,0.81,16,1.3,10),
                new Variant("飞行速度与攻击提高","血量下降","标记/狙击"),
                new Variant("抗减速与缠绕","攻速下降","频域降稳"),
                new Variant("极速绕后突袭","生命极低","弧光链式"),
                new Variant("飞越根系、灰腐格与阻挡","不能停留占格","限角防空"),
                new Variant("翼载增重，抗引力下拉","飞行速度下降","空间外推"),
                new Variant("右旋幻翼，抗左旋控制","怕右旋抗体","手性翻转"),
                new Variant("俯冲降目标稳定性","自身稳定性低","护盾兵"),
                new Variant("播撒灰腐孢子加速进程","寿命短","净化粉末"),
                new Variant("可飞越门边线不触发传送","投影弱","标记追踪"),
                new Variant("偷能量后飞离","攻击低","狙击手"),
                new Variant("抗回溯，飞行轨迹保留","转弯半径大","时域多目标"))
        };
        static readonly Dictionary<string,Threat> byId=Index();
        static Dictionary<string,Threat> Index()
        {
            var index=new Dictionary<string,Threat>();
            foreach(var t in All) index.Add(t.Key,t);
            return index;
        }
        public static Threat Find(string id) => !string.IsNullOrEmpty(id) && byId.TryGetValue(id,out var t) ? t : null;
    }
}
