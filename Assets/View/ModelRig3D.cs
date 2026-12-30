using UnityEngine;

namespace GeneGearView
{
    // 动作叠加在绑定姿势上。所有时间都由表现层传入，便于暂停、回放和采样。
    public struct RigPose
    {
        public float Time, Stride, Walking, AttackAge, HitAge, Injury, Stun, Spawn, Death, Assembly;

        public static RigPose Rest(float time) => new RigPose
        {
            Time = time, AttackAge = 10f, HitAge = 10f, Spawn = 1f, Assembly = 1f
        };
    }

    [DisallowMultipleComponent]
    public sealed class ModelRig3D : MonoBehaviour
    {
        private Joint[] joints;
        private Transform[] bones;
        enum Motion { Neutral, Symbiosis, Ark, Observer, Chaos }
        Motion motion;
        UnitMotion tuning;
        SkinnedMeshRenderer skin;
        bool palette;
        Material originalFinish;
        bool castingShadow=true;
        internal void CastShadow(bool enabled)
        {
            if (castingShadow==enabled) return;
            castingShadow=enabled;
            skin.shadowCastingMode=enabled ? UnityEngine.Rendering.ShadowCastingMode.On :
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal bool Reduced { get; private set; }
        internal void Detail(string id,GeneGearSim.Canonical.Strain variant,bool low)
        {
            if (low==Reduced || HeadCount>0) return;
            var bounds=skin.localBounds;
            var next=ModelFactory3D.Definition(id,0,palette,variant,low);
            if (next.Joints.Length!=bones.Length) return;
            skin.sharedMesh=next.Mesh;
            skin.quality=next.Skinning;
            if (palette)
                skin.sharedMaterial=low && next.Authored ? ModelFactory3D.CrowdFinish(originalFinish) : originalFinish;
            skin.localBounds=bounds;
            // Preserve the full resolution hit volume and label anchor while changing detail.
            Reduced=low;
        }
        struct ShooterHead
        {
            public float Born, Fired;
            public int Tip;
            public Vector3 Target;
            public bool Aiming;
        }
        ShooterHead[] heads;
        int mount=-1;
        float aimedAt=-10;
        Vector3 aimTarget, bore=Vector3.forward;
        public int HeadCount => heads?.Length ?? 0;

        internal void FireHead(int index)
        {
            heads[index % HeadCount].Fired = Current.Time;
        }

        // Bone-space aim leaves the movement root and all neighbouring heads independently animated.
        public void AimAt(Vector3 point,int head=0)
        {
            if (Current.Death>0 || Current.Stun>0) return;
            if (HeadCount>0)
            {
                if (head<0 || head>=HeadCount) return;
                heads[head].Fired=Current.Time; heads[head].Target=point; heads[head].Aiming=true;
            }
            else
            {
                if (mount<0 || Current.Time==aimedAt) return;
                aimTarget=point; aimedAt=Current.Time;
            }
            Sample(Current);
        }

        static Quaternion Track(Transform bone,Vector3 pivot,Quaternion pose,Vector3 axis,Vector3 point,float age,float action)
        {
            if (age<0 || age>=.48f || action<=0) return pose;
            Vector3 direction=bone.parent.InverseTransformPoint(point)-pivot;
            if (direction.sqrMagnitude<.0025f) return pose;
            // Hold the line briefly, let recoil play, then ease into the current breathing pose.
            var aim=Quaternion.FromToRotation(axis,direction);
            aim=Quaternion.RotateTowards(Quaternion.identity,aim,76f);
            float weight=action*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.48f,age)));
            return Quaternion.Slerp(Quaternion.identity,aim,weight)*pose;
        }

        bool dualLock;
        internal void SyncHeads(EntityViewState state)
        {
            if (state.HeadCount==HeadCount && state.DualLock==dualLock) return;
            dualLock=state.DualLock;
            var mesh=ModelFactory3D.Definition("multi_shooter",state.HeadCount,palette,dualLock:dualLock);
            BindSkin(mesh,state.HeadCount,state.Animation.Time);
        }
        public Vector3 LabelOffset { get; private set; }
        public Bounds PickBounds { get; private set; }
        public RigPose Current { get; private set; }

        public Vector3 HitPoint => bones[RigBuilder.Body].TransformPoint(
            PickBounds.center - joints[RigBuilder.Body].Pivot);

        public Vector3 Emitter(string card, int shot = 0)
        {
            string socket;
            Vector3 offset;
            switch (card)
            {
                case "sprout": socket = "Spore"; offset = Vector3.forward * .07f; break;
                case "ark_infantry": socket = "Carbine"; offset = new Vector3(0, .03f, .52f); break;
                case "ark_rad": socket = "Orbit_A"; offset = Vector3.up * .12f; break;
                case "ark_sniper": socket = "Railgun"; offset = new Vector3(0,.08f,.85f); break;
                case "ark_shieldman": socket = "Buckler"; offset = Vector3.forward * .09f; break;
                case "arc_scatterer": socket = "ArcFork"; offset = new Vector3(0,.16f,.58f); break;
                case "acid_spitter": socket = "Siphon"; offset = new Vector3(0,.08f,.44f); break;
                case "multi_shooter":
                    if (HeadCount == 0) return HitPoint;
                    int tip = heads[shot % HeadCount].Tip;
                    return bones[tip].TransformPoint(joints[tip].Axis * .053f);
                case "observer": socket = "Iris"; offset = Vector3.forward * .11f; break;
                case "protocol_tower": socket = "Core"; offset = Vector3.zero; break;
                default: return transform.TransformPoint(0, .8f, .32f);
            }
            for (int i = 0; i < bones.Length; i++)
                if (joints[i].Name == socket) return bones[i].TransformPoint(offset);
            return transform.TransformPoint(0, .8f, .32f);
        }

        internal void Initialize(RigDefinition rig, Material[] materials, string faction, int count)
        {
            // A mixed deck still uses each model's own protocol.
            motion = faction == "plant" ? Motion.Symbiosis : faction == "human" ? Motion.Ark :
                faction == "third" ? Motion.Observer : faction == "chaos" ? Motion.Chaos : Motion.Neutral;
            tuning = UnitMotion.For(rig.Mesh.name);
            palette = materials.Length == 1;
            skin = gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMaterials = materials;
            originalFinish = materials[0];
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            skin.receiveShadows = true;
            Current = RigPose.Rest(0);
            BindSkin(rig, count, -1f);
        }

        void BindSkin(RigDefinition rig, int count, float time)
        {
            // Recipes share an identical prefix. Keep the root and the surviving heads' poses.
            int kept = bones?.Length ?? 0;
            for (int i = rig.Joints.Length; i < kept; i++)
                if (joints[i].Motion == JointMotion.Branch)
                {
                    bones[i].gameObject.SetActive(false);
                    Destroy(bones[i].gameObject);
                }
            if (count > 0) System.Array.Resize(ref heads,count);
            joints = rig.Joints;
            System.Array.Resize(ref bones,joints.Length);
            for (int i = kept; i < bones.Length; i++)
            {
                var joint = joints[i];
                var bone = new GameObject(joint.Name).transform;
                bones[i] = bone;
                bone.SetParent(joint.Parent < 0 ? transform : bones[joint.Parent], false);
                bone.localPosition = LocalPivot(joint);
                if (joint.Motion==JointMotion.Recoil) mount=i;
                if (joint.Name=="Iris") mount=RigBuilder.Body;
                if (joint.Name=="Spore")
                {
                    mount=joint.Parent;
                    bore=(joint.Pivot-joints[mount].Pivot).normalized;
                }
                if (joint.Motion == JointMotion.Spore)
                    heads[(int)joint.Phase] = new ShooterHead { Tip=i, Fired=-10f, Born=time };
            }
            skin.sharedMesh = rig.Mesh;
            skin.quality = rig.Skinning;
            skin.bones = bones;
            skin.rootBone = bones[0];
            var bounds = rig.Mesh.bounds;
            PickBounds = bounds;
            // The stationary shooter faces +X. Its local -X points away from the battle camera.
            // Anchor above the back row of buds without following individual recoil or breathing.
            float depth = 0;
            for (int i=0;i<count;i++) depth = Mathf.Max(depth,-joints[heads[i].Tip].Pivot.x);
            LabelOffset = new Vector3(0,Mathf.Max(.95f,bounds.max.y + .22f),depth);
            bounds.Expand(new Vector3(1.1f, 1.2f, 1.1f));
            skin.localBounds = bounds;
        }

        private Vector3 LocalPivot(in Joint j) => j.Parent < 0 ? j.Pivot : j.Pivot - joints[j.Parent].Pivot;

#if UNITY_EDITOR
        // Play 中选中实体即可查看与蒙皮共用的骨架，无需给关节添加渲染器或碰撞体。
        private void OnDrawGizmosSelected()
        {
            if (bones == null) return;
            Color previous = Gizmos.color;
            foreach (var bone in bones)
            {
                if (bone == null) continue;
                Gizmos.color = new Color(1f, .78f, .32f);
                if (bone.parent != transform) Gizmos.DrawLine(bone.parent.position, bone.position);
                Gizmos.color = new Color(1f, .96f, .78f);
                Gizmos.DrawSphere(bone.position, .018f);
            }
            Gizmos.color = previous;
        }
#endif

        private static float Pulse(float age, float peak, float duration)
        {
            if (age < 0f || age >= duration) return 0f;
            float t = age < peak ? age / peak : (duration - age) / (duration - peak);
            return t * t * (3f - 2f * t);
        }

        public void Sample(RigPose p, int previewHead = -1)
        {
            var previous = Current;
            Current = p;
            float alive = 1f - p.Death;
            float action = alive * (1f - p.Stun);
            float attackAge = p.AttackAge * tuning.AttackSpeed;
            // A volley moves individual necks only. The shared stem must not jerk on every shot.
            float force = HeadCount > 0 ? 0 : tuning.Force * action;
            float recoil = Pulse(attackAge, .055f, .32f) * force;
            float strike = Pulse(attackAge, .09f, .39f) * force;
            float hit = Pulse(p.HitAge, .045f, .25f) * alive * tuning.Flinch;
            float droop = p.Injury * 8f + p.Stun * 14f + p.Death * 52f;
            float phase = p.Time * tuning.IdleRate;
            float idle = tuning.Sway * action;
            float release = 0, lift = 0, resonance = 0;
            switch (motion)
            {
                case Motion.Symbiosis:
                    recoil = Pulse(attackAge,.06f,.20f)*force;
                    release = Pulse(attackAge-.06f,.11f,.44f)*force;
                    break;
                case Motion.Ark:
                    recoil = Pulse(attackAge,.038f,.17f)*force;
                    release = Pulse(attackAge-.11f,.067f,.19f)*force;
                    break;
                case Motion.Observer:
                    lift = Mathf.Sin(phase*.5f)*idle;
                    strike = Pulse(attackAge,.07f,.46f)*force;
                    break;
                case Motion.Chaos:
                    resonance = Mathf.Cos(phase)*idle;
                    break;
            }
            float breath = Mathf.Sin(phase) * idle;
            float walk = p.Walking * action;
            float sway = Mathf.Sin(p.Stride) * walk * tuning.Gait;
            float bob = Mathf.Abs(sway);
            bool legsAtRest = walk < .001f && previous.Walking*(1f-previous.Death)*(1f-previous.Stun) < .001f;

            for (int i = 0; i < joints.Length; i++)
            {
                ref readonly Joint j = ref joints[i];
                if (j.Motion == JointMotion.UpperLeg)
                {
                    if (!legsAtRest) SolveLeg(i,p.Stride+j.Phase,walk);
                    i += 2;
                    continue;
                }
                if (j.Motion == JointMotion.Anchor && previous.Spawn == p.Spawn && previous.Death == p.Death &&
                    previous.Assembly == p.Assembly)
                    continue;
                Transform b = bones[i];
                Vector3 pos = LocalPivot(j);
                Quaternion rot = Quaternion.identity;
                float wave = j.Phase == 0 ? breath : Mathf.Sin(phase + j.Phase) * idle;
                switch (j.Motion)
                {
                    case JointMotion.Anchor:
                        // 专用骨骼控制出入场，战场根节点只负责寻路、朝向和占地尺寸。
                        float enter = Mathf.SmoothStep(.12f, 1f, p.Spawn) + .1f * Mathf.Sin(Mathf.PI * p.Spawn);
                        float exit = Mathf.SmoothStep(1f, .015f, Mathf.InverseLerp(.35f, 1f, p.Death));
                        float arriving = 1f-Mathf.SmoothStep(0,1,p.Spawn);
                        if (p.Assembly<1)
                        {
                            // Foundation spreads, walls rise, then the individual working parts seat.
                            float width=Mathf.SmoothStep(.2f,1,p.Assembly/.30f);
                            float height=Mathf.SmoothStep(.08f,1,Mathf.InverseLerp(.08f,.79f,p.Assembly));
                            b.localScale=new Vector3(width,height,width)*exit;
                            if (motion==Motion.Observer || motion==Motion.Chaos)
                                rot=Quaternion.Euler(0,(motion==Motion.Observer ? 62 : -81)*(1-height),0);
                            break;
                        }
                        if (motion == Motion.Symbiosis)
                        {
                            b.localScale = new Vector3(Mathf.Sqrt(enter),enter,Mathf.Sqrt(enter))*exit;
                            break;
                        }
                        if (motion == Motion.Ark)
                        {
                            pos.y += .38f*arriving;
                            enter = Mathf.SmoothStep(.7f,1f,p.Spawn);
                        }
                        if (motion == Motion.Observer || motion == Motion.Chaos)
                        {
                            pos.y += .24f*arriving;
                            rot = Quaternion.Euler(0,(motion == Motion.Observer ? 48f : -92f)*arriving,0);
                        }
                        b.localScale = Vector3.one * (enter * exit);
                        break;
                    case JointMotion.Stem:
                        rot = Quaternion.Euler(3f * breath - 15f * recoil + 8f * release - 10f * hit + droop,
                                               0f, wave * 3f - hit * 5f);
                        break;
                    case JointMotion.Hull:
                        pos.y += .009f * breath + .025f * bob - .05f * p.Death;
                        if (motion == Motion.Ark) pos.z += .024f*release-.045f*recoil;
                        rot = Quaternion.Euler(-5f * recoil + 2f*release - 8f * hit + droop * .45f,
                                               3f * sway, -2f * sway + 6f * hit);
                        break;
                    case JointMotion.Thorax:
                        pos.y += .014f * breath + .028f * bob - .04f * p.Stun;
                        pos.z += .105f * strike - .06f * hit;
                        rot = Quaternion.Euler(2f * breath + 12f * strike - 12f * hit + droop * .58f,
                                               3f * sway, 4f * sway + 6f * hit + p.Death * 44f);
                        break;
                    case JointMotion.Float:
                        if (motion == Motion.Observer)
                        {
                            pos.y += .089f*breath+.08f*strike-.045f*hit-.22f*p.Death;
                            pos.x += .042f*lift;
                            rot = Quaternion.Euler(-7f*hit+droop,10f*lift*(1-strike),5f*breath*(1-strike));
                            break;
                        }
                        if (motion == Motion.Chaos)
                        {
                            pos.y += .038f*breath+.085f*resonance-.055f*hit-.22f*p.Death;
                            rot = Quaternion.Euler(droop-8f*hit,11f*wave,7f*resonance-3f*breath);
                            break;
                        }
                        pos.y += .052f * breath + .055f * strike - .045f * hit - .22f * p.Death;
                        rot = Quaternion.Euler(-9f * hit + droop, 8f * wave, 3f * breath);
                        break;
                    case JointMotion.Crown:
                        rot = Quaternion.Euler(-4f * wave + 18f * strike + 7f*release + droop * .4f, 5f * wave, 0f);
                        break;
                    case JointMotion.Petal:
                        rot = Quaternion.AngleAxis(8f * wave + 18f * recoil - 9f*release + 10f * hit + droop * .5f, j.Axis);
                        break;
                    case JointMotion.Branch:
                    case JointMotion.Bud:
                    case JointMotion.Spore:
                        int index = (int)j.Phase;
                        ref readonly var head = ref heads[index];
                        float localPhase = phase * (.89f + index * .037f) + index * 2.4f;
                        float nod = Mathf.Sin(localPhase) * action;
                        float age = index == previewHead ? p.AttackAge : p.Time - head.Fired;
                        float kick = Pulse(age,.048f,.20f)*action;
                        float settle = Pulse(age-.065f,.12f,.31f)*action;
                        if (j.Motion == JointMotion.Branch)
                        {
                            float growth = Mathf.Clamp01((p.Time-head.Born)/.26f);
                            b.localScale = Vector3.one * Mathf.SmoothStep(.08f,1f,growth);
                            rot = Quaternion.Euler(1.25f*nod-9f*kick+3f*settle,0,1.35f*Mathf.Cos(localPhase)*action);
                        }
                        else if (j.Motion == JointMotion.Bud)
                        {
                            rot = Quaternion.Euler(2.5f*nod-15f*kick+5f*settle,3f*nod,0);
                            if (head.Aiming) rot=Track(b,pos,rot,joints[head.Tip].Axis,head.Target,age,action);
                            b.localScale = new Vector3(1+.13f*kick,1+.09f*kick,1-.17f*kick+.06f*settle);
                        }
                        else b.localScale = Vector3.one * (1f+.04f*nod+.52f*kick);
                        break;
                    case JointMotion.Jaw:
                        rot = Quaternion.Euler(4f * wave + 37f * strike - 9f * hit, 0, 0);
                        break;
                    case JointMotion.Trap:
                        rot = Quaternion.Euler(j.Phase * (3f * wave + 23f * strike - 6f * hit), 0f, 0f);
                        break;
                    case JointMotion.Recoil:
                        pos.z += .03f*release - .145f * recoil;
                        rot = Quaternion.Euler(-8f * recoil + 1.4f * breath + 2f*release, 0, 0);
                        break;
                    case JointMotion.Shield:
                        pos.z += .08f * strike - .065f * hit;
                        rot = Quaternion.Euler(8f * strike - 6f * hit, 0, 0);
                        break;
                    case JointMotion.Orbit:
                        float yaw = p.Time*j.Phase*tuning.Spin;
                        if (motion == Motion.Chaos) yaw += Mathf.Sign(j.Phase)*19f*breath;
                        if (motion == Motion.Observer) yaw += 18f*strike;
                        rot = Quaternion.Euler(12f * wave + 28f * strike, yaw, 10f * breath);
                        b.localScale = Vector3.one * (1f - .16f * recoil + .07f * hit - .19f*resonance);
                        break;
                    case JointMotion.Rotor:
                        rot = Quaternion.AngleAxis(p.Time * j.Phase * tuning.Spin, j.Axis);
                        break;
                    case JointMotion.Pump:
                        rot = Quaternion.Euler(14f * wave, 0, 0);
                        break;
                    case JointMotion.Tendril:
                        rot = Quaternion.AngleAxis(14f * wave + 22f * strike - 10f * hit, j.Axis)
                              * Quaternion.Euler(0f, 9f * Mathf.Sin(phase*.8f + j.Phase) * idle, 0f);
                        break;
                    case JointMotion.Arm:
                        rot = Quaternion.Euler(12f * sway * j.Phase - 14f * recoil, 0f, wave * 4f);
                        break;
                    case JointMotion.Forearm:
                        rot = Quaternion.Euler(8f * recoil - 6f * sway * j.Phase, 0f, 0f);
                        break;
                    case JointMotion.Lens:
                        pos.z += .045f * strike;
                        b.localScale = Vector3.one * (1f + .1f * wave + .35f * recoil + .22f*resonance);
                        break;
                    case JointMotion.Wing:
                        float beat=Mathf.Sin(p.Time*(walk>.1f ? 12f : 2.1f)+j.Phase);
                        rot=Quaternion.AngleAxis(beat*(4+23*walk)+32*strike-18*hit,j.Axis);
                        break;
                    case JointMotion.Hammer:
                        rot = Quaternion.Euler(-61f * strike + 14f * Pulse(attackAge, .39f, .62f) * force + 5f * wave, 0, 0);
                        break;
                }
                if (p.Assembly<1 && i>RigBuilder.Body)
                {
                    float seat=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f+(i%4)*.056f,.9f,p.Assembly));
                    if (motion==Motion.Symbiosis)
                        rot*=Quaternion.Euler(-seat*59,0,(i%2==0 ? 1 : -1)*seat*19);
                    else if (motion==Motion.Ark)
                        pos.y+=seat*.32f;
                    else
                        pos+=Vector3.ProjectOnPlane(pos,Vector3.up)*seat*.57f;
                }
                if (i==mount) rot=Track(b,pos,rot,bore,aimTarget,p.Time-aimedAt,action);
                b.SetLocalPositionAndRotation(pos, rot);
            }
        }

        // 两段解析 IK。支撑相足端沿局部 -Z 匀速回推，摆动相抬足，膝盖沿原有弯曲平面外展。
        private void SolveLeg(int i, float phase, float walk)
        {
            if (walk < .001f)
            {
                bones[i].localRotation = bones[i + 1].localRotation = bones[i + 2].localRotation = Quaternion.identity;
                return;
            }
            ref readonly var leg = ref joints[i].Leg;
            float t = Mathf.Repeat(phase / (2f * Mathf.PI), 1f);
            float f = t < .5f ? 1f - 4f * t : Mathf.SmoothStep(-1f, 1f, (t - .5f) * 2f);
            float height = t < .5f ? 0f : -Mathf.Sin(t * 2f * Mathf.PI);
            Vector3 target = leg.Rest + new Vector3(0, height * .093f, f * .102f) * walk;
            float distance = target.magnitude;
            float length = Mathf.Clamp(distance,leg.Min,leg.Max);
            var axis = distance > .00001f ? target/distance : Vector3.zero;
            var side = Vector3.ProjectOnPlane(leg.Pole,axis).normalized;
            float along = (leg.Difference + length * length) / (2f * length);
            var knee = axis * along + side * Mathf.Sqrt(Mathf.Max(0f, leg.UpperSquared - along * along));
            var upper = Quaternion.FromToRotation(leg.Upper, knee);
            bones[i].localRotation = upper;
            var lower = Quaternion.FromToRotation(leg.Lower, axis * length - knee);
            bones[i + 1].localRotation = Quaternion.Inverse(upper) * lower;
            bones[i + 2].localRotation = Quaternion.Inverse(lower) * Quaternion.Euler(-16f * height * walk, 0, 0);
        }
    }
}
