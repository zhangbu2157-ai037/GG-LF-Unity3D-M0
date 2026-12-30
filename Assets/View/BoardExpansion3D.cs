using System.Collections.Generic;
using UnityEngine;

namespace GeneGearView
{
    public sealed partial class BoardView3D
    {
        const float RiseDuration = 1.45f, SweepDuration = .80f, BuildDuration = .72f;
        public const float ExpansionDuration = RiseDuration + SweepDuration + BuildDuration;
        public bool IsExpanding { get; private set; }
        float expansionTime, sceneTime;
        int addedRows, addedCols;
        Vector3 startCamera, endCamera;
        Quaternion startRotation, endRotation;
        Transform foundation, skirt, extensions;
        struct Scenery
        {
            public Transform item;
            public Vector3 start, delta;
        }
        readonly List<Scenery> scenery = new List<Scenery>();

        // Keep a constant stone scale on the top faces, including both temporary ledges.
        static void MapStone(Transform slab)
        {
            var size = slab.localScale;
            var pos = slab.localPosition;
            var props = new MaterialPropertyBlock();
            props.SetVector("_MainTex_ST",new Vector4(size.x*.4f,size.z*.4f,
                (pos.x-size.x*.5f)*.4f,(pos.z-size.z*.5f)*.4f));
            slab.GetComponent<Renderer>().SetPropertyBlock(props);
        }

        void BeginExpansion(int oldRows, int oldCols)
        {
            if (IsExpanding) FinishExpansion();
            addedRows = (sim.Rows-oldRows)/2;
            addedCols = (sim.Cols-oldCols)/2;
            expansionTime = 0;
            IsExpanding = true;
            var cam = Camera.main.transform;
            startCamera = cam.position;
            startRotation = cam.rotation;
            FitView(true);
            BattleCameraPose(out endCamera,out endRotation);
            var scene = sceneRoot.transform;
            foundation = scene.Find("PlatformBase");
            skirt = scene.Find("PlatformSkirt");
            // Move the existing banks outward without randomising the terrain on each wave.
            foreach (Transform item in scene)
            {
                if (item == foundation || item == skirt || item.name == "Water" || item.name == "Mist") continue;
                var pos = item.localPosition;
                var shift = new Vector3(Mathf.Clamp(pos.x / (oldCols*.5f),-1,1)*addedCols,0,
                    Mathf.Clamp(pos.z / (oldRows*.5f),-1,1)*addedRows);
                if (shift.sqrMagnitude > 0)
                    scenery.Add(new Scenery { item = item, start = pos, delta = shift });
            }
            extensions = new GameObject("RisingFoundation").transform;
            extensions.SetParent(scene,false);
            extensions.localPosition = Vector3.down * 1.05f;
            AddLedges(foundation);
            AddLedges(skirt);
            effects.RippleRows = addedRows > 0;
            effects.RippleCols = addedCols > 0;
            effects.RiseTime = 0;
        }

        void AddLedges(Transform original)
        {
            var size = original.localScale;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (addedRows > 0)
                    Ledge(original,new Vector3(size.x+addedCols*2,size.y,addedRows),
                        new Vector3(0,original.localPosition.y,sign*(size.z+addedRows)*.5f));
                if (addedCols > 0)
                    Ledge(original,new Vector3(addedCols,size.y,size.z),
                        new Vector3(sign*(size.x+addedCols)*.5f,original.localPosition.y,0));
            }
        }

        void Ledge(Transform source, Vector3 size, Vector3 pos)
        {
            var strip = new GameObject(source.name+"Extension");
            strip.transform.SetParent(extensions,false);
            strip.transform.localPosition = pos;
            strip.transform.localScale = size;
            strip.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var renderer = strip.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = source.GetComponent<Renderer>().sharedMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            MapStone(strip.transform);
        }

        void AdvanceExpansion(float dt)
        {
            expansionTime += dt;
            effects.RiseTime = expansionTime;
            float rise = Mathf.SmoothStep(0,1,expansionTime/RiseDuration);
            extensions.localPosition = Vector3.down * (1.05f*(1-rise));
            float retreat = Mathf.SmoothStep(0,1,expansionTime/1.12f);
            foreach (var obj in scenery) obj.item.localPosition = obj.start + obj.delta*retreat;
            float frame = Mathf.SmoothStep(0,1,expansionTime/ExpansionDuration);
            Camera.main.transform.SetPositionAndRotation(Vector3.Lerp(startCamera,endCamera,frame),
                Quaternion.Slerp(startRotation,endRotation,frame));
            if (expansionTime >= ExpansionDuration) FinishExpansion();
        }

        public void FinishExpansion()
        {
            if (!IsExpanding) return;
            IsExpanding = false;
            foreach (var obj in scenery) obj.item.localPosition = obj.start + obj.delta;
            scenery.Clear();
            var extra = new Vector3(addedCols*2,0,addedRows*2);
            foundation.localScale += extra;
            skirt.localScale += extra;
            MapStone(foundation);
            MapStone(skirt);
            landscape.Fit(builtRows,builtCols);
            effects.RippleRows = effects.RippleCols = false;
            extensions.gameObject.SetActive(false);
            Destroy(extensions.gameObject);
            Camera.main.transform.SetPositionAndRotation(endCamera,endRotation);
            System.Array.Clear(tileStyles,0,tileStyles.Length);
            RefreshTiles();
        }

        float TileProgress(int row,int col)
        {
            if (!IsExpanding) return 1;
            bool newRow = row < addedRows || row >= builtRows-addedRows;
            bool newCol = col < addedCols || col >= builtCols-addedCols;
            if (!newRow && !newCol) return 1;
            float distance = newRow
                ? Mathf.Abs(2f*col/(builtCols-1)-1)
                : Mathf.Abs(2f*row/Mathf.Max(1,builtRows-1)-1);
            return Mathf.SmoothStep(0,1,(expansionTime-RiseDuration-distance*SweepDuration)/BuildDuration);
        }
    }
}
