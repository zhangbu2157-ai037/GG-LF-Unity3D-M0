using System.Collections.Generic;
using UnityEngine;
using GeneGearSim.Canonical;

// 表现数据层：把模拟离散状态转成连续 3D 变换，与模拟解耦。
// 模拟只给 (row, col/ColF, hp, cooldown)；这里负责平滑插值、朝向、姿态判定。
namespace GeneGearView
{
    public enum Pose { Idle, Attack, Wounded }

    public sealed class EntityViewState
    {
        public int Id;
        public bool IsEnemy;
        public string Faction = "";
        public string DefId = "";
        public Vector3 TargetPos;
        public Vector3 SmoothPos;
        public float FacingYaw;
        public Pose Pose;
        public float HpFrac = 1f;
        public double Hp, MaxHp, Shield, Stability = 100, Cooldown;
        public string DisplayName = "";
        public string StatusText = "";
        public bool Seen;
    }

    public sealed class ViewState
    {
        public readonly Dictionary<int, EntityViewState> Units = new Dictionary<int, EntityViewState>();
        public readonly Dictionary<int, EntityViewState> Enemies = new Dictionary<int, EntityViewState>();

        // 格子坐标 -> 世界坐标：col 沿 +X（敌人从右向左推进），row 沿 +Z
        public static Vector3 CellToWorld(double row, double col, int rows, int cols)
        {
            return new Vector3((float)col - (cols - 1) * 0.5f, 0f, (rows - 1) * 0.5f - (float)row);
        }

        public void Sync(CanonicalSimulation sim, float dt)
        {
            foreach (var kv in Units) kv.Value.Seen = false;
            foreach (var kv in Enemies) kv.Value.Seen = false;

            foreach (var u in sim.Units)
            {
                if (!u.Alive) continue;
                var s = Get(Units, u.Id, false);
                s.Faction = u.Def != null ? u.Def.Faction : sim.FactionId;
                s.DefId = u.Def != null ? u.Def.Id : "";
                s.TargetPos = CellToWorld(u.Row, u.Col, sim.Rows, sim.Cols);
                s.FacingYaw = 90f; // 面向 +X 迎敌
                s.HpFrac = u.MaxHp > 0 ? Mathf.Clamp01((float)(u.Hp / u.MaxHp)) : 1f;
                s.Pose = s.HpFrac < 0.5f ? Pose.Wounded
                       : u.Cooldown > 0.6 ? Pose.Attack : Pose.Idle;
                s.Hp = u.Hp; s.MaxHp = u.MaxHp; s.Shield = u.ShieldHp;
                s.Stability = u.Stability; s.Cooldown = u.Cooldown;
                s.DisplayName = u.Def != null ? u.Def.Name : "";
                s.StatusText = (u.ShieldHp > 1 ? "盾" + u.ShieldHp.ToString("0") + " " : "")
                    + (u.Stability < 100 ? "稳" + u.Stability.ToString("0") + " " : "")
                    + (u.Cooldown > 0.05 ? "CD" + u.Cooldown.ToString("0.0") : "");
                s.Seen = true;
            }
            foreach (var e in sim.Enemies)
            {
                if (!e.Alive) continue;
                var s = Get(Enemies, e.Id, true);
                s.Faction = "enemy";
                s.DefId = e.Def != null ? e.Def.Id : "";
                double row = e.PosRow > 0 ? e.PosRow : e.Row;
                s.TargetPos = CellToWorld(row, e.ColF, sim.Rows, sim.Cols);
                s.FacingYaw = -90f; // 面向 -X 推进
                s.HpFrac = e.MaxHp > 0 ? Mathf.Clamp01((float)(e.Hp / e.MaxHp)) : 1f;
                s.Pose = s.HpFrac < 0.5f ? Pose.Wounded
                       : e.AttackCooldown > 0.6 ? Pose.Attack : Pose.Idle;
                s.Hp = e.Hp; s.MaxHp = e.MaxHp; s.Cooldown = e.AttackCooldown;
                s.DisplayName = e.Def != null ? e.Def.Name : "";
                s.StatusText = (e.SlowTimer > 0 ? "减速 " : "")
                    + (e.StunTimer > 0 ? "眩晕 " : "")
                    + (e.MarkTimer > 0 ? "标记 " : "")
                    + (e.AttackCooldown > 0.05 ? "CD" + e.AttackCooldown.ToString("0.0") : "");
                s.Seen = true;
            }
            Smooth(Units, dt); Smooth(Enemies, dt);
            Prune(Units); Prune(Enemies);
        }

        private static EntityViewState Get(Dictionary<int, EntityViewState> map, int id, bool enemy)
        {
            EntityViewState s;
            if (!map.TryGetValue(id, out s))
            {
                s = new EntityViewState { Id = id, IsEnemy = enemy };
                map[id] = s;
            }
            return s;
        }
        private static void Smooth(Dictionary<int, EntityViewState> map, float dt)
        {
            foreach (var kv in map)
            {
                var s = kv.Value;
                if (s.SmoothPos == Vector3.zero && s.TargetPos != Vector3.zero) s.SmoothPos = s.TargetPos;
                float k = 1f - Mathf.Exp(-10f * dt); // 帧率无关平滑
                s.SmoothPos = Vector3.Lerp(s.SmoothPos, s.TargetPos, k);
            }
        }
        private static void Prune(Dictionary<int, EntityViewState> map)
        {
            var dead = new List<int>();
            foreach (var kv in map) if (!kv.Value.Seen) dead.Add(kv.Key);
            foreach (var id in dead) map.Remove(id);
        }
    }
}
