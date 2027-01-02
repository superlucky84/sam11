using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>보급로 (규칙서 RL-460~462)</summary>
    public class SupplyTests
    {
        private static Campaign New(uint seed = 7)
        {
            WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
            Passage ways = null;
            return new Campaign(TestFiles.ReadData, map, () => ways ??= new Passage(map), seed);
        }

        /// <summary>싸움터의 부대는 그대로 두고 열흘을 보낸다.</summary>
        private static Tidings Wait(Campaign war) => war.Pass(war.Front);

        private static Army Send(Campaign war, string from, string goal, int food, string officer = null, Branch branch = Branch.Sword)
        {
            NationCity city = war.Mine.City(from);
            city.Food = 30000;
            MusterOrder order = new MusterOrder
            {
                CityId = from, GoalId = goal, OfficerIds = new[] { officer ?? war.Mine.Stewards.First(s => s.CityId == from && s.Task == null).Officer.Id }, Branch = branch, Troops = 2000, FoodTurns = food,
            };
            Assert.IsNull(war.Send(order));
            return war.Armies.Last();
        }

        private static WorldPost Post(Campaign war, string id) => war.Map.Posts.First(p => p.Id == id);

        [Test]
        public void 길목이_모두_내_것이면_보급이_이어지고_하나를_잃으면_막힌다()
        {
            Campaign war = New();
            Army army = Send(war, "chenliu", "puyang", 20);
            MusterPlan Plan() => war.Plan(new MusterOrder { CityId = "chenliu", GoalId = "puyang", OfficerIds = new[] { war.Mine.Stewards.First(s => s.CityId == "xuchang").Officer.Id }, Troops = 2000, FoodTurns = 5 });
            Assert.AreEqual(Supply.Linked, Plan().Line.State, "복양까지 가는 연진과 여양이 내 것이다");
            Assert.AreEqual(Supply.Linked, war.LineOf(army).State);
            WorldPost barrier = Post(war, "yanjin");
            barrier.FactionId = "lu";
            SupplyLine cut = Plan().Line;
            Assert.AreEqual((Supply.Cut, SupplyGap.Held, "yanjin"), (cut.State, cut.Gap, cut.Block.Id));
            StringAssert.Contains("연진", cut.Why);
            Assert.AreEqual(Supply.Linked, war.LineOf(army).State, "아직 연진을 지나지 않은 부대는 그대로다");
        }

        [Test]
        public void 길목이나_떠나온_도시가_에워싸여도_끊긴다()
        {
            Campaign war = New();
            SupplyLine Line() => war.Plan(new MusterOrder { CityId = "chenliu", GoalId = "puyang", OfficerIds = new[] { "cheng_yu" }, Troops = 2000, FoodTurns = 5 }).Line;
            Assert.AreEqual(Supply.Linked, Line().State);
            war.HoldAt("liyang").Besieged = true;
            Assert.AreEqual((Supply.Cut, SupplyGap.Siege, "liyang"), (Line().State, Line().Gap, Line().Block.Id));
            war.HoldAt("liyang").Besieged = false;
            war.HoldAt("chenliu").Besieged = true;
            Assert.AreEqual((Supply.Cut, SupplyGap.Siege, "chenliu"), (Line().State, Line().Gap, Line().Block.Id));
        }

        [Test]
        public void 사이에_길목이_없는_이웃한_도시는_늘_이어져_있다()
        {
            Campaign war = New();
            var ways = new Passage(war.Map);
            WorldCity from = war.Map.Cities.First(c => c.Id == "chenliu");
            List<WorldCity> open = war.Map.Cities.Where(c => c.FactionId != "wei" && ways.Unbarred(from.At, c.At).Gates.All(g => g == from || g == (WorldPlace)c)).ToList();
            Assert.IsTrue(open.Count > 0);
            foreach (WorldCity to in open)
                Assert.AreEqual(Supply.Linked, war.Plan(new MusterOrder { CityId = from.Id, GoalId = to.Id, OfficerIds = new[] { "cheng_yu" }, Troops = 2000, FoodTurns = 5 }).Line.State, to.Name);
        }

        [Test]
        public void 이어져_있어도_병량은_저절로_채워지지_않는다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "puyang", 4);
            NationCity city = war.Mine.City("xuchang");
            int need = 2000 / 25, stored = city.Food, eaten = war.Mine.LedgerOf(city).Eaten;
            Wait(war);
            Assert.AreEqual(Supply.Linked, war.LineOf(army).State);
            Assert.AreEqual((need * 3, stored - eaten), (army.Food, city.Food));
        }

        [Test]
        public void 끊긴_부대는_병량과_기력이_더_빨리_줄고_보낼_때_본_턴만큼_버틴다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "liyang", 12);
            while (!army.Camped) Wait(war);
            Post(war, "yanjin").FactionId = "lu";
            int food = army.Food, lasts = war.FoodLasts(army), need = 2000 / 25;
            army.Morale = 60;
            Wait(war);
            Assert.AreEqual((food - need * 3 / 2, 57), (army.Food, army.Morale));
            army.Morale = 31;
            Wait(war);
            Assert.AreEqual(30, army.Morale);
            army.Morale = 20;
            for (int i = 2; i < lasts; i++) Wait(war);
            Assert.AreEqual((2000, 20), (army.Troops, army.Morale), "30보다 낮으면 보급 때문에 내려가지 않는다");
            Wait(war);
            Assert.IsTrue(army.Troops < 2000, "센 턴이 지나면 굶는다");
        }

        [Test]
        public void 권하는_병량에는_끊겨서_더_먹을_것이_들어_있다()
        {
            Campaign war = New();
            NationCity city = war.Mine.City("chenliu");
            city.Food = 60000;
            MusterPlan Plan()
            {
                var order = new MusterOrder { CityId = "chenliu", GoalId = "puyang", OfficerIds = new[] { "cheng_yu" }, Troops = 2000, FoodTurns = 1 };
                order.FoodTurns = war.RecommendedFood(war.Plan(order).Profile, "chenliu", "puyang");
                return war.Plan(order);
            }
            MusterPlan open = Plan();
            Post(war, "yanjin").FactionId = "lu";
            war = New();
            city = war.Mine.City("chenliu");
            city.Food = 60000;
            war.HoldAt("liyang").Besieged = true;
            MusterPlan shut = Plan();
            Assert.AreEqual((Supply.Linked, Supply.Cut), (open.Line.State, shut.Line.State));
            Assert.IsTrue(shut.Food > open.Food, $"{open.Food} {shut.Food}");
            Assert.AreEqual(open.Lasts, shut.Lasts);
        }

        [Test]
        public void 끊긴_것과_다시_이어진_것을_한_번씩_알린다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "liyang", 12);
            while (!army.Camped) Wait(war);
            Assert.AreEqual("liyang", army.GoalId);
            Post(war, "yanjin").FactionId = "lu";
            SupplyLine line = war.LineOf(army);
            Assert.AreEqual((Supply.Cut, "yanjin"), (line.State, line.Block?.Id));
            Tidings news = Wait(war);
            Assert.AreEqual(1, news.Marches.Count(t => t.Contains("부대의 보급이 끊겼습니다: 여포군이 연진을 막고 있음")), string.Join("\n", news.Marches));
            Assert.AreEqual(0, Wait(war).Marches.Count(t => t.Contains("보급")), "한 번만 알린다");
            Post(war, "yanjin").FactionId = "wei";
            Assert.AreEqual(1, Wait(war).Marches.Count(t => t.Contains("다시 이어졌습니다")));
        }

        [Test]
        public void 떠나온_도시를_잃으면_가장_가까운_내_도시가_이어받는다()
        {
            Campaign war = New();
            Army army = Send(war, "chenliu", "liyang", 12);
            while (!army.Camped) Wait(war);
            Assert.AreEqual("chenliu", war.LineOf(army).From.Id);
            war.Surrender("chenliu", "lu");
            SupplyLine line = war.LineOf(army);
            Assert.IsTrue(line.From.Id != "chenliu" && line.From.FactionId == "wei", line.From.Name);
        }

        [Test]
        public void 보급이_이어진_채_머무는_부대는_기력을_되찾는다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "liyang", 20);
            while (!army.Camped) Wait(war);
            foreach ((int before, int after) in new[] { (40, 50), (78, 80), (95, 95) })
            {
                army.Morale = before;
                Wait(war);
                Assert.AreEqual(after, army.Morale);
            }
        }

        [Test]
        public void 싸움터의_부대도_보급을_살피고_적에게는_상태만_보인다()
        {
            Campaign war = New();
            war.Survey();
            FactionView mine = war.Front.Battle.ViewFor("wei"), foe = war.Front.Battle.ViewFor("lu");
            foreach (KnownUnit unit in mine.Units)
            {
                Assert.IsTrue(unit.Supply != Supply.None);
                Assert.AreEqual(unit.FactionId == "wei", unit.Own?.Line != null);
            }
            Assert.IsNull(foe.Units.First(u => u.FactionId == "wei").Own);
            UnitState own = war.Front.Battle.State.Units.First(u => u.FactionId == "wei");
            Assert.AreEqual(Supply.Linked, own.Supply, own.Line.Why);
        }

        [Test]
        public void 쉴_때의_기력과_차례마다의_정신력은_보급에_따라_다르다()
        {
            Campaign war = New();
            Battle battle = war.Front.Battle;
            UnitState unit = battle.State.Units.First(u => u.FactionId == "wei" && !battle.State.Units.Any(x => x.FactionId != "wei" && Hex.Distance(x.Coord, u.Coord) == 1));
            unit.Morale = 20;
            int Rest(Supply state)
            {
                unit.Line = new SupplyLine { State = state };
                return Combat.RestGain(battle.State, unit);
            }
            Assert.AreEqual((15, 15, 22), (Rest(Supply.None), Rest(Supply.Cut), Rest(Supply.Linked)));
            int Spirit(Supply state)
            {
                unit.Line = new SupplyLine { State = state };
                return Combat.SpiritRegen(war.Front.Data.Rules, unit);
            }
            Assert.AreEqual((5, -3, 10), (Spirit(Supply.None), Spirit(Supply.Cut), Spirit(Supply.Linked)));
        }

        [Test]
        public void 싸움터에서_끊긴_부대는_차례마다_병량과_기력과_정신력이_더_준다()
        {
            (int Food, int Morale, int Spirit) Turn(Supply state)
            {
                Campaign war = New();
                Battle battle = war.Front.Battle;
                UnitState unit = battle.State.Units.First(u => u.FactionId == "wei");
                (unit.Food, unit.Morale, unit.Spirit) = (5000, 60, 40);
                unit.Line = new SupplyLine { State = state };
                unit.Acted = true;
                int turn = battle.Turn;
                while (battle.Turn == turn || battle.ActiveFactionId != "wei") battle.EndTurn();
                return (5000 - unit.Food, unit.Morale, unit.Spirit);
            }
            (int Food, int Morale, int Spirit) none = Turn(Supply.None), cut = Turn(Supply.Cut), linked = Turn(Supply.Linked);
            Assert.IsTrue(Math.Abs(cut.Food - none.Food * 1.5) <= 1, $"{none.Food} {cut.Food}");
            Assert.AreEqual(none.Food, linked.Food);
            Assert.AreEqual(none.Morale - 3, cut.Morale);
            Assert.AreEqual((none.Spirit - 8, none.Spirit + 5), (cut.Spirit, linked.Spirit));
        }

        [Test]
        public void 연습_전투에는_보급이_없다()
        {
            GameData data = GameData.Load(TestFiles.ReadData, "battle-hulao.json");
            Assert.IsTrue(new Battle(data, 1, "wei").ViewFor("wei").Units.All(u => u.Supply == Supply.None && u.Own?.Line == null));
        }

        [Test]
        public void 어느_거점에_있든_병량을_대는_도시까지_보급로를_그릴_수_있다()
        {
            Campaign war = New();
            var ways = new Passage(war.Map);
            foreach (WorldCity from in war.Map.Cities.Where((c, i) => i % 9 == 0))
                foreach (WorldPlace to in war.Map.Cities.Concat<WorldPlace>(war.Map.Posts).Where(p => p != from))
                {
                    (double length, IReadOnlyList<WorldPlace> gates) = ways.Haul(from, to.At).Value;
                    Route route = ways.Unbarred(from.At, to.At), drawn = ways.HaulRoute(from, to.At);
                    Assert.IsTrue(Math.Abs(route.Length - length) < 1e-6, $"{from.Name}-{to.Name}");
                    Assert.AreEqual(string.Join(" ", route.Gates.Select(g => g.Id).OrderBy(x => x)), string.Join(" ", gates.Select(g => g.Id).OrderBy(x => x)), $"{from.Name}-{to.Name}");
                    Assert.IsTrue(Math.Abs(route.Length - drawn.Length) < 1e-6);
                }
        }
    }
}
