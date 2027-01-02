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

        /// <summary>한 번 더 치면 무너질 만한 수비병</summary>
        private const int NearlyEmpty = 800;

        /// <summary>적의 병기를 부수거나 아군 병기를 지키는 일에 더하는 값</summary>
        private const double EngineValue = .35;

        /// <summary>성을 지키던 부대가 병기를 치러 나가는 거리. 정란이 쏘기 시작하는 세 칸보다 하나 멀다.</summary>
        private const int SortieRange = 4;

        /// <summary>산길로 돌아갈 만큼, 또 출구를 막을 만큼 성한 병력의 비율</summary>
        private const double RaidTroops = .6;

        /// <summary>관문 앞에 남길 부대와 산길로 돌릴 부대의 수</summary>
        private const int FrontUnits = 3, Raiders = 2;

        /// <summary>부장이 돌아온 뒤 산길을 지나 관문의 뒤를 치기까지 남아 있어야 하는 턴</summary>
        private const int RaidTurns = 5;

        /// <summary>
        /// 관문을 칠 때 산길을 찾으러 보낼 부장의 이름표 (규칙서 RL-428). 가장 빨리 돌아올 사람을 둘레에 산이 많은 부대에서 보낸다.
        /// 보낼 까닭이 없거나 다른 부대가 보낼 차례면 null
        /// </summary>
        public static string ScoutFor(FactionView view, KnownUnit unit)
        {
            Objective goal = view.Objective;
            if (!view.TrailRumor || view.Trails.Count > 0 || goal == null || goal.AttackerId != view.FactionId || view.Units.Any(u => view.IsOwn(u) && u.Away != null)) return null;
            KnownOfficer Quickest(KnownUnit u) => u.Officers.Skip(1).OrderBy(o => Trails.ScoutTurns(view.Rules, o.Stats)).First();
            int Turns(KnownUnit u) => Trails.ScoutTurns(view.Rules, Quickest(u).Stats);
            int Hills(KnownUnit u) => view.Map.Coords.Count(c => view.Map[c] == Terrain.Mountain && Trails.InReach(view.Rules, u.Coord, c));
            KnownUnit best = view.Units.Where(u => view.IsOwn(u) && u.Officers.Count > 1 && u.Composure != Composure.Confused && Hills(u) > 0
                && goal.Allows(view.Turn + Turns(u) + RaidTurns)).OrderBy(Turns).ThenByDescending(Hills).FirstOrDefault();
            return best?.Id == unit.Id ? Quickest(unit).Id : null;
        }

        /// <summary>거점을 얼마나 서둘러 쳐야 하는지 (0~1). 기한이 없는 싸움에서는 남은 병량이 기한이다 (규칙서 RL-438).</summary>
        private static double Urgency(FactionView view, KnownUnit unit)
        {
            const double Ample = 15;
            if (view.Objective.LastTurn > 0) return (double)view.Turn / view.Objective.LastTurn;
            return Math.Max(0, 1 - unit.Own.Food / (double)Combat.Upkeep(view.Rules, unit.Troops, unit.Profile, unit.Supply) / Ample);
        }

        private static bool OnTrail(FactionView view, KnownUnit unit) => view.Map[unit.Coord] == Terrain.Trail;

        /// <summary>
        /// 산길로 관문의 뒤를 치러 갈 일 (규칙서 RL-428). 가까운 부대부터 한둘만 돌린다. 돌아갈 까닭이 없거나 이미 뒤에 있으면 null
        /// </summary>
        private static Order Raid(FactionView view, KnownUnit unit, KnownCastle post)
        {
            if (view.Trails.Count == 0) return null;
            bool Around(KnownUnit u) => OnTrail(view, u) || post.Behind(u.Coord);
            // 관문 바로 뒤에서 가장 빨리 닿는 칸과 그 비용. 뒤가 적으로 차 있으면 그 적을 칠 수 있는 한 칸 밖
            (HexCoord Cell, int Cost)? Way(KnownUnit u) => view.Ways(u, new[] { u.Coord }, outward: true)
                .Where(c => post.Behind(c.Key) && Battlefields.Distance(c.Key, post) <= 2 && (c.Key == u.Coord || view.UnitOn(c.Key) == null))
                .OrderBy(c => Battlefields.Distance(c.Key, post)).ThenBy(c => c.Value).ThenBy(c => c.Key.Q).ThenBy(c => c.Key.R).Select(c => ((HexCoord, int)?)(c.Key, c.Value)).FirstOrDefault();

            if (OnTrail(view, unit))
            {
                KnownUnit inWay = view.Units.Where(u => !view.IsOwn(u) && Around(u) && view.SpotAgainst(unit, u).HasValue).OrderBy(u => u.Troops).FirstOrDefault();
                if (inWay != null) return Order.Destroy(inWay.Id);
            }
            else if (Around(unit)) return null;
            else
            {
                // 관문 앞은 좁으므로 앞에서 싸울 부대를 빼고, 뒤에서 차례를 기다리는 부대를 돌린다. 노병은 앞에서도 너머로 쏠 수 있어 남긴다.
                List<KnownUnit> army = view.Units.Where(u => view.IsOwn(u) && !u.Profile.Branch.IsEngine()).ToList();
                var front = new HashSet<string>(army.Where(u => !u.Profile.Branch.Shoots() && !Around(u)).OrderBy(u => Battlefields.Distance(u.Coord, post))
                    .ThenByDescending(u => view.PreviewSiege(u, post).WallDamage).Take(FrontUnits).Select(u => u.Id));
                int wanted = Raiders - army.Count(Around);
                bool Free(KnownUnit u) => !Around(u) && !front.Contains(u.Id) && !u.Profile.Branch.Shoots() && u.Troops >= u.MaxTroops * RaidTroops
                    && view.Units.All(e => view.IsOwn(e) || Hex.Distance(e.Coord, u.Coord) > 1);
                if (wanted <= 0 || !Free(unit)) return null;
                List<(KnownUnit Unit, int Cost)> line = army.Where(Free).Select(u => (u, Way(u)?.Cost ?? int.MaxValue)).OrderBy(u => u.Item2).Take(wanted).ToList();
                int cost = line.Where(u => u.Unit.Id == unit.Id).Select(u => u.Cost).DefaultIfEmpty(int.MaxValue).First();
                if (cost == int.MaxValue || !view.Objective.Allows(view.Turn + cost / unit.Profile.MoveBudget + 2)) return null;
            }
            return view.SpotAgainst(unit, post) is HexCoord spot && post.Behind(spot) ? Order.Capture(post.Id)
                : Way(unit) is (HexCoord, int) way ? Order.March(way.Cell) : null;
        }

        /// <summary>
        /// 산길로 오는 적이나 관문의 뒤로 나온 적을 막으러 갈 일 (규칙서 RL-428). 산길마다, 뒤로 나온 적마다 가장 가까운 부대 하나가 맡는다.
        /// 막을 적이 없거나 다른 부대가 맡으면 null
        /// </summary>
        private static Order Block(FactionView view, KnownUnit unit, KnownCastle post)
        {
            var free = view.Units.Where(u => view.IsOwn(u) && u.Composure != Composure.Confused && u.Troops >= u.MaxTroops * AutoPilot.FrontTroops).ToList();
            foreach (IGrouping<string, KnownUnit> party in view.Units.Where(u => !view.IsOwn(u) && (OnTrail(view, u) || post.Behind(u.Coord)))
                .GroupBy(u => view.Trails.FirstOrDefault(t => t.Cells.Contains(u.Coord))?.Id ?? u.Id))
            {
                Trail trail = view.Trails.FirstOrDefault(t => t.Id == party.Key);
                HexCoord exit = trail == null ? party.First().Coord : new[] { trail.Cells[0], trail.Cells[trail.Cells.Count - 1] }.OrderBy(c => post.Behind(c) ? 0 : 1).First();
                KnownUnit near = free.OrderBy(u => Hex.Distance(u.Coord, exit)).ThenByDescending(u => u.Troops).FirstOrDefault();
                if (near == null) return null;
                free.Remove(near);
                if (near.Id != unit.Id) continue;

                KnownUnit foe = party.Where(u => view.SpotAgainst(unit, u) is HexCoord spot && view.Map[spot] != Terrain.Trail).OrderBy(u => Hex.Distance(u.Coord, exit)).FirstOrDefault();
                if (foe != null || trail == null) return Order.Destroy((foe ?? party.First()).Id);
                // 아직 닿지 않으면 출구의 바로 앞을 막고 기다린다.
                Dictionary<HexCoord, int> costs = view.Ways(unit, new[] { unit.Coord }, outward: true);
                HexCoord? stand = Hex.Directions.Select(d => exit + d).Where(c => costs.ContainsKey(c) && view.Map[c] != Terrain.Trail && (c == unit.Coord || view.UnitOn(c) == null))
                    .OrderBy(c => costs[c]).Cast<HexCoord?>().FirstOrDefault();
                return stand.HasValue ? Order.March(stand.Value) : null;
            }
            return null;
        }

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

        /// <summary>
        /// 이기기 어려워진 나라의 싸움에서 물러날지 (규칙서 RL-453). 남은 병사가 지키는 쪽에 크게 밀리고 성벽이 아직 튼튼하거나, 병량이 떨어졌으면 물러난다.
        /// </summary>
        public static bool WantsOut(FactionView view, KnownUnit unit)
        {
            const double Hopeless = .4, Firm = .35, Frail = .15;
            Objective goal = view.Objective;
            if (goal == null || goal.LastTurn > 0 || goal.AttackerId != view.FactionId) return false;
            KnownCastle castle = view.Castle(goal.CastleId);
            int mine = view.Units.Where(view.IsOwn).Sum(u => u.Troops), foes = castle.Troops + view.Units.Where(u => !view.IsOwn(u)).Sum(u => u.Troops);
            return mine < foes * Hopeless && castle.Defense > castle.MaxDefense * Firm || unit.Own.Food == 0 && castle.Defense > castle.MaxDefense * Frail && castle.Troops > NearlyEmpty;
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

            // 병력이 모자라면 들로 나가지 않고 관문과 항구, 두꺼운 성을 지킨다 (규칙서 RL-117).
            Objective goal = view.Objective;
            KnownCastle aim = goal == null ? null : view.Castle(goal.CastleId);
            if (aim?.Facing != null && (goal.AttackerId == view.FactionId ? Raid(view, unit, aim) : Block(view, unit, aim)) is Order turn) return turn;
            KnownCastle post = goal == null || goal.AttackerId == view.FactionId ? null : aim;
            if (post != null && (post.IsPost || post.Thick) && post.FactionId == view.FactionId
                && view.Units.Where(view.IsOwn).Sum(u => u.Troops) < view.Units.Where(u => !view.IsOwn(u)).Sum(u => u.Troops))
            {
                if (post.IsPost) return unit.Troops < unit.MaxTroops * AutoPilot.FrontTroops ? Order.Enter(post.Id) : Order.Guard(post.Id);
                // 성에서는 병기가 다가오면 노병이 아닌 부대가 나가서 친다 (RL-422).
                KnownUnit engine = unit.Profile.Branch.Shoots() ? null : view.Units
                    .Where(u => !view.IsOwn(u) && u.Profile.Branch.IsEngine() && Battlefields.Distance(u.Coord, post) <= SortieRange)
                    .OrderBy(u => view.SpotAgainst(unit, u).HasValue ? 0 : 1).ThenBy(u => Hex.Distance(unit.Coord, u.Coord)).ThenBy(u => u.Troops).FirstOrDefault();
                return engine != null ? Order.Destroy(engine.Id) : Order.Guard(post.Id);
            }

            Order best = null;
            double bestValue = double.NegativeInfinity;
            void Consider(Order order, double value)
            {
                if (value <= bestValue) return;
                bestValue = value;
                best = order;
            }

            // 병기는 거점만 노린다 (규칙서 RL-422).
            List<KnownCastle> targets = view.Castles.Where(c => c.FactionId != view.FactionId).ToList();
            bool hauling = unit.Profile.Branch.IsEngine() && targets.Count > 0;
            List<KnownUnit> engines = view.Units.Where(u => view.IsOwn(u) && u.Id != unit.Id && u.Profile.Branch.IsEngine()).ToList();
            foreach (KnownUnit enemy in view.Units.Where(u => !view.IsOwn(u) && !hauling))
            {
                IReadOnlyList<AttackForecast> forecasts = view.PreviewAttack(unit, enemy);
                double damage = Combat.Average(forecasts, f => f.ExpectedDamage), counter = Combat.Average(forecasts, f => f.ExpectedCounter);
                int helpers = view.Units.Count(u => u.Id != unit.Id && u.Own?.Order?.TargetId == enemy.Id);
                double value = 1.2 * Math.Min(1, damage / enemy.Troops) - counter / unit.Troops
                    + .12 * Math.Min(helpers, 2)
                    - .35 * Turns(Hex.Spiral(enemy.Coord, unit.Profile.Range));
                // 지키는 쪽은 거점에 다가온 적부터 막는다.
                if (home != null && Battlefields.Distance(enemy.Coord, home) <= 2) value += .35;
                // 아군 병기에 다가온 적부터 막고, 적의 병기부터 노린다.
                if (enemy.Profile.Branch.IsEngine() || engines.Any(e => Hex.Distance(e.Coord, enemy.Coord) <= 2)) value += EngineValue;
                Consider(Order.Destroy(enemy.Id), value);
            }

            foreach (KnownCastle castle in targets)
            {
                SiegeForecast siege = view.PreviewSiege(unit, castle);
                double progress = Math.Max((double)siege.WallDamage / castle.Defense, (double)siege.TroopsDamage / castle.Troops);
                double value = Math.Min(1, 2 * progress) - .2 * Turns(castle.Cells.SelectMany(c => Hex.Spiral(c, unit.Profile.Range)));
                // 남은 시간이 줄수록 들판의 적보다 거점을 먼저 친다.
                if (goal != null && goal.AttackerId == view.FactionId && goal.CastleId == castle.Id)
                    value += .1 + .5 * Urgency(view, unit);
                Consider(Order.Capture(castle.Id), value);
            }
            return best;
        }
    }
}
