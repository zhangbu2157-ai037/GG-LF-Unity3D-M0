using System;
using System.Collections.Generic;
using System.Linq;

namespace GeneGearSim.Canonical
{
    // Player-facing frontier descriptions. The immutable migration table is also used by v2 and the lab.
    public static class BattleManual
    {
        // Positive fractions are still alive. Keep short world labels readable, even below one.
        public static string HealthText(double value,bool compact=false)
        {
            if (value<=0) return "0";
            if (compact && value<1) return "不足1";
            if (value<.01) return "不足0.01";
            return value.ToString(compact ? "0" : "0.##",System.Globalization.CultureInfo.InvariantCulture);
        }

        public static IEnumerable<CardDef> Cards()
        {
            foreach(string protocol in ResearchLedger.Protocols)
            {
                foreach(var d in GameData.Cards.Values) if (d.Faction==protocol) yield return d;
                if (protocol=="plant") yield return Workshop.Card(Workshop.GeneShop);
                if (protocol=="human") yield return Workshop.Card(Workshop.MetalShop);
                if (protocol=="third") yield return Workshop.Card(Workshop.Mirror);
            }
        }

        // Both the in-game guide and the exported tables derive their descriptions
        // from the actual attachment rules, wave limits and mission-specific bans.
        public static string ProductUses(string key)
        {
            if (Workshop.IsTag(key)) return Workshop.Effect(key);
            var list=new List<string>();
            for(int size=1;size<=4;size++)
            for(int g=size;g>=0;g--)
            {
                int m=size-g;
                if (Workshop.Fits(key,g,m)) list.Add(g+"G"+m+"M · "+Workshop.Stability(g,m));
            }
            return string.Join("，",list);
        }

        public static IEnumerable<string> SiteRestrictions(Site site)
        {
            var excluded=Threat.All.Where(t=>!Enumerable.Range(1,site.Waves).Any(w=>
                Enumerable.Range(0,Threat.Axes.Length).Any(axis=>Threat.Allowed(site.Mission,w,t.Key,(Strain)axis)))).ToArray();
            if (excluded.Length>0)
                yield return "全程排除以下原型及所有变体 · "+string.Join("、",excluded.Select(t=>t.Name));
            // A ban is a mission-specific difference from the general wave table, not a guarantee of appearance.
            for(int i=0;i<Threat.Axes.Length;i++)
            {
                var groups=new SortedDictionary<string,List<string>>(StringComparer.Ordinal);
                foreach(var t in Threat.All)
                {
                    if (excluded.Contains(t)) continue;
                    var w=new List<int>();
                    for(int k=Threat.From[i];k<=site.Waves;k++)
                        if (!Threat.Allowed(site.Mission,k,t.Key,(Strain)i)) w.Add(k);
                    if (w.Count==0) continue;
                    var s=string.Join("、",w);
                    if (!groups.TryGetValue(s,out var names)) groups[s]=names=new List<string>();
                    names.Add(t.Name);
                }
                foreach(var pair in groups)
                    yield return "第 "+pair.Key+" 波 · "+Threat.Axes[i]+" · "+(pair.Value.Count==Threat.All.Length ? "全部" : string.Join("、",pair.Value));
            }
        }

        public static string Requires(CardDef d)
        {
            var names=new List<string>();
            foreach(var key in d.Requires)
                if (!(d.Condition=="obs_gravity" && key=="gravity_controller")) names.Add(Workshop.Name(key));
            if (d.Condition=="sym_core") names.Add(Workshop.Name("sym_core"));
            if (d.Condition=="obs_gravity") names.Add("引力控制器须通电");
            if (Workshop.IsShop(d.Id)) names.Add("研发图纸");
            return string.Join("、",names);
        }

        static string Value(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        public static string Stats(CardDef d)
        {
            if (d==null) return "";
            var stats=new List<string>();
            if (d.Hp>0) stats.Add("生命 "+Value(d.Hp));
            if (d.Footprint>1) stats.Add(Value(d.Footprint)+"×"+Value(d.Footprint));
            if (d.Unique || d.Ability=="obs_phase") stats.Add("限一座");
            if (d.EnergyPerSecond!=0) stats.Add("产能 "+(d.EnergyPerSecond>0 ? "+" : "")+Value(d.EnergyPerSecond)+"/秒");
            if (d.RootRadius>0) stats.Add("根系 "+Value(d.RootRadius)+" 格");
            if (d.Ability=="ark_shieldman") stats.Add("护盾 "+Value(d.Dmg));
            else if (d.Dmg>0 && d.Ability!="obs_freq" && d.Ability!="obs_space" && d.Ability!="obs_chrono")
                stats.Add("威力 "+Value(d.Dmg));
            if (d.Interval>0 && d.Ability!="obs_space") stats.Add("间隔 "+Value(d.Interval)+" 秒");
            if (d.Range>0) stats.Add((d.Ability=="ark_rad" || d.Ability=="ark_shieldman" || d.Ability=="obs_space" ? "半径 " : "射程 ")+Value(d.Range)+" 格");
            if (d.MoveSpeed>0) stats.Add("移速 "+Value(d.MoveSpeed)+" 格/秒");
            if (d.CorruptDeployE>0) stats.Add("E≥"+Value(d.CorruptDeployE)+" 可在灰腐部署");
            if (d.FixedCost) stats.Add("费用固定");
            if (d.FixedCooldown) stats.Add("冷却固定");
            return string.Join(" · ",stats);
        }

        public static string Activity(CanonicalSimulation s,CanonicalUnit u,bool image=false)
        {
            if (u.Ability=="obs_space" && (s.Modern || s.Lab!=null))
                return image ? "空间投影 · 不产生第二重力场" : "被动引力场 · 随质量衰减";
            if (s.Modern)
            {
                if (u.Ability=="obs_freq") return "降稳 5 点";
                if (u.Ability=="obs_chrono") return image ? "修复投影 "+(u.ObsHigh ? "100%" : "50%") :
                    "回溯 "+Value(u.Def.RewindTime>0 ? u.Def.RewindTime : 5)+" 秒";
                if (u.Ability=="obs_node") return "光束 "+Value(s.BeamPower(u,u.ObsScatter))+
                    (u.ObsScatter ? "" : "，另一端散射时 "+Value(s.BeamPower(u,true)))+
                    " / "+Value(CanonicalSimulation.BeamInterval)+" 秒";
                if (u.Ability=="obs_gravity") return "奇点每秒伤害 10% 最大生命";
            }
            if (u.Ability=="ark_shieldman") return (image ? "修复投影 " : "每次授盾 ")+Value(s.ActionStrength(u,image));
            if (s.ActionInterval(u,image)<=0 || u.Damage<=0) return "";
            return "威力 "+Value(s.ActionStrength(u,image));
        }

        public static string HostileRule(CanonicalEnemy e)
        {
            if (!e.Gray) return "";
            string note=e.Def.Desc+"\n";
            switch(Workshop.Card(e.Origin)?.Ability)
            {
                case "sym_multi": return note+e.GrayCount+" 头分批射击，每隔 0.15 秒重新瞄准。";
                case "ark_shieldman": case "ark_guard": return note+"支援附近同伴，优先治疗剩余生命比例最低的敌人。";
                case "obs_chrono": return note+"优先治疗敌方同伴，也会压制友军 3 秒。";
                case "obs_freq": return note+"脉冲使友军额外降稳 5 点。";
                case "obs_ranger": return note+"标记持续 3 秒，友军受到的伤害增加 30%。";
                case "ark_rad": return note+"向四周释放敌对电磁波，波环亮度随叠加场强变化。";
                case "ark_arc": return note+"弧光会跳向邻近友军，优先攻击装有改造的单位。";
                case "sym_trap": return note+(e.GrayBloom ? "吞杀后回复目标最大生命的一半。" : "吞食附近友军。");
                case "sym_weaver": return note+"同时攻击并压制范围内的友军。";
                case "obs_space": case "obs_gravity": return note+"范围内的友军受到伤害、压制与降稳。";
                case "ark_sniper": return note+"保留狙击等级，主弹可被沿途友军拦截。";
                case "ark_infantry": case "sym_shooter": case "sym_reclaim": case "obs_phase":
                    return note+"向前方友军发射弹丸，其他单位可拦截。";
                case "obs_node": return note+"向友军发射敌对光束。";
                default: return note+"向附近友军喷吐酸液。";
            }
        }

        public static string Description(CardDef d,CanonicalSimulation battle=null)
        {
            var stats=Stats(d);
            var rule=Rule(d,battle?.FirstField==true,battle==null || battle.CurrentField);
            return stats.Length==0 ? rule : stats+"\n"+rule;
        }

        public static string Passive(string faction)
        {
            switch(faction)
            {
                case "plant": return "能量孢收益增加 35%。在干净格上每秒回复 3 生命，直射、齐射、吞食和辐射增伤 20%。共生单位须部署在根系，相邻共生单位、共生标签与孢子共生体提高共生等级 N。";
                case "human": return "每座通电的电能增幅器提供 1 级 E。敌人被阻挡时弹丸增伤 35%，击杀一名敌人获得 6 能量。";
                case "third": return "静默是基础状态。引力区提供空间态，电磁震荡提供散射态。其他节点附近及光束路径提供高能态。三种激活态可叠加。";
                case "chaos": return "三系共享被动效果与能源，可跨协议嫁接。两种以上大型混沌装置共存时，每座每秒损失 100 生命。";
                default: return "";
            }
        }

        public static string Drawback(string key) => key=="selfgear" ? "未融合时死亡在脚下留下灰腐" : Workshop.Mod(key)?.Drawback ?? "";
        public static string Inherit(string key) => key=="blindspore" ? "直接攻击使命中者的攻击间隔延长 20%，持续 2 秒" :
            key=="nerve" ? "攻击间隔减少 35%，最短 0.4 秒" : Workshop.Mod(key)?.Inherit ?? "";

        public static string Rule(CardDef d,bool firstField=false,bool currentField=true)
        {
            if (d==null) return "";
            switch(d.Id)
            {
                case "sym_amp": return "每座使扣除基础消耗后的正收益乘 1.1，负收益乘 0.9。门与镜面的负载另计。";
                case "sym_converter": return "其他可减免卡牌的费用与冷却各乘 0.9，多座连乘。";
                case "sym_core": return "建成后在战术栏开放光能打击。";
                case "sym_rooter": return "延伸根系，覆盖半径 2 格的藤蔓区。地面敌人在藤蔓中减速，友军获得恢复。";
                case "solar_strike": return "打击 3×3 区域，首次基础威力 100。连发每次增加 100，费用翻倍。超过 15 秒重置。"+
                    (currentField && !firstField ? "对敌方灰腐形态基础威力翻倍，普通敌人站在灰腐格上不受此加成。" : "");
                case "purge_spore": return "清理 3×3 内的灰腐和敌方工坊，治疗友军 50 生命，未融合进程回退 25。探索中净化每格可收集 1 份素材。";
                case "sprout": return "逐发射出芽孢弹。每级 N 增加 100 生命、5 伤害和 10% 基础攻速，上限 5 级。向相邻单位提供最多 4 点稳定性。";
                case "devourer": return "N 为 0 时潜伏，只吞入格目标。N 为 1 至 7 时半径 1.5 格，每级缩短 4 秒间隔。满 8 级时每秒攻击，半径 2.5，击杀回复对方最大生命的一半。吞杀继承者可回收基础件。";
                case "wood_wall": return "不攻击。10 秒未受伤后每秒恢复 100 生命。在根系上为相邻单位提供 8 点稳定性。";
                case "weaver": return "与 8 格内同排、同列或斜线上的编织者、根系延申者连线。藤网延缓 40% 灰腐进程。最近的编织者每击造成 30+5N 伤害，按实际扣血的 50%+5%N 积蓄生命源泉，优先治疗网上生命比例最低的友军。上限为本网编织者的最高生命上限。N 达 8 时铺至 7×7 并阻断跨藤网扩散。";
                case "multi_shooter": return "N 从 0 升至 8 时依次有 2、3、3、4、4、5、5、6、7 个头。头部独立瞄准，每隔 0.15 秒发射。射界从前方 3 行扩至满级 5 行。双锁融合后，每颗头长出齿环和成对的浅色叶片。命中扩散腐蚀，击杀净化目标周围。";
                case "spore_reclaimer": return "每 4 秒处理半径 2.5 格内的残骸或灰腐。击中继承者可额外造成 30 伤害。探索中回收干净残骸、基础件和素材，取样时有机会多得一份。";
                case Workshop.GeneShop: return "消耗同谱系基础件和能量制备结构或共生标签。干净草坪为标准速度，根系加速 25%，灰腐减半。每座建筑独立排队。";
                case "ark_oil": return "解锁电能加速器、动员步兵和火炮打击。";
                case "ark_accel": return "每座使可缩减的卡牌冷却乘 0.8。";
                case "ark_amp": return "通电后提高可强化单位的 E 等级。";
                case "ark_guard": return "全队获得 1000 护盾，连续 4 秒未受盾伤后每秒恢复 100。全队过载扣血减半。";
                case "ark_barrage": return "对 3×3 内敌人造成 1000 伤害，摧毁临时工坊并清除灰腐，封锁扩散 15 秒。";
                case "ark_heal": return "使 3×3 内友军恢复最大生命的 60%。探索中提供 8 秒保护，减缓进程并暂缓过载脆弱，过载状态保留。";
                case "ark_infantry": return "每级 E 增加 150 生命、10 伤害和 25% 基础攻速。移动和重部署保留装配。过载时不能召回。";
                case "ark_wall": return "在场时净化并保护脚下地块。E 提高净化半径，相邻范围暂停环境同化，附近电子类敌人受到的降稳效果提高 50%。";
                case "ark_sniper": return "同排直射。E 为 1、2、3 及以上时分别额外穿透 1、3、整排目标。斜角防线中稳定性 +10。"+
                    (firstField ? "窄锥每 3 格最多偏 1 行。" : "中性每前进 3 格可偏 1 行。左旋向上、右旋向下放宽到每 2 格偏 1 行，另一侧每 6 格偏 1 行。");
                case "ark_rad": return "辐射圈以每秒 2 格扩张。每圈对同一敌人只命中一次并降稳 5。E 每级增加 200 生命、20 伤害和 0.5 格半径，攻速乘 1.05，达到 2 后定时净化。波面干涉只改变亮度。";
                case "ark_shieldman": return "为范围内友军叠加护盾，每座最多贡献每次护盾量的 10 倍。E 为 1 至 4 时分别分担 30%、50%、80%、100% 伤害。每名受保护者可挡一次持续病毒接触。";
                case "arc_scatterer": return "前方 3 行锁定首个目标，随后向半径 1.5 格内跳跃。每一跳均优先带改造的敌人。基础最多 3 个目标，E 达到 2 增至 4 个，达到 4 后强化跳跃伤害。";
                case Workshop.MetalShop: return "制备机械结构或方舟标签。每级 E 提速 10%，最多 50%。断电时暂停，恢复供电后继续。";
                case "space_accumulator": return "周围 2 格内出现引力扰动时增加 50%。门网按当前可用电量分级供电。";
                case "protocol_tower": return "通电后与 8 格内节点形成直线光束。两端最高共生等级每级增加 0.25 格，"+
                    (firstField ? "首次在 0.30 秒，之后每 0.25 秒结算。虚线弧连接同号双向门。" : "每 0.25 秒结算。虚线弧连接同号门，双向一对，单向可多进一出。")+
                    "距离不限，每扇另耗能 2/秒。"+
                    "选中后在右栏设置门号，空间态可转向。"+
                    (currentField && !firstField ? "点增开，选空边和类型后点门号。选中边线门可改号、转向或删除。多门节点失去空间态时只通右边。" : "")+
                    "散射强化光束并加快调度，高能使友军穿门加速、敌军穿门降稳。";
                case "curvature_amp": return "选中后在右侧拖动滑杆，或在空间调度页调节每秒 0 至 16 能耗。每点缩短 5% 可减免冷却，未用额度每 4 点提供一扇门容量。周围 2 格内的其他耗能建筑耗能减半，满功率产生引力。曲率减冷却总计最多 80%。";
                case "gravity_controller": return "吸引敌人并引导灰腐扩散。基础半径 2 格，E 可再扩大 2 格。中心半径 1.5 格内每秒造成最大生命 10% 伤害。镜面在奇点转折 90°，斜面按 45° 投影。";
                case "emp_beacon": return "造成 100 伤害，清理灰腐，打断普通敌人的食脑与附着，眩晕 5 秒。范围随曲率扩大。提供 10 秒散射场，保护过载单位 5 秒。";
                case "gravity_lens": return "临时奇点持续 10 秒，牵引和减速周围 2 格内的敌人，每 0.5 秒造成敌人最大生命 10% 伤害，能弯折镜面。";
                case "observer": return "攻击标记使后续伤害提高 30%，显示目标手性。探索中可查看灰腐形态或病毒接触宿主的灰腐进程。空间覆盖 3 行，散射攻速翻倍，高能同时锁定最多 3 个目标，且标记目标穿门额外降稳 5。";
                case "gravity_well": return "每击降低 5 稳定性，不造成直接伤害。降至 30 或以下眩晕 1 秒。空间覆盖 3 行，散射攻速翻倍，高能同时降稳最多 3 个目标。";
                case "chrono_anchor": return "回溯敌人位置或复活友军。暂缓过载脆弱 5 秒，保留灰腐进程。空间覆盖 3 行，散射间隔减半，高能最多回溯 3 个目标或满血复活。";
                case "overclock": return "引力聚行，供电充裕时保护穿镜手性。空间覆盖 5 行并虚化相邻友军，散射强化引力，高能降稳并减弱外推。可消耗 12 能量翻转附近友军手性。";
                case "phase_anchor": return "选中后在右栏选择格边，双面镜与投影立即转向。基础每 6 秒虚化 2 秒，仍能阻挡，退出时爆发 40 伤害。空间虚化延长至 3 秒并扩宽镜面，散射周期缩至 4 秒并加速投影恢复，高能增加纵深并提高爆发至 80。";
                case Workshop.Mirror: return "在目标格指定边放置持久镜面。每格一片，重复放置可改方向。碎片和相位锚共用镜像空间，投影不会递归复制。";
                case "chaos_infinite_energy": return "能量锁定为 100 万，显示每秒产能 20，可减免费用的卡牌消耗归零。";
                case "chaos_singularity_device": return "敌人承受伤害增加 50%，可减速目标移速减半。开放奇点激活。";
                case "chaos_curvature_collector": return "护盾效果翻倍，单次承受的生命伤害最多为当前生命的一半，最低可受 1 点。开放电磁激活。";
                case "chaos_singularity_activation": return "使 5×5 范围内的友方同时获得空间、散射与高能状态，持续 30 秒。";
                case "chaos_emp_activation": return "为 5×5 范围内的友方提供 3000 护盾，强化等级 E 翻倍，持续 30 秒。";
                default: return d.Desc;
            }
        }

        public static string Prototype(string key, bool earlierField=false)
        {
            switch(key)
            {
                case "crawler": return "普通步行者。深入阵地后可产生生命较低的子体，子体不会再次繁殖。";
                case "biter": return "宿主生命低于 10% 时锁定，有改造时阈值增至 14.4%。吞食需 2.2 秒，可被治疗、控制或隔离装甲打断。"+
                    (earlierField ? "" : "探索中踏过灰腐残骸时可取走基础件，先净化可阻止继承。");
                case "gearhost": return "自装机械件，普通形态可携带两段继承。食脑耗时 2.8 秒，基础锁定阈值 12.4%。";
                case "blightlord": return "周期性在附近播种灰腐，在灰腐地块回血并加速。";
                case "wallbreaker": return "对最大生命至少 350 的前排造成 2.2 倍伤害。每 8.5 秒尝试锁定同行 6 格内强化等级最高者，1.8 秒后处刑。";
                case "silencer": return "干扰周围稳定性。免疫标记与常规控制，周期冲击同行目标。降稳达到阈值仍能中断它。";
                case "acid_spitter":
                    return "3 格内优先攻击建筑。酸液受引力偏转，命中格留下酸池。打空后边装填边前进。" +
                        (earlierField ? "" : $"再次命中同一目标前，若生命与护盾之和连续 {CanonicalEnemy.AcidPatience} 次未创新低，边射边推进。") +
                        "遇阻改用近战。";
                case "mod_forger": return "每 6 秒从附近残骸锻造或改造身边普通敌人。锻造零件不作为继承掉落。";
                case "parasite": return "附着无盾宿主，压制并吸取生命。远离、虚化、净化或降稳可以解除附着。";
                case "fission": return "死亡后产生两个朊粒幂虫子体。子体继承母体手性。";
                case "mimic": return "复制附近友方单位的攻击。通常选择伤害最高的对象。";
                case "commander": return "每 2 秒强化附近同手性或中性敌人，近战与远攻威力、频率提升 25%，持续 2.5 秒。增益取最高值。";
                case "capacitor": return "普通型靠近友军后蓄压 1 秒，对相邻区域造成 3 倍威力的伤害。读秒期间击杀可阻止爆炸。";
                case "mender": return "每 2 秒为附近同手性或中性敌军回复 32 生命，不能治疗自身。";
                case "shade": return "潜行越过前线，近身背刺。受击短暂显形，标记和藤蔓可限制绕后。";
                case "wing": return "越过普通前排并俯冲，转至核心侧两列与防守单位交战。";
                default: return "";
            }
        }
    }
}
