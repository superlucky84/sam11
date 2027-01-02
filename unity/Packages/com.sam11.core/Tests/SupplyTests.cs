using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>자동 보급 (규칙서 RL-460~462)</summary>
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
        public void 길목이_에워싸이거나_병량을_대는_도시가_비거나_에워싸여도_막힌다()
        {
            Campaign war = New();
            war.Mine.City("chenliu").Food = 30000;
            SupplyLine Line() => war.Plan(new MusterOrder { CityId = "chenliu", GoalId = "puyang", OfficerIds = new[] { "cheng_yu" }, Troops = 2000, FoodTurns = 5 }).Line;
            Assert.AreEqual(Supply.Linked, Line().State);
            war.HoldAt("liyang").Besieged = true;
            Assert.AreEqual((Supply.Cut, SupplyGap.Siege, "liyang"), (Line().State, Line().Gap, Line().Block.Id));
            war.HoldAt("liyang").Besieged = false;
            war.HoldAt("chenliu").Besieged = true;
            Assert.AreEqual((Supply.Cut, SupplyGap.Siege, "chenliu"), (Line().State, Line().Gap, Line().Block.Id));
            war.HoldAt("chenliu").Besieged = false;
            NationCity city = war.Mine.City("chenliu");
            city.Food = war.Mine.Kept(city) + 2000 / 25 * 5;
            Assert.AreEqual(SupplyGap.Store, Line().Gap, "다음 수확까지 도시의 병사가 먹을 만큼은 남긴다");
            city.Food += 2000 / 25 * 2;
            Assert.AreEqual(Supply.Linked, Line().State);
        }

        [Test]
        public void 이어져_있으면_다섯_턴_치를_지키고_도시에서는_길에서_드는_것까지_나간다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "puyang", 2);
            NationCity city = war.Mine.City("xuchang");
            int need = 2000 / 25, stored = city.Food, carried = army.Food, eaten = war.Mine.LedgerOf(city).Eaten;
            Assert.AreEqual(need * 2, carried);
            SupplyLine line = war.LineOf(army);
            Wait(war);
            // 두 턴 치가 온 뒤 한 턴 치를 먹는다.
            Assert.AreEqual(need * 3, army.Food);
            Assert.AreEqual(stored - eaten - (int)Math.Ceiling(need * 2 * (1 + line.Length * .00025)), city.Food);
            for (int i = 0; i < 2 && war.Armies.Contains(army); i++) Wait(war);
            Assert.AreEqual(need * 4, army.Food, "다섯 턴 치로 채워지고 한 턴 치를 먹는다");
        }

        [Test]
        public void 막힌_부대는_지닌_것만_먹고_끊긴_것과_이어진_것을_알린다()
        {
            Campaign war = New();
            Army army = Send(war, "xuchang", "liyang", 12);
            while (!army.Camped) Wait(war);
            Assert.AreEqual("liyang", army.GoalId);
            Post(war, "yanjin").FactionId = "lu";
            SupplyLine line = war.LineOf(army);
            Assert.AreEqual((Supply.Cut, "yanjin"), (line.State, line.Block?.Id));
            int food = army.Food, need = 2000 / 25;
            Tidings news = Wait(war);
            Assert.AreEqual(food - need, army.Food);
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
        public void 머무는_부대는_기력을_되찾고_보급이_이어져_있으면_더_빠르다()
        {
            int Gain(bool cut)
            {
                Campaign war = New();
                Army army = Send(war, "xuchang", "liyang", 12);
                while (!army.Camped) Wait(war);
                if (cut) Post(war, "yanjin").FactionId = "lu";
                army.Morale = 40;
                Wait(war);
                int gain = army.Morale - 40;
                army.Morale = 78;
                Wait(war);
                Assert.AreEqual(80, army.Morale);
                army.Morale = 95;
                Wait(war);
                Assert.AreEqual(95, army.Morale, "이미 높은 기력은 깎지 않는다");
                return gain;
            }
            Assert.AreEqual((10, 5), (Gain(false), Gain(true)));
        }

        [Test]
        public void 싸움터의_부대도_보급을_받고_적에게는_상태만_보인다()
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
            own.Food = 0;
            Wait(war);
            Assert.AreEqual(Combat.Upkeep(war.Front.Data.Rules, own.Troops, own.Profile) * 2, own.Food);
        }

        [Test]
        public void 보급이_이어지면_쉴_때의_기력과_돌아오는_정신력이_는다()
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
            Assert.AreEqual((5, 5, 10), (Spirit(Supply.None), Spirit(Supply.Cut), Spirit(Supply.Linked)));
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
