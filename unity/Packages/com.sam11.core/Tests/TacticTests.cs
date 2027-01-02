using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>병과의 둘째 전법과, 자리를 바꾸거나 여럿을 맞히는 전법 (규칙서 RL-203, RL-226, RL-227)</summary>
    public sealed class TacticTests
    {
        private static HexCoord At(int col, int row) => TestBattle.At(col, row);

        private static readonly string[] Hooking = { "wei-1 cao_ren halberd 6000 9,7", "lu-1 gao_shun spear 6000 8,7" };
        private static readonly string[] Riding = { "wei-1 xiahou_dun cavalry 6000 9,7", "lu-1 gao_shun spear 6000 8,7" };
        private static readonly string[] Slipping = { "wei-1 xu_chu sword 6000 9,7", "lu-1 gao_shun spear 6000 8,7" };

        /// <summary>전법이 맞거나 빗나가는 시드를 찾아 전장과 사건을 돌려준다. 미리 본 값과 같은지도 여기서 본다.</summary>
        private static (Battle Battle, UnitAttacked Event, Outcome Outcome) Use(string tacticId, Response response, string[] units, bool hit = true, Action<Battle> before = null)
        {
            for (uint seed = 1; seed < 90; seed++)
            {
                Battle battle = TestBattle.Start(seed, units, player: "lu");
                before?.Invoke(battle);
                FactionView view = battle.ViewFor("wei");
                KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
                AttackForecast seen = view.PreviewAttack(mine, foe, mine.Profile.Tactics.Single(t => t.Id == tacticId)).Single(f => f.Response == response);
                Outcome outcome = battle.Act("wei-1", UnitAction.Attack("lu-1", tacticId)).Do();
                if (outcome.Question != null) outcome = battle.Respond(response).Do();
                UnitAttacked e = outcome.Events.OfType<UnitAttacked>().Single();
                if (e.Hit != hit || e.Crit || e.Response != response) continue;
                if (hit)
                {
                    Assert.AreEqual(Math.Min(seen.Damage, foe.Troops), e.Damage);
                    Assert.AreEqual(seen.FoeTo, e.FoeTo);
                    Assert.AreEqual(seen.SelfTo, e.SelfTo);
                    Assert.AreEqual(Hurt(seen.Splash), Hurt(e.Splash));
                    if (seen.Silenced) Assert.IsFalse(e.Countered);
                }
                return (battle, e, outcome);
            }
            throw new InvalidOperationException("맞는 시드가 없다");
        }

        private static string Hurt(IEnumerable<Splash> splash) => string.Join(" ", splash.Select(s => $"{s.UnitId}:{s.Damage}:{s.Troops}"));

        private static void Stand(Battle battle, HexCoord mine, HexCoord foe)
        {
            Assert.AreEqual(mine, battle.ViewFor("wei").Unit("wei-1").Coord);
            Assert.AreEqual(foe, battle.ViewFor("wei").Unit("lu-1").Coord);
        }

        [Test]
        public void 걸어_당기면_굳게_지켜도_내가_있던_칸으로_끌려온다()
        {
            foreach (Response response in new[] { Response.Counter, Response.Hold, Response.Yield })
                Stand(Use("halberd_hook", response, Hooking).Battle, At(10, 7), At(9, 7));
            (Battle battle, _, _) = Use("halberd_hook", Response.Yield, Hooking, false);
            Assert.AreEqual(At(9, 7), battle.ViewFor("wei").Unit("wei-1").Coord, "빗나가면 그대로다");
        }

        [Test]
        public void 내_뒤가_막혀_있으면_끌어오지_못한다()
        {
            (Battle battle, UnitAttacked e, _) = Use("halberd_hook", Response.Hold, Hooking.Append("wei-2 yue_jin spear 3000 10,7").ToArray());
            Stand(battle, At(9, 7), At(8, 7));
            Assert.IsTrue(e.Damage > 0 && !e.FoeTo.HasValue && !e.Crushed);
        }

        [Test]
        public void 파고들면_자리가_바뀌고_굳게_지키면_비켜_주지_않는다()
        {
            Stand(Use("sword_slip", Response.Counter, Slipping).Battle, At(8, 7), At(9, 7));
            Stand(Use("sword_slip", Response.Hold, Slipping).Battle, At(9, 7), At(8, 7));
        }

        [Test]
        public void 가로지르면_뒤로_나가고_반격을_받지_않는다()
        {
            (Battle battle, UnitAttacked e, _) = Use("cavalry_cross", Response.Counter, Riding);
            Stand(battle, At(7, 7), At(8, 7));
            Assert.IsFalse(e.Countered);
            Stand(Use("cavalry_cross", Response.Hold, Riding).Battle, At(9, 7), At(8, 7));
            (battle, _, _) = Use("cavalry_cross", Response.Counter, Riding.Append("lu-2 cao_xing bow 3000 7,7").ToArray());
            Stand(battle, At(9, 7), At(8, 7));
        }

        [Test]
        public void 꿰뚫기는_바로_뒤의_적까지_찌른다()
        {
            string[] units = { "wei-1 yue_jin spear 6000 9,7", "lu-1 gao_shun spear 6000 8,7", "lu-2 cao_xing bow 3000 7,7", "lu-3 hou_cheng bow 3000 8,8", "wei-2 cao_ren spear 3000 7,8" };
            (Battle battle, UnitAttacked e, _) = Use("spear_skewer", Response.Hold, units);
            Assert.AreEqual("lu-2", e.Splash.Single().UnitId);
            Assert.AreEqual(3000 - e.Splash[0].Damage, battle.ViewFor("lu").Unit("lu-2").Troops);
            Assert.AreEqual(0, Use("spear_skewer", Response.Yield, units, false).Event.Splash.Count, "피하면 뒤의 부대도 다치지 않는다");
        }

        [Test]
        public void 화살비는_옆에_붙은_적_모두를_쏘고_물러나도_맞는다()
        {
            string[] units = { "wei-1 xiahou_yuan bow 6000 10,7", "lu-1 gao_shun spear 6000 8,7", "lu-2 cao_xing bow 3000 7,7", "lu-3 hou_cheng bow 3000 8,8", "lu-4 song_xian bow 3000 5,7", "wei-2 cao_ren spear 3000 9,7" };
            (Battle battle, UnitAttacked e, _) = Use("bow_rain", Response.Hold, units);
            Assert.AreEqual("lu-2 lu-3", string.Join(" ", e.Splash.Select(s => s.UnitId).OrderBy(i => i)));
            Assert.AreEqual(3000, battle.ViewFor("wei").Unit("wei-2").Troops, "내 편은 맞지 않는다");
            FactionView view = TestBattle.Start(1, units).ViewFor("wei");
            KnownUnit mine = view.Unit("wei-1"), foe = view.Unit("lu-1");
            double Chance(Response r) => view.PreviewAttack(mine, foe, mine.Profile.Tactics.Single(t => t.Id == "bow_rain")).Single(f => f.Response == r).HitChance;
            Assert.IsTrue(Chance(Response.Hold) == 1, "굳게 지키면 반드시 맞는다");
            view = view.WithUnitAt("wei-2", At(12, 7));
            Assert.IsTrue(Chance(Response.Yield) > view.PreviewAttack(mine, foe).Single(f => f.Response == Response.Yield).HitChance * 1.5);
        }

        [Test]
        public void 함께_맞은_부대도_병력이_다하면_무너진다()
        {
            string[] units = { "wei-1 yue_jin spear 9000 9,7", "lu-1 gao_shun spear 6000 8,7", "lu-2 cao_xing bow 200 7,7" };
            (Battle battle, UnitAttacked e, Outcome outcome) = Use("spear_skewer", Response.Hold, units);
            Assert.AreEqual(0, e.Splash.Single().Troops);
            Assert.AreEqual("lu-2", outcome.Events.OfType<UnitRouted>().Single().UnitId);
            Assert.IsNull(battle.ViewFor("wei").Unit("lu-2"));
        }

        [Test]
        public void 둘째_전법은_부대에_적성이_A인_장수가_있어야_쓴다()
        {
            string Names(string officers) => string.Join(" ", TestBattle.Start(1, new[] { $"wei-1 {officers} sword 6000 9,7", "lu-1 gao_shun spear 6000 8,7" })
                .ViewFor("wei").Unit("wei-1").Profile.Tactics.Select(t => t.Id));
            Assert.AreEqual("sword_opening", Names("xun_yu"));
            Assert.AreEqual("sword_opening sword_slip", Names("xun_yu+cao_ren"), "부장의 적성으로도 된다");
            Battle battle = TestBattle.Start(1, new[] { "wei-1 xun_yu sword 6000 9,7", "lu-1 gao_shun spear 6000 8,7" });
            Assert.AreEqual("sword_slip", battle.ViewFor("wei").Unit("wei-1").Profile.Locked.Single().Id);
            Assert.IsFalse(battle.Act("wei-1", UnitAction.Attack("lu-1", "sword_slip")).Ok);
        }

        [Test]
        public void 발이_묶이면_저를_옮기는_전법을_써도_제자리에_있는다()
        {
            string[] units = { "lu-1 gao_shun halberd 6000 8,7", "wei-1 cao_ren halberd 6000 9,7" };
            for (uint seed = 1; seed < 60; seed++)
            {
                Battle battle = TestBattle.Start(seed, units);
                battle.EndTurn().Do();
                if (!battle.Act("lu-1", UnitAction.Attack("wei-1", "halberd_snare")).Do().Events.OfType<UnitAttacked>().Single().Hit) continue;
                battle.EndTurn().Do();
                FactionView view = battle.ViewFor("wei");
                KnownUnit mine = view.Unit("wei-1");
                Assert.IsTrue(mine.Bound);
                foreach (AttackForecast f in view.PreviewAttack(mine, view.Unit("lu-1"), mine.Profile.Tactics.Single(t => t.Id == "halberd_hook")))
                    Assert.IsTrue(f.FoeTo == null && f.SelfTo == null);
                return;
            }
            throw new InvalidOperationException("맞는 시드가 없다");
        }

        [Test]
        public void 물과_뭍을_넘나들며_끌거나_바꾸지_않는다()
        {
            string[] rows =
            {
                "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~", "~~~~~~~~~~~~~~~~",
                "....ss..@@@.....", "................", "................", "................",
            };
            FactionView View(string unit) => TestBattle.Start(1, new[] { unit, "lu-1 gao_shun spear 5000 12,9" }, rows: rows, gate: (9, 6)).ViewFor("wei")
                .WithUnitAt("lu-1", At(4, 5)).WithUnitAt("wei-1", At(4, 6));
            foreach (string unit in new[] { "wei-1 cao_ren halberd 5000 9,9", "wei-1 xu_chu sword 5000 9,9", "wei-1 cao_ren cavalry 5000 9,9" })
            {
                FactionView view = View(unit);
                KnownUnit mine = view.Unit("wei-1");
                Assert.IsTrue(view.Afloat(view.Unit("lu-1").Coord) && !view.Afloat(mine.Coord));
                foreach (AttackForecast f in view.PreviewAttack(mine, view.Unit("lu-1"), mine.Profile.Tactics.Single(t => t.Shift >= Shift.Pull)))
                    Assert.IsTrue(f.FoeTo == null && f.SelfTo == null);
            }
        }

        [Test]
        public void AI는_둘째_전법도_쓰고_지키는_부대는_거점에서_멀어지지_않는다()
        {
            var used = new HashSet<string>();
            foreach (Func<uint, Battle> field in new Func<uint, Battle>[] { s => TestBattle.Luoyang(s), s => TestBattle.Hulao(s), s => TestBattle.Puyang(s) })
                for (uint seed = 1; seed <= 6; seed++)
                {
                    Battle battle = field(seed);
                    while (battle.WinnerId == null)
                    {
                        string side = battle.ActiveFactionId;
                        foreach (UnitAttacked e in battle.RunAi(side).Do().Events.OfType<UnitAttacked>().Where(e => e.Tactic != null))
                        {
                            used.Add(e.Tactic.Id);
                            FactionView view = battle.ViewFor(side);
                            Order order = view.Unit(e.AttackerId)?.Own.Order;
                            if (e.SelfTo.HasValue && order?.Kind == OrderKind.Guard)
                                Assert.IsTrue(Battlefields.Distance(e.SelfTo.Value, view.Castle(order.TargetId)) <= 2, e.Tactic.Name);
                        }
                    }
                }
            foreach (string id in new[] { "halberd_hook", "spear_skewer", "bow_rain" }) Assert.IsTrue(used.Contains(id), id);
        }
    }
}
