using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

namespace GeneGearView
{
    // Shared geometry for bursts and markers, with one coherent 2D field for all radiation waves.
    internal sealed partial class BattleEffects3D
    {
        readonly CanonicalSimulation sim;
        readonly Dictionary<int, ModelRig3D> units, enemies;
        readonly Mesh mesh;
        readonly Material material;
        readonly FlightModels flight;

        // Reuse a renderer per visible object, and one material for all four mesh types.
        // Children carry neither colliders nor simulation state. A paused view reuses
        // its exact clock, projectile distances and pickup positions.
        sealed class FlightModels
        {
            readonly List<MeshFilter> pool = new List<MeshFilter>();
            readonly Transform parent;
            readonly Material finish;
            int previous, count;
            Mesh cell, seed, round, blight;

            public FlightModels(Transform root)
            {
                parent=root;
                var shader=Resources.Load<Shader>("UnitPalette");
                if (shader && shader.isSupported) finish=new Material(shader) { enableInstancing=true };
            }

            public void Dispose()
            {
                if (finish) Object.Destroy(finish);
            }

            public void Cell(Vector3 position,float phase)
            {
                Show(Load(ref cell,"mote"),position,Quaternion.Euler(16,phase,8));
            }

            public void Shot(Vector3 position,Vector3 direction,float travel,bool organic,bool corrupted)
            {
                var mesh=corrupted ? Load(ref blight,"blight") :
                    organic ? Load(ref seed,"seed") : Load(ref round,"round");
                var aim=direction.sqrMagnitude>.00001f ? Quaternion.LookRotation(direction) : Quaternion.identity;
                Show(mesh,position,aim*Quaternion.AngleAxis(travel*186,Vector3.forward));
            }

            static Mesh Load(ref Mesh mesh,string name)
            {
                if (!mesh) mesh=BlenderLibrary.Prop(name);
                return mesh;
            }

            void Show(Mesh mesh,Vector3 position,Quaternion rotation)
            {
                if (!mesh || !finish) return;
                if (count==pool.Count)
                {
                    var go=new GameObject("In flight");
                    go.transform.SetParent(parent,false);
                    pool.Add(go.AddComponent<MeshFilter>());
                    var renderer=go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=finish;
                    renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var f=pool[count++];
                if (f.sharedMesh!=mesh) f.sharedMesh=mesh;
                f.transform.SetPositionAndRotation(position,rotation);
                if (count>previous) f.gameObject.SetActive(true);
            }

            public void EndFrame()
            {
                for (int i=count;i<previous;i++) pool[i].gameObject.SetActive(false);
                previous=count;
                count=0;
            }
        }
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> accents = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> indices = new List<int>();
        readonly List<BattleCue> pending = new List<BattleCue>();
        struct Burst
        {
            public BattleCue cue;
            public Vector3 origin, end;
            public float age;
            public int sparks;
        }
        readonly List<Burst> bursts = new List<Burst>();
        readonly Dictionary<int, Vector3> origins = new Dictionary<int, Vector3>();
        readonly Dictionary<int, Vector3> positions = new Dictionary<int, Vector3>();
        readonly HashSet<int> live = new HashSet<int>();
        readonly List<int> expired = new List<int>();
        static readonly Color Gold = new Color(1,.59f,.14f);
        static readonly Color Lime = new Color(.57f,1,.19f);
        static readonly Color Ice = new Color(.19f,.88f,1);
        static readonly Color Laser = new Color(.91f,.34f,1);
        static readonly Color Acid = new Color(.84f,1,.06f);
        static readonly Color Mint = new Color(.16f,1,.64f);
        Vector3 right, up, forward;
        float clock;
        bool compactRings;

        // Keep every hit, muzzle flash, projectile, hostile boundary and interaction marker.
        // Only secondary sparks share a budget. Reserve slots for their entire lifetime to
        // prevent a paused burst or a burst underneath a new volley from changing shape.
        static int ExtraSparks(BattleCueType type) =>
            type == BattleCueType.Launch || type == BattleCueType.Impact ||
            type == BattleCueType.Beam || type == BattleCueType.Pulse ||
            type == BattleCueType.Remains || type == BattleCueType.Cleanse ? 7 :
            type == BattleCueType.Acid ? 4 : 0;
        public int SelectedId = -1;
        public IReadOnlyList<int> Squad;
        public bool SelectedEnemy, Pinned;
        readonly RadiationField2D radiation;
        public bool RippleRows, RippleCols;
        public float RiseTime;

        void DrawWake(Vector3 outward, Vector3 along, float extent, float length)
        {
            // Water is y=-.58. Two broken crests fan out when the new rock clears the surface.
            for (int crest = 0; crest < 2; crest++)
            {
                float t = (RiseTime-.6f-crest*.23f)/1.05f;
                if (t <= 0 || t >= 1) continue;
                float fade = Mathf.Sin(t*Mathf.PI);
                int count = Mathf.CeilToInt(length*10);
                var start = Vector3.down*.54f+outward*(extent+.39f+.88f*t)-along*(length*.5f);
                var previous = start;
                for (int i = 1; i <= count; i++)
                {
                    float phase = i*.55f + 8*t;
                    var point = start + along*(length*i/count) + outward*(.048f*Mathf.Sin(phase));
                    if (Mathf.Sin(phase*.7f) > -.68f)
                        Line(previous,point,.036f*fade,new Color(.57f,.94f,.86f,.73f*fade));
                    previous = point;
                }
            }
        }
        public BattleEffects3D(Transform parent, CanonicalSimulation state,
            Dictionary<int, ModelRig3D> friend, Dictionary<int, ModelRig3D> foe)
        {
            sim = state; units = friend; enemies = foe;
            radiation = new RadiationField2D(parent);
            var obj = new GameObject("Battle effects");
            obj.transform.SetParent(parent, false);
            flight = new FlightModels(obj.transform);
            mesh = new Mesh { name = "Battle effects", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("FieldInk"));
            material.mainTexture = Resources.Load<Texture2D>("Art/FlareMasks");
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            sim.Presented += Queue;
            if (sim.Lab!=null || sim.Modern) InitSpatialEffects(parent);
        }

        // A fuse can cross the board and die between two renders. ViewState already
        // discarded it, but the last visible rig still plays its retirement pose.
        readonly List<int> detonations = new List<int>();
        void Queue(BattleCue cue)
        {
            if (cue.EnemySource && !cue.FromImage && cue.BlastRadius>0) detonations.Add(pending.Count);
            pending.Add(cue);
        }

        internal void PlaceDetonations()
        {
            foreach (int index in detonations)
            {
                var cue=pending[index];
                if (enemies.TryGetValue(cue.Source,out var model))
                    model.transform.position=new Vector3((float)cue.X,0f,(float)cue.Z);
            }
            detonations.Clear();
        }
        public void Dispose()
        {
            sim.Presented -= Queue;
            if (sim.Lab!=null || sim.Modern) DisposeSpatialEffects();
            radiation.Dispose();
            flight.Dispose();
            Object.Destroy(mesh);
            Object.Destroy(material);
        }

        Vector3 Cell(double row, double col) => ViewState.CellToWorld(row, col, sim.Rows, sim.Cols);
        Vector3 Mote(CanonicalMote m) => Cell(m.Row,m.ColF) +
            Vector3.up * (1.38f + .1f * Mathf.Sin((float)m.Phase + clock * 2.6f));

        public int PickMote(Camera camera, Vector2 from, Vector2 to, bool touch)
        {
            if (!camera) return -1;
            float radius = Mathf.Max(18, Screen.height * .033f) * (touch ? 1.35f : 1f);
            float closest = radius * radius;
            Vector2 delta = to - from;
            float lengthSq = delta.sqrMagnitude;
            int id = -1;
            foreach (var m in sim.Motes)
            {
                var screen = camera.WorldToScreenPoint(Mote(m));
                Vector2 offset = (Vector2)screen - from;
                float t = lengthSq > 0 ? Mathf.Clamp01(Vector2.Dot(offset,delta)/lengthSq) : 0;
                float distance = (offset - t*delta).sqrMagnitude;
                if (screen.z > 0 && distance < closest) { id = m.Id; closest = distance; }
            }
            return id;
        }

        // xy sample the Blender masks, z selects the stroke without changing materials.
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, int shape=0)
        {
            int n = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            accents.Add(new Vector3(0,0,shape)); accents.Add(new Vector3(1,0,shape));
            accents.Add(new Vector3(1,1,shape)); accents.Add(new Vector3(0,1,shape));
            Color32 tint = color;
            for (int k = 0; k < 4; k++) colors.Add(tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        void Line(Vector3 a, Vector3 b, float width, Color c)
        {
            var side = Vector3.Cross(b-a, forward).normalized * (width * .5f);
            Quad(a-side,a+side,b+side,b-side,c,1);
        }

        void Star(Vector3 p, float r, Color c)
        {
            Vector3 x = right*(r*1.52f), y = up*(r*1.52f);
            Quad(p-x,p+y,p+x,p-y,c,2);
            Quad(p-x*.45f,p+y*.74f,p+x*.45f,p-y*.74f,Color.white,3);
        }

        void Ring(Vector3 p, float radius, float width, Color c, bool upright, float noise = 0)
        {
            Vector3 x = upright ? right : Vector3.right, y = upright ? up : Vector3.forward;
            Vector3 prev = p + x * radius;
            int count = compactRings ? (upright ? 12 : 24) : (upright ? 24 : 48);
            for (int i = 1; i <= count; i++)
            {
                float a = i * (2 * Mathf.PI / count);
                var next = p + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radius;
                if (i < count && noise > 0)
                    next += Vector3.up * noise * Mathf.Sin(i * 7.73f + clock * 32);
                Line(prev,next,width,c);
                prev = next;
            }
        }

        static float Lifetime(BattleCueType type) =>
            type == BattleCueType.NodeHit ? .18f :
            type == BattleCueType.Heal || type == BattleCueType.Shield ? .52f :
            type>=BattleCueType.Remains ? .53f : type == BattleCueType.Acid ? .32f : .22f;

        void DrawLink(Burst b, float t)
        {
            float fade = 1-t;
            var from = b.origin;
            var to = b.end;
            switch (b.cue.Type)
            {
                case BattleCueType.Arc:
                case BattleCueType.Acid:
                    // Hits are instantaneous. Show the full path immediately, then fade the trail.
                    bool arc = b.cue.Type == BattleCueType.Arc;
                    Color tint = arc ? Ice : Acid;
                    tint.a = fade;
                    var last = from;
                    bool gate = !arc && b.cue.ThroughGate;
                    var entrance = new Vector3((float)b.cue.AimX,.55f,(float)b.cue.AimZ);
                    var exit = new Vector3(b.cue.ExitX,.55f,b.cue.ExitZ);
                    var shift = new Vector3((float)(b.cue.X-b.cue.AimX),0,(float)(b.cue.Z-b.cue.AimZ));
                    if (gate)
                    {
                        Ring(entrance,.16f,.035f,Ice,true);
                        Ring(exit,.16f,.035f,Ice,true);
                    }
                    for (int i=1; i<=8; i++)
                    {
                        float u = gate ? ((i-1)%4+1)*.25f : i*.125f;
                        if (gate && i==5) last=exit;
                        var p = gate ? (i<=4 ? Vector3.Lerp(from,entrance,u) : Vector3.Lerp(exit,to,u)) :
                            Vector3.Lerp(from,to,u);
                        if (!gate && !arc) p+=shift*(u*u-u);
                        if (i < 8)
                            p += arc ? up*(.085f*Mathf.Sin(i*17+b.cue.Target+Mathf.Floor(t*5))) +
                                right*(.046f*Mathf.Cos(i*11+b.cue.Source)) : Vector3.up*(1.48f*u*(1-u));
                        Line(last,p,(arc ? .064f : .087f)*fade,tint);
                        if (arc) Line(last,p,.021f*fade,Color.white);
                        else if (i%2 == 0 && i/2<=b.sparks) Star(p-Vector3.up*t*.14f,.065f*fade,tint);
                        last = p;
                    }
                    Star(to,.17f*fade,tint);
                    break;
                case BattleCueType.Pierce:
                    Line(from,to,.044f*fade,Gold);
                    Line(from,to,.019f*fade,Color.white);
                    Ring(to,.075f+.17f*t,.036f*fade,Gold,true);
                    Star(to,.16f*fade,Gold);
                    break;
                case BattleCueType.Heal:
                    var center = to+Vector3.up*(.30f+.58f*t);
                    var green = Mint;
                    green.a = Mathf.Clamp01(fade*2);
                    Line(center-right*.15f,center+right*.15f,.09f,green);
                    Line(center-up*.15f,center+up*.15f,.09f,green);
                    Ring(center,.22f,.024f*fade,green,true);
                    break;
                case BattleCueType.Shield:
                    Line(from,to,.036f*fade,new Color(.36f,.8f,1,.55f*fade));
                    var edge = to + up*(.35f+.12f*t);
                    for (int i=1; i<=6; i++)
                    {
                        float angle = i*Mathf.PI/3;
                        var p = to+(up*Mathf.Cos(angle)+right*Mathf.Sin(angle))*(.35f+.12f*t);
                        Line(edge,p,.048f*fade,Ice);
                        edge = p;
                    }
                    break;
            }
        }

        void DrawBurst(Burst b)
        {
            var cue = b.cue;
            float t = b.age / Lifetime(cue.Type);
            if (cue.Type==BattleCueType.NodeHit)
            {
                Star(b.end,.138f*(1-t),Ice);
                return;
            }
            if (cue.Type>=BattleCueType.Remains) { FieldBurst(b,t); return; }
            if (cue.Type == BattleCueType.Arc || cue.Type == BattleCueType.Pierce ||
                cue.Type == BattleCueType.Shield || cue.Type == BattleCueType.Heal || cue.Type == BattleCueType.Acid)
            {
                DrawLink(b,t);
                return;
            }
            bool organic = GameData.Card(cue.Card)?.Faction == "plant";
            Color c = organic ? Lime : Gold;
            var at = b.origin;
            if (cue.Type == BattleCueType.Beam)
            {
                at = b.end;
                c = cue.Hostile ? RustBeam : Laser;
                if (!cue.FromImage && (cue.EnemySource ? enemies : units).TryGetValue(cue.Source, out var rig)) b.origin = rig.Emitter(cue.Card);
                Line(b.origin,at,.13f*(1-t),new Color(.72f,.15f,1,.4f));
                Line(b.origin,at,.055f*(1-t),c);
                Line(b.origin,at,.024f*(1-t),Color.white);
                Star(b.origin,.14f*(1-t),c);
            }
            else if (cue.Type == BattleCueType.Pulse)
            {
                if (cue.BlastRadius>0)
                {
                    // The enemy may have crossed a gate and disappeared since its last pose.
                    at=b.end;
                    var center=at-Vector3.up*.45f;
                    float radius=(cue.BlastRadius+.5f)*(1-(1-t)*(1-t));
                    if (cue.FromImage)
                    {
                        Ring(center,radius,.046f*(1-t),Fade(Violet,1-t),false);
                        Ring(center,radius*.75f,.022f*(1-t),Fade(Ice,1-t),false);
                    }
                    else
                    {
                        Ring(center,radius,.10f*(1-t),Fade(Warning,1-t),false);
                        Line(center,at+Vector3.up*(.45f*t),.24f*(1-t),Fade(Gold,1-t));
                    }
                }
                else
                {
                    c = Ice;
                    Line(at,b.end-Vector3.up*.45f,.065f*(1-t),c);
                }
            }
            else if (cue.Type == BattleCueType.Impact) at = b.end;
            else if (cue.Type == BattleCueType.Launch && !organic)
            {
                if ((cue.EnemySource ? enemies : units).TryGetValue(cue.Source, out var gun)) at = gun.Emitter(cue.Card);
                var dir=new Vector3((float)cue.AimX-at.x,0,(float)cue.AimZ-at.z).normalized;
                if (dir.sqrMagnitude<.01f) dir=gun ? gun.transform.forward : Vector3.right;
                Line(at,at+dir*.34f*(1-t),.085f*(1-t),Gold);
                Line(at,at+dir*.22f*(1-t),.035f*(1-t),Color.white);
            }
            if (cue.Hostile) c=RustBeam;
            Star(at,.16f*(1-t),c);
            for (int i = 0; i < b.sparks; i++)
            {
                float angle = i * 2.4f;
                var v = (right*Mathf.Cos(angle)+up*Mathf.Sin(angle))*(.23f+.045f*(i%4));
                if (cue.Type == BattleCueType.Launch) v += Vector3.right * .16f;
                Vector3 end = at + v*t - Vector3.up*.12f*t*t;
                if (organic) Star(end,.042f*(1-t),c);
                else Line(end-v*.33f*(1-t),end,.033f*(1-t),c);
            }
        }

        public void Draw(float dt, float substep)
        {
            var cam = Camera.main;
            if (!cam) return;
            clock += dt;
            right = cam.transform.right; up = cam.transform.up; forward = cam.transform.forward;
            vertices.Clear(); colors.Clear(); indices.Clear(); accents.Clear();
            int tier = PresentationOptions.Tier;
            int freeSparks = !PresentationOptions.Sparks ? 0 : tier == 0 ? 42 : tier == 1 ? 126 : 252;
            compactRings = tier == 0 || enemies.Count >= (tier == 1 ? 180 : 360) ||
                pending.Count + bursts.Count >= (tier == 1 ? 48 : 96);
            foreach (var entry in units)
                if (entry.Value.Current.Assembly<1) AssemblyLight(entry.Value);
            DrawVines();
            DrawNodeLinks();
            if (sim.Lab != null) DrawSpatialEffects(dt);
            if (sim.Modern) DrawField();
            if (RippleRows || RippleCols)
                for (int side = -1; side <= 1; side += 2)
                {
                    if (RippleRows) DrawWake(Vector3.forward*side, Vector3.right, sim.Rows*.5f, sim.Cols);
                    if (RippleCols) DrawWake(Vector3.right*side, Vector3.forward, sim.Cols*.5f, sim.Rows);
                }
            int remaining = 0;
            for (int i = 0; i < bursts.Count; i++)
            {
                var b = bursts[i];
                b.age += dt;
                if (b.age >= Lifetime(b.cue.Type)) continue;
                freeSparks -= b.sparks;
                bursts[remaining++] = b;
            }
            if (remaining < bursts.Count) bursts.RemoveRange(remaining,bursts.Count-remaining);
            foreach (var cue in pending)
            {
                var pos = new Vector3((float)cue.X,.55f,(float)cue.Z);
                var origin = new Vector3((float)cue.FromX,.55f,(float)cue.FromZ);
                if (!cue.FromImage && (cue.EnemySource ? enemies : units).TryGetValue(cue.Source,out var rig))
                {
                    if (cue.Type==BattleCueType.Launch || cue.Type==BattleCueType.Beam ||
                        cue.Type==BattleCueType.Acid || cue.Type==BattleCueType.Arc && !cue.EnemySource)
                        rig.AimAt(new Vector3((float)cue.AimX,.55f,(float)cue.AimZ),cue.Head);
                    origin = cue.EnemySource && cue.Type == BattleCueType.Arc
                        ? rig.HitPoint : rig.Emitter(cue.Card,cue.Head);
                }
                if (cue.Type == BattleCueType.Launch)
                    origins[cue.Projectile] = positions[cue.Projectile] = origin;
                bool ally = cue.Type == BattleCueType.Shield || cue.Type == BattleCueType.Heal ||
                    cue.Type == BattleCueType.Acid || cue.Type==BattleCueType.Alert ||
                    cue.Type==BattleCueType.Inherit && cue.Card!="mod_forger" ||
                    cue.Type==BattleCueType.Vine && cue.EnemySource;
                if (cue.Hostile) ally=cue.Type!=BattleCueType.Heal;
                if (!cue.AtImage && !cue.FromImage && cue.Type!=BattleCueType.Launch && cue.Type!=BattleCueType.Pulse &&
                    (ally ? units : enemies).TryGetValue(cue.Target,out var target))
                {
                    // Preserve the collision point even if the target moved or was teleported in a later tick.
                    var socket=target.HitPoint;
                    if ((socket.x-pos.x)*(socket.x-pos.x)+(socket.z-pos.z)*(socket.z-pos.z)<.4f) pos=socket;
                }
                int sparks = Mathf.Clamp(freeSparks,0,ExtraSparks(cue.Type));
                freeSparks -= sparks;
                bursts.Add(new Burst { cue = cue, origin = origin, end = pos, sparks = sparks });
            }
            pending.Clear();
            foreach (var pool in sim.AcidCells)
            {
                float fade = Mathf.Clamp01((float)(pool.ExpiresAt-sim.Time)*2f);
                var p = Cell(pool.Row,pool.Col)+Vector3.up*.064f;
                Ring(p,.39f,.045f,new Color(.81f,1,.09f,.84f*fade),false);
                Ring(p,.24f+.055f*Mathf.Sin(clock*6),.09f,new Color(.52f,.83f,.03f,.46f*fade),false);
            }
            foreach (var b in bursts) DrawBurst(b);
            if (Squad != null)
                for (int i=0;i<Squad.Count;i++)
                    if (units.TryGetValue(Squad[i],out var member))
                        Ring(member.transform.position + Vector3.up*.049f,.45f*member.transform.localScale.x,
                            .045f,new Color(.22f,.96f,1),false);
            if (SelectedId >= 0 && (SelectedEnemy ? enemies : units).TryGetValue(SelectedId,out var selected))
            {
                var center = selected.transform.position + Vector3.up*.045f;
                float radius = .47f * selected.transform.localScale.x;
                var color = SelectedEnemy ? new Color(1f,.37f,.22f) : new Color(.28f,1f,.76f);
                Ring(center,radius,.043f,color,false);
                if (Pinned) Ring(center,radius+.065f,.031f,Gold,false);
                else Ring(center,radius+.045f,.016f,new Color(color.r,color.g,color.b,.65f),false);
            }
            live.Clear();
            foreach (var p in sim.Projectiles)
            {
                live.Add(p.Id);
                float travel = (float)p.Traveled;
                var dir = new Vector3((float)p.DirCol,0,-(float)p.DirRow);
                var point = Cell(p.RowF,p.Col) + Vector3.up*.56f;
                if (origins.TryGetValue(p.Id,out var start))
                    point = Vector3.Lerp(start,point,Mathf.Clamp01(travel / Mathf.Min(1f,(float)p.MaxTravel)));
                if (positions.TryGetValue(p.Id,out var last))
                    point = Vector3.MoveTowards(last,point,dt*6f);
                positions[p.Id] = point;
                bool plant = GameData.Card(p.SourceCard)?.Faction == "plant";
                flight.Shot(point,dir,travel,plant,p.Rogue!=null);
                Line(point-dir*Mathf.Min(travel,plant ? .24f : .42f),point,plant ? .06f : .036f,p.Rogue!=null ? RustBeam : plant ? Lime : Gold);
                if (plant)
                {
                    Ring(point,.067f,.08f,p.Rogue!=null ? RustBeam : Lime,true);
                    Star(point+up*.02f-right*.02f,.05f,Color.white);
                }
                else Star(point,.068f,p.Rogue!=null ? RustBeam : Gold);
            }
            expired.Clear();
            foreach (var id in positions.Keys) if (!live.Contains(id)) expired.Add(id);
            foreach (var id in expired) { origins.Remove(id); positions.Remove(id); }

            radiation.Draw(sim,substep);
            if (sim.Outside) DrawHostileWaves(substep);
            foreach (var enemy in sim.Enemies)
                if (enemy.Alive && enemy.MarkTimer > 0 && enemies.TryGetValue(enemy.Id,out var rig))
                {
                    var pos = rig.transform.position+rig.LabelOffset+Vector3.up*.24f;
                    if (massAnchors != null && massAnchors.TryGetValue(enemy.Id,out var anchor))
                        pos = anchor+right*.23f+up*.2f;
                    Ring(pos,.115f,.024f,Laser,true);
                    Line(pos-right*.16f,pos+right*.16f,.019f,Laser);
                    Line(pos-up*.16f,pos+up*.16f,.019f,Laser);
                }
            foreach (var m in sim.Motes)
            {
                var pos = Mote(m);
                flight.Cell(pos,(float)m.Phase*Mathf.Rad2Deg+clock*46);
                var x=right*.207f;
                var y=up*.218f;
                Quad(pos-x-y,pos+x-y,pos+x+y,pos-x+y,Gold,4);
                Star(pos,.149f,Gold);
                Ring(pos,.19f,.027f,m.Life < 2 ? new Color(1,.35f,.15f) : new Color(1,.89f,.33f),true);
                Line(pos-up*.24f,pos-up*.33f,.027f,Gold);
            }
            flight.EndFrame();
            if (vertices.Count == 0 && mesh.vertexCount == 0) return;
            mesh.Clear();
            if (vertices.Count == 0) return;
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0,accents); mesh.SetTriangles(indices,0);
        }
    }
}
