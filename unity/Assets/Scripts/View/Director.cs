using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>엔진이 낸 사건을 차례로 움직여 보여 준다. 규칙은 계산하지 않는다 (DC-24).</summary>
    public sealed class Director : IDisposable
    {
        private sealed class Actor
        {
            public Squad Squad;
            public Plate Plate;
            public string Name, FactionId;
            public Branch Branch;
            public HexCoord Cell;
            public int Facing, MaxTroops;
            /// <summary>이름 옆의 글자와 부대 위의 표식으로 보이는 상태</summary>
            public readonly List<string> States = new List<string>();
            /// <summary>이 부대에서 본 장수의 이름. 나간 부장도 들어 있다.</summary>
            public Dictionary<string, string> Officers;
        }

        private readonly Scenario _scenario;
        private readonly Ground _ground;
        private readonly Hud _hud;
        private readonly CameraRig _rig;
        private readonly Camera _camera;
        private readonly Arrows _arrows = new Arrows();
        private readonly Marks _marks;
        private readonly Barriers _barriers;
        private readonly TrailPaths _trails;
        private readonly Dictionary<string, Actor> _actors = new Dictionary<string, Actor>();
        private readonly List<Squad> _leaving = new List<Squad>();
        private readonly Dictionary<string, Plate> _castlePlates = new Dictionary<string, Plate>();
        private readonly Dictionary<string, KnownWork> _works = new Dictionary<string, KnownWork>();
        private readonly Dictionary<string, string> _owners;     // 거점마다 지금의 주인
        private readonly Art _art;
        private readonly float _density;
        private readonly SoldierMotion _motion = new SoldierMotion();
        private readonly Material _soldier = Art.Load("Soldier"), _cloth = Art.Load("Banner");

        private readonly string _player;

        public int Soldiers => _actors.Values.Sum(a => a.Squad.Count);

        /// <param name="view">지금의 전장. 싸움의 한가운데에서 세울 수도 있다 (DC-54).</param>
        public Director(Scenario scenario, FactionView view, Ground ground, TrailPaths trails, Art art, Hud hud, CameraRig rig, Camera camera, float density)
        {
            _scenario = scenario;
            _player = view.FactionId;
            _ground = ground;
            _trails = trails;
            _hud = hud;
            _rig = rig;
            _camera = camera;
            _marks = new Marks(ground);
            _barriers = new Barriers(scenario, ground, art, hud);
            _owners = scenario.Strongholds.ToDictionary(s => s.Id, s => s.FactionId);
            _art = art;
            _density = density;
            _soldier.SetTexture("_Bones", _motion.Texture);
            foreach (KnownUnit unit in view.Units) Add(unit);
            foreach (Stronghold place in scenario.Strongholds)
            {
                Vector3 top = Field.Center(place.Coord) + Vector3.up * 19;
                Color color = Field.Parse(scenario.Factions.First(f => f.Id == place.FactionId).AccentColor);
                _castlePlates[place.Id] = hud.AddPlate(place.Id, place.Name, color, null, () => top);
                _castlePlates[place.Id].Own(color, place.FactionId != _player);
            }
            Settle();
        }

        /// <summary>부대를 전장에 세운다. 바라보는 쪽은 시나리오에 적힌 대로이고, 적히지 않았으면 적의 거점이거나 제 거점의 바깥이다.</summary>
        private Actor Add(KnownUnit unit)
        {
            Faction faction = _scenario.Factions.First(f => f.Id == unit.FactionId);
            Stronghold goal = _scenario.Strongholds.First();
            int facing = _scenario.Units.FirstOrDefault(u => u.Id == unit.Id)?.Facing
                ?? Enumerable.Range(0, 6).OrderBy(i => Hex.Distance(Hex.Neighbor(unit.Coord, i), goal.Coord) * (_owners[goal.Id] == unit.FactionId ? -1 : 1)).First();
            var squad = new Squad(unit.Id, unit.Profile.Branch, unit.Troops, faction, _ground, _motion, _art, _soldier, _cloth, _density);
            squad.Move(Field.Center(unit.Coord), Field.Yaw(facing), true);
            Actor actor = null;
            _actors[unit.Id] = actor = new Actor
            {
                Squad = squad, Name = unit.Commander.Name, FactionId = unit.FactionId, Branch = unit.Profile.Branch, Cell = unit.Coord, Facing = facing, MaxTroops = unit.MaxTroops,
                Officers = unit.Officers.Concat(unit.Away == null ? new KnownOfficer[0] : new[] { unit.Away }).ToDictionary(o => o.Id, o => o.Name),
                Plate = _hud.AddPlate(unit.Id, unit.Commander.Name, Field.Parse(faction.AccentColor), Art.Portrait(unit.Commander.PortraitKey),
                    () =>
                    {
                        Vector3 foot = squad.Foot;
                        return foot + Vector3.up * Marks.Clear(actor.States, foot, _camera.transform.position);
                    }),
            };
            actor.Plate.Own(Field.Parse(faction.AccentColor), unit.FactionId != _player);
            return actor;
        }

        /// <summary>이름표를 지금 아는 정보로 맞춘다.</summary>
        public void Refresh(FactionView view)
        {
            foreach (Trail trail in view.Trails) _trails.Show(trail);
            foreach (KnownUnit unit in view.Units)
            {
                if (!_actors.TryGetValue(unit.Id, out Actor actor)) actor = Add(unit);
                actor.States.Clear();
                if (unit.Composure == Composure.Confused) actor.States.Add(Marks.Confused);
                if (unit.Focused) actor.States.Add(Marks.Focused);
                if (unit.Bound) actor.States.Add(Marks.Bound);
                if (unit.Opened) actor.States.Add(Marks.Opened);
                string tag = null;
                Color color = Hud.Dim;
                if (actor.States.Count > 0) (tag, color) = Mark(actor);
                else if (unit.Own != null && view.ActiveFactionId == view.FactionId)
                    (tag, color) = unit.Own.Duty == Duty.Commanded ? ("명령함", Hud.Dim) : unit.Own.Duty == Duty.Auto ? ("자동", Hud.Green) : ("대기", Hud.Gold);
                else if (unit.Own == null && unit.Away != null) (tag, color) = ("부장 없음", Hud.Gold);
                actor.Plate.Show($"{Words.Of(unit.Profile.Branch)} {unit.Troops:N0} · 기력 {unit.Morale}", (float)unit.Troops / unit.MaxTroops, tag, color);
            }
            foreach (KnownCastle castle in view.Castles) ShowCastle(castle.Id, castle.Troops, castle.Defense, castle.MaxDefense);
            foreach (KnownWork work in view.Works) _barriers.Show(work);
        }

        private static (string, Color) Mark(Actor actor) => actor.States.Count == 0 ? (null, Hud.Dim)
            : (string.Join("·", actor.States), actor.States.All(s => s == Marks.Focused) ? Hud.Blue : Hud.Red);

        private static void AddState(Actor actor, string state)
        {
            if (!actor.States.Contains(state)) actor.States.Add(state);
            (string tag, Color color) = Mark(actor);
            actor.Plate.Mark(tag, color);
        }

        private void ShowTroops(Actor actor, int troops)
        {
            (string tag, Color color) = Mark(actor);
            actor.Plate.Show($"{Words.Of(actor.Branch)} {troops:N0}", (float)troops / actor.MaxTroops, tag, color);
        }

        private void ShowCastle(string id, int troops, int defense, int most) =>
            _castlePlates[id].Show($"수비병 {troops:N0} · 성벽 {defense:N0}", (float)defense / most, null, Hud.Dim);

        public void Update()
        {
            foreach (Actor actor in _actors.Values)
            {
                actor.Squad.Dazed = actor.States.Contains(Marks.Confused);
                actor.Squad.Update(Time.deltaTime);
            }
            foreach (Squad squad in _leaving) squad.Update(Time.deltaTime);
            _barriers.Update(Time.deltaTime);
        }

        public void Draw(Vector3 eye)
        {
            foreach (Actor actor in _actors.Values)
            {
                actor.Squad.Draw(eye);
                foreach (string state in actor.States) _marks.Add(state, actor.Squad.Foot, eye);
            }
            foreach (Squad squad in _leaving) squad.Draw(eye);
            _arrows.Draw();
            _marks.Draw();
        }

        // ── 재생 ─────────────────────────────

        public IEnumerator Play(IReadOnlyList<BattleEvent> events)
        {
            foreach (BattleEvent e in events)
            {
                if (e.Text != null) _hud.Log(e.Text, e is UnitRouted || e is CastleFell ? Hud.Red : e is Told ? Hud.Blue : (Color?)null);
                switch (e)
                {
                    case UnitMoved move: yield return March(move); break;
                    case UnitAttacked attack: yield return Fight(attack); break;
                    case CastleAttacked siege: yield return Siege(siege); break;
                    case ShotFired shot: yield return Shoot(shot); break;
                    case WorkBegun begun: yield return Begin(begun); break;
                    case WorkFinished finished:
                        _works[finished.Work.Id] = finished.Work;
                        _barriers.Show(finished.Work);
                        _hud.Rise(_barriers.Heart(finished.Work), "완성!", Hud.Gold, 24);
                        yield return new WaitForSeconds(.5f);
                        break;
                    case WorkHit hit: yield return Raze(hit); break;
                    case CastleFell fall:
                        Faction owner = _scenario.Factions.First(f => f.Id == fall.FactionId);
                        _owners[fall.CastleId] = fall.FactionId;
                        _castlePlates[fall.CastleId].Own(Field.Parse(owner.AccentColor), owner.Id != _player);
                        _hud.Rise(CastleTop(fall.CastleId), "함락!", Hud.Gold, 34);
                        yield return new WaitForSeconds(1.2f);
                        break;
                    case ConfusionTried trick:
                        Actor target = _actors[trick.TargetId];
                        Face(_actors[trick.CasterId], target.Cell);
                        _rig.Reveal(target.Squad.Centre, _camera);
                        if (!trick.Worked) _hud.Rise(Above(target), "속지 않음", Hud.Dim);
                        yield return new WaitForSeconds(.7f);
                        break;
                    case UnitFocused focused:
                        Actor calm = _actors[focused.UnitId];
                        _rig.Reveal(calm.Squad.Centre, _camera);
                        _hud.Rise(Above(calm), "집중!", Hud.Blue, 26);
                        AddState(calm, Marks.Focused);
                        yield return new WaitForSeconds(.6f);
                        break;
                    case UnitsRested rested:
                        foreach (KeyValuePair<string, int> gain in rested.Gains.Where(g => g.Value > 0))
                            _hud.Rise(Above(_actors[gain.Key]), $"기력 +{gain.Value}", Hud.Green, 15);
                        yield return new WaitForSeconds(.6f);
                        break;
                    case UnitConfused confused:
                        _hud.Rise(Above(_actors[confused.UnitId]), "혼란!", Hud.Red, 26);
                        AddState(_actors[confused.UnitId], Marks.Confused);
                        yield return new WaitForSeconds(.6f);
                        break;
                    case UnitStarved starved:
                        Actor hungry = _actors[starved.UnitId];
                        hungry.Squad.Shrink(starved.Troops);
                        ShowTroops(hungry, starved.Troops);
                        _hud.Rise(Above(hungry), $"병량 부족 −{starved.Loss:N0}", Hud.Gold, 18);
                        yield return new WaitForSeconds(.5f);
                        break;
                    case UnitRouted routed:
                        _hud.Rise(Above(_actors[routed.UnitId]), "무너짐", Hud.Red, 28);
                        _actors[routed.UnitId].Squad.Shrink(0);
                        Remove(routed.UnitId);
                        yield return new WaitForSeconds(.9f);
                        break;
                    case UnitEntered entered: yield return Enter(entered); break;
                    case UnitArrived arrived: yield return Arrive(arrived); break;
                    case UnitLeft left: yield return Leave(left); break;
                    case ScoutMoved scout:
                        Actor sender = _actors[scout.UnitId];
                        string officer = sender.Officers[scout.OfficerId];
                        _rig.Reveal(sender.Squad.Centre, _camera);
                        _hud.Rise(Above(sender), $"{officer} {(scout.Left ? "떠남" : "돌아옴")}", Hud.Gold, 24);
                        yield return new WaitForSeconds(.8f);
                        break;
                    case TrailFound found:
                        _trails.Show(found.Trail);
                        Vector3 middle = Field.Center(found.Trail.Cells[found.Trail.Cells.Count / 2]);
                        middle = _ground.On(middle.x, middle.z);
                        _rig.Reveal(middle, _camera);
                        _hud.Rise(middle + Vector3.up * 5, found.Trail.Name + "!", Hud.Gold, 30);
                        yield return new WaitForSeconds(1.4f);
                        break;
                    case TurnBegan turn:
                        _hud.Notice($"{turn.Turn}턴 · {_scenario.Factions.First(f => f.Id == turn.FactionId).Name} 차례");
                        yield return new WaitForSeconds(.5f);
                        break;
                }
            }
            Settle();
        }

        private static Vector3 Above(Actor actor) => actor.Squad.Foot + Vector3.up * 7.2f;
        private Stronghold Place(string id) => _scenario.Strongholds.First(s => s.Id == id);

        private Vector3 CastleTop(string id) => Field.Center(Place(id).Coord) + Vector3.up * 14;

        private void Remove(string id)
        {
            _hud.RemovePlate(id);
            _leaving.Add(_actors[id].Squad);
            _actors.Remove(id);
        }

        private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z);

        private static void Face(Actor actor, HexCoord cell)
        {
            Vector3 centre = Field.Center(actor.Cell);
            float yaw = YawTo(centre, Field.Center(cell));
            // 멀리 쏜 부대도 쏜 쪽을 보고 서 있게 가장 가까운 방향을 고른다.
            actor.Facing = Enumerable.Range(0, 6).OrderBy(i => Mathf.Abs(Mathf.DeltaAngle(Field.Yaw(i) * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg))).First();
            actor.Squad.Move(centre, yaw);
        }

        /// <summary>부대를 성벽과 마주 세우고, 맨 앞이 성벽에 닿을 때까지 나아갈 거리를 돌려준다.</summary>
        private static float Lean(Actor actor, Stronghold place)
        {
            if (place is Gate { IsPort: true })
            {
                Face(actor, place.Footprint.OrderBy(c => Hex.Distance(actor.Cell, c)).First());
                return 2;
            }
            Vector3 at = Field.Center(actor.Cell), wall = Wall(place, at);
            actor.Squad.Move(at, YawTo(at, wall));
            return Mathf.Max(0, Vector3.Distance(at, wall) - actor.Squad.Reach);
        }

        /// <summary>그 자리에서 가장 가까운 성벽의 겉. 성은 동서남북을 보는 네모꼴이고(art/city.py), 관문은 골짜기를 가로지르는 곧은 벽이다.</summary>
        private static Vector3 Wall(Stronghold place, Vector3 from)
        {
            const float half = 17.8f, along = 13, thick = 2;
            if (place is Gate gate)
            {
                var pass = new Ground.Pass(gate);
                float away = Vector3.Dot(from - pass.Middle, pass.Across);
                return from - pass.Across * (away - Mathf.Sign(away) * thick);
            }
            Vector3 middle = Field.Center(place.Coord), off = from - middle;
            bool side = Mathf.Abs(off.x) > Mathf.Abs(off.z);
            return middle + new Vector3(side ? Mathf.Sign(off.x) * half : Mathf.Clamp(off.x, -along, along), off.y, side ? Mathf.Clamp(off.z, -along, along) : Mathf.Sign(off.z) * half);
        }

        /// <summary>이동을 취소한 부대를 원래 자리로 돌려보낸다.</summary>
        public void PutBack(string unitId, HexCoord cell)
        {
            _actors[unitId].Cell = cell;
            _actors[unitId].Squad.Width = Room(cell);
            Settle();
        }

        /// <summary>그 칸에 선 부대의 너비. 산길에서는 줄지어 선다.</summary>
        private float Room(HexCoord cell) => _trails.Has(cell) ? .45f : 1;

        private IEnumerator March(UnitMoved move)
        {
            Actor actor = _actors[move.UnitId];
            IReadOnlyList<HexCoord> path = move.Path;
            _rig.Reveal(Field.Center(path[path.Count - 1]), _camera);
            actor.Squad.Pose(Act.Idle, Act.Idle, 0, 0);
            Vector3 at = actor.Squad.Centre;
            // 관문을 지날 때는 어느 칸으로 들어서든 가운데의 문으로 줄지어 지난다.
            Gate gate = _scenario.Gates.FirstOrDefault(g => path.Any(g.Footprint.Contains));
            Vector3 Through(HexCoord c) => gate != null && gate.Footprint.Contains(c) ? Field.Center(gate.Coord) : Field.Center(c);
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 from = at, next = Through(path[i]);
                float yaw = from == next ? 0 : YawTo(from, next), narrow = actor.Squad.Width, whole = Vector3.Distance(from, next);
                while (at != next)
                {
                    at = Vector3.MoveTowards(at, next, actor.Squad.Speed * (_trails.Has(path[i]) ? .6f : 1) * Time.deltaTime);
                    actor.Squad.Width = Mathf.Lerp(Room(path[i]), narrow, Vector3.Distance(at, next) / whole);
                    if (gate != null) actor.Squad.Width = Mathf.Lerp(.25f, 1, Mathf.InverseLerp(5, 15, Vector3.Distance(at, Field.Center(gate.Coord))));
                    actor.Squad.Move(at, yaw);
                    yield return null;
                }
            }
            actor.Cell = path[path.Count - 1];
            actor.Squad.Width = Room(actor.Cell);
            if (move.Loss > 0)
            {
                actor.Squad.Shrink(move.Troops);
                ShowTroops(actor, move.Troops);
                _hud.Rise(Above(actor), $"산길 −{move.Loss:N0} · 기력 −{move.MoraleLoss}", Hud.Gold, 20);
                yield return new WaitForSeconds(.4f);
            }
            actor.Facing = Hex.DirectionIndex(path[path.Count - 2], actor.Cell);
            yield return new WaitForSeconds(.35f);
        }

        /// <summary>싸우기 직전의 두 부대를 마주 세우고 비춘다.</summary>
        public void Confront(string attackerId, string defenderId)
        {
            Actor a = _actors[attackerId], d = _actors[defenderId];
            _rig.Reveal((a.Squad.Centre + d.Squad.Centre) / 2, _camera);
            Face(a, d.Cell);
            Face(d, a.Cell);
        }

        private IEnumerator Fight(UnitAttacked e)
        {
            Actor a = _actors[e.AttackerId], d = _actors[e.DefenderId];
            Confront(e.AttackerId, e.DefenderId);
            if (e.Tactic != null)
            {
                _hud.Rise(Above(a), e.Tactic.Name + "!", Hud.Gold, e.Tactic.OfficerId == null ? 28 : 38);
                yield return new WaitForSeconds(.75f);
            }
            bool near = Hex.Distance(a.Cell, d.Cell) == 1, shoot = a.Branch.Shoots();
            _hud.Rise(Above(d), e.Response.HasValue ? Words.Of(e.Response.Value) : "대응 못 함", Hud.Blue, 18);
            Strike(a, near && !shoot);
            if (e.Countered) Strike(d, near && !d.Branch.Shoots());
            else d.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            yield return new WaitForSeconds(shoot ? .35f : .8f);
            List<Vector3> aim = d.Squad.Places();
            if (e.YieldedTo.HasValue)
            {
                d.Cell = e.YieldedTo.Value;
                d.Squad.Width = Room(d.Cell);
                d.Squad.Move(Field.Center(d.Cell), YawTo(Field.Center(d.Cell), a.Squad.Centre));
            }
            if (shoot) yield return new WaitForSeconds(_arrows.Volley(a.Squad.Archers(), aim) - .2f);

            if (e.Hit)
            {
                d.Squad.Shrink(e.DefenderTroops);
                ShowTroops(d, e.DefenderTroops);
                _hud.Rise(Above(d), (e.Crit ? "회심! " : "") + $"−{e.Damage:N0}", e.Crit ? Hud.Gold : Hud.Red, e.Crit ? 30 : 24);
                if (e.Tactic != null) yield return Suffer(e, a, d);
            }
            else _hud.Rise(Above(d), "빗나감", Hud.Paper, 26);
            yield return new WaitForSeconds(.45f);
            if (e.Countered)
            {
                if (d.Branch.Shoots()) yield return new WaitForSeconds(_arrows.Volley(d.Squad.Archers(), a.Squad.Places()) - .2f);
                a.Squad.Shrink(e.AttackerTroops);
                ShowTroops(a, e.AttackerTroops);
                _hud.Rise(Above(a), e.CounterDamage > 0 ? $"반격 −{e.CounterDamage:N0}" : "반격 빗나감", e.CounterDamage > 0 ? Hud.Red : Hud.Paper, 20);
            }
            yield return new WaitForSeconds(.75f);
            a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            d.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
        }

        /// <summary>맞은 전법의 효과를 보여 준다.</summary>
        private IEnumerator Suffer(UnitAttacked e, Actor a, Actor d)
        {
            var effects = new List<string>();
            if (e.PushedTo.HasValue)
            {
                effects.Add("밀려남");
                d.Cell = e.PushedTo.Value;
                d.Squad.Width = Room(d.Cell);
                d.Squad.Move(Field.Center(d.Cell), YawTo(Field.Center(d.Cell), a.Squad.Centre));
            }
            if (e.FollowedTo.HasValue)
            {
                a.Cell = e.FollowedTo.Value;
                a.Squad.Width = Room(a.Cell);
                a.Squad.Move(Field.Center(a.Cell), YawTo(Field.Center(a.Cell), Field.Center(d.Cell)));
            }
            if (e.Crushed) effects.Add("부딪힘");
            if (e.Tactic.Bind && e.Bound)
            {
                effects.Add("발이 묶임");
                AddState(d, Marks.Bound);
            }
            if (e.Tactic.Open && e.Opened)
            {
                effects.Add("틈");
                AddState(d, Marks.Opened);
            }
            if (e.Shock > 0) effects.Add($"기력 −{e.Shock}");
            if (effects.Count == 0) yield break;
            yield return new WaitForSeconds(.55f);
            _hud.Rise(Above(d) + Vector3.down * 3, string.Join(" · ", effects), Hud.Gold, 18);
            foreach (string id in e.Awed) _hud.Rise(Above(_actors[id]), $"겁먹음 · 기력 −{e.Tactic.Awe}", Hud.Gold, 15);
        }

        /// <summary>가까이 붙는 병과는 앞으로 나가 부딪치고, 노병은 제자리에서 쏜다.</summary>
        private static void Strike(Actor actor, bool close)
        {
            bool all = actor.Squad.Horse || !close;
            actor.Squad.Pose(Act.Guard, Act.Attack, all ? 99 : 3, close ? actor.Squad.Horse ? 2.6f : 3.2f : 0);
        }

        /// <summary>성벽 위에서 활을 쏘는 자리들</summary>
        private static List<Vector3> Battlement(HexCoord wall, HexCoord toward) => Enumerable.Range(0, 24).Select(i =>
            Vector3.Lerp(Field.Center(wall), Field.Center(toward), .3f / Hex.Distance(wall, toward))
            + Vector3.up * 5.5f + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * (i % 4 + 1)).ToList();

        /// <summary>성이나 화살탑이 다가온 부대를 쏜다 (규칙서 RL-403, RL-417).</summary>
        private IEnumerator Shoot(ShotFired e)
        {
            Actor target = _actors[e.TargetId];
            bool tower = _works.TryGetValue(e.ShooterId, out KnownWork work);
            HexCoord wall = tower ? work.Cells[0] : Place(e.ShooterId).Footprint.OrderBy(c => Hex.Distance(target.Cell, c)).First();
            _rig.Uncover(Field.Center(wall) + Vector3.forward * 12, target.Squad.Centre, _hud.FreeArea());
            _rig.Reveal(target.Squad.Centre, _camera);
            yield return new WaitForSeconds(.5f);
            _hud.Rise(tower ? _barriers.Heart(work) : CastleTop(e.ShooterId), "쏴라!", Hud.Gold, 26);
            yield return new WaitForSeconds(.45f);
            List<Vector3> battlement = tower ? _barriers.Archers(work) : Battlement(wall, target.Cell);
            _arrows.Volley(battlement, target.Squad.Places());
            yield return new WaitForSeconds(_arrows.Volley(battlement, target.Squad.Places()) - .1f);
            target.Squad.Shrink(e.TargetTroops);
            ShowTroops(target, e.TargetTroops);
            _hud.Rise(Above(target), $"−{e.Damage:N0}", Hud.Red, 24);
            yield return new WaitForSeconds(.6f);
        }

        private IEnumerator Begin(WorkBegun e)
        {
            Actor a = _actors[e.UnitId];
            _works[e.Work.Id] = e.Work;
            Face(a, e.Work.Cells.OrderBy(c => Hex.Distance(a.Cell, c)).First());
            _rig.Uncover(Field.Center(Barriers.Middle(e.Work)), a.Squad.Centre, _hud.FreeArea());
            _rig.Reveal(a.Squad.Centre, _camera);
            a.Squad.Pose(Act.Guard, Act.Attack, 99, 0);
            yield return new WaitForSeconds(.5f);
            _barriers.Show(e.Work);
            _hud.Rise(_barriers.Heart(e.Work), Works.Name(e.Work.Kind), Hud.Gold, 24);
            yield return new WaitForSeconds(1.1f);
            a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
        }

        private IEnumerator Raze(WorkHit e)
        {
            Actor a = _actors[e.AttackerId];
            HexCoord near = e.Work.Cells.OrderBy(c => Hex.Distance(a.Cell, c)).First();
            _rig.Uncover(Field.Center(near), a.Squad.Centre, _hud.FreeArea());
            _rig.Reveal(a.Squad.Centre, _camera);
            Face(a, near);
            bool shoot = a.Branch.Shoots() && Hex.Distance(a.Cell, near) > 1;
            a.Squad.Pose(Act.Guard, Act.Attack, 99, shoot ? 0 : 2);
            yield return new WaitForSeconds(.5f);
            if (shoot) yield return new WaitForSeconds(_arrows.Volley(a.Squad.Archers(), _barriers.Foot(e.Work)) - .2f);
            else yield return new WaitForSeconds(.5f);
            if (e.Work.Defense > 0)
            {
                _hud.Rise(_barriers.Heart(e.Work), $"−{e.Damage:N0}", Hud.Gold, 24);
                _barriers.Show(e.Work);
                _barriers.Shake(e.Work);
            }
            else
            {
                _works.Remove(e.Work.Id);
                _barriers.Fall(e.Work);
                _hud.Rise(_barriers.Heart(e.Work), e.Work.Kind == WorkKind.Chain ? "끊어짐!" : "무너짐!", Hud.Red, 28);
                yield return new WaitForSeconds(.8f);
            }
            yield return new WaitForSeconds(.7f);
            a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
        }

        private IEnumerator Siege(CastleAttacked e)
        {
            Actor a = _actors[e.AttackerId];
            Stronghold place = Place(e.CastleId);
            HexCoord wall = place.Footprint.OrderBy(c => Hex.Distance(a.Cell, c)).First();
            Face(a, wall);
            bool shoot = a.Branch.Shoots();
            _rig.Reveal(shoot ? (a.Squad.Centre + Field.Center(wall)) / 2 : a.Squad.Centre, _camera);
            Vector3 struck = Field.Center(wall) + Vector3.up * 13;
            a.Squad.Pose(Act.Guard, Act.Attack, 99, shoot ? 0 : Lean(a, place));
            List<Vector3> battlement = Battlement(wall, a.Cell);
            yield return new WaitForSeconds(.5f);
            if (shoot) yield return new WaitForSeconds(_arrows.Volley(a.Squad.Archers(), battlement) - .2f);
            else yield return new WaitForSeconds(.5f);
            ShowCastle(e.CastleId, e.Garrison, e.Defense, place.MaxDefense);
            _hud.Rise(struck, $"성벽 −{e.WallDamage:N0}", Hud.Gold, 24);
            yield return new WaitForSeconds(.35f);
            _hud.Rise(struck + Vector3.down * 4, $"수비병 −{e.TroopsDamage:N0}", Hud.Red, 20);
            if (e.CounterDamage > 0)
            {
                yield return new WaitForSeconds(_arrows.Volley(battlement, a.Squad.Places()) - .1f);
                a.Squad.Shrink(e.AttackerTroops);
                ShowTroops(a, e.AttackerTroops);
                _hud.Rise(Above(a), $"−{e.CounterDamage:N0}", Hud.Red, 20);
            }
            yield return new WaitForSeconds(.8f);
            a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
        }

        private IEnumerator Enter(UnitEntered e)
        {
            Actor actor = _actors[e.UnitId];
            Vector3 gate = Field.Center(Place(e.CastleId).Coord), at = actor.Squad.Centre;
            float yaw = YawTo(at, gate), until = Time.time + .7f;
            while (Time.time < until)
            {
                at = Vector3.MoveTowards(at, gate, actor.Squad.Speed * Time.deltaTime);
                actor.Squad.Move(at, yaw);
                yield return null;
            }
            _hud.RemovePlate(e.UnitId);
            _actors.Remove(e.UnitId);
            actor.Squad.Dispose();
        }

        /// <summary>지원군은 전장 밖에서 걸어 들어오고, 성문을 나선 부대는 성에서 나온다 (규칙서 RL-437, RL-456).</summary>
        private IEnumerator Arrive(UnitArrived e)
        {
            Actor actor = Add(e.Unit);
            const float Gate = 14, Outside = 34;
            Stronghold place = _scenario.Strongholds.First();
            bool mine = actor.FactionId == _player, sally = _owners[place.Id] == actor.FactionId && Hex.Distance(actor.Cell, place.Coord) < 5;
            Vector3 to = Field.Center(actor.Cell), middle = Field.Center(place.Coord), at = to + (to - middle).normalized * (sally ? -Gate : Outside);
            // 전국을 보고 있으면 시점을 빼앗지 않는다.
            if (!_rig.Away) _rig.Look(to, _rig.Goal.Yaw, Mathf.Clamp(_rig.Goal.Distance, 90, 170));
            float yaw = YawTo(at, to);
            actor.Squad.Move(at, yaw, true);
            _hud.Rise(to + Vector3.up * 9, (mine ? "" : "적 ") + (sally ? "출진!" : "지원군!"), mine ? Hud.Gold : Hud.Red, 34);
            while (at != to)
            {
                at = Vector3.MoveTowards(at, to, actor.Squad.Speed * .7f * Time.deltaTime);
                actor.Squad.Move(at, yaw);
                yield return null;
            }
            yield return new WaitForSeconds(.5f);
        }

        /// <summary>부대가 적을 등지고 싸움터를 떠난다 (규칙서 RL-439).</summary>
        private IEnumerator Leave(UnitLeft e)
        {
            Actor actor = _actors[e.UnitId];
            _rig.Reveal(actor.Squad.Centre, _camera);
            Vector3 at = actor.Squad.Centre, foe = _actors.Values.Where(a => a.FactionId != actor.FactionId).Select(a => a.Squad.Centre).Append(Field.Center(_scenario.Strongholds.First().Coord))
                .OrderBy(p => (p - at).sqrMagnitude).First();
            _hud.Rise(Above(actor), e.Loss > 0 ? $"물러남 −{e.Loss:N0}" : "물러남", e.Loss > 0 ? Hud.Red : Hud.Gold, 24);
            actor.Squad.Pose(Act.Idle, Act.Idle, 0, 0);
            Vector3 away = (at - foe).normalized;
            float until = Time.time + 1.3f;
            while (Time.time < until)
            {
                at += away * (actor.Squad.Speed * Time.deltaTime);
                actor.Squad.Move(at, YawTo(foe, at));
                yield return null;
            }
            _hud.RemovePlate(e.UnitId);
            _actors.Remove(e.UnitId);
            actor.Squad.Dispose();
        }

        /// <summary>싸움이 끝나면 붙어 있는 적을 마주 보고 겨눈다.</summary>
        private void Settle()
        {
            foreach (Actor actor in _actors.Values)
            {
                Actor enemy = new[] { 0, 1, 5, 2, 4, 3 }.Select(turn => Hex.Neighbor(actor.Cell, (actor.Facing + turn) % 6))
                    .Select(cell => _actors.Values.FirstOrDefault(a => a.Cell == cell && a.FactionId != actor.FactionId)).FirstOrDefault(a => a != null);
                if (enemy != null) Face(actor, enemy.Cell);
                else actor.Squad.Move(Field.Center(actor.Cell), Field.Yaw(actor.Facing));
                bool near = enemy != null && !actor.Branch.Shoots();
                // 충차는 물러서지 않고 성벽에 붙어 있는다.
                Stronghold wall = near || actor.Branch != Branch.Ram ? null
                    : _scenario.Strongholds.FirstOrDefault(s => _owners[s.Id] != actor.FactionId && s.Footprint.Any(c => Hex.Distance(c, actor.Cell) == 1));
                actor.Squad.Pose(near ? Act.Guard : Act.Idle, near ? Act.Guard : Act.Idle, 0, near ? 1.2f : wall != null ? Lean(actor, wall) : 0);
            }
            _leaving.RemoveAll(squad =>
            {
                if (!squad.Gone) return false;
                squad.Dispose();
                return true;
            });
        }

        public void Dispose()
        {
            foreach (Actor actor in _actors.Values) actor.Squad.Dispose();
            foreach (Squad squad in _leaving) squad.Dispose();
            _arrows.Dispose();
            _marks.Dispose();
        }
    }
}
