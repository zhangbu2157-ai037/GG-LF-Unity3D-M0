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

        public const int Version = 2;
        // Bump Rules for changes to simulation semantics even when GameData is unchanged.
        public const string DataHash = "c51c068cc20b1e209fbdd405d58246b6d445695b6fe18df4909449c5d689b6af";
        public const string Rules = "2-" + DataHash;
        const string OriginalRules = "1-c51c068cc20b1e209fbdd405d58246b6d445695b6fe18df4909449c5d689b6af";
        public string rules = Rules;
        public int checkpointTick;
        public string checkpoint;
        public const int MaxTicks = 2000000;
        public int version = Version, ticks;
        public string faction;
        public bool endless;
        public bool legacyMixed;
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
            new CanonicalSimulation(faction, seed, campaign: true, endlessMode: endless, legacyMixedCampaign: legacyMixed);

        public bool Active => Sim.Phase == SimPhase.Prep || Sim.Phase == SimPhase.Wave;
        public void Step()
        {
            if (!Active) return;
            int cleared = Sim.ClearedWave;
            Sim.Step();
            ticks++;
            if (endless && Sim.ClearedWave != cleared && Sim.Phase == SimPhase.Prep)
            {
                checkpoint = Sim.CaptureBoundary(seed,ticks);
                checkpointTick = ticks;
                commands.Clear();
            }
        }

        public bool Issue(Action action, int row = 0, int col = 0, int id = 0, string card = null)
        {
            var cmd = new Command { tick = ticks, action = action, row = row, col = col, id = id, card = card };
            if (!Active || !Apply(cmd)) return false;
            commands.Add(cmd);
            return true;
        }

        // Reserve the clicked tile first, then distribute the remaining units by distance.
        // Each successful move remains a normal replayable command on this tick.
        public int MoveSquad(IReadOnlyList<int> ids, int row, int col)
        {
            if (!Active || ids.Count == 0 || row < 0 || col < 0 || row >= Sim.Rows || col >= Sim.Cols) return 0;
            int radius = ids.Count == 1 ? 0 : (int)Math.Ceiling(Math.Sqrt(ids.Count));
            var targets = new List<int>();
            int Distance(int index)
            {
                int dr = index/Sim.Cols-row, dc = index%Sim.Cols-col;
                return dr*dr+dc*dc;
            }
            for (int r=Math.Max(0,row-radius);r<=Math.Min(Sim.Rows-1,row+radius);r++)
                for (int c=Math.Max(0,col-radius);c<=Math.Min(Sim.Cols-1,col+radius);c++)
                    targets.Add(r*Sim.Cols+c);
            targets.Sort((a,b) => {
                int d = Distance(a)-Distance(b);
                return d != 0 ? d : a.CompareTo(b);
            });
            int count = 0;
            foreach (var u in Sim.Units)
            {
                if (!u.Alive || u.Def.MoveSpeed <= 0 || u.MoveDuration > 0) continue;
                bool selected = false;
                for (int i=0;i<ids.Count;i++)
                    if (u.Id == ids[i]) { selected = true; break; }
                if (!selected || (u.Row == row && u.Col == col)) continue;
                for (int i=0;i<targets.Count;i++)
                {
                    int tile = targets[i];
                    if (!Issue(Action.Move,tile/Sim.Cols,tile%Sim.Cols,u.Id)) continue;
                    targets.RemoveAt(i);
                    count++;
                    break;
                }
            }
            return count;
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

        public static bool Compatible(int version, string rules) =>
            version == 1 ? string.IsNullOrEmpty(rules) || rules == OriginalRules
                         : version == Version && (rules == Rules || rules == OriginalRules);

        public bool ValidRange => checkpointTick >= 0 && ticks >= checkpointTick &&
            ticks - checkpointTick <= MaxTicks && (checkpointTick == 0
                ? string.IsNullOrEmpty(checkpoint)
                : version == Version && endless && !string.IsNullOrEmpty(checkpoint));

        public bool Restore(string expectedFaction, bool expectedEndless)
        {
            if (!Compatible(version,rules) || faction != expectedFaction || endless != expectedEndless ||
                !ValidRange || commands == null) return false;
            // Old mixed campaigns started with five lanes and ended after ten waves.
            if (rules != Rules || version == 1) legacyMixed = faction == "chaos" && !endless;
            if (legacyMixed && (faction != "chaos" || endless)) return false;
            Sim = NewSimulation();
            if (checkpointTick > 0 && !Sim.RestoreBoundary(checkpoint,seed,checkpointTick)) return false;
            int index = 0;
            for (int i = checkpointTick; i <= ticks; i++)
            {
                while (index < commands.Count && commands[index].tick == i)
                    if (!Active || !Apply(commands[index++])) return false;
                if (i == ticks) break;
                if (!Active) return false;
                Sim.Step();
            }
            if (index != commands.Count) return false;
            version = Version;
            rules = Rules;
            return true;
        }
    }
}
