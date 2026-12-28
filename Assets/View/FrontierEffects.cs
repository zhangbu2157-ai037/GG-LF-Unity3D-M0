using System.Collections.Generic;
using UnityEngine;
using GeneGearSim.Canonical;

namespace GeneGearView
{
    internal sealed partial class BattleEffects3D
    {
        readonly List<TextMesh> gateLabels=new List<TextMesh>();
        static readonly Color[] GateColors={new Color(.5f,.63f,.68f),new Color(.18f,.94f,1),new Color(1,.65f,.15f),new Color(.47f,1,.44f),
            new Color(.97f,.36f,.88f),new Color(.84f,.9f,1),new Color(.68f,.61f,1),new Color(1,.45f,.31f),new Color(.27f,1,.75f)};
        static readonly string[] GateNumbers={"–","#1","#2","#3","#4","#5","#6","#7","#8"};
        static readonly string[] EntranceNumbers=System.Array.ConvertAll(GateNumbers,n=>">"+n);
        static readonly string[] ExitNumbers=System.Array.ConvertAll(GateNumbers,n=>n+">");
        public readonly List<MirrorSegment> PreviewPath=new List<MirrorSegment>();
        readonly List<CanonicalUnit> emitters=new List<CanonicalUnit>();

        void DrawNodeLinks()
        {
            emitters.Clear();
            foreach (var u in sim.Units)
                if (sim.BeamNode(u) && units.ContainsKey(u.Id)) emitters.Add(u);
            // Straight lines carry damage. Curved dashed arcs show paired gates.
            for (int i=0;i<emitters.Count;i++)
            for (int j=i+1;j<emitters.Count;j++)
            {
                var a=emitters[i];
                var b=emitters[j];
                if (!sim.NodeLink(a,b)) continue;
                var from=units[a.Id].Emitter(a.CardId);
                var to=units[b.Id].Emitter(b.CardId);
                bool strong=sim.Modern && (a.ObsScatter || b.ObsScatter);
                bool focus=SelectedId==a.Id || SelectedId==b.Id;
                float alpha=focus ? .94f : emitters.Count>12 ? .2f : strong ? .79f : .52f;
                Line(from,to,strong ? .049f : .028f,Fade(strong ? Laser : Ice,alpha));
                if (!focus && emitters.Count>12) continue;
                if (strong) Line(from,to,.017f,Fade(Color.white,alpha));
                float x=Mathf.PingPong(clock*(strong ? 1.5f : .75f),1f);
                Line(Vector3.Lerp(from,to,Mathf.Max(x-.039f,0)),Vector3.Lerp(from,to,Mathf.Min(x+.039f,1)),
                    strong ? .07f : .055f,Fade(Color.white,alpha));
            }
        }

        void AssemblyLight(ModelRig3D rig)
        {
            float t=rig.Current.Assembly;
            float h=Mathf.SmoothStep(.08f,1,Mathf.InverseLerp(.08f,.79f,t));
            float flare=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(.66f,1,t));
            var root=rig.transform.position;
            float scale=rig.transform.localScale.x;
            float height=Mathf.Max(.42f,rig.PickBounds.max.y)*scale;
            var cap=root+Vector3.up*(h*height);
            var tint=Color.Lerp(Ice,Color.white,flare);
            float w=scale*Mathf.SmoothStep(.14f,.41f,t/.35f);
            for(int i=0;i<4;i++)
            {
                var edge=Quaternion.Euler(0,90*i,0)*new Vector3(1,0,1)*w;
                var end=cap+edge;
                Line(root+edge+Vector3.up*.06f,end,.019f,Fade(tint,.52f*(1-t)));
                Line(end,cap+Quaternion.Euler(0,90,0)*edge,.03f,Fade(tint,.68f*(1-t)));
                if (flare>.01f) Star(Vector3.Lerp(cap,end,.78f),.064f*flare,tint);
            }
        }

        void DrawVines()
        {
            // The simulation joins all eight neighbours, even when upkeep changes the owner.
            // Draw diagonals only across gaps to keep the centre of a large network legible.
            for (int r=0;r<sim.Rows;r++)
            for (int c=0;c<sim.Cols;c++)
            {
                if (sim.Cells[r,c].VineOwner==null) continue;
                var center=Cell(r,c)+Vector3.up*.057f;
                float sway=.011f*Mathf.Sin(2*clock+r+c);
                var stem=Vector3.forward*(.086f+sway);
                var leaf=Vector3.right*.062f;
                Quad(center-stem,center+leaf,center+stem,center-leaf,Lime);
                bool below=r+1<sim.Rows && sim.Cells[r+1,c].VineOwner!=null;
                if (below) Tendril(center,Vector3.back,false);
                if (c+1<sim.Cols && sim.Cells[r,c+1].VineOwner!=null)
                    Tendril(center,Vector3.right,false);
                if (below || r+1>=sim.Rows) continue;
                for (int s=-1;s<=1;s+=2)
                {
                    int x=c+s;
                    if (x<0 || x>=sim.Cols || sim.Cells[r,x].VineOwner!=null || sim.Cells[r+1,x].VineOwner==null) continue;
                    Tendril(center,Vector3.back+s*Vector3.right,true);
                }
            }
        }

        void Tendril(Vector3 at,Vector3 dir,bool diagonal)
        {
            var side=Vector3.Cross(dir,Vector3.up)*(diagonal ? .043f : .064f);
            var first=at+dir*.28f+side;
            var last=at+dir*.72f-side;
            var shade=Fade(Mint,.71f);
            Line(at,first,.036f,shade);
            Line(first,last,.035f,shade);
            Line(last,at+dir,.033f,shade);
            Quad(first,first+side,first+dir*.14f+side*2,first+dir*.09f,Fade(Lime,.84f));
        }

        void Surface(MirrorSegment m,bool preview)
        {
            var a=Cell(m.R0,m.C0)+Vector3.up*.08f;
            var b=Cell(m.R1,m.C1)+Vector3.up*.08f;
            var tone=preview ? Gold : m.Diagonal ? Color.white : m.Fragment ? Ice : Violet;
            var h=Vector3.up*(m.Fragment ? .48f : .8f);
            Quad(a,b,b+h,a+h,Fade(tone,.13f));
            Line(a,b,.056f,tone); Line(a+h,b+h,.028f,Fade(tone,.8f));
            if (m.Diagonal)
            {
                var p=(a+b)*.5f;
                Ring(p,.34f,.043f,Violet,false);
                Star(p+h*.5f,.12f,Color.white);
            }
            for(int j=0;j<4;j++)
            {
                float x=Mathf.Repeat(clock*.4f+j*.25f,1);
                Line(a+x*h,b+x*h,.014f,Fade(tone,.27f));
            }
        }

        static readonly Color RustBeam=new Color(1,.29f,.18f);
        void DrawHostileWaves(float substep)
        {
            // The field sums all pulses. Four chevrons identify hostile fronts even at destructive interference.
            foreach(var pulse in sim.HostileWaves)
            {
                var w=new RadiationWave2D(pulse.Wave,sim.Rows,sim.Cols,substep);
                var center=new Vector3(w.Center.x,.118f,w.Center.y);
                for(int i=0;i<4;i++)
                {
                    var d=i==0 ? Vector3.forward : i==1 ? Vector3.right : i==2 ? Vector3.back : Vector3.left;
                    var arm=Vector3.Cross(d,Vector3.up)*.12f;
                    var end=center+d*w.Radius;
                    Line(end,end+arm-d*.12f,.045f,RustBeam);
                    Line(end,end-arm-d*.12f,.045f,RustBeam);
                }
            }
        }

        void DrawField()
        {
            int count=0;
            foreach(var port in sim.Ports)
            {
                if (port.Number==0) continue;
                var mate=sim.Other(port);
                if (count==gateLabels.Count) gateLabels.Add(NewBadge("Channel "+count));
                var badge=gateLabels[count++];
                var labels=port.Flow==GateFlow.Entrance ? EntranceNumbers :
                    port.Flow==GateFlow.Exit ? ExitNumbers : GateNumbers;
                if (badge.text!=labels[port.Number]) badge.text=labels[port.Number];
                var tint=port.Online ? GateColors[port.Number] : Warning;
                Portal(port,badge,tint,port.Online);
                if (mate==null || port.Flow==GateFlow.Pair &&
                    (port.Node.Id>mate.Node.Id || port.Node==mate.Node && (int)port.Edge>(int)mate.Edge)) continue;
                var a=Cell(port.Row,port.Col)+Vector3.up*.2f;
                var b=Cell(mate.Row,mate.Col)+Vector3.up*.2f;
                for(int k=0;k<14;k++)
                {
                    float x=Mathf.Repeat(k/14f+clock*.11f,1);
                    Line(Arc(a,b,x),Arc(a,b,Mathf.Min(1,x+.029f)),.027f,Fade(tint,.59f));
                }
            }
            for(int i=count;i<gateLabels.Count;i++)
                if (gateLabels[i].gameObject.activeSelf) gateLabels[i].gameObject.SetActive(false);
            foreach(var wall in sim.Mirrors) Surface(wall,false);
            foreach(var wall in PreviewPath) Surface(wall,true);
            foreach(var copy in sim.Copies)
            {
                if (!copy.Alive) continue;
                var point=Cell(copy.Row,copy.Col)+Vector3.up*.088f;
                var tint=copy.Hostile ? Amber : Ice;
                Ring(point,.33f,.024f,Fade(tint,.76f),false);
                if (copy.TemporaryPart!=null) Star(point+Vector3.up*1.1f,.11f,Gold);
                if (SelectedId==copy.SourceId && (copy.Hostile ? enemies : units).TryGetValue(SelectedId,out var rig))
                    Line(point,rig.transform.position+Vector3.up*.12f,.032f,tint);
            }

            for(int r=0;r<sim.Rows;r++) for(int c=0;c<sim.Cols;c++)
            {
                var tile=sim.Cells[r,c];
                if (tile.Prion && tile.Chirality!=0)
                {
                    var dir=Vector3.right*tile.Chirality;
                    var at=Cell(r,c)+Vector3.up*.05f+Vector3.back*.33f;
                    for(int i=0;i<2;i++)
                        Chevron(at+dir*(.15f*i),dir,.123f,.035f,tile.Chirality<0 ? Mint : Ice);
                }
                if (tile.OutpostUntil<=sim.Time && tile.RustUntil<=sim.Time && tile.JamUntil<=sim.Time) continue;
                var pos=Cell(r,c)+Vector3.up*.14f;
                if (tile.JamUntil>sim.Time || tile.RustUntil>sim.Time)
                {
                    var tone=tile.RustUntil>sim.Time ? Gold : Warning;
                    for(int i=0;i<3;i++)
                    {
                        var a=pos+Vector3.right*(i-1)*.23f;
                        Line(a-Vector3.forward*.25f,a+Vector3.forward*.25f+Vector3.right*.13f,.05f,tone);
                    }
                }
                if (tile.OutpostUntil<=sim.Time) continue;
                pos+=Vector3.right*.4f;
                Line(pos-Vector3.forward*.38f,pos+Vector3.forward*.38f,.105f,Amber);
                for(int j=-1;j<=1;j++)
                {
                    var a=pos+Vector3.forward*.28f*j;
                    Line(a,a+Vector3.up*(j==0 ? .6f : .39f),.125f,Warning);
                }
                Star(pos+Vector3.up*.63f,.11f+.025f*Mathf.Sin(6*clock),Gold);
            }
            foreach(var body in sim.Corpses)
            {
                var p=Cell(body.Row,body.Col)+Vector3.up*.12f;
                var tint=sim.Cells[body.Row,body.Col].Prion ? Warning : body.Trace ? Violet : Amber;
                Ring(p,.278f,.046f,tint,false);
                for(int j=0;j<6;j++)
                {
                    var v=Quaternion.Euler(0,j*60,0)*Vector3.right;
                    Line(p+v*.24f,p+v*.36f+Vector3.up*.06f,.102f,tint);
                }
                Line(p-right*.105f-up*.105f,p+right*.105f+up*.105f,.048f,Color.white);
                Line(p-right*.105f+up*.105f,p+right*.105f-up*.105f,.048f,Color.white);
                if (body.Trace) Star(p+Vector3.up*.48f,.11f+.02f*Mathf.Sin(4*clock),tint);
            }
            foreach(var u in sim.Units)
            {
                if (!u.Alive || !units.TryGetValue(u.Id,out var rig)) continue;
                var p=rig.transform.position+Vector3.up*.104f;
                if (u.Overloaded || u.DormantUntil>sim.Time)
                {
                    float w=.38f+.06f*Mathf.Sin(5*clock);
                    Ring(p,w,.045f,u.Overloaded ? Warning : Gold,false);
                    var tip=p+Vector3.up*1.4f;
                    for(int side=-1;side<=1;side+=2)
                        Line(tip,tip+up*.15f+right*(side*.10f),.05f,Warning);
                }
                if (u.Fused || u.Exposure>=1)
                {
                    var tint=u.Fused ? u.Lock==2 ? Gold : u.Hand<0 ? Mint : Ice : Violet;
                    Ring(p,.325f,.032f,Fade(tint,.5f),false);
                }
                if (u.Jobs.Count>0)
                {
                    float amount=1-(float)u.Jobs[0].Remaining/Workshop.Seconds(u.Jobs[0].Product);
                    var a=p+Vector3.up*.25f-right*.3f;
                    Line(a,a+right*.6f,.079f,Dull); Line(a,a+right*.6f*amount,.046f,Gold);
                }
                if (u.Ability=="obs_gravity" || (u.Ability=="obs_curvature" && u.CurveDrain>=u.Def.MaxDrain))
                    Ring(p,.27f+.2f*Mathf.Repeat(-clock,1),.03f,Violet,false);
                if (u.Ability=="obs_space" && u.EnergyActive)
                    for(int sign=-1;sign<=1;sign+=2)
                        for(int i=0;i<3;i++)
                        {
                            var tip=p+Vector3.forward*sign*(.4f+Mathf.Repeat(i*.42f-clock*.52f,1.38f));
                            Chevron(tip,Vector3.back*sign,.14f,.04f,Fade(Ice,.67f));
                        }
            }
            foreach(var e in sim.Enemies)
            {
                if (!e.Alive) continue;
                var p=Cell(e.PosRow,e.ColF)+Vector3.up*.1f;
                if (e.TypeId=="capacitor" && sim.PredictBlast(e,out var hit))
                {
                    BlastWarning(e,hit.Row,hit.Col);
                    if (hit.Channel>0)
                        Chevron(Cell(hit.Row,hit.Col)+Vector3.up*(.76f+.08f*Mathf.Sin(10*clock)),Vector3.down,.28f,.06f,Warning);
                    if (hit.Reflected) BlastWarning(e,hit.MirrorRow,hit.MirrorCol,true);
                }
                if (e.ArmAt>0 || e.EatLeft>=0 || e.ExecuteLock>0)
                {
                    Ring(p,.38f+.12f*Mathf.Sin(12*clock),.038f,Warning,false);
                    var t=e.EatTarget ?? e.ExecuteTarget;
                    if (t!=null) Line(p+Vector3.up*.28f,Cell(t.Row,t.Col)+Vector3.up*.45f,.042f,Warning);
                }
                if (e.Gray) Ring(p,.39f,.053f,e.Hand<0 ? Lime : Ice,false);
                if (e.CorrosionEnd>sim.Time && e.Corrosion>0 && !e.Cloaked(sim.Time))
                {
                    // Two descending drops distinguish corrosion from a ground acid pool.
                    float fade=Mathf.Clamp01((float)(e.CorrosionEnd-sim.Time)*4);
                    for(int i=0;i<2;i++)
                    {
                        float t=Mathf.Repeat(clock*1.2f+e.Id*.13f+i*.5f,1);
                        var mid=p+right*(.27f+i*.12f)+Vector3.up*(.67f-.58f*t);
                        float r=(.039f+.025f*Mathf.Sin(t*Mathf.PI))*fade;
                        var x=right*r; var y=up*r;
                        Quad(mid-x,mid+y*2,mid+x,mid-y,Violet);
                        Quad(mid-x*.65f,mid+y*1.33f,mid+x*.65f,mid-y*.62f,Lime);
                    }
                }
                if (e.Captive!=0 && units.TryGetValue(e.Captive,out var captive) &&
                    enemies.TryGetValue(e.Id,out var parasite))
                {
                    var root=parasite.HitPoint;
                    var tip=captive.HitPoint;
                    if (e.GateShot==0) Tether(root,tip,.58f);
                    else if (sim.ReadRemoteGrip(e,out var entrance,out var exit))
                    {
                        // The portal arc already identifies the pair. Only the
                        // two local spans are occupied by the parasite.
                        Tether(root,Cell(entrance.Row,entrance.Col)+Vector3.up*.55f,.29f);
                        Tether(Cell(exit.Row,exit.Col)+Vector3.up*.55f,tip,.29f);
                    }
                }
                if (e.DivisionAt>0)
                {
                    float gap=.06f+.22f*(1-Mathf.Clamp01((float)(e.DivisionAt-sim.Time)*2));
                    Ring(p+right*gap,.16f,.035f,Warning,false);
                    Ring(p-right*gap,.16f,.035f,Warning,false);
                }
                if (e.RallyUntil>sim.Time && e.Row!=e.RallyLane)
                    Chevron(p+Vector3.up*.45f,Vector3.forward*(e.RallyLane<e.Row ? 1 : -1),.17f,.035f,Amber);
                if (e.Cloaked(sim.Time)) Ring(p,.3f,.026f,Fade(Violet,.35f),false);
            }
        }

        void Tether(Vector3 root,Vector3 tip,float bow)
        {
            // Route the tether around the silhouettes, below the health bars.
            var side=Vector3.Cross(Vector3.up,tip-root);
            if (side.sqrMagnitude<.01f) side=Vector3.right;
            var arc=side.normalized*(bow+.05f*Mathf.Sin(5*clock))+Vector3.up*.06f;
            Vector3 Point(float t) => Vector3.Lerp(root,tip,t)+arc*(4*t*(1-t));
            var from=root;
            for(int segment=1;segment<=8;segment++)
            {
                var to=Point(segment*.125f);
                Line(from,to,.043f,Warning);
                from=to;
            }
            Star(Point(Mathf.Repeat(clock*1.1f,1)),.085f,Gold);
        }

        void BlastWarning(CanonicalEnemy e,int row,double col,bool reflected=false)
        {
            sim.BlastArea(row,col,CanonicalSimulation.BlastRadius(e),out int north,out int west,out int south,out int east);
            if (north>south || west>east) return;
            Vector3 Corner(double r,double c) => Cell(r,c)+Vector3.up*.097f;
            double pad=reflected ? .40 : .46;
            var a=Corner(north-pad,west-pad);
            var b=Corner(north-pad,east+pad);
            var c=Corner(south+pad,east+pad);
            var d=Corner(south+pad,west-pad);
            if (reflected)
            {
                void Dashes(Vector3 start,Vector3 end)
                {
                    int n=Mathf.Max(2,Mathf.RoundToInt((end-start).magnitude*4));
                    for(int i=0;i<n;i++)
                        Line(Vector3.Lerp(start,end,(float)i/n),Vector3.Lerp(start,end,(i+.62f)/n),.038f,Violet);
                }
                Dashes(a,b); Dashes(b,c); Dashes(c,d); Dashes(d,a);
                var center=Cell(row,col)+Vector3.up*.13f;
                Ring(center,.23f,.032f,Violet,false);
                Ring(center,.13f,.021f,Ice,false);
                return;
            }
            var color=Fade(Warning,.73f+.22f*Mathf.Sin(12*clock));
            Line(a,b,.041f,color); Line(b,c,.041f,color);
            Line(c,d,.041f,color); Line(d,a,.041f,color);
        }

        void FieldBurst(Burst b,float t)
        {
            var cue=b.cue;
            var typ=cue.Type;
            Color color=typ==BattleCueType.Vine || typ==BattleCueType.Cleanse ? Mint :
                typ==BattleCueType.Mutate || typ==BattleCueType.Mirror ? Violet :
                typ==BattleCueType.Gate || typ==BattleCueType.Resist ? Ice :
                typ==BattleCueType.Alert || typ==BattleCueType.Inherit ? Warning : Amber;
            var point=b.end; float f=1-t;
            if (typ==BattleCueType.Cleanse || typ==BattleCueType.Remains)
            {
                var p=new Vector3(point.x,.09f,point.z);
                Ring(p,.06f+.44f*t,.064f*f,color,false);
                for(int i=0;i<b.sparks;i++)
                {
                    var pos=p+Quaternion.Euler(0,i*51,0)*Vector3.right*.3f+Vector3.up*(t*(i%3+2)*.19f);
                    Star(pos,.052f*f,color);
                }
                return;
            }
            if (typ==BattleCueType.Devour || typ==BattleCueType.Inherit || typ==BattleCueType.Vine && !cue.ThroughGate)
            {
                float s=typ==BattleCueType.Vine ? t : 1-t;
                var start=b.origin;
                for(int i=1;i<=9;i++)
                {
                    float x=i/9f;
                    var pos=Vector3.Lerp(b.origin,point,x)+up*Mathf.Sin(x*Mathf.PI)*.2f+
                        right*Mathf.Sin(x*Mathf.PI*4)*.05f;
                    Line(start,pos,.042f*f,Fade(color,.75f));
                    if (Mathf.Abs(x-s)<.16f) Star(pos,.066f,color);
                    start=pos;
                }
            }
            if (typ==BattleCueType.Mirror && Projections!=null && Projections.TryGetValue(cue.Source,out var rig))
                Line(rig.HitPoint,point,.048f*f,Ice);
            if (typ==BattleCueType.Alert) Chevron(point+Vector3.up*(.88f+.24f*f),Vector3.down,.28f,.055f,color);
            if (typ==BattleCueType.Gate || typ==BattleCueType.Vine && cue.ThroughGate)
            {
                if (cue.ThroughGate)
                {
                    Line(b.origin,new Vector3((float)cue.AimX,.55f,(float)cue.AimZ),.052f*f,Fade(color,.68f));
                    Line(new Vector3(cue.ExitX,.55f,cue.ExitZ),point,.052f*f,Fade(color,.68f));
                }
                else Line(b.origin,point,.084f*f,Fade(color,.61f));
            }
            if (typ==BattleCueType.Mutate)
                for(int i=0;i<3;i++) Ring(point+Vector3.up*(t+i*.2f-.3f),.35f,.05f*f,color,false);
            Ring(point,.09f+.37f*t,.04f*f,color,true);
            Star(point,.105f*f,color);
        }
    }
}
