using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class BattleTests
    {
        private static readonly string[] Apart = { "wei-1 xiahou_dun cavalry 6000 12,7", "lu-1 gao_shun spear 6000 4,8" };
        private static readonly string[] Facing = { "wei-1 xiahou_dun cavalry 6000 9,7", "lu-1 gao_shun spear 6000 8,7" };

        // ── 턴 조작 ─────────────────────────────────────────────

        [Test]
        public void 한_턴에_이동_한_번과_행동_한_번만_한다()
        {
            Battle battle = TestBattle.Start(1, Apart);
            Outcome move = battle.Move("wei-1", TestBattle.At(10, 7)).Do();
            Assert.AreEqual(3, ((UnitMoved)move.Events.Single()).Path.Count);
            Assert.IsFalse(battle.Move("wei-1", TestBattle.At(9, 7)).Ok, "두 번째 이동");
            battle.Act("wei-1", UnitAction.Wait).Do();
            Assert.IsFalse(battle.Act("wei-1", UnitAction.Wait).Ok, "두 번째 행동");
            Assert.IsFalse(battle.Act("lu-1", UnitAction.Wait).Ok, "남의 차례");
        }

        [Test]
        public void 행동하기_전이면_이동을_취소한다()
        {
            Battle battle = TestBattle.Start(1, Apart);
            battle.Move("wei-1", TestBattle.At(10, 7)).Do();
            battle.UndoMove("wei-1").Do();
            KnownUnit unit = battle.ViewFor("wei").Unit("wei-1");
            Assert.AreEqual(TestBattle.At(12, 7), unit.Coord);
            Assert.AreEqual(unit.Profile.MoveBudget, unit.Own.RemainingMove);
            battle.Move("wei-1", TestBattle.At(11, 7)).Do();
            battle.Act("wei-1", UnitAction.Wait).Do();
            Assert.IsFalse(battle.UndoMove("wei-1").Ok, "행동한 뒤");
        }

        [Test]
        public void 직접_명령한_부대는_진행해도_더_움직이지_않고_목표는_남는다()
        {
            Battle battle = TestBattle.Start(1, Apart);
            battle.SetOrder("wei-1", Order.March(TestBattle.At(2, 8))).Do();
            Assert.AreEqual(TestBattle.At(12, 7), battle.ViewFor("wei").Unit("wei-1").Coord, "목표만으로는 움직이지 않는다");
            battle.Act("wei-1", UnitAction.Wait).Do();
            battle.EndTurn().Do();
            Assert.AreEqual(TestBattle.At(12, 7), battle.ViewFor("wei").Unit("wei-1").Coord);
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            Assert.IsTrue(battle.ViewFor("wei").Unit("wei-1").Coord != TestBattle.At(12, 7), "다음 턴에는 목표대로 간다");
        }

        [Test]
        public void 이동_목표에_닿으면_목표를_지우고_알린다()
        {
            Battle battle = TestBattle.Start(1, Apart);
            battle.SetOrder("wei-1", Order.March(TestBattle.At(11, 7))).Do();
            Outcome outcome = battle.EndTurn().Do();
            Assert.IsNull(battle.ViewFor("wei").Unit("wei-1").Own.Order);
            StringAssert.Contains("맡은 일을 끝냈습니다", outcome.Describe());
        }

        [Test]
        public void 진행하기_전에_보여_준_대로_움직인다()
        {
            Battle battle = TestBattle.Puyang(3);
            FactionView view = battle.ViewFor("wei");
            battle.SetOrder("wei-5", Order.March(view.Unit("wei-5").Coord + new HexCoord(3, 0))).Do();
            battle.SetOrder("wei-6", Order.Destroy("lu-3")).Do();
            Dictionary<string, AutoStep> plan = battle.ViewFor("wei").PlanAuto().ToDictionary(s => s.UnitId);
            Assert.AreEqual(2, plan.Count);
            Outcome outcome = battle.EndTurn().Do();
            foreach (UnitMoved move in outcome.Events.OfType<UnitMoved>())
                Assert.AreEqual(plan[move.UnitId].MoveTo, (HexCoord?)move.Path.Last(), move.UnitId);
            Assert.AreEqual(plan.Values.Count(s => s.MoveTo.HasValue), outcome.Events.OfType<UnitMoved>().Count());
        }

        [Test]
        public void 다가가서_칠_자리를_골라_이동과_공격을_한다()
        {
            Battle battle = TestBattle.Start(3, new[] { "wei-1 xiahou_yuan bow 5000 9,7", "lu-1 gao_shun spear 5000 12,7", "lu-2 cao_xing bow 5000 1,9" });
            FactionView view = battle.ViewFor("wei");
            KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
            HexCoord spot = view.SpotAgainst(mine, foe).Value;
            Assert.AreEqual(2, Hex.Distance(spot, foe.Coord), "노병은 반격받지 않는 두 칸 거리를 고른다");
            Assert.IsNull(view.SpotAgainst(mine, view.Unit("lu-2")), "이번 턴에 닿지 않는 적");

            FactionView there = view.WithUnitAt("wei-1", spot);
            IReadOnlyList<AttackForecast> forecasts = there.PreviewAttack(there.Unit("wei-1"), foe);
            battle.Move("wei-1", spot).Do();
            var hit = (UnitAttacked)battle.Act("wei-1", UnitAction.Attack("lu-1")).Do().Events.First(e => e is UnitAttacked);
            Assert.IsTrue(forecasts.Any(f => hit.Damage == (hit.Crit ? f.CritDamage : f.Damage)), "옮기기 전에 본 결과와 같다");
            view = battle.ViewFor("wei");
            Assert.IsNull(view.SpotAgainst(view.Unit("wei-1"), view.Unit("lu-2")), "움직인 뒤에는 다시 다가갈 수 없다");
        }

        [Test]
        public void 성으로_다가가서_칠_자리는_성_바로_옆이다()
        {
            Battle battle = TestBattle.Start(3, new[] { "wei-1 yue_jin spear 5000 6,3", "lu-1 gao_shun spear 5000 14,9" });
            FactionView view = battle.ViewFor("wei");
            HexCoord spot = view.SpotAgainst(view.Unit("wei-1"), view.Castle("castle")).Value;
            Assert.AreEqual(1, Battlefields.Distance(spot, view.Castle("castle")));
            battle.Move("wei-1", spot).Do();
            battle.Act("wei-1", UnitAction.Siege("castle")).Do();
        }

        [Test]
        public void 부장은_부대의_공격력과_방어력을_올리고_깎지_않는다()
        {
            FactionView view = TestBattle.Puyang(1).ViewFor("wei");
            foreach (KnownUnit unit in view.Units)
            {
                OfficerStats all = unit.Profile.Stats, lead = unit.Commander.Stats;
                Assert.IsTrue(all.Lead >= lead.Lead && all.Might >= lead.Might && all.Intel >= lead.Intel, unit.Name);
                Assert.IsTrue(Combat.AttackPower(view.Rules, unit) > 0 && Combat.DefensePower(view.Rules, unit) > 0, unit.Name);
            }
            KnownUnit lu = view.Units.First(u => u.Commander.Id == "lu_bu");
            Assert.AreEqual(91, lu.Profile.Stats.Intel, "진궁의 지력을 쓴다");
            Assert.IsNull(lu.Officers[1].Disposition, "부장의 기질도 처음에는 모른다");
        }

        // ── 지배 영역과 거점 ────────────────────────────────────

        [Test]
        public void 수비병이_있는_적_성_옆에서는_멈춘다()
        {
            string[] units = { "wei-1 xiahou_dun cavalry 6000 4,3", "lu-1 gao_shun spear 6000 15,9" };
            bool Passes(int garrison)
            {
                FactionView view = TestBattle.Start(1, units, garrison).ViewFor("wei");
                return view.Reachable(view.Unit("wei-1")).Any(r => r.Coord == TestBattle.At(0, 3));
            }
            Assert.IsFalse(Passes(5000), "성 옆을 따라 지나갈 수 없다");
            Assert.IsTrue(Passes(0), "빈 성은 막지 못한다");
        }

        [Test]
        public void 성은_여러_칸이고_어느_부대도_올라설_수_없다()
        {
            Battle battle = TestBattle.Start(1, new[] { "wei-1 xiahou_dun cavalry 6000 5,3", "lu-1 gao_shun spear 6000 0,3" });
            FactionView view = battle.ViewFor("wei");
            Assert.AreEqual(7, view.Castles[0].Cells.Count);
            Assert.IsFalse(view.Reachable(view.Unit("wei-1")).Any(r => view.CastleOn(r.Coord) != null));
            battle.EndTurn().Do();
            view = battle.ViewFor("lu");
            Assert.IsFalse(view.Reachable(view.Unit("lu-1")).Any(r => view.CastleOn(r.Coord) != null), "아군 성도 마찬가지");
        }

        [Test]
        public void 성을_차지하면_이기고_기한을_넘기면_진다()
        {
            string[] units = { "wei-1 yue_jin spear 9000 4,3", "lu-1 gao_shun spear 3000 15,9" };
            Battle quick = TestBattle.Start(1, units, garrison: 300);
            Outcome siege = quick.Act("wei-1", UnitAction.Siege("castle")).Do();
            Assert.AreEqual("wei", quick.WinnerId);
            Assert.IsTrue(siege.Events.Last() is BattleEnded);
            Assert.IsFalse(quick.EndTurn().Ok, "끝난 전투");

            Battle slow = TestBattle.Start(1, units, garrison: 9000, lastTurn: 2);
            for (int i = 0; i < 4; i++) slow.EndTurn().Do();
            Assert.AreEqual("lu", slow.WinnerId);
        }

        [Test]
        public void 입성한_병사는_수비병이_된다()
        {
            Battle battle = TestBattle.Start(1, new[] { "wei-1 xiahou_dun cavalry 6000 15,9", "lu-1 gao_shun spear 4000 5,3" }, garrison: 1000);
            battle.EndTurn().Do();
            battle.SetOrder("lu-1", Order.Enter("castle")).Do();
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("wei");
            Assert.IsNull(view.Unit("lu-1"));
            Assert.AreEqual(5000, view.Castles[0].Troops);
        }

        // ── 전투와 태세 ─────────────────────────────────────────

        [Test]
        public void 정해_둔_태세로_대응하고_미리보기의_셋_중_하나와_맞는다()
        {
            foreach (Stance stance in new[] { Stance.Counter, Stance.Hold, Stance.Yield })
            {
                Battle battle = TestBattle.Start(7, Facing);
                battle.EndTurn().Do();
                battle.SetStance("lu-1", stance).Do();
                battle.EndTurn().Do();
                FactionView view = battle.ViewFor("wei");
                IReadOnlyList<AttackForecast> forecasts = view.PreviewAttack(view.Unit("wei-1"), view.Unit("lu-1"));
                Assert.AreEqual(3, forecasts.Count, "기질을 모르면 세 가지");
                var hit = (UnitAttacked)battle.Act("wei-1", UnitAction.Attack("lu-1")).Do().Events.First(e => e is UnitAttacked);
                AttackForecast expected = forecasts.Single(f => f.Stance == stance);
                Assert.AreEqual(hit.Crit ? expected.CritDamage : expected.Damage, hit.Damage);
                Assert.AreEqual(expected.CounterDamage, hit.CounterDamage);
                Assert.AreEqual(expected.YieldTo, hit.YieldedTo);
                Assert.AreEqual(expected.Effect, hit.Effect);

                view = battle.ViewFor("wei");
                Assert.AreEqual("steadfast", view.Unit("lu-1").Commander.Disposition?.Id, "싸우면 기질을 안다");
                Assert.AreEqual(1, view.PreviewAttack(view.Unit("wei-1"), view.Unit("lu-1")).Count);
            }
        }

        [Test]
        public void 혼란에_빠지면_한_차례_쉬고_바로_다시_혼란에_빠지지_않는다()
        {
            string[] units = { "wei-1 guo_jia sword 5000 9,7", "lu-1 cao_xing spear 5000 8,7" };
            Battle battle = null;
            for (uint seed = 1; seed < 50; seed++)
            {
                battle = TestBattle.Start(seed, units);
                if (battle.Act("wei-1", UnitAction.Confuse("lu-1")).Do().Events.OfType<UnitConfused>().Any()) break;
            }
            Assert.AreEqual(Composure.Confused, battle.ViewFor("wei").Unit("lu-1").Composure);
            battle.EndTurn().Do();
            Assert.IsFalse(battle.Act("lu-1", UnitAction.Attack("wei-1")).Ok, "자기 차례를 쉰다");
            battle.EndTurn().Do();
            StringAssert.Contains("정신을 차려", battle.Act("wei-1", UnitAction.Confuse("lu-1")).Error);
            battle.EndTurn().Do();
            battle.Act("lu-1", UnitAction.Attack("wei-1")).Do();
            battle.EndTurn().Do();
            Assert.AreEqual(Composure.Steady, battle.ViewFor("wei").Unit("lu-1").Composure);
        }

        [Test]
        public void 병량이_떨어지면_병사가_달아난다()
        {
            Battle battle = TestBattle.Start(1, Apart, food: 100);
            Outcome outcome = battle.EndTurn().Do();
            Assert.AreEqual(720, outcome.Events.OfType<UnitStarved>().Single().Loss);
            Assert.AreEqual(5280, battle.ViewFor("wei").Unit("lu-1").Troops);
        }

        [Test]
        public void 부대를_무너뜨리면_기질에_따라_기력이_바뀐다()
        {
            Battle battle = TestBattle.Start(1, new[]
            {
                "wei-1 xiahou_dun cavalry 9000 9,7", "lu-1 gao_shun spear 100 8,7", "lu-2 wei_xu sword 5000 6,7", "lu-3 zhang_liao cavalry 5000 6,8",
            });
            Outcome outcome = battle.Act("wei-1", UnitAction.Attack("lu-1")).Do();
            FactionView view = battle.ViewFor("wei");
            Assert.AreEqual("lu-1", outcome.Events.OfType<UnitRouted>().Single().UnitId);
            Assert.AreEqual(95, view.Unit("wei-1").Morale, "맹진이 적을 무너뜨림");
            Assert.AreEqual(68, view.Unit("lu-2").Morale, "신중은 겁먹는다");
            Assert.AreEqual(90, view.Unit("lu-3").Morale, "맹진은 분노한다");
        }

        // ── 기질에 따른 자동 진행 ───────────────────────────────

        private static AutoStep Judge(Order order, params string[] units)
        {
            Battle battle = TestBattle.Start(1, units);
            battle.SetOrder("wei-1", order).Do();
            return battle.ViewFor("wei").PlanAuto().Single();
        }

        [Test]
        public void 맹진은_목표를_두고_약한_적을_쫓는다()
        {
            AutoStep step = Judge(Order.Capture("castle"),
                "wei-1 xiahou_dun cavalry 6000 12,3", "lu-1 gao_shun spear 3000 12,7", "lu-2 zang_ba spear 9000 15,0");
            Assert.AreEqual(UnitAction.Attack("lu-1"), step.Action);
            StringAssert.Contains("쫓으려", step.Reason);
        }

        [Test]
        public void 견수는_자리를_지키고_맞선다()
        {
            AutoStep step = Judge(Order.Capture("castle"), "wei-1 cao_ren halberd 6000 9,7", "lu-1 gao_shun spear 9000 10,7");
            Assert.IsNull(step.MoveTo);
            Assert.AreEqual(UnitAction.Attack("lu-1"), step.Action);
            StringAssert.Contains("자리를 지키며", step.Reason);
        }

        [Test]
        public void 신중은_병력이_밀리면_물러난다()
        {
            AutoStep step = Judge(Order.Capture("castle"), "wei-1 li_dian sword 3000 10,7", "lu-1 gao_shun spear 9000 8,7");
            Assert.AreEqual(ActionKind.Wait, step.Action.Kind);
            Assert.IsTrue(Hex.Distance(step.MoveTo.Value, TestBattle.At(8, 7)) > 2, "멀어진다");
            StringAssert.Contains("물러나려", step.Reason);
        }

        [Test]
        public void 의심은_낯선_적을_살펴_기질을_알아낸다()
        {
            Battle battle = TestBattle.Start(1, new[] { "wei-1 cao_cao cavalry 6000 11,7", "lu-1 gao_shun spear 6000 8,7" });
            battle.SetOrder("wei-1", Order.Destroy("lu-1")).Do();
            StringAssert.Contains("속을 몰라", battle.ViewFor("wei").PlanAuto().Single().Reason);
            battle.EndTurn().Do();
            Assert.AreEqual("견수", battle.ViewFor("wei").Unit("lu-1").Commander.Disposition?.Name);
        }

        [Test]
        public void 기책은_싸우기_전에_계략으로_흔든다()
        {
            AutoStep step = Judge(Order.Destroy("lu-1"), "wei-1 guo_jia sword 6000 9,7", "lu-1 gao_shun spear 6000 8,7");
            Assert.AreEqual(UnitAction.Confuse("lu-1"), step.Action);
        }

        [Test]
        public void 이동_목표의_부대는_먼저_싸움을_걸지_않는다()
        {
            AutoStep step = Judge(Order.March(TestBattle.At(4, 7)), "wei-1 xiahou_dun cavalry 6000 9,7", "lu-1 gao_shun spear 3000 8,7");
            Assert.AreEqual(ActionKind.Wait, step.Action.Kind);
        }

        // ── 정보의 경계 ─────────────────────────────────────────

        [Test]
        public void 적_부대의_감춘_정보는_보이지_않는다()
        {
            FactionView view = TestBattle.Puyang(1).ViewFor("wei");
            foreach (KnownUnit enemy in view.Units.Where(u => !view.IsOwn(u)))
            {
                Assert.IsNull(enemy.Own, enemy.Name);
                Assert.IsNull(enemy.Commander.Disposition, enemy.Name);
            }
            Assert.IsTrue(view.Units.Where(view.IsOwn).All(u => u.Own != null && u.Commander.Disposition != null));
        }

        [Test]
        public void 적이_감춘_태세와_목표를_바꿔도_AI의_작전과_미리보기는_같다()
        {
            string Look(Action<Battle> secret)
            {
                Battle battle = TestBattle.Puyang(5);
                battle.EndTurn().Do();
                // 한 번 맞붙어 서로 기질을 안 뒤에 비교한다.
                battle.Act("lu-1", UnitAction.Attack("wei-4")).Do();
                secret(battle);
                foreach (KnownUnit unit in battle.ViewFor("lu").Units.Where(u => u.Own != null && !u.Own.Acted))
                    battle.Act(unit.Id, UnitAction.Wait).Do();
                battle.EndTurn().Do();
                FactionView view = battle.ViewFor("wei");
                Rng random = Rng.FromSeed(9);
                IEnumerable<string> plan = view.Units.Where(view.IsOwn).Select(u =>
                {
                    Order order = Strategist.ChooseOrder(view, u);
                    return $"{u.Id} {order?.Kind} {order?.TargetId} {Strategist.ChooseStance(view, u, random)}";
                });
                IEnumerable<string> previews = view.Units.Where(view.IsOwn).SelectMany(a => view.Units.Where(u => !view.IsOwn(u))
                    .Select(d => string.Join("/", view.PreviewAttack(a, d).Select(f => $"{f.Damage},{f.CounterDamage}"))));
                return string.Join("\n", plan.Concat(previews));
            }

            string plain = Look(_ => { });
            Assert.AreEqual(plain, Look(battle =>
            {
                foreach (KnownUnit unit in battle.ViewFor("lu").Units.Where(u => u.Own != null))
                {
                    battle.SetStance(unit.Id, Stance.Yield).Do();
                    battle.SetOrder(unit.Id, Order.Destroy("wei-1")).Do();
                }
            }));
        }

        [Test]
        public void 상대만_아는_소식은_받지_못한다()
        {
            Battle battle = TestBattle.Start(1, Facing);
            Outcome mine = battle.Act("wei-1", UnitAction.Attack("lu-1")).Do();
            StringAssert.Contains("고순의 기질", mine.Describe());
            Assert.IsFalse(mine.Describe().Contains("하후돈의 기질"), "상대가 내 기질을 알아낸 것은 모른다");
        }

        // ── AI와 결정론 ─────────────────────────────────────────

        [Test]
        public void AI끼리_싸우면_기한_안에_끝나고_같은_시드는_같은_결과를_낸다()
        {
            string Play(uint seed)
            {
                Battle battle = TestBattle.Puyang(seed);
                var log = new List<string>();
                while (battle.WinnerId == null) log.Add(battle.RunAi("wei").Do().Describe());
                Assert.IsTrue(log.Count <= 30, "15턴을 넘지 않는다");
                return string.Join("\n", log);
            }

            Assert.AreEqual(Play(11), Play(11));
            Assert.IsTrue(Play(11) != Play(12), "시드가 다르면 달라진다");
        }
    }
}
