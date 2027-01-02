using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>맡긴 부대가 이번 턴에 할 일</summary>
    public sealed class AutoStep
    {
        public string UnitId { get; internal set; }
        /// <summary>제자리에 있으면 null</summary>
        public HexCoord? MoveTo { get; internal set; }
        public UnitAction Action { get; internal set; } = UnitAction.Wait;
        /// <summary>무엇을 왜 하려는지. 진행하기 전에 그대로 보여 준다 (규칙서 RL-903).</summary>
        public string Reason { get; internal set; }
        /// <summary>목표를 이루었거나 잃어 지운다.</summary>
        internal bool OrderDone;
        /// <summary>멈춰 살펴서 기질을 알아낼 적 부대</summary>
        internal IReadOnlyList<string> Studied = Array.Empty<string>();
    }

    /// <summary>
    /// 목표를 받은 부대의 판단 (규칙서 RL-107~RL-112, 9장).
    /// 플레이어의 자동 부대와 AI 부대가 함께 쓰며, 세력이 아는 정보만 본다.
    /// </summary>
    internal static class AutoPilot
    {
        public static AutoStep Decide(FactionView view, KnownUnit unit) => new Decision(view, unit).Make();

        /// <summary>적 성의 화살이 닿는 칸을 얼마나 꺼리는지. 평지 두 칸을 돌아가는 값이다.</summary>
        private const double CoveredPenalty = 200;

        /// <summary>적 화살탑의 화살은 덜 꺼린다. 길목에 서 있어 늘 비켜 갈 수는 없기 때문이다.</summary>
        private const double TowerPenalty = 60;

        /// <summary>관문을 지킬 때 앞을 막아설 만큼 성한 병력의 비율</summary>
        internal const double FrontTroops = .45;

        /// <summary>항구를 지킬 때 나가는 거리. 모래톱으로 내리는 적을 막는다 (규칙서 RL-117).</summary>
        private const int PortGuard = 2;

        /// <summary>관문을 지킬 때: 앞자리와 싸움의 값, 맞닿은 적 하나와 뒤에서 기다리는 것의 손해</summary>
        private const double FrontValue = .35, FightValue = .25, ExposedValue = .05, WaitCost = .1;

        /// <summary>뭍에서 한 번 더 치면 무너질 만한 성벽의 비율과 수비병</summary>
        private const double NearlyFallen = .1, NearlyEmpty = 800;

        private sealed class Decision
        {
            private readonly FactionView _view;
            private readonly KnownUnit _unit;
            private readonly Order _order;
            private readonly Disposition _nature;
            private readonly KnownUnit _foe;
            private readonly KnownCastle _castle;
            private readonly List<KnownUnit> _enemies;
            private readonly List<ReachableHex> _spots;
            /// <summary>모든 칸에서 목표까지 남은 비용. 행군할 때 셈한다.</summary>
            private Dictionary<HexCoord, int> _costs;

            public Decision(FactionView view, KnownUnit unit)
            {
                _view = view;
                _unit = unit;
                _order = unit.Own.Order;
                _nature = unit.Commander.Disposition;
                if (_order.Kind == OrderKind.Destroy) _foe = view.Unit(_order.TargetId);
                if (_order.Kind == OrderKind.Capture || _order.Kind == OrderKind.Enter || _order.Kind == OrderKind.Guard) _castle = view.Castle(_order.TargetId);
                _enemies = view.Units.Where(u => !view.IsOwn(u))
                    .OrderBy(u => Hex.Distance(unit.Coord, u.Coord)).ThenBy(u => u.Troops).ToList();
                _spots = view.Reachable(unit).ToList();
            }

            /// <summary>그 칸에서 공격이 닿는 거리</summary>
            private int Reach(HexCoord from) => Combat.Reach(_view, _unit, from);

            private bool Shoots => _unit.Profile.Branch.Shoots();

            /// <summary>거점을 치러 가는 병기. 한눈팔지 않고 나아간다 (규칙서 RL-422).</summary>
            private bool Hauling => _unit.Profile.Branch.IsEngine() && _order.Kind == OrderKind.Capture;

            /// <summary>
            /// 그 칸에서 거점을 칠 만한지. 노병이 아니면 배에서는 힘을 내지 못하고, 배에서는 누구도 함락하지 못하므로
            /// 거의 무너진 거점도 뭍에 내려서 친다 (규칙서 RL-413, RL-414).
            /// </summary>
            private bool CanStorm(HexCoord from) => !_view.Afloat(from)
                || Shoots && _castle.Defense > _castle.MaxDefense * NearlyFallen && _castle.Troops > NearlyEmpty;

            /// <summary>그 칸에서 목표까지의 거리</summary>
            private int Gap(HexCoord from) =>
                _castle != null ? Battlefields.Distance(from, _castle) : Hex.Distance(from, _foe?.Coord ?? _order.Coord);

            private AutoStep Step(string reason, HexCoord? moveTo = null, UnitAction? action = null, bool done = false) => new AutoStep
            {
                UnitId = _unit.Id, MoveTo = moveTo, Action = action ?? UnitAction.Wait, Reason = reason, OrderDone = done,
            };

            public AutoStep Make()
            {
                string lost = LostGoal();
                if (lost != null) return Step(lost, done: true);
                if (_order.Kind == OrderKind.Guard) return StandGuard();
                return Arrive(_unit.Coord, null) ?? FollowNature() ?? Strike(null) ?? March();
            }

            private string LostGoal()
            {
                switch (_order.Kind)
                {
                    case OrderKind.Destroy when _foe == null: return "쫓던 부대가 사라졌습니다";
                    case OrderKind.Capture when _castle.FactionId == _unit.FactionId:
                        return Korean.Object(_castle.Name) + " 이미 차지했습니다";
                    case OrderKind.Guard when _castle.FactionId != _unit.FactionId:
                    case OrderKind.Enter when _castle.FactionId != _unit.FactionId:
                        return Korean.Object(_castle.Name) + " 잃어 갈 곳이 없습니다";
                    default: return null;
                }
            }

            /// <summary>
            /// 거점에서 한 칸 안에만 서서 닿는 적과 싸운다 (규칙서 RL-117). 관문이면 노병과 다친 부대는 안쪽에 서고,
            /// 가까이 붙어 싸우는 부대는 성한 동안 앞을 막아선다.
            /// </summary>
            private AutoStep StandGuard()
            {
                int room = _castle.IsPort ? PortGuard : 1;
                // 한 칸 더 뒤에 있으면 자리가 날 때까지 그대로 기다릴 수도 있다.
                List<(HexCoord Coord, int Cost)> posts = _spots.Where(s => Gap(s.Coord) <= room && !_view.Afloat(s.Coord)).Select(s => (s.Coord, s.Cost)).ToList();
                if (Gap(_unit.Coord) <= room + 1) posts.Add((_unit.Coord, 0));
                if (posts.Count == 0) return March();
                // 적이 관문을 지나지 않고 올 수 있는 쪽이 바깥이다.
                Dictionary<HexCoord, int> open = _castle.IsPost && !_castle.IsPort
                    ? Movement.TravelCostField(_view.Map, _enemies.Select(e => e.Coord).ToList(), _unit.Profile.Move, new HashSet<HexCoord>(_castle.Cells), true) : null;
                // 항구는 어디로든 돌아올 수 있으므로 배가 닿는 모래톱 곁이 바깥이다.
                bool Outside(HexCoord c) => _castle.IsPort ? Hex.Spiral(c, 1).Any(n => _view.Map.TryGet(n, out Terrain t) && t == Terrain.Shore) : open != null && open.ContainsKey(c);
                bool front = !Shoots && _unit.Troops >= _unit.MaxTroops * FrontTroops;
                double Place(HexCoord c) => (Outside(c) ? front ? FrontValue : -FrontValue : 0) - (Gap(c) > room ? WaitCost : 0)
                    - ExposedValue * _enemies.Count(e => Hex.Distance(e.Coord, c) <= 1);

                (HexCoord? To, KnownUnit Foe) best = (null, null);
                double bestValue = double.NegativeInfinity;
                foreach ((HexCoord coord, int cost) in posts.OrderBy(p => p.Cost).ThenBy(p => p.Coord.Q).ThenBy(p => p.Coord.R))
                {
                    FactionView view = _view.WithUnitAt(_unit.Id, coord);
                    KnownUnit self = view.Unit(_unit.Id);
                    foreach (KnownUnit foe in _enemies.Where(e => Hex.Distance(coord, e.Coord) <= Reach(coord)).Prepend(null))
                    {
                        double value = Place(coord) + (foe == null ? 0 : FightValue + Combat.Average(view.PreviewAttack(self, foe), f =>
                            Math.Min(1, f.ExpectedDamage / foe.Troops) - Math.Min(1, f.ExpectedCounter / _unit.Troops)));
                        if (value <= bestValue) continue;
                        bestValue = value;
                        best = (coord == _unit.Coord ? (HexCoord?)null : coord, foe);
                    }
                }
                return best.Foe != null ? Fight(best.Foe, best.To, $"{_castle.Title()}에 다가온 {Korean.Object(best.Foe.Name)} 막으려 합니다")
                    : Step(Outside(best.To ?? _unit.Coord) ? $"{_castle.Title()} 앞을 막아서려 합니다" : $"{Korean.Object(_castle.Title())} 지키려 합니다", best.To);
            }

            /// <summary>이동과 입성 목표의 도착. 목표 칸에 다른 부대가 있으면 바로 옆 칸도 도착으로 본다.</summary>
            private AutoStep Arrive(HexCoord at, HexCoord? moveTo)
            {
                if (_order.Kind == OrderKind.Enter && Gap(at) <= 1)
                    return Step($"{_castle.Name}에 들어가려 합니다", moveTo, UnitAction.Enter(_castle.Id));
                if (_order.Kind != OrderKind.March) return null;
                KnownUnit there = _view.UnitOn(_order.Coord);
                bool arrived = at == _order.Coord || Gap(at) == 1 && (there != null && there.Id != _unit.Id || _view.WorkOn(_order.Coord) != null);
                return arrived ? Step("지정한 칸에 멈추려 합니다", moveTo, done: true) : null;
            }

            /// <summary>목표보다 기질이 먼저인 일 (규칙서 RL-902). 없으면 null</summary>
            private AutoStep FollowNature()
            {
                if (_order.Kind == OrderKind.Enter) return null;
                JudgeRules rules = _view.Rules.Judge;
                List<KnownUnit> inRange = _enemies.Where(e => Combat.InRange(_view, _unit, e.Coord)).ToList();

                if (_nature.RetreatRatio > 0)
                {
                    bool Near(KnownUnit u) => Hex.Distance(_unit.Coord, u.Coord) <= rules.ThreatRadius;
                    List<KnownUnit> threats = _enemies.Where(Near).ToList();
                    int friends = _view.Units.Where(u => _view.IsOwn(u) && Near(u)).Sum(u => u.Troops);
                    HexCoord? back = threats.Sum(u => u.Troops) > friends * _nature.RetreatRatio ? RetreatTo(threats) : null;
                    if (back.HasValue) return Step("가까운 적의 병력이 많아 물러나려 합니다", back);
                }

                if (_nature.Watch && inRange.Count == 0)
                {
                    List<KnownUnit> strangers = _enemies.Where(e =>
                        Hex.Distance(_unit.Coord, e.Coord) <= rules.WatchRadius && e.Commander.Disposition == null).ToList();
                    if (strangers.Count > 0)
                    {
                        AutoStep watch = Step($"{strangers[0].Commander.Name}의 속을 몰라 멈춰 살피려 합니다");
                        watch.Studied = strangers.Select(s => s.Id).ToList();
                        return watch;
                    }
                }

                if (_order.Peaceful || Hauling) return null;
                if (_nature.Stand && inRange.Count > 0 && inRange.All(e => e.Id != _foe?.Id))
                    return Fight(inRange[0], null, $"자리를 지키며 {inRange[0].Name}와 맞서려 합니다");

                if (!_nature.Chase || _castle != null && Combat.InRange(_view, _unit, _castle)) return null;
                if (_foe != null && SpotAgainst(_foe, out _)) return null;
                foreach (KnownUnit weak in _enemies.Where(e => e.Troops < _unit.Troops).OrderBy(e => e.Troops))
                    if (SpotAgainst(weak, out HexCoord? spot))
                        return Fight(weak, spot, $"약해 보이는 {Korean.Object(weak.Name)} 쫓으려 합니다");
                return null;
            }

            /// <summary>그 적을 칠 수 있는 가장 가까운 자리. 지금 자리면 spot은 null이다.</summary>
            private bool SpotAgainst(KnownUnit enemy, out HexCoord? spot)
            {
                spot = null;
                if (Combat.InRange(_view, _unit, enemy.Coord)) return true;
                ReachableHex best = _spots.Where(s => Hex.Distance(s.Coord, enemy.Coord) <= Reach(s.Coord))
                    .OrderBy(s => s.Cost).FirstOrDefault();
                spot = best?.Coord;
                return best != null;
            }

            /// <summary>적에게서 멀어지고 아군 거점에 가까워지는 칸. 지금보다 나은 칸이 없으면 null</summary>
            private HexCoord? RetreatTo(List<KnownUnit> threats)
            {
                List<KnownCastle> homes = _view.Castles.Where(c => c.FactionId == _unit.FactionId).ToList();
                int Score(HexCoord c) => threats.Min(t => Hex.Distance(c, t.Coord)) * 3
                    - (homes.Count > 0 ? homes.Min(h => Battlefields.Distance(c, h)) : 0);
                int here = Score(_unit.Coord);
                return _spots.Where(s => Score(s.Coord) > here).OrderByDescending(s => Score(s.Coord)).ThenBy(s => s.Cost)
                    .Select(s => (HexCoord?)s.Coord).FirstOrDefault();
            }

            /// <summary>그 자리에서 목표를 칠 수 있으면 친다.</summary>
            private AutoStep Strike(HexCoord? from)
            {
                if (_order.Peaceful || Gap(from ?? _unit.Coord) > Reach(from ?? _unit.Coord)) return null;
                if (_castle != null && (_order.Kind != OrderKind.Capture || !CanStorm(from ?? _unit.Coord))) return null;
                return Storm(from);
            }

            private AutoStep Storm(HexCoord? from)
            {
                return _foe != null
                    ? Fight(_foe, from, $"{Korean.Object(_foe.Name)} 공격하려 합니다")
                    : Step($"{_castle.Name}의 성벽을 공격하려 합니다", from, UnitAction.Siege(_castle.Id));
            }

            /// <summary>적을 친다. 기책은 통할 만하면 먼저 혼란에 빠뜨리고, 나머지는 값을 견줘 전법을 섞어 쓴다.</summary>
            private AutoStep Fight(KnownUnit enemy, HexCoord? from, string reason)
            {
                FactionView view = from.HasValue ? _view.WithUnitAt(_unit.Id, from.Value) : _view;
                KnownUnit self = view.Unit(_unit.Id);
                if (_nature.Trick && Combat.ConfuseError(view, self, enemy) == null
                    && view.PreviewConfuse(self, enemy).Chance >= view.Rules.Confuse.AutoMin)
                    return Step($"{Korean.Object(enemy.Name)} 계략으로 흔들려 합니다", from, UnitAction.Confuse(enemy.Id));
                Tactic tactic = view.ChooseTactic(self, enemy);
                return Step(tactic == null ? reason : $"{reason} ({tactic.Name})", from, UnitAction.Attack(enemy.Id, tactic?.Id));
            }

            private AutoStep March()
            {
                HexCoord? to = BestSpot();
                HexCoord at = to ?? _unit.Coord;
                AutoStep done = Arrive(at, to) ?? Strike(to);
                if (done != null) return done;
                if (!_order.Peaceful)
                {
                    KnownUnit inWay = _enemies.Where(e => Hex.Distance(at, e.Coord) <= Reach(at))
                        .OrderBy(e => Gap(e.Coord)).ThenBy(e => e.Troops).FirstOrDefault();
                    if (inWay != null) return Fight(inWay, to, $"길을 막는 {inWay.Name}와 싸우려 합니다");
                }
                // 내릴 곳이 없으면 배에서라도 친다.
                if (_order.Kind == OrderKind.Capture && Gap(at) <= Reach(at)) return Storm(to);
                done = _order.Peaceful ? null : Breach(at, to);
                if (done != null) return done;
                return Step(to.HasValue ? GoalReason() : _unit.Bound ? "발이 묶여 제자리에 있으려 합니다" : "길이 막혀 제자리에 있으려 합니다", to);
            }

            /// <summary>길을 막는 시설을 먼저, 그다음 저를 쏘는 화살탑을 친다 (규칙서 RL-419).</summary>
            private AutoStep Breach(HexCoord at, HexCoord? to)
            {
                int here = _costs.TryGetValue(at, out int c) ? c : int.MaxValue;
                bool InWay(KnownWork w) => w.Cells.Any(cell => _costs.TryGetValue(cell, out int cost) && cost < here);
                KnownWork work = _view.Works.Where(w => w.FactionId != _unit.FactionId && Works.InReach(_view, _unit, at, w) && (w.Kind == WorkKind.Tower || InWay(w)))
                    .OrderBy(w => InWay(w) ? 0 : 1).ThenBy(w => w.Defense).FirstOrDefault();
                string what = work == null ? null : Korean.Object(Works.Name(work.Kind));
                return work == null ? null : Step(InWay(work) ? $"길을 막는 {what} 부수려 합니다" : $"다가가며 {what} 부수려 합니다", to, UnitAction.Raze(work.Id));
            }

            private string GoalReason()
            {
                switch (_order.Kind)
                {
                    case OrderKind.Enter: return $"{Korean.Toward(_castle.Name)} 돌아가려 합니다";
                    case OrderKind.Guard: return $"{Korean.Object(_castle.Title())} 지키러 가려 합니다";
                    case OrderKind.Capture: return $"{Korean.Toward(_castle.Name)} 나아가려 합니다";
                    case OrderKind.Destroy: return $"{_foe.Name}에게 다가가려 합니다";
                    default: return "지정한 칸으로 가려 합니다";
                }
            }

            /// <summary>이번 턴에 멈출 칸. 목표까지 남은 비용이 가장 적은 칸이며, 지금보다 나은 칸이 없으면 null이다.</summary>
            private HexCoord? BestSpot()
            {
                ISet<HexCoord> blocked = _view.Query(_unit).BlockedCities;
                IReadOnlyCollection<HexCoord> goals = _castle != null ? _castle.Cells : new[] { _foe?.Coord ?? _order.Coord };
                // 강가의 거점은 물 쪽에서도 닿으므로, 뭍에 내려야 하는 부대는 거점에 붙은 땅을 목표로 삼는다.
                if (_order.Kind == OrderKind.Capture && !(Shoots && CanStorm(_unit.Coord)))
                {
                    List<HexCoord> around = _castle.Cells.SelectMany(cell => Hex.Spiral(cell, 1)).Distinct().Where(_view.Map.Contains).ToList();
                    if (around.Any(n => _view.Afloat(n)))
                        goals = around.Where(n => !_view.Afloat(n) && !blocked.Contains(n)
                            && Movement.TerrainCost(_view.Map[n], _unit.Profile.Move) != Movement.Impassable).ToList();
                }
                Dictionary<HexCoord, int> costs = _costs = _view.Ways(_unit, goals, force: !_order.Peaceful);
                int hereCost = costs.TryGetValue(_unit.Coord, out int c) ? c : int.MaxValue / 100;
                int hereGap = Gap(_unit.Coord);
                List<KnownUnit> blockers = _order.Peaceful ? new List<KnownUnit>()
                    : _enemies.Where(e => e.Id != _foe?.Id && Gap(e.Coord) <= hereGap).ToList();

                HexCoord? best = null;
                double bestScore = -hereCost * 25.0;
                foreach (ReachableHex spot in _spots)
                {
                    if (!costs.TryGetValue(spot.Coord, out int cost)) continue;
                    int gap = Gap(spot.Coord);
                    double score = -cost * 25.0 - spot.Cost * .5;
                    int reach = Reach(spot.Coord);
                    if (!_order.Peaceful && gap <= reach && (_castle == null || _order.Kind == OrderKind.Capture && CanStorm(spot.Coord)))
                    {
                        // 노병과 정란은 되도록 멀리 떨어져 쏜다.
                        score += Shoots && gap > 1 ? 990 + 15 * gap : 1000;
                    }
                    else
                    {
                        // 견수는 길에서 만난 적과만 싸우고 일부러 찾아가지 않는다.
                        if (cost <= hereCost && !_nature.Stand && !Hauling && blockers.Any(b => Hex.Distance(spot.Coord, b.Coord) <= reach))
                            score += 450;
                        if (_nature.Trick && _view.Map[spot.Coord] == Terrain.Forest) score += 60;
                    }
                    // 노리는 성이 아니면 화살이 닿는 칸을 되도록 비켜 간다 (규칙서 RL-403).
                    IShooter covering = _view.CoveredBy(spot.Coord);
                    if (covering != null && covering.Id != _castle?.Id) score -= covering is KnownWork ? TowerPenalty : CoveredPenalty;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = spot.Coord;
                }
                return best;
            }
        }
    }
}
