using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>한 세력이 아는 장수의 정보</summary>
    public sealed class KnownOfficer
    {
        public string Id { get; }
        public string Name { get; }
        public string PortraitKey { get; }
        public OfficerStats Stats { get; }
        public Trait Trait { get; }
        /// <summary>아직 모르면 null (규칙서 RL-906)</summary>
        public Disposition Disposition { get; }

        internal KnownOfficer(Officer officer, bool knowsDisposition)
        {
            Id = officer.Id;
            Name = officer.Name;
            PortraitKey = officer.PortraitKey;
            Stats = officer.Stats;
            Trait = officer.Trait;
            Disposition = knowsDisposition ? officer.Disposition : null;
        }
    }

    public enum Duty
    {
        /// <summary>이번 턴에 직접 명령했다.</summary>
        Commanded,
        /// <summary>[진행]하면 목표대로 움직인다.</summary>
        Auto,
        Idle,
        Confused,
    }

    /// <summary>내 부대에만 있는 정보. 적 부대에는 이 자리가 비어 있다 (DC-35).</summary>
    public sealed class OwnUnit
    {
        public int RemainingMove { get; }
        public bool Moved { get; }
        public bool Acted { get; }
        public int Food { get; }
        /// <summary>남은 정신력 (규칙서 RL-218)</summary>
        public int Spirit { get; }
        /// <summary>보급로. 보급이 없는 싸움이면 null (규칙서 RL-461)</summary>
        public SupplyLine Line { get; }
        public Order Order { get; }
        public Duty Duty { get; }
        /// <summary>이번 턴에 아직 움직일 수 있는지</summary>
        public bool CanMove { get; }
        /// <summary>이대로 차례를 마치면 쉬는 것인지 (규칙서 RL-220)</summary>
        public bool Resting { get; }
        /// <summary>이번 이동을 취소할 수 있는지 (규칙서 RL-425, RL-426)</summary>
        public bool CanUndo { get; }
        /// <summary>나간 부장이 돌아올 때까지 남은 턴. 나간 부장이 없으면 null (규칙서 RL-426)</summary>
        public int? ScoutBack { get; }

        internal OwnUnit(UnitState unit, int turn)
        {
            RemainingMove = unit.RemainingMove;
            Moved = unit.MovedFrom.HasValue;
            Acted = unit.Acted;
            Food = unit.Food;
            Spirit = unit.Spirit;
            Line = unit.Line;
            Order = unit.Order;
            Duty = Acted || Moved ? Duty.Commanded
                : unit.Composure == Composure.Confused ? Duty.Confused
                : Order != null ? Duty.Auto : Duty.Idle;
            CanMove = !Moved && !Acted && !unit.Bound && unit.Composure != Composure.Confused;
            Resting = unit.Resting;
            CanUndo = Moved && !Acted && !unit.Settled;
            ScoutBack = unit.Scout?.Back - turn;
        }
    }

    public sealed class KnownUnit : ICombatant
    {
        public string Id { get; }
        public string FactionId { get; }
        /// <summary>지금 부대에 있는 장수. 주장이 맨 앞이다.</summary>
        public IReadOnlyList<KnownOfficer> Officers { get; }
        /// <summary>자리를 비운 부장. 상대도 빈자리는 알아보지만 까닭은 모른다 (규칙서 RL-426). 없으면 null</summary>
        public KnownOfficer Away { get; }
        public UnitProfile Profile { get; }
        public HexCoord Coord { get; }
        public int Troops { get; }
        public int MaxTroops { get; }
        public int Morale { get; }
        public Composure Composure { get; }
        public bool Focused { get; }
        public bool Bound { get; }
        public bool Opened { get; }
        public Supply Supply { get; }
        /// <summary>적 부대면 null</summary>
        public OwnUnit Own { get; }

        public KnownOfficer Commander => Officers[0];
        public string Name => Commander.Name + " 부대";

        internal KnownUnit(UnitState unit, string viewerId, ICollection<string> known, int turn)
        {
            bool own = unit.FactionId == viewerId;
            Id = unit.Id;
            FactionId = unit.FactionId;
            KnownOfficer Know(Officer o) => new KnownOfficer(o, own || known.Contains(o.Id));
            Officers = unit.Officers.Select(Know).ToList();
            Away = unit.Scout == null ? null : Know(unit.Scout.Officer);
            Profile = unit.Profile;
            Coord = unit.Coord;
            Troops = unit.Troops;
            MaxTroops = unit.MaxTroops;
            Morale = unit.Morale;
            Composure = unit.Composure;
            Focused = unit.Focused;
            Bound = unit.Bound;
            Opened = unit.Opened;
            Supply = unit.Supply;
            Own = own ? new OwnUnit(unit, turn) : null;
        }

        private KnownUnit(KnownUnit unit, HexCoord coord, int troops, int morale)
        {
            Id = unit.Id;
            FactionId = unit.FactionId;
            Officers = unit.Officers;
            Away = unit.Away;
            Profile = unit.Profile;
            Troops = troops;
            MaxTroops = unit.MaxTroops;
            Morale = morale;
            Composure = unit.Composure;
            Focused = unit.Focused;
            Bound = unit.Bound;
            Opened = unit.Opened;
            Supply = unit.Supply;
            Own = unit.Own;
            Coord = coord;
        }

        internal KnownUnit At(HexCoord coord, int lost, int tired) => new KnownUnit(this, coord, Troops - lost, Morale - tired);
        internal KnownUnit After(int loss) => new KnownUnit(this, Coord, Troops - loss, Morale);
    }

    public sealed class KnownCastle : ICastle
    {
        public string Id { get; }
        public string Name { get; }
        public bool IsPost { get; }
        public bool IsPort { get; }
        public string FactionId { get; }
        public HexCoord Coord { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int Troops { get; }
        public int Defense { get; }
        public int MaxDefense { get; }
        public bool Thick { get; }
        public (double East, double South)? Facing { get; }
        public int Towers { get; }
        public int Chains { get; }

        internal KnownCastle(ICastle castle)
        {
            Id = castle.Id;
            Name = castle.Name;
            IsPost = castle.IsPost;
            IsPort = castle.IsPort;
            FactionId = castle.FactionId;
            Coord = castle.Coord;
            Cells = castle.Cells;
            Troops = castle.Troops;
            Defense = castle.Defense;
            MaxDefense = castle.MaxDefense;
            Thick = castle.Thick;
            Facing = castle.Facing;
            Towers = castle.Towers;
            Chains = castle.Chains;
        }
    }

    /// <summary>
    /// 한 세력이 아는 전장을 찍어 둔 것. 화면, 미리보기, AI는 이것만 본다 (DC-27).
    /// </summary>
    public sealed class FactionView : IBattlefield
    {
        public string FactionId { get; }
        public Rules Rules { get; }
        /// <summary>내가 아는 지도. 모르는 산길은 산으로 보인다 (규칙서 RL-424).</summary>
        public HexMap Map { get; }
        /// <summary>아는 산길</summary>
        public IReadOnlyList<Trail> Trails { get; }
        /// <summary>이 둘레 어딘가에 산길이 있다는 소문이 도는 전장인지. 더 있는지는 모른다.</summary>
        public bool TrailRumor { get; }
        public IReadOnlyList<KnownUnit> Units { get; }
        public IReadOnlyList<KnownCastle> Castles { get; }
        public IReadOnlyList<KnownWork> Works { get; }
        public IReadOnlyList<Narrow> Narrows { get; }
        public Objective Objective { get; }
        public int Turn { get; }
        public string ActiveFactionId { get; }
        /// <summary>아직 끝나지 않았으면 null</summary>
        public string WinnerId { get; }

        HexMap IBattlefield.MapOf(string factionId) => Map;
        IReadOnlyList<ICombatant> IBattlefield.Units => Units;
        IReadOnlyList<ICastle> IBattlefield.Castles => Castles;
        IReadOnlyList<IWork> IBattlefield.Works => Works;

        internal FactionView(BattleState state, string factionId)
        {
            FactionId = factionId;
            Rules = state.Rules;
            Map = state.MapOf(factionId);
            Trails = state.TrailsOf(factionId);
            TrailRumor = state.Scenario.Trails.Count > 0;
            Units = state.Units.Select(u => new KnownUnit(u, factionId, state.KnownDispositions[factionId], state.Turn)).ToList();
            Castles = state.Castles.Select(c => new KnownCastle(c)).ToList();
            Works = state.Works.Select(w => new KnownWork(w)).ToList();
            Narrows = state.Narrows;
            Objective = state.Scenario.Objective;
            Turn = state.Turn;
            ActiveFactionId = state.ActiveFactionId;
            WinnerId = state.WinnerId;
        }

        private FactionView(FactionView view, IReadOnlyList<KnownUnit> units)
        {
            FactionId = view.FactionId;
            Rules = view.Rules;
            Map = view.Map;
            Trails = view.Trails;
            TrailRumor = view.TrailRumor;
            Castles = view.Castles;
            Works = view.Works;
            Narrows = view.Narrows;
            Objective = view.Objective;
            Turn = view.Turn;
            ActiveFactionId = view.ActiveFactionId;
            WinnerId = view.WinnerId;
            Units = units;
        }

        /// <summary>부대 하나가 그 칸으로 옮겨 갔다고 치고 본 전장. 산길로 가면 가면서 잃을 병사와 기력도 뺀다 (규칙서 RL-425).</summary>
        public FactionView WithUnitAt(string unitId, HexCoord coord)
        {
            KnownUnit unit = Unit(unitId);
            int trail = TrailSteps(unit, coord);
            KnownUnit there = unit.At(coord, Core.Trails.TroopsLost(Rules, unit.Troops, trail), Core.Trails.MoraleLost(Rules, unit.Morale, trail));
            return new FactionView(this, Units.Select(u => u.Id == unitId ? there : u).ToList());
        }

        public KnownUnit Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
        public KnownUnit UnitOn(HexCoord coord) => Units.FirstOrDefault(u => u.Coord == coord);
        public KnownCastle Castle(string id) => Castles.FirstOrDefault(c => c.Id == id);
        public KnownCastle CastleOn(HexCoord coord) => Castles.FirstOrDefault(c => c.Cells.Contains(coord));
        public KnownWork Work(string id) => Works.FirstOrDefault(w => w.Id == id);
        public KnownWork WorkOn(HexCoord coord) => Works.FirstOrDefault(w => w.Cells.Contains(coord));
        public bool IsOwn(KnownUnit unit) => unit.FactionId == FactionId;

        /// <summary>내 부대를 싸움터에서 물리면 일어날 일 (규칙서 RL-439)</summary>
        public RetreatForecast PreviewRetreat(KnownUnit unit) => Combat.Retreat(this, unit, unit.Own.Acted);

        /// <summary>이번 턴에 더 갈 수 있는 칸 (제자리는 빼고)</summary>
        public IEnumerable<ReachableHex> Reachable(KnownUnit unit) =>
            Movement.Reachable(unit.Coord, unit.Bound ? 0 : unit.Own?.RemainingMove ?? unit.Profile.MoveBudget, this.Query(unit)).Values
                .Where(r => r.CanEndHere && r.Coord != unit.Coord);

        /// <summary>이번 턴에 그 칸으로 가면서 들어설 산길의 칸 수. 갈 수 없으면 0 (규칙서 RL-425)</summary>
        public int TrailSteps(KnownUnit unit, HexCoord to)
        {
            // 산길은 한 턴에 다 지나지 못하므로, 떠나는 곳이나 닿는 곳이 산길일 때만 지난다.
            bool near = Map[unit.Coord] == Terrain.Trail || Map.TryGet(to, out Terrain goal) && goal == Terrain.Trail;
            HexPath path = !near || unit.Bound ? null : Movement.ReachablePath(unit.Coord, to, unit.Own?.RemainingMove ?? unit.Profile.MoveBudget, this.Query(unit));
            return path == null ? 0 : Core.Trails.Count(Map, path);
        }

        /// <summary>
        /// 이번 턴에 그 적을 칠 수 있는 자리 (규칙서 RL-115). 지금 닿으면 제자리, 닿을 수 없으면 null이다.
        /// 평균으로 주는 피해에서 받는 반격을 뺀 값이 큰 곳, 다른 적과 덜 맞닿는 곳, 가까운 곳 순으로 고른다.
        /// </summary>
        /// <param name="tactic">일반 공격이면 null</param>
        public HexCoord? SpotAgainst(KnownUnit unit, KnownUnit enemy, Tactic tactic = null)
        {
            // 배 위에서는 쓰지 못하는 전법이 있다 (규칙서 RL-413).
            bool Fit(HexCoord c) => tactic == null || Combat.HasFooting(this, unit, c);
            if (Combat.InRange(this, unit, enemy.Coord) && Fit(unit.Coord)) return unit.Coord;
            return Spots(unit, c => Hex.Distance(c, enemy.Coord) <= Combat.Reach(this, unit, c) && Fit(c), c =>
            {
                FactionView view = WithUnitAt(unit.Id, c);
                return Combat.Average(view.PreviewAttack(view.Unit(unit.Id), enemy, tactic), f => f.ExpectedDamage - f.ExpectedCounter);
            });
        }

        /// <summary>
        /// 이번 턴에 그 거점을 칠 수 있는 자리 (규칙서 RL-115). 배에서는 함락하지 못하므로 내려서 칠 수 있으면 내리고(RL-414),
        /// 멀리 쏘는 정란은 성의 화살이 닿지 않는 자리를 먼저 고른다 (RL-421).
        /// </summary>
        public HexCoord? SpotAgainst(KnownUnit unit, KnownCastle castle) => Combat.InRange(this, unit, castle) ? unit.Coord
            : Spots(unit, c => Battlefields.Distance(c, castle) <= Combat.Reach(this, unit, c), c => (this.Afloat(c) ? 0 : 2) + (Battlefields.Distance(c, castle) > Rules.Siege.ShotRange ? 1 : 0));

        /// <summary>이번 턴에 그 시설을 칠 수 있는 자리 (규칙서 RL-419)</summary>
        public HexCoord? SpotAgainst(KnownUnit unit, KnownWork work) => Core.Works.InReach(this, unit, unit.Coord, work) ? unit.Coord
            : Spots(unit, c => Core.Works.InReach(this, unit, c, work), c => 0);

        /// <summary>이번 턴에 그곳에 시설을 지을 수 있는 자리. 덜 다치는 땅을 먼저 고른다 (규칙서 RL-416).</summary>
        public HexCoord? SpotToBuild(KnownUnit unit, WorkKind kind, HexCoord at)
        {
            if (Core.Works.SiteError(this, unit, kind, at) != null) return null;
            return Core.Works.BuildError(this, unit, unit.Coord, kind, at) == null ? unit.Coord
                : Spots(unit, c => Core.Works.BuildError(this, unit, c, kind, at) == null, c => -Rules.Terrain[Map[c]]);
        }

        private HexCoord? Spots(KnownUnit unit, Func<HexCoord, bool> near, Func<HexCoord, double> gain)
        {
            if (!unit.Own.CanMove) return null;
            int Foes(HexCoord c) => Units.Count(u => !IsOwn(u) && Hex.Distance(u.Coord, c) <= 1) + (CoveredBy(c) != null ? 1 : 0);
            return Reachable(unit).Where(r => near(r.Coord)).OrderByDescending(r => gain(r.Coord)).ThenBy(r => Foes(r.Coord))
                .ThenBy(r => r.Cost).ThenBy(r => r.Coord.Q).ThenBy(r => r.Coord.R).Select(r => (HexCoord?)r.Coord).FirstOrDefault();
        }

        /// <summary>
        /// 상대가 할 수 있는 대응마다 하나씩, 혼란이면 하나의 결과를 보여 준다 (규칙서 RL-213).
        /// 맞는 쪽이 내 부대면 내가 고를 대응의 결과가 된다.
        /// </summary>
        /// <param name="tactic">일반 공격이면 null</param>
        public IReadOnlyList<AttackForecast> PreviewAttack(KnownUnit attacker, KnownUnit defender, Tactic tactic = null)
        {
            IReadOnlyList<Response> choices = Combat.Choices(this, attacker, defender);
            KnownOfficer leader = defender.Commander;
            IReadOnlyDictionary<Response, double> odds = leader.Disposition == null ? null
                : Combat.Likelihood(this, attacker, defender, leader.Disposition, leader.Stats.Intel);
            return choices.Cast<Response?>().DefaultIfEmpty(null).Select(r =>
            {
                AttackForecast forecast = Combat.Attack(this, attacker, defender, r, tactic);
                forecast.Likelihood = r.HasValue ? odds?[r.Value] : 1;
                return forecast;
            }).ToList();
        }

        /// <summary>그 결과가 공격자에게 얼마나 좋은지 어림한다. 부대 하나의 병력 전체를 1로 본다.</summary>
        private double Gain(KnownUnit attacker, KnownUnit defender, AttackForecast f) =>
            Math.Min(1, f.ExpectedDamage / defender.Troops) + (f.Kills ? f.HitChance * .5 : 0)
            - Math.Min(1, f.ExpectedCounter / attacker.Troops) - (f.CounterDamage >= attacker.Troops ? f.CounterChance * .5 : 0)
            + f.HitChance * (f.Effects * Rules.Tactic.AutoEffect + Ground(attacker, defender, f) * Rules.Tactic.AutoGround + f.Splash.Sum(s => (double)s.Damage / (s.Damage + s.Troops) + (s.Troops == 0 ? .5 : 0)));

        /// <summary>자리를 바꿔 얻는 것이 효과 몇 개 몫인지 (규칙서 RL-226). 적은 내 편 사이나 제 거점 밖에, 나는 적과 화살에서 먼 곳에 있을수록 좋다.</summary>
        private double Ground(KnownUnit unit, KnownUnit enemy, AttackForecast f)
        {
            if (f.Kills || !f.SelfTo.HasValue || f.Tactic.Push) return 0;
            HexCoord self = f.SelfTo.Value, foe = f.FoeTo ?? enemy.Coord;
            int Near(HexCoord at, bool mine) => Units.Count(u => u.Id != unit.Id && u.Id != enemy.Id && u.FactionId == unit.FactionId == mine && Hex.Distance(u.Coord, at) == 1);
            bool Home(HexCoord at) => Castles.Any(c => c.FactionId == enemy.FactionId && Battlefields.Distance(at, c) == 1);
            return .5 * (Near(foe, true) - Near(enemy.Coord, true) + Near(unit.Coord, false) - Near(self, false))
                + (Home(enemy.Coord) ? 1 : 0) - (Home(foe) ? 1 : 0) + (CoveredBy(unit.Coord) == null ? 0 : 1) - (CoveredBy(self) == null ? 0 : 1);
        }

        /// <summary>맡긴 부대와 AI가 그 적에게 쓸 전법. 기력을 아끼는 편이 나으면 null이고, 그러면 일반 공격을 한다 (규칙서 RL-221).</summary>
        /// <param name="stay">전법으로 옮겨 가도 되는 칸. 정하지 않으면 어디든 된다.</param>
        internal Tactic ChooseTactic(KnownUnit unit, KnownUnit enemy, Func<HexCoord, bool> stay = null)
        {
            bool Leaves(Tactic tactic) => stay != null && PreviewAttack(unit, enemy, tactic).Any(f => f.SelfTo.HasValue && !stay(f.SelfTo.Value));
            double Value(Tactic tactic) => Combat.Average(PreviewAttack(unit, enemy, tactic), f => Gain(unit, enemy, f))
                - (tactic == null ? 0 : Combat.TacticCost(unit, tactic) * Rules.Tactic.AutoPrice);
            return unit.Profile.Tactics.Where(t => Combat.TacticError(this, unit, t) == null && !Leaves(t)).Prepend(null).OrderByDescending(Value).First();
        }

        public ConfuseForecast PreviewConfuse(KnownUnit caster, KnownUnit target) => Combat.Confuse(this, caster, target);

        public SiegeForecast PreviewSiege(KnownUnit attacker, KnownCastle castle) => Combat.Siege(this, attacker, castle);

        /// <summary>그 칸에 서면 화살이 닿는 적 거점이나 화살탑. 없으면 null (규칙서 RL-403, RL-417)</summary>
        public IShooter CoveredBy(HexCoord coord) =>
            this.Shooters().FirstOrDefault(s => s.FactionId != FactionId && Combat.Covers(Rules, s, coord));

        /// <summary>적의 시설을 부수며 갈 때, 모든 칸과 목표 사이에 남은 비용 (DC-51)</summary>
        /// <param name="force">거짓이면 시설을 부수지 않고 돌아간다.</param>
        internal Dictionary<HexCoord, int> Ways(KnownUnit unit, IReadOnlyCollection<HexCoord> goals, bool outward = false, bool force = true)
        {
            ISet<HexCoord> blocked = this.Query(unit).BlockedCities;
            var tolls = new Dictionary<HexCoord, int>();
            foreach (KnownWork work in Works.Where(w => force && w.FactionId != unit.FactionId))
            {
                double turns = Math.Ceiling((double)work.Defense / Core.Works.Raze(this, unit, work));
                foreach (HexCoord cell in work.Cells)
                {
                    blocked.Remove(cell);
                    tolls[cell] = Rules.Round(turns * unit.Profile.MoveBudget * Rules.Works.AutoDelay);
                }
            }
            return Movement.TravelCostField(Map, goals, unit.Profile.Move, blocked, outward, tolls);
        }

        /// <summary>
        /// 자동 부대가 계획대로 움직인 뒤 거점과 화살탑마다 쏠 부대. 싸움으로 바뀌는 것까지는 내다보지 않는다 (규칙서 RL-403).
        /// 여럿이 쏘면 앞사람이 쏜 뒤의 병력으로 다음 표적을 고른다.
        /// </summary>
        public IReadOnlyList<ShotForecast> ExpectShots(IReadOnlyList<AutoStep> plan)
        {
            FactionView view = plan.Where(s => s.MoveTo.HasValue).Aggregate(this, (v, s) => v.WithUnitAt(s.UnitId, s.MoveTo.Value));
            var shots = new List<ShotForecast>();
            foreach (IShooter shooter in this.Shooters())
            {
                ShotForecast shot = Combat.Shoot(view, shooter);
                if (shot == null) continue;
                shots.Add(shot);
                view = new FactionView(view, view.Units.Select(u => u.Id == shot.TargetId ? u.After(shot.Damage) : u).Where(u => u.Troops > 0).ToList());
            }
            return shots;
        }

        /// <summary>지도에서 누른 칸을 목표로 바꾼다: 적 부대는 섬멸, 적 거점은 공략, 아군 거점은 입성, 빈 칸은 이동.</summary>
        public Order OrderFor(HexCoord coord)
        {
            KnownUnit unit = UnitOn(coord);
            if (unit != null && !IsOwn(unit)) return Order.Destroy(unit.Id);
            KnownCastle castle = CastleOn(coord);
            if (castle == null) return Order.March(coord);
            return castle.FactionId == FactionId ? Order.Enter(castle.Id) : Order.Capture(castle.Id);
        }

        public string Describe(Order order)
        {
            switch (order.Kind)
            {
                case OrderKind.Capture: return Korean.Toward(Castle(order.TargetId).Title()) + " 진격";
                case OrderKind.Enter: return Korean.Toward(Castle(order.TargetId).Title()) + " 귀환";
                case OrderKind.Guard: return Castle(order.TargetId).Title() + " 지키기";
                case OrderKind.Destroy: return (Unit(order.TargetId)?.Name ?? "사라진 부대") + " 추격";
                default: return "지정한 칸으로 행군";
            }
        }

        /// <summary>지금 [진행]하면 자동 부대가 차례로 무엇을 할지 (규칙서 RL-112). 싸움의 결과까지는 내다보지 않는다.</summary>
        public IReadOnlyList<AutoStep> PlanAuto()
        {
            var steps = new List<AutoStep>();
            FactionView view = this;
            foreach (string id in Units.Where(u => u.Own?.Duty == Duty.Auto).Select(u => u.Id))
            {
                AutoStep step = AutoPilot.Decide(view, view.Unit(id));
                steps.Add(step);
                if (step.MoveTo.HasValue) view = view.WithUnitAt(id, step.MoveTo.Value);
            }
            return steps;
        }
    }
}
