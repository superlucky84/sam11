using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>관문을 돌아가는 숨은 산길 (규칙서 RL-424~428, DC-53)</summary>
    public sealed class TrailTests
    {
        private static readonly (int Col, int Row)[] Path = { (9, 2), (8, 1), (7, 1), (6, 1), (5, 1), (5, 2) };

        /// <summary>왼쪽이 여포군이 지키는 안쪽인 골짜기. 산길은 관문의 북쪽 산을 넘는다.</summary>
        private static Battle Pass(string[] units, string knows = "lu", string player = null, int garrison = 5000)
        {
            string[] rows =
            {
                "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "......#^........", "......#.........", "......#.........",
                "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^",
            };
            return TestBattle.Start(1, units, garrison, 4000, rows: rows, player: player, gate: (6, 4), thick: true, trail: Path, knows: knows);
        }

        private static List<(int Col, int Row)> Spots(FactionView view, string unitId) => view.Reachable(view.Unit(unitId)).Select(r => Hex.ToOffset(r.Coord)).ToList();

        private static void Next(Battle battle, string factionId)
        {
            do battle.EndTurn().Do();
            while (battle.ActiveFactionId != factionId);
        }

        [Test]
        public void 산길은_아는_쪽의_지도에만_있고_아는_쪽만_들어간다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren spear 5000 9,3", "lu-1 gao_shun spear 5000 4,3" });
            FactionView wei = battle.ViewFor("wei"), lu = battle.ViewFor("lu");
            Assert.AreEqual(Terrain.Mountain, wei.Map[TestBattle.At(8, 1)]);
            Assert.AreEqual(Terrain.Trail, lu.Map[TestBattle.At(8, 1)]);
            Assert.AreEqual(0, wei.Trails.Count);
            Assert.AreEqual(1, lu.Trails.Count);
            Assert.IsTrue(wei.TrailRumor);
            Assert.IsFalse(Spots(wei, "wei-1").Any(Path.Contains));
            Assert.IsTrue(Spots(lu, "lu-1").Contains((5, 2)));
            Assert.IsFalse(battle.Move("wei-1", TestBattle.At(9, 2)).Ok);
            Assert.IsFalse(battle.SetOrder("wei-1", Order.March(TestBattle.At(8, 1))).Ok);
        }

        [Test]
        public void 산길은_병과와_상관없이_한_턴에_세_칸이고_병기는_못_간다()
        {
            foreach ((string branch, int cells) in new[] { ("spear", 3), ("bow", 3), ("cavalry", 3), ("ram", 0) })
            {
                FactionView view = Pass(new[] { $"wei-1 cao_ren {branch} 5000 9,3", "lu-1 gao_shun spear 5000 1,4" }, "wei").ViewFor("wei");
                Assert.AreEqual(cells, Spots(view, "wei-1").Count(Path.Contains), branch);
            }
        }

        [Test]
        public void 산길을_지나면_칸마다_병사와_기력을_잃고_취소하지_못한다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren spear 5000 9,3", "lu-1 gao_shun spear 5000 1,4" }, "wei");
            FactionView before = battle.ViewFor("wei");
            Assert.AreEqual(3, before.TrailSteps(before.Unit("wei-1"), TestBattle.At(7, 1)));
            Assert.AreEqual(0, before.TrailSteps(before.Unit("wei-1"), TestBattle.At(10, 3)));
            UnitMoved move = battle.Move("wei-1", TestBattle.At(7, 1)).Do().Events.OfType<UnitMoved>().Single();
            Assert.AreEqual(300, move.Loss);
            Assert.AreEqual(9, move.MoraleLoss);
            KnownUnit unit = battle.ViewFor("wei").Unit("wei-1");
            Assert.AreEqual(4700, unit.Troops);
            Assert.AreEqual(71, unit.Morale);
            Assert.IsFalse(unit.Own.CanUndo);
            Assert.IsFalse(battle.UndoMove("wei-1").Ok);
        }

        [Test]
        public void 산길에서_치는_미리보기는_가면서_잃는_것까지_셈한다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren spear 5000 11,3", "lu-1 gao_shun spear 5000 9,3" });
            battle.EndTurn().Do();
            battle.Move("lu-1", TestBattle.At(8, 1)).Do();
            battle.EndTurn().Do();
            string Look(FactionView v) => $"{v.Unit("wei-1").Troops} {v.Unit("wei-1").Morale} " + string.Join(" ", v.PreviewAttack(v.Unit("wei-1"), v.Unit("lu-1")).Select(f => $"{f.Response} {f.HitChance} {f.Damage} {f.CounterDamage}"));
            string before = Look(battle.ViewFor("wei").WithUnitAt("wei-1", TestBattle.At(9, 2)));
            battle.Move("wei-1", TestBattle.At(9, 2)).Do();
            Assert.AreEqual(Look(battle.ViewFor("wei")), before);
            Assert.AreEqual(4900, battle.ViewFor("wei").Unit("wei-1").Troops);
        }

        [Test]
        public void 산길에_선_부대를_보면_상대도_그_길을_기억한다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren spear 5000 4,3", "lu-1 gao_shun spear 5000 1,4", "lu-2 cao_xing spear 5000 14,4" }, "wei");
            Assert.AreEqual(0, battle.ViewFor("lu").Trails.Count);
            Assert.IsFalse(battle.Move("wei-1", TestBattle.At(5, 2)).Do().Events.OfType<TrailFound>().Any(), "상대가 알아챈 것은 알려 주지 않는다");
            Assert.AreEqual(1, battle.ViewFor("lu").Trails.Count, "들어서면 보인다");
            battle.EndTurn().Do();
            battle.EndTurn().Do();
            battle.Move("wei-1", TestBattle.At(4, 3)).Do();
            Assert.AreEqual(1, battle.ViewFor("lu").Trails.Count, "떠난 뒤에도 기억한다");
        }

        [Test]
        public void 부장을_보내면_지력에_따라_돌아와_둘레의_산길을_알려_준다()
        {
            foreach ((string deputy, int turns) in new[] { ("chen_gong", 1), ("li_dian", 2), ("wei_xu", 3) })
            {
                Battle battle = Pass(new[] { $"wei-1 cao_ren+{deputy} spear 5000 9,4", "lu-1 gao_shun spear 5000 1,4" });
                Assert.AreEqual(turns, Trails.ScoutTurns(battle.ViewFor("wei").Rules, battle.ViewFor("wei").Unit("wei-1").Officers[1].Stats));
                Assert.IsTrue(battle.SendScout("wei-1", deputy).Do().Events.OfType<ScoutMoved>().Single().Left);
                for (int i = 1; i <= turns; i++)
                {
                    Assert.AreEqual(turns - i + 1, battle.ViewFor("wei").Unit("wei-1").Own.ScoutBack, deputy);
                    Assert.AreEqual(0, battle.ViewFor("wei").Trails.Count, deputy);
                    Next(battle, "wei");
                }
                FactionView view = battle.ViewFor("wei");
                Assert.AreEqual(1, view.Trails.Count, deputy);
                Assert.AreEqual(Terrain.Trail, view.Map[TestBattle.At(6, 1)]);
                Assert.IsNull(view.Unit("wei-1").Away);
                Assert.AreEqual(2, view.Unit("wei-1").Officers.Count);
            }
        }

        [Test]
        public void 옮긴_자리에서_부장을_보내면_이동을_취소하지_못한다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren+chen_gong spear 5000 14,4", "lu-1 gao_shun spear 5000 1,4" });
            battle.Move("wei-1", TestBattle.At(12, 4)).Do();
            Assert.IsTrue(battle.ViewFor("wei").Unit("wei-1").Own.CanUndo);
            battle.SendScout("wei-1", "chen_gong").Do();
            Assert.IsFalse(battle.ViewFor("wei").Unit("wei-1").Own.CanUndo);
            Assert.IsFalse(battle.UndoMove("wei-1").Ok);
        }

        [Test]
        public void 네_칸보다_먼_산길은_찾지_못한다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren+chen_gong spear 5000 14,4", "lu-1 gao_shun spear 5000 1,4" });
            battle.SendScout("wei-1", "chen_gong").Do();
            Next(battle, "wei");
            Assert.IsNull(battle.ViewFor("wei").Unit("wei-1").Away);
            Assert.AreEqual(0, battle.ViewFor("wei").Trails.Count);
        }

        [Test]
        public void 나간_동안_부대는_그_장수의_능력을_잃고_상대는_빈자리만_알아본다()
        {
            Battle battle = Pass(new[] { "wei-1 cao_ren+chen_gong spear 5000 9,4", "lu-1 gao_shun spear 5000 1,4" });
            Assert.IsFalse(battle.SendScout("wei-1", "cao_ren").Ok, "주장은 못 보낸다");
            Assert.AreEqual(91, battle.ViewFor("wei").Unit("wei-1").Profile.Stats.Intel);
            battle.SendScout("wei-1", "chen_gong").Do();
            Assert.IsFalse(battle.SendScout("wei-1", "chen_gong").Ok, "이미 나갔다");
            foreach (string viewer in new[] { "wei", "lu" })
            {
                KnownUnit unit = battle.ViewFor(viewer).Unit("wei-1");
                Assert.AreEqual(68, unit.Profile.Stats.Intel, viewer);
                Assert.AreEqual("chen_gong", unit.Away.Id, viewer);
                Assert.AreEqual(1, unit.Officers.Count, viewer);
            }
            Assert.IsNull(battle.ViewFor("lu").Unit("wei-1").Own);
            Assert.IsTrue(battle.ViewFor("wei").Unit("wei-1").Own.CanMove, "이동과 행동은 쓰지 않는다");
            battle.EndTurn().Do();
            Assert.IsFalse(battle.EndTurn().Do().Events.Any(e => e is ScoutMoved || e is TrailFound), "상대는 돌아온 것과 찾은 것을 모른다");
        }

        [Test]
        public void 소문이_없는_전장에서는_보낼_까닭이_없다()
        {
            Battle battle = TestBattle.Start(1, new[] { "wei-1 cao_ren+chen_gong spear 5000 9,4", "lu-1 gao_shun spear 5000 1,1" });
            Assert.IsFalse(battle.ViewFor("wei").TrailRumor);
            Assert.IsFalse(battle.SendScout("wei-1", "chen_gong").Ok);
        }

        [Test]
        public void 관문의_뒤는_두껍지_않다()
        {
            FactionView view = Pass(new[] { "wei-1 cao_ren spear 5000 7,4", "lu-1 gao_shun spear 5000 1,4" }, "wei").ViewFor("wei");
            SiegeForecast front = view.PreviewSiege(view.Unit("wei-1"), view.Castle("castle"));
            view = view.WithUnitAt("wei-1", TestBattle.At(5, 4));
            SiegeForecast back = view.PreviewSiege(view.Unit("wei-1"), view.Castle("castle"));
            Assert.IsFalse(front.Behind);
            Assert.IsTrue(back.Behind);
            Assert.IsTrue(Math.Abs(front.WallDamage * 2 - back.WallDamage) <= 2);
            Assert.AreEqual(front.CounterDamage, back.CounterDamage);
        }

        [Test]
        public void 산길에서는_더_다치고_물러나지_못하며_밀리면_부딪친다()
        {
            FactionView view = Pass(new[] { "wei-1 cao_ren spear 5000 9,4", "lu-1 gao_shun spear 5000 5,3" }).ViewFor("lu").WithUnitAt("wei-1", TestBattle.At(5, 2));
            KnownUnit attacker = view.Unit("lu-1"), on = view.Unit("wei-1");
            Tactic push = attacker.Profile.Tactics.First(t => t.Push);
            Assert.IsFalse(view.PreviewAttack(attacker, on).Any(f => f.Response == Response.Yield));
            Assert.IsTrue(view.PreviewAttack(attacker, on, push).Any(f => f.Crushed));
            AttackForecast Hold(FactionView v) => v.PreviewAttack(v.Unit("lu-1"), v.Unit("wei-1")).First(f => f.Response == Response.Hold);
            FactionView plain = view.WithUnitAt("lu-1", TestBattle.At(3, 4)).WithUnitAt("wei-1", TestBattle.At(4, 4));
            Assert.IsTrue(Math.Abs(Hold(plain).Damage * 1.2 - Hold(view).Damage) <= 2);
        }

        [Test]
        public void 밀어내기_미리보기로_모르는_산길이_새지_않는다()
        {
            // 산길의 입구 앞에 선 적을 산 쪽으로 민다. 아는 쪽과 모르는 쪽의 결과가 같아야 한다.
            string[] units = { "wei-1 cao_ren spear 5000 9,4", "lu-1 gao_shun spear 5000 9,3" };
            string Look(string knows)
            {
                FactionView view = Pass(units, knows).ViewFor("wei");
                KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
                Assert.AreEqual(1, Hex.Distance(mine.Coord, foe.Coord));
                return string.Join(" ", view.PreviewAttack(mine, foe, mine.Profile.Tactics.First(t => t.Push)).Select(f => $"{f.Response} {f.PushTo} {f.Crushed} {f.Damage} {f.YieldTo}"));
            }
            Assert.AreEqual(Look("wei"), Look("lu"));
        }

        [Test]
        public void 호로관에서_치는_AI는_산길로_돌고_지키는_AI는_출구를_막는다()
        {
            int raids = 0, blocks = 0;
            for (uint seed = 1; seed <= 6; seed++)
            {
                Battle battle = TestBattle.Hulao(seed);
                Assert.AreEqual(0, battle.ViewFor("lu").Trails.Count);
                Assert.AreEqual(2, battle.ViewFor("wei").Trails.Count);
                bool raided = false, blocked = false;
                while (battle.WinnerId == null)
                {
                    string side = battle.ActiveFactionId;
                    battle.RunAi(side).Do();
                    FactionView view = battle.ViewFor("wei");
                    KnownCastle gate = view.Castle("hulao");
                    bool On(KnownUnit u) => view.Map[u.Coord] == Terrain.Trail;
                    raided |= view.Units.Any(u => u.FactionId == "lu" && On(u));
                    blocked |= side == "wei" && view.Units.Any(u => u.FactionId == "wei" && !On(u) && view.Trails.Any(t => t.Cells.Any(c => gate.Behind(c) && Hex.Distance(c, u.Coord) == 1)))
                        && view.Units.Any(u => u.FactionId == "lu" && On(u));
                }
                if (raided) raids++;
                if (blocked) blocks++;
            }
            Assert.AreEqual(6, raids);
            Assert.IsTrue(blocks >= 4, $"막으러 간 판 {blocks}");
        }

        [Test]
        public void 관문_바로_뒤가_꽉_차_있어도_치는_AI는_산길로_돈다()
        {
            Battle battle = TestBattle.Hulao(5);
            bool raided = false;
            while (battle.WinnerId == null && battle.Turn < 9)
            {
                // 지키는 쪽은 아무 명령도 내리지 않아 관문 바로 뒤에 머문다.
                if (battle.ActiveFactionId == "wei") battle.EndTurn().Do();
                else battle.RunAi("lu").Do();
                FactionView view = battle.ViewFor("wei");
                raided |= view.Units.Any(u => u.FactionId == "lu" && view.Castle("hulao").Behind(u.Coord));
            }
            Assert.IsTrue(raided);
        }

        [Test]
        public void 산길의_가운데가_들판에_닿으면_자료_오류다()
        {
            string Hulao(string name) => TestFiles.ReadData(name).Replace("\"id\": \"south\", \"name\": \"남쪽 산길\", \"knownBy\": [\"wei\"], \"cells\": [", "\"id\": \"south\", \"name\": \"남쪽 산길\", \"knownBy\": [\"none\"], \"cells\": [{\"q\": 5, \"r\": 10}, ");
            FormatException error = Assert.Throws<FormatException>(() => GameData.Load(Hulao, "battle-hulao.json"));
            Assert.IsTrue(error.Message.Contains("남쪽 산길"), error.Message);
            Assert.IsTrue(error.Message.Contains("모르는 세력"), error.Message);
        }
    }
}
