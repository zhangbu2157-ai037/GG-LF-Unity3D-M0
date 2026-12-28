using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalEnemy
    {
        public Strain Variant;
        internal bool FirstField;
        public Threat Profile => Threat.Find(TypeId);
        public string DisplayName => Profile?.Name ?? Def.Name;
        public double Stability=100, SkillAt, RevealUntil, ArmAt, AuraUntil, Power=1, DiesAt;
        public double Grip, Resistance=1, Reach, MirrorSwapped;
        public int Child, Captive, PrevCell=-1;
        public bool Detonated, PiercedPlate, Retreated, HasCopied, SplitThroughSpace;
        public bool Cloaked(double time) => TypeId=="shade" && time>RevealUntil && time<HideUntil && MarkTimer<=0 && BlockedTime==0;
        public bool Flying => TypeId=="wing";
        public int ExtraMass;
        public bool Has(Strain strain) => Variant==strain;
    }

    public sealed partial class WebCell
    {
        public double RustUntil, JamUntil, OutpostUntil;
    }

    public sealed partial class CanonicalSimulation
    {
        public int StatStrains, StatStuns;
        readonly List<SpawnEntry> offspring=new List<SpawnEntry>();
        void ScheduleThreats()
        {
#if GG_LAYER_TESTS
            if (Plan.BaseRoster) return;
#endif
            if (!Outside && (!Endless || ActiveWaveId<=10)) return;
            var mission=Outside ? Plan.Site.Mission : Mission.Heart;
            int wave=ActiveWaveId;
            int count=SpawnQueue.Count;
            int offset=(int)(RngState%176);
            int specialists=0, limit=Math.Max(1,(count+10)/12);
            for (int i=0;i<count;i++)
            {
                var slot=SpawnQueue[i];
                if (i%3==1 && !slot.Elite) continue;
                int choice=((offset+i*7+wave*3+(Outside ? Plan.site*5 : 0))%Threat.All.Length);
                var next=Threat.All[choice];
                if (i==0)
                {
                    string id=mission==Mission.Gates ? "crawler" : mission==Mission.Cone ? "wing" :
                        mission==Mission.Stability ? "silencer" : mission==Mission.Farming ? "blightlord" :
                        mission==Mission.Twins ? "mimic" : mission==Mission.Archive ? "mod_forger" :
                        mission==Mission.Hunt ? "biter" : null;
                    if (id!=null) next=Threat.Find(id);
                }
                if (next.Definition.Elite || next.Key=="mender" || next.Key=="wing" || next.Key=="shade")
                {
                    if (specialists>=limit) next=Threat.Find(slot.Type);
                    else specialists++;
                }
                var kind=(Strain)(1+(offset/16+wave+i/2+choice)%11);
                if (!Threat.Allowed(mission,wave,next.Key,kind)) kind=Strain.Base;
                if (!Threat.Allowed(mission,wave,next.Key,kind)) continue;
                // Avoid massing stealth and air raids across all unprotected lanes in an introductory wave.
                if (wave==1 && mission==Mission.Survey) next=Threat.Find("crawler");
                slot.Type=next.Key; slot.Elite=next.Definition.Elite; slot.Strain=kind;
                if (mission==Mission.Gates) slot.Row=(i%3==0 ? 0 : i%2==0 ? 2 : 4);
                if (mission==Mission.Twins) slot.Row=(i%2==0 ? 1 : 3);
            }
        }

        public CanonicalEnemy SpawnVariant(string id,Strain strain,int r,double c)
        {
            if (!Modern || r<0 || r>=Rows || !Live || Threat.Find(id)==null || (int)strain<0 || (int)strain>11) return null;
            var e=SpawnEnemyAt(id,r,c);
            if (e!=null) Specialize(e,strain);
            return e;
        }

        void Specialize(CanonicalEnemy e,Strain strain)
        {
            e.Variant=strain;
            var t=e.TypeId;
            if (e.Def.ForgeInterval>0) e.ForgeTimer=e.ForgePeriod;
            e.Reach=e.Def.Range;
            e.SkillAt=Time+1;
            if (t=="shade") e.HideUntil=Time+(strain==Strain.Scale ? 8 : strain==Strain.Mass ? 1.75 : 4);
            if (Outside)
            {
                e.Hp*=1+Plan.pressure*.004; e.Damage*=1+Plan.pressure*.003;
            }
            if (strain!=Strain.Base) StatStrains++;
            switch(strain)
            {
                case Strain.Scale:
                    if (t=="crawler") { e.Hp*=.56; e.Child=1; }
                    if (t=="biter") e.Interval*=1.3;
                    if (t=="gearhost") { e.Speed*=.8; GiveOne(e,"selfgear"); GiveOne(e,"quarantine"); }
                    if (t=="blightlord") { e.Hp*=1.4; e.Speed*=.7; }
                    if (t=="wallbreaker") e.Interval*=1.25;
                    if (t=="silencer" || t=="mod_forger" || t=="commander" || t=="mender") e.Hp*=.7;
                    if (t=="acid_spitter") { e.Reach=Math.Max(1,e.Reach-1); e.Damage*=1.4; }
                    if (t=="parasite") { e.Hp*=.7; e.Damage*=1.6; }
                    if (t=="fission") e.Speed*=.7;
                    if (t=="mimic") e.Interval*=1.45;
                    if (t=="capacitor") e.Damage*=1.6;
                    if (t=="shade" || t=="wing") { e.Damage*=1.45; e.Hp*=.72; e.Speed*=1.2; }
                    break;
                case Strain.Armor:
                    if (t=="crawler") e.SkillAt=Time+16;
                    if (t=="gearhost" || t=="silencer" || t=="mod_forger" || t=="parasite" ||
                        t=="commander" || t=="mender" || t=="shade") e.Speed*=.73;
                    else if (t=="wing") e.Interval*=1.4;
                    else if (t=="fission") e.Damage*=.65;
                    else e.Hp*=.75;
                    if (t=="gearhost" || t=="silencer" || t=="commander") e.Resistance=.4;
                    break;
                case Strain.Extreme:
                    if (t=="gearhost") { e.Hp*=1.85; e.Interval*=1.8; }
                    else if (t=="silencer" || t=="blightlord") { e.Speed*=1.35; e.Damage*=.08; }
                    else
                    {
                        e.Hp*=.42;
                        if (t=="wallbreaker") e.Speed*=.62;
                        if (t=="crawler" || t=="wing" || t=="shade" || t=="capacitor" || t=="parasite") e.Speed*=1.7;
                        if (t=="biter" || t=="wallbreaker" || t=="acid_spitter" || t=="mimic") e.Damage*=2;
                    }
                    break;
                case Strain.Terrain:
                    if (t=="crawler") e.Speed*=.8;
                    break;
                case Strain.Mass:
                    e.ExtraMass=t=="gearhost" || t=="wallbreaker" ? 9 : 5;
                    if (t=="acid_spitter") e.Interval*=1.4;
                    else if (t!="commander" && t!="mender" && t!="silencer" && t!="mod_forger") e.Speed*=.76;
                    break;
                case Strain.Chirality:
                    e.Hand=t=="shade" || t=="silencer" ? 0 : t=="commander" || t=="mender" ? 2 :
                        t=="acid_spitter" || t=="parasite" || t=="fission" ? -1 : 1;
                    break;
                case Strain.Stability:
                    if (t=="mender") e.Damage*=FirstField ? .55 : .08;
                    else if (t=="commander" || t=="gearhost" || t=="silencer" || t=="acid_spitter") e.Damage*=.55;
                    else e.Stability=50;
                    if (t=="silencer") e.Stability=130;
                    break;
                case Strain.Process:
                    e.ContactMultiplier=t=="gearhost" ? .5 : 2;
                    if (t=="gearhost") e.Regen+=12;
                    if (t=="biter" || t=="parasite") e.Damage*=.7;
                    if (t=="blightlord" || t=="acid_spitter" || t=="wing" || t=="crawler") e.DiesAt=Time+14;
                    break;
                case Strain.Space:
                    if (t=="biter") e.Speed*=.8;
                    if (t=="crawler" || t=="gearhost" || t=="silencer") e.Hp*=.75;
                    break;
                case Strain.Economy:
                    e.Damage*=t=="blightlord" || t=="commander" ? 0 : .55;
                    break;
                case Strain.Time:
                    if (t=="biter" || t=="parasite" || t=="shade") e.Interval*=1.4;
                    else e.Speed*=.76;
                    break;
            }
            e.MaxHp=e.Hp=Math.Max(1,JsRound(e.Hp));
            if (t=="crawler" && strain==Strain.Scale) QueueChild(e,1,.56);
        }

        void GiveOne(CanonicalEnemy e,string id)
        {
            if (id==null || !Workshop.BasicPart(id) || e.Inherited.Contains(id)) return;
            e.Inherited.Add(id); e.ForgedMods.Add(id); ApplyInheritedMod(e,id);
        }

        void QueueChild(CanonicalEnemy e,int n,double health)
        {
            if (e.Child>1) return;
            if (FirstField)
            {
                if (offspring.Count>128 || Enemies.Count+offspring.Count>1100) return;
            }
            else n=Math.Min(n,Math.Min(128-offspring.Count,1100-Enemies.Count-offspring.Count));
            for(int i=0;i<n;i++) offspring.Add(new SpawnEntry { Type="crawler", Row=Math.Min(Rows-1,Math.Max(0,e.Row+(i==0 ? 0 : i%2==1 ? -1 : 1))),
                ChildCol=e.ColF+.15*i, ChildHp=health, ChildHand=e.Hand, ChildKind=e.TypeId=="fission" ? e.Variant : Strain.Base });
        }

        void Births()
        {
            foreach(var birth in offspring)
            {
                var child=SpawnEnemyAt("crawler",birth.Row,birth.ChildCol,Math.Round(152*WaveHpMul*birth.ChildHp));
                child.Child=2; child.Hand=birth.ChildHand; child.CoreDmg=5;
                if (!FirstField && birth.ChildKind==Strain.Extreme)
                {
                    child.Child=1; child.DivisionAt=Time+.5;
                    Cue(BattleCueType.Alert,0,child.TypeId,child.Row,child.ColF,fromEnemy:child);
                }
                if (birth.ChildKind==Strain.Process) { child.DiesAt=Time+6; child.Variant=Strain.Process; }
                if (birth.ChildKind==Strain.Economy) { child.Variant=Strain.Economy; child.Damage*=.55; }
                if (birth.ChildKind==Strain.Space)
                {
                    // A space fission child has a weaker echo. It does not acquire the
                    // resistance to incoming mirror shots of a space crawler.
                    child.SplitThroughSpace=FieldRevision>=3;
                    ThroughNearestGate(child);
                }
            }
            offspring.Clear();
        }
    }
}
