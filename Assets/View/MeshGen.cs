using System.Collections.Generic;
using UnityEngine;

// 程序化网格生成器：3A 管线「高模雕刻→重拓扑→烘焙」的程序化等价。
// 车削(lathe)/管线(tube 沿曲线)/挤出(extrude)/噪声位移团(blob)/齿轮/环，
// 替代简单几何体拼搭；每个零件是连续曲面，合并为单网格多子网格（按材质角色）。
// 独立的顶盖和叶背保留硬边；按配方共享网格和材质。
namespace GeneGearView
{
    public sealed class MeshBuilder
    {
        // Reduce only radial tessellation. Bone locations, silhouette profiles and
        // the articulated segments on a weapon, jaw or leg remain unchanged.
        internal bool Reduced;
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        public int TriCount { get { int n = 0; foreach (var t in tris) n += t.Count / 3; return n; } }
        internal int VertexCount => verts.Count;
        internal Vector3 Vertex(int index) => verts[index];

        private int V(Vector3 p, Vector2 uv) { verts.Add(p); uvs.Add(uv); return verts.Count - 1; }
        private void Tri(int mat, int a, int b, int c) { tris[mat].Add(a); tris[mat].Add(b); tris[mat].Add(c); }
        private void Quad(int mat, int a, int b, int c, int d) { Tri(mat, a, b, c); Tri(mat, a, c, d); }

        // Clockwise in XZ. Duplicate the vertices along the lip to retain a cut stone edge.
        internal static Mesh Flagstone()
        {
            var b = new MeshBuilder();
            var rim = new[] {
                new Vector2(.5f,.45f),new Vector2(.5f,-.45f),
                new Vector2(.45f,-.5f),new Vector2(-.45f,-.5f),
                new Vector2(-.5f,-.45f),new Vector2(-.5f,.45f),
                new Vector2(-.45f,.5f),new Vector2(.45f,.5f)
            };
            int Corner(int i, float y, float width)
            {
                Vector2 p = rim[i%8]*width;
                return b.V(new Vector3(p.x,y,p.y),p+Vector2.one*.5f);
            }
            int center = b.V(Vector3.up*.5f,Vector2.one*.5f);
            for (int i=0;i<8;i++)
            {
                b.Tri(0,center,Corner(i,.5f,.93f),Corner(i+1,.5f,.93f));
                b.Quad(0,Corner(i,.5f,.93f),Corner(i,.29f,1),Corner(i+1,.29f,1),Corner(i+1,.5f,.93f));
                int Side(int j, float y, float u)
                {
                    Vector2 p = rim[j%8];
                    return b.V(new Vector3(p.x,y,p.y),new Vector2(u,y*.16f+.45f));
                }
                b.Quad(0,Side(i,.29f,0),Side(i,-.5f,0),Side(i+1,-.5f,1),Side(i+1,.29f,1));
            }
            var mesh = b.Build("Bevelled flagstone");
            mesh.subMeshCount = 1;
            mesh.RecalculateTangents();
            return mesh;
        }

        // 车削：profile 为 (半径, 高度) 折线，绕 Y 轴旋转；seg 径向分段
        public void Lathe(Vector2[] profile, int mat, Matrix4x4 m, int seg = 18, float arc = 360f, float arcStart = 0f)
        {
            if (Reduced && seg>7) seg=Mathf.Max(6,(seg+1)/2);
            int rings = profile.Length;
            var idx = new int[rings, seg + 1];
            for (int i = 0; i < rings; i++)
                for (int j = 0; j <= seg; j++)
                {
                    float a = (arcStart + arc * j / seg) * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Cos(a) * profile[i].x, profile[i].y, Mathf.Sin(a) * profile[i].x);
                    idx[i, j] = V(m.MultiplyPoint3x4(p), new Vector2(j / (float)seg, i / (float)(rings - 1)));
                }
            bool descending = profile[rings - 1].y < profile[0].y;
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < seg; j++)
                    if (descending) Quad(mat, idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j]);
                    else Quad(mat, idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]);
            if (arc >= 360f)
            {
                int bottom = descending ? rings - 1 : 0;
                int top = descending ? 0 : rings - 1;
                Cap(idx, bottom, seg, m.MultiplyPoint3x4(Vector3.up * profile[bottom].y), mat, false);
                Cap(idx, top, seg, m.MultiplyPoint3x4(Vector3.up * profile[top].y), mat, true);
            }
        }

        private void Cap(int[,] idx, int row, int seg, Vector3 center, int mat, bool reverse)
        {
            int hub = V(center, Vector2.zero);
            for (int i = 0; i < seg; i++) V(verts[idx[row, i]], uvs[idx[row, i]]);
            for (int i = 0; i < seg; i++)
            {
                int a = hub + 1 + i, b = hub + 1 + (i + 1) % seg;
                if (reverse) Tri(mat, hub, b, a);
                else Tri(mat, hub, a, b);
            }
        }

        // 管线：沿折线/曲线扫掠圆截面，半径首尾插值（根须/触手/炮管/藤蔓）
        public void Tube(Vector3[] pts, float r0, float r1, int mat, Matrix4x4 m, int seg = 8)
        {
            if (Reduced && seg>4) seg=Mathf.Max(4,(seg+1)/2);
            var idx = new int[pts.Length, seg + 1];
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 tangent = (pts[Mathf.Min(i + 1, pts.Length - 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                Vector3 n = Vector3.Cross(tangent, Vector3.up);
                if (n.sqrMagnitude < 0.01f) n = Vector3.Cross(tangent, Vector3.right);
                n.Normalize();
                Vector3 b = Vector3.Cross(tangent, n);
                float r = Mathf.Lerp(r0, r1, pts.Length == 1 ? 0f : i / (float)(pts.Length - 1));
                for (int j = 0; j <= seg; j++)
                {
                    float a = j / (float)seg * Mathf.PI * 2f;
                    var p = pts[i] + (n * Mathf.Cos(a) + b * Mathf.Sin(a)) * r;
                    idx[i, j] = V(m.MultiplyPoint3x4(p), new Vector2(j / (float)seg, i));
                }
            }
            for (int i = 0; i < pts.Length - 1; i++)
                for (int j = 0; j < seg; j++)
                    Quad(mat, idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j]);
            Cap(idx, 0, seg, m.MultiplyPoint3x4(pts[0]), mat, true);
            Cap(idx, pts.Length - 1, seg, m.MultiplyPoint3x4(pts[pts.Length - 1]), mat, false);
        }

        // 噪声位移团：经纬球 + fbm 位移（有机体/岩石/孢囊），seed 决定形态
        public void Blob(float radius, float noiseAmp, int seed, int mat, Matrix4x4 m, int lat = 12, int lon = 16)
        {
            if (Reduced) { lat=Mathf.Max(4,lat/2); lon=Mathf.Max(6,lon/2); }
            var idx = new int[lat + 1, lon + 1];
            for (int i = 0; i <= lat; i++)
            {
                float phi = i / (float)lat * Mathf.PI;
                for (int j = 0; j <= lon; j++)
                {
                    float theta = j / (float)lon * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                    float n = Noise3(dir * 2.2f + new Vector3(seed * 3.7f, seed * 1.3f, seed * 2.9f));
                    float r = radius * (1f + (n - 0.5f) * 2f * noiseAmp);
                    idx[i, j] = V(m.MultiplyPoint3x4(dir * r), new Vector2(j / (float)lon, i / (float)lat));
                }
            }
            for (int i = 0; i < lat; i++)
                for (int j = 0; j < lon; j++)
                    Quad(mat, idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j]);
        }

        // 环（torus）：观测环/引力环
        public void Ring(float radius, float tube, int mat, Matrix4x4 m, int seg = 28, int tubeSeg = 8)
        {
            if (Reduced) { seg=Mathf.Max(8,seg/2); tubeSeg=Mathf.Max(4,tubeSeg/2); }
            var idx = new int[seg + 1, tubeSeg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var center = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                for (int j = 0; j <= tubeSeg; j++)
                {
                    float b = j / (float)tubeSeg * Mathf.PI * 2f;
                    var p = center + new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b)) * tube;
                    idx[i, j] = V(m.MultiplyPoint3x4(p), new Vector2(i / (float)seg, j / (float)tubeSeg));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tubeSeg; j++)
                    Quad(mat, idx[i, j], idx[i, j + 1], idx[i + 1, j + 1], idx[i + 1, j]);
        }

        // 挤出：2D 多边形沿 Z 挤出（棱镜/装甲板/齿轮坯），带倒角感的两段斜面
        public void Extrude(Vector2[] poly, float depth, int mat, Matrix4x4 m)
        {
            int n = poly.Length;
            float area = 0;
            for (int i = 0; i < n; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % n];
                area += p.x * q.y - p.y * q.x;
            }
            var front = new int[n]; var back = new int[n];
            for (int i = 0; i < n; i++)
            {
                var p = poly[area < 0 ? n - 1 - i : i];
                front[i] = V(m.MultiplyPoint3x4(new Vector3(p.x, p.y, depth * 0.5f)), p);
                back[i] = V(m.MultiplyPoint3x4(new Vector3(p.x, p.y, -depth * 0.5f)), p);
            }
            // 现有轮廓均为凸形，齿轮是以中心为核的星形。从中心扇出避免跨过齿槽。
            Vector2 center = Vector2.zero;
            foreach (Vector2 p in poly) center += p;
            center /= n;
            int face = V(m.MultiplyPoint3x4(new Vector3(center.x, center.y, depth * .5f)), center);
            int rear = V(m.MultiplyPoint3x4(new Vector3(center.x, center.y, -depth * .5f)), center);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(mat, face, front[i], front[j]);
                Tri(mat, rear, back[j], back[i]);
                Quad(mat, V(verts[front[i]], Vector2.up), V(verts[back[i]], Vector2.zero),
                          V(verts[back[j]], Vector2.right), V(verts[front[j]], Vector2.one));
            }
        }

        // 齿轮：齿形多边形挤出 + 中心孔近似（轴芯另加）
        public void Gear(float radius, int teeth, float depth, int mat, Matrix4x4 m)
        {
            var poly = new List<Vector2>();
            for (int i = 0; i < teeth; i++)
            {
                float a = i / (float)teeth * Mathf.PI * 2f;
                float step = Mathf.PI * 2f / teeth;
                poly.Add(Polar(radius * 0.82f, a));
                poly.Add(Polar(radius, a + step * 0.28f));
                poly.Add(Polar(radius, a + step * 0.52f));
                poly.Add(Polar(radius * 0.82f, a + step * 0.8f));
            }
            Extrude(poly.ToArray(), depth, mat, m);
        }
        private static Vector2 Polar(float r, float a) { return new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r); }

        // 叶/刃：弯曲渐细的双面叶片（叶瓣/翅/鳍）
        public void Blade(float len, float width, float bend, int mat, Matrix4x4 m, int seg = 6)
        {
            var left = new int[seg + 1]; var right = new int[seg + 1]; var mid = new int[seg + 1];
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float w = width * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.15f)) * (1f - t * 0.55f);
                var c = new Vector3(0f, t * len, bend * t * t);
                left[i] = V(m.MultiplyPoint3x4(c + new Vector3(-w, 0f, -w * 0.35f)), new Vector2(0, t));
                mid[i] = V(m.MultiplyPoint3x4(c + new Vector3(0f, 0f, w * 0.3f)), new Vector2(0.5f, t));
                right[i] = V(m.MultiplyPoint3x4(c + new Vector3(w, 0f, -w * 0.35f)), new Vector2(1, t));
            }
            // 叶片背面需独立顶点，否则重算法线会让正反面相消。
            int back = verts.Count;
            int offset = back - left[0];
            for (int i = left[0]; i < back; i++) V(verts[i], uvs[i]);
            for (int i = 0; i < seg; i++)
            {
                Quad(mat, left[i], left[i + 1], mid[i + 1], mid[i]);
                Quad(mat, mid[i], mid[i + 1], right[i + 1], right[i]);
                Quad(mat, offset + left[i], offset + mid[i], offset + mid[i + 1], offset + left[i + 1]);
                Quad(mat, offset + mid[i], offset + right[i], offset + right[i + 1], offset + mid[i + 1]);
            }
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = tris.Length;
            for (int i = 0; i < tris.Length; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Noise3(Vector3 p)
        {
            // 值噪声 fbm（确定性，seed 由偏移决定）
            float s = 0f, amp = 0.5f;
            for (int o = 0; o < 3; o++)
            {
                Vector3 q = p * (1f + o * 1.7f);
                int xi = Mathf.FloorToInt(q.x), yi = Mathf.FloorToInt(q.y), zi = Mathf.FloorToInt(q.z);
                float xf = q.x - xi, yf = q.y - yi, zf = q.z - zi;
                float u = xf * xf * (3 - 2 * xf), v = yf * yf * (3 - 2 * yf), w = zf * zf * (3 - 2 * zf);
                float c000 = Hash(xi, yi, zi), c100 = Hash(xi + 1, yi, zi), c010 = Hash(xi, yi + 1, zi), c110 = Hash(xi + 1, yi + 1, zi);
                float c001 = Hash(xi, yi, zi + 1), c101 = Hash(xi + 1, yi, zi + 1), c011 = Hash(xi, yi + 1, zi + 1), c111 = Hash(xi + 1, yi + 1, zi + 1);
                s += amp * Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(c000, c100, u), Mathf.Lerp(c010, c110, u), v),
                                      Mathf.Lerp(Mathf.Lerp(c001, c101, u), Mathf.Lerp(c011, c111, u), v), w);
                amp *= 0.5f;
            }
            return s;
        }
        private static float Hash(int x, int y, int z)
        {
            int h = x * 374761393 + y * 668265263 + z * 1274126177;
            h = (h ^ (h >> 13)) * 1103515245;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    public static class M
    {
        public static Matrix4x4 T(float x, float y, float z) { return Matrix4x4.Translate(new Vector3(x, y, z)); }
        public static Matrix4x4 R(float x, float y, float z) { return Matrix4x4.Rotate(Quaternion.Euler(x, y, z)); }
        public static Matrix4x4 S(float x, float y, float z) { return Matrix4x4.Scale(new Vector3(x, y, z)); }
        public static Matrix4x4 TRS(Vector3 p, Vector3 e, Vector3 s) { return Matrix4x4.TRS(p, Quaternion.Euler(e), s); }
    }
}
