#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using GeneGearSim.Canonical;
using UnityEngine;

namespace GeneGearView
{
    // Compiled only in the temporary reference project. No scene needs to be opened.
    public static partial class ModelFactory3D
    {
        [System.Serializable] class BindPoint
        {
            public string name, motion;
            public int code, parent;
            public float phase;
            public Vector3 pivot, axis;
        }
        [System.Serializable] class Reference
        {
            public string id, faction, title;
            public Vector3 min, max;
            public List<BindPoint> joints = new List<BindPoint>();
        }
        [System.Serializable] class References
        {
            public List<Reference> models = new List<Reference>();
        }
        public static void ExportSkeletons()
        {
            var refs = new References();
            void Add(string id, string faction, string title, int heads = 0, Strain variant = 0)
            {
                var builder = CreateBuilder(id);
                if (!FrontierModel(id, builder)) Recipe(id, builder, heads, false);
                if (variant != 0) Crest(builder, variant);
                var rig = builder.Build(id);
                var entry = new Reference {
                    id = variant != 0 ? "crest_" + (int)variant : heads == 0 ? id : id + "_" + heads,
                    faction = faction, title = title, min = rig.Mesh.bounds.min, max = rig.Mesh.bounds.max
                };
                for (int i = variant != 0 ? rig.Joints.Length - 1 : 0; i < rig.Joints.Length; ++i)
                {
                    var j = rig.Joints[i];
                    entry.joints.Add(new BindPoint {
                        name = j.Name, motion = j.Motion.ToString(), code = (int)j.Motion,
                        parent = j.Parent, phase = j.Phase, pivot = j.Pivot, axis = j.Axis
                    });
                }
                refs.models.Add(entry);
                Object.DestroyImmediate(rig.Mesh);
            }
            foreach (var card in BattleManual.Cards())
            {
                if (card.Kind != "unit") continue;
                if (card.Id == "multi_shooter")
                    for (int i = 2; i <= 7; ++i) Add(card.Id, card.Faction, card.Name, i);
                else Add(card.Id, card.Faction, card.Name);
            }
            foreach (var threat in Threat.All) Add(threat.Key, "enemy", threat.Name);
            for (int i = 1; i <= (int)Strain.Time; ++i) Add("crawler", "enemy", Threat.Axes[i], 0, (Strain)i);
            File.WriteAllText(Path.Combine(Application.dataPath, "../Sockets.json"), JsonUtility.ToJson(refs));
        }
    }
}
#endif
