using UnityEngine;

namespace GeneGearView
{
    // 动作叠加在绑定姿势上。所有时间都由表现层传入，便于暂停、回放和采样。
    public struct RigPose
    {
        public float Time, Stride, Walking, AttackAge, HitAge, Injury, Stun, Spawn, Death;

        public static RigPose Rest(float time) => new RigPose
        {
            Time = time, AttackAge = 10f, HitAge = 10f, Spawn = 1f
        };
    }

    [DisallowMultipleComponent]
    public sealed class ModelRig3D : MonoBehaviour
    {
        private Joint[] joints;
        private Transform[] bones;
        public float LabelHeight { get; private set; }
        public Bounds PickBounds { get; private set; }
        public RigPose Current { get; private set; }

        public Vector3 Emitter(string card)
        {
            string socket;
            Vector3 offset;
            switch (card)
            {
                case "sprout": socket = "Spore"; offset = Vector3.forward * .07f; break;
                case "ark_infantry": socket = "Carbine"; offset = new Vector3(0, .03f, .52f); break;
                case "ark_rad": socket = "Orbit_A"; offset = Vector3.up * .12f; break;
                case "observer": socket = "Iris"; offset = Vector3.forward * .11f; break;
                default: return transform.TransformPoint(0, .8f, .32f);
            }
            for (int i = 0; i < bones.Length; i++)
                if (joints[i].Name == socket) return bones[i].TransformPoint(offset);
            return transform.TransformPoint(0, .8f, .32f);
        }

        internal void Initialize(RigDefinition rig, Material[] materials)
        {
            joints = rig.Joints;
            bones = new Transform[joints.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                var joint = joints[i];
                var bone = new GameObject(joint.Name).transform;
                bones[i] = bone;
                bone.SetParent(joint.Parent < 0 ? transform : bones[joint.Parent], false);
                bone.localPosition = LocalPivot(joint);
            }
            var skin = gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = rig.Mesh;
            skin.sharedMaterials = materials;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.quality = SkinQuality.Bone2;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            skin.receiveShadows = true;
            var bounds = rig.Mesh.bounds;
            PickBounds = bounds;
            LabelHeight = Mathf.Max(0.95f, bounds.max.y + 0.22f);
            bounds.Expand(new Vector3(1.1f, 1.2f, 1.1f));
            skin.localBounds = bounds;
            Current = RigPose.Rest(0);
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

        public void Sample(RigPose p)
        {
            var previous = Current;
            Current = p;
            float alive = 1f - p.Death;
            float action = alive * (1f - p.Stun);
            float recoil = Pulse(p.AttackAge, .055f, .32f) * action;
            float strike = Pulse(p.AttackAge, .09f, .39f) * action;
            float hit = Pulse(p.HitAge, .045f, .25f) * alive;
            float droop = p.Injury * 8f + p.Stun * 14f + p.Death * 52f;
            float breath = Mathf.Sin(p.Time * 2.7f) * action;
            float walk = p.Walking * action;
            float sway = Mathf.Sin(p.Stride) * walk;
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
                if (j.Motion == JointMotion.Anchor && previous.Spawn == p.Spawn && previous.Death == p.Death)
                    continue;
                Transform b = bones[i];
                Vector3 pos = LocalPivot(j);
                Quaternion rot = Quaternion.identity;
                float wave = j.Phase == 0 ? breath : Mathf.Sin(p.Time * 2.7f + j.Phase) * action;
                switch (j.Motion)
                {
                    case JointMotion.Anchor:
                        // 专用骨骼控制出入场，战场根节点只负责寻路、朝向和占地尺寸。
                        float enter = Mathf.SmoothStep(.12f, 1f, p.Spawn) + .1f * Mathf.Sin(Mathf.PI * p.Spawn);
                        float exit = Mathf.SmoothStep(1f, .015f, Mathf.InverseLerp(.35f, 1f, p.Death));
                        b.localScale = Vector3.one * (enter * exit);
                        break;
                    case JointMotion.Stem:
                        rot = Quaternion.Euler(3f * breath - 15f * recoil - 10f * hit + droop,
                                               0f, wave * 3f - hit * 5f);
                        break;
                    case JointMotion.Hull:
                        pos.y += .009f * breath + .025f * bob - .05f * p.Death;
                        rot = Quaternion.Euler(-5f * recoil - 8f * hit + droop * .45f,
                                               4f * sway, -3f * sway + 6f * hit);
                        break;
                    case JointMotion.Thorax:
                        pos.y += .014f * breath + .028f * bob - .04f * p.Stun;
                        pos.z += .105f * strike - .06f * hit;
                        rot = Quaternion.Euler(2f * breath + 12f * strike - 12f * hit + droop * .58f,
                                               3f * sway, 4f * sway + 6f * hit + p.Death * 44f);
                        break;
                    case JointMotion.Float:
                        pos.y += .052f * breath + .055f * strike - .045f * hit - .22f * p.Death;
                        rot = Quaternion.Euler(-9f * hit + droop, 8f * wave, 3f * breath);
                        break;
                    case JointMotion.Crown:
                        rot = Quaternion.Euler(-4f * wave + 18f * strike + droop * .4f, 5f * wave, 0f);
                        break;
                    case JointMotion.Petal:
                        rot = Quaternion.AngleAxis(8f * wave + 18f * recoil + 10f * hit + droop * .5f, j.Axis);
                        break;
                    case JointMotion.Branch:
                        float burst = Pulse(p.AttackAge - j.Phase * .15f, .048f, .26f) * action;
                        rot = Quaternion.Euler(4f * wave - 21f * burst, 0, wave * 5f);
                        break;
                    case JointMotion.Jaw:
                        rot = Quaternion.Euler(4f * wave + 37f * strike - 9f * hit, 0, 0);
                        break;
                    case JointMotion.Trap:
                        rot = Quaternion.Euler(j.Phase * (3f * wave + 23f * strike - 6f * hit), 0f, 0f);
                        break;
                    case JointMotion.Recoil:
                        pos.z -= .145f * recoil;
                        rot = Quaternion.Euler(-8f * recoil + 1.4f * breath, 0, 0);
                        break;
                    case JointMotion.Shield:
                        pos.z += .08f * strike - .065f * hit;
                        rot = Quaternion.Euler(8f * strike - 6f * hit, 0, 0);
                        break;
                    case JointMotion.Orbit:
                        rot = Quaternion.Euler(12f * wave + 28f * strike, p.Time * j.Phase, 10f * breath);
                        b.localScale = Vector3.one * (1f - .16f * recoil + .07f * hit);
                        break;
                    case JointMotion.Rotor:
                        rot = Quaternion.AngleAxis(p.Time * j.Phase, j.Axis);
                        break;
                    case JointMotion.Pump:
                        rot = Quaternion.Euler(14f * wave, 0, 0);
                        break;
                    case JointMotion.Tendril:
                        rot = Quaternion.AngleAxis(14f * wave + 22f * strike - 10f * hit, j.Axis)
                              * Quaternion.Euler(0f, 11f * Mathf.Sin(4f * p.Time + j.Phase) * action, 0f);
                        break;
                    case JointMotion.Arm:
                        rot = Quaternion.Euler(12f * sway * j.Phase - 14f * recoil, 0f, wave * 4f);
                        break;
                    case JointMotion.Forearm:
                        rot = Quaternion.Euler(8f * recoil - 6f * sway * j.Phase, 0f, 0f);
                        break;
                    case JointMotion.Lens:
                        pos.z += .045f * strike;
                        b.localScale = Vector3.one * (1f + .1f * wave + .35f * recoil);
                        break;
                    case JointMotion.Hammer:
                        rot = Quaternion.Euler(-61f * strike + 14f * Pulse(p.AttackAge, .39f, .62f) * action + 5f * wave, 0, 0);
                        break;
                }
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
