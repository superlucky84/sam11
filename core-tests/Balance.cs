using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>AI끼리 여러 번 싸우게 해 전장의 균형을 본다: core-tests/run.sh balance [판수]</summary>
internal static class Balance
{
    public static void Report(int battles)
    {
        GameData data = GameData.Load(TestFiles.ReadData, "battle-puyang.json");
        var wins = new Dictionary<string, int>();
        var turns = new List<int>();
        for (uint seed = 1; seed <= battles; seed++)
        {
            var battle = new Battle(data, seed);
            while (battle.WinnerId == null) battle.RunAi(battle.ActiveFactionId);
            wins[battle.WinnerId] = (wins.TryGetValue(battle.WinnerId, out int n) ? n : 0) + 1;
            turns.Add(Math.Min(battle.Turn, data.Scenario.Objective.LastTurn));
        }
        turns.Sort();
        foreach (Faction faction in data.Scenario.Factions)
            Console.WriteLine($"{faction.Name} 승률 {100.0 * (wins.TryGetValue(faction.Id, out int n) ? n : 0) / battles:0}%");
        Console.WriteLine($"걸린 턴: 가운데 {turns[battles / 2]}, 열 판 중 여덟 판이 {turns[battles / 10]}~{turns[battles * 9 / 10]}");
    }
}
