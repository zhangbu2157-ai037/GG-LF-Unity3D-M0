using System;
using GeneGearSim;
using GeneGearSim.Canonical;

// Canonical 冒烟测试：四阵营建局、部署、推进、波次。
internal static class Program
{
    static void Require(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    static void VerifyCampaign(bool batch)
    {
        foreach (var f in GameData.Factions.Values)
            foreach (var id in f.Cards)
            {
                var card = GameData.Card(id);
                Require(card != null, id);
                foreach (var dep in card.Requires) Require(GameData.Card(dep) != null, dep);
            }
        foreach (var wave in GameData.Waves)
            foreach (var entry in wave.Entries) Require(GameData.Enemy(entry.Type) != null, entry.Type);

        var resize = new CampaignRun("chaos", true, 42u).Sim;
        var p = new CanonicalProjectile { Row = 2, RowF = 2.5, Col = 3 };
        resize.Projectiles.Add(p);
        for (int wave = 0; wave <= 100; wave++)
        {
            CanonicalSimulation.CampaignSize(wave, true, true, out int rows, out int cols);
            resize.ExpandBoardTo(rows, cols);
            Require(p.RowF - rows * .5 == 0 && p.Col - (cols - 1) * .5 == 0, "endless drift");
        }
        Require(resize.Rows == 15 && resize.Cols == 15, "endless cap");
        var loss = new CampaignRun("plant", false, 42u);
        for (int i = 0; i < 30000 && loss.Active; i++) loss.Step();
        Require(loss.Sim.Phase == SimPhase.Lost && loss.Restore("plant", false)
            && loss.Sim.Phase == SimPhase.Lost, "loss replay");

        for (uint seed = 42; seed < (batch ? 52 : 43); seed++)
        foreach (var id in new[] { "plant", "human", "third", "chaos" })
        {
            var run = new CampaignRun(id, false, seed);
            int lastWave = 0;
            var sim = run.Sim;
            Require(sim.Cols == 7 && sim.Rows == (id == "chaos" ? 5 : 1), "size");
            Require(!sim.Endless && sim.TotalWaves == (id == "chaos" ? 10 : 6), "length");
            for (int i = 0; i < 40000 && run.Active; ++i)
            {
                if (batch && sim.WaveIndex != lastWave)
                {
                    Console.WriteLine("WAVE," + id + "," + seed + "," + sim.ClearedWave + "," + sim.Core + "," +
                        sim.Energy.ToString("F2",System.Globalization.CultureInfo.InvariantCulture) + "," + sim.StatKills + "," + sim.Units.Count);
                    lastWave = sim.WaveIndex;
                }
                if (sim.Motes.Count > 0)
                {
                    int mote = sim.Motes[0].Id;
                    Require(run.Issue(CampaignRun.Action.Collect, id:mote) &&
                        !run.Issue(CampaignRun.Action.Collect, id:mote), "mote");
                }
                if (i % 10 == 0)
                {
                    bool useBeams = id == "third" || id == "chaos";
                    string shooter = id == "human" ? "ark_infantry" : useBeams ? "observer" : "sprout";
                    string building = id == "human" ? "ark_oil" : useBeams ? "space_accumulator" : "sym_amp";
                    if (useBeams && sim.UnitCount("protocol_tower") == 0)
                        run.Issue(CampaignRun.Action.Deploy, sim.Rows / 2, 1, card:"protocol_tower");
                    if (id == "plant")
                    {
                        if (sim.Rows >= 5 && sim.UnitCount("sym_core") == 0)
                        {
                            run.Issue(CampaignRun.Action.Deploy, 0, 0, card:"sym_core");
                            run.Issue(CampaignRun.Action.Deploy, 0, 0, card:"purge_spore");
                        }
                        if (sim.UnitCount("sym_converter") == 0)
                            run.Issue(CampaignRun.Action.Deploy, sim.Rows - 1, 1, card:"sym_converter");
                    }
                    if (sim.UnitCount(building) < Math.Min(sim.Rows, 3))
                        for (int r = sim.Rows - 1; r >= (id == "plant" ? sim.Rows / 2 : 0); r--)
                            if (run.Issue(CampaignRun.Action.Deploy, r, 0, card:building)) break;
                    if (id == "plant")
                    {
                        foreach (var enemy in sim.Enemies)
                            if (enemy.ColF <= sim.Cols - .3 && sim.SolarChain < 4 && run.Issue(CampaignRun.Action.Deploy, enemy.Row,
                                Math.Min(sim.Cols - 1, Math.Max(0, (int)enemy.ColF)), card:"solar_strike")) break;
                        for (int r = 0; r < sim.Rows; r++)
                        {
                            if (sim.Cells[r, 2].Prion) run.Issue(CampaignRun.Action.Deploy, r, 2, card:"purge_spore");
                            run.Issue(CampaignRun.Action.Deploy, r, 2, card:"multi_shooter");
                            run.Issue(CampaignRun.Action.Deploy, r, 3, card:"wood_wall");
                        }
                    }
                    if (id == "human" || id == "chaos")
                    {
                        if (sim.UnitCount("ark_oil") == 0) run.Issue(CampaignRun.Action.Deploy,0,1,card:"ark_oil");
                        if (sim.UnitCount("ark_accel") == 0) run.Issue(CampaignRun.Action.Deploy,0,2,card:"ark_accel");
                        if (sim.UnitCount("ark_guard") == 0) run.Issue(CampaignRun.Action.Deploy,0,3,card:"ark_guard");
                        foreach (var enemy in sim.Enemies)
                            if (enemy.ColF < sim.Cols - .3 && run.Issue(CampaignRun.Action.Deploy, enemy.Row,
                                Math.Max(0,(int)enemy.ColF),card:"ark_barrage")) break;
                        for (int r = 0; r < sim.Rows; r++)
                        {
                            run.Issue(CampaignRun.Action.Deploy,r,1,card:"ark_sniper");
                            run.Issue(CampaignRun.Action.Deploy,r,4,card:"ark_wall");
                        }
                    }
                    if (sim.GetCardAvailability(shooter).Available)
                    {
                        bool placed = false;
                        for (int col = 1; col <= (id == "plant" ? 2 : 5) && !placed; col++)
                            for (int row = 0; row < sim.Rows && !placed; row++)
                                if (row >= sim.Rows / 2 || id != "plant" || col > 1)
                                    placed = run.Issue(CampaignRun.Action.Deploy, row, col, card:shooter);
                    }
                    if (sim.Warehouse.Count > 0)
                        foreach (var u in sim.Units)
                            if (run.Issue(CampaignRun.Action.Equip, u.Row, u.Col, card:sim.Warehouse[0])) break;
                }
                run.Step();
            }
            if (batch) Console.WriteLine("WAVE," + id + "," + seed + "," + sim.ActiveWaveId + "," + sim.Core + "," +
                sim.Energy.ToString("F2",System.Globalization.CultureInfo.InvariantCulture) + "," + sim.StatKills + "," + sim.Units.Count);
            Console.WriteLine(id + " " + sim.Phase + " seed=" + seed + " cleared=" + sim.ClearedWave + " kills=" + sim.StatKills + " energy=" + sim.Energy);
            if (run.Active)
            {
                Console.WriteLine("queue=" + sim.SpawnQueue.Count + " pulse=" + sim.SpawnPulseIds.Count);
                foreach (var enemy in sim.Enemies) Console.WriteLine(enemy.Def.Name + " " + enemy.Row + "," + enemy.ColF + " hp=" + enemy.Hp);
            }
            Require(!run.Active && run.Restore(id, false) && run.Sim.StatKills == sim.StatKills
                && run.Sim.Core == sim.Core && run.Sim.Energy == sim.Energy && run.Sim.Phase == sim.Phase
                && run.Sim.RngState == sim.RngState && run.Sim.MoteRngState == sim.MoteRngState, "replay " + id);
            if (id == "plant" && seed == 42) Require(sim.ClearedWave == 6 && sim.Phase == SimPhase.Won, "plant victory");
        }
        Console.WriteLine("PASS campaign data, expansion, energy, loss and command replay");
    }

    private static int Main(string[] args)
    {
        VerifyCampaign(Array.IndexOf(args,"--batch") >= 0);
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
