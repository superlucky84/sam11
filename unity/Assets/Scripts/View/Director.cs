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
            public string Name, FactionId, Branch;
            public HexCoord Cell;
            public int Facing, MaxTroops;
            public bool Focused;
        }

        private readonly Scenario _scenario;
        private readonly Ground _ground;
        private readonly Hud _hud;
        private readonly CameraRig _rig;
        private readonly Camera _camera;
        private readonly Arrows _arrows = new Arrows();
        private readonly Dictionary<string, Actor> _actors = new Dictionary<string, Actor>();
        private readonly List<Squad> _leaving = new List<Squad>();
        private readonly Dictionary<string, Plate> _castlePlates = new Dictionary<string, Plate>();

        public int Soldiers => _actors.Values.Sum(a => a.Squad.Count);

        public Director(Scenario scenario, Ground ground, Art art, Hud hud, CameraRig rig, Camera camera, float density)
        {
            _scenario = scenario;
            _ground = ground;
            _hud = hud;
            _rig = rig;
            _camera = camera;
            var motion = new SoldierMotion();
            Material soldier = Art.Load("Soldier"), cloth = Art.Load("Banner");
            soldier.SetTexture("_Bones", motion.Texture);
            foreach (UnitSetup unit in scenario.Units)
            {
                Faction faction = scenario.Factions.First(f => f.Id == unit.FactionId);
                var squad = new Squad(unit, faction, ground, motion, art, soldier, cloth, density);
                squad.Move(Field.Center(unit.Coord), Field.Yaw(unit.Facing), true);
                _actors[unit.Id] = new Actor
                {
                    Squad = squad, Name = unit.Commander.Name, FactionId = unit.FactionId, Branch = Words.Of(unit.Branch), Cell = unit.Coord,
                    Facing = unit.Facing, MaxTroops = unit.Troops,
                    Plate = hud.AddPlate(unit.Id, unit.Commander.Name, Field.Parse(faction.AccentColor), Art.Portrait(unit.Commander.PortraitKey),
                        () => ground.On(squad.Centre.x, squad.Centre.z) + Vector3.up * 7.2f),
                };
            }
            foreach (City city in scenario.Cities)
            {
                Vector3 top = Field.Center(city.Coord) + Vector3.up * 19;
                Color color = Field.Parse(scenario.Factions.First(f => f.Id == city.FactionId).AccentColor);
                _castlePlates[city.Id] = hud.AddPlate(city.Id, city.Name, color, null, () => top);
            }
            Settle();
        }

        /// <summary>이름표를 지금 아는 정보로 맞춘다.</summary>
        public void Refresh(FactionView view)
        {
            foreach (KnownUnit unit in view.Units)
            {
                _actors[unit.Id].Focused = unit.Focused;
                string tag = null;
                Color color = Hud.Dim;
                if (unit.Composure == Composure.Confused) (tag, color) = ("혼란", Hud.Red);
                else if (unit.Focused) (tag, color) = ("집중", Hud.Blue);
                else if (unit.Own != null && view.ActiveFactionId == view.FactionId)
                    (tag, color) = unit.Own.Duty == Duty.Commanded ? ("명령함", Hud.Dim) : unit.Own.Duty == Duty.Auto ? ("자동", Hud.Green) : ("대기", Hud.Gold);
                _actors[unit.Id].Plate.Show($"{Words.Of(unit.Profile.Branch)} {unit.Troops:N0} · 기력 {unit.Morale}", (float)unit.Troops / unit.MaxTroops, tag, color);
            }
            foreach (KnownCastle castle in view.Castles) ShowCastle(castle.Id, castle.Troops, castle.Defense, castle.MaxDefense);
        }

        private void ShowTroops(Actor actor, int troops) =>
            actor.Plate.Show($"{actor.Branch} {troops:N0}", (float)troops / actor.MaxTroops, actor.Focused ? "집중" : null, Hud.Blue);

        private void ShowCastle(string id, int troops, int defense, int most) =>
            _castlePlates[id].Show($"수비병 {troops:N0} · 성벽 {defense:N0}", (float)defense / most, null, Hud.Dim);

        public void Update()
        {
            foreach (Actor actor in _actors.Values) actor.Squad.Update(Time.deltaTime);
            foreach (Squad squad in _leaving) squad.Update(Time.deltaTime);
        }

        public void Draw(Vector3 eye)
        {
            foreach (Actor actor in _actors.Values) actor.Squad.Draw(eye);
            foreach (Squad squad in _leaving) squad.Draw(eye);
            _arrows.Draw();
        }

        // ── 재생 ─────────────────────────────

        public IEnumerator Play(IReadOnlyList<BattleEvent> events)
        {
            foreach (BattleEvent e in events)
            {
                if (e.Text != null) _hud.Log(e.Text, e is UnitRouted || e is CastleFell ? Hud.Red : e is Told ? Hud.Blue : (Color?)null);
                switch (e)
                {
                    case UnitMoved move: yield return March(_actors[move.UnitId], move.Path); break;
                    case UnitAttacked attack: yield return Fight(attack); break;
                    case CastleAttacked siege: yield return Siege(siege); break;
                    case CastleFell fall:
                        Faction owner = _scenario.Factions.First(f => f.Id == fall.FactionId);
                        _castlePlates[fall.CastleId].Own(Field.Parse(owner.AccentColor));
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
                        calm.Focused = true;
                        calm.Plate.Mark("집중", Hud.Blue);
                        yield return new WaitForSeconds(.6f);
                        break;
                    case UnitConfused confused:
                        _hud.Rise(Above(_actors[confused.UnitId]), "혼란!", Hud.Red, 26);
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
                    case TurnBegan turn:
                        _hud.Notice($"{turn.Turn}턴 · {_scenario.Factions.First(f => f.Id == turn.FactionId).Name} 차례");
                        yield return new WaitForSeconds(.5f);
                        break;
                }
            }
            Settle();
        }

        private Vector3 Above(Actor actor) => _ground.On(actor.Squad.Centre.x, actor.Squad.Centre.z) + Vector3.up * 7.2f;
        private Vector3 CastleTop(string id) => Field.Center(_scenario.Cities.First(c => c.Id == id).Coord) + Vector3.up * 14;

        private void Remove(string id)
        {
            _hud.RemovePlate(id);
            _leaving.Add(_actors[id].Squad);
            _actors.Remove(id);
        }

        private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z);

        private static void Face(Actor actor, HexCoord cell)
        {
            int direction = Hex.DirectionIndex(actor.Cell, cell);
            if (direction >= 0) actor.Facing = direction;
            Vector3 centre = Field.Center(actor.Cell);
            actor.Squad.Move(centre, YawTo(centre, Field.Center(cell)));
        }

        /// <summary>이동을 취소한 부대를 원래 자리로 돌려보낸다.</summary>
        public void PutBack(string unitId, HexCoord cell)
        {
            _actors[unitId].Cell = cell;
            Settle();
        }

        private IEnumerator March(Actor actor, IReadOnlyList<HexCoord> path)
        {
            _rig.Reveal(Field.Center(path[path.Count - 1]), _camera);
            actor.Squad.Pose(Act.Idle, Act.Idle, 0, 0);
            Vector3 at = actor.Squad.Centre;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 next = Field.Center(path[i]);
                float yaw = YawTo(Field.Center(path[i - 1]), next);
                while (at != next)
                {
                    at = Vector3.MoveTowards(at, next, actor.Squad.Speed * Time.deltaTime);
                    actor.Squad.Move(at, yaw);
                    yield return null;
                }
            }
            actor.Cell = path[path.Count - 1];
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
            bool near = Hex.Distance(a.Cell, d.Cell) == 1, shoot = a.Branch == Words.Of(Branch.Bow);
            _hud.Rise(Above(d), e.Response.HasValue ? Words.Of(e.Response.Value) : "대응 못 함", Hud.Blue, 18);
            Strike(a, near && !shoot);
            if (e.Countered) Strike(d, near && d.Branch != Words.Of(Branch.Bow));
            else d.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            yield return new WaitForSeconds(shoot ? .35f : .8f);
            List<Vector3> aim = d.Squad.Places();
            if (e.YieldedTo.HasValue)
            {
                d.Cell = e.YieldedTo.Value;
                d.Squad.Move(Field.Center(d.Cell), YawTo(Field.Center(d.Cell), a.Squad.Centre));
            }
            if (shoot) yield return new WaitForSeconds(_arrows.Volley(a.Squad.Places(), aim) - .2f);

            if (e.Hit)
            {
                d.Squad.Shrink(e.DefenderTroops);
                ShowTroops(d, e.DefenderTroops);
                _hud.Rise(Above(d), (e.Crit ? "회심! " : "") + $"−{e.Damage:N0}", e.Crit ? Hud.Gold : Hud.Red, e.Crit ? 30 : 24);
            }
            else _hud.Rise(Above(d), "빗나감", Hud.Paper, 26);
            yield return new WaitForSeconds(.45f);
            if (e.Countered)
            {
                if (d.Branch == Words.Of(Branch.Bow)) yield return new WaitForSeconds(_arrows.Volley(d.Squad.Places(), a.Squad.Places()) - .2f);
                a.Squad.Shrink(e.AttackerTroops);
                ShowTroops(a, e.AttackerTroops);
                _hud.Rise(Above(a), e.CounterDamage > 0 ? $"반격 −{e.CounterDamage:N0}" : "반격 빗나감", e.CounterDamage > 0 ? Hud.Red : Hud.Paper, 20);
            }
            yield return new WaitForSeconds(.75f);
            a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            d.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
        }

        /// <summary>가까이 붙는 병과는 앞으로 나가 부딪치고, 노병은 제자리에서 쏜다.</summary>
        private static void Strike(Actor actor, bool close)
        {
            bool all = actor.Squad.Horse || !close;
            actor.Squad.Pose(Act.Guard, Act.Attack, all ? 99 : 3, close ? actor.Squad.Horse ? 2.6f : 3.2f : 0);
        }

        private IEnumerator Siege(CastleAttacked e)
        {
            Actor a = _actors[e.AttackerId];
            City city = _scenario.Cities.First(c => c.Id == e.CastleId);
            HexCoord wall = city.Footprint.OrderBy(c => Hex.Distance(a.Cell, c)).First();
            _rig.Reveal(a.Squad.Centre, _camera);
            Face(a, wall);
            bool shoot = a.Branch == Words.Of(Branch.Bow);
            a.Squad.Pose(Act.Guard, Act.Attack, 99, shoot ? 0 : 2);
            List<Vector3> battlement = Enumerable.Range(0, 24)
                .Select(i => Vector3.Lerp(Field.Center(wall), Field.Center(a.Cell), .3f) + Vector3.up * 5.5f + Quaternion.Euler(0, i * 15, 0) * Vector3.forward * (i % 4 + 1)).ToList();
            yield return new WaitForSeconds(.5f);
            if (shoot) yield return new WaitForSeconds(_arrows.Volley(a.Squad.Places(), battlement) - .2f);
            else yield return new WaitForSeconds(.5f);
            ShowCastle(e.CastleId, e.Garrison, e.Defense, city.MaxDefense);
            _hud.Rise(CastleTop(e.CastleId), $"성벽 −{e.WallDamage:N0}", Hud.Gold, 24);
            yield return new WaitForSeconds(.35f);
            _hud.Rise(CastleTop(e.CastleId) + Vector3.down * 4, $"수비병 −{e.TroopsDamage:N0}", Hud.Red, 20);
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
            Vector3 gate = Field.Center(_scenario.Cities.First(c => c.Id == e.CastleId).Coord), at = actor.Squad.Centre;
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

        /// <summary>싸움이 끝나면 붙어 있는 적을 마주 보고 겨눈다.</summary>
        private void Settle()
        {
            foreach (Actor actor in _actors.Values)
            {
                Actor enemy = new[] { 0, 1, 5, 2, 4, 3 }.Select(turn => Hex.Neighbor(actor.Cell, (actor.Facing + turn) % 6))
                    .Select(cell => _actors.Values.FirstOrDefault(a => a.Cell == cell && a.FactionId != actor.FactionId)).FirstOrDefault(a => a != null);
                if (enemy != null) Face(actor, enemy.Cell);
                else actor.Squad.Move(Field.Center(actor.Cell), Field.Yaw(actor.Facing));
                bool near = enemy != null && actor.Branch != Words.Of(Branch.Bow);
                actor.Squad.Pose(near ? Act.Guard : Act.Idle, near ? Act.Guard : Act.Idle, 0, near ? 1.2f : 0);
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
        }
    }
}
