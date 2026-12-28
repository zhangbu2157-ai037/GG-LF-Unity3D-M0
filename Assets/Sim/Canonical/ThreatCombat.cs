using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Locations are computed from the current path, including a gate exit that
    // has not acquired a MirrorImage yet. Forecasts never advance the simulation.
    public readonly struct FuseTarget
    {
        public readonly int Row, Channel, MirrorRow;
        public readonly double Col, MirrorCol;
        public readonly bool Reflected;
        internal FuseTarget(int row,double col,int channel,int mirrorRow=-1,double mirrorCol=0)
        { Row=row; Col=col; Channel=channel; MirrorRow=mirrorRow; MirrorCol=mirrorCol; Reflected=mirrorRow>=0; }
    }

    public sealed partial class CanonicalSimulation
    {
        public static double ControlFactor(CanonicalEnemy e,CanonicalUnit source,MirrorImage origin=null,MirrorImage target=null) =>
            !e.FirstField && e.Has(Strain.Chirality) && (e.TypeId=="wallbreaker" || e.TypeId=="wing") &&
            (target?.Hand ?? e.Hand)>0 && source!=null && (origin?.Hand ?? source.Hand)<0 && source.Lock!=2 ? .5 : 1;

        public bool LowerStability(CanonicalEnemy e,double amount,CanonicalUnit source=null,MirrorImage origin=null,MirrorImage target=null)
        {
            if (e==null || !e.Alive || amount<=0 || !Modern) return false;
            bool electronic=e.Profile!=null && e.Profile.Species>=Species.Bug && e.Profile.Species<=Species.Network;
            e.Stability=Math.Max(0,e.Stability-amount*e.Resistance*ControlFactor(e,source,origin,target)*
                (electronic && Isolated(e.Row,(int)e.ColF) ? 1.5 : 1));
            if (e.Stability>30) return false;
            ReleaseHost(e);
            e.StunTimer=Math.Max(1,e.StunTimer); e.Stability=55; e.WeakenTimer=Math.Max(e.WeakenTimer,2);
            e.EatLeft=-1; e.EatTarget=null;
            StatStuns++; Cue(BattleCueType.Resist,0,e.TypeId,e.PosRow,e.ColF,fromEnemy:e);
            return true;
        }

        static bool Armored(CanonicalEnemy e) => e.Has(Strain.Armor);
        static bool ImmuneSlow(CanonicalEnemy e) => Armored(e) && (e.TypeId=="wing" || e.TypeId=="capacitor" || e.TypeId=="parasite");
        static bool MarkResist(CanonicalEnemy e) => Armored(e) && (e.TypeId=="wallbreaker" || e.TypeId=="mimic" ||
            e.TypeId=="commander" || e.TypeId=="mender" || e.TypeId=="mod_forger" || e.TypeId=="shade");
        void StrainDefense(CanonicalEnemy e,CanonicalUnit attacker,string source,ref double amount,
                           MirrorImage origin,MirrorImage target)
        {
            var t=e.Profile;
            if (Armored(e) && e.TypeId=="fission" && (source=="ark_rad" || source=="ark_barrage" ||
                source=="solar_strike" || source=="emp_beacon" || source=="gravity_lens")) amount*=.5;
            if (e.TypeId=="shade" && !(source=="observer" && Armored(e))) e.RevealUntil=Math.Max(e.RevealUntil,Time+.3);
            if (t==null || attacker==null) return;
            if ((t.Species==Species.Bacterium || t.Species==Species.Virus) && attacker.IsGene)
                amount*=1.1+.025*attacker.SynergyLevel;
            if (t.Species>=Species.Bug && t.Species<=Species.Network && attacker.IsMetal &&
                Isolated(attacker.Row,attacker.Col)) amount*=1.25;
            if (attacker.Fused && attacker.Lock!=0)
            {
                int attackHand=FieldRevision>=2 && origin!=null ? origin.Hand : attacker.Hand;
                int targetHand=FieldRevision>=2 && target!=null ? target.Hand : e.Hand;
                bool match=targetHand==attackHand || attacker.Lock==2;
                if (t.Key=="mimic" && e.Has(Strain.Chirality)) match=!match;
                if (t.Key=="biter" && e.Has(Strain.Chirality)) match=attacker.Lock!=2 && targetHand==attackHand;
                if (Armored(e) && t.Key=="crawler" && attacker.Lock!=2) match=false;
                amount*=match ? 1.55 : e.Has(Strain.Chirality) || Armored(e) ? .7 : 1;
            }
            if (t.Key=="shade" && Time<=e.RevealUntil && e.Has(Strain.Scale)) amount*=1.3;
        }

        void ReleaseHost(CanonicalEnemy e)
        {
            if (e.Captive==0) return;
            e.GateShot=0; e.Grip=Time; e.Captive=0; e.HostMass=0; e.WeakenTimer=Math.Max(2,e.WeakenTimer);
            e.GripEntrance=e.GripExit=null; e.GripNumber=0;
            if (e.Has(Strain.Stability)) e.StunTimer=Math.Max(e.StunTimer,1.2);
        }

        // Cell centres, including all occupied cells of a large structure.
        static bool WithinReach(CanonicalUnit u,double row,double col,double distance) =>
            row>=u.Row-distance && row<=u.Row+u.Size-1+distance &&
            col>=u.Col-distance && col<=u.Col+u.Size-1+distance;
        static bool InBlast(CanonicalUnit u,int top,int left,int bottom,int right) =>
            u.Row<=bottom && u.Row+u.Size>top && u.Col<=right && u.Col+u.Size>left;

        bool GripConnected(CanonicalEnemy e,CanonicalUnit victim,out EdgePortal port)
        {
            if (!ReachThrough(e,victim,2,out port,e.GripEntrance) || port.Node.Id!=e.GateShot) return false;
            return e.GripEntrance==null || port.Number==e.GripNumber && Other(port)==e.GripExit;
        }

        bool StillAttached(CanonicalEnemy e,out CanonicalUnit victim)
        {
            victim=null;
            if (e.Captive==0) return false;
            victim=UnitById(e.Captive);
            if (victim==null || !victim.Alive || victim.PhaseTimer>0 || victim.ImmuneReality || e.Grip<=Time || e.StunTimer>0 ||
                (e.GateShot!=0 ? !GripConnected(e,victim,out _) :
                e.HostMass>0 ? !WithinReach(victim,e.PosRow,e.ColF,1.25) :
                Math.Abs(victim.Col-e.ColF)>1.25 || Math.Abs(victim.Row-e.Row)>1))
            {
                ReleaseHost(e);
                return false;
            }
            return true;
        }
        void Ruin(CanonicalEnemy e,CanonicalUnit victim,ref double damage)
        {
            if (damage>0 && e.Inherited.Contains("blindspore")) victim.SuppressTimer=Math.Max(victim.SuppressTimer,2);
            bool first=e.Ambushed!=victim.Id;
            if (e.TypeId=="wallbreaker" && e.Has(Strain.Scale) && (victim.MaxHp>=350 || victim.Def.Category=="build"))
                damage*=1.7;
            if (e.TypeId=="shade")
            {
                e.Ambushed=victim.Id; e.RevealUntil=Time+3;
                if (first) damage*=e.Has(Strain.Scale) ? 2.4 : 1.8;
                else if (e.Has(Strain.Stability)) damage*=.5;
            }
            if (e.TypeId=="acid_spitter" && HasMod(victim,"quarantine") && !Armored(e)) damage*=.5;
            if (damage>0 && e.Has(Strain.Stability) && victim.ShieldHp<=0 && (e.TypeId!="shade" || first))
                victim.Instability=Math.Min(100,victim.Instability+(e.TypeId=="shade" || e.TypeId=="wallbreaker" ? 35 : 22));
            if (e.Has(Strain.Process) && e.TypeId!="biter" && e.TypeId!="wallbreaker") Exposure(victim,8);
            if (e.Has(Strain.Economy) && Produces(victim))
            {
                DrainProduction(e,victim);
                victim.DormantUntil=Math.Max(victim.DormantUntil,Time+5);
                damage*=2.5;
            }
            if (e.Has(Strain.Terrain) && (e.TypeId=="wallbreaker" || e.TypeId=="acid_spitter"))
            {
                Cells[victim.Row,victim.Col].Terrain=WebTerrain.Undefined;
                Cells[victim.Row,victim.Col].Shard=0;
            }
        }

        public static int BlastRadius(CanonicalEnemy e) => e.Has(Strain.Scale) ? 2 : 1;
        public static double BlastPower(CanonicalEnemy e,bool generator=false) =>
            e.Damage*(e.Has(Strain.Economy) && generator ? 12 : 3);
        const double WeakEcho=.25;
        public static double MirrorBlastPower(CanonicalEnemy e) => BlastPower(e)*WeakEcho;

        FuseTarget BlastAt(CanonicalEnemy e,int row,double col,int channel,double originRow)
        {
            if (FieldRevision>=3 && e.Has(Strain.Space) &&
                Projection(originRow,col,out double r,out double c))
                return new FuseTarget(row,col,channel,(int)Math.Floor(r+.5),c);
            return new FuseTarget(row,col,channel);
        }

        public bool PredictBlast(CanonicalEnemy e,out FuseTarget target)
        {
            target=default;
            if (e==null || !e.Alive || e.TypeId!="capacitor" || e.Detonated) return false;
            if (e.ArmAt>0 || FuseContact(e,out var entrance))
                target=BlastAt(e,e.Row,e.ColF,0,e.PosRow);
            else if (Other(entrance) is EdgePortal exit)
            {
                int row=exit.Node.Row+exit.NormalRow;
                target=BlastAt(e,row,exit.Node.Col+exit.NormalCol,entrance.Number,row);
            }
            else return false;
            return true;
        }

        // Contact is resolved against the occupied grid, even mid-stride.
        public void BlastArea(int row,double col,int radius,out int top,out int left,out int bottom,out int right)
        {
            top=Math.Max(0,row-radius);
            bottom=Math.Min(Rows-1,row+radius);
            left=Math.Max(0,(int)Math.Ceiling(col-(radius+.5)));
            right=Math.Min(Cols-1,(int)Math.Floor(col+(radius+.5)));
        }

        // A live entrance may be closer than the fuse radius. Only ignore the node
        // directly in front of an incoming space charge. A second defender still stops it.
        public bool FuseContact(CanonicalEnemy e,out EdgePortal entrance)
        {
            entrance=null;
            if (e==null || !e.Alive || e.TypeId!="capacitor" || e.Detonated || e.ArmAt>0) return false;
            foreach(var u in Units)
            {
                if (!u.Alive || (FieldRevision>=3 ? !WithinReach(u,e.Row,e.ColF,1) :
                    Math.Abs(u.Row-e.Row)>1 || Math.Abs(u.Col-e.ColF)>1)) continue;
                if (FieldRevision>=3 && e.Has(Strain.Space) && u.Gate!=null)
                {
                    bool Eligible(EdgePortal gate) => Other(gate)!=null &&
                        (e.Visited&(1<<gate.Number))==0 && gate.Approaching(e,WalkSpeed(e));
                    EdgePortal match=Eligible(u.Gate) ? u.Gate : null;
                    if (match==null && u.Sides!=null) foreach(var side in u.Sides)
                        if (Eligible(side)) { match=side; break; }
                    if (match!=null) { entrance=match; continue; }
                }
                entrance=null;
                return true;
            }
            return false;
        }

        void Detonate(CanonicalEnemy e)
        {
            if (e.Detonated) return;
            e.Detonated=true; e.Signals.Attacks++;
            int radius=BlastRadius(e);
            var hit=BlastAt(e,e.Row,e.ColF,0,e.PosRow);
            Cue(BattleCueType.Pulse,0,e.TypeId,e.Row,e.ColF,fromEnemy:e,hostile:true);
            BlastArea(e.Row,e.ColF,radius,out int top,out int left,out int bottom,out int right);
            int mt=0,ml=0,mb=-1,mr=-1;
            if (hit.Reflected)
            {
                BlastArea(hit.MirrorRow,hit.MirrorCol,radius,out mt,out ml,out mb,out mr);
                Cue(BattleCueType.Pulse,0,e.TypeId,hit.MirrorRow,hit.MirrorCol,
                    fromEnemy:e,hostile:true,reflectedBlast:true);
            }
            foreach(var u in Units)
            {
                if (!u.Alive) continue;
                if (FieldRevision>=3 ? !InBlast(u,top,left,bottom,right) :
                    Math.Abs(u.Col-e.ColF)>radius+.5 || Math.Abs(u.Row-e.Row)>radius)
                {
                    // One hit per defender. The primary footprint takes precedence.
                    if (hit.Reflected && InBlast(u,mt,ml,mb,mr))
                        DamageUnit(u,MirrorBlastPower(e),e.TypeId);
                    continue;
                }
                if (e.Has(Strain.Stability) && u.ShieldHp<=0) u.Instability=Math.Min(100,u.Instability+50);
                if (e.Has(Strain.Process)) Exposure(u,30);
                DamageUnit(u,BlastPower(e,u.Def.EnergyPerSecond>0),e.TypeId);
            }
            if (FieldRevision<3)
            {
                // Older saves placed the terrain effect around the floored column.
                left=Math.Max(0,(int)e.ColF-radius);
                right=Math.Min(Cols-1,(int)e.ColF+radius);
            }
            for(int r=top;r<=bottom;r++)
            for(int c=left;c<=right;c++)
            {
                if (e.Has(Strain.Terrain)) { Cells[r,c].Terrain=WebTerrain.Undefined; Cells[r,c].Shard=0; Cells[r,c].JamUntil=Time+8; }
                if (e.Hand!=0 && AddPrion(r,c)) Cells[r,c].Chirality=e.Hand;
            }
            e.Hp=0;
        }

        bool Specialist(CanonicalEnemy e,double dt,List<CanonicalUnit> sources)
        {
            if (e.Gray) return GrayAttack(e,dt);
            string t=e.TypeId;
            if (e.DiesAt>0 && Time>=e.DiesAt) { e.Hp=0; return true; }
            if (e.StunTimer>0) return false;
            if (e.DivisionAt>0 && Time+1e-9>=e.DivisionAt)
            {
                // Interrupted by killing the first generation, delayed by a stun.
                e.DivisionAt=0;
                QueueChild(e,1,.2);
                e.Child=2;
                Cue(BattleCueType.Split,0,t,e.Row,e.ColF,fromEnemy:e);
            }
            int c=Math.Max(0,Math.Min(Cols-1,(int)Math.Round(e.ColF)));
            var cell=Cells[e.Row,c];
            if (FirstField && Time>=e.AuraUntil) e.Power=1;
            if (t=="shade" && e.HideUntil+1<=Time && e.BlockedTime<=0)
                e.HideUntil=Time+(e.Has(Strain.Mass) ? 1.75 : e.Has(Strain.Scale) ? 8 : 4);
            if (e.FleeUntil>Time)
            {
                e.ColF=Math.Min(Cols-.25,e.ColF+e.Speed*dt*2); e.BlockedTime=0; return true;
            }
            if (e.Has(Strain.Armor) && ImmuneSlow(e)) e.SlowTimer=0;
            if (e.Has(Strain.Stability) && t=="gearhost") e.Stability=Math.Min(100,e.Stability+5*dt);
            if (e.Has(Strain.Terrain))
            {
                if (t=="biter" && e.BlockedTime>0) AddPrion(e.Row,c);
                if (t=="gearhost" && e.BlockedTime>0) cell.JamUntil=Time+1;
                if (t=="silencer" && e.BlockedTime>0) cell.RustUntil=Time+1;
                if (t=="blightlord")
                {
                    AddPrion(e.Row,c);
                    for(int x=Math.Max(0,c-1);x<=Math.Min(Cols-1,c+1);x++)
                        Cells[e.Row,x].Terrain=WebTerrain.Undefined;
                }
                if (t=="parasite" && e.PrevCell!=c && e.ColF<Cols)
                {
                    cell.Terrain=WebTerrain.Undefined; cell.RustUntil=Time+5;
                    if (c+1<Cols) Cells[e.Row,c+1].RustUntil=Time+5;
                }
            }
            if (t=="blightlord" && e.Has(Strain.Space) && e.PrevCell<0)
            {
                WebCell edge=Cells[e.Row,Math.Max(0,Cols-2)];
                foreach(var p in Ports) if (Other(p)!=null) { edge=Cells[p.Node.Row,p.Node.Col]; break; }
                edge.JamUntil=Time+25;
            }
            e.PrevCell=c;
            if (t=="capacitor")
            {
                if (e.ArmAt>0) { if (Time>=e.ArmAt) Detonate(e); return true; }
                if (e.Transited && e.Has(Strain.Space)) { Detonate(e); return true; }
                if (FuseContact(e,out _))
                {
                    e.ArmAt=Time+(e.Has(Strain.Scale) || e.Has(Strain.Process) ? 2 : e.Has(Strain.Extreme) ? .3 : 1);
                    Cue(BattleCueType.Alert,0,e.TypeId,e.Row,e.ColF,fromEnemy:e); return true;
                }
            }
            if (t=="parasite" && e.Has(Strain.Space)) InfectThroughGate(e);
            if (t=="parasite" && StillAttached(e,out var host))
            {
                var u=host;
                if (e.HostMass>0)
                {
                    // The defender stays on its assigned cell. Only the vine flexes
                    // under the field. A remote grip depends on a gate, not this tether.
                    double r=e.PosRow,x=e.ColF;
                    int visited=e.Visited;
                    ApplyObserverDrift(e,dt,0,sources);
                    e.ColF=Math.Max(0,e.ColF);
                    if (r!=e.PosRow || x!=e.ColF) CrossField(e,r,x);
                    if (e.Visited!=visited || !WithinReach(u,e.PosRow,e.ColF,1.25))
                    {
                        ReleaseHost(e);
                        return true;
                    }
                }
                u.SuppressTimer=Math.Max(.5,u.SuppressTimer);
                if (e.Has(Strain.Stability)) u.Instability=Math.Min(100,u.Instability+18*dt);
                if (e.Has(Strain.Process)) Exposure(u,dt*10);
                if (e.Has(Strain.Economy) && Time>=e.SkillAt) DrainProduction(e,u);
                if (Time>=e.SkillAt)
                {
                    e.SkillAt=Time+e.Interval; e.Signals.Attacks++;
                    ReadRemoteGrip(e,out var entrance,out var exit);
                    double before=u.Hp;
                    DamageUnit(u,DrainPower(e),t); e.Hp=Math.Min(e.MaxHp,e.Hp+Math.Max(0,before-Math.Max(0,u.Hp)));
                    Cue(BattleCueType.Vine,0,e.TypeId,u.Row,u.Col,u.Id,fromEnemy:e,
                        aimRow:entrance?.Row,aimCol:entrance?.Col,exit:exit);
                }
                return true;
            }
            if (Time>=e.SkillAt) SpecialPulse(e,c);
            if (e.MimicBlock(Time)) return true;
            return false;
        }

        bool PassBlocker(CanonicalEnemy e, CanonicalUnit u)
        {
            if (u==null) return false;
            if (e.Damage<=0) return true;
            if (e.TypeId=="shade" && e.Cloaked(Time) && u.Col>=2 && u.ShieldHp<=0 &&
                (Cells[u.Row,u.Col].VineOwner==null || e.Has(Strain.Terrain)))
            {
                if (!e.Has(Strain.Process)) return true;
                e.RevealUntil=Time+3; Exposure(u,10);
            }
            if (e.TypeId=="wing" && (e.Has(Strain.Terrain) || u.Col>=2))
            {
                if (e.DiveAt<=Time && !e.Has(Strain.Terrain))
                {
                    e.DiveAt=Time+e.Interval/e.StrikeRate(Time); e.Signals.Attacks++;
                    double amount=e.Damage*HostAttackScale(e); Ruin(e,u,ref amount);
                    DamageUnit(u,amount,e.TypeId);
                }
                return true;
            }
            if (e.TypeId=="parasite" && e.Captive==0 && (e.Grip<=0 || e.Grip+1<Time) && u.ShieldHp<=0)
            {
                e.Captive=u.Id; e.Grip=Time+(e.Has(Strain.Scale) ? 8 : 5);
                if (FieldRevision>=3) e.HostMass=u.Mass;
                e.SkillAt=Time+(e.Has(Strain.Extreme) ? .05 : .4);
            }
            return false;
        }
        void SpecialPulse(CanonicalEnemy e,int c)
        {
            var t=e.TypeId;
            e.SkillAt=Time+2;
            bool wide=e.Has(Strain.Scale);
            int radius=wide ? 3 : e.Has(Strain.Mass) ? 1 : 2;
            if (t=="crawler" && e.Child==0 && !e.Has(Strain.Mass) && Time>5)
            {
                e.Child=1;
                if (e.ColF<Cols*.6) QueueChild(e,1,.4);
            }
            if (e.Has(Strain.Economy)) Theft(e);
            if (e.Has(Strain.Process) && t=="wing") AddPrion(e.Row,c);
            if (t=="gearhost" && e.Inherited.Count<(wide ? 3 : 2))
            {
                GiveOne(e,PartFor(e,e.Inherited.Count==0 ? 7 : 8,"M"));
                e.SkillAt=Time+6;
            }
            if (t=="silencer" || e.Has(Strain.Stability) || e.Has(Strain.Process) || t=="mimic" ||
                (t=="blightlord" && e.Has(Strain.Economy)))
            {
                CanonicalUnit model=null;
                foreach(var u in Units)
                {
                    if (!u.Alive || Math.Abs(u.Row-e.Row)>radius || Math.Abs(u.Col-e.ColF)>radius+.5) continue;
                    if (t=="silencer" || (e.Has(Strain.Stability) && (t=="crawler" || t=="blightlord")))
                        u.Instability=Math.Min(100,u.Instability+(wide ? 18 : e.Has(Strain.Extreme) ? 32 : 10));
                    if (e.Has(Strain.Economy) && (t=="silencer" || (t=="blightlord" && u.Def.Faction=="plant")))
                        DrainProduction(e,u);
                    if (e.Has(Strain.Process) && (t=="silencer" || t=="blightlord" || t=="crawler") && Cells[u.Row,u.Col].Prion)
                        Exposure(u,6);
                    if (t=="mimic" && (model==null || CopyScore(e,u)>CopyScore(e,model))) model=u;
                }
                if (model!=null) Mimic(e,model);
            }
            if (t!="commander" && t!="mender") return;
            bool heal=t=="mender";
            if (e.Has(Strain.Terrain) && e.BlockedTime<=0) return;
            if (e.Has(Strain.Extreme)) e.SkillAt=Time+.75;
            if (e.Has(Strain.Terrain) && heal)
            {
                AddPrion(e.Row,c);
                var soil=Cells[e.Row,c];
                if (!FirstField)
                {
                    if (soil.Prion) soil.BlightLayers=Math.Max(2,soil.BlightLayers);
                    BlightRoots(e,c);
                }
            }
            int linked=0;
            foreach(var a in Enemies)
            {
                if (!a.Alive || a==e) continue;
                if (a.Hand!=0 && e.Hand!=2 && e.Hand!=a.Hand && !e.Has(Strain.Chirality)) continue;
                EdgePortal portal=null;
                if (Math.Abs(a.ColF-e.ColF)>radius || Math.Abs(a.Row-e.Row)>radius)
                {
                    if (!e.Has(Strain.Space)) continue;
                    portal=SupportGate(e,a);
                    if (portal==null) continue;
                    Cue(BattleCueType.Gate,0,t,a.PosRow,a.ColF,a.Id,fromEnemy:e,
                        aimRow:portal.Row,aimCol:portal.Col,exit:Other(portal));
                }
                linked++;
                if (heal)
                {
                    double health=wide ? 55 : e.Has(Strain.Process) ? 15 : 32;
                    if (e.Has(Strain.Economy) && ClearPrion(a.Row,(int)Math.Round(a.ColF)))
                    { health*=2; a.HasteUntil=Time+3; }
                    a.Hp=Math.Min(a.MaxHp,a.Hp+health);
                }
                else if (FirstField)
                {
                    a.Power=Math.Max(a.Power,e.Has(Strain.Extreme) || e.Has(Strain.Economy) && a.Has(Strain.Economy) ? 2 : wide ? 1.5 : 1.25);
                    a.AuraUntil=Time+2.5;
                    if (e.Has(Strain.Terrain)) a.DriftRow+=(e.Row-a.Row)*.3;
                }
                else
                {
                    var order=new SupportOrder(a,e.Has(Strain.Extreme) || e.Has(Strain.Economy) && a.Has(Strain.Economy) ? 2 :
                        wide ? 1.5 : 1.25,Time+2.5,portal,Other(portal));
                    supportOrders.Add(order);
                    order.Apply();
                    if (e.Has(Strain.Terrain) && !a.Def.ControlImmune)
                    {
                        a.RallyLane=e.Row;
                        a.RallyUntil=Time+2;
                    }
                }
                if (e.Has(Strain.Stability)) a.Stability=Math.Min(100,a.Stability+20);
                if (e.Has(Strain.Process))
                {
                    a.InfusedUntil=Time+2.1;
                    foreach(var u in Units) if (u.Alive && u.Row==a.Row && Math.Abs(u.Col-a.ColF)<=1) Exposure(u,heal ? 4 : 3);
                }
            }
            if (linked>0) { e.Signals.Attacks++; Cue(BattleCueType.Pulse,0,t,e.Row,e.ColF,fromEnemy:e); }
        }

        void StrainDeath(CanonicalEnemy e)
        {
            int c=Math.Max(0,Math.Min(Cols-1,(int)e.ColF));
            if (e.TypeId=="fission" && (!e.Has(Strain.Terrain) || e.BlockedTime>0))
            {
                int n=e.Has(Strain.Scale) ? 3 : e.Has(Strain.Mass) ? 1 : FirstField && e.Has(Strain.Extreme) ? 4 : 2;
                QueueChild(e,n,e.Has(Strain.Extreme) ? .2 : e.Has(Strain.Scale) ? .7 : .45);
                Cue(BattleCueType.Split,0,e.TypeId,e.Row,e.ColF,fromEnemy:e);
                if (e.Has(Strain.Stability))
                    foreach(var u in Units) if (Math.Abs(u.Row-e.Row)<=1 && Math.Abs(u.Col-e.ColF)<=2)
                        u.Instability=Math.Min(100,u.Instability+20);
            }
            if (e.Has(Strain.Terrain) && (e.TypeId=="crawler" || e.TypeId=="fission")) AddPrion(e.Row,c+1);
            if (e.Hand!=0 && AddPrion(e.Row,c)) Cells[e.Row,c].Chirality=e.Hand;
            if (e.StolenUntil>Time) Gather(1);
        }

        void StrainGround(double dt)
        {
            for(int r=0;r<Rows;r++)
            for(int c=0;c<Cols;c++)
            {
                var cell=Cells[r,c];
                if (cell.OutpostUntil>Time) Workbench(r,c,dt);
                if (cell.BlightLayers<0 && UnitAtCell(r,c)!=null) ClearPrion(r,c);
                if (cell.Rekindle<=0 || cell.Rekindle>Time) continue;
                cell.Rekindle=0; AddPrion(r,c);
            }
        }
    }
}
