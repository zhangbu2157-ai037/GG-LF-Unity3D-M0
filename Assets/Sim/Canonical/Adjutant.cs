using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GeneGearSim.Canonical
{
    // Everything here reads snapshots or the current board. None of these operations issues commands.
    public static class Adjutant
    {
        public static string Lawn(int slot) => "LF-"+slot.ToString("00",CultureInfo.InvariantCulture);
        public static string Name(ResearchLedger ledger,int slot) => string.IsNullOrEmpty(ledger?.callSign)
            ? "守备者"+slot.ToString("00",CultureInfo.InvariantCulture) : ledger.callSign;

        public static bool AcceptName(string input,out string clean)
        {
            clean="";
            if (string.IsNullOrWhiteSpace(input)) return false;
            string s;
            try { s=input.Trim().Normalize(NormalizationForm.FormKC); }
            catch(ArgumentException) { return false; }
            if (s.Length>8) return false;
            foreach(char c in s) if (!char.IsLetterOrDigit(c)) return false;
            clean=s;
            return true;
        }

        public static string Journal(ResearchLedger ledger,int slot)
        {
            int failures=0,nodes=0,residue=0;
            foreach(var s in ledger.sites)
            {
                failures+=s.failures; nodes+=s.infections; residue+=s.residue;
            }
            string opening=Name(ledger,slot)+"，";
            if (residue>=50) return opening+"多个区域留下灰腐。档案还在，已记录 "+nodes+" 次侵染。";
            if (ledger.SpreadCountdown>0) return opening+"灰腐正在向相邻节点蔓延。前台累计 "+ledger.SpreadCountdown+" 秒后结算传播。";
            if (failures>0) return opening+"我记得此前的 "+failures+" 次失守。"+ledger.memory;
            if (!string.IsNullOrEmpty(ledger.memory)) return opening+ledger.memory;
            return opening+"守备记录只保存在这台设备上。我会记录发生过的事。";
        }

        public static string Front(CanonicalSimulation s)
        {
            if (s==null || !s.Modern || s.Phase!=SimPhase.Wave && s.Phase!=SimPhase.Prep) return "";
            CanonicalEnemy active=null;
            foreach(var e in s.Enemies)
            {
                if (!e.Alive || e.EatLeft<=0 || e.EatTarget==null || !e.EatTarget.Alive) continue;
                if (s.FieldRevision>=4 && s.EatCancelled(e)) continue;
                if (active==null || e.EatLeft<active.EatLeft) active=e;
            }
            if (active!=null)
            {
                var u=active.EatTarget;
                string risk=s.FieldRevision>=4 ? BiteRisk(active,u) :
                    u.Fused || !u.Parts.Exists(Workshop.BasicPart) ? "" : "，可能继承零件";
                string timer=s.FieldRevision>=4 && active.StunTimer>0 ? "吞食暂停，剩余" : "距吞食 ";
                return $"第 {u.Row+1} 行的{u.Def.Name}被锁定，{timer}{active.EatLeft:0.0} 秒"+risk;
            }
            if (s.PrionTimer<=1.5 && s.ForecastSpread(out int r,out int c))
            {
                string when=s.PrionTimer<.1 ? "即将" : $"约 {s.PrionTimer:0.0} 秒后";
                return $"若地形与敌情不变，灰腐{when}蔓延至 {r+1} 行 {c+1} 列";
            }
            foreach(var unit in s.Units)
            {
                if (!unit.Overloaded || !unit.Alive) continue;
                double left=s.OverloadBurnSeconds(unit);
                if (left>0 && left<=3)
                    return $"第 {unit.Row+1} 行的{unit.Def.Name}已过载，仅计烧灼约 {left:0.0} 秒后降至 10% 生命";
            }
            if (!s.Outside) return Opening(s);
            foreach(var u in s.Units)
                if (u.Alive && !u.Fused && u.Hand!=0 && u.Exposure>=80 && s.Plan.Immunity(u.CardId,u.Hand)==0)
                    return $"第 {u.Row+1} 行的{u.Def.Name}灰腐进程 {u.Exposure:0}%，未匹配抗体，满值将失控";
            foreach(var body in s.Corpses)
                if (s.ExposedParts(body))
                    return $"{body.Row+1} 行 {body.Col+1} 列有灰腐残骸。先净化，再回收，防止噬脑病毒继承零件。";
            return "";
        }

        // Do not draw the random parts or spend protection when reading the warning.
        static string BiteRisk(CanonicalEnemy enemy,CanonicalUnit host)
        {
            if (host.RewindCharm && !host.RewindCharmSpent) return "，回溯护符可挡下本次吞食";
            if (CanonicalSimulation.PlateStopsBite(enemy,host)) return "，隔离装甲可挡下本次吞食";
            string plate=host.Shield>0 ? "，本次可穿透隔离装甲" : "";
            if (host.Fused) return plate+"，融合件不可继承";
            int room=enemy.ForgeCapacity-enemy.Inherited.Count;
            int eligible=0;
            foreach(string item in host.Parts)
                if (CanonicalSimulation.CanInheritPart(enemy,item)) eligible++;
            if (room<=0 || eligible==0) return plate;
            return plate+"，可能继承 "+Math.Min(room,eligible)+" 件基础件";
        }

        static string Opening(CanonicalSimulation s)
        {
            if (s.Endless || s.ActiveWaveId>2) return "";
            if (s.Phase==SimPhase.Prep && s.ActiveWaveId==1)
            {
                if (s.FactionId=="plant")
                {
                    if (s.UnitCount("sym_amp")==0) return "先在后排安放光合增幅器，铺出根系。";
                    if (s.UnitCount("sprout")==0) return "打开常规栏，在根系上部署芽孢射手。靠近其他共生单位可提高共生等级。";
                }
                if (s.FactionId=="human")
                {
                    if (s.UnitCount("ark_oil")==0) return "先建石油矿井，解锁动员步兵和火炮打击。";
                    if (s.UnitCount("ark_infantry")==0) return "打开常规栏，部署动员步兵。拖框选中后可点地移动。";
                }
                if (s.FactionId=="third")
                {
                    if (s.UnitCount("space_accumulator")==0) return "先建空间蓄能器，解锁观测节点和电磁震荡。";
                    if (s.UnitCount("protocol_tower")==0) return "在后排建观测节点，随后打开常规栏部署标记观察者。";
                    if (s.UnitCount("observer")==0) return "在节点附近部署标记观察者。开波后可用战术栏的电磁震荡控制敌群。";
                }
                if (s.FactionId=="chaos" && s.Units.Count==0) return "三系共享能源。选择一种产能建筑起步，再搭配其他协议的攻击和支援单位。";
            }
            if (s.FactionId=="third" && s.Phase==SimPhase.Wave && s.Enemies.Count>0 &&
                s.GetCardAvailability("emp_beacon").Available)
                return "战术 → 电磁震荡。覆盖入场的敌群可晕眩普通敌人，范围内的标记观察者攻速翻倍。";
            return "";
        }

        public static string PressurePoint(IReadOnlyList<WaveReport> reports)
        {
            for(int i=2;i<reports.Count;i++)
            {
                var a=reports[i-2]; var b=reports[i-1]; var c=reports[i];
                if (a.Wave+1!=b.Wave || b.Wave+1!=c.Wave || !(a.EndEnergy>b.EndEnergy && b.EndEnergy>c.EndEnergy) ||
                    c.Breaches.Count==0) continue;
                return $"第 {a.Wave}–{c.Wave} 波余能连续下降（{a.EndEnergy:0}、{b.EndEnergy:0}、{c.EndEnergy:0}），末波漏防 {c.Breaches.Count} 次。";
            }
            return "";
        }

        public static string Debrief(IReadOnlyList<WaveReport> reports,bool endless)
        {
            if (reports==null || reports.Count==0) return "";
            int wave=0,lane=0,first=0;
            double burn=0,loss=0;
            foreach(var w in reports)
            {
                if (w.Field!=null)
                {
                    burn+=w.Field.Burn;
                    if (first==0 && w.Field.Betrayals>0) first=w.Wave;
                }
                double sum=0,top=0; int route=0;
                var damages=new Dictionary<int,double>();
                foreach(var b in w.Breaches)
                {
                    sum+=b.CoreLoss;
                    damages.TryGetValue(b.Lane,out var value);
                    value+=b.CoreLoss; damages[b.Lane]=value;
                    if (value>top) { top=value; route=b.Lane; }
                }
                if (sum>loss) { loss=sum; lane=route; wave=w.Wave; }
            }
            string note=wave==0 ? "无漏防" : $"第 {wave} 波核心损失最多（{loss:0}），第 {lane} 行损失最大";
            if (first>0) note+=$"  ·  第 {first} 波出现叛变";
            if (burn>0) note+=$"  ·  过载损失 {burn:0.#} 生命";
            if (endless)
            {
                var trend=PressurePoint(reports);
                if (trend.Length>0) note+="\n"+trend;
            }
            if (reports[0].Wave>1) note="从第 "+reports[0].Wave+" 波起统计，"+note;
            return note;
        }
    }
}
