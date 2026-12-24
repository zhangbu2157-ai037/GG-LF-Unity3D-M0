using System;
using GeneGearSim;
using GeneGearSim.Canonical;

// Canonical 冒烟测试：四阵营建局、部署、推进、波次。
internal static class Program
{
    private static int Main()
    {
        string[] factions = { "plant", "human", "third", "chaos" };
        foreach (var f in factions)
        {
            var s = new CanonicalSimulation(f, 42u);
            Console.WriteLine(f + " cards=" + s.Cards.Count + " energy=" + s.Energy
                + " core=" + s.Core + " board=" + s.Rows + "x" + s.Cols + " phase=" + s.Phase);
            if (s.Cards.Count == 0) { Console.WriteLine("FAIL no cards " + f); return 1; }
        }
        var sim = new CanonicalSimulation("plant", 42u);
        if (!sim.TryDeploy("sym_amp", 2, 1)) { Console.WriteLine("FAIL deploy sym_amp"); return 1; }
        Console.WriteLine("PASS deploy sym_amp energy=" + sim.Energy);
        sim.StartWave();
        for (int i = 0; i < 2000; i++) sim.Step();
        Console.WriteLine("after 100s phase=" + sim.Phase + " wave=" + sim.ActiveWaveId
            + " cleared=" + sim.ClearedWave + " kills=" + sim.StatKills + " core=" + sim.Core);
        // 卡牌可用性只读查询（UI 置灰判定）
        var av1 = sim.GetCardAvailability("sym_core");
        Console.WriteLine("avail sym_core ok=" + av1.Available + " reason=" + av1.Reason + " cost=" + av1.Cost);
        var av2 = sim.GetCardAvailability("sym_amp");
        Console.WriteLine("avail sym_amp ok=" + av2.Available + " reason=" + av2.Reason + " cost=" + av2.Cost);
        Console.WriteLine("PASS canonical smoke");
        return 0;
    }
}
