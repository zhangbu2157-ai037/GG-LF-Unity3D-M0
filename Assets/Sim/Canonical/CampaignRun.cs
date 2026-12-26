using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Commands are ordered within each fixed tick. Rebuild only when resuming a saved battle.
    [Serializable]
    public sealed class CampaignRun
    {
        public enum Action { Deploy, EarlyStart, Collect, Equip, Recall, Redeploy, Move, Curvature }
        [Serializable]
        public struct Command
        {
            public int tick, row, col, id;
            public Action action;
            public string card;
        }

        public const int Version = 1;
        public int version = Version, ticks;
        public string faction;
        public bool endless;
        public uint seed;
        public List<Command> commands = new List<Command>();
        [NonSerialized] public CanonicalSimulation Sim;

        public CampaignRun(string faction, bool endless, uint seed)
        {
            this.faction = faction;
            this.endless = endless;
            this.seed = seed;
            Sim = NewSimulation();
        }

        CanonicalSimulation NewSimulation() =>
            new CanonicalSimulation(faction, seed, campaign: true, endlessMode: endless);

        public bool Active => Sim.Phase == SimPhase.Prep || Sim.Phase == SimPhase.Wave;
        public void Step()
        {
            if (!Active) return;
            Sim.Step();
            ticks++;
        }

        public bool Issue(Action action, int row = 0, int col = 0, int id = 0, string card = null)
        {
            var cmd = new Command { tick = ticks, action = action, row = row, col = col, id = id, card = card };
            if (!Active || !Apply(cmd)) return false;
            commands.Add(cmd);
            return true;
        }

        bool Apply(Command c)
        {
            switch (c.action)
            {
                case Action.Deploy: return !string.IsNullOrEmpty(c.card) && Sim.TryDeploy(c.card, c.row, c.col);
                case Action.EarlyStart: return Sim.EarlyStartWave() >= 0;
                case Action.Collect: return Sim.CollectMote(c.id);
                case Action.Equip: return !string.IsNullOrEmpty(c.card) && Sim.TryEquip(c.card, c.row, c.col);
                case Action.Recall: return Sim.RecallUnitAt(c.row, c.col);
                case Action.Redeploy: return Sim.TryDeployBench(c.id, c.row, c.col);
                case Action.Move: return Sim.OrderUnitMove(c.id, c.row, c.col);
                case Action.Curvature: return Sim.SetCurvatureDrain(c.id, c.col);
                default: return false;
            }
        }

        public bool Restore(string expectedFaction, bool expectedEndless)
        {
            if (version != Version || faction != expectedFaction || endless != expectedEndless ||
                ticks < 0 || ticks > 2000000 || commands == null) return false;
            Sim = NewSimulation();
            int index = 0;
            for (int i = 0; i <= ticks; i++)
            {
                while (index < commands.Count && commands[index].tick == i)
                    if (!Active || !Apply(commands[index++])) return false;
                if (i == ticks) break;
                if (!Active) return false;
                Sim.Step();
            }
            return index == commands.Count;
        }
    }
}
