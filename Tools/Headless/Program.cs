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
        // 棋盘扩张坐标守恒：7x7 -> 9x9 -> 11x11，所有实体相对位置不变（整体 +offset）
        var ex = new CanonicalSimulation("plant", 42u);
        if (!ex.TryDeploy("sym_amp", 2, 1)) { Console.WriteLine("FAIL expand deploy"); return 1; }
        var proj = new CanonicalProjectile { Row = 2, RowF = 2.5, Col = 3.25 };
        ex.Projectiles.Add(proj);
        var foe = new CanonicalEnemy { Row = 3, PosRow = 3.0, ColF = 5.5, Hp = 100, MaxHp = 100 };
        foe.History.Add(new EnemyHistory { T = 1.0, Row = 3, ColF = 6.25 });
        ex.Enemies.Add(foe);
        var unit = ex.Units[0];
        int uRow = unit.Row, uCol = unit.Col;
        if (!ex.ExpandBoardTo(9)) { Console.WriteLine("FAIL expand to 9"); return 1; }
        bool ok9 = ex.Rows == 9 && ex.Cols == 9
            && unit.Row == uRow + 1 && unit.Col == uCol + 1
            && proj.Row == 3 && proj.RowF == 3.5 && proj.Col == 4.25
            && foe.Row == 4 && foe.ColF == 6.5
            && foe.History[0].Row == 4 && foe.History[0].ColF == 7.25;
        Console.WriteLine("expand 7->9 unit=" + unit.Row + "," + unit.Col
            + " proj=" + proj.Row + "," + proj.Col + " histColF=" + foe.History[0].ColF);
        if (!ok9) { Console.WriteLine("FAIL expand coordinate conservation 9"); return 1; }
        if (!ex.ExpandBoardTo(11)) { Console.WriteLine("FAIL expand to 11"); return 1; }
        bool ok11 = ex.Rows == 11 && proj.Col == 5.25 && foe.History[0].ColF == 8.25
            && unit.Row == uRow + 2 && unit.Col == uCol + 2;
        if (!ok11) { Console.WriteLine("FAIL expand coordinate conservation 11"); return 1; }
        Console.WriteLine("PASS expand coordinate conservation 7->9->11");
        Console.WriteLine("PASS canonical smoke");
        return 0;
    }
}
