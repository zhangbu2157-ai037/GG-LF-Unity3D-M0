using System;
using System.IO;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    public sealed partial class CanonicalSimulation
    {
        // After CompleteWave: rewards, repair and expansion are final. No live enemies,
        // pending spawns or open report. The new simulation already owns the rule tables.
        // Versions 4 and 5 have the same fields. Their next wave uses different gate rules.
        // Field 3 writes v5 or v6 depending on side gates. Field 4 always
        // writes a per-node edge mask, and cannot be replayed as field 3.
        const int BoundaryVersion = 7;
        int CheckpointVersion => FieldRevision==4 ? 7 : 2+FieldRevision;

        internal string CaptureBoundary(uint seed, int tick)
        {
            if (!Endless || Phase != SimPhase.Prep || Enemies.Count != 0 || SpawnQueue.Count != 0 ||
                currentReport != null) throw new InvalidOperationException();
            using (var buffer = new MemoryStream())
            using (var output = new BinaryWriter(buffer))
            {
                int schema=CheckpointVersion;
                if (FieldRevision==3 && (Units.Exists(u=>u.Sides!=null) || Bench.Exists(u=>u.Sides!=null))) schema=6;
                output.Write(schema);
                output.Write(seed);
                output.Write(tick);
                new BoundaryCodec(null,output,schema).Transfer(this);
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
                    bool supported=Modern ? version==CheckpointVersion || FieldRevision==3 && version==6 : version<=2;
                    if (!supported ||
                        !Endless || version < 1 || version > BoundaryVersion || input.ReadUInt32() != seed ||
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

            void SideGates(CanonicalUnit u)
            {
                int mask=0;
                if (!Reading && u.Sides!=null)
                    for(int edge=0;edge<4;edge++) if (u.Sides[edge]!=null) mask|=1<<edge;
                Field(ref mask);
                if ((uint)mask>15 || (mask&(1<<u.Facing))!=0) throw new InvalidDataException();
                if (mask==0) return;
                if (Reading) u.Sides=new EdgePortal[4];
                for(int edge=0;edge<4;edge++)
                {
                    if ((mask&(1<<edge))==0) continue;
                    if (Reading) u.Sides[edge]=new EdgePortal { Node=u, Edge=(CellEdge)edge, Additional=true };
                    var side=u.Sides[edge];
                    int number=side.Number,flow=(int)side.SideFlow;
                    Field(ref number); Field(ref flow); Field(ref side.SideRetune);
                    if ((uint)number>MaxChannels || (uint)flow>(uint)GateFlow.Exit ||
                        !(side.SideRetune>=0) || double.IsInfinity(side.SideRetune)) throw new InvalidDataException();
                    side.Number=number;
                    side.SideFlow=(GateFlow)flow;
                }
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
                    u.Def = Workshop.Card(u.CardId) ?? throw new InvalidDataException();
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
                if (version>=3)
                {
                    Strings(u.Parts); Field(ref u.Structure); Field(ref u.PlateUsed);
                    Field(ref u.PlateRemaining); Field(ref u.SavedGuard);
                    Field(ref u.Overloaded); Field(ref u.Fused); Field(ref u.Advancing); Field(ref u.FlipGuard);
                    Field(ref u.VirusGuard); Field(ref u.Flipped); Field(ref u.Mutinied);
                    Field(ref u.Genes); Field(ref u.Machines); Field(ref u.Lock); Field(ref u.Streak);
                    Field(ref u.Exposure); Field(ref u.Instability); Field(ref u.NextPulse); Field(ref u.LastCombo);
                    Field(ref u.RefugeUntil); Field(ref u.DormantUntil); Field(ref u.SymbiosisUntil);
                    Field(ref u.NextNeutralize); Field(ref u.NextAbsorb); Field(ref u.Facing); Field(ref u.Channel); Field(ref u.RetuneAt);
                    if (version>=4)
                    {
                        int mode=(int)u.Flow;
                        Field(ref mode);
                        if ((uint)mode>(uint)GateFlow.Exit || mode!=0 && u.Ability!="obs_node") throw new InvalidDataException();
                        u.Flow=(GateFlow)mode;
                        Field(ref u.ExitTurns);
                        if ((uint)u.ExitTurns>3) throw new InvalidDataException();
                    }
                    Field(ref u.NextTransit); Field(ref u.ImageIntegrity); Field(ref u.ImageRecovery); Field(ref u.NextImageAttack);
                    if (Reading && (u.Channel<0 || u.Channel>MaxChannels || u.Facing<0 || u.Facing>3))
                        throw new InvalidDataException();
                    if (version>=6 && u.Ability=="obs_node") SideGates(u);
                    Items(u.Jobs,x=>{ Field(ref x.Product); Field(ref x.Remaining); Strings(x.Paid); });
                    if (Reading && (!Workshop.Fits(u.Structure,u.Genes,u.Machines) ||
                        u.Genes+u.Machines!=u.Parts.Count || u.Jobs.Count>3)) throw new InvalidDataException();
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
                if (version>=3)
                {
                    Field(ref s.OverloadDamage); Field(ref s.StatOverloads); Field(ref s.StatConversions); Field(ref s.StatBetrayals);
                    Field(ref s.StatForges); Field(ref s.StatStrains); Field(ref s.StatStuns);
                    Field(ref s.StatCrossings); Field(ref s.StatImages); Field(ref s.StatLinkedKills);
                    Field(ref s.StatLostImages); Field(ref s.StatFlips); Field(ref s.ShardEdge); Field(ref s.PeakFieldLoad);
                }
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
                    if (version>=3)
                    {
                        Field(ref x.Shard); Field(ref x.Chirality); Field(ref x.Rekindle); Field(ref x.RustUntil);
                        Field(ref x.JamUntil); Field(ref x.OutpostUntil); Field(ref x.BlightLayers);
                        if (Reading && (x.Shard<0 || x.Shard>4)) throw new InvalidDataException();
                    }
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
                    if (s.Modern)
                    {
                        foreach(var node in s.Units)
                            if (node.Alive && node.Ability=="obs_node" && !s.ValidChannels(node))
                                throw new InvalidDataException();
                        s.RefreshNetwork(0); s.SyncCopies();
                    }
                }
                else writer.Write(WaveReport.Pack(s.reports));
                // SoundEvents and Presented are transient output. Never play old cues on resume.
            }
        }
    }
}
