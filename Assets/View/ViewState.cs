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
        public RigPose Animation;
        public float Scale = 1f;
        private bool initialized;
        private bool eating;
        private CombatSignals previousSignals;
        public int HeadCount, Visited;
        public int Hand, Antibody, Mass;
        public bool ShowHand, DualLock;
        public float Exposure;
        public Strain Variant;
        public float HpFrac = 1f;
        public float ShieldFrac;
        public double Hp, MaxHp, Shield, Stability = 100, Cooldown;
        public string DisplayName = "";
        public bool Slowed, Stunned, Marked;
        internal bool ShowingLabel;
        internal bool Transited;
        internal double LastTransit;
        internal void Arrive(int turns)
        {
            SmoothPos=TargetPos;
            FacingYaw=(IsEnemy ? -90f : 90f)+90f*turns;
            Animation.Walking=0;
        }
        // Only hovered models need a label. Keep combat state numeric for all others.
        public string StatusText
        {
            get
            {
                string status = IsEnemy
                    ? (Slowed ? "减速 " : "") + (Stunned ? "眩晕 " : "") + (Marked ? "标记 " : "")
                    : (Shield > 1 ? "盾" + Shield.ToString("0") + " " : "")
                        + (Stability < 100 ? "稳" + Stability.ToString("0") + " " : "");
                return Cooldown > .05 ? status+"CD"+Cooldown.ToString("0.0") : status;
            }
        }
        public bool Seen;

        internal void Animate(float dt, double hp, double shield, double cooldown, CombatSignals signals,
                              bool stunned, bool moving, float hpFrac, bool eatingNow = false, bool construct = false,
                              int exitTurns=0)
        {
            var p = Animation;
            float idleYaw = (IsEnemy ? -90f : 90f)+90f*exitTurns;
            if (!initialized)
            {
                initialized = true;
                SmoothPos = TargetPos;
                FacingYaw = idleYaw;
                p = RigPose.Rest((Id * .618034f % 1f) * 5f);
                p.Spawn = 0f;
                if (construct) p.Assembly = 0f;
            }
            else
            {
                p.AttackAge += dt;
                p.HitAge += dt;
                // Continuous fields may deal damage every tick. Let a reaction finish before retriggering.
                bool continuous = DefId == "gravity_controller" || DefId == "protocol_tower";
                if (!stunned && ((signals.Attacks != previousSignals.Attacks &&
                    (!continuous || p.AttackAge >= .55f)) || (eatingNow && !eating)))
                    p.AttackAge = 0f;
                if (signals.Hits != previousSignals.Hits && p.HitAge >= .32f) p.HitAge = 0f;
            }
            previousSignals = signals;
            eating = eatingNow;
            Hp = hp; Shield = shield; Cooldown = cooldown;
            HpFrac = hpFrac;
            p.Stun = Mathf.MoveTowards(p.Stun, stunned ? 1f : 0f, dt * 10f);
            p.Injury = Mathf.MoveTowards(p.Injury, Mathf.Clamp01(1f - hpFrac * 2f), dt * 4f);
            p.Time += dt * (1f - p.Stun);
            p.Spawn = Mathf.Min(1f, p.Spawn + dt / .26f);
            p.Assembly = Mathf.Min(1f, p.Assembly + dt / .74f);
            Vector3 prev = SmoothPos;
            SmoothPos = Vector3.Lerp(prev, TargetPos, 1f - Mathf.Exp(-13f * dt));
            Vector3 delta = SmoothPos - prev;
            float distance = delta.magnitude;
            if (dt > 0f)
            {
                bool walking = !stunned && (IsEnemy || moving) && distance > dt * .035f;
                p.Walking = Mathf.MoveTowards(p.Walking, walking ? 1f : 0f, dt * 8f);
                if (walking)
                    p.Stride = Mathf.Repeat(p.Stride + distance * (2f * Mathf.PI / .408f), 2f * Mathf.PI);
                float yaw = walking && !IsEnemy ? Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg : idleYaw;
                FacingYaw = Mathf.MoveTowardsAngle(FacingYaw, yaw, 620f * dt);
            }
            Animation = p;
        }
    }

    public sealed class ViewState
    {
        public readonly Dictionary<int, EntityViewState> Units = new Dictionary<int, EntityViewState>();
        public readonly Dictionary<int, EntityViewState> Enemies = new Dictionary<int, EntityViewState>();

        private readonly List<int> removed = new List<int>();
        bool populated;

        // 格子坐标 -> 世界坐标：col 沿 +X（敌人从右向左推进），row 沿 -Z
        public static Vector3 CellToWorld(double row, double col, int rows, int cols)
        {
            return new Vector3((float)col - (cols - 1) * 0.5f, 0f, (rows - 1) * 0.5f - (float)row);
        }

        // Apply the same reflection to the interpolated root and forward vector.
        public static Vector3 MirrorPose(MirrorSegment face,Vector3 position,float yaw,int rows,int cols,out float heading)
        {
            var origin=CellToWorld(face.R0,face.C0,rows,cols);
            var normal=new Vector3((float)(face.R1-face.R0),0,(float)(face.C1-face.C0)).normalized;
            if (normal.sqrMagnitude<.5f) { heading=yaw; return position; }
            heading=2*Mathf.Atan2(normal.z,-normal.x)*Mathf.Rad2Deg-yaw;
            return origin+Vector3.Reflect(position-origin,normal);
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
                bool moving = u.MoveDuration > 0;
                var pos = moving ? CanonicalSimulation.MoveVisualPoint(u, (sim.Time - u.MoveStartTime) / u.MoveDuration)
                                 : new MovePoint(u.Row, u.Col);
                float half = (u.Size - 1) * .5f;
                s.TargetPos = CellToWorld(pos.Row + half, pos.Col + half, sim.Rows, sim.Cols);
                s.Scale = 1f + half * .55f;
                s.MaxHp = u.MaxHp;
                s.ShieldFrac = u.ShieldHp <= 0 ? 0 : u.ShieldMax > 0
                    ? Mathf.Clamp01((float)(u.ShieldHp/u.ShieldMax)) : 1f;
                s.Stability = u.Stability;
                s.Hand=u.Hand;
                s.ShowHand=sim.Modern && (u.Parts.Count>0 || u.Fused);
                s.Antibody=!s.ShowHand || u.Hand==0 ? 0 : u.Fused ? u.Lock : sim.Plan.Immunity(u.CardId,u.Hand);
                s.Exposure=(float)u.Exposure*.01f;
                s.HeadCount = u.HeadCount;
                s.DualLock = u.Fused && u.Lock==2;
                int exitTurns=u.NextTransit>sim.Time+1.78 ? u.ExitTurns : 0;
                if (s.LastTransit!=u.NextTransit)
                {
                    s.LastTransit=u.NextTransit;
                    s.Arrive(exitTurns);
                }
                s.Animate(dt, u.Hp, u.ShieldHp, u.Cooldown, u.Signals,
                          false, moving, u.MaxHp > 0 ? Mathf.Clamp01((float)(u.Hp / u.MaxHp)) : 1f,
                          construct:populated && u.Def?.Category=="build",exitTurns:exitTurns);
                s.DisplayName = u.Def != null ? u.Def.Name : "";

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
                // A portal disconnects two cells. Do not interpolate a walk through the intervening rows.
                s.Variant=e.Variant; s.HeadCount=e.Origin=="multi_shooter" ? Mathf.Max(2,e.GrayCount) : 0;
                int exitTurns=e.TransitUntil>sim.Time ? e.ExitTurns : 0;
                if (e.Transited != s.Transited || e.Visited!=s.Visited)
                {
                    s.Transited = e.Transited; s.Visited=e.Visited;
                    s.Arrive(exitTurns);
                }
                s.MaxHp = e.MaxHp;
                s.Animate(dt, e.Hp, 0, e.AttackCooldown, e.Signals, e.StunTimer > 0, true,
                          e.MaxHp > 0 ? Mathf.Clamp01((float)(e.Hp / e.MaxHp)) : 1f, e.EatLeft >= 0,exitTurns:exitTurns);
                s.DisplayName = e.Def != null ? sim.Modern ? e.DisplayName : e.Def.Name : "";
                s.Stability=e.Stability;
                s.Hand=e.Hand;
                s.ShowHand=sim.Modern && (e.Hand!=0 || e.MarkTimer>0);
                s.Mass=sim.Modern ? e.Mass : 0;
                s.Slowed = e.SlowTimer > 0;
                s.Stunned = e.StunTimer > 0;
                s.Marked = e.MarkTimer > 0;
                s.Exposure = s.Marked && e.Gray ? 1f : 0f;
                s.Seen = true;
            }
            Prune(Units); Prune(Enemies);
            populated=true;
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
        private void Prune(Dictionary<int, EntityViewState> map)
        {
            removed.Clear();
            foreach (var kv in map) if (!kv.Value.Seen) removed.Add(kv.Key);
            foreach (var id in removed) map.Remove(id);
        }
    }
}
