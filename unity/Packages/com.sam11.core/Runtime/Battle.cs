using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>
    /// 전장 하나. 명령을 받아 실제 상태를 바꾸고 일어난 일을 사건으로 돌려준다.
    /// 밖에서는 ViewFor로 얻은 세력의 시야만 볼 수 있다 (DC-35).
    /// </summary>
    public sealed class Battle
    {
        private readonly BattleState _state;
        private readonly Rng _random, _aiRandom;
        private List<BattleEvent> _events = new List<BattleEvent>();

        /// <summary>같은 시드와 명령이면 늘 같은 결과가 나온다.</summary>
        public Battle(GameData data, uint seed)
        {
            _state = new BattleState(data);
            _random = Rng.FromSeed(seed);
            _aiRandom = Rng.FromSeed(seed ^ 0x5bd1e995);
        }

        public string ActiveFactionId => _state.ActiveFactionId;
        public int Turn => _state.Turn;
        /// <summary>아직 끝나지 않았으면 null</summary>
        public string WinnerId => _state.WinnerId;

        public FactionView ViewFor(string factionId) => new FactionView(_state, factionId);

        // ── 명령 ────────────────────────────────────────────────

        public Outcome Move(string unitId, HexCoord to) => Run(unitId, unit => MoveTo(unit, to));

        /// <summary>행동하기 전이면 이동을 되돌린다 (규칙서 RL-104).</summary>
        public Outcome UndoMove(string unitId) => Run(unitId, unit =>
        {
            if (!unit.MovedFrom.HasValue || unit.Acted) return "취소할 이동이 없습니다.";
            unit.Coord = unit.MovedFrom.Value;
            unit.MovedFrom = null;
            unit.RemainingMove = unit.Profile.MoveBudget;
            return null;
        });

        public Outcome Act(string unitId, UnitAction action) => Run(unitId, unit => Perform(unit, action));

        /// <param name="stance">null이면 기질에 맡긴다.</param>
        public Outcome SetStance(string unitId, Stance? stance) => Run(unitId, unit =>
        {
            unit.Stance = stance;
            return null;
        });

        /// <param name="order">null이면 목표를 지운다.</param>
        public Outcome SetOrder(string unitId, Order order) => Run(unitId, unit =>
        {
            string error = order == null ? null : OrderError(unit, order);
            if (error == null) unit.Order = order;
            return error;
        });

        /// <summary>직접 명령하지 않은 부대를 목표대로 움직이고 다음 세력에게 차례를 넘긴다 (규칙서 RL-107).</summary>
        public Outcome EndTurn()
        {
            string viewer = ActiveFactionId;
            if (WinnerId != null) return new Outcome("이미 끝난 전투입니다.", Array.Empty<BattleEvent>());
            FinishTurn();
            return Take(viewer, null);
        }

        /// <summary>지금 차례인 세력을 AI가 움직인다. 결과는 viewer 세력이 아는 사건만 돌려준다.</summary>
        public Outcome RunAi(string viewerId)
        {
            if (WinnerId != null) return new Outcome("이미 끝난 전투입니다.", Array.Empty<BattleEvent>());
            string factionId = ActiveFactionId;
            foreach (string id in _state.Units.Where(u => u.FactionId == factionId).Select(u => u.Id).ToList())
            {
                // 앞 부대가 싸운 결과를 보고 부대마다 새로 정한다.
                FactionView view = ViewFor(factionId);
                KnownUnit known = view.Unit(id);
                if (WinnerId != null || known == null || known.Own.Duty == Duty.Confused) continue;
                UnitState unit = _state.Unit(id);
                unit.Stance = Strategist.ChooseStance(view, known, _aiRandom);
                unit.Order = Strategist.ChooseOrder(view, known);
                if (unit.Order != null) RunAuto(unit, null);
            }
            FinishTurn();
            return Take(viewerId, null);
        }

        private Outcome Run(string unitId, Func<UnitState, string> command)
        {
            string viewer = ActiveFactionId;
            UnitState unit = _state.Unit(unitId);
            string error = WinnerId != null ? "이미 끝난 전투입니다."
                : unit == null || unit.FactionId != viewer ? "지금 차례인 세력의 부대가 아닙니다."
                : command(unit);
            return Take(viewer, error);
        }

        private Outcome Take(string viewerId, string error)
        {
            var seen = _events.Where(e => e.Audience == null || e.Audience == viewerId).ToList();
            _events = new List<BattleEvent>();
            return new Outcome(error, seen);
        }

        private void Emit(BattleEvent e, string text = null, string audience = null)
        {
            e.Text = text;
            e.Audience = audience;
            _events.Add(e);
        }

        private void Tell(string factionId, string text) => Emit(new Told(), text, factionId);

        // ── 이동과 행동 ─────────────────────────────────────────

        private static string BusyError(UnitState unit) =>
            unit.Composure == Composure.Confused ? "혼란에 빠져 명령을 듣지 못합니다."
            : unit.Acted ? "이번 턴에 이미 행동했습니다." : null;

        private string MoveTo(UnitState unit, HexCoord to)
        {
            string error = BusyError(unit) ?? (unit.MovedFrom.HasValue ? "이번 턴에 이미 이동했습니다." : null);
            if (error != null) return error;
            HexPath path = Movement.ReachablePath(unit.Coord, to, unit.RemainingMove, _state.Query(unit));
            if (path == null || path.Steps.Count < 2) return "이번 턴에 갈 수 없는 칸입니다.";
            unit.MovedFrom = unit.Coord;
            unit.RemainingMove -= path.Cost;
            unit.Coord = to;
            Emit(new UnitMoved { UnitId = unit.Id, Path = path.Steps });
            return null;
        }

        private string Perform(UnitState unit, UnitAction action)
        {
            string error = BusyError(unit);
            if (error != null) return error;
            switch (action.Kind)
            {
                case ActionKind.Attack: return Attack(unit, Enemy(unit, action.TargetId));
                case ActionKind.Confuse: return Confuse(unit, Enemy(unit, action.TargetId));
                case ActionKind.Siege: return Siege(unit, _state.Castle(action.TargetId));
                case ActionKind.Enter: return Enter(unit, _state.Castle(action.TargetId));
                default:
                    unit.Acted = true;
                    return null;
            }
        }

        private UnitState Enemy(UnitState unit, string id)
        {
            UnitState target = _state.Unit(id);
            return target == null || target.FactionId == unit.FactionId ? null : target;
        }

        private string Attack(UnitState attacker, UnitState defender)
        {
            if (defender == null) return "공격할 적 부대가 없습니다.";
            if (!Combat.InRange(attacker, defender.Coord)) return "공격이 닿지 않는 거리입니다.";

            Stance? stance = defender.Composure == Composure.Confused ? (Stance?)null
                : defender.Stance ?? Combat.DefaultStance(defender.Commander.Disposition, attacker, defender);
            AttackForecast result = Combat.Attack(_state, attacker, defender, stance);
            attacker.Acted = true;
            Clash(attacker, defender);

            bool crit = _random.Chance(result.CritChance);
            int damage = Math.Min(defender.Troops, crit ? result.CritDamage : result.Damage);
            bool confused = result.ConfuseChance > 0 && _random.Chance(result.ConfuseChance);
            defender.Troops -= damage;
            AttackRules rules = _state.Rules.Attack;
            ShiftMorale(defender, -Rules.Round((crit ? rules.CritMoraleLoss : rules.MoraleLoss) * TraitRules.MoraleLoss(defender)));

            var e = new UnitAttacked
            {
                AttackerId = attacker.Id, DefenderId = defender.Id, Damage = damage, Crit = crit, Effect = result.Effect,
            };
            if (defender.Troops > 0)
            {
                ShiftMorale(defender, MoraleEvent.EndureHit);
                if (result.YieldTo.HasValue)
                {
                    defender.Coord = result.YieldTo.Value;
                    defender.YieldSpent = true;
                    e.YieldedTo = result.YieldTo;
                }
                if (!confused && result.CounterDamage > 0)
                {
                    e.CounterDamage = Math.Min(attacker.Troops, result.CounterDamage);
                    attacker.Troops -= e.CounterDamage;
                }
            }
            e.AttackerTroops = attacker.Troops;
            e.DefenderTroops = defender.Troops;
            string counter = e.CounterDamage > 0 ? $", 반격 {e.CounterDamage:N0}" : "";
            Emit(e, $"{Korean.Subject(attacker.Name)} {Korean.Object(defender.Name)} 공격해{(crit ? " 회심으로" : "")} 피해 {damage:N0}{counter}. {StanceText(result.Effect)}");

            if (defender.Troops <= 0) Rout(defender, attacker);
            else if (confused) Bewilder(defender);
            if (attacker.Troops <= 0) Rout(attacker, defender);
            return null;
        }

        private static string StanceText(StanceEffect effect)
        {
            switch (effect)
            {
                case StanceEffect.Counter: return "(맞받아침)";
                case StanceEffect.Hold: return "(굳게 지킴)";
                case StanceEffect.Yield: return "(한 칸 흘려 물러남)";
                case StanceEffect.YieldBlocked: return "(물러나지 못함)";
                default: return "(혼란으로 대응 못 함)";
            }
        }

        /// <summary>맞붙은 두 주장은 서로의 기질을 알게 된다 (규칙서 RL-906).</summary>
        private void Clash(UnitState a, UnitState b)
        {
            a.Exposed = b.Exposed = true;
            Learn(a.FactionId, b);
            Learn(b.FactionId, a);
        }

        private void Learn(string factionId, UnitState enemy)
        {
            Officer officer = enemy.Commander;
            if (_state.KnownDispositions[factionId].Add(officer.Id))
                Tell(factionId, $"{officer.Name}의 기질을 알아냈습니다: {officer.Disposition.Name}({officer.Disposition.Hanja})");
        }

        private string Confuse(UnitState caster, UnitState target)
        {
            if (target == null) return "계략을 쓸 적 부대가 없습니다.";
            string error = Combat.ConfuseError(_state, caster, target);
            if (error != null) return error;

            Stance stance = target.Stance ?? Combat.DefaultStance(target.Commander.Disposition, caster, target);
            ConfuseForecast forecast = Combat.Confuse(_state, caster, target, stance);
            caster.Acted = true;
            Clash(caster, target);
            ShiftMorale(caster, -forecast.MoraleCost);
            bool worked = _random.Chance(forecast.Chance);
            Emit(new ConfusionTried { CasterId = caster.Id, TargetId = target.Id, Worked = worked },
                worked ? $"{caster.Name}의 계략이 통했습니다." : $"{Korean.Subject(target.Name)} {caster.Name}의 계략에 속지 않았습니다.");
            if (!worked) return null;

            ShiftMorale(caster, MoraleEvent.TacticHit);
            Bewilder(target);
            if (!TraitRules.Spreads(caster.Profile)) return null;
            UnitState next = _state.Units.FirstOrDefault(u => u.FactionId == target.FactionId && u.Composure == Composure.Steady
                && Hex.Distance(u.Coord, target.Coord) == 1 && !TraitRules.ImmuneToConfusion(u.Profile));
            if (next != null) Bewilder(next);
            return null;
        }

        private void Bewilder(UnitState unit)
        {
            unit.Composure = Composure.Confused;
            Emit(new UnitConfused { UnitId = unit.Id }, $"{Korean.Subject(unit.Name)} 혼란에 빠졌습니다.");
        }

        private string Siege(UnitState unit, CastleState castle)
        {
            if (castle == null || castle.FactionId == unit.FactionId) return "공격할 거점이 없습니다.";
            if (!Combat.InRange(unit, castle)) return "성벽에 닿지 않는 거리입니다.";
            SiegeForecast result = Combat.Siege(_state, unit, castle);
            unit.Acted = true;
            var e = new CastleAttacked
            {
                AttackerId = unit.Id, CastleId = castle.Id,
                WallDamage = Math.Min(castle.Defense, result.WallDamage),
                TroopsDamage = Math.Min(castle.Troops, result.TroopsDamage),
                CounterDamage = Math.Min(unit.Troops, result.CounterDamage),
            };
            castle.Defense -= e.WallDamage;
            castle.Troops -= e.TroopsDamage;
            unit.Troops -= e.CounterDamage;
            e.Defense = castle.Defense;
            e.Garrison = castle.Troops;
            e.AttackerTroops = unit.Troops;
            string counter = e.CounterDamage > 0 ? $" 성에서 쏜 화살에 {e.CounterDamage:N0}명을 잃었습니다." : "";
            Emit(e, $"{Korean.Subject(unit.Name)} {castle.Name}의 성벽을 {e.WallDamage:N0} 허물고 수비병 {e.TroopsDamage:N0}명을 쓰러뜨렸습니다.{counter}");
            if (result.Falls) Capture(castle, unit.FactionId);
            else if (unit.Troops <= 0) Rout(unit, null);
            return null;
        }

        private void Capture(CastleState castle, string factionId)
        {
            castle.FactionId = factionId;
            castle.Defense = Rules.Round(castle.MaxDefense * _state.Rules.Siege.CapturedDefense);
            Emit(new CastleFell { CastleId = castle.Id, FactionId = factionId },
                $"{Korean.Subject(_state.FactionName(factionId))} {Korean.Object(castle.Name)} 함락했습니다!");
            Objective goal = _state.Scenario.Objective;
            if (goal != null && goal.CityId == castle.Id && goal.AttackerId == factionId)
                End(factionId, $"{Korean.Subject(_state.FactionName(factionId))} {Korean.Object(castle.Name)} 차지했습니다.");
        }

        private string Enter(UnitState unit, CastleState castle)
        {
            if (castle == null || castle.FactionId != unit.FactionId) return "아군 거점에만 들어갈 수 있습니다.";
            if (Battlefields.Distance(unit.Coord, castle) > 1) return "거점 바로 옆에서만 들어갈 수 있습니다.";
            castle.Troops += unit.Troops;
            _state.Units.Remove(unit);
            Emit(new UnitEntered { UnitId = unit.Id, CastleId = castle.Id },
                $"{Korean.Subject(unit.Name)} 병사 {unit.Troops:N0}명과 함께 {castle.Name}에 들어갔습니다.");
            return null;
        }

        /// <param name="victor">무너뜨린 부대. 거점의 반격이나 굶주림으로 무너졌으면 null</param>
        private void Rout(UnitState unit, UnitState victor)
        {
            _state.Units.Remove(unit);
            Emit(new UnitRouted { UnitId = unit.Id }, $"{Korean.Subject(unit.Name)} 무너졌습니다!");
            if (victor != null && victor.Troops > 0) Stir(victor, MoraleEvent.DefeatEnemy, "적을 무너뜨려");
            foreach (UnitState ally in _state.Units.Where(u => u.FactionId == unit.FactionId
                         && Hex.Distance(u.Coord, unit.Coord) <= _state.Rules.Judge.FallenRadius))
                Stir(ally, MoraleEvent.AllyFallen, "가까운 아군이 무너져");

            Objective goal = _state.Scenario.Objective;
            if (goal != null && _state.Units.All(u => u.FactionId != goal.AttackerId))
                End(_state.Castle(goal.CityId).FactionId, $"{Korean.Subject(_state.FactionName(goal.AttackerId))} 부대를 모두 잃었습니다.");
        }

        private void Stir(UnitState unit, MoraleEvent cause, string because)
        {
            int change = ShiftMorale(unit, cause);
            if (change != 0)
                Tell(unit.FactionId, $"{because} {unit.Name}({unit.Commander.Disposition.Name})의 기력이 {Math.Abs(change)} {(change > 0 ? "올랐습니다" : "떨어졌습니다")}.");
        }

        private static int ShiftMorale(UnitState unit, MoraleEvent cause) =>
            ShiftMorale(unit, unit.Commander.Disposition.Morale[cause]);

        private static int ShiftMorale(UnitState unit, int change)
        {
            int before = unit.Morale;
            unit.Morale = Math.Max(0, Math.Min(100, before + change));
            return unit.Morale - before;
        }

        private void End(string winnerId, string why)
        {
            if (_state.WinnerId != null) return;
            _state.WinnerId = winnerId;
            Emit(new BattleEnded { WinnerId = winnerId }, $"{why} {_state.FactionName(winnerId)}의 승리입니다.");
        }

        // ── 목표와 차례 ─────────────────────────────────────────

        private string OrderError(UnitState unit, Order order)
        {
            switch (order.Kind)
            {
                case OrderKind.Capture:
                    CastleState target = _state.Castle(order.TargetId);
                    return target == null || target.FactionId == unit.FactionId ? "공략할 적 거점이 아닙니다." : null;
                case OrderKind.Enter:
                    return _state.Castle(order.TargetId)?.FactionId != unit.FactionId ? "들어갈 아군 거점이 아닙니다." : null;
                case OrderKind.Destroy:
                    return Enemy(unit, order.TargetId) == null ? "섬멸할 적 부대가 아닙니다." : null;
                default:
                    return !_state.Map.TryGet(order.Coord, out Terrain terrain)
                           || Movement.TerrainCost(terrain, unit.Profile.Move) == Movement.Impassable
                           || _state.CastleAt(order.Coord) != null
                        ? "부대가 설 수 없는 칸입니다." : null;
            }
        }

        private void FinishTurn()
        {
            string factionId = ActiveFactionId;
            RunAutoUnits(factionId);
            if (WinnerId != null) return;

            foreach (UnitState unit in _state.Units.Where(u => u.FactionId == factionId))
                unit.Composure = unit.Composure == Composure.Confused ? Composure.Alert : Composure.Steady;

            _state.Active = (_state.Active + 1) % _state.Scenario.Factions.Count;
            if (_state.Active == 0)
            {
                _state.Turn++;
                Objective goal = _state.Scenario.Objective;
                if (goal != null && _state.Turn > goal.LastTurn)
                {
                    CastleState castle = _state.Castle(goal.CityId);
                    End(castle.FactionId, $"{goal.LastTurn}턴 동안 {Korean.Object(castle.Name)} 지켰습니다.");
                    return;
                }
            }
            BeginTurn();
        }

        private void RunAutoUnits(string factionId)
        {
            Dictionary<string, AutoStep> expected = ViewFor(factionId).PlanAuto().ToDictionary(s => s.UnitId);
            foreach (string id in expected.Keys.ToList())
            {
                // 앞 부대의 싸움으로 무너졌을 수 있다.
                UnitState unit = _state.Unit(id);
                if (WinnerId == null && unit != null) RunAuto(unit, expected[id]);
            }
        }

        /// <param name="expected">미리 보여 준 움직임. 달라지면 기록에 알린다 (규칙서 RL-112).</param>
        private void RunAuto(UnitState unit, AutoStep expected)
        {
            FactionView view = ViewFor(unit.FactionId);
            AutoStep step = AutoPilot.Decide(view, view.Unit(unit.Id));
            if (expected != null && (step.MoveTo != expected.MoveTo || !step.Action.Equals(expected.Action)) && !step.OrderDone)
                Tell(unit.FactionId, $"앞선 싸움으로 상황이 바뀌어 {unit.Name}의 움직임이 예상과 달라졌습니다: {step.Reason}.");
            if (step.OrderDone)
            {
                Tell(unit.FactionId, $"{Korean.Topic(unit.Name)} 맡은 일을 끝냈습니다: {step.Reason}.");
                unit.Order = null;
            }
            if (step.Studied.Count > 0)
            {
                Tell(unit.FactionId, $"{Korean.Subject(unit.Name)} 멈춰 적을 살폈습니다.");
                foreach (string enemyId in step.Studied) Learn(unit.FactionId, _state.Unit(enemyId));
            }
            string error = (step.MoveTo.HasValue ? MoveTo(unit, step.MoveTo.Value) : null) ?? Perform(unit, step.Action);
            if (error != null) throw new InvalidOperationException($"{unit.Name}의 자동 판단을 실행하지 못했다: {error}");
        }

        private void BeginTurn()
        {
            string factionId = ActiveFactionId;
            TurnRules rules = _state.Rules.Turn;
            Emit(new TurnBegan { FactionId = factionId, Turn = _state.Turn });
            foreach (CastleState castle in _state.Castles.Where(c => c.FactionId == factionId))
                castle.Defense = Math.Min(castle.MaxDefense, castle.Defense + (int)rules.CastleRepair);

            List<UnitState> units = _state.Units.Where(u => u.FactionId == factionId).ToList();
            foreach (UnitState unit in units)
            {
                ShiftMorale(unit, TraitRules.OwnMoraleRegen(unit.Profile));
                foreach (UnitState ally in units)
                    ShiftMorale(ally, TraitRules.AuraMoraleRegen(unit.Profile, Hex.Distance(unit.Coord, ally.Coord)));
            }
            foreach (UnitState unit in units)
            {
                unit.Acted = unit.YieldSpent = false;
                unit.MovedFrom = null;
                unit.RemainingMove = unit.Profile.MoveBudget;
                int need = Math.Max((int)rules.MinFood,
                    Rules.Round(unit.Troops / rules.TroopsPerFood * TraitRules.FoodNeed(unit.Profile)));
                if (unit.Food >= need)
                {
                    unit.Food -= need;
                    continue;
                }
                unit.Food = 0;
                int loss = Math.Min(unit.Troops, Math.Max((int)rules.MinStarveLoss, Rules.Round(unit.Troops * rules.StarveLoss)));
                unit.Troops -= loss;
                ShiftMorale(unit, -(int)rules.StarveMorale);
                Emit(new UnitStarved { UnitId = unit.Id, Loss = loss, Troops = unit.Troops },
                    $"병량이 떨어져 {unit.Name}에서 {loss:N0}명이 달아났습니다.");
                if (unit.Troops <= 0) Rout(unit, null);
            }
        }
    }
}
