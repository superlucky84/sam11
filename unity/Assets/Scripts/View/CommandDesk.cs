using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>
    /// 플레이어가 부대를 고르고 명령을 내리는 곳. 보여 주는 것은 모두 내 세력의 시야(FactionView)에서 얻는다 (DC-27).
    /// 내 부대를 누르고 파란 칸을 누르면 이동하고, 적이나 성을 누르면 결과를 미리 보여 준 뒤 명령을 묻는다.
    /// </summary>
    public sealed class CommandDesk
    {
        private readonly Battle _battle;
        private readonly Scenario _scenario;
        private readonly string _player;
        private readonly Hud _hud;
        private readonly HexPaint _paint;
        private readonly CameraRig _rig;
        private readonly Director _director;
        private readonly Func<IEnumerator, Coroutine> _run;
        private readonly Action _again;

        private FactionView _view;
        private IReadOnlyList<AutoStep> _plan;
        private string _selected;
        private HexCoord? _target, _hover;

        /// <summary>사건을 재생하는 동안은 명령을 받지 않는다.</summary>
        public bool Busy { get; private set; }

        public CommandDesk(Battle battle, Scenario scenario, string player, Hud hud, HexPaint paint, CameraRig rig, Director director,
            Func<IEnumerator, Coroutine> run, Action again)
        {
            _battle = battle;
            _scenario = scenario;
            _player = player;
            _hud = hud;
            _paint = paint;
            _rig = rig;
            _director = director;
            _run = run;
            _again = again;
            Refresh();
        }

        private KnownUnit Selected => _selected == null ? null : _view.Unit(_selected);

        // ── 입력 ─────────────────────────────

        /// <summary>지도에서 한 곳을 눌렀다.</summary>
        public void Tap(HexCoord? cell)
        {
            if (Busy || _view.WinnerId != null) return;
            KnownUnit unit = cell.HasValue ? _view.UnitOn(cell.Value) : null, mine = Selected;
            if (!cell.HasValue || unit != null && unit.Own != null)
            {
                _selected = unit?.Id == _selected ? null : unit?.Id;
                _target = null;
            }
            else if (CanMove(mine) && _view.Reachable(mine).Any(r => r.Coord == cell.Value))
            {
                _target = null;
                Do(_battle.Move(mine.Id, cell.Value));
                return;
            }
            else _target = _target == cell ? null : cell;
            Show();
        }

        public void TapPlate(string id)
        {
            KnownUnit unit = _view.Unit(id);
            Tap(unit?.Coord ?? _view.Castle(id)?.Coord);
        }

        public void Hover(HexCoord? cell)
        {
            if (_hover == cell) return;
            _hover = cell;
            if (!Busy) Paint();
        }

        public void Cancel()
        {
            if (Busy) return;
            if (_target.HasValue) _target = null;
            else _selected = null;
            Show();
        }

        /// <summary>아직 아무 명령도 없는 다음 부대로 간다.</summary>
        public void Next()
        {
            if (Busy) return;
            List<KnownUnit> idle = _view.Units.Where(u => u.Own?.Duty == Duty.Idle).ToList();
            if (idle.Count == 0) return;
            Pick(idle[(idle.FindIndex(u => u.Id == _selected) + 1) % idle.Count]);
        }

        private void Pick(KnownUnit unit)
        {
            if (Busy) return;
            _selected = unit.Id;
            _target = null;
            _rig.Look(Field.Center(unit.Coord));
            Show();
        }

        public void EndTurn()
        {
            if (Busy || _view.WinnerId != null) return;
            _selected = null;
            _target = null;
            Busy = true;
            _run(PassTurn());
        }

        private IEnumerator PassTurn()
        {
            Clear();
            yield return _director.Play(_battle.EndTurn().Events);
            while (_battle.WinnerId == null && _battle.ActiveFactionId != _player)
                yield return _director.Play(_battle.RunAi(_player).Events);
            Finish();
        }

        // ── 명령 ─────────────────────────────

        private void Do(Outcome outcome)
        {
            if (!outcome.Ok)
            {
                _hud.Notice(outcome.Error);
                return;
            }
            Busy = true;
            _run(Replay(outcome));
        }

        private IEnumerator Replay(params Outcome[] outcomes)
        {
            if (outcomes.Any(o => o.Events.Count > 0)) Clear();
            foreach (Outcome outcome in outcomes) yield return _director.Play(outcome.Events);
            Finish();
        }

        private void Finish()
        {
            Busy = false;
            Time.timeScale = 1;
            Refresh();
        }

        private void Act(UnitAction action)
        {
            _target = null;
            Do(_battle.Act(_selected, action));
        }

        private void Order(Order order)
        {
            _target = null;
            Do(_battle.SetOrder(_selected, order));
        }

        private static bool CanMove(KnownUnit unit) => unit != null && unit.Own.CanMove;

        /// <summary>그 칸으로 옮긴 뒤 바로 행동한다 (규칙서 RL-115).</summary>
        private void Strike(HexCoord from, UnitAction action)
        {
            _target = null;
            if (from == Selected.Coord)
            {
                Act(action);
                return;
            }
            Outcome move = _battle.Move(_selected, from);
            if (!move.Ok)
            {
                Do(move);
                return;
            }
            Outcome act = _battle.Act(_selected, action);
            if (!act.Ok) _hud.Notice(act.Error);
            Busy = true;
            _run(Replay(move, act));
        }

        // ── 보여 주기 ─────────────────────────────

        private void Refresh()
        {
            _view = _battle.ViewFor(_player);
            _plan = _view.PlanAuto();
            if (Selected == null || _view.WinnerId != null) _selected = null;
            _director.Refresh(_view);
            Objective goal = _view.Objective;
            _hud.ShowDate($"{_view.Turn}턴 · {Words.Date(_scenario, _view.Turn)}", goal == null ? ""
                : goal.AttackerId == _player ? $"{goal.LastTurn}턴 안에 {Korean.Object(_view.Castle(goal.CityId).Name)} 차지하면 승리"
                : $"{goal.LastTurn}턴 동안 {Korean.Object(_view.Castle(goal.CityId).Name)} 지키면 승리");
            Show();
            if (_view.WinnerId != null)
                _hud.ShowEnd(_view.WinnerId == _player ? "승리" : "패배", $"{_scenario.Factions.First(f => f.Id == _view.WinnerId).Name}이 이겼습니다.", _again);
        }

        private void Show()
        {
            Paint();
            KnownUnit mine = Selected;
            _hud.ShowCards(mine == null ? null : OwnCard(mine), _target.HasValue ? TargetCard(mine, _target.Value) : null);
            ShowTurn();
        }

        private void Clear()
        {
            _paint.Clear();
            _hud.ShowCards();
            _hud.ShowTurn("진행 중", new (string, string, Color, Action)[0], "빨리 넘기기", () => Time.timeScale = 4);
        }

        private void Paint()
        {
            _paint.Clear();
            KnownUnit mine = Selected;
            foreach (AutoStep step in _plan)
                if (step.MoveTo.HasValue) _paint.Set(step.MoveTo.Value, Mark.Plan);
            if (mine != null)
            {
                if (CanMove(mine)) foreach (ReachableHex reach in _view.Reachable(mine)) _paint.Set(reach.Coord, Mark.Move);
                if (!mine.Own.Acted)
                    foreach (KnownUnit enemy in _view.Units.Where(u => u.Own == null && _view.SpotAgainst(mine, u).HasValue)) _paint.Set(enemy.Coord, Mark.Target);
                _paint.Set(mine.Coord, Mark.Select);
            }
            if (mine != null && !mine.Own.Acted && _target.HasValue && SpotFor(mine, _target.Value) is HexCoord spot && spot != mine.Coord)
                _paint.Set(spot, Mark.Plan);
            if (_target.HasValue) _paint.Set(_target.Value, _view.UnitOn(_target.Value) != null ? Mark.Target : Mark.Hover);
            if (_hover.HasValue && _hover != mine?.Coord && _hover != _target) _paint.Set(_hover.Value, Mark.Hover);
        }

        private Color ColorOf(string factionId) => Field.Parse(_scenario.Factions.First(f => f.Id == factionId).AccentColor);

        private void ShowTurn()
        {
            List<KnownUnit> units = _view.Units.Where(u => u.Own != null).ToList();
            int Count(Duty duty) => units.Count(u => u.Own.Duty == duty);
            string heading = $"명령 {Count(Duty.Commanded)} · 자동 {Count(Duty.Auto)} · 대기 {Count(Duty.Idle)}"
                + (Count(Duty.Confused) > 0 ? $" · 혼란 {Count(Duty.Confused)}" : "");
            var rows = units.Where(u => u.Own.Duty == Duty.Auto || u.Own.Duty == Duty.Confused).Select(u => u.Own.Duty == Duty.Auto
                ? (u.Commander.Name, _plan.First(s => s.UnitId == u.Id).Reason, Hud.Green, (Action)(() => Pick(u)))
                : (u.Commander.Name, "혼란에 빠져 이번 턴을 쉽니다", Hud.Red, () => Pick(u))).ToList();
            List<string> idle = units.Where(u => u.Own.Duty == Duty.Idle).Select(u => u.Commander.Name).ToList();
            if (idle.Count > 0) rows.Add(("제자리", string.Join(", ", idle), Hud.Gold, Next));
            _hud.ShowTurn(heading, rows, "진행", EndTurn);
        }

        /// <summary>그 칸의 적이나 적 성을 이번 턴에 칠 수 있는 자리</summary>
        private HexCoord? SpotFor(KnownUnit mine, HexCoord cell)
        {
            KnownUnit enemy = _view.UnitOn(cell);
            if (enemy != null) return enemy.Own == null ? _view.SpotAgainst(mine, enemy) : null;
            KnownCastle castle = _view.CastleOn(cell);
            return castle != null && castle.FactionId != _player ? _view.SpotAgainst(mine, castle) : null;
        }

        private Card UnitCard(KnownUnit unit)
        {
            KnownOfficer leader = unit.Commander;
            OfficerStats all = unit.Profile.Stats;
            // 부장이 올려 준 능력에는 그 장수의 이름을 붙인다.
            string Stat(string name, int value, Func<OfficerStats, int> of) => value > of(leader.Stats)
                ? $"{name} {value}({unit.Officers.First(o => of(o.Stats) == value).Name})" : $"{name} {value}";
            var card = new Card
            {
                Face = Art.Portrait(leader.PortraitKey), Title = unit.Name, Accent = ColorOf(unit.FactionId),
                Powers =
                {
                    ("공격력", Combat.AttackPower(_view.Rules, unit).ToString()), ("방어력", Combat.DefensePower(_view.Rules, unit).ToString()),
                    ("기력", unit.Morale.ToString()),
                },
                Lines =
                {
                    $"{Words.Of(unit.Profile.Branch)} {unit.Troops:N0} / {unit.MaxTroops:N0}   적성 {unit.Profile.Aptitude}",
                    $"{Stat("통솔", all.Lead, s => s.Lead)}  {Stat("무력", all.Might, s => s.Might)}  {Stat("지력", all.Intel, s => s.Intel)}",
                    $"기질 {Words.Of(leader.Disposition)}",
                },
            };
            foreach (KnownOfficer officer in unit.Officers)
                card.Officers.Add((Art.Portrait(officer.PortraitKey), (officer == leader ? "주장 " : "부장 ") + officer.Name,
                    $"통솔 {officer.Stats.Lead}  무력 {officer.Stats.Might}  지력 {officer.Stats.Intel}  특기 {officer.Trait.Name}"));
            return card;
        }

        private Card OwnCard(KnownUnit unit)
        {
            Card card = UnitCard(unit);
            OwnUnit own = unit.Own;
            bool confused = unit.Composure == Composure.Confused;
            card.Lines.Add($"병량 {own.Food:N0}");
            if (confused) card.Lines.Add("혼란에 빠져 이번 턴은 명령을 듣지 못합니다.");
            else if (own.Acted) card.Lines.Add("이번 턴의 행동을 마쳤습니다.");
            else if (own.Moved) card.Lines.Add("이동했습니다. 행동을 고르거나 이동을 취소하세요.");
            AutoStep step = _plan.FirstOrDefault(s => s.UnitId == unit.Id);
            if (step != null) card.Lines.Add("→ 진행하면: " + step.Reason);

            Choice Take(string text, Stance? stance) => new Choice
            {
                Text = text, Chosen = own.Stance == stance, Do = () => Do(_battle.SetStance(unit.Id, stance)),
            };
            card.Rows.Add(($"공격받으면  (기질대로: {Words.Natural(unit.Commander.Disposition)})", new List<Choice>
            {
                Take("기질대로", null), Take(Words.Of(Stance.Counter), Stance.Counter), Take(Words.Of(Stance.Hold), Stance.Hold),
                Take(Words.Of(Stance.Yield), Stance.Yield),
            }));
            var acts = new List<Choice>();
            if (!own.Acted && !confused) acts.Add(new Choice { Text = "대기", Do = () => Act(UnitAction.Wait) });
            if (own.Moved && !own.Acted) acts.Add(new Choice { Text = "이동 취소", Do = () => Undo(unit) });
            if (own.Order != null) acts.Add(new Choice { Text = "맡긴 일 취소", Do = () => Order(null) });
            if (acts.Count > 0) card.Rows.Add((own.Order == null ? null : "맡긴 일: " + _view.Describe(own.Order), acts));
            return card;
        }

        private void Undo(KnownUnit unit)
        {
            Outcome outcome = _battle.UndoMove(unit.Id);
            if (outcome.Ok) _director.PutBack(unit.Id, _battle.ViewFor(_player).Unit(unit.Id).Coord);
            Do(outcome);
        }

        private Card TargetCard(KnownUnit mine, HexCoord cell)
        {
            KnownUnit enemy = _view.UnitOn(cell);
            KnownCastle castle = _view.CastleOn(cell);
            Card card = enemy != null ? UnitCard(enemy) : castle != null ? new Card
            {
                Title = castle.Name + "성", Accent = ColorOf(castle.FactionId),
                Lines = { $"{_scenario.Factions.First(f => f.Id == castle.FactionId).Name}   수비병 {castle.Troops:N0}   성벽 {castle.Defense:N0} / {castle.MaxDefense:N0}" },
            } : new Card { Title = Words.Of(_view.Map[cell]), Accent = Hud.Dim };
            if (mine == null) return card;

            var acts = new List<Choice>();
            string busy = mine.Composure == Composure.Confused ? "혼란에 빠졌습니다." : mine.Own.Acted ? "이미 행동했습니다." : null;
            if (enemy != null)
            {
                HexCoord? spot = busy == null ? _view.SpotAgainst(mine, enemy) : null;
                if (spot.HasValue)
                {
                    FactionView there = _view.WithUnitAt(mine.Id, spot.Value);
                    card.Forecast.AddRange(Words.Of(there.PreviewAttack(there.Unit(mine.Id), enemy), enemy.Troops));
                }
                acts.Add(new Choice
                {
                    Text = spot.HasValue && spot != mine.Coord ? "다가가서 공격" : "공격", Strong = true, Blocked = busy ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."),
                    Do = () => Strike(spot.Value, UnitAction.Attack(enemy.Id)),
                });
                string error = busy ?? Combat.ConfuseError(_view, mine, enemy);
                IReadOnlyList<ConfuseForecast> trick = _view.PreviewConfuse(mine, enemy);
                acts.Add(new Choice
                {
                    Text = error == null ? $"혼란 계략 {Words.Of(trick)} (기력 {trick[0].MoraleCost})" : "혼란 계략", Blocked = error,
                    Do = () => Act(UnitAction.Confuse(enemy.Id)),
                });
            }
            else if (castle != null && castle.FactionId != _player)
            {
                HexCoord? spot = busy == null ? _view.SpotAgainst(mine, castle) : null;
                if (spot.HasValue) card.Forecast.AddRange(Words.Of(_view.PreviewSiege(mine, castle)));
                acts.Add(new Choice
                {
                    Text = spot.HasValue && spot != mine.Coord ? "다가가서 공성" : "공성", Strong = true, Blocked = busy ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."),
                    Do = () => Strike(spot.Value, UnitAction.Siege(castle.Id)),
                });
            }
            else if (castle != null)
                acts.Add(new Choice
                {
                    Text = "입성", Blocked = busy ?? (Battlefields.Distance(mine.Coord, castle) <= 1 ? null : "성 바로 옆에서만 됩니다."),
                    Do = () => Act(UnitAction.Enter(castle.Id)),
                });
            if (acts.Count > 0) card.Rows.Add(("이번 턴에 바로", acts));
            if (enemy == null && castle == null && Movement.TerrainCost(_view.Map[cell], mine.Profile.Move) == Movement.Impassable) return card;
            Order order = _view.OrderFor(cell);
            card.Rows.Add(("여러 턴 맡기기 — [진행]할 때마다 스스로 움직입니다", new List<Choice>
            {
                new Choice { Text = Words.Of(order.Kind), Chosen = _view.Describe(order) == (mine.Own.Order == null ? null : _view.Describe(mine.Own.Order)), Do = () => Order(order) },
            }));
            return card;
        }

        /// <summary>시험과 화면 찍기에서 장수 이름으로 부대를 찾는다.</summary>
        public KnownUnit Find(string officerId) => _view.Units.FirstOrDefault(u => u.Commander.Id == officerId);
    }
}
