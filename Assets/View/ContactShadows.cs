using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeneGearView
{
    // Short, soft occlusion under the footprint. Directional shadows still follow
    // the animated silhouette. The whole board uses one dynamic mesh, even at tier 0.
    internal sealed class ContactShadows
    {
        readonly Mesh mesh;
        readonly Material material;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> footprint = new List<Vector3>();
        readonly List<int> indices = new List<int>();

        public ContactShadows(Transform parent)
        {
            var obj=new GameObject("Contact shadows");
            obj.transform.SetParent(parent,false);
            mesh=new Mesh { name="Contact shadows", indexFormat=IndexFormat.UInt32 };
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(Resources.Load<Shader>("ContactShadow"));
            var draw=obj.AddComponent<MeshRenderer>();
            draw.sharedMaterial=material;
            draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;
        }

        public void Begin()
        {
            vertices.Clear();
            footprint.Clear();
        }

        public void Add(ModelRig3D rig,Vector3 pos,float scale)
        {
            var bounds=rig.PickBounds;
            float height=Mathf.Max(0,bounds.min.y*scale+pos.y);
            float strength=.46f*rig.Current.Spawn/(1+height*2.8f);
            if (strength<.01f) return;
            pos.y=.012f;
            float radius=Mathf.Clamp(Mathf.Max(bounds.extents.x,bounds.extents.z)*1.29f,.34f,.58f);
            var x=Vector3.right*(radius*scale);
            var z=Vector3.forward*(radius*scale*.9f);
            int i=vertices.Count;
            vertices.Add(pos-x-z); vertices.Add(pos-x+z);
            vertices.Add(pos+x+z); vertices.Add(pos+x-z);
            footprint.Add(new Vector3(-1,-1,strength)); footprint.Add(new Vector3(-1,1,strength));
            footprint.Add(new Vector3(1,1,strength)); footprint.Add(new Vector3(1,-1,strength));
            if (indices.Count<vertices.Count/4*6)
            {
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
        }

        public void Flush()
        {
            if (vertices.Count==0 && mesh.vertexCount==0) return;
            mesh.Clear();
            if (vertices.Count==0) return;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,footprint);
            mesh.SetTriangles(indices,0,vertices.Count/4*6,0);
        }

        public void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
