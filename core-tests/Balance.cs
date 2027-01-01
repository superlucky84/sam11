using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>
/// AI끼리 여러 번 싸우게 해 전장의 균형을 본다: core-tests/run.sh balance [판수]
/// 조조군을 직접 지휘하며 대응을 고르는 세 방식, 늘 같은 대응을 고르기, 집중을 쓰지 않기로 싸웠을 때의 승률도 잰다.
/// </summary>
internal static class Balance
{
    public static void Report(int battles)
    {
        Run(battles, "AI끼리", null, Responding.Ask, false);
        Run(battles, "장수가 알아서", null, Responding.Officer, true);
        Run(battles, "자동 선택", null, Responding.Best, true);
        foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
            Run(battles, $"늘 {response}", response, Responding.Ask, true);
        Run(battles, "집중 안 함", null, Responding.Best, false);
    }

    /// <summary>AI가 할 일을 사람이 직접 명령하듯 내린다. 맡긴 일이 없어야 대응을 물어 온다.</summary>
    private static void CommandAll(Battle battle, string player, bool focus, Action<Outcome> count)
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
            count(battle.Act(id, step.Action));
        }
    }

    private static void Run(int battles, string label, Response? always, Responding way, bool focus)
    {
        GameData data = GameData.Load(TestFiles.ReadData, "battle-puyang.json");
        string player = label == "AI끼리" ? null : "wei";
        var wins = new Dictionary<string, int>();
        var turns = new List<int>();
        int attacks = 0, tactics = 0, questions = 0;
        for (uint seed = 1; seed <= battles; seed++)
        {
            var battle = new Battle(data, seed, player) { Responding = way };
            while (battle.WinnerId == null)
            {
                void Count(Outcome o)
                {
                    List<UnitAttacked> hits = o.Events.OfType<UnitAttacked>().ToList();
                    attacks += hits.Count;
                    tactics += hits.Count(h => h.Tactic != null);
                }
                if (battle.ActiveFactionId == player) CommandAll(battle, player, focus, Count);
                Outcome outcome = battle.ActiveFactionId == player ? battle.EndTurn() : battle.RunAi(battle.ActiveFactionId);
                Count(outcome);
                while (outcome.Question != null)
                {
                    questions++;
                    FactionView view = battle.ViewFor(player);
                    IReadOnlyList<AttackForecast> options = view.PreviewAttack(
                        view.Unit(outcome.Question.AttackerId), view.Unit(outcome.Question.DefenderId), outcome.Question.Tactic);
                    outcome = battle.Respond(options.Any(f => f.Response == always) ? always.Value : Response.Hold);
                    Count(outcome);
                }
            }
            wins[battle.WinnerId] = (wins.TryGetValue(battle.WinnerId, out int n) ? n : 0) + 1;
            turns.Add(Math.Min(battle.Turn, data.Scenario.Objective.LastTurn));
        }
        turns.Sort();
        string rates = string.Join(", ", data.Scenario.Factions.Select(f => $"{f.Name} {100.0 * (wins.TryGetValue(f.Id, out int n) ? n : 0) / battles:0}%"));
        Console.WriteLine($"{label,-10} {rates}  걸린 턴: 가운데 {turns[battles / 2]}, 열 판 중 여덟 판이 {turns[battles / 10]}~{turns[battles * 9 / 10]}"
            + $"  전법 {100.0 * tactics / attacks:0}%" + (questions > 0 ? $"  한 턴에 묻는 횟수 {(double)questions / turns.Sum():0.0}" : ""));
    }
}
