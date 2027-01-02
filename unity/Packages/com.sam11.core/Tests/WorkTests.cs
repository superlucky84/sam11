using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>화살탑과 쇠사슬 (규칙서 RL-416~419)</summary>
    public sealed class WorkTests
    {
        /// <summary>위는 강, 아래는 들판이고 강둑에 여포군의 항구가 있다. 4~5열이 모래톱이고 그 앞이 물목이다.</summary>
        private static Battle River(string[] units, int towers = 2, int chains = 1, string player = null)
        {
            string[] rows =
            {
                "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~",
                "....ss..@@@.....", "...f............", "................", "................",
            };
            return TestBattle.Start(1, units, 5000, 4000, rows: rows, player: player, gate: (9, 6), towers: towers, chains: chains,
                narrow: new[] { (3, 5), (4, 5), (5, 5) });
        }

        private static HexCoord At(int col, int row) => TestBattle.At(col, row);

        /// <summary>조조군이 아무것도 하지 않고 여포군의 차례가 된다.</summary>
        private static Battle LuTurn(Battle battle)
        {
            battle.EndTurn().Do();
            return battle;
        }

        private static IEnumerable<HexCoord> Spots(Battle battle, string faction, string unit) => Spots(battle.ViewFor(faction), unit);

        private static IEnumerable<HexCoord> Spots(FactionView view, string unit) => view.Reachable(view.Unit(unit)).Select(r => r.Coord);

        [Test]
        public void 화살탑은_거점에서_네_칸_안의_들판에만_짓는다()
        {
            FactionView view = River(new[] { "lu-1 gao_shun spear 5000 6,7", "wei-1 cao_ren spear 5000 15,0" }).ViewFor("lu");
            KnownUnit unit = view.Unit("lu-1");
            string Error(int fromCol, int fromRow, int col, int row) => Works.BuildError(view, unit, At(fromCol, fromRow), WorkKind.Tower, At(col, row));
            Assert.IsNull(Error(6, 7, 7, 7));
            Assert.IsNotNull(Error(6, 7, 6, 7), "제가 선 칸에는 짓지 못한다");
            Assert.IsNotNull(Error(6, 7, 8, 7), "두 칸 떨어진 곳");
            Assert.IsNotNull(Error(5, 7, 5, 6), "모래톱");
            Assert.IsNotNull(Error(4, 7, 3, 7), "숲");
            Assert.IsNotNull(Error(1, 8, 1, 7), "거점에서 너무 멀다");
            Assert.IsNotNull(Error(6, 5, 7, 6), "배 위");
            FactionView wei = River(new[] { "lu-1 gao_shun spear 5000 6,7", "wei-1 cao_ren spear 5000 12,8" }).ViewFor("wei");
            Assert.IsNotNull(Works.BuildError(wei, wei.Unit("wei-1"), At(12, 8), WorkKind.Tower, At(13, 8)), "치는 쪽에는 재료가 없다");
        }

        [Test]
        public void 화살탑은_다음_제_차례에_다_지어지고_그때부터_쏜다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 6,7", "wei-1 cao_ren spear 5000 6,5" }));
            battle.Move("lu-1", At(7, 7)).Do();
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(6, 7))).Do();
            FactionView view = battle.ViewFor("lu");
            KnownWork tower = view.Works.Single();
            Assert.IsFalse(tower.Done);
            Assert.AreEqual(tower.MaxDefense / 2, tower.Defense);
            Assert.AreEqual(1, view.Stock("lu", WorkKind.Tower), "재료가 하나 줄었다");
            Assert.IsTrue(view.Unit("lu-1").Own.Acted);
            List<ShotFired> First() => battle.EndTurn().Do().Events.OfType<ShotFired>().Where(s => s.ShooterId == tower.Id).ToList();
            Assert.AreEqual(0, First().Count, "짓는 동안은 쏘지 못한다");
            Assert.AreEqual(1, battle.EndTurn().Do().Events.OfType<WorkFinished>().Count());
            tower = battle.ViewFor("lu").Works.Single();
            Assert.IsTrue(tower.Done && tower.Defense == tower.MaxDefense);
            view = battle.ViewFor("lu");
            ShotForecast seen = view.ExpectShots(view.PlanAuto()).Single(s => s.ShooterId == tower.Id);
            ShotFired shot = First().Single();
            Assert.AreEqual((seen.TargetId, seen.Damage), (shot.TargetId, shot.Damage), "미리 본 것과 같다");
        }

        [Test]
        public void 화살탑은_배_위의_부대에_더_아프다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 7,7", "wei-1 cao_ren spear 5000 0,0" }));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(6, 7))).Do();
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("lu");
            KnownWork tower = view.Works.Single();
            int Hit(int col, int row)
            {
                FactionView there = view.WithUnitAt("wei-1", At(col, row));
                return Combat.ShotDamage(there, tower, there.Unit("wei-1"));
            }
            Assert.IsTrue(System.Math.Abs(Hit(5, 5) - Hit(6, 8) * 1.25 * 1.5) <= 1, $"{Hit(5, 5)}, {Hit(6, 8)}");
        }

        [Test]
        public void 여럿이_쏘면_앞에서_쏜_뒤의_병력으로_다음_표적을_고른다()
        {
            // 항구와 탑에서 모두 두 칸 안이고 병력이 비슷한 두 부대
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 8,7", "wei-1 cao_ren spear 5000 0,0", "wei-2 yue_jin spear 4900 1,0" }));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(7, 7))).Do();
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("lu").WithUnitAt("wei-1", At(7, 5)).WithUnitAt("wei-2", At(8, 5));
            List<ShotForecast> shots = view.ExpectShots(new List<AutoStep>()).ToList();
            Assert.AreEqual(2, shots.Count);
            Assert.AreEqual("wei-1", shots[0].TargetId, "거리가 같으면 병력이 많은 부대");
            Assert.AreEqual("wei-2", shots[1].TargetId, "항구가 쏜 뒤에는 이쪽이 많다");
        }

        [Test]
        public void 화살탑_둘레에서_적은_멈추고_탑_칸에는_아무도_들어가지_못한다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 12,7", "wei-1 cao_ren cavalry 5000 15,9" }));
            Assert.IsTrue(Spots(battle, "wei", "wei-1").Contains(At(11, 9)));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(13, 7))).Do();
            Assert.IsFalse(Spots(battle, "lu", "lu-1").Contains(At(13, 7)));
            List<HexCoord> spots = Spots(battle, "wei", "wei-1").ToList();
            Assert.IsFalse(spots.Contains(At(13, 7)));
            Assert.IsTrue(spots.Contains(At(13, 8)), "탑 옆에는 선다");
            Assert.IsNotNull(battle.SetOrder("lu-1", Order.March(At(13, 7))).Error);
        }

        [Test]
        public void 쇠사슬은_적의_배를_막고_주인의_배는_지나간다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 5,7", "lu-2 cao_xing bow 5000 7,4", "wei-1 cao_ren spear 5000 4,3" }));
            Assert.IsTrue(Spots(battle, "wei", "wei-1").Contains(At(4, 6)), "막기 전에는 모래톱에 내린다");
            Assert.IsNotNull(Works.BuildError(battle.ViewFor("lu"), battle.ViewFor("lu").Unit("lu-1"), At(5, 7), WorkKind.Chain, At(4, 5)), "물목에 닿지 않는다");
            battle.Move("lu-1", At(5, 6)).Do();
            battle.Act("lu-1", UnitAction.Build(WorkKind.Chain, At(3, 5))).Do();
            Assert.AreEqual(3, battle.ViewFor("lu").Works.Single().Cells.Count, "어느 칸을 눌러도 물목 전체를 막는다");
            List<HexCoord> theirs = Spots(battle, "wei", "wei-1").ToList();
            Assert.IsFalse(theirs.Any(c => c == At(4, 5) || c == At(4, 6) || c == At(5, 6)));
            Assert.IsTrue(theirs.Contains(At(4, 4)), "쇠사슬 앞까지는 간다");
            List<HexCoord> mine = Spots(battle, "lu", "lu-2").ToList();
            Assert.IsTrue(mine.Contains(At(4, 6)), "주인의 배는 지나간다");
            Assert.IsFalse(mine.Contains(At(4, 5)), "멈추지는 못한다");
            Assert.IsNotNull(battle.Act("lu-2", UnitAction.Build(WorkKind.Chain, At(3, 5))).Error, "재료도 자리도 없다");
        }

        [Test]
        public void 배가_들어온_물목에는_쇠사슬을_치지_못한다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 5,6", "wei-1 cao_ren spear 5000 3,5" }));
            Assert.IsNotNull(battle.Act("lu-1", UnitAction.Build(WorkKind.Chain, At(5, 5))).Error);
        }

        [Test]
        public void 쇠사슬은_옆_칸에서만_끊고_노병은_절반의_힘만_낸다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 5,6", "wei-1 cao_ren spear 6000 4,3", "wei-2 xiahou_yuan bow 9000 6,3" }));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Chain, At(4, 5))).Do();
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("wei");
            KnownWork chain = view.Works.Single();
            FactionView dry = view.WithUnitAt("wei-1", At(12, 8));
            Assert.AreEqual(Works.Raze(dry, dry.Unit("wei-1"), chain), Works.Raze(view, view.Unit("wei-1"), chain), "배에서도 힘이 줄지 않는다");
            Assert.IsNotNull(battle.Act("wei-2", UnitAction.Raze(chain.Id)).Error, "노병의 화살로는 끊지 못한다");
            SiegeForecast wall = view.PreviewSiege(view.Unit("wei-2"), view.Castle("castle"));
            Assert.IsTrue(System.Math.Abs(Works.Raze(view, view.Unit("wei-2"), chain) - wall.WallDamage / 2.0) <= 1);
            battle.Move("wei-1", At(4, 4)).Do();
            battle.Act("wei-1", UnitAction.Raze(chain.Id)).Do();
            battle.Move("wei-2", At(5, 4)).Do();
            WorkHit last = battle.Act("wei-2", UnitAction.Raze(chain.Id)).Do().Events.OfType<WorkHit>().Single();
            Assert.AreEqual(0, last.Work.Defense, "짓는 동안에는 두 부대가 한 턴에 끊는다");
            Assert.IsTrue(Spots(battle.ViewFor("wei").WithUnitAt("wei-2", At(6, 3)), "wei-2").Contains(At(5, 5)), "길이 다시 열린다");
        }

        [Test]
        public void 다_지은_화살탑은_두_번_쳐야_무너진다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 12,7", "wei-1 cao_ren spear 6000 15,8", "wei-2 xiahou_yuan bow 6000 15,9" }));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(13, 7))).Do();
            battle.Move("lu-1", At(9, 7));
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            FactionView view = battle.ViewFor("wei");
            KnownWork tower = view.Works.Single();
            Assert.IsTrue(tower.Done);
            battle.Move("wei-1", At(14, 7)).Do();
            WorkHit hit = battle.Act("wei-1", UnitAction.Raze(tower.Id)).Do().Events.OfType<WorkHit>().Single();
            Assert.IsTrue(hit.Work.Defense > 0);
            Assert.AreEqual(hit.Work.Defense, battle.ViewFor("wei").Works.Single().Defense);
            battle.Move("wei-2", At(15, 7)).Do();
            Assert.AreEqual(0, battle.Act("wei-2", UnitAction.Raze(tower.Id)).Do().Events.OfType<WorkHit>().Single().Work.Defense, "노병은 두 칸에서 친다");
            Assert.AreEqual(0, battle.ViewFor("wei").Works.Count);
        }

        [Test]
        public void 시설을_둔_칸으로는_밀려나지_않는다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 12,8", "wei-1 cao_ren spear 5000 9,9" }));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Tower, At(11, 8))).Do();
            FactionView view = battle.ViewFor("wei").WithUnitAt("wei-1", At(13, 8));
            Tactic push = view.Unit("wei-1").Profile.Tactics.First(t => t.Push);
            Assert.IsTrue(view.PreviewAttack(view.Unit("wei-1"), view.Unit("lu-1"), push).First(f => f.Response == Response.Counter).Crushed);
        }

        [Test]
        public void 맡긴_부대는_길을_막는_쇠사슬을_끊고_스스로_짓지는_않는다()
        {
            Battle battle = LuTurn(River(new[] { "lu-1 gao_shun spear 5000 5,6", "wei-1 cao_ren spear 9000 4,3", "wei-2 yue_jin spear 9000 3,3" }, player: "wei"));
            battle.Act("lu-1", UnitAction.Build(WorkKind.Chain, At(4, 5))).Do();
            battle.SetOrder("lu-1", Order.Guard("castle")).Do();
            battle.EndTurn().Do();
            battle.SetOrder("wei-1", Order.Capture("castle")).Do();
            battle.SetOrder("wei-2", Order.Capture("castle")).Do();
            FactionView view = battle.ViewFor("wei");
            foreach (AutoStep step in view.PlanAuto()) Assert.AreEqual(ActionKind.Raze, step.Action.Kind, step.Reason);
            battle.EndTurn().Do();
            Assert.AreEqual(0, battle.ViewFor("wei").Works.Count);
            Outcome turn = battle.EndTurn().Do();
            Assert.AreEqual(0, turn.Events.OfType<WorkBegun>().Count());
        }

        [Test]
        public void 지키는_AI는_쇠사슬과_화살탑을_짓고_치는_AI는_부수거나_돌아간다()
        {
            int begun = 0, broken = 0, landed = 0;
            for (uint seed = 1; seed <= 8; seed++)
            {
                Battle battle = TestBattle.Yanjin(seed);
                while (battle.WinnerId == null)
                {
                    FactionView view = battle.ViewFor(battle.ActiveFactionId);
                    List<BattleEvent> events = battle.RunAi(battle.ActiveFactionId).Events.ToList();
                    begun += events.OfType<WorkBegun>().Count();
                    broken += events.OfType<WorkHit>().Count(h => h.Work.Defense == 0);
                    landed += events.OfType<UnitMoved>().Count(m => m.UnitId.StartsWith("lu") && view.Map[m.Path[m.Path.Count - 1]] == Terrain.Shore);
                }
            }
            Assert.AreEqual(8 * 3, begun, "탑 둘과 쇠사슬 하나를 모두 쓴다");
            Assert.IsTrue(broken > 0, "부순 적이 없다");
            Assert.IsTrue(landed > 10, $"{landed}번 내렸다");
        }
    }
}
