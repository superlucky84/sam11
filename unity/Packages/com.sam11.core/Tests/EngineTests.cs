using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>공성 병기 (규칙서 RL-404, RL-420~423)</summary>
    public sealed class EngineTests
    {
        private static HexCoord At(int col, int row) => TestBattle.At(col, row);

        /// <summary>왼쪽 위에 성이 있는 들판. 성은 1~3열, 2~4행이다.</summary>
        private static FactionView Field(string wei, string lu = "lu-1 gao_shun spear 5000 12,8", bool thick = true, string faction = "wei") =>
            TestBattle.Start(1, new[] { wei, lu }, 5000, 9000, thick: thick).ViewFor(faction);

        private static SiegeForecast Siege(string wei, bool thick = true)
        {
            FactionView view = Field(wei, thick: thick);
            return view.PreviewSiege(view.Unit("wei-1"), view.Castle("castle"));
        }

        /// <summary>반올림만큼의 차이는 같다고 본다.</summary>
        private static void Near(double expected, double actual, string why = "") =>
            Assert.IsTrue(Math.Abs(expected - actual) <= 2, $"{why} {expected}이어야 하는데 {actual}");

        [Test]
        public void 병기의_적성과_힘은_무력이_아니라_지력이_정한다()
        {
            UnitProfile Ram(string officers) => Field($"wei-1 {officers} ram 5000 8,5").Unit("wei-1").Profile;
            Assert.AreEqual((Aptitude.S, 94), (Ram("xun_yu").Aptitude, Ram("xun_yu").Force));
            Assert.AreEqual((Aptitude.B, 68), (Ram("cao_ren").Aptitude, Ram("cao_ren").Force));
            Assert.AreEqual(Aptitude.C, Ram("xu_chu").Aptitude, "무력이 높아도 병기는 못 다룬다");
            Assert.AreEqual((Aptitude.S, 94), (Ram("cao_ren+xun_yu").Aptitude, Ram("cao_ren+xun_yu").Force), "책사가 부장이면 그 지력을 쓴다");
            Assert.IsTrue(Siege("wei-1 cao_ren+xun_yu ram 5000 4,3").WallDamage > Siege("wei-1 cao_ren ram 5000 4,3").WallDamage * 1.2);
            Assert.AreEqual(86, Field("wei-1 cao_ren spear 5000 8,5").Unit("wei-1").Profile.Force, "병기가 아니면 무력이다");
        }

        [Test]
        public void 충차는_두꺼운_성벽에도_제_힘을_다_내지만_수비병은_거의_다치지_않는다()
        {
            SiegeForecast ram = Siege("wei-1 cao_ren ram 5000 4,3"), men = Siege("wei-1 cao_ren spear 5000 4,3");
            Assert.AreEqual(Siege("wei-1 cao_ren ram 5000 4,3", thick: false).WallDamage, ram.WallDamage);
            Assert.IsTrue(ram.WallDamage > men.WallDamage * 4, $"{ram.WallDamage}, {men.WallDamage}");
            Assert.IsTrue(ram.TroopsDamage < men.TroopsDamage, $"{ram.TroopsDamage}, {men.TroopsDamage}");
            Assert.AreEqual(men.CounterDamage, ram.CounterDamage, "성벽 밑의 반격은 지붕이 막지 못한다");
            FactionView view = Field("wei-1 cao_ren ram 5000 5,3");
            Assert.IsFalse(Combat.InRange(view, view.Unit("wei-1"), view.Castle("castle")), "바로 붙어야 친다");
        }

        [Test]
        public void 정란은_세_칸에서_수비병을_쓰러뜨리고_반격을_받지_않는다()
        {
            SiegeForecast far = Siege("wei-1 xun_yu belfry 5000 6,3"), near = Siege("wei-1 xun_yu belfry 5000 5,3"), men = Siege("wei-1 xun_yu bow 5000 5,3");
            Assert.AreEqual(0, far.CounterDamage);
            Assert.IsTrue(near.CounterDamage > 0, "두 칸 안에서는 성벽의 화살이 닿는다");
            Assert.IsTrue(far.TroopsDamage > men.TroopsDamage * 3, $"{far.TroopsDamage}, {men.TroopsDamage}");
            Assert.IsTrue(far.WallDamage < far.TroopsDamage / 3);
            FactionView view = Field("wei-1 xun_yu belfry 5000 7,3");
            Assert.IsFalse(Combat.InRange(view, view.Unit("wei-1"), view.Castle("castle")), "네 칸은 닿지 않는다");
        }

        [Test]
        public void 정란은_성벽_너머의_부대도_가려지지_않고_쏘지만_옆_칸에는_약하다()
        {
            AttackForecast Shoot(string branch, int col)
            {
                string[] rows =
                {
                    "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "......#^........", "......#.........", "......#.........",
                    "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^", "^^^^^^^^^^^^^^^^",
                };
                FactionView view = TestBattle.Start(1, new[] { $"wei-1 xun_yu {branch} 5000 {col},4", $"lu-1 gao_shun spear 5000 {(col == 7 ? 5 : 10)},4" }, rows: rows, gate: (6, 4)).ViewFor("wei");
                return view.PreviewAttack(view.Unit("wei-1"), view.Unit("lu-1")).First(f => f.Response == Response.Hold);
            }
            Assert.IsTrue(Shoot("bow", 7).Sheltered);
            Assert.IsFalse(Shoot("belfry", 7).Sheltered);
            Near(Shoot("belfry", 8).Damage, Shoot("belfry", 7).Damage);
            Near(Shoot("belfry", 8).Damage * .5, Shoot("belfry", 9).Damage, "옆 칸");
        }

        [Test]
        public void 충차의_지붕은_성에서_쏜_화살과_노병의_화살을_막는다()
        {
            int Shot(string branch)
            {
                FactionView view = Field($"wei-1 xun_yu {branch} 5000 5,3");
                return Combat.ShotDamage(view, view.Castle("castle"), view.Unit("wei-1"));
            }
            Near(Shot("belfry") * .5, Shot("ram"));
            int Hit(string from, string to)
            {
                FactionView view = Field($"wei-1 xun_yu {to} 5000 8,7", $"lu-1 cao_xing {from} 5000 9,7", faction: "lu");
                return view.PreviewAttack(view.Unit("lu-1"), view.Unit("wei-1")).First(f => f.Response == Response.Hold).Damage;
            }
            Near(Hit("bow", "belfry") * .5, Hit("bow", "ram"));
            Assert.IsTrue(Hit("cavalry", "ram") > Hit("bow", "ram") * 2, "기병에게는 잡힌다");
        }

        [Test]
        public void 병기는_바퀴가_구를_땅으로만_가고_흘려_물러나지_못하고_전법이_없다()
        {
            string[] rows =
            {
                "................", "................", "..CC............", ".CCC............", "..CC............",
                "................", "......fff.......", "......f.o.......", "......foo.......", "................",
            };
            FactionView view = TestBattle.Start(1, new[] { "wei-1 cao_ren ram 5000 7,7", "lu-1 gao_shun spear 5000 9,7" }, rows: rows).ViewFor("wei");
            KnownUnit ram = view.Unit("wei-1");
            Assert.AreEqual(0, view.Reachable(ram).Count(), "숲과 여울로 둘러싸였다");
            var guided = new MoveProfile(Branch.Ram) { AllowMountain = true, IgnoreForestPenalty = true, IgnoreFordPenalty = true };
            foreach (Terrain terrain in new[] { Terrain.Forest, Terrain.Ford, Terrain.Mountain, Terrain.River })
                Assert.AreEqual(Movement.Impassable, Movement.TerrainCost(terrain, guided), $"{terrain}: 산길을 아는 장수가 끌어도 못 간다");
            Assert.AreEqual(0, ram.Profile.Tactics.Count);
            FactionView open = Field("wei-1 cao_ren ram 5000 8,7", "lu-1 gao_shun spear 5000 9,7", faction: "lu");
            Assert.AreEqual("Counter, Hold", string.Join(", ", open.PreviewAttack(open.Unit("lu-1"), open.Unit("wei-1")).Select(f => f.Response)));
        }

        [Test]
        public void 정란이_성을_치러_다가갈_때는_화살이_닿지_않는_세_칸에_선다()
        {
            FactionView view = TestBattle.Start(1, new[] { "wei-1 cao_ren belfry 5000 8,3", "lu-1 gao_shun spear 5000 15,9" }, thick: true).ViewFor("wei");
            HexCoord? spot = view.SpotAgainst(view.Unit("wei-1"), view.Castles.Single());
            Assert.AreEqual(3, Battlefields.Distance(spot.Value, view.Castles.Single()));
        }

        [Test]
        public void 맡긴_병기는_눈앞의_약한_적을_쫓지_않고_성으로_간다()
        {
            AutoStep Plan(string branch)
            {
                Battle battle = TestBattle.Start(1, new[] { $"wei-1 yue_jin {branch} 6000 8,5", "lu-1 cao_xing bow 800 11,5" }, thick: true);
                battle.SetOrder("wei-1", Order.Capture("castle")).Do();
                return battle.ViewFor("wei").PlanAuto().Single();
            }
            Assert.AreEqual(ActionKind.Attack, Plan("cavalry").Action.Kind, "맹진은 약한 적을 쫓는다");
            AutoStep ram = Plan("ram");
            Assert.AreEqual(ActionKind.Wait, ram.Action.Kind, ram.Reason);
            Assert.IsTrue(Hex.Distance(ram.MoveTo.Value, At(3, 3)) < Hex.Distance(At(8, 5), At(3, 3)));
        }

        [Test]
        public void 두꺼운_성을_지키는_쪽은_병기가_다가오면_나가서_친다()
        {
            // 병력은 치는 쪽이 많아 지키는 쪽은 성에 붙어 있으려 한다.
            Order Choose(int col)
            {
                FactionView view = Field($"wei-1 cao_ren ram 9000 {col},3", "lu-1 zhang_liao cavalry 6000 4,4", faction: "lu");
                return Strategist.ChooseOrder(view, view.Unit("lu-1"));
            }
            Assert.AreEqual(OrderKind.Guard, Choose(12).Kind);
            Assert.AreEqual(OrderKind.Destroy, Choose(7).Kind);
            FactionView bow = Field("wei-1 cao_ren ram 9000 7,3", "lu-1 cao_xing bow 6000 4,4", faction: "lu");
            Assert.AreEqual(OrderKind.Guard, Strategist.ChooseOrder(bow, bow.Unit("lu-1")).Kind, "노병은 성벽에서 쏜다");
        }

        [Test]
        public void 낙양은_병기로_치는_두꺼운_도읍이고_어느_쪽을_맡아도_끝까지_갈_수_있다()
        {
            Scenario scenario = GameData.Load(TestFiles.ReadData, "battle-luoyang.json").Scenario;
            City city = scenario.Cities.Single();
            Assert.IsTrue(city.Thick);
            List<UnitSetup> engines = scenario.Units.Where(u => u.Branch.IsEngine()).ToList();
            Assert.IsTrue(engines.Count > 0 && engines.All(u => u.FactionId == scenario.Objective.AttackerId && u.Deputies.Count > 0));
            foreach (UnitSetup engine in engines)
                Assert.IsTrue(Movement.TravelCostField(scenario.Map, engine.Coord, new MoveProfile(engine.Branch)).Keys.Any(c => city.Footprint.Any(f => Hex.Distance(c, f) == 1)),
                    $"{engine.Commander.Name}의 병기가 성벽에 닿을 길이 없다");
            foreach (string player in new[] { "wei", "yuan" })
            {
                Battle battle = TestBattle.Luoyang(3, player);
                battle.Responding = Responding.Officer;
                while (battle.WinnerId == null)
                    (battle.ActiveFactionId == player ? battle.EndTurn() : battle.RunAi(battle.ActiveFactionId)).Do();
                Assert.IsTrue(battle.Turn <= scenario.Objective.LastTurn + 1);
            }
        }
    }
}
