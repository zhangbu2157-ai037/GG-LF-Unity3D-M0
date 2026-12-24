using UnityEngine;

// 程序化低多边形 3D 模型（占位，待美术评审）：按阵营配色，姿态由旋转/缩放表达。
namespace GeneGearView
{
    public static class ModelFactory3D
    {
        public static Color FactionColor(string faction)
        {
            switch (faction)
            {
                case "plant": return new Color(0.37f, 0.82f, 0.48f);
                case "human": return new Color(0.38f, 0.66f, 1f);
                case "third": return new Color(0.71f, 0.55f, 1f);
                case "chaos": return new Color(0.95f, 0.76f, 0.31f);
                default: return new Color(0.88f, 0.35f, 0.31f); // enemy
            }
        }

        public static GameObject Build(string faction, bool isEnemy)
        {
            var root = new GameObject(isEnemy ? "Enemy3D" : "Unit3D");
            var main = FactionColor(faction);
            var deep = main * 0.35f;
            Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0), new Vector3(0.8f, 0.04f, 0.8f), deep);
            Part(root, PrimitiveType.Capsule, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.5f), main);
            Part(root, PrimitiveType.Sphere, new Vector3(0, 1.05f, 0), Vector3.one * 0.4f, Color.Lerp(main, Color.white, 0.35f));
            // 武器/特征件朝 +Z（根节点 yaw 决定实际朝向）
            var weapon = Part(root, PrimitiveType.Cylinder, new Vector3(0, 0.75f, 0.42f),
                              new Vector3(0.09f, 0.3f, 0.09f), deep);
            weapon.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            weapon.name = "Weapon";
            weapon.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off; // 细长武器投影成异常黑杠
            return root;
        }

        public static void ApplyPose(GameObject model, Pose pose, float time)
        {
            float lean = pose == Pose.Attack ? 20f : pose == Pose.Wounded ? -22f : Mathf.Sin(time * 2f) * 3f;
            float squash = pose == Pose.Wounded ? 0.78f : 1f;
            model.transform.localScale = new Vector3(1f, squash, 1f);
            var body = model.transform;
            body.localRotation = Quaternion.Euler(lean, body.localEulerAngles.y, 0f);
        }

        private static GameObject Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var p = GameObject.CreatePrimitive(type);
            p.transform.SetParent(parent.transform);
            p.transform.localPosition = pos;
            p.transform.localScale = scale;
            var col = p.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color;
            mat.SetFloat("_Glossiness", 0.35f);
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 占位模型不投影，避免异常杠影
            r.receiveShadows = true;
            return p;
        }
    }
}
