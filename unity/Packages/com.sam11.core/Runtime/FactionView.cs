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
        /// <summary>직접 정한 태세. null이면 기질을 따른다.</summary>
        public Stance? Stance { get; }
        public Order Order { get; }
        /// <summary>적과 맞붙어 기질을 들켰는지</summary>
        public bool Exposed { get; }
        public Duty Duty { get; }

        internal OwnUnit(UnitState unit)
        {
            RemainingMove = unit.RemainingMove;
            Moved = unit.MovedFrom.HasValue;
            Acted = unit.Acted;
            Food = unit.Food;
            Stance = unit.Stance;
            Order = unit.Order;
            Exposed = unit.Exposed;
            Duty = Acted || Moved ? Duty.Commanded
                : unit.Composure == Composure.Confused ? Duty.Confused
                : Order != null ? Duty.Auto : Duty.Idle;
        }
    }

    public sealed class KnownUnit : ICombatant
    {
        public string Id { get; }
        public string FactionId { get; }
        public IReadOnlyList<KnownOfficer> Officers { get; }
        public UnitProfile Profile { get; }
        public HexCoord Coord { get; }
        public int Troops { get; }
        public int MaxTroops { get; }
        public int Morale { get; }
        public Composure Composure { get; }
        public bool YieldSpent { get; }
        /// <summary>적 부대면 null</summary>
        public OwnUnit Own { get; }

        public KnownOfficer Commander => Officers[0];
        public string Name => Commander.Name + " 부대";

        internal KnownUnit(UnitState unit, string viewerId, ICollection<string> known)
        {
            bool own = unit.FactionId == viewerId;
            Id = unit.Id;
            FactionId = unit.FactionId;
            Officers = unit.Officers.Select(o => new KnownOfficer(o, own || known.Contains(o.Id))).ToList();
            Profile = unit.Profile;
            Coord = unit.Coord;
            Troops = unit.Troops;
            MaxTroops = unit.MaxTroops;
            Morale = unit.Morale;
            Composure = unit.Composure;
            YieldSpent = unit.YieldSpent;
            Own = own ? new OwnUnit(unit) : null;
        }

        private KnownUnit(KnownUnit unit, HexCoord coord)
        {
            Id = unit.Id;
            FactionId = unit.FactionId;
            Officers = unit.Officers;
            Profile = unit.Profile;
            Troops = unit.Troops;
            MaxTroops = unit.MaxTroops;
            Morale = unit.Morale;
            Composure = unit.Composure;
            YieldSpent = unit.YieldSpent;
            Own = unit.Own;
            Coord = coord;
        }

        internal KnownUnit At(HexCoord coord) => new KnownUnit(this, coord);
    }

    public sealed class KnownCastle : ICastle
    {
        public string Id { get; }
        public string Name { get; }
        public string FactionId { get; }
        public HexCoord Coord { get; }
        public IReadOnlyList<HexCoord> Cells { get; }
        public int Troops { get; }
        public int Defense { get; }
        public int MaxDefense { get; }

        internal KnownCastle(ICastle castle)
        {
            Id = castle.Id;
            Name = castle.Name;
            FactionId = castle.FactionId;
            Coord = castle.Coord;
            Cells = castle.Cells;
            Troops = castle.Troops;
            Defense = castle.Defense;
            MaxDefense = castle.MaxDefense;
        }
    }

    /// <summary>
    /// 한 세력이 아는 전장을 찍어 둔 것. 화면, 미리보기, AI는 이것만 본다 (DC-27).
    /// </summary>
    public sealed class FactionView : IBattlefield
    {
        public string FactionId { get; }
        public Rules Rules { get; }
        public HexMap Map { get; }
        public IReadOnlyList<KnownUnit> Units { get; }
        public IReadOnlyList<KnownCastle> Castles { get; }
        public Objective Objective { get; }
        public int Turn { get; }
        public string ActiveFactionId { get; }
        /// <summary>아직 끝나지 않았으면 null</summary>
        public string WinnerId { get; }

        IReadOnlyList<ICombatant> IBattlefield.Units => Units;
        IReadOnlyList<ICastle> IBattlefield.Castles => Castles;

        internal FactionView(BattleState state, string factionId)
        {
            FactionId = factionId;
            Rules = state.Rules;
            Map = state.Map;
            Units = state.Units.Select(u => new KnownUnit(u, factionId, state.KnownDispositions[factionId])).ToList();
            Castles = state.Castles.Select(c => new KnownCastle(c)).ToList();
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
            Castles = view.Castles;
            Objective = view.Objective;
            Turn = view.Turn;
            ActiveFactionId = view.ActiveFactionId;
            WinnerId = view.WinnerId;
            Units = units;
        }

        /// <summary>부대 하나가 그 칸으로 옮겨 갔다고 치고 본 전장</summary>
        internal FactionView WithUnitAt(string unitId, HexCoord coord) =>
            new FactionView(this, Units.Select(u => u.Id == unitId ? u.At(coord) : u).ToList());

        public KnownUnit Unit(string id) => Units.FirstOrDefault(u => u.Id == id);
        public KnownUnit UnitOn(HexCoord coord) => Units.FirstOrDefault(u => u.Coord == coord);
        public KnownCastle Castle(string id) => Castles.FirstOrDefault(c => c.Id == id);
        public KnownCastle CastleOn(HexCoord coord) => Castles.FirstOrDefault(c => c.Cells.Contains(coord));
        public bool IsOwn(KnownUnit unit) => unit.FactionId == FactionId;

        /// <summary>이번 턴에 더 갈 수 있는 칸 (제자리는 빼고)</summary>
        public IEnumerable<ReachableHex> Reachable(KnownUnit unit) =>
            Movement.Reachable(unit.Coord, unit.Own?.RemainingMove ?? unit.Profile.MoveBudget, this.Query(unit)).Values
                .Where(r => r.CanEndHere && r.Coord != unit.Coord);

        /// <summary>상대가 취할 수 있는 태세. 기질을 알면 하나, 모르면 셋, 혼란이면 없음(null) 하나다 (규칙서 RL-213).</summary>
        private static IEnumerable<Stance?> Stances(KnownUnit attacker, KnownUnit defender)
        {
            if (defender.Composure == Composure.Confused) return new Stance?[] { null };
            if (defender.Commander.Disposition == null) return new Stance?[] { Stance.Counter, Stance.Hold, Stance.Yield };
            return new Stance?[] { Combat.DefaultStance(defender.Commander.Disposition, attacker, defender) };
        }

        public IReadOnlyList<AttackForecast> PreviewAttack(KnownUnit attacker, KnownUnit defender) =>
            Stances(attacker, defender).Select(s => Combat.Attack(this, attacker, defender, s)).ToList();

        public IReadOnlyList<ConfuseForecast> PreviewConfuse(KnownUnit caster, KnownUnit target) =>
            Stances(caster, target).Select(s => Combat.Confuse(this, caster, target, s)).ToList();

        public SiegeForecast PreviewSiege(KnownUnit attacker, KnownCastle castle) => Combat.Siege(this, attacker, castle);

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
                case OrderKind.Capture: return Castle(order.TargetId)?.Name + " 공략";
                case OrderKind.Enter: return Castle(order.TargetId)?.Name + " 입성";
                case OrderKind.Destroy: return (Unit(order.TargetId)?.Name ?? "사라진 부대") + " 섬멸";
                default: return "지정한 칸으로 이동";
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
