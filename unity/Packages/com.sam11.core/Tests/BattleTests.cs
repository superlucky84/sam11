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
            AttackForecast seen = forecasts.Single(f => f.Response == hit.Response);
            Assert.AreEqual(!hit.Hit ? 0 : hit.Crit ? seen.CritDamage : seen.Damage, hit.Damage, "옮기기 전에 본 결과와 같다");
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

        // ── 성의 사격 (RL-403) ───────────────────────────────────

        private static ShotFired Shot(Battle battle)
        {
            battle.EndTurn().Do();
            return battle.EndTurn().Do().Events.OfType<ShotFired>().SingleOrDefault();
        }

        [Test]
        public void 성은_주인의_차례가_끝날_때_가장_가까운_적_하나를_쏜다()
        {
            // 성벽은 1~3열이다. 5열은 두 칸, 4열은 한 칸 떨어져 있다.
            string[] units = { "wei-1 yue_jin spear 9000 5,3", "wei-2 li_dian sword 3000 4,4", "lu-1 gao_shun spear 6000 15,9" };
            Battle battle = TestBattle.Start(1, units);
            FactionView view = battle.ViewFor("wei");
            ShotForecast seen = view.ExpectShots(view.PlanAuto()).Single();
            Assert.AreEqual("wei-2", seen.TargetId, "병력이 적어도 성벽에 가까운 부대");
            Assert.IsNull(battle.EndTurn().Do().Events.OfType<ShotFired>().FirstOrDefault(), "치는 쪽의 차례에는 쏘지 않는다");
            ShotFired shot = battle.EndTurn().Do().Events.OfType<ShotFired>().Single();
            Assert.AreEqual((seen.TargetId, seen.Damage), (shot.TargetId, shot.Damage), "미리 본 것과 같다");
            KnownUnit hit = battle.ViewFor("wei").Unit("wei-2");
            Assert.AreEqual(3000 - shot.Damage, hit.Troops);
            Assert.AreEqual(shot.TargetTroops, hit.Troops);
        }

        [Test]
        public void 거리가_같으면_병력이_많은_부대를_쏜다()
        {
            ShotFired shot = Shot(TestBattle.Start(1, new[]
            {
                "wei-1 yue_jin spear 4000 4,3", "wei-2 li_dian sword 7000 4,4", "lu-1 gao_shun spear 6000 15,9",
            }));
            Assert.AreEqual("wei-2", shot.TargetId);
        }

        [Test]
        public void 세_칸_밖이거나_수비병이_없으면_쏘지_못한다()
        {
            string lu = "lu-1 gao_shun spear 6000 15,9";
            Assert.IsNull(Shot(TestBattle.Start(1, new[] { "wei-1 yue_jin spear 6000 6,3", lu })), "세 칸");
            Assert.IsNotNull(Shot(TestBattle.Start(1, new[] { "wei-1 yue_jin spear 6000 5,3", lu })), "두 칸");
            Assert.IsNull(Shot(TestBattle.Start(1, new[] { "wei-1 yue_jin spear 6000 5,3", lu }, garrison: 0)), "빈 성");
        }

        [Test]
        public void 숲에_서면_화살에_덜_다친다()
        {
            string[] woods =
            {
                "................", "................", "..CC.f..........", ".CCC.f..........", "..CC.f..........",
                "................", "................", "................", "................", "................",
            };
            string[] units = { "wei-1 yue_jin spear 6000 5,3", "lu-1 gao_shun spear 6000 15,9" };
            Assert.IsTrue(Shot(TestBattle.Start(1, units, rows: woods)).Damage < Shot(TestBattle.Start(1, units)).Damage);
        }

        [Test]
        public void 화살에_마지막_부대가_무너지면_지키는_쪽이_이긴다()
        {
            Battle battle = TestBattle.Start(1, new[] { "wei-1 yue_jin spear 100 5,3", "lu-1 gao_shun spear 6000 15,9" });
            battle.EndTurn().Do();
            Outcome last = battle.EndTurn().Do();
            Assert.AreEqual("lu", battle.WinnerId);
            Assert.IsTrue(last.Events.Last() is BattleEnded);
            Assert.AreEqual(1, last.Events.OfType<UnitRouted>().Count());
        }

        [Test]
        public void 맡긴_부대는_지나가는_길에_적_성의_화살을_비켜_선다()
        {
            // 성 옆을 지나 왼쪽 아래로 가는 길. 곧장 가면 성에서 두 칸 안에 선다.
            Battle battle = TestBattle.Start(1, new[] { "wei-1 yue_jin spear 6000 8,4", "lu-1 gao_shun spear 6000 15,0" });
            battle.SetOrder("wei-1", Order.March(TestBattle.At(1, 7))).Do();
            FactionView view = battle.ViewFor("wei");
            AutoStep step = view.PlanAuto().Single();
            Assert.IsNotNull(step.MoveTo);
            Assert.IsNull(view.CoveredBy(step.MoveTo.Value), step.MoveTo.ToString());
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

        // ── 공격받았을 때의 대응 ────────────────────────────────

        private static UnitAttacked Hit(Outcome outcome) => outcome.Events.OfType<UnitAttacked>().Single();

        [Test]
        public void 공격받으면_멈추고_고른_대응이_미리_본_결과와_같다()
        {
            foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
            {
                var seen = new HashSet<bool>();
                for (uint seed = 1; seed <= 30; seed++)
                {
                    Battle battle = TestBattle.Start(seed, Facing, player: "wei");
                    battle.EndTurn().Do();
                    Outcome asked = battle.Act("lu-1", UnitAction.Attack("wei-1")).Do();
                    Assert.AreEqual("lu-1", asked.Question.AttackerId);
                    Assert.AreEqual("wei-1", asked.Question.DefenderId);
                    Assert.IsFalse(asked.Events.Any(e => e is UnitAttacked), "고르기 전에는 싸우지 않는다");
                    Assert.IsFalse(battle.EndTurn().Ok, "먼저 대응해야 한다");

                    FactionView view = battle.ViewFor("wei");
                    KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
                    AttackForecast expected = view.PreviewAttack(foe, mine).Single(f => f.Response == response);
                    Outcome answered = battle.Respond(response).Do();
                    Assert.IsNull(answered.Question);
                    UnitAttacked hit = Hit(answered);
                    seen.Add(hit.Hit);
                    Assert.AreEqual(response, hit.Response);
                    Assert.AreEqual(!hit.Hit ? 0 : hit.Crit ? expected.CritDamage : expected.Damage, hit.Damage);
                    Assert.AreEqual(expected.CounterDamage > 0, hit.Countered);
                    Assert.IsTrue(hit.CounterDamage == 0 || hit.CounterDamage == expected.CounterDamage);
                    Assert.AreEqual(hit.Hit ? null : expected.YieldTo, hit.YieldedTo, "빗나가야 물러난다");
                    Assert.AreEqual(mine.Troops - hit.Damage, battle.ViewFor("wei").Unit("wei-1").Troops);
                    Assert.IsFalse(battle.Respond(response).Ok, "이미 대응했다");
                }
                Assert.AreEqual(response == Response.Hold ? 1 : 2, seen.Count, "굳게 지키면 늘 맞고, 나머지는 맞기도 하고 빗나가기도 한다");
            }
        }

        [Test]
        public void 맡긴_부대와_상대의_부대는_묻지_않는다()
        {
            Battle battle = TestBattle.Start(1, Facing, player: "wei");
            Assert.IsNull(battle.Act("wei-1", UnitAction.Attack("lu-1")).Do().Question, "AI는 스스로 대응한다");
            battle.SetOrder("wei-1", Order.March(TestBattle.At(9, 7))).Do();
            battle.EndTurn().Do();
            Assert.IsNull(battle.Act("lu-1", UnitAction.Attack("wei-1")).Do().Question, "맡긴 일이 있다");
        }

        [Test]
        public void 이번_턴은_알아서를_고르면_다음_턴에_다시_묻는다()
        {
            for (uint seed = 1; seed < 50; seed++)
            {
                Battle battle = TestBattle.Start(seed, new[]
                {
                    "wei-1 xiahou_dun cavalry 9000 9,7", "lu-1 gao_shun spear 6000 8,7", "lu-2 cao_xing spear 6000 10,7",
                }, player: "wei");
                battle.EndTurn().Do();
                Assert.IsNotNull(battle.Act("lu-1", UnitAction.Attack("wei-1")).Do().Question);
                if (Hit(battle.LeaveToOfficers().Do()).YieldedTo.HasValue) continue;
                Outcome second = battle.Act("lu-2", UnitAction.Attack("wei-1")).Do();
                Assert.IsNull(second.Question, "이번 턴은 묻지 않는다");
                if (Hit(second).YieldedTo.HasValue) continue;
                battle.EndTurn().Do();
                battle.EndTurn().Do();
                Assert.IsNotNull(battle.Act("lu-1", UnitAction.Attack("wei-1")).Do().Question, "다음 턴에는 묻는다");
                return;
            }
            Assert.IsTrue(false, "늘 물러났다");
        }

        [Test]
        public void 물러날_칸이나_반격할_거리가_없으면_그_대응은_고를_수_없다()
        {
            List<Response?> Choices(params string[] units)
            {
                FactionView view = TestBattle.Start(1, units).ViewFor("wei");
                return view.PreviewAttack(view.Unit("wei-1"), view.Unit("lu-1")).Select(f => f.Response).ToList();
            }
            Assert.AreEqual(3, Choices(Facing).Count);
            Assert.IsFalse(Choices("wei-1 xiahou_yuan bow 6000 10,7", "lu-1 gao_shun spear 6000 8,7").Contains(Response.Counter), "두 칸 밖");
            Assert.IsFalse(Choices("wei-1 xiahou_dun cavalry 6000 1,9", "lu-1 gao_shun spear 6000 0,9", "lu-2 cao_xing bow 6000 0,8", "lu-3 wei_xu sword 6000 1,8").Contains(Response.Yield), "뒤가 막힘");
        }

        [Test]
        public void 물러날_칸이_있으면_한_턴에_여러_번_흘려_물러난다()
        {
            Battle battle = TestBattle.Start(3, new[]
            {
                "wei-1 xiahou_dun cavalry 9000 9,7", "lu-1 gao_shun spear 3000 8,7", "lu-2 cao_xing bow 3000 7,7",
            }, player: "wei");
            battle.EndTurn().Do();
            for (int i = 1; i <= 2; i++)
            {
                FactionView view = battle.ViewFor("lu");
                KnownUnit foe = view.Unit("lu-" + i);
                HexCoord spot = view.SpotAgainst(foe, view.Unit("wei-1")).Value;
                if (spot != foe.Coord) battle.Move(foe.Id, spot).Do();
                battle.Act(foe.Id, UnitAction.Attack("wei-1")).Do();
                Assert.AreEqual(Response.Yield, Hit(battle.Respond(Response.Yield).Do()).Response, $"{i}번째");
            }
        }

        [Test]
        public void 보여_준_확률대로_맞고_대응한다()
        {
            const int Times = 1500;
            var counts = new Dictionary<Response, int> { [Response.Counter] = 0, [Response.Hold] = 0, [Response.Yield] = 0 };
            int hits = 0;
            double expectedHits = 0;
            IReadOnlyList<AttackForecast> odds = null;
            for (uint seed = 1; seed <= Times; seed++)
            {
                Battle battle = TestBattle.Start(seed, Facing);
                FactionView before = battle.ViewFor("wei");
                if (seed == 1)
                    Assert.IsTrue(before.PreviewAttack(before.Unit("wei-1"), before.Unit("lu-1")).All(f => f.Likelihood == null), "기질을 모르면 가능성도 모른다");
                UnitAttacked hit = Hit(battle.Act("wei-1", UnitAction.Attack("lu-1")).Do());
                counts[hit.Response.Value]++;
                if (hit.Hit) hits++;
                if (odds != null) continue;
                // 기질을 알아낸 뒤, 싸우기 전과 같은 상태에서 본 가능성
                GameData data = GameData.Load(TestFiles.ReadData);
                Officer gao = data.Scenario.Officers.Single(o => o.Id == "gao_shun");
                IReadOnlyDictionary<Response, double> table = Combat.Likelihood(before, before.Unit("wei-1"), before.Unit("lu-1"), gao.Disposition, gao.Stats.Intel);
                odds = before.PreviewAttack(before.Unit("wei-1"), before.Unit("lu-1"));
                foreach (AttackForecast f in odds) f.Likelihood = table[f.Response.Value];
                expectedHits = Combat.Average(odds, f => f.HitChance);
            }
            foreach (AttackForecast f in odds)
                Assert.IsTrue(Math.Abs((double)counts[f.Response.Value] / Times - f.Likelihood.Value) < .04, $"{f.Response}: {counts[f.Response.Value]} / {f.Likelihood}");
            Assert.IsTrue(Math.Abs((double)hits / Times - expectedHits) < .04, $"명중 {hits} / {expectedHits}");
        }

        [Test]
        public void 지력이_높은_적장은_기질대로_대응할_가능성이_낮다()
        {
            GameData data = GameData.Load(TestFiles.ReadData);
            FactionView view = TestBattle.Start(1, Facing).ViewFor("wei");
            Disposition bold = data.Dispositions.Single(d => d.Id == "bold");
            double Counter(int intel) => Combat.Likelihood(view, view.Unit("wei-1"), view.Unit("lu-1"), bold, intel)[Response.Counter];
            Assert.IsTrue(Math.Abs(Counter(50) - bold.Even[Response.Counter]) < 1e-9);
            Assert.AreEqual(Counter(50), Counter(20));
            Assert.IsTrue(Counter(90) < Counter(70) && Counter(70) < Counter(50));
        }

        [Test]
        public void 통솔과_기력이_높으면_잘_맞고_한계를_넘지_않는다()
        {
            FactionView view = TestBattle.Puyang(1).ViewFor("wei");
            HitRules rules = view.Rules.Hit;
            foreach (KnownUnit a in view.Units)
            foreach (KnownUnit d in view.Units.Where(u => u.FactionId != a.FactionId))
            {
                AttackForecast f = Combat.Attack(view, a, d, Response.Counter);
                Assert.IsTrue(f.HitChance >= rules.Min && f.HitChance <= rules.Max, $"{a.Name} {f.HitChance}");
                int lead = a.Profile.Stats.Lead - d.Profile.Stats.Lead;
                if (lead != 0) Assert.AreEqual(lead > 0, f.HitChance > rules.Base, $"{a.Name} → {d.Name}");
            }
        }

        [Test]
        public void 집중하면_정신력을_쓰고_다음_내_차례까지_잘_맞히고_잘_피한다()
        {
            Battle battle = TestBattle.Start(1, Facing, player: "wei");
            (double Mine, double Foe) Chances()
            {
                FactionView view = battle.ViewFor("wei");
                KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
                return (Combat.Attack(view, mine, foe, Response.Counter).HitChance, Combat.Attack(view, foe, mine, Response.Counter).HitChance);
            }
            (double Mine, double Foe) before = Chances();
            battle.Focus("wei-1").Do();
            FocusRules rules = battle.ViewFor("wei").Rules.Focus;
            KnownUnit focused = battle.ViewFor("wei").Unit("wei-1");
            int most = focused.Profile.Stats.Charm;
            Assert.AreEqual(most - (int)rules.Cost, focused.Own.Spirit, "매력만큼 차 있다가 줄어든다");
            Assert.AreEqual(80, focused.Morale, "기력은 그대로다");
            Assert.IsTrue(Chances().Mine > before.Mine && Chances().Foe < before.Foe - .2);
            Assert.IsFalse(battle.Focus("wei-1").Ok, "겹쳐 걸리지 않는다");
            battle.Act("wei-1", UnitAction.Wait).Do();
            battle.EndTurn().Do();
            Assert.IsTrue(battle.ViewFor("lu").Unit("wei-1").Focused, "적의 차례에도 이어지고 적에게 보인다");
            Assert.IsFalse(battle.Focus("wei-1").Ok, "남의 차례에는 못 한다");
            battle.EndTurn().Do();
            Assert.IsFalse(battle.ViewFor("wei").Unit("wei-1").Focused, "내 차례가 오면 풀린다");
            Assert.AreEqual(most - (int)(rules.Cost - rules.Regen), battle.ViewFor("wei").Unit("wei-1").Own.Spirit, "차례마다 조금 돌아온다");
        }

        [Test]
        public void 굳게_지키면_늘_맞는_대신_피해가_줄고_집중과_특기로_더_줄어든다()
        {
            // 조인은 철벽, 하후돈은 불굴, 이전은 둘 다 없다.
            string[] units = { "wei-1 li_dian sword 6000 9,7", "wei-2 cao_ren sword 6000 9,6", "wei-3 xiahou_dun sword 6000 9,8", "lu-1 gao_shun spear 6000 8,7" };
            Battle battle = TestBattle.Start(1, units);
            ResponseRules rules = battle.ViewFor("wei").Rules.Response;
            AttackForecast Hold(string id)
            {
                FactionView view = battle.ViewFor("wei");
                return Combat.Attack(view, view.Unit("lu-1"), view.Unit(id), Response.Hold);
            }
            void Near(double expected, double actual, string why) => Assert.IsTrue(Math.Abs(expected - actual) < 1e-9, $"{why}: {expected} / {actual}");
            Assert.AreEqual(1.0, Hold("wei-1").HitChance, "반드시 맞는다");
            Near(rules.HoldGuard, Hold("wei-1").Guard, "기본");
            Near(rules.HoldGuard + .1, Hold("wei-2").Guard, "철벽");
            Near(rules.HoldGuard + .15, Hold("wei-3").Guard, "불굴");
            int before = Hold("wei-1").Damage;
            battle.Focus("wei-1").Do();
            Near(rules.HoldGuard + rules.HoldFocus, Hold("wei-1").Guard, "집중");
            Assert.IsTrue(Hold("wei-1").Damage < before);
            battle.EndTurn().Do();
            battle.Focus("lu-1").Do();
            Near(rules.HoldGuard + rules.HoldFocus, Hold("wei-1").Guard, "치는 쪽의 집중은 영향이 없다");
        }

        // ── 전법과 쉬기 ─────────────────────────────────────────

        /// <summary>전법이 맞는 시드를 찾아, 정한 대응으로 받았을 때의 전장과 사건을 돌려준다.</summary>
        private static (Battle Battle, UnitAttacked Event) Land(string tacticId, Response response, params string[] units)
        {
            for (uint seed = 1; seed < 60; seed++)
            {
                Battle battle = TestBattle.Start(seed, units, player: "lu");
                Outcome outcome = battle.Act("wei-1", UnitAction.Attack("lu-1", tacticId)).Do();
                if (outcome.Question != null)
                {
                    Assert.AreEqual(tacticId, outcome.Question.Tactic.Id);
                    outcome = battle.Respond(response).Do();
                }
                UnitAttacked hit = Hit(outcome);
                if (hit.Hit && !hit.Crit) return (battle, hit);
            }
            throw new InvalidOperationException("맞는 시드가 없다");
        }

        [Test]
        public void 쇄도는_밀어내고_물러나는_적을_따라잡지만_굳게_지키면_막힌다()
        {
            (Battle battle, UnitAttacked hit) = Land("cavalry_surge", Response.Counter, Facing);
            FactionView view = battle.ViewFor("wei");
            Assert.AreEqual(TestBattle.At(7, 7), view.Unit("lu-1").Coord, "한 칸 밀려난다");
            Assert.AreEqual(TestBattle.At(7, 7), hit.FoeTo.Value);
            Assert.IsFalse(hit.Countered, "밀려나 반격이 닿지 않는다");
            Assert.AreEqual(80 - 15 + 3, view.Unit("wei-1").Morale, "기력을 쓰고, 통하면 조금 오른다");

            (battle, hit) = Land("cavalry_surge", Response.Hold, Facing);
            Assert.AreEqual(TestBattle.At(8, 7), battle.ViewFor("wei").Unit("lu-1").Coord, "굳게 지키면 밀리지 않는다");
            Assert.IsTrue(hit.Countered);

            view = TestBattle.Start(1, Facing).ViewFor("wei");
            KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
            double Chance(Tactic tactic, Response response) => view.PreviewAttack(mine, foe, tactic).Single(f => f.Response == response).HitChance;
            Tactic surge = mine.Profile.Tactics[0];
            Assert.AreEqual(Chance(null, Response.Counter) / 2, Chance(null, Response.Yield));
            Assert.AreEqual(Chance(surge, Response.Counter), Chance(surge, Response.Yield), "흘려 물러나도 맞을 확률이 줄지 않는다");
        }

        [Test]
        public void 밀릴_곳이_없으면_자리에_남아_더_다친다()
        {
            string[] blocked = { Facing[0], Facing[1], "lu-2 cao_xing bow 3000 7,7" };
            (Battle battle, UnitAttacked hit) = Land("cavalry_surge", Response.Counter, blocked);
            Assert.IsTrue(hit.Crushed);
            Assert.AreEqual(TestBattle.At(8, 7), battle.ViewFor("wei").Unit("lu-1").Coord);
            Assert.IsTrue(hit.Damage > Land("cavalry_surge", Response.Counter, Facing).Event.Damage);
        }

        [Test]
        public void 밀어붙이기는_밀어낸_자리를_차지한다()
        {
            (Battle battle, UnitAttacked hit) = Land("spear_shove", Response.Counter, "wei-1 yue_jin spear 6000 9,7", "lu-1 gao_shun spear 6000 8,7");
            Assert.AreEqual(TestBattle.At(8, 7), battle.ViewFor("wei").Unit("wei-1").Coord);
            Assert.AreEqual(TestBattle.At(7, 7), battle.ViewFor("wei").Unit("lu-1").Coord);
            Assert.IsTrue(hit.Countered, "다시 붙었으니 반격이 닿는다");
        }

        [Test]
        public void 발이_묶이면_다음_차례에_이동하지_못하고_물러나지도_못한다()
        {
            (Battle battle, _) = Land("halberd_snare", Response.Hold, "wei-1 cao_ren halberd 6000 9,7", "lu-1 gao_shun spear 6000 8,7");
            FactionView view = battle.ViewFor("lu");
            Assert.IsTrue(view.Unit("lu-1").Bound);
            Assert.IsFalse(Combat.Choices(view, view.Unit("wei-1"), view.Unit("lu-1")).Contains(Response.Yield));
            battle.EndTurn().Do();
            view = battle.ViewFor("lu");
            Assert.IsFalse(view.Unit("lu-1").Own.CanMove);
            Assert.AreEqual(0, view.Reachable(view.Unit("lu-1")).Count());
            StringAssert.Contains("묶여", battle.Move("lu-1", TestBattle.At(7, 7)).Error);
            battle.EndTurn().Do();
            Assert.IsFalse(battle.ViewFor("lu").Unit("lu-1").Bound, "자기 차례가 끝나면 풀린다");
        }

        [Test]
        public void 틈을_벌리면_굳게_지켜도_덜_다치지_않고_뒤따르는_아군이_잘_맞힌다()
        {
            string[] units = { "wei-1 xu_chu sword 6000 9,7", "lu-1 gao_shun spear 6000 8,7", "wei-2 xiahou_dun cavalry 6000 8,8" };
            FactionView before = TestBattle.Start(1, units).ViewFor("wei");
            double Chance(FactionView v) => Combat.Attack(v, v.Unit("wei-2"), v.Unit("lu-1"), Response.Counter).HitChance;
            double Guard(FactionView v) => Combat.Attack(v, v.Unit("wei-2"), v.Unit("lu-1"), Response.Hold).Guard;
            (Battle battle, UnitAttacked hit) = Land("sword_opening", Response.Hold, units);
            Assert.IsTrue(hit.Damage > Combat.Attack(before, before.Unit("wei-1"), before.Unit("lu-1"), Response.Hold).Damage * 1.3);
            Assert.IsTrue(Chance(battle.ViewFor("wei")) > Math.Min(.99, Chance(before) + .1));
            Assert.IsTrue(Guard(battle.ViewFor("wei")) < Guard(before), "틈이 있으면 굳게 지켜도 덜 줄어든다");
            battle.EndTurn().Do();
            Assert.IsFalse(battle.ViewFor("wei").Unit("lu-1").Opened, "맞은 부대의 차례가 오면 사라진다");
        }

        [Test]
        public void 기세를_꺾으면_기력이_크게_떨어진다()
        {
            (Battle battle, UnitAttacked hit) = Land("bow_dread", Response.Hold, "wei-1 xiahou_yuan bow 6000 10,7", "lu-1 gao_shun spear 6000 8,7");
            Assert.AreEqual(15, hit.Shock);
            Assert.AreEqual(80 - 5 + 4 - 15, battle.ViewFor("wei").Unit("lu-1").Morale, "맞은 손실, 견수의 버팀, 전법의 효과");
            Assert.IsFalse(hit.Countered, "두 칸 밖이라 반격하지 못한다");
        }

        [Test]
        public void 장수_전법은_그_장수가_있고_기력이_높아야_쓴다()
        {
            string[] units = { "wei-1 cao_ren halberd 6000 8,7", "wei-2 xu_chu sword 3000 7,7", "lu-1 lu_bu cavalry 6000 9,7", "lu-2 cao_xing cavalry 6000 12,7" };
            Battle battle = TestBattle.Start(1, units);
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("lu");
            Assert.AreEqual("cavalry_surge cavalry_cross lu_bu_peerless", string.Join(" ", view.Unit("lu-1").Profile.Tactics.Select(t => t.Id)));
            Assert.AreEqual("cavalry_surge cavalry_cross", string.Join(" ", view.Unit("lu-2").Profile.Tactics.Select(t => t.Id)));
            StringAssert.Contains("기력이 90", battle.Act("lu-1", UnitAction.Attack("wei-1", "lu_bu_peerless")).Error);
            Assert.IsFalse(battle.Act("lu-2", UnitAction.Attack("wei-1", "lu_bu_peerless")).Ok);
            Assert.AreEqual(80, battle.ViewFor("lu").Unit("lu-1").Morale, "못 쓰면 기력도 그대로다");
            for (int i = 0; i < 4; i++) battle.EndTurn().Do();
            Assert.AreEqual(90, battle.ViewFor("lu").Unit("lu-1").Morale, "붙어서 두 번 쉬었다");
            UnitAttacked hit = Hit(battle.Act("lu-1", UnitAction.Attack("wei-1", "lu_bu_peerless")).Do());
            if (hit.Hit) Assert.AreEqual("wei-2", hit.Awed.Single());
            Assert.AreEqual(hit.Hit ? 53 : 50, battle.ViewFor("lu").Unit("lu-1").Morale, "40을 쓴다");
        }

        [Test]
        public void 전법의_미리보기는_실제_피해와_같다()
        {
            foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
            {
                FactionView before = TestBattle.Start(1, Facing).ViewFor("lu");
                KnownUnit foe = before.Unit("wei-1"), mine = before.Unit("lu-1");
                AttackForecast f = before.PreviewAttack(foe, mine, foe.Profile.Tactics[0]).Single(x => x.Response == response);
                UnitAttacked hit = Land("cavalry_surge", response, Facing).Event;
                Assert.AreEqual(f.Damage, hit.Damage, response.ToString());
                Assert.AreEqual(f.FoeTo, hit.FoeTo, response.ToString());
                if (hit.CounterDamage > 0) Assert.AreEqual(f.CounterDamage, hit.CounterDamage, response.ToString());
            }
        }

        [Test]
        public void 움직이지_않으면_쉬어_기력이_오르고_이동하면_오르지_않는다()
        {
            int Morale(string[] units, Action<Battle> command)
            {
                Battle battle = TestBattle.Start(1, units);
                command(battle);
                battle.EndTurn().Do();
                return battle.ViewFor("wei").Unit("wei-1").Morale;
            }
            Assert.AreEqual(95, Morale(Apart, b => { }), "명령하지 않아도 쉰다");
            Assert.AreEqual(95, Morale(Apart, b => b.Act("wei-1", UnitAction.Wait).Do()), "대기해도 쉰다");
            Assert.AreEqual(95, Morale(Apart, b => b.Focus("wei-1").Do()), "집중은 행동이 아니다");
            Assert.AreEqual(85, Morale(Facing, b => { }), "적과 붙어 있으면 조금만 오른다");
            Assert.AreEqual(80, Morale(Apart, b => b.Move("wei-1", TestBattle.At(11, 7)).Do()), "이동만 해도 쉬지 못한다");
        }

        [Test]
        public void 대응을_고르는_방식에_따라_묻거나_알아서_고른다()
        {
            string[] units = { "wei-1 xiahou_dun cavalry 6000 9,7", "lu-1 lu_bu cavalry 7000 8,7" };
            Outcome Strike(uint seed, Responding way)
            {
                Battle battle = TestBattle.Start(seed, units, player: "wei");
                battle.EndTurn().Do();
                battle.Responding = way;
                return battle.Act("lu-1", UnitAction.Attack("wei-1")).Do();
            }
            Assert.IsNotNull(Strike(1, Responding.Ask).Question);
            var byOfficer = new HashSet<Response>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                Outcome outcome = Strike(seed, Responding.Officer);
                Assert.IsNull(outcome.Question);
                byOfficer.Add(Hit(outcome).Response.Value);
            }
            Assert.IsTrue(byOfficer.Count > 1, "장수는 가끔 다르게 대응한다");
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
            Battle battle;
            Outcome outcome;
            uint seed = 1;
            do
            {
                battle = TestBattle.Start(seed++, new[]
                {
                    "wei-1 xiahou_dun cavalry 9000 9,7", "lu-1 gao_shun spear 100 8,7", "lu-2 wei_xu sword 5000 6,7", "lu-3 zhang_liao cavalry 5000 6,8",
                });
                outcome = battle.Act("wei-1", UnitAction.Attack("lu-1")).Do();
            } while (!Hit(outcome).Hit);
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
            Assert.AreEqual(ActionKind.Attack, step.Action.Kind);
            Assert.AreEqual("lu-1", step.Action.TargetId);
            StringAssert.Contains("쫓으려", step.Reason);
        }

        [Test]
        public void 견수는_자리를_지키고_맞선다()
        {
            AutoStep step = Judge(Order.Capture("castle"), "wei-1 cao_ren halberd 6000 9,7", "lu-1 gao_shun spear 9000 10,7");
            Assert.IsNull(step.MoveTo);
            Assert.AreEqual(ActionKind.Attack, step.Action.Kind);
            Assert.AreEqual("lu-1", step.Action.TargetId);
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
        public void 적이_감춘_목표를_바꿔도_AI의_작전과_미리보기는_같다()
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
                IEnumerable<string> plan = view.Units.Where(view.IsOwn).Select(u =>
                {
                    Order order = Strategist.ChooseOrder(view, u);
                    return $"{u.Id} {order?.Kind} {order?.TargetId}";
                });
                IEnumerable<string> previews = view.Units.Where(view.IsOwn).SelectMany(a => view.Units.Where(u => !view.IsOwn(u))
                    .Select(d => string.Join("/", view.PreviewAttack(a, d).Select(f => $"{f.Likelihood},{f.HitChance},{f.Damage},{f.CounterDamage}"))));
                return string.Join("\n", plan.Concat(previews));
            }

            string plain = Look(_ => { });
            Assert.AreEqual(plain, Look(battle =>
            {
                foreach (KnownUnit unit in battle.ViewFor("lu").Units.Where(u => u.Own != null))
                    battle.SetOrder(unit.Id, Order.Destroy("wei-1")).Do();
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

        [Test]
        public void 대응을_고르며_싸워도_차례가_끝까지_이어지고_같은_선택은_같은_결과를_낸다()
        {
            string Play(Response favorite)
            {
                Battle battle = TestBattle.Puyang(3, "wei");
                var log = new List<string>();
                int asked = 0;
                while (battle.WinnerId == null)
                {
                    if (battle.ActiveFactionId == "wei")
                    {
                        FactionView view = battle.ViewFor("wei");
                        foreach (KnownUnit unit in view.Units.Where(u => u.Own?.Duty == Duty.Idle))
                        {
                            view = battle.ViewFor("wei");
                            KnownUnit foe = view.Units.FirstOrDefault(u => !view.IsOwn(u) && view.SpotAgainst(view.Unit(unit.Id), u) == unit.Coord);
                            if (foe != null) log.Add(battle.Act(unit.Id, UnitAction.Attack(foe.Id)).Do().Describe());
                            if (battle.WinnerId != null) break;
                        }
                        if (battle.WinnerId == null) log.Add(battle.EndTurn().Do().Describe());
                        continue;
                    }
                    int turn = battle.Turn;
                    Outcome outcome = battle.RunAi("wei").Do();
                    log.Add(outcome.Describe());
                    while (outcome.Question != null)
                    {
                        asked++;
                        Assert.AreEqual("lu", battle.ActiveFactionId, "대답할 때까지 차례를 넘기지 않는다");
                        FactionView view = battle.ViewFor("wei");
                        IReadOnlyList<AttackForecast> options = view.PreviewAttack(view.Unit(outcome.Question.AttackerId), view.Unit(outcome.Question.DefenderId));
                        Response pick = options.Any(f => f.Response == favorite) ? favorite : Response.Hold;
                        log.Add((outcome = battle.Respond(pick).Do()).Describe());
                    }
                    Assert.IsTrue(battle.WinnerId != null || battle.ActiveFactionId == "wei" && battle.Turn == turn + 1, "내 차례로 돌아온다");
                }
                Assert.IsTrue(asked > 5, $"물은 횟수 {asked}");
                return string.Join("\n", log);
            }

            Assert.AreEqual(Play(Response.Counter), Play(Response.Counter));
            Assert.IsTrue(Play(Response.Counter) != Play(Response.Yield));
        }

        // ── 관문 (규칙서 RL-407~RL-410, RL-117) ─────────────

        /// <summary>왼쪽이 지키는 쪽인 좁은 골짜기. 관문은 여섯째 칸의 가운데 세 줄이다.</summary>
        private static Battle Pass(string[] units, int garrison = 5000, int defense = 4000, bool thick = false, string player = null)
        {
            string[] rows =
            {
                "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "......#^........", "......#.........", "......#.........",
                "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^",
            };
            return TestBattle.Start(1, units, garrison, defense, rows: rows, player: player, gate: (6, 4), thick: thick);
        }

        /// <summary>반올림만큼의 차이는 같다고 본다.</summary>
        private static void Near(double expected, double actual) => Assert.IsTrue(Math.Abs(expected - actual) <= 2, $"{expected}이어야 하는데 {actual}");

        [Test]
        public void 관문은_주인만_지나가고_아무도_멈추지_못한다()
        {
            Battle battle = Pass(new[] { "lu-1 gao_shun spear 5000 5,4", "wei-1 cao_ren spear 5000 9,4" }, player: "lu");
            FactionView lu = battle.ViewFor("lu"), wei = battle.ViewFor("wei");
            KnownCastle gate = lu.Castle("castle");
            Assert.IsTrue(gate.IsPost);
            Assert.AreEqual(3, gate.Cells.Count);
            List<HexCoord> mine = lu.Reachable(lu.Unit("lu-1")).Select(r => r.Coord).ToList();
            Assert.IsTrue(mine.Contains(TestBattle.At(7, 4)), "주인은 관문을 지나 앞으로 나간다");
            Assert.IsFalse(mine.Any(c => gate.Cells.Contains(c)), "관문 칸에는 멈추지 않는다");
            List<HexCoord> theirs = wei.Reachable(wei.Unit("wei-1")).Select(r => r.Coord).ToList();
            Assert.IsTrue(theirs.Contains(TestBattle.At(7, 4)));
            Assert.IsFalse(theirs.Any(c => Hex.ToOffset(c).Col <= 6), "다른 세력은 지나지 못한다");
        }

        [Test]
        public void 관문_앞에는_두_부대만_붙는다()
        {
            // 산길을 모르는 쪽의 지도로 본다 (규칙서 RL-424).
            FactionView view = TestBattle.Hulao(1).ViewFor("lu");
            KnownCastle gate = view.Castle("hulao");
            HexCoord outside = TestBattle.At(12, 8);
            Dictionary<HexCoord, int> open = Movement.TravelCostField(view.Map, outside, new MoveProfile(Branch.Spear), new HashSet<HexCoord>(gate.Cells));
            Assert.AreEqual(2, open.Keys.Count(c => Battlefields.Distance(c, gate) == 1));
            Assert.IsFalse(open.ContainsKey(TestBattle.At(9, 8)), "관문을 지나지 않으면 안쪽으로 갈 수 없다");
        }

        [Test]
        public void 성벽에_오른_노병은_세_칸까지_더_아프게_쏘고_되맞지_않는다()
        {
            Battle battle = Pass(new[] { "lu-1 cao_xing bow 5000 5,4", "wei-1 xiahou_yuan bow 5000 8,4" });
            FactionView lu = battle.ViewFor("lu"), wei = battle.ViewFor("wei");
            Assert.AreEqual(3, Hex.Distance(lu.Unit("lu-1").Coord, lu.Unit("wei-1").Coord));
            Assert.AreEqual(3, Combat.Reach(lu, lu.Unit("lu-1"), lu.Unit("lu-1").Coord));
            Assert.AreEqual(2, Combat.Reach(wei, wei.Unit("wei-1"), wei.Unit("wei-1").Coord), "적의 성벽에는 오르지 못한다");
            Assert.IsFalse(lu.PreviewAttack(lu.Unit("lu-1"), lu.Unit("wei-1")).Any(f => f.Response == Response.Counter));

            Battle field = Pass(new[] { "lu-1 cao_xing bow 5000 2,4", "wei-1 xiahou_yuan bow 5000 9,4" });
            FactionView away = field.ViewFor("lu").WithUnitAt("wei-1", TestBattle.At(4, 4));
            int ground = away.PreviewAttack(away.Unit("lu-1"), away.Unit("wei-1")).First(f => f.Response == Response.Hold).Damage;
            Near(ground * 1.5, lu.PreviewAttack(lu.Unit("lu-1"), lu.Unit("wei-1")).First(f => f.Response == Response.Hold).Damage);
        }

        [Test]
        public void 성벽_너머에서_쏜_화살은_절반만_아프다()
        {
            FactionView view = Pass(new[] { "lu-1 gao_shun spear 5000 5,4", "wei-1 xiahou_yuan bow 5000 9,4" }).ViewFor("wei");
            int Hit(int col, int target)
            {
                FactionView there = view.WithUnitAt("wei-1", TestBattle.At(col, 4)).WithUnitAt("lu-1", TestBattle.At(target, 4));
                Assert.AreEqual(2, Hex.Distance(there.Unit("wei-1").Coord, there.Unit("lu-1").Coord));
                return there.PreviewAttack(there.Unit("wei-1"), there.Unit("lu-1"))[0].Damage;
            }
            Near(Hit(10, 8) * .5, Hit(7, 5));
        }

        [Test]
        public void 두꺼운_성벽은_맨손_공성을_절반만_받는다()
        {
            string[] units = { "lu-1 gao_shun spear 5000 2,4", "wei-1 cao_ren spear 5000 7,4" };
            SiegeForecast Siege(bool thick)
            {
                FactionView view = Pass(units, thick: thick).ViewFor("wei");
                return view.PreviewSiege(view.Unit("wei-1"), view.Castle("castle"));
            }
            Near(Siege(false).WallDamage * .5, Siege(true).WallDamage);
            Near(Siege(false).TroopsDamage * .5, Siege(true).TroopsDamage);
        }

        [Test]
        public void 지키기를_맡은_부대는_관문을_떠나지_않고_다치면_안쪽에_선다()
        {
            Battle battle = Pass(new[] { "lu-1 lu_bu spear 6000 5,4", "lu-2 cao_xing bow 4000 5,5", "wei-1 cao_ren spear 2000 10,4" }, player: "lu");
            while (battle.ActiveFactionId != "lu") battle.RunAi(battle.ActiveFactionId).Do();
            battle.SetOrder("lu-1", Order.Guard("castle")).Do();
            battle.SetOrder("lu-2", Order.Guard("castle")).Do();
            Assert.IsFalse(battle.SetOrder("lu-1", Order.Guard("wei-1")).Ok);
            FactionView view = battle.ViewFor("lu");
            foreach (AutoStep step in view.PlanAuto())
            {
                HexCoord stand = step.MoveTo ?? view.Unit(step.UnitId).Coord;
                Assert.AreEqual(1, Battlefields.Distance(stand, view.Castle("castle")), step.Reason);
                Assert.AreEqual(step.UnitId == "lu-1", Hex.ToOffset(stand).Col > 6, $"{step.UnitId}: 성한 창병은 앞에, 노병은 안쪽에 선다");
            }
        }

        [Test]
        public void 호로관은_어느_쪽을_맡아도_끝까지_갈_수_있다()
        {
            foreach (string player in new[] { "wei", "lu" })
            {
                Battle battle = TestBattle.Hulao(4, player);
                battle.Responding = Responding.Officer;
                while (battle.WinnerId == null)
                    (battle.ActiveFactionId == player ? battle.EndTurn() : battle.RunAi(battle.ActiveFactionId)).Do();
                Assert.IsTrue(battle.Turn <= 12);
            }
        }

        // ── 항구와 배 (규칙서 RL-411~RL-415) ─────────────

        /// <summary>
        /// 위쪽이 강, 아래쪽이 여포군이 지키는 강둑이다. 항구는 여섯째 줄의 8~10번째 칸, 모래톱은 그 왼쪽의 4~5번째 칸이다.
        /// </summary>
        private static Battle River(string[] units, int garrison = 5000, int defense = 4000, string player = null)
        {
            string[] rows =
            {
                "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~",
                "....ss..@@@.....", "................", "................", "................",
            };
            return TestBattle.Start(1, units, garrison, defense, rows: rows, player: player, gate: (9, 6));
        }

        private static List<(int Col, int Row)> Spots(FactionView view, string unitId) =>
            view.Reachable(view.Unit(unitId)).Select(r => Hex.ToOffset(r.Coord)).ToList();

        [Test]
        public void 항구를_가진_쪽만_배를_타고_항구_칸에는_멈추지_못한다()
        {
            Battle battle = River(new[] { "lu-1 gao_shun spear 5000 9,7", "wei-1 cao_ren spear 5000 12,7" }, player: "lu");
            FactionView lu = battle.ViewFor("lu"), wei = battle.ViewFor("wei");
            Assert.IsTrue(lu.Castle("castle").IsPost && lu.Castle("castle").IsPort);
            Assert.AreEqual("호로관 항구", lu.Castle("castle").Title());
            List<(int Col, int Row)> mine = Spots(lu, "lu-1"), theirs = Spots(wei, "wei-1");
            Assert.IsTrue(mine.Any(c => c.Row == 5), "주인은 항구를 지나 배를 탄다");
            Assert.IsFalse(mine.Any(c => lu.CastleOn(Hex.FromOffset(c.Col, c.Row)) != null), "항구 칸에는 멈추지 않는다");
            Assert.IsFalse(theirs.Any(c => c.Row <= 5), "항구가 없으면 물에 들어가지 못한다");
            Assert.IsFalse(Spots(lu.WithUnitAt("lu-1", TestBattle.At(4, 7)), "lu-1").Any(c => c.Row <= 5 && c.Col < 6), "모래톱에서는 배를 타지 못한다");
        }

        [Test]
        public void 배는_병과와_상관없이_네_칸을_가고_모래톱으로만_내린다()
        {
            foreach (string branch in new[] { "sword", "bow", "cavalry" })
            {
                FactionView view = River(new[] { "lu-1 gao_shun spear 5000 12,9", $"wei-1 cao_ren {branch} 5000 4,0" }).ViewFor("wei");
                List<(int Col, int Row)> spots = Spots(view, "wei-1");
                Assert.AreEqual(4, spots.Max(c => Hex.Distance(Hex.FromOffset(c.Col, c.Row), TestBattle.At(4, 0))), branch);
                spots = Spots(view.WithUnitAt("wei-1", TestBattle.At(4, 4)), "wei-1");
                Assert.IsTrue(spots.Contains((4, 6)) && spots.Contains((5, 6)), branch);
                Assert.IsFalse(spots.Any(c => c.Row > 6), branch + ": 내리면 더 가지 못한다");
                Assert.IsFalse(spots.Any(c => c.Row == 6 && c.Col != 4 && c.Col != 5), branch + ": 강둑에는 배를 대지 못한다");
            }
        }

        [Test]
        public void 물_위에서는_노병만_제_힘을_낸다()
        {
            FactionView view = River(new[] { "lu-1 gao_shun spear 5000 12,9", "wei-1 cao_ren spear 5000 4,1" }).ViewFor("wei");
            int Hit(FactionView field, HexCoord from, HexCoord to)
            {
                FactionView there = field.WithUnitAt("wei-1", from).WithUnitAt("lu-1", to);
                return there.PreviewAttack(there.Unit("wei-1"), there.Unit("lu-1")).First(f => f.Response == Response.Hold).Damage;
            }
            HexCoord boat = TestBattle.At(4, 5), sand = TestBattle.At(4, 6), dry = TestBattle.At(4, 7), inland = TestBattle.At(4, 8);
            int plain = Hit(view, dry, inland);
            Near(plain * 1.3, Hit(view, dry, sand));
            Near(plain * 1.3 * .7, Hit(view, boat, sand));
            Near(plain * 1.25 * .7, Hit(view, sand, boat));
            FactionView bows = River(new[] { "lu-1 gao_shun spear 5000 12,9", "wei-1 xiahou_yuan bow 5000 4,1" }).ViewFor("wei");
            Near(Hit(bows, dry, inland) * 1.3, Hit(bows, boat, sand));
        }

        [Test]
        public void 배_위에서는_노병만_전법을_쓴다()
        {
            FactionView Afloat(string unit)
            {
                FactionView view = River(new[] { "lu-1 gao_shun spear 5000 12,9", unit }).ViewFor("wei");
                return view.WithUnitAt("wei-1", TestBattle.At(4, 5)).WithUnitAt("lu-1", TestBattle.At(4, 6));
            }
            FactionView spears = Afloat("wei-1 cao_ren spear 5000 4,1"), bows = Afloat("wei-1 xiahou_yuan bow 5000 4,1");
            KnownUnit spear = spears.Unit("wei-1"), bow = bows.Unit("wei-1");
            Assert.IsNotNull(Combat.TacticError(spears, spear, spear.Profile.Tactics[0]));
            Assert.IsNull(Combat.TacticError(spear, spear.Profile.Tactics[0]), "기력은 충분하다");
            Assert.IsNull(Combat.TacticError(bows, bow, bow.Profile.Tactics[0]));
            HexCoord? spot = spears.SpotAgainst(spear, spears.Unit("lu-1"), spear.Profile.Tactics[0]);
            Assert.AreEqual(TestBattle.At(5, 6), spot, "모래톱에 내리면 쓸 수 있다");
        }

        [Test]
        public void 밀려나거나_물러날_때_물과_뭍을_넘나들지_않는다()
        {
            FactionView view = River(new[] { "lu-1 gao_shun spear 5000 12,9", "wei-1 cao_ren spear 5000 9,9" }).ViewFor("wei");
            FactionView shore = view.WithUnitAt("wei-1", TestBattle.At(4, 7)).WithUnitAt("lu-1", TestBattle.At(4, 6));
            KnownUnit mine = shore.Unit("wei-1"), foe = shore.Unit("lu-1");
            Tactic push = mine.Profile.Tactics.First(t => t.Push);
            AttackForecast hit = shore.PreviewAttack(mine, foe, push).First(f => f.Response == Response.Counter);
            Assert.IsTrue(hit.Crushed && !hit.FoeTo.HasValue, "등 뒤가 물이면 물러날 곳이 없다");
            foreach (HexCoord? to in shore.PreviewAttack(mine, foe).Select(f => f.YieldTo).Where(c => c.HasValue))
                Assert.IsFalse(shore.Afloat(to.Value));
        }

        [Test]
        public void 배에서는_성벽을_깎을_뿐_함락하지_못한다()
        {
            Battle battle = River(new[] { "lu-1 gao_shun spear 5000 14,9", "wei-1 xiahou_yuan bow 9000 9,4", "wei-2 cao_ren spear 9000 12,6" }, 60, 50);
            FactionView view = battle.ViewFor("wei");
            SiegeForecast boat = view.PreviewSiege(view.Unit("wei-1"), view.Castle("castle"));
            Assert.IsTrue(boat.Afloat && !boat.Falls);
            battle.Act("wei-1", UnitAction.Siege("castle")).Do();
            KnownCastle left = battle.ViewFor("wei").Castle("castle");
            Assert.AreEqual(1, left.Defense);
            Assert.AreEqual(1, left.Troops);
            Assert.IsNull(battle.WinnerId);
            battle.Move("wei-2", TestBattle.At(11, 6)).Do();
            battle.Act("wei-2", UnitAction.Siege("castle")).Do();
            Assert.AreEqual("wei", battle.WinnerId);
        }

        [Test]
        public void 배에_탄_노병은_아군_항구의_성벽에_오르지_못한다()
        {
            FactionView view = River(new[] { "lu-1 cao_xing bow 5000 9,7", "wei-1 cao_ren spear 5000 0,0" }, player: "lu").ViewFor("lu");
            Assert.AreEqual(3, Combat.Reach(view, view.Unit("lu-1"), TestBattle.At(9, 7)));
            Assert.AreEqual(2, Combat.Reach(view, view.Unit("lu-1"), TestBattle.At(9, 5)));
        }

        [Test]
        public void 길이_이어지지_않는_칸으로는_행군을_맡기지_못한다()
        {
            Battle battle = River(new[] { "lu-1 gao_shun spear 5000 9,8", "wei-1 cao_ren spear 5000 4,1" });
            Assert.IsNull(battle.SetOrder("wei-1", Order.March(TestBattle.At(4, 8))).Error, "모래톱으로 내려 갈 수 있다");
            FactionView land = battle.ViewFor("wei").WithUnitAt("wei-1", TestBattle.At(4, 8));
            Assert.IsTrue(land.Leads(land.Unit("wei-1"), TestBattle.At(4, 1)), "항구를 얻으면 물로 갈 수 있다");
            FactionView puyang = TestBattle.Puyang(1).ViewFor("wei");
            HexCoord water = puyang.Map.Coords.First(c => puyang.Map[c] == Terrain.River);
            Assert.IsFalse(puyang.Leads(puyang.Units.First(puyang.IsOwn), water), "항구가 없는 전장의 강에는 갈 수 없다");
        }

        [Test]
        public void 연진을_치는_AI는_배로_건너_뭍에서_함락하고_수가_모자라_지키는_AI는_물에_들어가지_않는다()
        {
            int landed = 0, fell = 0;
            for (uint seed = 1; seed <= 12; seed++)
            {
                Battle battle = TestBattle.Yanjin(seed);
                HexMap map = battle.ViewFor("wei").Map;
                while (battle.WinnerId == null)
                {
                    FactionView before = battle.ViewFor("wei");
                    // 앞 부대의 싸움으로 처지가 바뀔 수 있어, 크게 모자랄 때만 본다.
                    bool outnumbered = before.Units.Where(before.IsOwn).Sum(u => u.Troops) * 1.4 < before.Units.Where(u => !before.IsOwn(u)).Sum(u => u.Troops);
                    List<BattleEvent> events = battle.RunAi(battle.ActiveFactionId).Events.ToList();
                    foreach (UnitMoved move in events.OfType<UnitMoved>())
                    {
                        Terrain to = map[move.Path[move.Path.Count - 1]];
                        if (move.UnitId.StartsWith("lu") && to == Terrain.Shore) landed++;
                        if (move.UnitId.StartsWith("wei") && outnumbered) Assert.IsFalse(to == Terrain.River);
                    }
                    if (!events.OfType<CastleFell>().Any()) continue;
                    fell++;
                    CastleAttacked last = events.OfType<CastleAttacked>().Last();
                    FactionView after = battle.ViewFor("lu");
                    Assert.IsFalse(after.Afloat(after.Unit(last.AttackerId).Coord), "함락은 뭍에 내린 부대가 한다");
                }
            }
            Assert.IsTrue(landed > 20, $"{landed}번 내렸다");
            Assert.IsTrue(fell > 0 && fell < 12, $"열두 판에 {fell}번 함락했다. 한쪽만 이기지 않아야 한다.");
        }
    }
}
