using System.Collections.Generic;
using GeneGearSim.Canonical;
using UnityEngine;

namespace GeneGearView
{
    public sealed partial class BoardView3D
    {
        // Sharing the source id keeps mirrors out of the ordinary selection and orders lists.
        Dictionary<int,ModelRig3D> imageModels;
        Material imageFriend, imageFoe;
        static readonly int ImageClock = Shader.PropertyToID("_Clock");

        void InitSpatialModels()
        {
            imageModels = new Dictionary<int,ModelRig3D>();
            var shader = Resources.Load<Shader>("SpatialImage");
            imageFriend = new Material(shader) { color = new Color(.08f,.93f,1f) };
            imageFoe = new Material(shader) { color = new Color(1f,.53f,.07f) };
            effects.Projections = imageModels;
        }

        void SyncSpatialModels()
        {
            removed.Clear();
            foreach (var item in imageModels)
                if (sim.ImageOf(item.Key) == null) removed.Add(item.Key);
            foreach (var id in removed)
            {
                imageModels[id].gameObject.SetActive(false);
                Destroy(imageModels[id].gameObject);
                imageModels.Remove(id);
            }
            if (!sim.Reflecting) return;
            imageFriend.SetFloat(ImageClock,sceneTime);
            imageFoe.SetFloat(ImageClock,sceneTime);
            foreach (var image in sim.Images)
            {
                var sources = image.Hostile ? view.Enemies : view.Units;
                if (!image.Alive || !sources.TryGetValue(image.SourceId,out var source)) continue;
                if (!imageModels.TryGetValue(source.Id,out var rig))
                {
                    rig = ModelFactory3D.BuildRig(source.DefId,source.Faction,image.Hostile,source.HeadCount,source.Variant);
                    rig.name = "Projection_"+source.Id;
                    rig.transform.SetParent(transform,false);
                    rig.transform.localScale = new Vector3(-.88f,.88f,.88f);
                    var skin = rig.GetComponent<SkinnedMeshRenderer>();
                    skin.sharedMaterial = image.Hostile ? imageFoe : imageFriend;
                    NoShadow(rig.gameObject);
                    imageModels.Add(source.Id,rig);
                }
                // Reflect the already interpolated position. Both models cross a portal on the same frame.
                var center = ViewState.MirrorPose(image.Surface,source.SmoothPos,source.FacingYaw,sim.Rows,sim.Cols,out float yaw);
                if (source.HeadCount>0) rig.SyncHeads(source);
                center.y += .055f;
                var pose = source.Animation;
                pose.AttackAge = (float)(sim.Time-image.LastShot);
                if (image.Aimed && pose.AttackAge<.48f)
                    yaw=Mathf.LerpAngle((float)image.AimYaw,yaw,Mathf.SmoothStep(0,1,(pose.AttackAge-.18f)/.3f));
                rig.transform.SetPositionAndRotation(center,Quaternion.Euler(0,yaw,0));
                pose.HitAge = (float)(sim.Time-image.LastHit);
                pose.Injury = Mathf.Clamp01(1f-(float)(image.Health/image.Maximum)*2);
                rig.Sample(pose);
            }
        }
    }
}
