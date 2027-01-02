using System;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using Sam11.Core.Tests;

/// <summary>
/// AI끼리 여러 번 싸우게 해 전장의 균형을 본다: core-tests/run.sh balance [판수]
/// 한쪽을 직접 지휘하며 장수가 알아서 대응하기, 늘 같은 대응을 고르기, 집중을 쓰지 않기로 싸웠을 때의 승률도 잰다.
/// </summary>
internal static class Balance
{
    /// <param name="only">적으면 이름에 이 말이 든 전장만 본다.</param>
    public static void Report(int battles, string only = "")
    {
        foreach ((string file, string player) in new[] { ("battle-puyang.json", "wei"), ("battle-hulao.json", "wei"), ("battle-hulao.json", "lu"), ("battle-yanjin.json", "wei"), ("battle-yanjin.json", "lu"),
            ("battle-luoyang.json", "wei"), ("battle-luoyang.json", "yuan") })
        {
            if (!file.Contains(only)) continue;
            Console.WriteLine($"{file}, 직접 지휘 {player}");
            if (player == "wei") Run(battles, file, "AI끼리", null, null, Responding.Ask, false);
            Run(battles, file, "장수가 알아서", player, null, Responding.Officer, true);
            foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
                Run(battles, file, $"늘 {response}", player, response, Responding.Ask, true);
            Run(battles, file, "집중 안 함", player, null, Responding.Officer, false);
        }
    }

    /// <summary>AI가 할 일을 사람이 직접 명령하듯 내린다. 맡긴 일이 없어야 대응을 물어 온다.</summary>
    private static void CommandAll(Battle battle, string player, bool focus, Action<Outcome> count)
    {
        foreach (string id in battle.ViewFor(player).Units.Where(u => u.FactionId == player).Select(u => u.Id))
        {
            FactionView view = battle.ViewFor(player);
            KnownUnit unit = view.Unit(id);
            if (battle.WinnerId != null || unit == null || unit.Own.Duty == Duty.Confused) continue;
            if (Strategist.ScoutFor(view, unit) is string officer)
            {
                battle.SendScout(id, officer);
                view = battle.ViewFor(player);
                unit = view.Unit(id);
            }
            AutoStep step = Strategist.Build(view, unit);
            if (step == null)
            {
                battle.SetOrder(id, Strategist.ChooseOrder(view, unit));
                view = battle.ViewFor(player);
                if (view.Unit(id).Own.Order == null) continue;
                step = AutoPilot.Decide(view, view.Unit(id));
                battle.SetOrder(id, null);
            }
            if (focus && step.Action.Kind != ActionKind.Wait && step.Action.Kind != ActionKind.Build) battle.Focus(id);
            if (step.MoveTo.HasValue) count(battle.Move(id, step.MoveTo.Value));
            count(battle.Act(id, step.Action));
        }
    }

    private static void Run(int battles, string file, string label, string player, Response? always, Responding way, bool focus)
    {
        GameData data = GameData.Load(TestFiles.ReadData, file);
        var wins = new Dictionary<string, int>();
        var turns = new List<int>();
        var used = new Dictionary<string, int>();
        int attacks = 0, tactics = 0, questions = 0, walls = 0, falls = 0, raids = 0, behind = 0;
        for (uint seed = 1; seed <= battles; seed++)
        {
            var battle = new Battle(data, seed, player) { Responding = way };
            bool raided = false, pierced = false;
            while (battle.WinnerId == null)
            {
                void Count(Outcome o)
                {
                    raided |= o.Events.OfType<UnitMoved>().Any(m => m.Loss > 0);
                    pierced |= o.Events.OfType<CastleAttacked>().Any(a => a.Behind);
                    List<UnitAttacked> hits = o.Events.OfType<UnitAttacked>().ToList();
                    attacks += hits.Count;
                    tactics += hits.Count(h => h.Tactic != null);
                    foreach (UnitAttacked hit in hits.Where(h => h.Tactic != null))
                        used[hit.Tactic.Name] = (used.TryGetValue(hit.Tactic.Name, out int times) ? times : 0) + 1;
                    if (!o.Events.OfType<CastleFell>().Any()) return;
                    falls++;
                    if (o.Events.OfType<CastleAttacked>().Last().Defense <= 0) walls++;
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
            if (raided) raids++;
            if (pierced) behind++;
            wins[battle.WinnerId] = (wins.TryGetValue(battle.WinnerId, out int n) ? n : 0) + 1;
            turns.Add(data.Scenario.Objective.LastTurn == 0 ? battle.Turn : Math.Min(battle.Turn, data.Scenario.Objective.LastTurn));
        }
        turns.Sort();
        string rates = string.Join(", ", data.Scenario.Factions.Select(f => $"{f.Name} {100.0 * (wins.TryGetValue(f.Id, out int n) ? n : 0) / battles:0}%"));
        Console.WriteLine($"{label,-10} {rates}  걸린 턴: 가운데 {turns[battles / 2]}, 열 판 중 여덟 판이 {turns[battles / 10]}~{turns[battles * 9 / 10]}"
            + $"  전법 {100.0 * tactics / attacks:0}%" + (falls > 0 ? $"  함락 {falls}번 가운데 성벽이 무너져서 {walls}번" : "") + (raids > 0 ? $"  산길로 간 판 {raids}, 뒤에서 친 판 {behind}" : "") + (questions > 0 ? $"  한 턴에 묻는 횟수 {(double)questions / turns.Sum():0.0}" : ""));
        if (player == null) Console.WriteLine("           한 판에 쓴 전법: " + string.Join(", ", used.OrderByDescending(u => u.Value).Select(u => $"{u.Key} {(double)u.Value / battles:0.0}")));
    }
}
