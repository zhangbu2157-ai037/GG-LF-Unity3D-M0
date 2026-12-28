using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;

namespace GeneGearView
{
    internal sealed partial class BattleEffects3D
    {
        struct Flash
        {
            public SpatialEvent cue;
            public float start;
        }

        struct Trace
        {
            public Vector3 point;
            public float start;
            public bool heavy;
        }

        public Dictionary<int,ModelRig3D> Projections;
        List<Flash> flashes;
        List<Trace> traces;
        Transform labRoot;
        TextMesh labelA, labelB;
        int numberA, numberB;
        Dictionary<int,TextMesh> massLabels;
        Dictionary<int,Vector3> massAnchors;
        List<Rect> statusBounds;
        Camera statusCamera;
        Material lettering;
        Font font;
        float traceTime;
        static readonly Color Amber = new Color(1,.56f,.12f);
        static readonly Color Violet = new Color(.79f,.5f,1);
        static readonly Color Warning = new Color(1,.33f,.22f);
        static readonly Color Dull = new Color(.55f,.66f,.71f);
        static Color Fade(Color c,float alpha) => new Color(c.r,c.g,c.b,alpha);

        void InitSpatialEffects(Transform parent)
        {
            flashes = new List<Flash>();
            traces = new List<Trace>();
            labRoot = parent;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lettering = new Material(font.material) { renderQueue=3005 };
            massLabels = new Dictionary<int,TextMesh>();
            massAnchors = new Dictionary<int,Vector3>();
            statusBounds = new List<Rect>();
            if (sim.Lab==null) return;
            labelA = NewBadge("Gate A");
            labelB = NewBadge("Gate B");
            sim.Lab.Presented += QueueFlash;
        }

        void QueueFlash(SpatialEvent evt) => flashes.Add(new Flash { cue=evt, start=clock });

        void DisposeSpatialEffects()
        {
            if (sim.Lab!=null) sim.Lab.Presented -= QueueFlash;
            Object.Destroy(lettering);
        }

        public void BeginMassLabels(Camera camera)
        {
            statusCamera = camera;
            massAnchors.Clear();
            statusBounds.Clear();
        }

        // The field intentionally gathers enemies into the same lane. Reserve screen space for
        // their bars, mass tags and marks together without moving the actors or their hit boxes.
        public Vector3 ReserveStatus(int id,bool enemy,Vector3 world)
        {
            if (!statusCamera) return world;
            var point = statusCamera.WorldToScreenPoint(world);
            if (enemy) point.z -= .84f;
            float scale = statusCamera.pixelHeight / (2*point.z*Mathf.Tan(.5f*statusCamera.fieldOfView*Mathf.Deg2Rad));
            var box = new Rect(point.x-.45f*scale,point.y-.065f*scale,.9f*scale,(enemy ? .42f : .19f)*scale);
            if (enemy)
            {
                for (int i=0;i<statusBounds.Count;i++)
                {
                    var occupied = statusBounds[i];
                    if (!box.Overlaps(occupied)) continue;
                    box.y = occupied.yMax + 1;
                    i = -1;
                }
                point.y = box.y+.065f*scale;
                world = statusCamera.ScreenToWorldPoint(point);
                massAnchors[id] = world;
            }
            statusBounds.Add(box);
            return world;
        }

        TextMesh NewBadge(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(labRoot,false);
            var text = go.AddComponent<TextMesh>();
            text.font = font;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 54;
            text.fontStyle = FontStyle.Bold;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lettering;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return text;
        }

        void Badge(TextMesh badge,Vector3 at,Color color,bool small)
        {
            var x = right*(small ? .19f : .34f);
            var y = up*(small ? .105f : .14f);
            if (!small) at -= forward*.2f;
            Quad(at-x-y,at-x+y,at+x+y,at+x-y,new Color(.015f,.045f,.08f,.95f));
            Line(at-x-y,at+x-y,small ? .018f : .027f,color);
            badge.transform.SetPositionAndRotation(at-forward*.01f,Quaternion.LookRotation(forward,up));
            badge.characterSize = small ? .031f : .043f;
            badge.color = color;
        }

        void DrawSpatialEffects(float dt)
        {
            var lab = sim.Lab;
            if (lab.FieldReady) Field(lab,dt);
            if (lab.MirrorReady && lab.Anchor != null) Mirror(lab);
            Color tint = lab.Linked ? Ice : lab.State == LinkState.NoPower ? Warning :
                lab.State == LinkState.Unpaired ? Amber : Dull;
            if (lab.Paired)
            {
                var a = Cell(lab.A.Row,lab.A.Col);
                var b = Cell(lab.B.Row,lab.B.Col);
                for (int i=0;i<24;i++)
                {
                    float t = (i+(lab.Linked ? Mathf.Repeat(clock*2,1) : 0))/24;
                    Line(Arc(a,b,t),Arc(a,b,t+.021f),.029f,Fade(tint,lab.Linked ? .72f : .24f));
                }
            }
            Portal(lab.A,labelA,tint,lab.Linked);
            Portal(lab.B,labelB,tint,lab.Linked);
            for (int i=flashes.Count-1;i>=0;i--)
            {
                var cue = flashes[i].cue;
                float life = cue.Kind == SpatialEventKind.Transit ? .62f :
                    cue.Kind == SpatialEventKind.MirrorShot ? .23f : .44f;
                float age = (clock-flashes[i].start)/life;
                if (age >= 1) flashes.RemoveAt(i);
                else Pulse(cue,age);
            }
        }

        static Vector3 Arc(Vector3 a,Vector3 b,float t)
        {
            float arch = 4*t*(1-t);
            return Vector3.Lerp(a,b,t) + Vector3.up*(.12f+.35f*arch) +
                Vector3.right*(Mathf.Min(.85f,Mathf.Abs(a.z-b.z)*.21f)*arch);
        }

        void Chevron(Vector3 tip,Vector3 direction,float length,float width,Color tint)
        {
            // An overhead alert points straight down. Its two wings have to
            // spread across the camera instead of collapsing onto the stem.
            var side = Vector3.Cross(direction,Vector3.up);
            var wing = (side.sqrMagnitude<1e-6f ? right : side)*(.68f*length);
            Line(tip,tip-direction*length+wing,width,tint);
            Line(tip,tip-direction*length-wing,width,tint);
        }

        void Portal(EdgePortal port,TextMesh label,Color color,bool open)
        {
            if (label.gameObject.activeSelf != port.Present) label.gameObject.SetActive(port.Present);
            if (!port.Present) return;
            var center = Cell(port.Row,port.Col) + Vector3.up*.05f;
            var normal = new Vector3(port.NormalCol,0,-port.NormalRow);
            var along = Vector3.Cross(normal,Vector3.up);
            var edge = along*.49f;
            Line(center-edge,center+edge,.125f,Fade(color,.32f));
            Line(center-edge,center+edge,.052f,color);
            for (int side=-1;side<=1;side+=2)
            {
                var basePoint = center+edge*side;
                Line(basePoint,basePoint+normal*.12f,.065f,Color.white);
                Line(basePoint,basePoint+Vector3.up*.21f,.067f,color);
            }
            if (open)
            {
                float beat = Mathf.Repeat(clock*.76f,1);
                bool outward=port.Flow==GateFlow.Exit;
                if(outward) beat=1-beat;
                for (int n=0;n<2;n++)
                    Chevron(center+normal*(.56f-.22f*beat-.18f*n),outward ? normal : -normal,.14f,.046f,Fade(color,.9f-.32f*n));
            }
            // A pair of luminous ribs straddles the exact grid boundary. The thin veil
            // between them remains visible even when looking along the plane of the door.
            var top = Vector3.up*(open ? .99f : .38f);
            Vector3 last = center+edge;
            for (int i=1;i<=24;i++)
            {
                float angle = Mathf.PI*i/24;
                var point = center+edge*Mathf.Cos(angle)+top*Mathf.Sin(angle);
                var thickness = normal*.084f;
                Quad(last-thickness,last+thickness,point+thickness,point-thickness,Fade(color,open ? .26f : .1f));
                Line(last,point,.065f,Fade(color,.46f));
                Line(last+thickness,point+thickness,.027f,color);
                Line(last-thickness,point-thickness,.018f,open ? Color.white : color);
                last = point;
            }
            if (open)
                for (int i=0;i<5;i++)
                {
                    float t = Mathf.Repeat(i*.2f+clock*.55f,1);
                    var centerY = center + top*t;
                    var half = edge*Mathf.Sqrt(1-t*t);
                    Line(centerY-half,centerY+half,.025f,Fade(color,.38f));
                }
            var tag = center + Vector3.up*1.65f + normal*.24f;
            if (port.Edge==CellEdge.South && port.Node.HasSideGates)
            {
                // The front arch projects onto the turret itself. Set its number
                // below the threshold and leave an arriving unit visible.
                tag=center-up*.38f-forward*1.2f;
                if (sim.UnitAtCell(port.Node.Row+1,port.Node.Col)!=null)
                    tag+=right*(port.Node.Col<sim.Cols/2 ? -.62f : .62f);
                Line(center,tag+up*.13f,.018f,Fade(color,.75f));
            }
            else if (port.Node.Row == sim.Rows-1)
            {
                tag = center - up*.72f - forward*1.1f;
                Line(center+Vector3.back*.4f,tag+up*.13f,.018f,Fade(color,.75f));
            }
            if (port == sim.Lab?.A && numberA != port.Number)
            {
                numberA = port.Number;
                label.text = "A #"+numberA;
            }
            if (port == sim.Lab?.B && numberB != port.Number)
            {
                numberB = port.Number;
                label.text = "B #"+numberB;
            }
            Badge(label,tag,color,false);
        }

        void Mirror(SpatialLab lab)
        {
            bool liveMirror = lab.Reflecting;
            var rail = liveMirror ? Violet : lab.MirrorTripped ? Warning : Dull;
            var a = Cell(lab.MirrorRow,lab.MirrorStart-.48)+Vector3.up*.042f;
            var b = Cell(lab.MirrorRow,lab.MirrorEnd+.48)+Vector3.up*.042f;
            var top = Vector3.up*(liveMirror ? .32f : .06f);
            Line(a,b,.066f,rail);
            if (!liveMirror) return;
            Quad(a,b,b+top,a+top,Fade(rail,.16f));
            Line(a+top,b+top,.021f,Fade(rail,.78f));
            float sweep = Mathf.PingPong(clock*.36f,1);
            for (int i=0;i<34;i++)
            {
                float t = i/33f;
                var p = Vector3.Lerp(a,b,t);
                float k = Mathf.Max(0,1-Mathf.Abs(t-sweep)*7);
                Line(p,p+top*(.55f+.8f*k),.018f,Fade(rail,.27f+.64f*k));
            }
            foreach (var image in lab.Images)
            {
                var sources = image.Hostile ? enemies : units;
                if (!sources.TryGetValue(image.SourceId,out var source) ||
                    !Projections.TryGetValue(image.SourceId,out var rig)) continue;
                var color = image.Hostile ? Amber : Ice;
                bool selected = SelectedId == image.SourceId;
                var start = source.transform.position + Vector3.up*.17f;
                var end = rig.transform.position + Vector3.up*.07f;
                Ring(end,.34f,.032f,color,false);
                if (selected) Ring(end,.405f,.028f,Gold,false);
                // Route the visible tether around the bodies, through the mirror plane.
                Vector3 Tether(float t) => Vector3.Lerp(start,end,t) +
                    (image.Hostile ? Vector3.right : Vector3.left)*(.52f*4*t*(1-t));
                for (int k=0;k<9;k++)
                {
                    float t = (k+Mathf.Repeat(clock*3f,1))/9;
                    Line(Tether(t),Tether(Mathf.Min(1,t+.07f)),selected ? .056f : .034f,Fade(color,selected ? 1 : .93f));
                }
                Star(Tether(.5f),selected ? .105f : .07f,color);
            }
        }

        void Field(SpatialLab lab,float dt)
        {
            if (lab.Pulling)
            {
                var center = Cell(lab.Collector.Row,lab.Collector.Col) + Vector3.up*.048f;
                Ring(center,.53f,.035f,Mint,false);
                for (int row=0;row<sim.Rows;row++)
                    for (int col=0;col<sim.Cols;col++)
                    {
                        sim.FieldAcceleration(row,col,1,out var dr,out var dc);
                        var pull = new Vector3((float)dc,0,-(float)dr);
                        if (pull.sqrMagnitude < .001f) continue;
                        var dir = pull.normalized;
                        var p = Cell(row,col) + Vector3.up*.045f;
                        float size = Mathf.Clamp(pull.magnitude*.06f,.12f,.39f);
                        float flow = Mathf.Repeat(clock*.55f+Mathf.Abs(lab.Collector.Row-row)*.5f,1);
                        var tip = p + dir*(size*.5f+.22f*(flow-.5f));
                        var color = Fade(Mint,.46f+.35f*Mathf.Sin(flow*Mathf.PI));
                        Line(tip-dir*size,tip,.025f,color);
                        Chevron(tip,dir,.105f,.038f,color);
                    }
            }

            // Short exposure of actual positions, including momentum after a field is turned off.
            expired.Clear();
            foreach (var id in massLabels.Keys) if (!enemies.ContainsKey(id)) expired.Add(id);
            foreach (var id in expired)
            {
                Object.Destroy(massLabels[id].gameObject);
                massLabels.Remove(id);
            }
            traceTime -= dt;
            for (int i=traces.Count-1;i>=0;i--)
            {
                var sample = traces[i];
                float fade = 1-(clock-sample.start)/1.65f;
                if (fade <= 0) { traces.RemoveAt(i); continue; }
                var color = sample.heavy ? Amber : Ice;
                var size = sample.heavy ? .042f : .032f;
                var x = right*(size*fade);
                Line(sample.point-x,sample.point+x,2*size*fade,Fade(color,fade*.84f));
            }
            foreach (var enemy in sim.Enemies)
            {
                if (!enemy.Alive || !enemies.TryGetValue(enemy.Id,out var rig)) continue;
                bool heavy = enemy.Mass > 1;
                var p = rig.transform.position;
                if (!massLabels.TryGetValue(enemy.Id,out var badge))
                {
                    badge = NewBadge("Mass "+enemy.Id);
                    badge.text = heavy ? "M3" : "M1";
                    massLabels.Add(enemy.Id,badge);
                }
                if (massAnchors.TryGetValue(enemy.Id,out var at))
                    Badge(badge,at-right*.225f+up*.19f,heavy ? Amber : Ice,true);
                if (traceTime <= 0 && dt > 0)
                    traces.Add(new Trace { point=p+Vector3.up*.062f, start=clock, heavy=heavy });
            }
            if (traceTime <= 0) traceTime = .08f;
        }

        void Pulse(SpatialEvent cue,float t)
        {
            var a = Cell(cue.Row,cue.Col);
            var b = Cell(cue.EndRow,cue.EndCol);
            float k = 1-t;
            if (cue.Kind == SpatialEventKind.Transit)
            {
                Star(Arc(a,b,t),.22f*k+.09f,Ice);
                for (int n=0;n<2;n++)
                {
                    var pos = (n == 0 ? a : b) + Vector3.up*.43f;
                    Ring(pos,.14f+.62f*t,.087f*k,Ice,true);
                    Ring(pos,.16f+.45f*t,.027f*k,Color.white,true);
                }
                return;
            }
            a += Vector3.up*.46f;
            b += Vector3.up*.4f;
            if (cue.Kind == SpatialEventKind.MirrorShot || cue.Kind == SpatialEventKind.MirrorStrike)
            {
                Color hue = cue.Kind == SpatialEventKind.MirrorShot ? Ice : Amber;
                Line(a,b,.13f*k,Fade(hue,.32f));
                Line(a,b,.051f*k,hue);
                Line(a,b,.021f*k,Color.white);
                Star(b,.18f*k,hue);
                return;
            }
            Color tint = cue.Kind == SpatialEventKind.Shutdown ? Warning :
                cue.Kind == SpatialEventKind.ImageLost ? Ice : Amber;
            if (cue.Kind != SpatialEventKind.Shutdown) Line(a,b,.099f*k,tint);
            for (int n=0;n<2;n++)
            {
                var p = n == 0 ? a : b;
                Ring(p,.61f*t,.075f*k,tint,true);
                for (int i=0;i<8;i++)
                {
                    float angle = i*Mathf.PI*.25f;
                    var dir = right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    var at = p+dir*(.23f+.43f*t)-Vector3.up*(t*t*.27f);
                    Line(at,at+dir*(.17f*k),.047f*k,tint);
                }
            }
        }
    }
}
