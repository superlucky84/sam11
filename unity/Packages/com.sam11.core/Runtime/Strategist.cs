using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// AI 세력의 작전. 부대마다 목표와 태세만 정하고, 움직임은 플레이어의 자동 부대와 똑같이 기질에 맡긴다.
    /// 세력이 아는 정보만 본다. 난수는 전투와 따로 써서 전투 결과를 미리 알 수 없다.
    /// </summary>
    internal static class Strategist
    {
        private const double WeakTroops = .25;

        /// <summary>기질을 들킨 주장이 지력에 따라 다른 태세를 정한다 (규칙서 RL-214).</summary>
        public static Stance? ChooseStance(FactionView view, KnownUnit unit, Rng random)
        {
            JudgeRules rules = view.Rules.Judge;
            double chance = (unit.Commander.Stats.Intel - rules.BluffIntel) * rules.BluffPerIntel;
            if (!unit.Own.Exposed || chance <= 0 || !random.Chance(chance)) return null;
            Disposition nature = unit.Commander.Disposition;
            return random.Pick(new[] { Stance.Counter, Stance.Hold, Stance.Yield }
                .Where(s => s != nature.StanceEven && s != nature.StanceOutnumbered).ToList());
        }

        public static Order ChooseOrder(FactionView view, KnownUnit unit)
        {
            Dictionary<HexCoord, int> costs = Movement.TravelCostField(
                view.Map, unit.Coord, unit.Profile.Move, view.Query(unit).BlockedCities);
            double Turns(IEnumerable<HexCoord> around)
            {
                int cost = around.Where(costs.ContainsKey).Select(c => costs[c]).DefaultIfEmpty(1000).Min();
                return Math.Max(0, (double)cost / unit.Profile.MoveBudget);
            }

            KnownCastle home = view.Castles.Where(c => c.FactionId == view.FactionId)
                .OrderBy(c => Battlefields.Distance(unit.Coord, c)).FirstOrDefault();
            if (home != null && unit.Troops < unit.MaxTroops * WeakTroops) return Order.Enter(home.Id);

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
                double damage = forecasts.Average(f => f.Damage), counter = forecasts.Average(f => f.CounterDamage);
                int helpers = view.Units.Count(u => u.Id != unit.Id && u.Own?.Order?.TargetId == enemy.Id);
                double value = 1.2 * Math.Min(1, damage / enemy.Troops) - counter / unit.Troops
                    + .12 * Math.Min(helpers, 2)
                    - .35 * Turns(Hex.Spiral(enemy.Coord, unit.Profile.Range));
                // 지키는 쪽은 거점에 다가온 적부터 막는다.
                if (home != null && Battlefields.Distance(enemy.Coord, home) <= 2) value += .35;
                Consider(Order.Destroy(enemy.Id), value);
            }

            Objective goal = view.Objective;
            foreach (KnownCastle castle in view.Castles.Where(c => c.FactionId != view.FactionId))
            {
                SiegeForecast siege = view.PreviewSiege(unit, castle);
                double progress = Math.Max((double)siege.WallDamage / castle.Defense, (double)siege.TroopsDamage / castle.Troops);
                double value = Math.Min(1, 2 * progress) - .2 * Turns(castle.Cells.SelectMany(c => Hex.Spiral(c, unit.Profile.Range)));
                // 기한이 다가올수록 들판의 적보다 거점을 먼저 친다.
                if (goal != null && goal.AttackerId == view.FactionId && goal.CityId == castle.Id)
                    value += .1 + .5 * view.Turn / goal.LastTurn;
                Consider(Order.Capture(castle.Id), value);
            }
            return best;
        }
    }
}
