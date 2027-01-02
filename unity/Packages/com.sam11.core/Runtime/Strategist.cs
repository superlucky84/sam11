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

        public static Order ChooseOrder(FactionView view, KnownUnit unit)
        {
            Dictionary<HexCoord, int> costs = Movement.TravelCostField(
                view.Map, unit.Coord, unit.Profile.Move, view.Query(unit).BlockedCities, true);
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
