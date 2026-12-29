using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // Commands are ordered within each fixed tick. Rebuild only when resuming a saved battle.
    [Serializable]
    public sealed class CampaignRun
    {
        // JsonUtility serializes the integer. Existing saves must keep their original
        // meaning even when commands are reorganized. See docs/SAVES.md.
        public enum Action
        {
            Deploy=0, EarlyStart=1, Collect=2, Equip=3, Recall=4, Redeploy=5, Move=6, Curvature=7,
            ConfigureGate=8, SetCircuit=9, Unequip=10, Fabricate=11, CancelJob=12, Excise=13,
            Salvage=14, AdvanceBlight=15, TurnEdge=16, LinkGate=17, FlipHand=18, CancelAdvance=19,
            Unseal=20, Transit=21, GateEntrance=22, GateExit=23, FabricateBlueprint=24,
            SidePair=25, SideEntrance=26, SideExit=27, TransitEdge=28, MoveSideGate=29
        }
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
        public const string FirstFieldRules = "field-1-" + DataHash;
        public const string SecondFieldRules = "field-2-" + DataHash;
        public const string ThirdFieldRules = "field-3-" + DataHash;
        public const string FrontierRules = "field-4-" + DataHash;
        public Deployment deployment;
        internal static int FieldRevision(string id) => id==FrontierRules ? 4 : id==ThirdFieldRules ? 3 :
            id==SecondFieldRules ? 2 : id==FirstFieldRules ? 1 : 0;
        public bool Modern => FieldRevision(rules)!=0;
        public bool Outside => Modern && deployment!=null && deployment.Outside;
        public const string LabRules = "space-1-" + DataHash;
        const string OriginalRules = "1-c51c068cc20b1e209fbdd405d58246b6d445695b6fe18df4909449c5d689b6af";
        public string rules = Rules;
        public int checkpointTick;
        public string checkpoint;
        public const int MaxTicks = 2000000;
        public int version = Version, ticks;
        public string faction;
        public bool endless;
        public bool legacyMixed;
        public bool spatialLab;
        public uint seed;
        public List<Command> commands = new List<Command>();
        [NonSerialized] public CanonicalSimulation Sim;

        public CampaignRun(string faction, bool endless, uint seed, bool spatialLab = false)
        {
            if (spatialLab && (faction != "third" || endless)) throw new ArgumentException(nameof(spatialLab));
            this.spatialLab = spatialLab;
            if (spatialLab) rules = LabRules;
            this.faction = faction;
            this.endless = endless;
            this.seed = seed;
            Sim = NewSimulation();
        }

        public static CampaignRun Start(string faction,bool endless,uint seed,Deployment deployment)
        {
            if (deployment==null || !deployment.Valid(faction,endless)) throw new ArgumentException(nameof(deployment));
            var run=new CampaignRun(faction,endless,seed) { rules=FrontierRules, deployment=deployment };
            run.Sim.BeginDeployment(deployment);
            return run;
        }

        CanonicalSimulation NewSimulation()
        {
            if (spatialLab) return CanonicalSimulation.CreateSpatialLab(seed);
            var s=new CanonicalSimulation(faction,seed,campaign:true,endlessMode:endless,legacyMixedCampaign:legacyMixed);
            if (Modern) s.BeginDeployment(deployment,rules);
            return s;
        }

        // A blueprint only emits regular commands. It never mints a missing part or removes a manual edit.
        public int Assemble(Blueprint print,int row,int col)
        {
            var u=Sim.UnitAtCell(row,col);
            if (!Active || !Modern || !deployment.Has("blueprint") || u==null || print==null ||
                print.card!=u.CardId || !print.Valid()) return 0;
            int changed=0;
            if (!string.IsNullOrEmpty(print.structure) && u.Structure!=print.structure &&
                Issue(Action.Equip,row,col,card:print.structure)) changed++;
            foreach(string id in print.parts) if (!u.Parts.Contains(id) && Issue(Action.Equip,row,col,card:id)) changed++;
            return changed;
        }

        public int QueueBlueprint(Blueprint print,int row,int col)
        {
            int queued=0;
            foreach(var order in Sim.PreviewProduction(print,Sim.UnitAtCell(row,col)))
                if (order.Ready && Issue(Action.FabricateBlueprint,id:order.Shop.Id,card:order.Ticket)) queued++;
            return queued;
        }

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
                case Action.ConfigureGate: return Sim.Lab != null && Sim.Lab.Configure(c.row,c.id,c.col);
                case Action.SetCircuit: return Sim.Lab != null && Sim.Lab.Switch(c.row,c.col);
                case Action.Unequip: return Modern && Sim.Unequip(c.card,c.row,c.col);
                case Action.Fabricate: return Modern && Sim.Produce(c.id,c.card);
                case Action.FabricateBlueprint: return Modern && Sim.ProduceFromBlueprint(c.id,c.card);
                case Action.CancelJob: return Modern && Sim.CancelJob(c.id,c.col);
                case Action.Excise: return Outside && Sim.TryExciseCorpseAt(c.row,c.col,Sim.FieldRevision>=4 ? c.id : 0);
                case Action.Salvage: return Outside && Sim.Salvage(c.row,c.col,Sim.FieldRevision>=4 ? c.id : 0);
                case Action.AdvanceBlight: return Outside && Sim.AdvanceBlight(c.id,true);
                case Action.CancelAdvance: return Outside && Sim.AdvanceBlight(c.id,false);
                case Action.LinkGate: return Modern && Sim.LinkGate(c.id,c.row,c.col);
                case Action.GateEntrance: return Modern && Sim.LinkGate(c.id,c.row,c.col,GateFlow.Entrance);
                case Action.GateExit: return Modern && Sim.LinkGate(c.id,c.row,c.col,GateFlow.Exit);
                case Action.SidePair: return Sim.LinkSideGate(c.id,c.row,c.col);
                case Action.SideEntrance: return Sim.LinkSideGate(c.id,c.row,c.col,GateFlow.Entrance);
                case Action.SideExit: return Sim.LinkSideGate(c.id,c.row,c.col,GateFlow.Exit);
                case Action.TransitEdge: return Sim.CurrentField && c.col>=0 && Sim.TransitFriend(c.id,c.row,c.col);
                case Action.MoveSideGate: return Sim.MoveSideGate(c.id,c.row,c.col);
                case Action.TurnEdge: return Modern && Sim.TurnEdge(c.id,c.col);
                case Action.Transit: return Modern && Sim.TransitFriend(c.id,c.row);
                case Action.FlipHand: return Modern && Sim.ReverseHand(c.id);
                case Action.Unseal: return Outside && Sim.Unseal(c.id);
                default: return false;
            }
        }

        // A detached cursor plays one recorded span. Endless saves intentionally retain
        // the last cleared boundary and its command tail only. Playback never checkpoints.
        public sealed class Playback
        {
            readonly List<Command> inputs;
            int index;
            public readonly CampaignRun Battle;
            public readonly int StartTick, EndTick;
            public bool Done => Battle.ticks==EndTick;
            public bool Diverged { get; private set; }
            internal Playback(CampaignRun battle,int end,List<Command> tape)
            {
                Battle=battle; StartTick=battle.ticks; EndTick=end;
                inputs=tape;
                ApplyTick();
            }
            void ApplyTick()
            {
                while (index<inputs.Count && inputs[index].tick==Battle.ticks)
                {
                    if (!Battle.Active || !Battle.Apply(inputs[index++])) { Diverged=true; return; }
                }
                if (Done && index!=inputs.Count || !Done && !Battle.Active) Diverged=true;
            }
            public bool Advance()
            {
                if (Done || Diverged) return false;
                Battle.Sim.Step();
                Battle.ticks++;
                ApplyTick();
                return !Diverged;
            }
        }
        public Playback Watch(string expectedFaction,bool expectedEndless,bool lab=false)
        {
            if (commands==null || !ValidRange) return null;
            int prev=checkpointTick;
            foreach (var input in commands)
            {
                if (input.tick<prev || input.tick>ticks) return null;
                prev=input.tick;
            }
            var start=(CampaignRun)MemberwiseClone();
            start.ticks=checkpointTick;
            start.commands=new List<Command>();
            if (!start.Restore(expectedFaction,expectedEndless,lab)) return null;
            var playback=new Playback(start,ticks,new List<Command>(commands));
            return playback.Diverged ? null : playback;
        }

        public static bool Compatible(int version, string rules, bool spatialLab = false) =>
            spatialLab ? version == Version && rules == LabRules :
            version == 1 ? string.IsNullOrEmpty(rules) || rules == OriginalRules
                         : version == Version && (rules == Rules || rules == OriginalRules || FieldRevision(rules)!=0);

        public bool ValidRange => checkpointTick >= 0 && ticks >= checkpointTick &&
            ticks - checkpointTick <= MaxTicks && (checkpointTick == 0
                ? string.IsNullOrEmpty(checkpoint)
                : version == Version && endless && !string.IsNullOrEmpty(checkpoint));

        public bool Restore(string expectedFaction, bool expectedEndless, bool expectedLab = false)
        {
            if (spatialLab != expectedLab || (spatialLab && (faction != "third" || endless || legacyMixed)) ||
                !Compatible(version,rules,spatialLab) || faction != expectedFaction || endless != expectedEndless ||
                !ValidRange || commands == null) return false;
            // Old mixed campaigns started with five lanes and ended after ten waves.
            if (Modern && (deployment==null || !deployment.Valid(faction,endless) || legacyMixed)) return false;
            if (!Modern) deployment=null;
            if (!Modern && !spatialLab && (rules != Rules || version == 1)) legacyMixed = faction == "chaos" && !endless;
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
            if (!Modern) rules = spatialLab ? LabRules : Rules;
            return true;
        }
    }
}
