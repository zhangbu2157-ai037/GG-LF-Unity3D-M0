using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Completed reports contain no live entity references.
    public sealed partial class WaveReport
    {
        public sealed class Breach
        {
            public string Enemy, Route;
            public int Lane, Id;
            public double Seconds, Hp, CoreLoss;
        }

        public readonly int Wave;
        public readonly double StartCore;
        public readonly Dictionary<string,int> Initial = new Dictionary<string,int>();
        public readonly Dictionary<string,int> Surviving = new Dictionary<string,int>();
        public readonly Dictionary<string,int> Spawned = new Dictionary<string,int>();
        public readonly Dictionary<string,int> Remaining = new Dictionary<string,int>();
        public readonly Dictionary<string,double> Dealt = new Dictionary<string,double>();
        public readonly Dictionary<string,double> Taken = new Dictionary<string,double>();
        public readonly List<Breach> Breaches = new List<Breach>();
        public double EndCore { get; private set; }
        public double EndEnergy { get; private set; }
        public double Repair { get; private set; }
        public int Kills { get; private set; }
        public bool Lost { get; private set; }
        public SpatialReport Spatial { get; private set; }
        public FieldReport Field { get; private set; }
        double peak,spent;
        internal void Load(double rate,double dt)
        {
            peak=Math.Max(peak,rate);
            spent+=rate*dt;
        }
        readonly double start;
        readonly int previousKills;

        internal WaveReport(CanonicalSimulation sim)
        {
            Wave = sim.ActiveWaveId;
            start = sim.Time;
            StartCore = sim.Core;
            previousKills = sim.StatKills;
            CountUnits(sim,Initial);
        }

        static void CountUnits(CanonicalSimulation sim, Dictionary<string,int> counts)
        {
            foreach (var u in sim.Units) if (u.Alive) Count(counts,u.CardId);
        }

        static void Count(Dictionary<string,int> counts, string key)
        {
            counts.TryGetValue(key,out int n);
            counts[key] = n + 1;
        }

        internal void Spawn(CanonicalEnemy e)
        {
            Count(Spawned,e.TypeId);
            e.EntryRow = e.Row;
        }

        internal void Leak(CanonicalEnemy e, double time, double core)
        {
            Breaches.Add(new Breach {
                Enemy = e.TypeId, Id = e.Id, Lane = e.Row + 1,
                Route = e.LaneHistory ?? (e.EntryRow + 1).ToString(),
                Seconds = time - start, Hp = e.Hp, CoreLoss = Math.Min(core,e.CoreDmg)
            });
        }

        static void Add(Dictionary<string,double> damage, string source, double amount, double hp)
        {
            if (amount <= 0 || hp <= 0) return;
            if (string.IsNullOrEmpty(source)) source = "unknown";
            damage.TryGetValue(source,out double prior);
            damage[source] = prior + Math.Min(amount,hp);
        }

        internal void Outgoing(string card, double amount, double hp) => Add(Dealt,card,amount,hp);
        internal void Incoming(string enemy, double amount, double hp) => Add(Taken,enemy,amount,hp);

        internal void Finish(CanonicalSimulation sim, double repair)
        {
            Lost = sim.Phase == SimPhase.Lost;
            EndCore = sim.Core;
            EndEnergy = sim.Energy;
            Repair = repair;
            Kills = sim.StatKills - previousKills;
            Spatial = sim.Lab?.Wave.Snapshot();
            if (sim.Modern) Field=new FieldReport(sim,peak,spent);
            CountUnits(sim,Surviving);
            foreach (var e in sim.Enemies) if (e.Alive) Count(Remaining,e.TypeId);
        }
    }
}
