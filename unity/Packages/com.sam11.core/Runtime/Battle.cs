using System;
using System.Collections.Generic;
using System.Linq;

namespace Sam11.Core
{
    /// <summary>사람이 지휘하는 세력이 공격받았을 때 대응을 고르는 방식 (규칙서 RL-224)</summary>
    public enum Responding
    {
        /// <summary>공격받을 때마다 묻는다.</summary>
        Ask,
        /// <summary>주장이 기질대로 고른다.</summary>
        Officer,
    }

    /// <summary>
    /// 전장 하나. 명령을 받아 실제 상태를 바꾸고 일어난 일을 사건으로 돌려준다.
    /// 밖에서는 ViewFor로 얻은 세력의 시야만 볼 수 있다 (DC-35).
    /// </summary>
    public sealed class Battle
    {
        private readonly BattleState _state;
        private readonly Rng _random;
        /// <summary>사람이 지휘하는 세력. 공격받으면 대응을 묻는다. 없으면 null</summary>
        private readonly string _playerId;
        private List<BattleEvent> _events = new List<BattleEvent>();

        // 차례를 마치는 도중에 물음이 생기면 여기서 멈췄다가 대답을 받고 이어 간다 (DC-37).
        private Question _question;
        /// <summary>차례를 마치며 아직 움직이지 않은 부대. 마치는 중이 아니면 null</summary>
        private Queue<string> _waiting;
        /// <summary>사람에게 미리 보여 준 움직임. AI의 차례면 null</summary>
        private Dictionary<string, AutoStep> _expected;
        /// <summary>이번 턴의 남은 대응을 주장들에게 맡겼는지</summary>
        private bool _leftToOfficers;

        /// <summary>같은 시드와 명령이면 늘 같은 결과가 나온다.</summary>
        public Battle(GameData data, uint seed, string playerId = null)
        {
            _state = new BattleState(data);
            _random = Rng.FromSeed(seed);
            _playerId = playerId;
        }

        /// <summary>실제 상태. 나라와 싸움을 잇는 Campaign만 쓴다 (DC-54).</summary>
        internal BattleState State => _state;

        public Responding Responding { get; set; }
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
            if (unit.Settled) return "산길에서 병사를 잃었거나 옮긴 자리에서 부장을 보내 취소할 수 없습니다.";
            unit.Coord = unit.MovedFrom.Value;
            unit.MovedFrom = null;
            unit.RemainingMove = unit.Profile.MoveBudget;
            return null;
        });

        public Outcome Act(string unitId, UnitAction action) => Run(unitId, unit => Perform(unit, action));

        /// <summary>정신력을 써서 다음 자기 차례까지 잘 맞히고 잘 피한다 (규칙서 RL-219).</summary>
        public Outcome Focus(string unitId) => Run(unitId, Concentrate);

        /// <summary>부장을 보내 산길을 찾는다. 이동과 행동은 쓰지 않는다 (규칙서 RL-426).</summary>
        public Outcome SendScout(string unitId, string officerId) => Run(unitId, unit => Send(unit, officerId));

        /// <summary>부대를 싸움터에서 물린다 (규칙서 RL-439).</summary>
        public Outcome Withdraw(string unitId) => Run(unitId, unit => Withdraw(unit) ? null : Combat.Retreat(_state, unit, unit.Acted).Error);

        private bool Withdraw(UnitState unit)
        {
            RetreatForecast retreat = Combat.Retreat(_state, unit, unit.Acted);
            if (retreat.Error != null) return false;
            unit.Troops -= retreat.Loss;
            _state.Units.Remove(unit);
            _state.Gone.Add(new Departed { Unit = unit, How = Departure.Left });
            Emit(new UnitLeft { UnitId = unit.Id, Loss = retreat.Loss },
                $"{Korean.Subject(unit.Name)} 싸움터에서 물러났습니다." + (retreat.Loss > 0 ? $" 쫓기며 {retreat.Loss:N0}명을 잃었습니다." : ""));
            if (!Attacking()) End(_state.Castle(_state.Scenario.Objective.CastleId).FactionId, $"{Korean.Subject(_state.FactionName(unit.FactionId))} 모두 물러났습니다.");
            return true;
        }

        /// <summary>지원군이 들어온다 (규칙서 RL-437).</summary>
        /// <param name="toward">거점에서 본, 지원군이 오는 쪽 (동쪽, 남쪽)</param>
        /// <param name="afloat">배를 타고 왔는지</param>
        internal void Join(UnitSetup setup, (double East, double South) toward, bool afloat = false)
        {
            setup.Coord = Muster.Entry(_state, _state.Castle(_state.Scenario.Objective.CastleId).Coord, new MoveProfile(setup.Branch), toward, afloat);
            var unit = new UnitState(setup, _state.Tactics);
            _state.Units.Add(unit);
            Emit(new UnitArrived { Unit = ViewFor(_playerId ?? unit.FactionId).Unit(unit.Id) }, $"{Whose(unit.FactionId)}지원군 {Korean.Subject(unit.Name)} 도착했습니다! 병사 {unit.Troops:N0}명");
        }

        /// <summary>싸움이 열릴 때 지키는 부대를 성 밖에 세운다.</summary>
        /// <param name="toward">거점에서 본, 적이 오는 쪽 (동쪽, 남쪽)</param>
        internal void Deploy(UnitSetup setup, (double East, double South) toward)
        {
            setup.Coord = Muster.Guard(_state, _state.Castle(_state.Scenario.Objective.CastleId), new MoveProfile(setup.Branch), toward);
            _state.Units.Add(new UnitState(setup, _state.Tactics));
        }

        /// <summary>에워싸인 성의 부대가 성문을 열고 나선다 (규칙서 RL-456).</summary>
        internal void Sally(UnitSetup setup)
        {
            HexCoord castle = _state.Castle(_state.Scenario.Objective.CastleId).Coord;
            double east = 0, south = 0;
            foreach (UnitState foe in _state.Units.Where(u => u.FactionId != setup.FactionId))
            {
                (double x, double y) = Hex.ToPlane(foe.Coord - castle, 1);
                (east, south) = (east + x, south + y);
            }
            Deploy(setup, (east, south));
            Emit(new UnitArrived { Unit = ViewFor(_playerId ?? setup.FactionId).Unit(setup.Id) }, $"{Whose(setup.FactionId)}{Korean.Subject(_state.Unit(setup.Id).Name)} 성문을 열고 나섰습니다! 병사 {setup.Troops:N0}명");
        }

        private string Whose(string factionId) => _playerId == null || factionId == _playerId ? "" : "적의 ";

        /// <summary>나라가 사라져 그 세력이 싸움을 그만둔다. 부대는 모두 흩어지고 상대가 이긴다 (규칙서 RL-441).</summary>
        internal void Collapse(string factionId)
        {
            foreach (UnitState unit in _state.Units.Where(u => u.FactionId == factionId).ToList())
            {
                _state.Units.Remove(unit);
                _state.Gone.Add(new Departed { Unit = unit, How = Departure.Left });
                Emit(new UnitLeft { UnitId = unit.Id });
            }
            CastleState castle = _state.Castle(_state.Scenario.Objective.CastleId);
            if (castle.FactionId == factionId) castle.FactionId = _state.Scenario.Objective.AttackerId;
            End(castle.FactionId, $"{Korean.Subject(_state.FactionName(factionId))} 도시를 모두 잃고 흩어졌습니다.");
        }

        /// <summary>나라에서 일어난 일을 그 세력의 눈으로 재생할 수 있게 내준다.</summary>
        internal IReadOnlyList<BattleEvent> Tidings(string viewerId) => Take(viewerId, null).Events;

        /// <summary>치는 쪽의 부대가 남아 있는지. 정해진 목표가 없으면 늘 참이다.</summary>
        private bool Attacking() => _state.Scenario.Objective == null || _state.Units.Any(u => u.FactionId == _state.Scenario.Objective.AttackerId);

        /// <param name="order">null이면 목표를 지운다.</param>
        public Outcome SetOrder(string unitId, Order order) => Run(unitId, unit =>
        {
            string error = order == null ? null : OrderError(unit, order);
            if (error == null) unit.Order = order;
            return error;
        });

        /// <summary>직접 명령하지 않은 부대를 목표대로 움직이고 다음 세력에게 차례를 넘긴다 (규칙서 RL-107).</summary>
        /// <param name="trust">참이면 맡긴 일이 없는 부대는 장수가 그 턴의 일을 정한다. 보고 있지 않은 싸움에서 쓴다 (규칙서 RL-449).</param>
        public Outcome EndTurn(bool trust = false)
        {
            FactionView view = ViewFor(ActiveFactionId);
            Dictionary<string, AutoStep> plan = view.PlanAuto().ToDictionary(s => s.UnitId);
            return Finish(ActiveFactionId, trust ? view.Units.Where(u => u.Own?.Duty == Duty.Auto || u.Own?.Duty == Duty.Idle).Select(u => u.Id) : plan.Keys, plan);
        }

        /// <summary>지금 차례인 세력을 AI가 움직인다. 결과는 viewer 세력이 아는 사건만 돌려준다.</summary>
        public Outcome RunAi(string viewerId) =>
            Finish(viewerId, _state.Units.Where(u => u.FactionId == ActiveFactionId).Select(u => u.Id), null);

        /// <summary>공격받은 부대의 대응을 정하고, 멈췄던 차례를 이어 간다 (규칙서 RL-209).</summary>
        public Outcome Respond(Response response) => Answer((attacker, defender) => response);

        /// <summary>이 공격과 이번 턴의 남은 공격에는 주장이 알아서 대응한다 (규칙서 RL-210).</summary>
        public Outcome LeaveToOfficers()
        {
            _leftToOfficers = _question != null;
            return Answer(ChooseResponse);
        }

        private Outcome Answer(Func<UnitState, UnitState, Response?> choose)
        {
            if (_question == null) return Take(_playerId, "대응할 공격이 없습니다.");
            UnitState attacker = _state.Unit(_question.AttackerId), defender = _state.Unit(_question.DefenderId);
            Response? response = choose(attacker, defender);
            if (!Combat.Choices(_state, attacker, defender).Contains(response.Value)) return Take(_playerId, "지금은 고를 수 없는 대응입니다.");
            Tactic tactic = _question.Tactic;
            _question = null;
            Fight(attacker, defender, response, tactic);
            Continue();
            return Take(_playerId, null);
        }

        private Outcome Finish(string viewerId, IEnumerable<string> units, Dictionary<string, AutoStep> expected)
        {
            string error = Halted();
            if (error == null)
            {
                _waiting = new Queue<string>(units);
                _expected = expected;
                Continue();
            }
            return Take(viewerId, error);
        }

        /// <summary>남은 부대를 차례로 움직이고 다음 세력에게 차례를 넘긴다. 물음이 생기면 멈춘다.</summary>
        private void Continue()
        {
            while (_waiting != null && _question == null && WinnerId == null)
            {
                if (_waiting.Count > 0) TakeStep(_state.Unit(_waiting.Dequeue()));
                else
                {
                    _waiting = null;
                    PassTurn();
                }
            }
        }

        private void TakeStep(UnitState unit)
        {
            if (unit == null) return; // 앞 부대의 싸움으로 무너졌다.
            AutoStep expected = null;
            bool ordered = _expected != null && _expected.TryGetValue(unit.Id, out expected);
            if (!ordered)
            {
                // AI는 앞 부대가 싸운 결과를 보고 부대마다 새로 정한다.
                FactionView view = ViewFor(unit.FactionId);
                KnownUnit known = view.Unit(unit.Id);
                if (known.Own.Duty == Duty.Confused) return;
                if (Strategist.ScoutFor(view, known) is string officer)
                {
                    Send(unit, officer);
                    view = ViewFor(unit.FactionId);
                    known = view.Unit(unit.Id);
                }
                AutoStep work = Strategist.Build(view, known);
                if (work != null)
                {
                    Carry(unit, work);
                    return;
                }
                if (unit.FactionId != _playerId && Strategist.WantsOut(view, known) && Withdraw(unit)) return;
                unit.Order = Strategist.WantsRest(view, known) ? null : Strategist.ChooseOrder(view, known);
                if (Strategist.WantsFocus(view, known)) Concentrate(unit);
                if (unit.Order == null) return;
            }
            RunAuto(unit, expected);
            // 장수가 스스로 정한 일은 그 턴만 한다. 다음에 플레이어가 보면 맡긴 일이 없는 부대다.
            if (_expected != null && !ordered) unit.Order = null;
        }

        private string Halted() => WinnerId != null ? "이미 끝난 전투입니다."
            : _question != null ? "먼저 적의 공격에 대응해야 합니다." : null;

        private Outcome Run(string unitId, Func<UnitState, string> command)
        {
            string viewer = ActiveFactionId;
            UnitState unit = _state.Unit(unitId);
            string error = Halted()
                ?? (unit == null || unit.FactionId != viewer ? "지금 차례인 세력의 부대가 아닙니다." : command(unit));
            return Take(viewer, error);
        }

        private Outcome Take(string viewerId, string error)
        {
            var seen = _events.Where(e => e.Audience == null || e.Audience == viewerId).ToList();
            _events = new List<BattleEvent>();
            return new Outcome(error, seen, _question);
        }

        private void Emit(BattleEvent e, string text = null, string audience = null)
        {
            e.Text = text;
            e.Audience = audience;
            _events.Add(e);
        }

        private void Tell(string factionId, string text) => Emit(new Told(), text, factionId);

        private string Concentrate(UnitState unit)
        {
            string error = Combat.FocusError(_state.Rules, unit, unit.Spirit);
            if (error != null) return error;
            unit.Spirit -= (int)_state.Rules.Focus.Cost;
            unit.Focused = true;
            Emit(new UnitFocused { UnitId = unit.Id }, $"{Korean.Subject(unit.Name)} 집중합니다.");
            return null;
        }

        // ── 이동과 행동 ─────────────────────────────────────────

        private static string BusyError(UnitState unit) =>
            unit.Composure == Composure.Confused ? "혼란에 빠져 명령을 듣지 못합니다."
            : unit.Acted ? "이번 턴에 이미 행동했습니다." : null;

        private string MoveTo(UnitState unit, HexCoord to)
        {
            string error = BusyError(unit) ?? (unit.MovedFrom.HasValue ? "이번 턴에 이미 이동했습니다." : unit.Bound ? "발이 묶여 움직이지 못합니다." : null);
            if (error != null) return error;
            HexPath path = Movement.ReachablePath(unit.Coord, to, unit.RemainingMove, _state.Query(unit));
            if (path == null || path.Steps.Count < 2) return "이번 턴에 갈 수 없는 칸입니다.";
            unit.MovedFrom = unit.Coord;
            unit.RemainingMove -= path.Cost;
            unit.Coord = to;
            int trail = Trails.Count(_state.MapOf(unit.FactionId), path), lost = Trails.TroopsLost(_state.Rules, unit.Troops, trail), tired = Trails.MoraleLost(_state.Rules, unit.Morale, trail);
            unit.Settled = trail > 0;
            unit.Troops -= lost;
            unit.Morale -= tired;
            Notice(unit);
            Emit(new UnitMoved { UnitId = unit.Id, Path = path.Steps, Loss = lost, MoraleLoss = tired, Troops = unit.Troops },
                trail == 0 ? null : $"{Korean.Subject(unit.Name)} 산길을 {trail}칸 지나며 병사 {lost:N0}명과 기력 {Korean.Object(tired.ToString())} 잃었습니다.");
            return null;
        }

        private string Send(UnitState unit, string officerId)
        {
            if (_state.Scenario.Trails.Count == 0) return "이 둘레에는 산길이 있다는 소문이 없습니다.";
            if (unit.Composure == Composure.Confused) return "혼란에 빠져 명령을 듣지 못합니다.";
            if (unit.Scout != null) return $"{Korean.Subject(unit.Scout.Officer.Name)} 이미 나가 있습니다.";
            Officer officer = unit.Officers.Skip(1).FirstOrDefault(o => o.Id == officerId);
            if (officer == null) return "이 부대의 부장만 보낼 수 있습니다.";
            int turns = Trails.ScoutTurns(_state.Rules, officer.Stats);
            unit.Send(new Scout { Officer = officer, Back = _state.Turn + turns, From = unit.Coord });
            Emit(new ScoutMoved { UnitId = unit.Id, OfficerId = officer.Id, Left = true },
                $"{Korean.Subject(officer.Name)} 산길을 찾으러 나갔습니다. {turns}턴 뒤 내 차례에 돌아옵니다.", unit.FactionId);
            return null;
        }

        /// <summary>나갔던 부장이 둘레의 산길을 모두 알아 온다 (규칙서 RL-426).</summary>
        private void Return(UnitState unit)
        {
            Scout scout = unit.Scout;
            unit.Send(null);
            List<Trail> found = _state.Scenario.Trails.Where(t => t.Cells.Any(c => Trails.InReach(_state.Rules, scout.From, c)) && _state.Learn(unit.FactionId, t)).ToList();
            Emit(new ScoutMoved { UnitId = unit.Id, OfficerId = scout.Officer.Id }, found.Count > 0 ? $"{Korean.Subject(scout.Officer.Name)} 산길을 찾아 돌아왔습니다!"
                : $"{Korean.Subject(scout.Officer.Name)} 돌아왔습니다. 그 둘레에서 새 산길은 찾지 못했습니다.", unit.FactionId);
            foreach (Trail trail in found) Emit(new TrailFound { Trail = trail }, $"{Korean.Object(trail.Name)} 알아냈습니다. 관문의 뒤로 이어집니다.", unit.FactionId);
        }

        /// <summary>산길에 부대가 들어서면 모두 그 길을 알게 된다 (규칙서 RL-424).</summary>
        private void Notice(UnitState unit)
        {
            foreach (Trail trail in _state.Scenario.Trails.Where(t => t.Cells.Contains(unit.Coord)))
            foreach (Faction faction in _state.Scenario.Factions.Where(f => _state.Learn(f.Id, trail)))
                Emit(new TrailFound { Trail = trail }, $"{Korean.Subject(unit.Name)} 산을 넘는 것을 보고 {Korean.Object(trail.Name)} 알아냈습니다.", faction.Id);
        }

        private string Perform(UnitState unit, UnitAction action)
        {
            string error = BusyError(unit);
            if (error != null) return error;
            switch (action.Kind)
            {
                case ActionKind.Attack: return Attack(unit, Enemy(unit, action.TargetId), action.TacticId);
                case ActionKind.Confuse: return Confuse(unit, Enemy(unit, action.TargetId));
                case ActionKind.Siege: return Siege(unit, _state.Castle(action.TargetId));
                case ActionKind.Enter: return Enter(unit, _state.Castle(action.TargetId));
                case ActionKind.Build: return Build(unit, action.Work, action.At);
                case ActionKind.Raze: return Raze(unit, _state.Work(action.TargetId));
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

        private string Attack(UnitState attacker, UnitState defender, string tacticId)
        {
            if (defender == null) return "공격할 적 부대가 없습니다.";
            if (!Combat.InRange(_state, attacker, defender.Coord)) return "공격이 닿지 않는 거리입니다.";

            Tactic tactic = attacker.Profile.Tactics.FirstOrDefault(t => t.Id == tacticId);
            if (tactic == null && tacticId != null) return "이 부대가 쓸 수 없는 전법입니다.";
            string tired = tactic == null ? null : Combat.TacticError(_state, attacker, tactic);
            if (tired != null) return tired;

            attacker.Acted = attacker.Worked = true;
            Clash(attacker, defender);
            bool mine = defender.FactionId == _playerId && !_leftToOfficers;
            // 맡긴 일이 있는 부대는 주장이 알아서 대응한다. 고를 것이 하나뿐이면 묻지 않는다.
            if (mine && Responding == Responding.Ask && defender.Order == null && Combat.Choices(_state, attacker, defender).Count > 1)
                _question = new Question(attacker.Id, defender.Id, tactic);
            else Fight(attacker, defender, ChooseResponse(attacker, defender), tactic);
            return null;
        }

        /// <summary>주장이 기질에 따라 대응을 고른다 (규칙서 RL-210). 혼란이면 null</summary>
        private Response? ChooseResponse(UnitState attacker, UnitState defender)
        {
            Officer leader = defender.Commander;
            IReadOnlyDictionary<Response, double> odds = Combat.Likelihood(_state, attacker, defender, leader.Disposition, leader.Stats.Intel);
            if (odds.Count == 0) return null;
            double roll = _random.NextDouble();
            foreach (Response response in Combat.Choices(_state, attacker, defender))
            {
                roll -= odds[response];
                if (roll < 0) return response;
            }
            return Response.Hold;
        }

        private void Fight(UnitState attacker, UnitState defender, Response? response, Tactic tactic)
        {
            AttackForecast odds = Combat.Attack(_state, attacker, defender, response, tactic);
            if (tactic != null) ShiftMorale(attacker, -Combat.TacticCost(attacker, tactic));
            var e = new UnitAttacked
            {
                AttackerId = attacker.Id, DefenderId = defender.Id, Tactic = tactic, Response = response, Hit = _random.Chance(odds.HitChance),
            };
            bool confused = false;
            if (e.Hit)
            {
                AttackRules rules = _state.Rules.Attack;
                e.Crit = _random.Chance(odds.CritChance);
                e.Damage = Math.Min(defender.Troops, e.Crit ? odds.CritDamage : odds.Damage);
                confused = odds.ConfuseChance > 0 && _random.Chance(odds.ConfuseChance);
                defender.Troops -= e.Damage;
                ShiftMorale(defender, -Rules.Round((e.Crit ? rules.CritMoraleLoss : rules.MoraleLoss) * TraitRules.MoraleLoss(defender)));
                if (defender.Troops > 0) ShiftMorale(defender, MoraleEvent.EndureHit);
                if (tactic != null) Apply(tactic, odds, attacker, defender, e);
                e.Splash = odds.Splash;
                foreach (Splash hurt in odds.Splash) _state.Unit(hurt.UnitId).Troops = hurt.Troops;
            }
            else if (odds.YieldTo.HasValue)
            {
                defender.Coord = odds.YieldTo.Value;
                e.YieldedTo = odds.YieldTo;
            }
            e.Countered = defender.Troops > 0 && !confused && odds.CounterDamage > 0 && !(e.Hit && odds.Silenced);
            if (e.Countered && _random.Chance(odds.CounterChance))
            {
                e.CounterDamage = Math.Min(attacker.Troops, odds.CounterDamage);
                attacker.Troops -= e.CounterDamage;
            }
            e.AttackerTroops = attacker.Troops;
            e.DefenderTroops = defender.Troops;
            string way = tactic == null ? "" : Korean.Toward(tactic.Name) + " ";
            string result = way + (e.Hit ? $"공격해{(e.Crit ? " 회심으로" : "")} 피해 {e.Damage:N0}." : "공격했으나 빗나갔습니다.");
            Emit(e, $"{Korean.Subject(attacker.Name)} {Korean.Object(defender.Name)} {result} ({Describe(e)})");

            if (defender.Troops <= 0) Rout(defender, attacker);
            else if (confused) Bewilder(defender);
            foreach (Splash hurt in e.Splash.Where(h => h.Troops <= 0)) Rout(_state.Unit(hurt.UnitId), attacker);
            if (attacker.Troops <= 0) Rout(attacker, defender);
        }

        /// <summary>맞은 전법의 효과를 낸다 (규칙서 RL-222).</summary>
        private void Apply(Tactic tactic, AttackForecast odds, UnitState attacker, UnitState defender, UnitAttacked e)
        {
            ShiftMorale(attacker, MoraleEvent.TacticHit);
            if (tactic.Awe > 0)
            {
                List<UnitState> near = _state.Units.Where(u => u != defender && u.FactionId == defender.FactionId
                    && Hex.Distance(u.Coord, defender.Coord) == 1).ToList();
                foreach (UnitState unit in near) ShiftMorale(unit, -tactic.Awe);
                e.Awed = near.Select(u => u.Id).ToList();
            }
            if (defender.Troops <= 0) return;
            e.Shock = -ShiftMorale(defender, -odds.Shock);
            e.Crushed = odds.Crushed;
            e.Bound = defender.Bound |= odds.Binds;
            e.Opened = defender.Opened |= odds.Opens;
            e.FoeTo = odds.FoeTo;
            e.SelfTo = odds.SelfTo;
            if (odds.FoeTo.HasValue) defender.Coord = odds.FoeTo.Value;
            if (odds.SelfTo.HasValue) attacker.Coord = odds.SelfTo.Value;
        }

        private string Describe(UnitAttacked e)
        {
            var effects = new List<string> { DescribeResponse(e) };
            if (e.SelfTo.HasValue && e.Tactic.Shift == Shift.Pass) effects.Add("뒤로 지나감");
            else if (e.FoeTo.HasValue) effects.Add(e.Tactic.Shift == Shift.Pull ? "끌려옴" : e.Tactic.Shift == Shift.Swap ? "자리가 바뀜" : "한 칸 밀려남");
            effects.AddRange(e.Splash.Select(h => $"{_state.Unit(h.UnitId).Name}도 피해 {h.Damage:N0}"));
            if (e.Crushed) effects.Add("밀릴 곳이 없어 더 다침");
            if (e.Tactic != null && e.Tactic.Bind && e.Bound) effects.Add("발이 묶임");
            if (e.Tactic != null && e.Tactic.Open && e.Opened) effects.Add("틈이 생김");
            if (e.Shock > 0) effects.Add($"기력 −{e.Shock}");
            if (e.Awed.Count > 0) effects.Add($"옆의 {e.Awed.Count}부대도 겁먹음");
            return string.Join(", ", effects);
        }

        private static string DescribeResponse(UnitAttacked e)
        {
            string counter = !e.Countered ? "" : e.CounterDamage > 0 ? $": 반격 {e.CounterDamage:N0}" : ": 반격 빗나감";
            switch (e.Response)
            {
                case Response.Counter: return "맞받아치기" + counter;
                case Response.Hold: return "굳게 지키기" + counter;
                case Response.Yield: return e.YieldedTo.HasValue ? "한 칸 흘려 물러남" : "흘려 물러나려다 맞음";
                default: return "혼란으로 대응 못 함";
            }
        }

        /// <summary>맞붙은 두 주장은 서로의 기질을 알게 된다 (규칙서 RL-906).</summary>
        private void Clash(UnitState a, UnitState b)
        {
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

            ConfuseForecast forecast = Combat.Confuse(_state, caster, target);
            caster.Acted = caster.Worked = true;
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
            if (!Combat.InRange(_state, unit, castle)) return "성벽에 닿지 않는 거리입니다.";
            SiegeForecast result = Combat.Siege(_state, unit, castle);
            unit.Acted = unit.Worked = true;
            var e = new CastleAttacked
            {
                AttackerId = unit.Id, CastleId = castle.Id, Behind = result.Behind,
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

        /// <summary>방어 시설을 짓기 시작한다 (규칙서 RL-416).</summary>
        private string Build(UnitState unit, WorkKind kind, HexCoord at)
        {
            string error = Works.BuildError(_state, unit, unit.Coord, kind, at);
            if (error != null) return error;
            unit.Acted = unit.Worked = true;
            WorkState work = Works.Build(_state, unit, kind, at);
            Emit(new WorkBegun { UnitId = unit.Id, Work = new KnownWork(work) },
                $"{Korean.Subject(unit.Name)} {(kind == WorkKind.Tower ? "화살탑을 짓기" : "물목에 쇠사슬을 치기")} 시작했습니다. 다음 차례에 다 됩니다.");
            return null;
        }

        /// <summary>적의 시설을 친다 (규칙서 RL-419).</summary>
        private string Raze(UnitState unit, WorkState work)
        {
            if (work == null || work.FactionId == unit.FactionId) return "부술 적의 시설이 없습니다.";
            if (!Works.InReach(_state, unit, unit.Coord, work))
                return work.Kind == WorkKind.Chain ? "쇠사슬은 바로 옆 칸에서만 끊습니다." : "공격이 닿지 않는 거리입니다.";
            unit.Acted = unit.Worked = true;
            int damage = Works.Raze(_state, unit, work);
            work.Defense -= damage;
            if (work.Defense <= 0) _state.Works.Remove(work);
            string name = Korean.Object(Works.Name(work.Kind));
            Emit(new WorkHit { AttackerId = unit.Id, Damage = damage, Work = new KnownWork(work) }, $"{Korean.Subject(unit.Name)} {name} "
                + (work.Defense > 0 ? $"쳐서 내구를 {damage:N0} 깎았습니다. {work.Defense:N0} 남았습니다." : work.Kind == WorkKind.Chain ? "끊었습니다!" : "무너뜨렸습니다!"));
            return null;
        }

        private void Capture(CastleState castle, string factionId)
        {
            castle.FactionId = factionId;
            castle.Defense = Rules.Round(castle.MaxDefense * _state.Rules.Siege.CapturedDefense);
            Emit(new CastleFell { CastleId = castle.Id, FactionId = factionId },
                $"{Korean.Subject(_state.FactionName(factionId))} {Korean.Object(castle.Name)} 함락했습니다!");
            Objective goal = _state.Scenario.Objective;
            if (goal != null && goal.CastleId == castle.Id && goal.AttackerId == factionId)
                End(factionId, $"{Korean.Subject(_state.FactionName(factionId))} {Korean.Object(castle.Name)} 차지했습니다.");
        }

        private string Enter(UnitState unit, CastleState castle)
        {
            if (castle == null || castle.FactionId != unit.FactionId) return "아군 거점에만 들어갈 수 있습니다.";
            if (Battlefields.Distance(unit.Coord, castle) > 1) return "거점 바로 옆에서만 들어갈 수 있습니다.";
            castle.Troops += unit.Troops;
            _state.Units.Remove(unit);
            _state.Gone.Add(new Departed { Unit = unit, How = Departure.Entered, CastleId = castle.Id });
            Emit(new UnitEntered { UnitId = unit.Id, CastleId = castle.Id },
                $"{Korean.Subject(unit.Name)} 병사 {unit.Troops:N0}명과 함께 {castle.Name}에 들어갔습니다.");
            return null;
        }

        /// <param name="victor">무너뜨린 부대. 거점의 반격이나 굶주림으로 무너졌으면 null</param>
        private void Rout(UnitState unit, UnitState victor)
        {
            _state.Units.Remove(unit);
            _state.Gone.Add(new Departed { Unit = unit, How = Departure.Routed });
            Emit(new UnitRouted { UnitId = unit.Id }, $"{Korean.Subject(unit.Name)} 무너졌습니다!");
            if (victor != null && victor.Troops > 0) Stir(victor, MoraleEvent.DefeatEnemy, "적을 무너뜨려");
            foreach (UnitState ally in _state.Units.Where(u => u.FactionId == unit.FactionId
                         && Hex.Distance(u.Coord, unit.Coord) <= _state.Rules.Judge.FallenRadius))
                Stir(ally, MoraleEvent.AllyFallen, "가까운 아군이 무너져");

            Objective goal = _state.Scenario.Objective;
            if (!Attacking())
                End(_state.Castle(goal.CastleId).FactionId, $"{Korean.Subject(_state.FactionName(goal.AttackerId))} 부대를 모두 잃었습니다.");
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
                case OrderKind.Guard:
                    return _state.Castle(order.TargetId)?.FactionId != unit.FactionId ? "지킬 아군 거점이 아닙니다." : null;
                case OrderKind.Enter:
                    return _state.Castle(order.TargetId)?.FactionId != unit.FactionId ? "들어갈 아군 거점이 아닙니다." : null;
                case OrderKind.Destroy:
                    return Enemy(unit, order.TargetId) == null ? "섬멸할 적 부대가 아닙니다." : null;
                default:
                    return !_state.MapOf(unit.FactionId).TryGet(order.Coord, out Terrain terrain)
                           || Movement.TerrainCost(terrain, unit.Profile.Move) == Movement.Impassable
                           || _state.CastleAt(order.Coord) != null || _state.WorkAt(order.Coord) != null || !_state.Leads(unit, order.Coord)
                        ? "부대가 설 수 없는 칸입니다." : null;
            }
        }

        private void PassTurn()
        {
            string factionId = ActiveFactionId;
            _leftToOfficers = false;
            List<UnitState> units = _state.Units.Where(u => u.FactionId == factionId).ToList();
            Rest(units);
            foreach (IShooter shooter in _state.Shooters().Where(s => s.FactionId == factionId)) Shoot(shooter);
            if (WinnerId != null) return;
            foreach (UnitState unit in units)
            {
                unit.Composure = unit.Composure == Composure.Confused ? Composure.Alert : Composure.Steady;
                unit.Bound = false;
            }

            _state.Active = (_state.Active + 1) % _state.Scenario.Factions.Count;
            if (_state.Active == 0)
            {
                _state.Turn++;
                Objective goal = _state.Scenario.Objective;
                if (goal != null && !goal.Allows(_state.Turn))
                {
                    CastleState castle = _state.Castle(goal.CastleId);
                    End(castle.FactionId, $"{goal.LastTurn}턴 동안 {Korean.Object(castle.Name)} 지켰습니다.");
                    return;
                }
            }
            BeginTurn();
        }

        /// <summary>거점이나 화살탑이 다가온 적 하나를 쏜다 (규칙서 RL-403, RL-417).</summary>
        private void Shoot(IShooter shooter)
        {
            ShotForecast shot = WinnerId != null ? null : Combat.Shoot(_state, shooter);
            if (shot == null) return;
            UnitState target = _state.Unit(shot.TargetId);
            target.Troops -= shot.Damage;
            Emit(new ShotFired { ShooterId = shooter.Id, TargetId = target.Id, Damage = shot.Damage, TargetTroops = target.Troops },
                $"{(shooter is ICastle castle ? castle.Name : shooter.Title())}에서 쏜 화살에 {Korean.Subject(target.Name)} {shot.Damage:N0}명을 잃었습니다.");
            if (target.Troops <= 0) Rout(target, null);
        }

        /// <summary>이동도 행동도 하지 않은 부대는 기력이 오른다 (규칙서 RL-220).</summary>
        private void Rest(List<UnitState> units)
        {
            Dictionary<string, int> gains = units.Where(u => u.Resting).ToDictionary(u => u.Id, u => ShiftMorale(u, Combat.RestGain(_state, u)));
            List<UnitState> rested = units.Where(u => gains.TryGetValue(u.Id, out int gain) && gain > 0).ToList();
            if (rested.Count > 0)
                Emit(new UnitsRested { Gains = gains }, "쉬며 기력을 되찾음: " + string.Join(", ", rested.Select(u => $"{u.Commander.Name} +{gains[u.Id]}")));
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
            Carry(unit, step);
        }

        private void Carry(UnitState unit, AutoStep step)
        {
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
            foreach (WorkState work in _state.Works.Where(w => w.FactionId == factionId && !w.Done))
            {
                Works.Complete(work, _state.Rules.Works);
                Emit(new WorkFinished { Work = new KnownWork(work) }, work.Kind == WorkKind.Tower ? "화살탑이 다 지어졌습니다." : "쇠사슬이 팽팽하게 당겨졌습니다.");
            }

            List<UnitState> units = _state.Units.Where(u => u.FactionId == factionId).ToList();
            foreach (UnitState unit in units.Where(u => u.Scout?.Back <= _state.Turn)) Return(unit);
            foreach (UnitState unit in units)
            {
                ShiftMorale(unit, TraitRules.OwnMoraleRegen(unit.Profile));
                foreach (UnitState ally in units)
                    ShiftMorale(ally, TraitRules.AuraMoraleRegen(unit.Profile, Hex.Distance(unit.Coord, ally.Coord)));
            }
            foreach (UnitState unit in units)
            {
                unit.Acted = unit.Worked = unit.Focused = unit.Opened = unit.Settled = false;
                unit.Spirit = Math.Max(0, Math.Min(unit.Profile.Stats.Charm, unit.Spirit + Combat.SpiritRegen(_state.Rules, unit)));
                if (unit.Supply == Supply.Cut) ShiftMorale(unit, Combat.Wane(_state.Rules, unit.Morale) - unit.Morale);
                unit.MovedFrom = null;
                unit.RemainingMove = unit.Profile.MoveBudget;
                int need = Combat.Upkeep(_state.Rules, unit.Troops, unit.Profile, unit.Supply);
                if (unit.Food >= need)
                {
                    unit.Food -= need;
                    continue;
                }
                unit.Food = 0;
                int loss = Combat.Starved(_state.Rules, unit.Troops);
                unit.Troops -= loss;
                ShiftMorale(unit, -(int)rules.StarveMorale);
                Emit(new UnitStarved { UnitId = unit.Id, Loss = loss, Troops = unit.Troops },
                    $"병량이 떨어져 {unit.Name}에서 {loss:N0}명이 달아났습니다.");
                if (unit.Troops <= 0) Rout(unit, null);
            }
        }
    }
}
