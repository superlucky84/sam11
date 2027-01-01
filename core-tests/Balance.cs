using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>
/// AI끼리 여러 번 싸우게 해 전장의 균형을 본다: core-tests/run.sh balance [판수]
/// 조조군을 직접 지휘하며 늘 같은 대응을 고르거나, 가장 덜 잃는 대응을 고르거나, 집중을 쓰지 않았을 때의 승률도 잰다.
/// </summary>
internal static class Balance
{
    public static void Report(int battles)
    {
        Func<IReadOnlyList<AttackForecast>, Response> best = options => options.OrderByDescending(f => f.ExpectedCounter - f.ExpectedDamage).First().Response.Value;
        Run(battles, "AI끼리", null, false);
        foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
            Run(battles, $"늘 {response}", options => options.Any(f => f.Response == response) ? response : Response.Hold, true);
        Run(battles, "덜 잃는 것", best, true);
        Run(battles, "집중 안 함", best, false);
    }

    /// <summary>AI가 할 일을 사람이 직접 명령하듯 내린다. 맡긴 일이 없어야 대응을 물어 온다.</summary>
    private static void CommandAll(Battle battle, string player, bool focus)
    {
        foreach (string id in battle.ViewFor(player).Units.Where(u => u.FactionId == player).Select(u => u.Id))
        {
            FactionView view = battle.ViewFor(player);
            KnownUnit unit = view.Unit(id);
            if (battle.WinnerId != null || unit == null || unit.Own.Duty == Duty.Confused) continue;
            battle.SetOrder(id, Strategist.ChooseOrder(view, unit));
            view = battle.ViewFor(player);
            if (view.Unit(id).Own.Order == null) continue;
            AutoStep step = AutoPilot.Decide(view, view.Unit(id));
            battle.SetOrder(id, null);
            if (focus && step.Action.Kind != ActionKind.Wait) battle.Focus(id);
            if (step.MoveTo.HasValue) battle.Move(id, step.MoveTo.Value);
            battle.Act(id, step.Action);
        }
    }

    private static void Run(int battles, string label, Func<IReadOnlyList<AttackForecast>, Response> choose, bool focus)
    {
        GameData data = GameData.Load(TestFiles.ReadData, "battle-puyang.json");
        string player = choose == null ? null : "wei";
        var wins = new Dictionary<string, int>();
        var turns = new List<int>();
        for (uint seed = 1; seed <= battles; seed++)
        {
            var battle = new Battle(data, seed, player);
            while (battle.WinnerId == null)
            {
                if (battle.ActiveFactionId == player) CommandAll(battle, player, focus);
                Outcome outcome = battle.ActiveFactionId == player ? battle.EndTurn() : battle.RunAi(battle.ActiveFactionId);
                while (outcome.Question != null)
                {
                    FactionView view = battle.ViewFor(player);
                    outcome = battle.Respond(choose(view.PreviewAttack(view.Unit(outcome.Question.AttackerId), view.Unit(outcome.Question.DefenderId))));
                }
            }
            wins[battle.WinnerId] = (wins.TryGetValue(battle.WinnerId, out int n) ? n : 0) + 1;
            turns.Add(Math.Min(battle.Turn, data.Scenario.Objective.LastTurn));
        }
        turns.Sort();
        string rates = string.Join(", ", data.Scenario.Factions.Select(f => $"{f.Name} {100.0 * (wins.TryGetValue(f.Id, out int n) ? n : 0) / battles:0}%"));
        Console.WriteLine($"{label,-10} {rates}  걸린 턴: 가운데 {turns[battles / 2]}, 열 판 중 여덟 판이 {turns[battles / 10]}~{turns[battles * 9 / 10]}");
    }
}
