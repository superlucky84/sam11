using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// AI 세력의 작전. 부대마다 맡길 일만 정하고, 움직임과 대응은 플레이어의 맡긴 부대와 똑같이 기질을 따른다.
    /// 세력이 아는 정보만 본다.
    /// </summary>
    internal static class Strategist
    {
        private const double WeakTroops = .25;

        /// <summary>여러 적에게 맞을 자리에 있으면 집중한다 (규칙서 RL-219).</summary>
        public static bool WantsFocus(FactionView view, KnownUnit unit)
        {
            return Combat.FocusError(view.Rules, unit, unit.Own.Spirit) == null
                && view.Units.Count(u => !view.IsOwn(u) && Combat.InRange(view, u, unit.Coord)) >= view.Rules.Focus.AutoFoes;
        }

        /// <summary>지쳤고 가까이에 적이 없으면 쉰다 (규칙서 RL-220).</summary>
        public static bool WantsRest(FactionView view, KnownUnit unit) => unit.Morale < view.Rules.Rest.AutoBelow
            && view.Units.All(u => view.IsOwn(u) || Hex.Distance(u.Coord, unit.Coord) > view.Rules.Judge.ThreatRadius);

        /// <summary>
        /// 재료가 있고 이번 턴에 싸울 적이 없으면 방어 시설을 짓는다 (규칙서 RL-416). 배가 오고 있으면 가장 넓은 물목부터 막고,
        /// 화살탑은 적이 내리거나 거점에 붙을 칸이 많이 닿는 곳에 세운다. 지을 곳이 없으면 null
        /// </summary>
        public static AutoStep Build(FactionView view, KnownUnit unit)
        {
            int towers = view.Stock(view.FactionId, WorkKind.Tower), chains = view.Stock(view.FactionId, WorkKind.Chain);
            List<KnownUnit> enemies = view.Units.Where(u => !view.IsOwn(u)).ToList();
            if (towers + chains == 0 || unit.Own.Acted || enemies.Any(e => view.SpotAgainst(unit, e).HasValue)) return null;

            AutoStep best = null;
            double bestValue = 0;
            void Consider(WorkKind kind, HexCoord at, double value)
            {
                if (value <= bestValue || !(view.SpotToBuild(unit, kind, at) is HexCoord from)) return;
                bestValue = value;
                best = new AutoStep
                {
                    UnitId = unit.Id, MoveTo = from == unit.Coord ? (HexCoord?)null : from, Action = UnitAction.Build(kind, at),
                    Reason = $"{Korean.Object(Works.Name(kind))} 지으려 합니다",
                };
            }

            if (chains > 0 && enemies.Any(e => view.Afloat(e.Coord)))
            {
                // 더 넓은 물목에 닿는 아군이 있으면 그 부대에 맡긴다.
                Narrow widest = view.Narrows.Where(n => view.Units.Any(u => view.IsOwn(u) && !u.Own.Acted && view.SpotToBuild(u, WorkKind.Chain, n.Cells[0]).HasValue))
                    .OrderByDescending(n => n.Cells.Count).FirstOrDefault();
                if (widest != null) Consider(WorkKind.Chain, widest.Cells[0], 100);
            }
            if (towers > 0)
                foreach (HexCoord at in view.Map.Coords.Where(c => enemies.All(e => Hex.Distance(c, e.Coord) > view.Rules.Siege.ShotRange)))
                    Consider(WorkKind.Tower, at, TowerValue(view, at));
            return best;
        }

        /// <summary>적이 내리거나 거점에 붙을 칸이 화살에 얼마나 닿는지. 이미 다른 탑이 지키는 칸은 세지 않는다.</summary>
        private static double TowerValue(FactionView view, HexCoord at)
        {
            bool Beside(HexCoord c) => view.Castles.Any(castle => castle.FactionId == view.FactionId && Battlefields.Distance(c, castle) == 1);
            double value = Beside(at) ? -5 : 0; // 거점 바로 옆은 부대가 설 자리로 남긴다.
            foreach (HexCoord c in Hex.Spiral(at, (int)view.Rules.Siege.ShotRange))
                if (view.Map.TryGet(c, out Terrain terrain) && view.Works.All(w => w.Kind != WorkKind.Tower || Battlefields.Distance(c, w) > view.Rules.Siege.ShotRange))
                    value += terrain == Terrain.Shore ? 3 : terrain == Terrain.River || Beside(c) ? 1 : 0;
            return value;
        }

        public static Order ChooseOrder(FactionView view, KnownUnit unit)
        {
            Dictionary<HexCoord, int> costs = view.Ways(unit, new[] { unit.Coord }, outward: true);
            double Turns(IEnumerable<HexCoord> around)
            {
                int cost = around.Where(costs.ContainsKey).Select(c => costs[c]).DefaultIfEmpty(1000).Min();
                return Math.Max(0, (double)cost / unit.Profile.MoveBudget);
            }

            KnownCastle home = view.Castles.Where(c => c.FactionId == view.FactionId)
                .OrderBy(c => Battlefields.Distance(unit.Coord, c)).FirstOrDefault();
            if (home != null && unit.Troops < unit.MaxTroops * WeakTroops) return Order.Enter(home.Id);

            // 병력이 모자라면 들로 나가지 않고 관문과 항구를 지킨다 (규칙서 RL-117).
            Objective goal = view.Objective;
            KnownCastle post = goal == null || goal.AttackerId == view.FactionId ? null : view.Castle(goal.CastleId);
            if (post != null && post.IsPost && post.FactionId == view.FactionId
                && view.Units.Where(view.IsOwn).Sum(u => u.Troops) < view.Units.Where(u => !view.IsOwn(u)).Sum(u => u.Troops))
                return unit.Troops < unit.MaxTroops * AutoPilot.FrontTroops ? Order.Enter(post.Id) : Order.Guard(post.Id);

            Order best = null;
            double bestValue = double.NegativeInfinity;
            void Consider(Order order, double value)
            {
                if (value <= bestValue) return;
                bestValue = value;
                best = order;
            }

            foreach (KnownUnit enemy in view.Units.Where(u => !view.IsOwn(u)))
            {
                IReadOnlyList<AttackForecast> forecasts = view.PreviewAttack(unit, enemy);
                double damage = Combat.Average(forecasts, f => f.ExpectedDamage), counter = Combat.Average(forecasts, f => f.ExpectedCounter);
                int helpers = view.Units.Count(u => u.Id != unit.Id && u.Own?.Order?.TargetId == enemy.Id);
                double value = 1.2 * Math.Min(1, damage / enemy.Troops) - counter / unit.Troops
                    + .12 * Math.Min(helpers, 2)
                    - .35 * Turns(Hex.Spiral(enemy.Coord, unit.Profile.Range));
                // 지키는 쪽은 거점에 다가온 적부터 막는다.
                if (home != null && Battlefields.Distance(enemy.Coord, home) <= 2) value += .35;
                Consider(Order.Destroy(enemy.Id), value);
            }

            foreach (KnownCastle castle in view.Castles.Where(c => c.FactionId != view.FactionId))
            {
                SiegeForecast siege = view.PreviewSiege(unit, castle);
                double progress = Math.Max((double)siege.WallDamage / castle.Defense, (double)siege.TroopsDamage / castle.Troops);
                double value = Math.Min(1, 2 * progress) - .2 * Turns(castle.Cells.SelectMany(c => Hex.Spiral(c, unit.Profile.Range)));
                // 기한이 다가올수록 들판의 적보다 거점을 먼저 친다.
                if (goal != null && goal.AttackerId == view.FactionId && goal.CastleId == castle.Id)
                    value += .1 + .5 * view.Turn / goal.LastTurn;
                Consider(Order.Capture(castle.Id), value);
            }
            return best;
        }
    }
}
