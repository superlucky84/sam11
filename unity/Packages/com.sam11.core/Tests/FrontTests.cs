using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>길이 닿는 어디든 치고, 길목을 빼앗고, 여러 곳에서 함께 싸운다 (규칙서 RL-444 ~ RL-451)</summary>
    public class FrontTests
    {
        private static readonly WorldMap Land = WorldMap.Read(TestFiles.ReadData("world-196.json"));

        private static Campaign New(uint seed = 7)
        {
            WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
            Passage ways = null;
            return new Campaign(TestFiles.ReadData, map, () => ways ??= new Passage(map), seed);
        }

        private static MusterOrder Order(string goal, string from = "xuchang", string officer = "cao_hong", Branch branch = Branch.Spear, int troops = 4000) => new MusterOrder
        {
            CityId = from, GoalId = goal, OfficerIds = new[] { officer }, Branch = branch, Troops = troops, FoodTurns = 20,
        };

        /// <summary>그곳에서 싸움이 벌어질 때까지 열흘씩 보낸다. 다른 싸움은 치르지 않는다.</summary>
        private static Front March(Campaign war, MusterOrder order)
        {
            Assert.IsNull(war.Send(order), order.GoalId);
            for (int i = 0; i < 20 && war.FrontAt(order.GoalId) == null; i++) war.Pass(war.Front);
            return war.FrontAt(order.GoalId);
        }

        /// <summary>성벽을 허물 만큼 깎아 두고 쳐서 빼앗는다.</summary>
        private static Aftermath Take(Campaign war, Front front)
        {
            BattleState field = front.Battle.State;
            CastleState castle = field.Castle(front.PlaceId);
            castle.Defense = 1;
            UnitState unit = field.Units.First(u => u.FactionId == front.AttackerId);
            unit.Coord = castle.Cells.SelectMany(c => Hex.Directions.Select(d => c + d)).First(c => field.IsFree(c, unit) && !field.Afloat(c) && !Battlefields.Behind(castle, c));
            front.Battle.Act(unit.Id, UnitAction.Siege(front.PlaceId)).Do();
            return war.Settle(front);
        }

        [Test]
        public void 한꺼번에_잰_거리는_하나씩_찾은_길과_같다()
        {
            Campaign war = New();
            foreach (string from in new[] { "xuchang", "luoyang" })
                foreach (MusterGoal goal in war.Goals(from))
                {
                    Route route = war.RouteTo(from, goal.Place.Id);
                    Assert.AreEqual(route != null, goal.Reachable, goal.Place.Name);
                    if (route != null) Assert.IsTrue(Math.Abs(route.Length - goal.Length) < 1, $"{goal.Place.Name} {route.Length} {goal.Length}");
                }
        }

        [Test]
        public void 이웃하지_않은_도시도_치고_길이_막히면_막는_길목을_안다()
        {
            Campaign war = New();
            IReadOnlyList<MusterGoal> goals = war.Goals("xuchang");
            Assert.AreEqual(war.Map.Cities.Count + war.Map.Posts.Count - 1, goals.Count);
            foreach (string id in new[] { "runan", "wan", "xiangyang", "shouchun", "ye" }) Assert.IsTrue(goals.First(g => g.Place.Id == id).Reachable, id);
            MusterGoal chengdu = goals.First(g => g.Place.Id == "chengdu");
            Assert.IsFalse(chengdu.Reachable);
            // 남의 길목뿐 아니라 강둑의 성도 길을 막는다. 막는 곳은 늘 지금 칠 수 있는 곳이다.
            foreach (MusterGoal far in goals.Where(g => !g.Reachable))
            {
                WorldPlace first = war.Barrier("xuchang", far.Place.Id);
                Assert.IsTrue(first != null && goals.First(g => g.Place == first).Reachable, far.Place.Name);
            }
            WorldPlace barrier = war.Barrier("xuchang", "chengdu");
            Assert.AreEqual("yangping", barrier.Id);
            Assert.IsTrue(goals.First(g => g.Place == barrier).Reachable, "막는 길목은 칠 수 있다");
            StringAssert.Contains("길", war.Plan(Order("chengdu")).Error);
        }

        [Test]
        public void 모든_거점에_지킬_병사와_성벽이_있다()
        {
            Campaign war = New();
            foreach (WorldPlace place in war.Map.Cities.Concat<WorldPlace>(war.Map.Posts))
            {
                Hold hold = war.HoldAt(place.Id);
                Assert.IsTrue(hold.Troops > 0 && hold.Defense > 0 && hold.MaxDefense >= hold.Defense, place.Name);
                Assert.AreEqual(place, hold.Seat);
            }
        }

        [Test]
        public void 도시에서는_장수들이_나와_맞서고_길목은_수비병이_지킨다()
        {
            Campaign war = New();
            Front runan = March(war, Order("runan")), pass = March(war, Order("wu_pass", "luoyang", "dian_wei", troops: 1000));
            Assert.AreEqual(3, war.Fronts.Count);
            Assert.AreEqual(("wei", "shu"), (runan.AttackerId, runan.Place.FactionId));
            Assert.IsTrue(runan.Battle.State.Units.Any(u => u.FactionId == "shu"));
            Assert.IsTrue(pass.Battle.State.Units.All(u => u.FactionId == "wei"));
            Assert.AreEqual(war.HoldAt("wu_pass").Troops, pass.Battle.State.Castle("wu_pass").Troops);
        }

        [Test]
        public void 길목을_빼앗은_부대는_머물며_병량을_먹고_다시_보낼_수_있다()
        {
            Campaign war = New();
            Front front = March(war, Order("wu_pass"));
            Aftermath end = Take(war, front);
            Assert.AreEqual((true, 1), (end.Taken, end.Entered));
            Assert.IsNull(end.City);
            Army army = war.Armies.Single();
            Assert.IsTrue(army.Camped);
            Assert.AreEqual("wei", war.Map.Place("wu_pass").FactionId);
            Hold hold = war.HoldAt("wu_pass");
            (int troops, int food, int left, int wall) = (army.Troops, army.Food, hold.Troops, hold.Defense);
            war.Pass(war.Front);
            Assert.AreEqual(troops, army.Troops);
            Assert.IsTrue(army.Food < food);
            Assert.IsTrue(hold.Troops > left && hold.Defense > wall, "수비병이 차고 성벽이 고쳐진다");

            // 더 보낸 부대도 그곳에 머문다.
            Assert.IsNull(war.Send(Order("wu_pass", "luoyang", "dian_wei", troops: 1000)));
            for (int i = 0; i < 16; i++) war.Pass(war.Front);
            Assert.AreEqual(2, war.Armies.Count(a => a.Camped && a.GoalId == "wu_pass"));

            // 머물던 곳에서 바로 다음 곳으로 간다.
            Diversion plan = war.PlanDivert(army.Id, "wan");
            Assert.IsNull(plan.Error);
            Assert.IsNull(war.Divert(army.Id, "wan"));
            Assert.AreEqual((plan.Turns, false), (army.TurnsLeft, army.Camped));
            Assert.IsNull(war.Recall(army.Id));
            Assert.IsTrue(army.Returning && war.Mine.City(army.GoalId) != null);
        }

        [Test]
        public void 병량이_떨어진_채_머무는_부대는_흩어지고_장수는_돌아온다()
        {
            Campaign war = New();
            Take(war, March(war, Order("wu_pass")));
            Army army = war.Armies.Single();
            foreach (WorldPost post in war.Map.Posts.Where(p => p.Id != "wu_pass")) post.FactionId = "lu"; // 보급도 끊긴다.
            army.Food = 0;
            Assert.AreEqual(0, war.FoodLasts(army));
            for (int i = 0; i < 80 && war.Armies.Count > 0; i++) war.Pass(war.Front);
            Assert.AreEqual(0, war.Armies.Count);
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "cao_hong"));
        }

        [Test]
        public void 길_위의_부대를_다른_곳으로_돌리면_선_자리에서_간다()
        {
            Campaign war = New();
            war.Send(Order("shouchun"));
            Army army = war.Armies.Single();
            war.Pass(war.Front);
            WorldPoint at = army.At;
            StringAssert.Contains("이미", war.Divert(army.Id, "shouchun"));
            Assert.IsNull(war.Divert(army.Id, "xiangyang"));
            Assert.IsTrue(army.At.DistanceTo(at) < 1);
            war.Pass(war.Front);
            Assert.IsNull(war.Recall(army.Id));
            for (int i = 0; i < 20 && war.Armies.Count > 0; i++) war.Pass(war.Front);
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "cao_hong"), "돌아왔다");
        }

        [Test]
        public void 보지_않는_싸움도_열흘마다_한_턴씩_치르고_바뀐_것을_알린다()
        {
            Campaign war = New();
            Front runan = March(war, Order("runan", branch: Branch.Sword, troops: 7000));
            Front puyang = war.FrontAt("puyang");
            int turn = runan.Battle.Turn, still = puyang.Battle.Turn;
            Tidings news = war.Pass(puyang);
            Assert.AreEqual((turn + 1, still), (runan.Battle.Turn, puyang.Battle.Turn));
            Skirmish fight = news.Skirmishes.Single();
            Assert.AreEqual(runan, fight.Front);
            Assert.AreEqual("wei", runan.Battle.ActiveFactionId);
            List<Aftermath> ends = new List<Aftermath>();
            for (int i = 0; i < 60 && war.FrontAt("runan") != null; i++)
            {
                news = war.Pass(puyang);
                ends.AddRange(news.Ended);
            }
            Assert.AreEqual("runan", ends.Single().PlaceId);
            Assert.AreEqual(1, war.Fronts.Count);
        }

        [Test]
        public void 먼_도시를_빼앗으면_내_도시가_되고_장수들이_그곳에서_일한다()
        {
            Campaign war = New();
            Aftermath end = Take(war, March(war, Order("wan")));
            Assert.AreEqual(war.Mine.City("wan"), end.City);
            Assert.AreEqual(5, war.Mine.Cities.Count + 1);
            Assert.IsNull(war.Mine.Begin("wan", null, "patrol", "cao_hong"));
            Assert.IsTrue(war.Goals("wan").Any(g => g.Place.Id == "xinye" && g.Reachable));
        }

        [Test]
        public void 병기창에서_만든_병기를_끌고_가고_돌아오면_다시_쓴다()
        {
            Campaign war = New();
            NationCity city = war.Mine.City("xuchang");
            StringAssert.Contains("충차가 없습니다", war.Plan(Order("wan", branch: Branch.Ram)).Error);
            city.Gold = 9000;
            Site site = city.Sites.First(s => s.Facility == null && war.Mine.Choices(s).Any(f => f.Id == "workshop"));
            Assert.IsNull(war.Mine.Build("xuchang", site.Plot.Index, "workshop", new[] { "cao_hong" }));
            while (!site.Built) war.Pass(war.Front);
            CivicPlan slow = war.Mine.PlanJob("xuchang", site.Plot.Index, "ram", "cao_hong"), fast = war.Mine.PlanJob("xuchang", site.Plot.Index, "ram", "xun_yu");
            Assert.AreEqual((1, 1), (slow.Amount, fast.Amount));
            Assert.IsTrue(fast.Turns < slow.Turns, $"{fast.Turns} {slow.Turns}");
            Assert.IsNull(war.Mine.Begin("xuchang", site.Plot.Index, "ram", "xun_yu"));
            for (int i = 0; i < fast.Turns; i++) war.Pass(war.Front);
            Assert.AreEqual(1, city.Weapons[Branch.Ram]);

            MusterOrder order = Order("wan", branch: Branch.Ram);
            Assert.IsNull(war.Plan(order).Error);
            Assert.IsNull(war.Send(order));
            Assert.AreEqual(0, city.Weapons[Branch.Ram]);
            war.Pass(war.Front);
            Assert.IsNull(war.Recall(war.Armies.Single().Id));
            for (int i = 0; i < 9 && war.Armies.Count > 0; i++) war.Pass(war.Front);
            Assert.AreEqual(1, city.Weapons[Branch.Ram]);
        }

        [Test]
        public void 배로_강을_건너_치는_부대는_물_위에_나타나고_병기는_데려가지_못한다()
        {
            Campaign war = New();
            war.Mine.City("xuchang").Stock[Branch.Ram] = 1;
            foreach (MusterGoal goal in war.Goals("xuchang").Where(g => g.Hostile && g.Reachable && (g.Place is WorldPost post ? post.Kind == PostKind.Port : Passage.IsHarbor(Land, (WorldCity)g.Place))))
            {
                string error = war.Plan(Order(goal.Place.Id, branch: Branch.Ram)).Error;
                if (error == null || !error.Contains("배를 탄 채")) continue;
                BattleState field = March(war, Order(goal.Place.Id)).Battle.State;
                Assert.IsTrue(field.Afloat(field.Units.First(u => u.FactionId == "wei").Coord), goal.Place.Name);
                return;
            }
            throw new InvalidOperationException("배로 치는 곳이 하나도 없다");
        }
    }
}
