using System.Collections.Generic;
using UnityEngine;

namespace GeneGearView
{
    internal enum JointMotion
    {
        Anchor, Stem, Hull, Thorax, Float, Crown, Petal, Branch, Bud, Spore, Jaw, Trap, Recoil, Shield,
        Orbit, Rotor, Pump, Tendril, UpperLeg, LowerLeg, Foot, Arm, Forearm, Lens, Hammer, Wing
    }

    // 支点使用网格坐标。绑定姿势下各骨骼轴与模型轴一致，局部 +Z 是前方。
    internal struct Joint
    {
        public string Name;
        public JointMotion Motion;
        public int Parent;
        public Vector3 Pivot, Axis;
        public float Phase;
        public LegGeometry Leg;
    }

    // Bind-pose constants shared by all instances of this model.
    internal struct LegGeometry
    {
        public Vector3 Upper, Lower, Rest, Pole;
        public float Min, Max, Difference, UpperSquared;

        public LegGeometry(Vector3 upper, Vector3 lower)
        {
            Upper = upper; Lower = lower;
            Rest = upper + lower;
            Pole = Vector3.ProjectOnPlane(upper,Rest.normalized);
            Min = Mathf.Abs(upper.magnitude-lower.magnitude)+.0001f;
            Max = upper.magnitude+lower.magnitude-.0001f;
            UpperSquared = upper.sqrMagnitude;
            Difference = UpperSquared-lower.sqrMagnitude;
        }
    }

    internal sealed class RigDefinition
    {
        public readonly Mesh Mesh;
        public readonly Joint[] Joints;
        public readonly int Triangles;
        public readonly bool Authored;
        public readonly SkinQuality Skinning;
        public RigDefinition(Mesh mesh, Joint[] joints, int triangles, bool authored=false, bool rigid=false)
        {
            Mesh = mesh; Joints = joints; Triangles = triangles;
            Authored=authored;
            Skinning=rigid ? SkinQuality.Bone1 : SkinQuality.Bone2;
            for (int i=0; i<joints.Length; i++)
                if (joints[i].Motion == JointMotion.UpperLeg)
                    joints[i].Leg = new LegGeometry(joints[i+1].Pivot-joints[i].Pivot,
                                                    joints[i+2].Pivot-joints[i+1].Pivot);
        }
    }

    // 只在首次构造某个配方时运行。按生成批次绑定，重叠的炮管、装甲、叶片不会串权重。
    internal sealed class RigBuilder
    {
        public const int Anchor = 0, Body = 1;
        public readonly MeshBuilder Mesh = new MeshBuilder();
        private readonly List<Joint> joints = new List<Joint>();
        private readonly List<BoneWeight> weights = new List<BoneWeight>();
        private int active;
        private float startY, endY;

        public RigBuilder(JointMotion motion, float pivotY)
        {
            Add("Anchor", JointMotion.Anchor, Vector3.zero, -1);
            Add("Body", motion, Vector3.up * pivotY, Anchor);
        }

        public int Add(string name, JointMotion motion, Vector3 pivot, int parent = Body,
                       float phase = 0f, Vector3 axis = default)
        {
            Bind(joints.Count);
            joints.Add(new Joint { Name = name, Parent = parent, Pivot = pivot, Motion = motion,
                                   Phase = phase, Axis = axis });
            return active;
        }

        public void Bind(int bone, float fromY = 0f, float toY = 0f)
        {
            Flush();
            active = bone;
            startY = fromY; endY = toY;
        }

        private void Flush()
        {
            while (weights.Count < Mesh.VertexCount)
            {
                float t = startY == endY ? 1f : Mathf.InverseLerp(startY, endY, Mesh.Vertex(weights.Count).y);
                int parent = joints[active].Parent;
                // Unity 的双骨权重按降序写入，低质量只采一骨时保留主影响。
                weights.Add(new BoneWeight
                {
                    boneIndex0 = t >= 0.5f ? active : parent,
                    boneIndex1 = t >= 1f || t <= 0f ? 0 : t >= 0.5f ? parent : active,
                    weight0 = Mathf.Max(t, 1f - t), weight1 = Mathf.Min(t, 1f - t)
                });
            }
        }

        public RigDefinition Build(string id)
        {
            Flush();
            var mesh = Mesh.Build(id);
            var poses = new Matrix4x4[joints.Count];
            for (int i = 0; i < poses.Length; i++) poses[i] = Matrix4x4.Translate(-joints[i].Pivot);
            mesh.bindposes = poses;
            mesh.boneWeights = weights.ToArray();
            return new RigDefinition(mesh, joints.ToArray(), Mesh.TriCount);
        }
    }
}
