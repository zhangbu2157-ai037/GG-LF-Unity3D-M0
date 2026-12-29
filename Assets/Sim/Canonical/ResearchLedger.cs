using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public enum Mission { Survey, Hunt, Gates, Stability, Farming, Twins, Cone, Archive, Heart }
    public enum Extraction { Return, Clean, Cultivate, Retreat }
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class Site
    {
        public readonly string Name, Objective;
        public readonly Mission Mission;
        public readonly int Parent, Waves, Blight, Cap;
        public readonly bool Branch;
        Site(string name, Mission type, int parent, int waves, int blight, int cap, string goal, bool branch=false)
        {
            Name=name; Mission=type; Parent=parent; Waves=waves; Blight=blight; Cap=cap; Objective=goal; Branch=branch;
        }
        public static readonly Site[] All = {
            new Site("沉滩前哨",Mission.Survey,-1,3,8,8,"回收净化后的残骸，撤离时带回首批素材。"),
            new Site("分岔水渠",Mission.Gates,0,4,14,11,"分别选中两座观测节点，在右栏设为同号双向门，分散上、下两路的冲击。"),
            new Site("逆相标本室",Mission.Hunt,1,4,20,12,"猎取带手性的灰腐形态，带回单位专属样本。",true),
            new Site("过载堤岸",Mission.Stability,1,5,22,14,"战斗期间每 10 秒冲击一次，外来降稳 +22。安全区能抵消部分损失。"),
            new Site("孢沼温床",Mission.Farming,3,5,32,22,"每 10 秒有至少 4 格灰腐时收割 1 份素材，上限含其他来源。",true),
            new Site("双生镜湖",Mission.Twins,3,6,28,16,"两岸镜面把敌人投向中央行。击破投影能同步消灭本体。"),
            new Site("斜角防线",Mission.Cone,5,6,36,18,"狙击手稳定性 +10。中性每前进 3 格可偏 1 行，左旋向上偏、右旋向下偏。检视狙击手可看射界。",true),
            new Site("废齿保管局",Mission.Archive,5,7,42,22,"第三波查封制备建筑和已装配单位 25 秒。可花 30 能量解封，通关保底 1 份样本。"),
            new Site("深层齿心",Mission.Heart,7,10,50,30,"完成任一单锁研发后深入，抵御六类敌人的复合攻势。")
        };
        public static bool Exists(int id) => id>=0 && id<All.Length;
        // Extra even-wave yields have their own bounded space, unlocked as each reward is earned.
        public int Capacity(int tool,int cleared=int.MaxValue) =>
            Cap+(tool>0 ? Math.Max(0,Math.Min(Waves,cleared))/2 : 0);
        public static bool Linked(int a,int b) => Exists(a) && Exists(b) && (All[a].Parent==b || All[b].Parent==a);
    }

    [Serializable]
    public sealed class FailureTrace
    {
        public string card, parts;
        public int hand;
        public bool Valid => Workshop.Card(card)?.Kind=="unit" && parts!=null && parts.Length<=96 && hand>=-1 && hand<=1;
        public FailureTrace Copy() => new FailureTrace { card=card,parts=parts,hand=hand };
    }

    [Serializable]
    public sealed class SiteMemory
    {
        public int clears, failures, residue, infections;
        public string traceCard, traceParts;
        public int traceHand;
        public List<FailureTrace> earlier=new List<FailureTrace>();
        public int Marks => string.IsNullOrEmpty(traceCard) ? 0 : 1+(earlier?.Count ?? 0);
        public void Remember(string card,string parts,int hand)
        {
            if (string.IsNullOrEmpty(card)) return;
            if (earlier==null) earlier=new List<FailureTrace>();
            if (!string.IsNullOrEmpty(traceCard))
                earlier.Insert(0,new FailureTrace { card=traceCard,parts=traceParts,hand=traceHand });
            if (earlier.Count>2) earlier.RemoveRange(2,earlier.Count-2);
            traceCard=card; traceParts=parts; traceHand=hand;
        }
        public void Clean()
        {
            earlier?.Clear(); traceCard=traceParts=""; traceHand=0;
        }
    }

    [Serializable]
    public sealed class Specimen
    {
        public string card;
        public int left, right, locks;
        public int Count(int hand) => hand<0 ? left : right;
        public void Add(int hand,int count=1) { if (hand<0) left+=count; else if (hand>0) right+=count; }
        public bool Has(int hand) => hand<0 ? (locks&1)!=0 : hand>0 ? (locks&2)!=0 : false;
    }

    [Serializable]
    public sealed class ExpeditionCargo
    {
        public int material, recovered, excised, harvested;
        public List<Specimen> samples = new List<Specimen>();
        public Specimen Item(string card)
        {
            var sample=samples.Find(x=>x.card==card);
            if (sample==null) { sample=new Specimen { card=card }; samples.Add(sample); }
            return sample;
        }
        public int SampleCount
        {
            get { int n=0; foreach (var s in samples) n+=s.left+s.right; return n; }
        }
    }

    // Immutable input for a replay. The live archive is never consulted by a running battle.
    [Serializable]
    public sealed class Deployment
    {
#if GG_LAYER_TESTS
        // Only the standalone comparison driver compiles this field. The game always uses normal scheduling.
        internal bool BaseRoster;
#endif
        public int site=-1, pressure, tool, serial, traceHand;
        public string traceCard, traceParts;
        public string[] research=Array.Empty<string>(), locks=Array.Empty<string>();
        public FailureTrace[] earlier=Array.Empty<FailureTrace>();
        public Site Site => Canonical.Site.Exists(site) ? Canonical.Site.All[site] : null;
        public bool Outside => Site!=null;
        public int Capacity => Site?.Capacity(tool) ?? 0;
        public bool Has(string tech) => !string.IsNullOrEmpty(tech) && (GameData.Mod(tech)!=null || Array.IndexOf(research,tech)>=0);
        public int Immunity(string card,int hand)
        {
            if (string.IsNullOrEmpty(card) || locks==null) return 0;
            bool left=false,right=false;
            foreach(string key in locks)
            {
                if (key==null || key.Length!=card.Length+1 || !key.StartsWith(card,StringComparison.Ordinal)) continue;
                if (key[card.Length]=='-') left=true;
                else if (key[card.Length]=='+') right=true;
            }
            return left && right ? 2 : hand<0 && left ? -1 : hand>0 && right ? 1 : 0;
        }
        public bool Valid(string faction,bool endless)
        {
            if (research==null || locks==null || research.Length>Discovery.All.Length || locks.Length>128 ||
                pressure<0 || pressure>90 || Math.Abs((long)tool)>1 || serial<0) return false;
            if (!Discovery.ValidList(research)) return false;
            var seen=new HashSet<string>();
            foreach(string key in locks)
            {
                if (string.IsNullOrEmpty(key) || !seen.Add(key)) return false;
                char side=key[key.Length-1];
                if ((side!='+' && side!='-') || Workshop.Card(key.Substring(0,key.Length-1))?.Kind!="unit") return false;
            }
            if (earlier!=null && (earlier.Length>2 || Array.Exists(earlier,t=>t==null || !t.Valid))) return false;
            if (!string.IsNullOrEmpty(traceCard) && (Workshop.Card(traceCard)?.Kind!="unit" || Math.Abs((long)traceHand)>1 || (traceParts?.Length ?? 0)>96)) return false;
            if (site==-1) return pressure==0 && tool==0;
            if ((tool<0 && !Has("clean")) || (tool>0 && !Has("culture"))) return false;
            return Outside && faction=="chaos" && !endless && serial>0;
        }
    }

    // A choice made at withdrawal belongs to settlement, never to the replayed battle.
    public readonly struct RetreatLoad
    {
        public readonly int Matter, Hand;
        public readonly string Card;
        public RetreatLoad(int matter,string card=null,int hand=0)
        {
            Matter=matter; Card=card; Hand=hand;
        }
        public static int Capacity(Deployment plan) => plan.Has("pack") ? 6 : 2;
        public static bool Available(Deployment plan,ExpeditionCargo cargo) =>
            cargo.material>0 || plan.Has("pack") && cargo.SampleCount>0;
        public bool Valid(Deployment plan,ExpeditionCargo cargo)
        {
            if (Matter<0 || Matter>cargo.material || Matter>Capacity(plan)) return false;
            if (Hand==0) return string.IsNullOrEmpty(Card);
            if ((Hand!=-1 && Hand!=1) || !plan.Has("pack") || Workshop.Card(Card)?.Kind!="unit") return false;
            foreach(var item in cargo.samples)
                if (item.card==Card && item.Count(Hand)>0) return true;
            return false;
        }
    }

    public readonly struct ExtractionPreview
    {
        public readonly int Matter, Samples, Residue;
        public ExtractionPreview(Deployment plan,ExpeditionCargo cargo,Extraction choice,int infected,bool lost=false,
            RetreatLoad? load=null)
        {
            bool retreat=choice==Extraction.Retreat;
            int limit=retreat ? RetreatLoad.Capacity(plan) : plan.Capacity;
            Matter=lost ? 0 : Math.Min(limit,cargo.material+(choice==Extraction.Cultivate ? 3 : 0));
            Samples=lost ? 0 : retreat ? Math.Min(cargo.SampleCount,plan.Has("pack") ? 1 : 0) : cargo.SampleCount;
            if (retreat && load.HasValue && load.Value.Valid(plan,cargo))
            {
                Matter=load.Value.Matter;
                Samples=load.Value.Hand==0 ? 0 : 1;
            }
            int excess=Math.Max(0,plan.pressure-plan.Site.Blight)/2;
            Residue=choice==Extraction.Clean ? 0 : Math.Min(65,Math.Max(0,infected)+excess+
                (choice==Extraction.Cultivate ? 18 : lost ? 8 : 0));
        }
    }

#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed class Discovery
    {
        public readonly string Key, Title, Detail, Requires;
        public readonly int Data, Matter;
        Discovery(string key, string title, string detail, int data=0, int matter=0, string requires=null)
        { Key=key; Title=title; Detail=detail; Data=data; Matter=matter; Requires=requires; }
        static Discovery Part(string key) => new Discovery(key,Workshop.Name(key),Workshop.Effect(key),3);
        internal static bool ValidList(IList<string> learned)
        {
            if (learned==null || learned.Count>All.Length) return false;
            var seen=new HashSet<string>();
            foreach(string key in learned)
            {
                if (string.IsNullOrEmpty(key) || !seen.Add(key)) return false;
                var d=Array.Find(All,c=>c.Key==key);
                if (d==null || (d.Requires!=null && !learned.Contains(d.Requires))) return false;
            }
            return true;
        }
        public static readonly Discovery[] All = {
            Part("root_lock"),Part("spore_link"),Part("chlorophyll"),Part("arc_coil"),Part("servo"),Part("coolant"),
            new Discovery("blueprint","构筑蓝图","保存每种单位的结构和目标改造，套用库存或分配多座建筑制备缺件。",4),
            new Discovery(Workshop.GeneShop,"突变温室","解锁共生制备建筑。",4),
            new Discovery(Workshop.MetalShop,"硅基铸造厂","解锁方舟制备建筑。",4),
            new Discovery("frame_g","根系支架","温室制备一级结构，2G1M。",0,2,Workshop.GeneShop),
            new Discovery("frame_m","齿轮支架","铸造厂制备一级结构，1G2M。",0,2,Workshop.MetalShop),
            new Discovery("crown_g","共生突变","二级结构，最多四个 G 槽。",0,5,"frame_g"),
            new Discovery("crown_m","硅基融合","二级结构，最多四个 M 槽。",0,5,"frame_m"),
            new Discovery(Workshop.GeneTag,"共生标签","混合协议可嫁接共生标签。",0,3,Workshop.GeneShop),
            new Discovery(Workshop.MetalTag,"方舟标签","混合协议可嫁接方舟标签。",0,3,Workshop.MetalShop),
            new Discovery("clean","预清理器","出发时可降低 12 点初始灰腐。",0,2),
            new Discovery("culture","灰腐接种器","出发时提高 15 点初始灰腐。每守住一个偶数波，多得 1 份素材且本局上限提高 1。",0,3),
            new Discovery("pack","撤离格扩充","中途撤离最多带回 6 份素材和自选的 1 份样本。新局失守时也可用。",0,4)
        };
    }

    [Serializable]
    public sealed class ResearchLedger
    {
        public const int Format=1;
        public const string Assistant="栖栓 · R07";
        public const double SpreadSeconds=180;
        public static readonly string[] Protocols={"plant","human","third","chaos"};
        public int format=Format, data, matter, understood, failedMask, mixedStreak, peak, skips, serial, settled;
        public int[] best=new int[4], resultCount=new int[4];
        public bool outside;
        public double online;
        public string memory, callSign;
        public WebHistory[] imported=Array.Empty<WebHistory>();
        public WebHistory Web => imported!=null && imported.Length==1 ? imported[0] : null;
        public bool Import(WebHistory record)
        {
            if (imported!=null && imported.Length!=0 || record==null || !record.Valid()) return false;
            imported=new[]{record.Copy()};
            understood|=record.Understanding;
            return true;
        }
        public List<string> tech=new List<string>();
        public List<Blueprint> prints=new List<Blueprint>();
        public List<Specimen> book=new List<Specimen>();
        public SiteMemory[] sites=new SiteMemory[Site.All.Length];
        public ResearchLedger() { for(int i=0;i<sites.Length;i++) sites[i]=new SiteMemory(); }
        public bool Valid()
        {
            if (imported!=null && (imported.Length>1 || imported.Length==1 && (Web==null || !Web.Valid()))) return false;
            if (!string.IsNullOrEmpty(callSign) && (!Adjutant.AcceptName(callSign,out string actual) || actual!=callSign)) return false;
            if (format!=Format || data<0 || matter<0 || sites==null || sites.Length!=Site.All.Length ||
                tech==null || prints==null || book==null || best==null || best.Length!=4 || resultCount==null ||
                resultCount.Length!=4 || serial<settled || settled<0 || skips<0 || skips>2 ||
                !(online>=0 && online<SpreadSeconds)) return false;
            if ((understood&~15)!=0 || (failedMask&~7)!=0 || mixedStreak<0 ||
                mixedStreak>resultCount[3] || !Discovery.ValidList(tech)) return false;
            int maximum=0;
            for(int i=0;i<4;i++)
            {
                if (best[i]<0 || resultCount[i]<0) return false;
                maximum=Math.Max(maximum,best[i]);
            }
            if (peak!=maximum) return false;
            foreach(var s in sites)
                if (s==null || s.residue<0 || s.residue>65 || s.failures<0 || s.clears<0 || s.infections<0 ||
                    s.earlier!=null && (s.earlier.Count>2 || s.earlier.Exists(t=>t==null || !t.Valid)) ||
                    !string.IsNullOrEmpty(s.traceCard) && (Workshop.Card(s.traceCard)?.Kind!="unit" || Math.Abs((long)s.traceHand)>1 || (s.traceParts?.Length ?? 0)>96)) return false;
            var seen=new HashSet<string>();
            foreach(var b in prints)
                if (b==null || !b.Valid() || !seen.Add(b.card) || !Has("blueprint") ||
                    !string.IsNullOrEmpty(b.structure) && !Has(b.structure) || b.parts.Exists(p=>!Has(p))) return false;
            seen.Clear();
            foreach(var s in book)
                if (s==null || Workshop.Card(s.card)?.Kind!="unit" || !seen.Add(s.card) ||
                    s.left<0 || s.right<0 || s.locks<0 || s.locks>3) return false;
            return true;
        }
        public bool Has(string key) => tech.Contains(key) || (!string.IsNullOrEmpty(key) && GameData.Mod(key)!=null);
        public bool Mixed => (understood&7)==7 || skips>=1;
        public int Stage => outside ? 3 : !Mixed ? 0 : best[3]>=10 || skips==2 ? 2 : 1;
        public static readonly string[] Stages={"协议理解","混合初步","灰腐试探","灰腐探索"};
        public bool CanSkip => Stage<2 && peak>=(Stage==0 ? 6 : 10) && data>=6;
        public bool Skip()
        {
            if (!CanSkip) return false;
            skips=Stage+1; data-=6; return true;
        }

        // Mode saves provide a monotonically increasing high-water mark, even after a quit at wave end.
        public bool Observe(int index,int endlessBest,bool clearedSix,int matches,int lastCleared,bool lost)
        {
            if (index<0 || index>=4) return false;
            bool changed=false;
            if (endlessBest>best[index])
            {
                data+=3*(endlessBest-best[index]); best[index]=endlessBest;
                peak=Math.Max(peak,endlessBest); changed=true;
            }
            if ((clearedSix || endlessBest>=6) && (understood & 1<<index)==0)
            { understood|=1<<index; changed=true; }
            if (matches>resultCount[index])
            {
                bool effective=lost && lastCleared>=10;
                if (index==3) mixedStreak=effective ? mixedStreak+1 : 0;
                else if (effective) failedMask|=1<<index;
                outside |= (failedMask&7)==7 || mixedStreak>=3;
                resultCount[index]=matches; changed=true;
            }
            return changed;
        }
        public bool CanLearn(Discovery d) => d!=null && !Has(d.Key) && data>=d.Data && matter>=d.Matter &&
            (d.Requires==null || Has(d.Requires));
        public bool Learn(string key)
        {
            var d=Array.Find(Discovery.All,x=>x.Key==key);
            if (!CanLearn(d)) return false;
            tech.Add(key); data-=d.Data; matter-=d.Matter; return true;
        }
        public bool SavePrint(Blueprint print)
        {
            if (!Has("blueprint") || print==null || !print.Valid()) return false;
            if (!string.IsNullOrEmpty(print.structure) && !Has(print.structure)) return false;
            foreach(string part in print.parts) if (!Has(part)) return false;
            prints.RemoveAll(x=>x.card==print.card);
            prints.Add(new Blueprint{card=print.card, structure=print.structure, parts=new List<string>(print.parts)});
            return true;
        }
        public bool ResetPrint(string card) =>
            Has("blueprint") && prints.RemoveAll(p=>p.card==card)>0;
        public bool Unlock(string card,int hand)
        {
            if ((hand!=1 && hand!=-1) || matter<3) return false;
            var s=book.Find(x=>x.card==card);
            if (s==null || s.Count(hand)<1 || s.Has(hand)) return false;
            s.Add(hand,-1); s.locks|=hand<0 ? 1 : 2; matter-=3;
            return true;
        }
        public bool Open(int i) => outside && Site.Exists(i) &&
            (Site.All[i].Parent<0 || sites[Site.All[i].Parent].clears>0) &&
            (Site.All[i].Mission!=Mission.Heart || book.Exists(x=>x.locks!=0));
        public int Pressure(int i,int tool=0) => Math.Min(90,Math.Max(0,Site.All[i].Blight+
            sites[i].residue+Math.Min(20,sites[i].failures*5)+(tool<0 ? -12 : tool>0 ? 15 : 0)));
        public Deployment Prepare(int site=-1,int tool=0)
        {
            if ((site!=-1 && !Open(site)) || (site==-1 && tool!=0) || tool< -1 || tool>1 ||
                (tool<0 && !Has("clean")) || (tool>0 && !Has("culture"))) return null;
            var locks=new List<string>();
            foreach(var s in book)
            {
                if (s.Has(-1)) locks.Add(s.card+"-");
                if (s.Has(1)) locks.Add(s.card+"+");
            }
            var result=new Deployment { site=site, tool=tool, research=tech.ToArray(),locks=locks.ToArray() };
            if (site>=0)
            {
                var s=sites[site]; result.pressure=Pressure(site,tool);
                result.traceCard=s.traceCard; result.traceHand=s.traceHand; result.traceParts=s.traceParts;
                if (s.earlier!=null) result.earlier=s.earlier.ConvertAll(t=>t.Copy()).ToArray();
                result.serial=++serial;
            }
            return result;
        }

        public bool Settle(Deployment plan, ExpeditionCargo cargo, Extraction choice, bool won, bool lost,
                           int infected, string traceCard, string traceParts, int hand,RetreatLoad? load=null)
        {
            if (plan==null || !plan.Outside || plan.serial!=serial || settled>=serial || cargo==null ||
                choice<Extraction.Return || choice>Extraction.Retreat || (won && lost) ||
                (won == (choice==Extraction.Retreat))) return false;
            if (load.HasValue && (choice!=Extraction.Retreat || !load.Value.Valid(plan,cargo))) return false;
            int i=plan.site;
            var site=sites[i];
            var forecast=new ExtractionPreview(plan,cargo,choice,infected,lost,load);
            int kept=forecast.Matter,room=forecast.Samples;
            int n=0;
            foreach(var t in cargo.samples)
            {
                if (room<=0) break;
                if (t.left+t.right==0) continue;
                if (load.HasValue && (t.card!=load.Value.Card || t.Count(load.Value.Hand)<1)) continue;
                var stock=book.Find(x=>x.card==t.card);
                if (stock==null) { stock=new Specimen { card=t.card }; book.Add(stock); }
                if (load.HasValue)
                {
                    stock.Add(load.Value.Hand);
                    n++;
                    break;
                }
                int left=Math.Min(room,t.left); room-=left;
                int right=Math.Min(room,t.right); room-=right;
                stock.left+=left; stock.right+=right; n+=left+right;
            }
            matter+=kept; settled=serial;
            if (won) site.clears++;
            if (lost)
            {
                site.failures++;
                site.Remember(traceCard,traceParts,hand);
            }
            if (won && choice==Extraction.Clean) site.Clean();
            site.residue=forecast.Residue;
            if (site.residue>0) site.infections++;
            memory=plan.Site.Name+(lost ? " 失守" : won ? " 已清场" : " 提前撤离")+" · 素材 +"+kept+" · 样本 +"+n+
                (n>0 && load.HasValue ? "（"+Workshop.Name(load.Value.Card)+Workshop.HandName(load.Value.Hand)+"）" : "")+
                " · 残留 "+site.residue;
            return true;
        }

        public bool Spreading => Array.Exists(sites,x=>x.residue>=8);
        public int SpreadCountdown => outside && Spreading ? (int)Math.Ceiling(SpreadSeconds-online) : 0;
        public bool SpreadsTo(int i)
        {
            for(int j=0;j<sites.Length;j++) if (Site.Linked(i,j) && sites[j].residue>=8) return true;
            return false;
        }
        // Real foreground play time only. Read from a snapshot to avoid cascading through two edges in one pulse.
        public bool Advance(double seconds)
        {
            if (!outside || !(seconds>0) || double.IsInfinity(seconds) || !Spreading) return false;
            online+=Math.Min(86400,seconds);
            if (online<SpreadSeconds) return false;
            var delta=new int[sites.Length];
            while (online>=SpreadSeconds)
            {
                online-=SpreadSeconds;
                for(int i=0;i<sites.Length;i++) delta[i]=SpreadsTo(i) ? 2 : 0;
                for(int i=0;i<sites.Length;i++)
                {
                    if (sites[i].residue==0 && delta[i]>0) sites[i].infections++;
                    sites[i].residue=Math.Min(65,sites[i].residue+delta[i]);
                }
            }
            return true;
        }
    }
}
