using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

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
        /// <summary>이 싸움이 벌어진 천하와 그 싸움터. 연습 전투면 null (규칙서 RL-118)</summary>
        private readonly Campaign _war;
        private readonly Front _front;
        /// <summary>연습 전투를 다시 하거나, 그만두고 하던 판으로 돌아간다.</summary>
        private readonly Action _retry, _leave;

        private FactionView _view;
        private IReadOnlyList<AutoStep> _plan;
        private string _selected;
        private HexCoord? _target, _hover;
        /// <summary>고른 전법. 일반 공격이면 null</summary>
        private string _way;
        /// <summary>지을 자리를 고르는 중인 시설과, 이번 턴에 지을 수 있는 칸 (규칙서 RL-416)</summary>
        private WorkKind? _build;
        private List<HexCoord> _sites = new List<HexCoord>();
        /// <summary>산길을 찾으러 보낼 부장을 고르는 중인지 (규칙서 RL-426)</summary>
        private bool _scout;
        /// <summary>물러나기를 한 번 눌러 다시 묻는 중인지 (규칙서 RL-439)</summary>
        private bool _leaving;
        /// <summary>자리를 비운 것을 이미 알린 적의 부장</summary>
        private readonly HashSet<string> _away = new HashSet<string>();
        /// <summary>왼쪽 목록에 거점을 보여 주는 중인지</summary>
        private bool _places;

        private List<Response> _replies;
        private Response _natural;
        private Func<Outcome> _answer;

        private const string ModeKey = "responding";
        /// <summary>고른 설정을 다음 판에도 쓰게 저장할지. 시험에서는 끈다.</summary>
        public static bool Remember = true;

        /// <summary>사건을 재생하는 동안은 명령을 받지 않는다.</summary>
        public bool Busy { get; private set; }
        /// <summary>공격받은 부대의 대응을 기다리는 중인지</summary>
        public bool Asking => _replies != null;
        /// <summary>재생을 빨리 넘기는 중인지</summary>
        public bool Hurry { get; set; }
        /// <summary>전투가 끝났는지</summary>
        public bool Over => _view.WinnerId != null;
        /// <summary>한 턴(열흘)이 지날 때마다 부른다. 나라가 함께 나아가고, 싸움터에 일어난 일을 돌려준다 (규칙서 RL-437, RL-514). 연습이면 아무것도 하지 않는다.</summary>
        internal Func<IReadOnlyList<BattleEvent>> Passed = () => new BattleEvent[0];
        /// <summary>나라의 싸움이 끝났을 때 부른다.</summary>
        internal Action<Aftermath> Ended = after => { };
        /// <summary>한 턴을 모두 보여 주고 다시 명령을 받을 때 부른다. 그사이 이 싸움이 끝났으면 Ended를 대신 부른다.</summary>
        internal Action Turned = () => { };
        /// <summary>다른 싸움터로 간다.</summary>
        internal Action<Front> Visit = front => { };
        /// <summary>전국 지도에서 그 부대의 보급로를 본다 (규칙서 RL-461).</summary>
        internal Action<string> Trace = unitId => { };
        /// <summary>마지막으로 대응을 물은 싸움의 자리</summary>
        public Vector3 AskedAt { get; private set; }

        public CommandDesk(Battle battle, Scenario scenario, string player, Hud hud, HexPaint paint, CameraRig rig, Director director,
            Func<IEnumerator, Coroutine> run, Campaign war, Front front, Action retry, Action leave)
        {
            _battle = battle;
            _scenario = scenario;
            _player = player;
            _hud = hud;
            _paint = paint;
            _rig = rig;
            _director = director;
            _run = run;
            _war = war;
            _front = front;
            _retry = retry;
            _leave = leave;
            if (Remember) _battle.Responding = PlayerPrefs.GetInt(ModeKey, 0) == 0 ? Responding.Ask : Responding.Officer;
            Refresh();
        }

        private KnownUnit Selected => _selected == null ? null : _view.Unit(_selected);

        // ── 입력 ─────────────────────────────

        /// <summary>지도에서 한 곳을 눌렀다.</summary>
        public void Tap(HexCoord? cell)
        {
            if (Busy || _view.WinnerId != null) return;
            _leaving = false;
            KnownUnit unit = cell.HasValue ? _view.UnitOn(cell.Value) : null, mine = Selected;
            if (!cell.HasValue || unit != null && unit.Own != null)
            {
                _selected = unit?.Id == _selected ? null : unit?.Id;
                _target = null;
                _way = null;
                _build = null;
                _scout = false;
            }
            // 산길로 들어서면 병사를 잃고 취소할 수도 없으므로 바로 움직이지 않고 묻는다 (규칙서 RL-425).
            else if (_build == null && CanMove(mine) && _view.Reachable(mine).Any(r => r.Coord == cell.Value) && _view.TrailSteps(mine, cell.Value) == 0)
            {
                _scout = false;
                _target = null;
                Do(_battle.Move(mine.Id, cell.Value));
                return;
            }
            else
            {
                _scout = false;
                _target = _target == cell ? null : cell;
                if (_target.HasValue) _run(Uncover(mine?.Coord ?? cell.Value, cell.Value));
            }
            Show();
        }

        /// <summary>카드가 놓인 뒤, 카드에 가린 두 곳이 보이게 시점을 옮긴다.</summary>
        private IEnumerator Uncover(HexCoord a, HexCoord b)
        {
            yield return null;
            yield return null;
            if (_target == b) _rig.Uncover(Field.Center(a), Field.Center(b), _hud.FreeArea());
        }

        public void TapPlate(string id)
        {
            KnownUnit unit = _view.Unit(id);
            Tap(unit?.Coord ?? _view.Castle(id)?.Coord ?? (_view.Work(id) is KnownWork work ? Barriers.Middle(work) : (HexCoord?)null));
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
            if (_leaving) _leaving = false;
            else if (_target.HasValue) _target = null;
            else if (_build.HasValue) _build = null;
            else if (_scout) _scout = false;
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
            _way = null;
            _build = null;
            _scout = _leaving = false;
            _rig.Look(Field.Center(unit.Coord));
            Show();
        }

        /// <summary>목록에서 누른 거점이나 시설을 보여 준다.</summary>
        private void Look(HexCoord cell)
        {
            if (Busy) return;
            _build = null;
            _scout = false;
            _target = cell;
            _rig.Look(Field.Center(cell));
            Show();
        }

        public void EndTurn()
        {
            if (Busy || Over) return;
            _selected = null;
            _target = null;
            _build = null;
            _scout = false;
            Busy = true;
            _run(PassTurn());
        }

        private IEnumerator PassTurn()
        {
            Clear();
            yield return Follow(_battle.EndTurn());
            yield return Others();
            Aftermath end = _war?.Settle(_front);
            IReadOnlyList<BattleEvent> news = Passed();
            if (end == null) yield return _director.Play(news);
            Finish(end);
            if (end == null) Turned();
        }

        /// <summary>싸움을 시작한다. 상대가 먼저인 싸움이면 상대의 차례부터 치른다.</summary>
        public void Begin()
        {
            if (_view.TrailRumor) _hud.Log(Words.Rumor(_view), Hud.Gold);
            if (_battle.ActiveFactionId == _player) return;
            Busy = true;
            _run(Opening());
        }

        private IEnumerator Opening()
        {
            Clear();
            yield return Others();
            Finish();
        }

        private IEnumerator Others()
        {
            while (_battle.WinnerId == null && _battle.ActiveFactionId != _player)
                yield return Follow(_battle.RunAi(_player));
        }

        /// <summary>일어난 일을 재생하고, 대응을 물으면 대답을 받아 끝까지 이어 간다.</summary>
        private IEnumerator Follow(Outcome outcome)
        {
            yield return _director.Play(outcome.Events);
            UpdateRoster();
            while (outcome.Question != null)
            {
                Ask(outcome.Question);
                while (_answer == null) yield return null;
                outcome = _answer();
                _answer = null;
                _replies = null;
                _hud.CloseAsk();
                _paint.Clear();
                yield return _director.Play(outcome.Events);
                UpdateRoster();
            }
        }

        // ── 공격받았을 때 ─────────────────────────────

        private void Ask(Question question)
        {
            FactionView view = _battle.ViewFor(_player);
            KnownUnit foe = view.Unit(question.AttackerId), mine = view.Unit(question.DefenderId);
            IReadOnlyList<AttackForecast> forecasts = view.PreviewAttack(foe, mine, question.Tactic);
            _replies = forecasts.Select(f => f.Response.Value).ToList();
            _natural = forecasts.OrderByDescending(f => f.Likelihood).First().Response.Value;
            string leader = mine.Commander.Name;
            AskedAt = (Field.Center(foe.Coord) + Field.Center(mine.Coord)) / 2;

            Reply Show(Response response)
            {
                var reply = new Reply { Title = $"{(int)response + 1}  {Words.Of(response)}", About = Words.About(response, question.Tactic), Do = () => Answer(response) };
                AttackForecast f = forecasts.FirstOrDefault(x => x.Response == response);
                if (f == null)
                {
                    reply.Blocked = response == Response.Counter ? "반격이 닿지 않습니다" : mine.Bound ? "발이 묶였습니다" : mine.Profile.Branch.IsEngine() ? "무거워 못 물러납니다" : "물러날 칸이 없습니다";
                    return reply;
                }
                // 굳게 지키면 반드시 맞으므로 맞을 확률 대신 피해가 얼마나 줄어드는지 보여 준다 (규칙서 RL-225).
                bool hold = response == Response.Hold;
                reply.Chance = !hold ? "맞을 확률 " + Words.Percent(f.HitChance) : f.Guard > 0 ? "피해 −" + Words.Percent(f.Guard) : "피해 안 줄어듦";
                reply.Risk = hold ? f.Guard > 0 ? Hud.Green : Hud.Red : f.HitChance > .6 ? Hud.Red : Hud.Gold;
                reply.Damage = (hold ? "반드시 맞음 " : "맞으면 ") + $"−{f.Damage:N0}" + (f.Kills ? " (무너짐)" : "");
                reply.After = response == Response.Yield ? "빗나가면 한 칸 물러남" : (f.Silenced ? "빗나갈 때만 반격 " : "반격 ") + Words.Counter(f);
                string effect = string.Join(", ", Words.Effects(f));
                if (f.Splash.Count > 0) effect += (effect.Length > 0 ? ", " : "") + Words.Together(view, f);
                if (effect.Length > 0) reply.Effect = hold ? effect : "맞으면 " + effect;
                if (response == _natural) reply.Tag = $"{leader}의 뜻";
                return reply;
            }

            string About(KnownUnit unit, string power, int value) =>
                $"{unit.Name}: {Words.Of(unit.Profile.Branch)} {unit.Troops:N0} · 기력 {unit.Morale} · {power} {value}";
            _hud.Ask(question.Tactic == null ? $"{Korean.Subject(foe.Name)} {Korean.Object(mine.Name)} 공격합니다"
                    : $"{Korean.Subject(foe.Name)} {mine.Name}에 {Korean.Object(question.Tactic.Name)} 씁니다!",
                About(foe, "공격력", Combat.AttackPower(view.Rules, foe)) + "      " + About(mine, "방어력", Combat.DefensePower(view.Rules, mine)),
                new[] { Response.Counter, Response.Hold, Response.Yield }.Select(Show),
                new[]
                {
                    new Choice { Text = $"{leader}의 뜻대로 (Enter)", Do = AnswerNaturally },
                    new Choice { Text = "이번 턴은 장수가 알아서", Do = () => _answer = _battle.LeaveToOfficers },
                });
            _paint.Clear();
            _paint.Set(foe.Coord, Mark.Target);
            _paint.Set(mine.Coord, Mark.Select);
            if (forecasts.Select(f => f.YieldTo).FirstOrDefault(c => c.HasValue) is HexCoord back) _paint.Set(back, Mark.Plan);
            _director.Unguide();
            Foresee(view, forecasts, foe.Coord, mine.Coord);
            _director.Confront(foe.Id, mine.Id);
        }

        public void Answer(Response response)
        {
            if (Asking && _replies.Contains(response)) _answer = () => _battle.Respond(response);
        }

        public void AnswerNaturally()
        {
            if (Asking) Answer(_natural);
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
            foreach (Outcome outcome in outcomes) yield return Follow(outcome);
            Finish();
        }

        /// <param name="end">이미 거둔 싸움의 결과. 없으면 여기서 거둔다.</param>
        private void Finish(Aftermath end = null)
        {
            Busy = false;
            Hurry = false;
            end ??= _war?.Settle(_front);
            Refresh();
            if (end != null) Ended(end);
        }

        private void Act(UnitAction action)
        {
            _target = null;
            _way = null;
            _build = null;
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
            _build = null;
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
            foreach (Trail trail in _view.Trails)
            foreach (HexCoord cell in trail.Cells) _paint.Open(cell);
            NoticeAway();
            Objective goal = _view.Objective;
            string place = Korean.Object(_view.Castle(goal.CastleId).Name);
            _hud.ShowDate($"{_view.Turn}턴" + (_war == null ? "" : " · " + Words.Of(_war.Mine.Date)), goal.LastTurn == 0
                ? goal.AttackerId == _player ? $"{place} 차지하면 승리. 기한은 없지만, 지니고 온 병량이 떨어지기 전에 끝내야 합니다." : $"{place} 지키고 적을 모두 물리치면 승리"
                : goal.AttackerId == _player ? $"{goal.LastTurn}턴 안에 {place} 차지하면 승리" : $"{goal.LastTurn}턴 동안 {place} 지키면 승리");
            Show();
            if (_war == null && _view.WinnerId != null)
                _hud.ShowEnd(_view.WinnerId == _player ? "승리" : "패배", $"{_scenario.Factions.First(f => f.Id == _view.WinnerId).Name}이 이겼습니다.",
                    new Choice { Text = "하던 판으로 돌아가기", Strong = true, Do = _leave }, new Choice { Text = "이 연습 다시", Do = _retry });
        }

        /// <summary>적의 부장이 자리를 비우면 알린다. 까닭은 알 수 없다 (규칙서 RL-426).</summary>
        private void NoticeAway()
        {
            List<KnownUnit> missing = _view.Units.Where(u => u.Own == null && u.Away != null).ToList();
            _away.IntersectWith(missing.Select(u => u.Away.Id));
            foreach (KnownUnit unit in missing.Where(u => _away.Add(u.Away.Id)))
                _hud.Log($"{unit.Name}의 부장 {Korean.Subject(unit.Away.Name)} 자리를 비웠습니다. 무엇을 하러 갔는지는 모릅니다.", Hud.Gold);
        }

        private void Show()
        {
            KnownUnit mine = Selected;
            _sites.Clear();
            if (_build is WorkKind kind && mine != null)
                _sites = _view.Map.Coords.Where(c => Works.SiteError(_view, mine, kind, c) == null && _view.SpotToBuild(mine, kind, c).HasValue).ToList();
            Paint();
            _hud.ShowCards(mine == null ? null : OwnCard(mine), _target.HasValue ? TargetCard(mine, _target.Value) : null);
            ShowTurn();
            ShowRoster();
        }

        /// <summary>왼쪽 목록. 이번 턴에 할 일을 마친 부대는 흐리게 보인다 (RQ-32).</summary>
        private void ShowRoster()
        {
            Choice Tab(string name, bool places) => new Choice { Text = name, Chosen = _places == places, Do = () =>
            {
                _places = places;
                if (!Busy) Show();
            } };
            List<KnownUnit> units = _view.Units.Where(u => u.Own != null).ToList();
            int left = units.Count(u => !Finished(u));
            IEnumerable<Entry> entries = _places
                ? _view.Castles.Select(c => new Entry
                {
                    Name = c.Name, Text = $"수비병 {c.Troops:N0} · 성벽 {c.Defense:N0}", Accent = ColorOf(c.FactionId),
                    Tag = NameOf(c.FactionId), TagColor = ColorOf(c.FactionId), Do = () => Look(c.Coord),
                }).Concat(_view.Works.Select(w => new Entry
                {
                    Name = Works.Name(w.Kind), Text = $"내구 {w.Defense:N0}" + (w.Done ? "" : " · 짓는 중"), Accent = ColorOf(w.FactionId),
                    Tag = NameOf(w.FactionId), TagColor = ColorOf(w.FactionId), Do = () => Look(Barriers.Middle(w)),
                }))
                : units.Select(u => new Entry
                {
                    Face = Art.Portrait(u.Commander.PortraitKey), Name = u.Commander.Name, Accent = ColorOf(u.FactionId),
                    Text = $"{Words.Of(u.Profile.Branch)} {u.Troops:N0} · {Words.Vigor(u)}", Supply = u.Supply, Done = Finished(u), Chosen = u.Id == _selected,
                    Tag = u.Composure == Composure.Confused ? "혼란" : u.Own.Acted ? "완료" : u.Bound ? "묶임" : u.Own.Moved ? "이동함" : u.Own.Order != null ? "자동" : null,
                    TagColor = u.Composure == Composure.Confused || u.Bound ? Hud.Red : u.Own.Order != null && !u.Own.Moved ? Hud.Green : Hud.Dim,
                    Do = () => Pick(u),
                });
            _hud.ShowRoster(new[] { Tab($"부대 {left}/{units.Count}", false), Tab(_view.Works.Count == 0 ? $"거점 {_view.Castles.Count}" : $"거점·시설 {_view.Castles.Count + _view.Works.Count}", true) }, entries);
        }

        /// <summary>재생이 이어지는 동안에도 목록은 지금 병력과 기력을 보여 준다.</summary>
        private void UpdateRoster()
        {
            _view = _battle.ViewFor(_player);
            ShowRoster();
        }

        private static bool Finished(KnownUnit unit) => unit.Own.Acted || unit.Composure == Composure.Confused;

        private void Clear()
        {
            _leaving = false;
            _paint.Clear();
            _hud.ShowCards();
            _hud.ShowTurn("진행 중", new (string, string, Color, Action)[0], new List<Choice>(), "빨리 넘기기", () => Hurry = true);
        }

        /// <summary>전법이 맞으면 누가 어느 칸으로 가고 누가 함께 다치는지 칸과 화살표로 보인다 (규칙서 RL-226, RL-227).</summary>
        private void Foresee(FactionView view, IReadOnlyList<AttackForecast> ends, HexCoord from, HexCoord at)
        {
            if (ends.FirstOrDefault(f => f.FoeTo.HasValue || f.SelfTo.HasValue) is AttackForecast moved)
            {
                if (moved.FoeTo is HexCoord thrown)
                {
                    if (thrown != from) _paint.Set(thrown, Mark.Hover);
                    _director.Guide(at, thrown, View.Paint.Red);
                }
                if (moved.SelfTo is HexCoord gone)
                {
                    if (gone != at) _paint.Set(gone, Mark.Plan);
                    _director.Guide(from, gone, View.Paint.Blue);
                }
            }
            foreach (Splash hurt in ends.Take(1).SelectMany(f => f.Splash))
            {
                _paint.Set(view.Unit(hurt.UnitId).Coord, Mark.Target);
                _director.Guide(at, view.Unit(hurt.UnitId).Coord, View.Paint.Red);
            }
        }

        private void Paint()
        {
            _paint.Clear();
            KnownUnit mine = Selected;
            // 부대를 움직이려 하거나 적 성을 눌렀으면 성의 화살이 닿는 칸을 보여 준다 (규칙서 RL-403).
            KnownCastle looked = _target.HasValue ? _view.CastleOn(_target.Value) : null;
            bool Open(HexCoord c) => _view.CastleOn(c) == null && _view.WorkOn(c)?.Kind != WorkKind.Tower && Movement.TerrainCost(_view.Map[c], Walker) != Movement.Impassable;
            _director.Unguide();
            // 지으려는 탑이나 누른 탑은 그 탑의 화살이 닿는 칸만 보여 준다.
            HexCoord? tower = _target.HasValue && (_build == WorkKind.Tower || _build == null && _view.WorkOn(_target.Value)?.Kind == WorkKind.Tower) ? _target : null;
            if (tower.HasValue) foreach (HexCoord cell in Hex.Spiral(tower.Value, (int)_view.Rules.Siege.ShotRange).Where(c => _view.Map.Contains(c) && Open(c))) _paint.Warn(cell);
            else if (_build == null && (mine != null && !mine.Own.Acted || looked != null && looked.FactionId != _player))
                foreach (HexCoord cell in _view.Map.Coords.Where(c => _view.CoveredBy(c) != null && Open(c))) _paint.Warn(cell);
            foreach (AutoStep step in _plan)
                if (step.MoveTo.HasValue) _paint.Set(step.MoveTo.Value, Mark.Plan);
            if (mine != null && _scout)
            {
                // 부장이 뒤질 산을 칠한다.
                _paint.Clear(Mark.Plan);
                foreach (HexCoord cell in Hex.Spiral(mine.Coord, (int)_view.Rules.Trail.ScoutReach).Where(c => _view.Map.TryGet(c, out Terrain t) && t == Terrain.Mountain)) _paint.Set(cell, Mark.Plan);
                _paint.Set(mine.Coord, Mark.Select);
            }
            else if (mine != null && _build.HasValue)
            {
                _paint.Clear(Mark.Plan);
                foreach (HexCoord site in _sites) _paint.Set(site, Mark.Plan);
                _paint.Set(mine.Coord, Mark.Select);
            }
            else if (mine != null)
            {
                if (CanMove(mine)) foreach (ReachableHex reach in _view.Reachable(mine)) _paint.Set(reach.Coord, Mark.Move);
                if (!mine.Own.Acted)
                    foreach (KnownWork work in _view.Works.Where(w => w.FactionId != _player && _view.SpotAgainst(mine, w).HasValue))
                    foreach (HexCoord cell in work.Cells) _paint.Set(cell, Mark.Target);
                if (!mine.Own.Acted)
                    foreach (KnownUnit enemy in _view.Units.Where(u => u.Own == null && _view.SpotAgainst(mine, u, Way(mine, u)).HasValue)) _paint.Set(enemy.Coord, Mark.Target);
                _paint.Set(mine.Coord, Mark.Select);
            }
            if (mine != null && !mine.Own.Acted && _target.HasValue && SpotFor(mine, _target.Value) is HexCoord spot)
            {
                if (spot != mine.Coord) _paint.Set(spot, _build.HasValue ? Mark.Move : Mark.Plan);
                // 전법이 맞으면 누가 어디로 가고 누가 함께 다치는지 미리 보여 준다 (규칙서 RL-226, RL-227).
                FactionView there = _view.WithUnitAt(mine.Id, spot);
                KnownUnit foe = there.UnitOn(_target.Value);
                if (foe != null) Foresee(there, there.PreviewAttack(there.Unit(mine.Id), foe, Way(mine, foe)), spot, foe.Coord);
            }
            if (_target.HasValue) _paint.Set(_target.Value, _view.UnitOn(_target.Value) != null ? Mark.Target : Mark.Hover);
            if (_target.HasValue && _build == WorkKind.Chain && _view.NarrowAt(_target.Value) is Narrow narrow)
                foreach (HexCoord cell in narrow.Cells) _paint.Set(cell, Mark.Hover);
            if (_hover.HasValue && _hover != mine?.Coord && _hover != _target) _paint.Set(_hover.Value, Mark.Hover);
        }

        private static readonly MoveProfile Walker = new MoveProfile(Branch.Sword);

        private string NameOf(string factionId) => _scenario.Factions.First(f => f.Id == factionId).Name;

        private Color ColorOf(string factionId) => Field.Parse(_scenario.Factions.First(f => f.Id == factionId).AccentColor);

        private void ShowTurn()
        {
            if (Over)
            {
                _hud.ShowTurn("전투가 끝났습니다.", new List<(string, string, Color, Action)>(), new List<Choice>(), "나라로", _leave);
                return;
            }
            List<KnownUnit> units = _view.Units.Where(u => u.Own != null).ToList();
            int Count(Duty duty) => units.Count(u => u.Own.Duty == duty);
            string heading = $"명령 {Count(Duty.Commanded)} · 자동 {Count(Duty.Auto)} · 대기 {Count(Duty.Idle)}"
                + (Count(Duty.Confused) > 0 ? $" · 혼란 {Count(Duty.Confused)}" : "");
            var rows = units.Where(u => u.Own.Duty == Duty.Auto || u.Own.Duty == Duty.Confused).Select(u => u.Own.Duty == Duty.Auto
                ? (u.Commander.Name, _plan.First(s => s.UnitId == u.Id).Reason, Hud.Green, (Action)(() => Pick(u)))
                : (u.Commander.Name, "혼란에 빠져 이번 턴을 쉽니다", Hud.Red, () => Pick(u))).ToList();
            List<string> idle = units.Where(u => u.Own.Duty == Duty.Idle).Select(u => u.Commander.Name).ToList();
            if (idle.Count > 0) rows.Add(("제자리", string.Join(", ", idle), Hud.Gold, Next));
            if (_war != null)
            {
                rows.AddRange(_war.Armies.Where(a => a.GoalId == _front.PlaceId).Select(a =>
                    (a.Officers[0].Name, $"지원군 {a.Troops:N0}명이 {a.TurnsLeft}턴 뒤 닿습니다", Hud.Blue, (Action)null)));
                rows.AddRange(_war.Sightings.Where(s => s.Goal == _front.Place).Select(s => (s.Leader.Name, $"적의 지원군 약 {s.Troops:N0}명이 {s.Turns}턴 뒤 닿습니다", Hud.Red, (Action)null)));
                rows.AddRange(_war.Fronts.Where(f => f != _front).Select(f => ("싸움터", $"{f.Place.Name}에서도 싸웁니다. 눌러서 보러 갑니다", Hud.Blue, (Action)(() => Visit(f)))));
            }
            foreach (ShotForecast shot in _view.ExpectShots(_plan))
            {
                KnownUnit target = _view.Unit(shot.TargetId);
                bool mine = target.Own != null;
                rows.Add((_view.Shooters().First(s => s.Id == shot.ShooterId).Title(), $"{Korean.Object(target.Name)} 쏩니다 (−{shot.Damage:N0})", mine ? Hud.Red : Hud.Green,
                    () => { if (mine) Pick(target); else _rig.Look(Field.Center(target.Coord)); }));
            }
            _hud.ShowTurn(heading, rows, Modes(), "진행", EndTurn);
        }

        /// <summary>공격받으면 대응을 누가 고를지 정하는 단추 (규칙서 RL-224)</summary>
        public List<Choice> Modes() =>
            Enum.GetValues(typeof(Responding)).Cast<Responding>().Select(mode => new Choice
            {
                Text = Words.Of(mode), Chosen = _battle.Responding == mode, Do = () =>
                {
                    _battle.Responding = mode;
                    if (Remember) PlayerPrefs.SetInt(ModeKey, (int)mode);
                    if (!Busy) Show();
                },
            }).ToList();

        /// <summary>고른 전법. 일반 공격이거나 그 적에게 지금은 쓸 수 없으면 null</summary>
        private Tactic Way(KnownUnit mine, KnownUnit enemy) => mine.Profile.Tactics.FirstOrDefault(t => t.Id == _way && TacticError(mine, enemy, t) == null);

        /// <summary>그 적에게 전법을 쓸 수 없는 이유. 보통 공격은 닿는데 전법은 안 되면 배를 탔기 때문이다 (규칙서 RL-413).</summary>
        private string TacticError(KnownUnit mine, KnownUnit enemy, Tactic tactic) => Combat.TacticError(mine, tactic)
            ?? (_view.SpotAgainst(mine, enemy).HasValue && !_view.SpotAgainst(mine, enemy, tactic).HasValue ? Combat.NoFooting : null);

        /// <summary>그 칸의 적이나 적 성을 이번 턴에 칠 수 있는 자리. 지을 곳을 고르는 중이면 지을 수 있는 자리</summary>
        private HexCoord? SpotFor(KnownUnit mine, HexCoord cell)
        {
            if (_build.HasValue) return _view.SpotToBuild(mine, _build.Value, cell);
            KnownUnit enemy = _view.UnitOn(cell);
            if (enemy != null) return enemy.Own == null ? _view.SpotAgainst(mine, enemy, Way(mine, enemy)) : null;
            KnownWork work = _view.WorkOn(cell);
            if (work != null) return work.FactionId != _player ? _view.SpotAgainst(mine, work) : null;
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
                    $"기질 {Words.Of(leader.Disposition)}" + (leader.Disposition == null ? "" : $"   주로 {Words.Usual(leader.Disposition)}"),
                },
            };
            if (unit.Profile.Tactics.Count > 0)
                card.Lines.Add("전법 " + string.Join(", ", unit.Profile.Tactics.Select(t => t.MinMorale > t.MoraleCost ? $"{t.Name}(기력 {t.MinMorale}부터)" : t.Name)));
            card.Lines.AddRange(Words.About(_view, unit.Profile.Branch));
            if (unit.Own == null && unit.Supply != Supply.None) card.Lines.Add(unit.Supply == Supply.Cut ? "보급이 끊겼습니다. 지닌 병량이 떨어지면 무너집니다." : "보급이 이어져 있습니다.");
            if (_view.Afloat(unit.Coord)) card.Lines.Insert(1, Words.Aboard(_view, unit));
            if (unit.Away != null) card.Lines.Insert(1, unit.Own == null ? $"부장 {Korean.Subject(unit.Away.Name)} 자리를 비웠습니다. 무엇을 하러 갔는지는 모릅니다."
                : $"부장 {Korean.Subject(unit.Away.Name)} 산길을 찾으러 나갔습니다. {unit.Own.ScoutBack}턴 뒤 돌아옵니다.");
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
            // 적을 고르는 동안에는 전장이 보이게 줄인다.
            bool brief = _target.HasValue;
            card.Powers.Add(("정신력", own.Spirit.ToString()));
            int lasts = own.Food / Combat.Upkeep(_view.Rules, unit.Troops, unit.Profile, unit.Supply);
            card.Lines.Add($"병량 {own.Food:N0}({lasts}턴)   굳게 지키면 피해 −{Words.Percent(Combat.HoldGuard(_view.Rules, unit))}");
            if (own.Line != null) card.Lines.Add(Words.Brief(own.Line));
            if (_view.CoveredBy(unit.Coord) is IShooter covering) card.Lines.Add(Words.Covered(_view, covering, unit));
            if (Combat.OnWall(_view, unit, unit.Coord)) card.Lines.Add($"성벽에 올라 {Combat.Reach(_view, unit, unit.Coord)}칸까지 쏘고 피해가 {_view.Rules.Siege.WallPower:0.#}배입니다.");
            if (unit.Bound) card.Lines.Add("발이 묶여 이번 턴은 이동하지 못합니다.");
            if (confused) card.Lines.Add("혼란에 빠져 이번 턴은 명령을 듣지 못합니다.");
            else if (own.Acted) card.Lines.Add("이번 턴의 행동을 마쳤습니다.");
            else if (own.Moved) card.Lines.Add(own.CanUndo ? "이동했습니다. 행동을 고르거나 이동을 취소하세요." : "이동했습니다. 행동을 고르세요.");
            AutoStep step = _plan.FirstOrDefault(s => s.UnitId == unit.Id);
            if (step != null) card.Lines.Add("→ 진행하면: " + step.Reason);

            card.Lines.Add(_battle.Responding == Responding.Ask && own.Order == null ? "공격받으면 그때 보고 고릅니다."
                : $"공격받으면 {Korean.Subject(unit.Commander.Name)} 알아서 대응합니다.");

            var acts = new List<Choice>();
            if (!own.Acted && !confused) acts.Add(new Choice { Text = own.Resting ? $"쉬기 (기력 +{Combat.RestGain(_view, unit)})" : "대기", Do = () => Act(UnitAction.Wait) });
            string tired = Combat.FocusError(_view.Rules, unit, own.Spirit);
            acts.Add(new Choice
            {
                Text = unit.Focused ? "집중하는 중" : $"집중 (정신력 {_view.Rules.Focus.Cost})", Chosen = unit.Focused, Blocked = unit.Focused ? "" : tired,
                Do = () => Do(_battle.Focus(unit.Id)),
            });
            if (own.Line != null) acts.Add(new Choice { Text = "보급로 보기", Do = () => Trace(unit.Id) });
            if (own.CanUndo) acts.Add(new Choice { Text = "이동 취소", Do = () => Undo(unit) });
            if (own.Order != null) acts.Add(new Choice { Text = "맡긴 일 취소", Do = () => Order(null) });
            card.Rows.Add((own.Order == null ? null : "맡긴 일: " + _view.Describe(own.Order), acts));
            List<Choice> works = own.Acted || confused || brief && _build == null ? new List<Choice>() : Enum.GetValues(typeof(WorkKind)).Cast<WorkKind>()
                .Select(kind => (Kind: kind, Left: _view.Stock(_player, kind))).Where(w => w.Left > 0).Select(w => new Choice
                {
                    Text = $"{Works.Name(w.Kind)} (남은 {w.Left})", Chosen = _build == w.Kind, Blocked = _view.Afloat(unit.Coord) ? "배 위에서는 짓지 못합니다." : null, Do = () =>
                    {
                        _build = _build == w.Kind ? (WorkKind?)null : w.Kind;
                        _target = null;
                        Show();
                    },
                }).ToList();
            if (works.Count > 0) card.Rows.Add((_build == null ? "옆 칸에 짓기" : _sites.Count > 0 ? "초록색 자리 가운데 지을 곳을 누르세요" : "이번 턴에 지을 수 있는 자리가 없습니다", works));
            if (!brief && _build == null && _war != null) AddRetreat(card, unit);
            if (!brief && _build == null && _view.TrailRumor && !confused && unit.Away == null && unit.Officers.Count > 1) AddScouts(card, unit);
            if (brief)
            {
                card.Face = null;
                card.Officers.Clear();
                card.Lines.RemoveRange(1, card.Lines.Count - 1);
                return card;
            }
            double change = _view.Rules.Focus.Hit;
            card.Rows.Add(($"집중하면 다음 내 차례까지 내 명중 +{Words.Percent(change)}, 적의 명중 −{Words.Percent(change)}. 굳게 지키면 피해도 더 줄어듭니다.", new List<Choice>()));
            return card;
        }

        /// <summary>산길을 찾으러 보낼 부장을 고르는 단추. 몇 턴이 걸리고 그동안 무엇을 잃는지 함께 보인다 (규칙서 RL-426).</summary>
        private void AddScouts(Card card, KnownUnit unit)
        {
            int reach = (int)_view.Rules.Trail.ScoutReach;
            card.Rows.Add((_scout ? $"부장을 보내 {reach}칸 안의 산(초록색)을 뒤집니다. 이동과 행동은 쓰지 않습니다." : null, new List<Choice>
            {
                new Choice
                {
                    Text = "산길 찾기", Chosen = _scout, Do = () =>
                    {
                        _scout = !_scout;
                        // 뒤질 산이 한눈에 들어오게 물러난다.
                        if (_scout) _rig.Look(Field.Center(unit.Coord), _rig.Goal.Yaw, Mathf.Max(_rig.Goal.Distance, 200));
                        Show();
                    },
                },
            }));
            if (!_scout) return;
            foreach (KnownOfficer officer in unit.Officers.Skip(1))
                card.Rows.Add(($"나간 동안 {Words.Without(unit, officer)}", new List<Choice>
                {
                    new Choice
                    {
                        Text = $"{officer.Name} 보내기 ({Trails.ScoutTurns(_view.Rules, officer.Stats)}턴)", Strong = true, Do = () =>
                        {
                            _scout = false;
                            Do(_battle.SendScout(unit.Id, officer.Id));
                        },
                    },
                }));
        }

        /// <summary>싸움터에서 물리는 단추. 잃을 병사와 돌아갈 곳을 보여 주고 한 번 더 묻는다 (규칙서 RL-439).</summary>
        private void AddRetreat(Card card, KnownUnit unit)
        {
            RetreatForecast retreat = _view.PreviewRetreat(unit);
            if (retreat.Error != null || !(_war.WayHome(_front, unit) is (WorldCity home, int turns))) return;
            void Ask(bool sure)
            {
                _leaving = sure;
                Show();
            }
            if (!_leaving)
            {
                card.Rows.Add((null, new List<Choice> { new Choice { Text = "물러나기", Do = () => Ask(true) } }));
                return;
            }
            bool last = _view.Units.Count(u => u.Own != null) == 1 && _view.Objective.AttackerId == _player;
            card.Rows.Add(($"싸움터를 떠나 {Korean.Toward(home.Name)} 돌아갑니다 ({turns}턴). " + (retreat.Loss > 0 ? $"맞닿은 적이 뒤쫓아 병사 {Korean.Object(retreat.Loss.ToString("N0"))} 잃습니다." : "쫓는 적이 없어 잃는 병사가 없습니다.")
                + (last ? " 마지막 부대라서 싸움을 그만두게 됩니다." : ""), new List<Choice>
            {
                new Choice { Text = "정말 물러나기", Strong = true, Do = () => Do(_battle.Withdraw(unit.Id)) },
                new Choice { Text = "그대로 싸우기", Do = () => Ask(false) },
            }));
        }

        private void Undo(KnownUnit unit)
        {
            Outcome outcome = _battle.UndoMove(unit.Id);
            if (outcome.Ok) _director.PutBack(unit.Id, _battle.ViewFor(_player).Unit(unit.Id).Coord);
            Do(outcome);
        }

        /// <summary>그 자리에 지으면 어떻게 되는지 보여 주고 짓기를 묻는다 (규칙서 RL-416).</summary>
        private Card BuildCard(KnownUnit mine, WorkKind kind, HexCoord cell)
        {
            bool tower = kind == WorkKind.Tower;
            string error = Works.SiteError(_view, mine, kind, cell);
            HexCoord? spot = _view.SpotToBuild(mine, kind, cell);
            string name = !tower && _view.NarrowAt(cell) is Narrow narrow ? $"{narrow.Name} 앞에 쇠사슬 치기" : Works.Name(kind) + (tower ? " 짓기" : " 치기");
            var card = new Card { Title = name, Accent = ColorOf(_player) };
            card.Lines.AddRange(Words.About(_view, kind));
            if (error == null)
            {
                int most = (int)(tower ? _view.Rules.Works.TowerDefense : _view.Rules.Works.ChainDefense);
                card.Forecast.Add($"다음 내 차례에 다 지어집니다. 그때까지는 내구가 {most * _view.Rules.Works.Unfinished:N0}이고, 다 지으면 {most:N0}입니다.");
                if (tower) card.Forecast.Add("붉은 빗금을 그은 칸에 화살이 닿습니다.");
                if (spot.HasValue) AddToll(card, mine, spot.Value);
            }
            card.Rows.Add(("이번 턴에 바로", new List<Choice>
            {
                new Choice
                {
                    Text = (spot.HasValue && spot != mine.Coord ? "다가가서 " : "") + (tower ? "짓기" : "치기"), Strong = true,
                    Blocked = error ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."), Do = () => Strike(spot.Value, UnitAction.Build(kind, cell)),
                },
                new Choice { Text = "그만두기", Do = () =>
                {
                    _build = null;
                    _target = null;
                    Show();
                } },
            }));
            return card;
        }

        private Card WorkCard(KnownUnit mine, KnownWork work)
        {
            var card = new Card { Title = Works.Name(work.Kind), Accent = ColorOf(work.FactionId), Lines = { Words.State(work, NameOf(work.FactionId)) } };
            card.Lines.AddRange(Words.About(_view, work.Kind));
            if (mine == null || work.FactionId == _player) return card;
            string busy = mine.Composure == Composure.Confused ? "혼란에 빠졌습니다." : mine.Own.Acted ? "이미 행동했습니다." : null;
            HexCoord? spot = busy == null ? _view.SpotAgainst(mine, work) : null;
            string verb = work.Kind == WorkKind.Chain ? "끊기" : "부수기";
            if (spot.HasValue)
            {
                FactionView there = _view.WithUnitAt(mine.Id, spot.Value);
                int damage = Works.Raze(there, there.Unit(mine.Id), work);
                AddToll(card, mine, spot.Value);
                card.Forecast.Add(damage >= work.Defense ? $"한 번에 {(work.Kind == WorkKind.Chain ? "끊깁니다" : "무너집니다")}!" : $"내구 −{damage:N0}. {work.Defense - damage:N0} 남습니다. 반격은 없습니다.");
            }
            card.Rows.Add(("이번 턴에 바로", new List<Choice>
            {
                new Choice
                {
                    Text = (spot.HasValue && spot != mine.Coord ? "다가가서 " : "") + verb, Strong = true, Blocked = busy ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."),
                    Do = () => Strike(spot.Value, UnitAction.Raze(work.Id)),
                },
            }));
            return card;
        }

        private Card TargetCard(KnownUnit mine, HexCoord cell)
        {
            if (mine != null && _build.HasValue) return BuildCard(mine, _build.Value, cell);
            if (_view.WorkOn(cell) is KnownWork work) return WorkCard(mine, work);
            KnownUnit enemy = _view.UnitOn(cell);
            KnownCastle castle = _view.CastleOn(cell);
            Card card = enemy != null ? UnitCard(enemy) : castle != null ? new Card
            {
                Title = castle.Title(), Accent = ColorOf(castle.FactionId),
                Lines = { $"{NameOf(castle.FactionId)}   수비병 {castle.Troops:N0}   성벽 {castle.Defense:N0} / {castle.MaxDefense:N0}" },
            } : new Card { Title = Words.Of(_view.Map[cell]), Accent = Hud.Dim };
            if (castle != null) card.Lines.AddRange(Words.About(_view, castle));
            else if (enemy == null) card.Lines.AddRange(Words.About(_view, _view.Map[cell]));
            if (enemy == null && castle == null && _view.Trails.FirstOrDefault(t => t.Cells.Contains(cell)) is Trail trail) card.Title = trail.Name;
            if (enemy == null && _view.NarrowAt(cell) is Narrow narrow) card.Lines.Add($"{narrow.Name} 앞의 물목입니다. 쇠사슬로 막을 수 있습니다.");
            if (mine == null) return card;

            var acts = new List<Choice>();
            string busy = mine.Composure == Composure.Confused ? "혼란에 빠졌습니다." : mine.Own.Acted ? "이미 행동했습니다." : null;
            if (enemy != null)
            {
                Tactic way = Way(mine, enemy);
                if (busy == null && mine.Profile.Tactics.Count > 0)
                {
                    Choice Method(Tactic t) => new Choice
                    {
                        Text = t == null ? "보통 공격" : Words.Cost(t, Combat.TacticCost(mine, t)), Chosen = way == t,
                        Blocked = t == null ? null : TacticError(mine, enemy, t), Do = () =>
                        {
                            _way = t?.Id;
                            Show();
                        },
                    };
                    card.Ways.Add(("공격 방법", mine.Profile.Tactics.Prepend(null).Select(Method).Concat(mine.Profile.Locked.Select(t => new Choice
                    {
                        Text = t.Name, Blocked = $"{Words.Of(t.Branch)} 적성이 {t.Aptitude} 이상인 장수가 있어야 합니다.",
                    })).ToList()));
                    if (way != null) card.Ways.Add((way.Summary, new List<Choice>()));
                }
                HexCoord? spot = busy == null ? _view.SpotAgainst(mine, enemy, way) : null;
                if (spot.HasValue)
                {
                    FactionView there = _view.WithUnitAt(mine.Id, spot.Value);
                    IReadOnlyList<AttackForecast> forecasts = there.PreviewAttack(there.Unit(mine.Id), enemy, way);
                    card.Table.AddRange(Words.Table(forecasts));
                    card.Forecast.AddRange(Words.Notes(_view, forecasts));
                    AddToll(card, mine, spot.Value);
                }
                acts.Add(new Choice
                {
                    Text = (spot.HasValue && spot != mine.Coord ? "다가가서 " : "") + (way?.Name ?? "공격"), Strong = true, Blocked = busy ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."),
                    Do = () => Strike(spot.Value, UnitAction.Attack(enemy.Id, way?.Id)),
                });
                string error = busy ?? Combat.ConfuseError(_view, mine, enemy);
                ConfuseForecast trick = _view.PreviewConfuse(mine, enemy);
                acts.Add(new Choice
                {
                    Text = error == null ? $"혼란 계략 {Words.Percent(trick.Chance)} (기력 {trick.MoraleCost})" : "혼란 계략", Blocked = error,
                    Do = () => Act(UnitAction.Confuse(enemy.Id)),
                });
            }
            else if (castle != null && castle.FactionId != _player)
            {
                HexCoord? spot = busy == null ? _view.SpotAgainst(mine, castle) : null;
                if (spot.HasValue)
                {
                    FactionView there = _view.WithUnitAt(mine.Id, spot.Value);
                    card.Forecast.AddRange(Words.Of(there.PreviewSiege(there.Unit(mine.Id), castle)));
                    AddToll(card, mine, spot.Value);
                    if (there.CoveredBy(spot.Value) is IShooter covering) card.Forecast.Add(Words.Covered(there, covering, there.Unit(mine.Id)));
                }
                acts.Add(new Choice
                {
                    Text = spot.HasValue && spot != mine.Coord ? "다가가서 공성" : "공성", Strong = true, Blocked = busy ?? (spot.HasValue ? null : "이번 턴에는 닿지 않습니다."),
                    Do = () => Strike(spot.Value, UnitAction.Siege(castle.Id)),
                });
            }
            else if (castle != null)
                acts.Add(new Choice
                {
                    Text = $"들어가기 (수비병 +{mine.Troops:N0})", Blocked = busy ?? (Battlefields.Distance(mine.Coord, castle) <= 1 ? null : "바로 옆 칸에서만 됩니다."),
                    Do = () => Act(UnitAction.Enter(castle.Id)),
                });
            else if (enemy == null && CanMove(mine) && _view.TrailSteps(mine, cell) > 0)
            {
                AddToll(card, mine, cell);
                acts.Add(new Choice { Text = "이동", Strong = true, Do = () =>
                {
                    _target = null;
                    Do(_battle.Move(mine.Id, cell));
                } });
            }
            if (acts.Count > 0) card.Rows.Add(("이번 턴에 바로", acts));
            if (enemy == null && castle == null && !_view.Leads(mine, cell)) return card;
            var orders = new List<Order> { _view.OrderFor(cell) };
            if (castle != null && castle.FactionId == _player) orders.Insert(0, Core.Order.Guard(castle.Id));
            string now = mine.Own.Order == null ? null : _view.Describe(mine.Own.Order);
            card.Rows.Add(("여러 턴 맡기기 — [진행]할 때마다 스스로 움직입니다",
                orders.Select(o => new Choice { Text = Words.Of(o.Kind), Chosen = _view.Describe(o) == now, Do = () => Order(o) }).ToList()));
            return card;
        }

        /// <summary>그 자리로 가면서 산길을 지나면 잃을 것을 적는다.</summary>
        private void AddToll(Card card, KnownUnit mine, HexCoord spot)
        {
            int steps = _view.TrailSteps(mine, spot);
            if (steps > 0) card.Forecast.Add(Words.Toll(_view, mine, steps));
        }

        /// <summary>시험과 화면 찍기에서 장수 이름으로 부대를 찾는다.</summary>
        public KnownUnit Find(string officerId) => _view.Units.FirstOrDefault(u => u.Commander.Id == officerId);

        /// <summary>밖에서 전장이 바뀐 것을 화면에 맞춘다.</summary>
        internal void Renew() => Refresh();

        /// <summary>화면 찍기에서 내 부대 모두에게 거점으로 진격하라고 맡긴다.</summary>
        internal void Charge()
        {
            HexCoord goal = _view.Castle(_view.Objective.CastleId).Coord;
            foreach (KnownUnit unit in _view.Units.Where(u => u.Own != null)) _battle.SetOrder(unit.Id, _view.OrderFor(goal));
            _battle.Responding = Responding.Officer;
            Refresh();
        }
    }
}
