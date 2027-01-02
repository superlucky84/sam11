using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;

namespace Sam11.View
{
    /// <summary>전법의 몸짓 (DC-57). 전법의 이름이 아니라 병과와 효과로 고른다.</summary>
    public enum Manner { Charge, Cross, Shove, Skewer, Sweep, Hook, Whistle, Rain, Slash, Slip }

    /// <summary>전법을 쓰는 모습. 대열을 옮기고, 붓자국을 긋고, 부딪치는 순간 <see cref="Land"/>가 결과를 보인다.</summary>
    public sealed partial class Director
    {
        public static Manner MannerOf(Tactic tactic)
        {
            switch (tactic.Branch)
            {
                case Branch.Cavalry: return tactic.Shift == Shift.Pass ? Manner.Cross : Manner.Charge;
                case Branch.Spear: return tactic.Line > 0 ? Manner.Skewer : Manner.Shove;
                case Branch.Halberd: return tactic.Shift == Shift.Pull ? Manner.Hook : Manner.Sweep;
                case Branch.Bow: return tactic.Spread > 0 ? Manner.Rain : Manner.Whistle;
                default: return tactic.Shift == Shift.Swap ? Manner.Slip : Manner.Slash;
            }
        }

        private readonly Strokes _strokes = new Strokes();

        /// <summary>전법이 맞으면 그 칸의 부대가 어디로 가는지 화살표로 가리킨다.</summary>
        public void Guide(HexCoord from, HexCoord to, Paint paint)
        {
            Vector3 On(HexCoord c) => _ground.On(Field.Center(c).x, Field.Center(c).z) + Vector3.up * 2;
            _strokes.Guide(On(from), On(to), paint);
        }

        public void Unguide() => _strokes.Unguide();

        private static readonly WaitForSeconds Blink = new WaitForSeconds(.12f);

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z).normalized;

        private IEnumerator Maneuver(UnitAttacked e, Actor a, Actor d)
        {
            bool grand = e.Tactic.OfficerId != null;
            Paint paint = grand ? Paint.Gold : Paint.Ink;
            Vector3 from = Field.Center(a.Cell), to = Field.Center(d.Cell), ahead = (to - from).normalized, side = new Vector3(ahead.z, 0, -ahead.x);
            Vector3 Ground(Vector3 p, float up) => _ground.On(p.x, p.z) + Vector3.up * up;
            // 마주 선 두 대열의 앞줄 사이
            Vector3 front = Ground(to - ahead * Mathf.Min(6, d.Squad.Reach), 1.3f);
            float contact = Mathf.Max(3, Vector3.Distance(from, to) - a.Squad.Reach - d.Squad.Reach + 1.5f);
            int rows = grand ? 11 : 7;

            _hud.Rise(Above(a), e.Tactic.Name + "!", Hud.Gold, grand ? 38 : 28);
            d.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            a.Squad.Gait = Act.Rush;
            Manner manner = MannerOf(e.Tactic);
            if (manner != Manner.Charge && manner != Manner.Cross && manner != Manner.Whistle && manner != Manner.Rain) yield return new WaitForSeconds(.3f);

            switch (manner)
            {
                case Manner.Charge:
                case Manner.Cross:
                {
                    // 물러섰다가 한꺼번에 달려든다.
                    a.Squad.Gait = Act.March;
                    a.Squad.Backing = true;
                    if (grand) a.Squad.Perform(Act.First, 0);
                    else a.Squad.Pose(Act.Guard, Act.Guard, 0, -6);
                    yield return new WaitForSeconds(grand ? 1.05f : .6f);
                    a.Squad.Backing = false;
                    a.Squad.Gait = Act.Rush;
                    a.Squad.Pose(Act.Attack, Act.Attack, 99, contact + 1);
                    for (int i = 0; i < rows; i++)
                    {
                        Vector3 lane = side * ((i - (rows - 1) / 2f) * 11f / rows + Random.Range(-.4f, .4f)) + Vector3.up * Random.Range(.6f, 2.4f);
                        _strokes.Draw(Ground(from - ahead * Random.Range(4f, 9f), 0) + lane, Ground(to - ahead * 3, 0) + lane, Random.Range(.18f, .5f), i % 3 == 1 ? Paint.White : paint, 0, .4f, .75f, Random.Range(0, .12f));
                        _strokes.Draw(Ground(from + lane * .8f, .2f), Ground(from + lane * .8f - ahead * 5 + Vector3.up * 1.8f, 1.4f), .9f, Paint.Dust, 0, .8f, .9f, .1f + i * .02f);
                    }
                    yield return new WaitForSeconds(.3f);
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, grand ? 1.5f : 1);
                    if (e.SelfTo is HexCoord beyond && manner == Manner.Cross)
                    {
                        Vector3 end = Field.Center(beyond);
                        a.Cell = beyond;
                        a.Squad.Move(end, YawTo(from, to));
                        a.Squad.Pose(Act.Attack, Act.Attack, 99, 2);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 lane = side * ((i - 2.5f) * 2 + Random.Range(-.5f, .5f));
                            _strokes.Draw(Ground(to - ahead * 7 + lane, 1.5f), Ground(end - ahead * 2 + lane * 1.1f, 1.1f), .45f, i % 2 == 0 ? paint : Paint.White, lane.magnitude * .25f * Mathf.Sign(i - 2.5f), .8f, .8f, i * .03f);
                        }
                        yield return new WaitForSeconds(.75f);
                    }
                    else yield return new WaitForSeconds(.25f);
                    break;
                }
                case Manner.Shove:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact - 1);
                    yield return new WaitForSeconds(.3f);
                    a.Squad.Perform(Act.First, contact);
                    yield return new WaitForSeconds(.32f);
                    // 벽처럼 나란히 미는 획
                    for (int i = -4; i <= 4; i++)
                        _strokes.Draw(front + side * i * 1.4f - ahead * (6 - Mathf.Abs(i) * .5f), front + side * i * 1.4f + ahead * (4.5f - Mathf.Abs(i) * .4f), .3f, i % 2 == 0 ? paint : Paint.White, 0, .2f, .7f, Mathf.Abs(i) * .03f);
                    _strokes.Draw(front - side * 7 - ahead * .5f, front + side * 7 - ahead * .5f, .7f, paint, -2.2f, .3f, .8f, .1f);
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, .9f);
                    yield return new WaitForSeconds(.3f);
                    break;
                }
                case Manner.Skewer:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact - 2.2f);
                    yield return new WaitForSeconds(.25f);
                    a.Squad.Perform(Act.Second, contact - .6f);
                    yield return new WaitForSeconds(.62f);
                    Vector3 past = to + ahead * (e.Splash.Count > 0 ? 17 : 8);
                    for (int i = -2; i <= 2; i++)
                        _strokes.Draw(Ground(from + ahead * 2 + side * i * 2.1f, 1.5f), Ground(past + side * i * 1.7f - ahead * Mathf.Abs(i) * 1.5f, 1.5f), .36f, i == 0 ? Paint.White : paint, 0, .3f, .75f, Mathf.Abs(i) * .035f);
                    yield return Blink;
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, .9f);
                    yield return new WaitForSeconds(.35f);
                    break;
                }
                case Manner.Sweep:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact - 1);
                    yield return new WaitForSeconds(.25f);
                    a.Squad.Perform(Act.First, contact - .5f);
                    yield return new WaitForSeconds(.45f);
                    // 발목 높이를 오른쪽에서 왼쪽으로 쓸어 낸다.
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 low = front + Vector3.down * .75f + ahead * (i * .9f - 1);
                        _strokes.Draw(low + side * (7.5f - i * .6f), low - side * (7.5f - i * .6f), .62f - i * .08f, i == 1 ? Paint.White : paint, 2.6f, .25f, .8f, i * .07f);
                    }
                    yield return Blink;
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, .7f);
                    yield return new WaitForSeconds(.35f);
                    break;
                }
                case Manner.Hook:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact - 1.4f);
                    yield return new WaitForSeconds(.25f);
                    a.Squad.Perform(Act.Second, contact - .4f);
                    yield return new WaitForSeconds(.42f);
                    // 높이 넘어가 등 뒤에 걸린다.
                    for (int i = -2; i <= 2; i++)
                        _strokes.Draw(front - ahead * 3 + side * i * 2.4f + Vector3.up * .6f, front + ahead * 4.5f + side * i * 2.4f, .26f, i % 2 == 0 ? paint : Paint.White, 0, 3.4f, .7f, Mathf.Abs(i) * .04f);
                    Aside(e, a, d);
                    yield return Blink;
                    Land(e, a, d, front, -ahead, paint, .9f);
                    if (e.SelfTo.HasValue && e.FoeTo.HasValue)
                    {
                        yield return new WaitForSeconds(.18f);
                        for (int i = -2; i <= 2; i++)
                            _strokes.Draw(front + ahead * 4 + side * i * 2.4f, Ground(from - ahead * 2 + side * i * 1.6f, 1), .34f, paint, i * .5f, .5f, .8f, Mathf.Abs(i) * .03f);
                        a.Squad.Backing = true;
                        a.Squad.Gait = Act.March;
                        (a.Cell, d.Cell) = (e.SelfTo.Value, e.FoeTo.Value);
                        d.Squad.Width = Room(d.Cell);
                        a.Squad.Move(Field.Center(a.Cell), YawTo(from, to));
                        a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
                        d.Squad.Move(Field.Center(d.Cell), YawTo(to, from));
                        yield return new WaitForSeconds(.5f);
                    }
                    else yield return new WaitForSeconds(.25f);
                    break;
                }
                case Manner.Slash:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact - 1);
                    yield return new WaitForSeconds(.25f);
                    a.Squad.Perform(Act.First, contact - .3f);
                    yield return new WaitForSeconds(.38f);
                    Vector3 wide = Flat(_camera.transform.right);       // 어느 쪽에서 보아도 가위표로 보이게 화면을 따라 긋는다.
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector3 at = front + side * i * 3.9f;
                        _strokes.Draw(at + wide * 2.6f + Vector3.up * 2.6f, at - wide * 2.6f - Vector3.up * .8f, .42f, paint, 0, .5f, .8f, (i + 1) * .04f);
                        _strokes.Draw(at - wide * 2.6f + Vector3.up * .2f, at + wide * 2.6f + Vector3.up * 2.4f, .36f, Paint.White, 0, -.5f, .75f, .26f + (i + 1) * .04f);
                    }
                    yield return new WaitForSeconds(.3f);
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, grand ? 1.5f : .8f);
                    yield return new WaitForSeconds(.3f);
                    break;
                }
                case Manner.Slip:
                {
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, contact);
                    yield return new WaitForSeconds(.35f);
                    Aside(e, a, d);
                    Land(e, a, d, front, ahead, paint, .8f);
                    bool through = e.SelfTo.HasValue && e.FoeTo.HasValue;
                    if (through)
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            float lean = (i % 2 == 0 ? 1 : -1) * (2.5f + i);
                            _strokes.Draw(Ground(from + ahead * 4 + side * lean * .5f, 1.3f), Ground(to + ahead * 4 + side * lean * .4f, 1.3f), .4f, i % 3 == 0 ? Paint.White : paint, lean * .55f, .4f, .8f, i * .04f);
                        }
                        (a.Cell, d.Cell) = (e.SelfTo.Value, e.FoeTo.Value);
                        d.Squad.Width = Room(d.Cell);
                        a.Squad.Move(Field.Center(a.Cell), YawTo(from, to));
                        a.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
                        d.Squad.Move(Field.Center(d.Cell), YawTo(to, from));
                        yield return new WaitForSeconds(.7f);
                        a.Squad.Move(Field.Center(a.Cell), YawTo(to, from));
                        d.Squad.Move(Field.Center(d.Cell), YawTo(from, to));
                        yield return new WaitForSeconds(.3f);
                    }
                    a.Squad.Perform(Act.Second, through ? 2 : contact);
                    yield return new WaitForSeconds(.35f);
                    Vector3 whirl = Ground(through ? to - ahead * 5 : front, 1.3f);
                    _strokes.Draw(whirl + side * 6, whirl - side * 6, .6f, paint, 3, .3f, .8f);
                    _strokes.Draw(whirl - side * 6, whirl + side * 6, .45f, Paint.White, 3, .3f, .8f, .12f);
                    yield return new WaitForSeconds(.25f);
                    break;
                }
                case Manner.Whistle:
                {
                    a.Squad.Perform(Act.First, 0);
                    yield return new WaitForSeconds(.85f);
                    // 낮고 곧게 한꺼번에 쏜다.
                    List<Vector3> archers = a.Squad.Archers();
                    float fly = _arrows.Volley(archers, d.Squad.Places(), .06f, .10f, 1.7f);
                    _arrows.Volley(archers, d.Squad.Places(), .05f, .18f, 1.7f);
                    for (int i = -3; i <= 3; i++)
                        _strokes.Draw(Ground(from + ahead * 4 + side * i * 1.8f, 2), Ground(to - ahead * 2 + side * i * 1.3f, 1.6f), .22f, i % 2 == 0 ? Paint.White : paint, 0, .8f, fly + .35f, Mathf.Abs(i) * .02f);
                    yield return new WaitForSeconds(fly - .1f);
                    Aside(e, a, d);
                    Land(e, a, d, Ground(to - ahead * 2, 1.3f), ahead, paint, .9f);
                    if (e.Hit)
                        for (int i = 0; i < 9; i++)     // 꺾인 기세가 아래로 흘러내린다.
                        {
                            Vector3 at = Ground(to + Quaternion.Euler(0, i * 40, 0) * Vector3.forward * Random.Range(2f, 6f), 0);
                            _strokes.Draw(at + Vector3.up * Random.Range(5f, 6.5f), at + Vector3.up * .6f, .17f, paint, 0, 0, .95f, i * .04f);
                        }
                    yield return new WaitForSeconds(.3f);
                    break;
                }
                case Manner.Rain:
                {
                    a.Squad.Perform(Act.Second, 0);
                    List<Vector3> under = d.Squad.Places().Concat(e.Splash.Where(s => _actors.ContainsKey(s.UnitId)).SelectMany(s => _actors[s.UnitId].Squad.Places())).ToList();
                    yield return new WaitForSeconds(.48f);
                    float fly = 0;
                    for (int shot = 0; shot < 3; shot++)
                    {
                        fly = _arrows.Volley(a.Squad.Archers(), under, .6f, .12f, 1.25f);
                        yield return new WaitForSeconds(.26f);
                    }
                    yield return new WaitForSeconds(Mathf.Max(0, fly - .78f));
                    // 비처럼 비스듬히 내리꽂힌다.
                    for (int i = 0; i < 44; i++)
                    {
                        Vector3 at = under[Random.Range(0, under.Count)];
                        _strokes.Draw(at - ahead * 3.5f + Vector3.up * Random.Range(7f, 10f), at + Vector3.up * .3f, Random.Range(.05f, .11f), i % 4 == 0 ? Paint.White : paint, 0, 0, .55f, Random.Range(0, .55f));
                    }
                    yield return new WaitForSeconds(.3f);
                    Aside(e, a, d);
                    Land(e, a, d, Ground(to, 1), ahead, paint, .8f);
                    yield return new WaitForSeconds(.35f);
                    break;
                }
            }

            yield return Suffer(e, a, d, front, ahead, paint);
            yield return new WaitForSeconds(.35f);
            yield return Return(e, a, d);
            yield return new WaitForSeconds(.6f);
            foreach (Actor actor in new[] { a, d })
            {
                actor.Squad.Gait = Act.March;
                actor.Squad.Backing = false;
                actor.Squad.Pose(Act.Guard, Act.Guard, 0, 0);
            }
        }

        /// <summary>흘려 물러난 부대를 부딪치기 전에 비켜 세운다.</summary>
        private void Aside(UnitAttacked e, Actor a, Actor d)
        {
            if (!e.YieldedTo.HasValue) return;
            d.Cell = e.YieldedTo.Value;
            d.Squad.Width = Room(d.Cell);
            d.Squad.Backing = true;
            d.Squad.Move(Field.Center(d.Cell), YawTo(Field.Center(d.Cell), a.Squad.Centre));
        }

        /// <summary>맞은 부대와 함께 맞은 부대의 병사를 쓰러뜨리고 피해를 띄운다.</summary>
        /// <param name="at">부딪친 자리. paint가 없으면 먹이 튀지 않는다.</param>
        private void Land(UnitAttacked e, Actor a, Actor d, Vector3 at, Vector3 ahead, Paint? paint, float power)
        {
            if (!e.Hit)
            {
                _hud.Rise(Above(d), "빗나감", Hud.Paper, 26);
                return;
            }
            d.Squad.Shrink(e.DefenderTroops);
            ShowTroops(d, e.DefenderTroops);
            _hud.Rise(Above(d), (e.Crit ? "회심! " : "") + $"−{e.Damage:N0}", e.Crit ? Hud.Gold : Hud.Red, e.Crit ? 30 : 24);
            foreach (Splash hurt in e.Splash)
                if (_actors.TryGetValue(hurt.UnitId, out Actor near))
                {
                    near.Squad.Shrink(hurt.Troops);
                    ShowTroops(near, hurt.Troops);
                    _hud.Rise(Above(near), $"−{hurt.Damage:N0}", Hud.Red, 20);
                }
            if (!paint.HasValue) return;
            _rig.Shake(power * (e.Crit ? 1.4f : 1));
            _strokes.Burst(at, ahead, 5.5f * power + 1, e.Crit ? 34 : 22, paint.Value);
            _strokes.Burst(at - Vector3.up * .6f, ahead, 7, 8, Paint.Dust, .05f);
        }

        /// <summary>맞은 부대가 반격했으면 그 결과를 보인다.</summary>
        private IEnumerator Return(UnitAttacked e, Actor a, Actor d)
        {
            if (!e.Countered) yield break;
            if (d.Branch.Shoots()) yield return new WaitForSeconds(_arrows.Volley(d.Squad.Archers(), a.Squad.Places()) - .2f);
            else if (e.Tactic != null)
            {
                Strike(d, true);
                yield return new WaitForSeconds(.45f);
            }
            a.Squad.Shrink(e.AttackerTroops);
            ShowTroops(a, e.AttackerTroops);
            _hud.Rise(Above(a), e.CounterDamage > 0 ? $"반격 −{e.CounterDamage:N0}" : "반격 빗나감", e.CounterDamage > 0 ? Hud.Red : Hud.Paper, 20);
        }

        /// <summary>맞은 전법의 나머지 효과를 보인다. 끌려오거나 자리를 바꾸는 것은 몸짓 안에서 이미 옮겼다.</summary>
        private IEnumerator Suffer(UnitAttacked e, Actor a, Actor d, Vector3 at, Vector3 ahead, Paint paint)
        {
            if (!e.Hit) yield break;
            var effects = new List<string>();
            if (e.Tactic.Push && e.FoeTo.HasValue)
            {
                effects.Add("밀려남");
                d.Cell = e.FoeTo.Value;
                d.Squad.Width = Room(d.Cell);
                d.Squad.Backing = true;
                d.Squad.Move(Field.Center(d.Cell), YawTo(Field.Center(d.Cell), a.Squad.Centre));
                for (int i = -2; i <= 2; i++)
                {
                    Vector3 lane = Quaternion.LookRotation(ahead) * new Vector3(i * 2.2f, -.9f, 0);
                    _strokes.Draw(at + lane, at + lane + ahead * 13, .8f, Paint.Dust, 0, .4f, 1, Mathf.Abs(i) * .03f);
                }
                if (e.SelfTo.HasValue)
                {
                    a.Cell = e.SelfTo.Value;
                    a.Squad.Width = Room(a.Cell);
                    a.Squad.Move(Field.Center(a.Cell), YawTo(Field.Center(a.Cell), Field.Center(d.Cell)));
                    a.Squad.Pose(Act.Guard, Act.Guard, 0, 2);
                }
            }
            else if (e.FoeTo.HasValue) effects.Add(e.Tactic.Shift == Shift.Pull ? "끌려옴" : "자리 바뀜");
            else if (e.SelfTo.HasValue) effects.Add("뚫림");
            if (e.Crushed)
            {
                effects.Add("부딪힘");
                _rig.Shake(1.2f);
                _strokes.Burst(at + ahead * 7, -ahead, 6, 12, paint);
            }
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
            yield return new WaitForSeconds(.45f);
            _hud.Rise(Above(d) + Vector3.down * 3, string.Join(" · ", effects), Hud.Gold, 18);
            foreach (string id in e.Awed) _hud.Rise(Above(_actors[id]), $"겁먹음 · 기력 −{e.Tactic.Awe}", Hud.Gold, 15);
        }
    }
}
