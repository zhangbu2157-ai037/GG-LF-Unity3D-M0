using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        public SpatialLab Lab { get; private set; }

        public static CanonicalSimulation CreateSpatialLab(uint seed = 42)
        {
            var s = new CanonicalSimulation("third",seed,campaign:true);
            s.Rows = 5;
            s.Cols = 9;
            s.Cells = s.CreateBoard(0);
            s.Lab = new SpatialLab(s);
            s.Energy = 220;
            s.Core = s.CoreMax = 40;
            s.PrepDuration = s.PrepRemaining = 0;
            // A compact, rebuildable test loadout. Keep the protocol's shared card data untouched.
            s.Cards.RemoveAll(slot => slot.DefId != "space_accumulator" && slot.DefId != "protocol_tower" &&
                slot.DefId != "phase_anchor" && slot.DefId != "observer" && slot.DefId != "overclock" &&
                slot.DefId != "emp_beacon");
            s.PlaceUnit(GameData.Card("space_accumulator"),1,0,null);
            s.PlaceUnit(GameData.Card("protocol_tower"),0,6,null);
            // Keep the outlet outside the mirror. Otherwise new copies appear inside a solid tower.
            s.PlaceUnit(GameData.Card("protocol_tower"),4,8,null);
            s.PlaceUnit(GameData.Card("observer"),4,1,null);
            s.PlaceUnit(GameData.Card("phase_anchor"),3,3,null);
            s.PlaceUnit(GameData.Card("overclock"),2,5,null);
            s.Lab.SyncDevices();
            return s;
        }

        void StartLabWave()
        {
            Lab.StartWave();
            WaveHpMul = WaveDmgMul = 1;
            SpawnTimer = .55;
            SpawnDone = 0;
            // A leads into B's defended lane. Wave two approaches the other side of the mirror.
            // The last wave starts with a symmetric, equal-speed mass comparison.
            void Add(string type,int row) => SpawnQueue.Add(new SpawnEntry { Type = type, Row = row });
            switch (ActiveWaveId)
            {
                case 1:
                    Add("crawler",0); Add("crawler",0); Add("biter",0);
                    break;
                case 2:
                    Add("crawler",3); Add("biter",3); Add("crawler",0); Add("biter",3);
                    break;
                case 3:
                    Add("crawler",1); Add("gearhost",3);
                    Add("crawler",3); Add("gearhost",1);
                    Add("biter",0); Add("crawler",1);
                    break;
            }
            SpawnTotal = SpawnQueue.Count;
        }

        void SpawnLabPulse(double step)
        {
            if (SpawnQueue.Count == 0) return;
            SpawnTimer -= step;
            if (SpawnTimer > 0) return;
            var next = SpawnQueue[0];
            SpawnQueue.RemoveAt(0);
            var enemy = SpawnEnemyAt(next.Type,next.Row,Cols-.5);
            enemy.Speed = ActiveWaveId == 3 ? 1 : .82;
            SpawnDone++;
            // Separate the equal-speed samples by one body length as their paths converge.
            SpawnTimer += ActiveWaveId != 3 ? 3.2 : SpawnDone%2 == 1 ? 1.1 : 3.9;
        }

        void LabPrep(double step)
        {
            // Manual staging, without free production, upkeep, passive damage or combat timers.
            foreach (var slot in Cards) slot.Cooldown = Math.Max(0,slot.Cooldown-step);
            Lab.SyncDevices();
        }

        public bool AffectsEnemy(CanonicalEnemy enemy,List<int[]> cells)
        {
            if (SpellHits(enemy,cells)) return true;
            var image = ImageOf(enemy.Id);
            if (image == null) return false;
            foreach (var cell in cells)
                if (cell[0] == image.Lane && Math.Abs(image.Col-cell[1]) <= .9) return true;
            return false;
        }

        // Mirror damage resolves against the one real enemy. This is also the only place that
        // credits a kill through a copy; ordinary death processing awards loot and score once.
        void DamageImage(MirrorImage image,double amount,string card)
        {
            if (Modern) { HitEcho(image,amount,card); return; }
            if (!image.Alive) return;
            var e = image.Enemy;
            image.LastHit = Time;
            DamageEnemy(e,amount,card);
            if (e.Alive) return;
            Lab.Wave.LinkedKills++;
            Lab.Present(new SpatialEvent(SpatialEventKind.LinkedKill,image.Row,image.Col,e.PosRow,e.ColF,e.Id));
        }

        // Keep the regular observer's attack delay, range, mark and scatter limit. Between an
        // original and its copy a single shot always has one target and one damage application.
        readonly struct LabTarget
        {
            public readonly CanonicalEnemy Enemy;
            public readonly MirrorImage Image;
            public LabTarget(CanonicalEnemy enemy,MirrorImage image) { Enemy=enemy; Image=image; }
        }

        void LabRanger(CanonicalUnit u,MirrorImage shooter,double step)
        {
            bool projected = shooter != null;
            if (projected)
            {
                if (Time < u.NextImageAttack) return;
            }
            else
            {
                u.Cooldown = Math.Max(0,u.Cooldown-step);
                if (u.Cooldown > 0) return;
            }
            int row = projected ? shooter.Lane : u.Row;
            var targets = new List<LabTarget>();
            foreach (var enemy in Enemies)
            {
                if (!enemy.Alive) continue;
                double dc = enemy.ColF-u.Col;
                bool InRange(int lane) => u.ObsSpace
                    ? (lane-row)*(lane-row)+dc*dc <= (u.Range+.08)*(u.Range+.08)
                    : lane==row && dc >= .02 && dc <= u.Range+.08;
                if (InRange(enemy.Row)) targets.Add(new LabTarget(enemy,null));
                else
                {
                    var image = Lab.ImageOf(enemy.Id);
                    if (image != null && InRange(image.Lane)) targets.Add(new LabTarget(enemy,image));
                }
            }
            if (targets.Count == 0)
            {
                if (projected) u.NextImageAttack = Time+.2;
                else u.Cooldown = .2;
                return;
            }
            targets.Sort((a,b) => {
                int diff = a.Enemy.ColF.CompareTo(b.Enemy.ColF);
                return diff == 0 ? a.Enemy.Id.CompareTo(b.Enemy.Id) : diff;
            });
            EmitSound("beam");
            double delay = ObsAttackDelay(u,true,1);
            if (projected)
            {
                shooter.LastShot = Time;
                u.NextImageAttack = Time + delay;
            }
            else u.FinishAttack(delay);
            int limit = 1 + (u.ObsScatter ? (int)u.Def.ScatterTargets : 0);
            for (int i=0; i<limit && i<targets.Count; i++)
            {
                var enemy = targets[i].Enemy;
                var image = targets[i].Image;
                double damage = u.Damage * (projected ? SpatialLab.MirrorPower : 1);
                if (enemy.MarkTimer > 0 && !enemy.Def.MarkImmune) damage *= (1+enemy.MarkAmount)*1.2;
                if (projected || image != null)
                {
                    if (projected) Lab.Wave.MirrorShots++;
                    Lab.Present(new SpatialEvent(SpatialEventKind.MirrorShot,row,u.Col,
                        image?.Row ?? enemy.PosRow,enemy.ColF,u.Id,enemy.Id));
                }
                else Cue(BattleCueType.Beam,u.Id,u.CardId,enemy.Row,enemy.ColF,enemy.Id);
                if (image != null) DamageImage(image,damage,u.CardId);
                else DamageEnemy(enemy,damage,u.CardId);
                if (enemy.Alive && !enemy.Def.MarkImmune)
                {
                    enemy.MarkTimer = Math.Max(enemy.MarkTimer,u.Def.MarkTime*1.3);
                    enemy.MarkAmount = Math.Max(enemy.MarkAmount,u.Def.Mark);
                }
            }
        }

        // Copies stay symmetrical. A projected ally intercepts a copy's melee strike ahead
        // of a real ally at the same cell, but can never stop the original's advance.
        void FightImages(double step)
        {
            if (!Lab.Reflecting) return;
            foreach (var image in Lab.Images)
            {
                if (!image.Alive) continue;
                if (!image.Hostile)
                {
                    LabRanger(image.Friend,image,step);
                    continue;
                }
                var e = image.Enemy;
                if (e.StunTimer > 0 || Time < e.NextImageAttack) continue;
                int col = (int)Math.Floor(image.Col+.5);
                MirrorImage guard = null;
                foreach (var other in Lab.Images)
                    if (!other.Hostile && other.Alive && other.Lane == image.Lane && other.Col == col)
                    { guard=other; break; }
                var victim = guard == null ? EnemyBlockerAt(image.Lane,col) : null;
                if (guard == null && victim == null) continue;
                e.NextImageAttack = Time+e.Interval;
                image.LastShot = Time;
                Lab.Present(new SpatialEvent(SpatialEventKind.MirrorStrike,image.Row,image.Col,
                    image.Lane,col,e.Id,guard?.SourceId ?? victim.Id));
                if (guard == null) { DamageUnit(victim,e.Damage,e.TypeId); continue; }
                guard.LastHit = Time;
                guard.Integrity -= e.Damage;
                if (guard.Integrity > 0) continue;
                var source = guard.Friend;
                source.ImageRecovery = SpatialLab.Recovery;
                source.ImmuneReality = true;
                Lab.Wave.ImagesLost++;
                Lab.Present(new SpatialEvent(SpatialEventKind.ImageLost,guard.Row,guard.Col,source.Row,source.Col,source.Id));
            }
        }

        public void FieldAcceleration(double row,double col,double mass,out double dr,out double dc) =>
            FieldAcceleration(row,col,mass,out dr,out dc,Units);

        void FieldAcceleration(double row,double col,double mass,out double dr,out double dc,List<CanonicalUnit> sources)
        {
            SampleSpatialAcceleration(row,col,out dr,out dc,sources);
            if (Lab == null && !Modern) return;
            dr /= Math.Max(1,mass);
            dc /= Math.Max(1,mass);
        }

        void RecordPull(CanonicalEnemy e,double step,double previousRow,double acceleration)
        {
            // Only the first two symmetric pairs start one row away at the same speed.
            // The final reinforcements approach from different distances and would bias the mean.
            if (e.ComparisonPair == 0 || e.SampleTime >= 1 || Math.Abs(acceleration)<1e-9) return;
            // Do not add a blocked interval, a disabled field or a jump to a one-second sample.
            if (e.SampleTime == 0 || Time-e.SampleLast > step+1e-9)
            {
                e.SampleStart = previousRow;
                e.SampleTime = 0;
            }
            e.SampleLast = Time;
            e.SampleTime += step;
            if (e.SampleTime+1e-9 < 1) return;
            e.SampleTime = 1;
            double moved = Math.Abs(e.PosRow-e.SampleStart);
            if (e.Mass > 1) { Lab.Wave.HeavyCount++; Lab.Wave.HeavyShift += moved; }
            else { Lab.Wave.LightCount++; Lab.Wave.LightShift += moved; }
        }
    }
}
