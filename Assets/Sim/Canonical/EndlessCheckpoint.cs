using System;
using System.IO;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        // After CompleteWave: rewards, repair and expansion are final. No live enemies,
        // pending spawns or open report. The new simulation already owns the rule tables.
        const int BoundaryVersion = 2;

        internal string CaptureBoundary(uint seed, int tick)
        {
            if (!Endless || Phase != SimPhase.Prep || Enemies.Count != 0 || SpawnQueue.Count != 0 ||
                currentReport != null) throw new InvalidOperationException();
            using (var buffer = new MemoryStream())
            using (var output = new BinaryWriter(buffer))
            {
                output.Write(BoundaryVersion);
                output.Write(seed);
                output.Write(tick);
                new BoundaryCodec(null,output).Transfer(this);
                return Convert.ToBase64String(buffer.ToArray());
            }
        }

        internal bool RestoreBoundary(string text, uint seed, int tick)
        {
            try
            {
                using (var buffer = new MemoryStream(Convert.FromBase64String(text)))
                using (var input = new BinaryReader(buffer))
                {
                    int version = input.ReadInt32();
                    if (!Endless || version < 1 || version > BoundaryVersion || input.ReadUInt32() != seed ||
                        input.ReadInt32() != tick) return false;
                    new BoundaryCodec(input,null,version).Transfer(this);
                    return buffer.Position == buffer.Length && Core > 0 && ClearedWave > 0 &&
                        WaveIndex == ClearedWave && reports.Count > 0 && reports[reports.Count-1].Wave == ClearedWave;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                ex is ArgumentException || ex is FormatException) { return false; }
        }

        // One field order for both directions. Keep doubles lossless, including timer residuals.
        sealed class BoundaryCodec
        {
            readonly BinaryReader reader;
            readonly BinaryWriter writer;
            bool Reading => reader != null;

            readonly int version;
            public BoundaryCodec(BinaryReader reader, BinaryWriter writer, int version = BoundaryVersion)
            {
                this.version = version;
                this.reader = reader;
                this.writer = writer;
            }

            void Field(ref int x) { if (Reading) x = reader.ReadInt32(); else writer.Write(x); }
            void Field(ref uint x) { if (Reading) x = reader.ReadUInt32(); else writer.Write(x); }
            void Field(ref bool x) { if (Reading) x = reader.ReadBoolean(); else writer.Write(x); }
            void Field(ref double x) { if (Reading) x = reader.ReadDouble(); else writer.Write(x); }
            void Field(ref string x)
            {
                if (Reading) x = reader.ReadBoolean() ? reader.ReadString() : null;
                else { writer.Write(x != null); if (x != null) writer.Write(x); }
            }

            void Items<T>(List<T> list, Action<T> transfer) where T : class, new()
            {
                if (Reading)
                {
                    list.Clear();
                    for (int n = WaveReport.CountFrom(reader); n > 0; n--)
                    {
                        var item = new T();
                        transfer(item);
                        list.Add(item);
                    }
                }
                else
                {
                    writer.Write(list.Count);
                    foreach (var item in list) transfer(item);
                }
            }

            void Strings(List<string> list)
            {
                if (Reading)
                {
                    list.Clear();
                    for (int n = WaveReport.CountFrom(reader); n > 0; n--) list.Add(reader.ReadString());
                }
                else { writer.Write(list.Count); foreach (var x in list) writer.Write(x); }
            }

            void Integers(List<int> list)
            {
                if (Reading)
                {
                    list.Clear();
                    for (int n = WaveReport.CountFrom(reader); n > 0; n--) list.Add(reader.ReadInt32());
                }
                else { writer.Write(list.Count); foreach (var x in list) writer.Write(x); }
            }

            void Unit(CanonicalUnit u)
            {
                Field(ref u.Id); Field(ref u.CardId); Field(ref u.Ability);
                Field(ref u.Row); Field(ref u.Col); Field(ref u.Size); Field(ref u.Hp); Field(ref u.MaxHp);
                Field(ref u.Damage); Field(ref u.Interval); Field(ref u.Range); Field(ref u.Stability);
                Field(ref u.ModG); Field(ref u.ModM); Field(ref u.Shield); Field(ref u.LastDamagedAt);
                Field(ref u.Cooldown); Field(ref u.VineCooldown); Field(ref u.AbilityTimer);
                Field(ref u.BonusCooldown); Field(ref u.SuppressTimer); Field(ref u.UpgradeSuppressTimer);
                Field(ref u.Regen); Field(ref u.VineSpring); Field(ref u.Level);
                Field(ref u.ShieldHp); Field(ref u.ShieldMax); Field(ref u.ShieldAuraMax);
                Field(ref u.LastShieldDamageAt);
                Field(ref u.ObsHigh); Field(ref u.ObsSpace); Field(ref u.ObsScatter);
                Field(ref u.PhaseTimer); Field(ref u.HighDecayTimer);
                Field(ref u.ImmuneReality); Field(ref u.BaseImmuneReality);
                Field(ref u.RewindCharm); Field(ref u.RewindCharmSpent);
                Field(ref u.CharmPhase); Field(ref u.CharmHealTime); Field(ref u.CharmBypassed);
                Field(ref u.EmpActivationTimer); Field(ref u.HasteTimer); Field(ref u.HasteBonus);
                Field(ref u.MoveStartTime); Field(ref u.MoveDuration);
                Field(ref u.MoveFromRow); Field(ref u.MoveFromCol); Field(ref u.EnergyActive);
                Field(ref u.CurveDrain); Field(ref u.SynergyLevel);
                if (Reading)
                {
                    u.Def = GameData.Card(u.CardId) ?? throw new InvalidDataException();
                    for (int n = WaveReport.CountFrom(reader); n > 0; n--)
                        u.ShieldSources.Add(reader.ReadInt32(),reader.ReadDouble());
                    for (int n = WaveReport.CountFrom(reader); n > 0; n--)
                        u.MovePath.Add(new MovePoint(reader.ReadDouble(),reader.ReadDouble()));
                }
                else
                {
                    writer.Write(u.ShieldSources.Count);
                    foreach (var p in u.ShieldSources) { writer.Write(p.Key); writer.Write(p.Value); }
                    writer.Write(u.MovePath.Count);
                    foreach (var p in u.MovePath) { writer.Write(p.Row); writer.Write(p.Col); }
                }
                Items(u.RadWaves,x => {
                    Field(ref x.Row); Field(ref x.Col); Field(ref x.Age); Field(ref x.MaxRadius); Field(ref x.Duration); Field(ref x.TickTimer); Field(ref x.Damage);
                    Field(ref x.PrimaryId); Field(ref x.Done);
                    if (Reading)
                    {
                        for (int n = WaveReport.CountFrom(reader); n > 0; n--) x.Hit.Add(reader.ReadInt32());
                    }
                    else { writer.Write(x.Hit.Count); foreach (int id in x.Hit) writer.Write(id); }
                });
            }

            public void Transfer(CanonicalSimulation s)
            {
                Field(ref s.Rows); Field(ref s.Cols); Field(ref s.Time); Field(ref s.WaveIndex);
                Field(ref s.ClearedWave); Field(ref s.PrepRemaining); Field(ref s.PrepDuration);
                Field(ref s.Energy); Field(ref s.Core); Field(ref s.CoreMax);
                Field(ref s.WaveHpMul); Field(ref s.WaveDmgMul); Field(ref s.BenchCap);
                Field(ref s.obsBeamClock); Field(ref s.WarehouseCap); Field(ref s.SolarChain);
                Field(ref s.SolarLastAt); Field(ref s.EnergyBrownout); Field(ref s.PrionTotal);
                Field(ref s.PrionTimer); Field(ref s.MoteTimer); Field(ref s.MoteRngState);
                Field(ref s.SpawnTimer); Field(ref s.SpawnPulseWait); Field(ref s.SpawnPulseSize);
                Field(ref s.SpawnDone); Field(ref s.SpawnTotal); Field(ref s.RngState);
                Field(ref s.NextEntityId); Field(ref s.LastError);
                Field(ref s.StatKills); Field(ref s.StatElites); Field(ref s.StatInherited); Field(ref s.StatModsInstalled); Field(ref s.StatPartsCollected);
                Field(ref s.StatLeaks); Field(ref s.StatPrionsCleared); Field(ref s.StatVinesPurged); Field(ref s.StatWavesCleared);
                Field(ref s.StatEnergyCollected); Field(ref s.StatWeakened);
                if (Reading)
                {
                    CampaignSize(s.ClearedWave,true,true,out int rows,out int cols);
                    if (s.Rows != rows || s.Cols != cols) throw new InvalidDataException();
                    s.Cells = new WebCell[rows,cols];
                }
                for (int r = 0; r < s.Rows; r++)
                for (int c = 0; c < s.Cols; c++)
                {
                    if (Reading) s.Cells[r,c] = new WebCell();
                    var x = s.Cells[r,c];
                    if (Reading) x.Terrain = (WebTerrain)reader.ReadInt32();
                    else writer.Write((int)x.Terrain);
                    Field(ref x.Prion); Field(ref x.Phase); Field(ref x.PrionBlockUntil);
                    Field(ref x.VineOwner); Field(ref x.VineSlow); Field(ref x.VineRegen);
                }
                foreach (var slot in s.Cards)
                {
                    if (!Reading) writer.Write(slot.DefId);
                    else if (reader.ReadString() != slot.DefId) throw new InvalidDataException();
                    Field(ref slot.Cooldown);
                }
                Items(s.Units,Unit);
                Items(s.Bench,Unit);
                Items(s.PendingShots,x => {
                    // Targets have died or leaked. UpdatePendingShots reacquires at fire time.
                    int id = x.Unit?.Id ?? 0;
                    Field(ref id);
                    if (Reading) x.Unit = s.Units.Find(u => u.Id == id);
                    if (version >= 2) Field(ref x.Head); // v1 had no muzzle index, default to head 0.
                    Field(ref x.Delay);
                    Field(ref x.Damage);
                });
                Items(s.Projectiles,x => {
                    Field(ref x.Id); Field(ref x.Row); Field(ref x.RowF); Field(ref x.Col);
                    Field(ref x.DirRow); Field(ref x.DirCol); Field(ref x.Traveled); Field(ref x.MaxTravel);
                    Field(ref x.Damage); Field(ref x.SourceCard); Field(ref x.SourceUnitId);
                });
                Items(s.AcidCells,x => {
                    Field(ref x.Row); Field(ref x.Col); Field(ref x.ExpiresAt); Field(ref x.Source);
                    Field(ref x.Dps);
                });
                Items(s.Corpses,x => {
                    Field(ref x.Id); Field(ref x.Row); Field(ref x.Col); Field(ref x.Name);
                    Field(ref x.Life); Field(ref x.MaxLife);
                    Strings(x.Mods);
                });
                Items(s.GravityLensFields,x => {
                    Field(ref x.Row); Field(ref x.Col); Field(ref x.ExpiresAt); Field(ref x.NextTick);
                });
                Items(s.ObserverActivationFields,x => {
                    Field(ref x.Row); Field(ref x.Col); Field(ref x.ExpiresAt);
                });
                Items(s.ShockFields,x => {
                    Field(ref x.Row); Field(ref x.Col); Field(ref x.Radius); Field(ref x.ExpiresAt);
                    Integers(x.CellKeys);
                });
                Items(s.Graveyard,x => {
                    Field(ref x.CardId); Field(ref x.Row); Field(ref x.Col);
                });
                Items(s.Motes,x => {
                    Field(ref x.Id); Field(ref x.Row);
                    Field(ref x.ColF); Field(ref x.Life); Field(ref x.MaxLife); Field(ref x.Phase); Field(ref x.Value);
                });
                Strings(s.Warehouse);
                Integers(s.SpawnBatches);
                Integers(s.SpawnPulseIds);
                if (Reading)
                {
                    s.spawnPulseSet.Clear();
                    s.spawnPulseSet.UnionWith(s.SpawnPulseIds);
                    s.reports.AddRange(WaveReport.Unpack(reader.ReadString()));
                }
                else writer.Write(WaveReport.Pack(s.reports));
                // SoundEvents and Presented are transient output. Never play old cues on resume.
            }
        }
    }
}
