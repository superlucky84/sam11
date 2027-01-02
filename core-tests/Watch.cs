using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>AI끼리 싸우는 한 판을 글과 지도로 보여 준다: core-tests/run.sh watch 전장 [시드]. 예: watch yanjin 3</summary>
internal static class Watch
{
    public static void Run(string name, uint seed)
    {
        GameData data = GameData.Load(TestFiles.ReadData, $"battle-{name}.json");
        var battle = new Battle(data, seed);
        HexMap map = data.Scenario.Map;
        while (battle.WinnerId == null)
        {
            string faction = battle.ActiveFactionId;
            if (faction == data.Scenario.Factions[0].Id) Draw(battle.ViewFor(faction), map, data.Scenario);
            Console.WriteLine($"── {battle.Turn}턴 {data.Scenario.Factions.First(f => f.Id == faction).Name}");
            foreach (BattleEvent e in battle.RunAi(faction).Events)
                if (e is UnitMoved m) Console.WriteLine($"   {m.UnitId} → {string.Join(",", Hex.ToOffset(m.Path[m.Path.Count - 1]))}");
                else if (e.Text != null) Console.WriteLine("   " + e.Text);
        }
    }

    /// <summary>부대는 세력의 첫 글자와 번호로, 나머지 칸은 지형의 글자로 그린다.</summary>
    private static void Draw(FactionView view, HexMap map, Scenario scenario)
    {
        const string Letters = ".f^~o=C#ps@";
        for (int row = 0; row < map.Height; row++)
            Console.WriteLine((row % 2 == 1 ? " " : "") + string.Join("", Enumerable.Range(0, map.Width).Select(col =>
            {
                KnownUnit unit = view.UnitOn(Hex.FromOffset(col, row));
                KnownWork work = view.WorkOn(Hex.FromOffset(col, row));
                return unit == null && work != null ? (work.Kind == WorkKind.Tower ? "T" : "X") + (work.Done ? " " : "'")
                    : unit == null ? Letters[(int)map[Hex.FromOffset(col, row)]] + " " : unit.Id.Substring(0, 1).ToUpper() + unit.Id.Split('-')[1];
            })));
        Console.WriteLine(string.Join("  ", view.Castles.Select(c => $"{c.Title()} 수비병 {c.Troops} 성벽 {c.Defense}")));
        Console.WriteLine(string.Join("  ", view.Units.Select(u => $"{u.Id} {u.Commander.Name} {u.Troops}")));
    }
}
