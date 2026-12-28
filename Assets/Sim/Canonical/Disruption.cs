using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class WebCell
    {
        public int BlightLayers;
    }
    public sealed partial class CanonicalEnemy
    {
        public double HideUntil, DiveAt, PoseUntil, FleeUntil, HasteUntil;
        public double RallyUntil, DivisionAt;
        public int RallyLane;
        public int SupportChannel;
        public bool CloseAfterMiss;
        public const int AcidPatience=8;
        public int StalledShots { get; private set; }
        public bool AdvancingFire => StalledShots>=AcidPatience;
        int acidVictim=-1;
        double acidLow;

        // Compare at the same point in each reload cycle. A transient hit that is
        // already healed before the next impact must not hold an entire wave open.
        internal void CheckAcidProgress(CanonicalUnit hit)
        {
            double durability=hit==null ? 0 : hit.Hp+hit.ShieldHp;
            if (hit==null || hit.Id!=acidVictim || durability<acidLow-1e-6)
            {
                acidVictim=hit?.Id ?? -1;
                acidLow=durability;
                StalledShots=0;
            }
            else if (!AdvancingFire) StalledShots++;
        }

        public int Ambushed, GateShot;
        internal EdgePortal GripEntrance, GripExit;
        internal int GripNumber;
        public bool MimicBlock(double time) => TypeId=="mimic" && Has(Strain.Terrain) && PoseUntil>time;
        public double EffectiveContact(double time) => ContactMultiplier*(InfusedUntil>time ? 1.6 : 1);
        public double StrikeRate(double time) => Power*(HasteUntil>time ? 1.5 : 1);
    }

    public sealed partial class CanonicalSimulation
    {
        // Remote orders expire with their actual pair. A second, weaker order still has
        // its own expiry. Combining amount and duration independently extends strong buffs.
        readonly struct SupportOrder
        {
            public readonly CanonicalEnemy Target;
            public readonly EdgePortal Source, Exit;
            public readonly int Channel;
            public readonly double Power, Until;
            public SupportOrder(CanonicalEnemy target,double power,double until,EdgePortal source,EdgePortal exit)
            {
                Target=target; Power=power; Until=until;
                Source=source; Exit=exit; Channel=source?.Number ?? 0;
            }

            public void Apply()
            {
                if (Target.Power>Power || Target.Power==Power && Target.AuraUntil>Until) return;
                Target.Power=Power; Target.AuraUntil=Until; Target.SupportChannel=Channel;
            }
        }
        readonly List<SupportOrder> supportOrders=new List<SupportOrder>();

        void RefreshOrders()
        {
            int n=supportOrders.Count;
            if (n==0) return;
            foreach(var order in supportOrders)
            {
                order.Target.Power=1;
                order.Target.SupportChannel=0;
                order.Target.AuraUntil=0;
            }
            int remaining=0;
            for(int i=0;i<n;i++)
            {
                var order=supportOrders[i];
                if (!order.Target.Alive || Time+1e-9>=order.Until) continue;
                if (order.Source!=null && (order.Source.Number!=order.Channel || Other(order.Source)!=order.Exit)) continue;
                order.Apply();
                supportOrders[remaining++]=order;
            }
            if (remaining<n) supportOrders.RemoveRange(remaining,n-remaining);
        }

        bool ImitationAt(int row,int col)
        {
            if (!Modern) return false;
            foreach(var e in Enemies)
                if (e.Alive && e.MimicBlock(Time) && e.Row==row && Math.Abs(e.ColF-col)<.55) return true;
            return false;
        }

        void SeedBlight(CanonicalEnemy e,int row,int col)
        {
            if (!AddPrion(row,col)) return;
            var cell=Cells[row,col];
            cell.Chirality=e.Hand;
            if (Armored(e)) cell.Rekindle=-1;
            if (e.Has(Strain.Scale)) cell.BlightLayers=2;
            if (e.Has(Strain.Extreme)) cell.BlightLayers=-1;
        }

        void BlightRoots(CanonicalEnemy e,int c)
        {
            bool wide=e.Has(Strain.Scale);
            int reach=wide ? 2 : 1;
            int quota=wide ? 4 : 2;
            for(int ring=reach;ring>0 && quota>0;ring--)
                for(int k=0;k<4 && quota>0;k++)
                {
                    int r=e.Row+(k==0 ? -ring : k==1 ? ring : 0);
                    int x=c+(k==2 ? -ring : k==3 ? ring : 0);
                    if (!InBounds(r,x,Rows,Cols) || Cells[r,x].Prion) continue;
                    SeedBlight(e,r,x);
                    if (Cells[r,x].Prion) quota--;
                }
        }

        double HostAttackScale(CanonicalEnemy e) =>
            (FirstField ? 1 : e.Power)*(e.WeakenTimer>0 ? .7 : 1);

        static bool Produces(CanonicalUnit u) => u.Def.EnergyPerSecond>0 || Workshop.IsShop(u.CardId);

        void DrainProduction(CanonicalEnemy e,CanonicalUnit u)
        {
            if (!Produces(u)) return;
            u.DormantUntil=Math.Max(u.DormantUntil,Time+2.1);
            if (e.TypeId!="blightlord" && e.TypeId!="parasite") return;
            // Stolen production becomes recoverable gray matter when the thief dies.
            e.StolenUntil=Time+10;
            e.Hp=Math.Min(e.MaxHp,e.Hp+12);
            if (e.TypeId=="blightlord") SeedBlight(e,u.Row,u.Col);
        }

        void Backlash(CanonicalEnemy e,CanonicalUnit victim)
        {
            if (victim.Alive || e.TypeId!="wallbreaker" || !e.Has(Strain.Process)) return;
            foreach(var other in Units) if (other.Alive && Near(victim,other,1)) Exposure(other,15);
        }

        bool ReachThrough(CanonicalEnemy e,CanonicalUnit u,double radius,out EdgePortal link,EdgePortal required=null)
        {
            link=null;
            foreach(var gate in Ports)
            {
                if (required!=null && gate!=required) continue;
                var mate=Other(gate);
                if (mate==null || Math.Abs(gate.Row-e.PosRow)>.75 || e.ColF-gate.Col<-.1) continue;
                double distance=e.ColF-gate.Col+Math.Abs(u.Row-mate.Row)+Math.Abs(u.Col-mate.Col);
                if (distance>radius+.5) continue;
                link=gate; return true;
            }
            return false;
        }

        // Resolve the current render path without applying or cancelling a grip.
        // Older recordings store the source node but not its exact edge.
        public bool ReadRemoteGrip(CanonicalEnemy e,out EdgePortal entrance,out EdgePortal exit)
        {
            entrance=exit=null;
            if (e==null || !e.Alive || e.Captive==0 || e.GateShot==0 || e.Grip<=Time) return false;
            var host=UnitById(e.Captive);
            if (host==null || !host.Alive || !GripConnected(e,host,out var port)) return false;
            entrance=port;
            exit=Other(port);
            return true;
        }

        void InfectThroughGate(CanonicalEnemy e)
        {
            if (e.Captive!=0 || e.Grip+1>Time || Ports.Count<2) return;
            foreach(var u in Units)
            {
                if (!u.Alive || u.ImmuneReality || u.PhaseTimer>0 || u.ShieldHp>0 ||
                    !ReachThrough(e,u,2,out var link)) continue;
                e.Captive=u.Id; e.Grip=Time+5; e.WeakenTimer=2; e.GateShot=link.Node.Id; e.SkillAt=Time+.4;
                if (FieldRevision>=3)
                {
                    e.GripEntrance=link; e.GripExit=Other(link); e.GripNumber=link.Number;
                }
                Cue(BattleCueType.Gate,link.Node.Id,e.TypeId,u.Row,u.Col,u.Id,fromEnemy:e,
                    aimRow:link.Row,aimCol:link.Col,exit:Other(link));
                return;
            }
        }

        void Mimic(CanonicalEnemy e,CanonicalUnit model)
        {
            e.HasCopied=true;
            if (e.Has(Strain.Chirality)) e.Hand=model.Hand;
            if (e.Has(Strain.Mass)) { e.ExtraMass=model.Mass*2; if (model.Mass==1) e.Hp*=.95; }
            if (e.Has(Strain.Process)) Exposure(model,12);
            if (e.Has(Strain.Stability) && model.ShieldHp<=0) model.Instability=Math.Min(100,model.Instability+20);
            if (e.Has(Strain.Terrain)) e.PoseUntil=Time+2;
            double damage=Math.Max(6,model.Damage);
            if (e.Has(Strain.Economy))
            {
                damage=3;
                if (Produces(model)) Energy=Math.Max(0,Energy-5*e.Power);
            }
            if (e.Has(Strain.Extreme)) damage*=model.Def.Category=="elite" ? 2 : 1.25;
            e.SkillAt=Time+(e.Has(Strain.Scale) ? 5 : e.Has(Strain.Process) ? 4 : 3);
            e.Signals.Attacks++;
            DamageUnit(model,damage*(e.Has(Strain.Scale) ? 1.4 : .7)*HostAttackScale(e),e.TypeId);
            Cue(BattleCueType.Acid,0,e.TypeId,model.Row,model.Col,model.Id,fromEnemy:e);
        }

        static double CopyScore(CanonicalEnemy e,CanonicalUnit u)
        {
            double score=u.Damage;
            if (e.Has(Strain.Extreme) && u.Def.Category=="elite") score+=10000;
            if (e.Has(Strain.Terrain) && u.Def.Category=="build") score+=10000;
            if (e.Has(Strain.Economy) && Produces(u)) score+=10000;
            return score;
        }

        void Theft(CanonicalEnemy e)
        {
            if (e.TypeId=="biter")
            {
                int index=Warehouse.FindIndex(id=>Workshop.BasicPart(id) && !e.Inherited.Contains(id));
                if (index<0 || e.Inherited.Count>=e.ForgeCapacity) return;
                var id=Warehouse[index]; Warehouse.RemoveAt(index); GiveOne(e,id);
                return;
            }
            if (e.TypeId!="crawler" && e.TypeId!="gearhost" && !e.Flying && e.TypeId!="shade") return;
            if (e.ColF>Cols-.5 || Isolated(e.Row,(int)e.ColF)) return;
            Energy=Math.Max(0,Energy-(e.Child>0 ? 1 : 3)*e.Power);
            if ((!e.Flying && e.TypeId!="shade") || e.Retreated || e.ColF>=Cols*.6) return;
            e.Retreated=true; e.FleeUntil=Time+1.5;
            if (!e.Flying) { e.HideUntil=Time+4; e.RevealUntil=0; }
        }
    }
}
