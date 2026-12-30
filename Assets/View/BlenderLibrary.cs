using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GeneGearSim.Canonical;

namespace GeneGearView
{
    // Tools/Art/Blender/catalog.py and this reader share the LFMA layout.
    // Source .blend files stay outside Assets. Players never need the Blender importer.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public static class BlenderLibrary
    {
        struct Part
        {
            public int Offset, Bones, Vertices, Indices;
        }

        static readonly Dictionary<string,Part> index = new Dictionary<string,Part>();
        static readonly Dictionary<string,Mesh> scenery = new Dictionary<string,Mesh>();
        static BinaryReader reader;
        static bool opened;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            reader?.Dispose();
            reader = null;
            index.Clear();
            scenery.Clear();
            opened = false;
        }

        static bool Find(string key, out Part part)
        {
            if (!opened)
            {
                opened = true;
                var data = Resources.Load<TextAsset>("Art/Foundry");
                if (data)
                {
                    reader = new BinaryReader(new MemoryStream(data.bytes, false));
                    if (reader.ReadUInt32()!=0x414d464c || reader.ReadUInt16()!=1)
                        throw new InvalidDataException("Unsupported Foundry mesh library");
                    int count = reader.ReadUInt16();
                    for (int i=0; i<count; ++i)
                    {
                        string name = reader.ReadString();
                        int size = reader.ReadInt32();
                        var start = reader.BaseStream.Position;
                        index.Add(name, new Part {
                            Bones = reader.ReadByte(), Vertices = reader.ReadUInt16(),
                            Indices = reader.ReadInt32(), Offset = checked((int)start+7)
                        });
                        reader.BaseStream.Position = start+size;
                    }
                }
            }
            return index.TryGetValue(key, out part);
        }

        // Scenery, medallions and pick-ups are shared by every instance.
        public static Mesh Prop(string id)
        {
            if (scenery.TryGetValue(id,out var mesh) && mesh) return mesh;
            if (!Find(id,out var part) || part.Bones!=0) return null;
            return scenery[id] = Read(id,part,default).Mesh;
        }

        internal static bool TryRig(string id, int heads, bool dual, Strain variant, bool low,
                                    out RigDefinition definition)
        {
            definition = null;
            string suffix = low ? "_lod" : "";
            string key = heads==0 ? id : id+"_"+heads+(dual ? "_dual" : "");
            if (!Find(key+suffix,out var part) || part.Bones<2) return false;
            Part crest = default;
            if (variant!=0 && !Find("crest_"+(int)variant+suffix,out crest)) return false;
            definition = Read(id,part,crest);
            return true;
        }

        static Vector3 Point() => new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());

        static RigDefinition Read(string id, Part body, Part crest)
        {
            int size = body.Vertices + crest.Vertices;
            var joints = new Joint[body.Bones + crest.Bones];
            var positions = new Vector3[size];
            var normals = new Vector3[size];
            var pigment = new Color32[size];
            var surface = new List<Vector4>(size);
            var weights = joints.Length==0 ? null : new BoneWeight[size];
            var poses = new Matrix4x4[joints.Length];
            var triangles = new int[body.Indices + crest.Indices];
            bool rigid=true;

            void Append(Part part, int jointBase, int vertexBase, int triangleBase)
            {
                reader.BaseStream.Position = part.Offset;
                for (int i=jointBase; i<jointBase+part.Bones; ++i)
                {
                    // A crest is relative to Body, with its own single weight group.
                    joints[i] = new Joint {
                        Name=reader.ReadString(), Parent=reader.ReadSByte(), Motion=(JointMotion)reader.ReadByte(),
                        Pivot=Point(), Axis=Point(), Phase=reader.ReadSingle()
                    };
                    poses[i] = Matrix4x4.Translate(-joints[i].Pivot);
                }
                const float unit = 1f/255;
                for (int i=vertexBase; i<vertexBase+part.Vertices; ++i)
                {
                    positions[i] = new Vector3(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16())*(1f/4096);
                    normals[i] = new Vector3(reader.ReadSByte(),reader.ReadSByte(),reader.ReadSByte()).normalized;
                    pigment[i] = new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                    surface.Add(new Vector4(reader.ReadByte()*unit, reader.ReadByte()*unit, reader.ReadByte()*unit*3, 2));
                    int a = reader.ReadByte(), b = reader.ReadByte();
                    float w = reader.ReadByte()*unit;
                    if (w>0) rigid=false;
                    if (weights!=null) weights[i] = new BoneWeight {
                        boneIndex0=jointBase+a, boneIndex1=jointBase+b, weight0=1-w, weight1=w
                    };
                }
                for (int i=triangleBase; i<triangleBase+part.Indices; ++i)
                    triangles[i] = vertexBase+reader.ReadUInt16();
            }

            Append(body,0,0,0);
            if (crest.Bones>0) Append(crest,body.Bones,body.Vertices,body.Indices);
            var mesh = new Mesh {
                name=id, vertices=positions, normals=normals, colors32=pigment, triangles=triangles
            };
            mesh.SetUVs(0,surface);
            if (weights!=null)
            {
                mesh.bindposes = poses;
                mesh.boneWeights = weights;
            }
            return new RigDefinition(mesh,joints,triangles.Length/3,true,rigid);
        }
    }
}
