using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class CampaignTests
    {
        /// <summary>점령이 지도의 주인을 바꾸므로 지도는 판마다 새로 읽는다. 길은 땅만 보므로 한 번만 만든다.</summary>
        private static Campaign New(uint seed = 7)
        {
            WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
            Passage ways = null;
            return new Campaign(TestFiles.ReadData, map, () => ways ??= new Passage(map), seed);
        }

        private static MusterOrder FromChenliu(Campaign war, string goal = "puyang", int troops = 3000, int food = 12) => new MusterOrder
        {
            CityId = "chenliu", GoalId = goal, OfficerIds = new[] { "cheng_yu" }, Branch = Branch.Spear, Troops = troops, FoodTurns = food,
        };

        /// <summary>전투의 한 턴과 나라의 열흘을 함께 보낸다.</summary>
        private static Tidings Turn(Campaign war)
        {
            Front front = war.Front;
            Battle battle = front?.Battle;
            if (battle != null && battle.WinnerId == null)
            {
                battle.Responding = Responding.Officer;
                battle.EndTurn().Do();
                if (battle.WinnerId == null) battle.RunAi(battle.ActiveFactionId).Do();
            }
            return war.Pass(front);
        }

        /// <summary>싸움 없이 열흘만 보낸다. 들판의 부대를 그대로 두고 살림만 볼 때 쓴다.</summary>
        private static Tidings Wait(Campaign war, int turns = 1)
        {
            Tidings news = null;
            for (int i = 0; i < turns; i++) news = war.Pass(war.Front);
            return news;
        }

        private static void WithdrawAll(Campaign war)
        {
            foreach (UnitState unit in war.Front.Battle.State.Units.Where(u => u.FactionId == "wei").ToList()) war.Front.Battle.Withdraw(unit.Id).Do();
        }

        /// <summary>성벽을 한 번만 치면 무너지게 해 두고 조조의 부대로 친다.</summary>
        private static Aftermath TakePuyang(Campaign war)
        {
            BattleState field = war.Front.Battle.State;
            CastleState castle = field.Castle("puyang");
            castle.Defense = 1;
            UnitState unit = field.Units.First(u => u.FactionId == "wei");
            unit.Coord = castle.Cells.SelectMany(c => Hex.Directions.Select(d => c + d)).First(c => field.IsFree(c, unit));
            war.Front.Battle.Act(unit.Id, UnitAction.Siege("puyang")).Do();
            return war.Settle();
        }

        [Test]
        public void 처음에_모든_장수는_한_곳에만_있고_복양의_병사는_전장과_나라가_같다()
        {
            Campaign war = New();
            List<string> home = war.Mine.Stewards.Select(s => s.Officer.Id).ToList(), field = war.Front.Battle.State.Units.Where(u => u.FactionId == "wei").SelectMany(u => u.Roster).Select(o => o.Id).ToList();
            Assert.AreEqual(0, home.Intersect(field).Count());
            Assert.AreEqual(war.Front.Data.Officers.Count(o => o.FactionId == "wei"), home.Count + field.Count, "조조군의 장수는 모두 어딘가에 있다");
            var puyang = new Nation(TestFiles.ReadData, war.Map, war.Front.Data.Officers, 1, "lu").City("puyang");
            City castle = war.Front.Data.Scenario.Cities.Single();
            Assert.AreEqual((castle.Troops, castle.Defense, castle.Gold, castle.Food, castle.Order, castle.Morale), (puyang.Troops, puyang.Defense, puyang.Gold, puyang.Food, puyang.Order, puyang.Morale));
            Assert.AreEqual("wei", war.Map.Posts.First(p => p.Id == "liyang").FactionId);
            Assert.AreEqual("lu", war.Map.Posts.First(p => p.Id == "cangting").FactionId);
        }

        [Test]
        public void 부대를_꾸리면_미리_본_만큼_도시에서_빠지고_취소하면_모두_돌아온다()
        {
            Campaign war = New();
            NationCity city = war.Mine.City("chenliu");
            string Before() => $"{city.Troops} {city.Food} {city.Morale} {city.Weapons[Branch.Spear]} {string.Join(",", war.Mine.Stewards.Where(s => s.CityId == "chenliu").Select(s => s.Officer.Id).OrderBy(x => x))}";
            string before = Before();
            MusterOrder order = FromChenliu(war);
            MusterPlan plan = war.Plan(order);
            Assert.IsNull(plan.Error);
            Assert.AreEqual(3000 / 25 * 12, plan.Food);
            Assert.IsNull(war.Send(order));
            Assert.AreEqual((plan.LeftTroops, plan.LeftFood, 0), (city.Troops, city.Food, city.Weapons[Branch.Spear]));
            Assert.AreEqual(plan.LeftOfficers, war.Mine.Stewards.Count(s => s.CityId == "chenliu"));
            Army army = war.Armies.Single();
            Assert.AreEqual(plan.Turns, army.TurnsLeft);
            Assert.IsNull(war.Cancel(army.Id));
            Assert.AreEqual(before, Before());
            Assert.AreEqual(0, war.Armies.Count);
        }

        [Test]
        public void 부대의_병사는_통솔과_무기와_도시의_병사를_넘지_못한다()
        {
            Campaign war = New();
            MusterPlan Plan(Action<MusterOrder> change)
            {
                MusterOrder order = FromChenliu(war);
                change(order);
                return war.Plan(order);
            }
            StringAssert.Contains("창이 3,000", Plan(o => o.Troops = 3100).Error);
            StringAssert.Contains("7,000명", Plan(o => { o.Branch = Branch.Sword; o.Troops = 7100; }).Error);
            war.Mine.City("chenliu").Troops = 20000;
            MusterPlan lead = Plan(o => { o.Branch = Branch.Sword; o.Troops = 12000; });
            Assert.AreEqual(4000 + 60 * 76, lead.Most);
            StringAssert.Contains("정욱은 8,560명", lead.Error);
            StringAssert.Contains("1,000명은", Plan(o => o.Troops = 900).Error);
            StringAssert.Contains("병량", Plan(o => o.FoodTurns = 200).Error);
            StringAssert.Contains("주장", Plan(o => o.OfficerIds = new string[0]).Error);
            StringAssert.Contains("진류에 없습니다", Plan(o => o.OfficerIds = new[] { "cao_hong" }).Error);
            Assert.IsNull(war.Mine.Begin("chenliu", null, "patrol", "cheng_yu"));
            StringAssert.Contains("다른 일", Plan(o => { }).Error);
        }

        [Test]
        public void 부대는_연진과_여양을_지나_복양으로_가고_남의_항구는_지나지_못한다()
        {
            Campaign war = New();
            MusterPlan plan = war.Plan(FromChenliu(war));
            Assert.AreEqual("yanjin,liyang", string.Join(",", plan.Route.Posts.Select(p => p.Id)));
            Assert.AreEqual(3, plan.Turns);
            MusterOrder riders = FromChenliu(war, troops: 1000);
            riders.Branch = Branch.Cavalry;
            Assert.AreEqual(2, war.Plan(riders).Turns, "기병이 빠르다");
            Campaign barred = New();
            barred.Map.Posts.First(p => p.Id == "liyang").FactionId = "lu";
            MusterPlan shut = barred.Plan(FromChenliu(barred));
            Assert.IsTrue(shut.Route == null || shut.Route.Posts.All(p => p.FactionId == "wei") && shut.Route.Length > plan.Route.Length);
        }

        [Test]
        public void 지원군은_미리_본_턴에_전장의_가장자리에_나타나_바로_명령을_받는다()
        {
            Campaign war = New();
            MusterOrder order = FromChenliu(war);
            MusterPlan plan = war.Plan(order);
            war.Send(order);
            string id = war.Armies.Single().Id;
            for (int i = 1; i < plan.Turns; i++)
            {
                Wait(war);
                Assert.AreEqual(plan.Turns - i, war.Armies.Single().TurnsLeft);
                Assert.IsNull(war.Front.Battle.ViewFor("wei").Unit(id));
            }
            Tidings news = Wait(war);
            Assert.AreEqual(0, war.Armies.Count);
            Assert.AreEqual(id, news.Field.OfType<UnitArrived>().Single().Unit.Id);
            FactionView view = war.Front.Battle.ViewFor("wei");
            KnownUnit unit = view.Unit(id);
            Assert.IsTrue(Hex.Directions.Any(d => !view.Map.Contains(unit.Coord + d)), $"{unit.Coord}은 가장자리가 아니다");
            Assert.IsTrue(unit.Coord.Q + unit.Coord.R / 2 < 15, "남서쪽에서 온 부대가 강 건너 동쪽에 나타났다");
            Assert.AreEqual((plan.Attack, plan.Defense, plan.Morale, 3000), (Combat.AttackPower(view.Rules, unit), Combat.DefensePower(view.Rules, unit), unit.Morale, unit.Troops));
            Assert.AreEqual(plan.Food - plan.Turns * plan.Upkeep, unit.Own.Food, "길에서도 먹는다");
            Assert.IsTrue(view.Reachable(unit).Any());
            Assert.IsNull(war.Front.Battle.Act(id, UnitAction.Wait).Error);
        }

        [Test]
        public void 길_위의_부대는_온_만큼_걸려_돌아오고_병사와_무기와_병량을_돌려준다()
        {
            Campaign war = New();
            war.Send(FromChenliu(war));
            Army army = war.Armies.Single();
            StringAssert.Contains("취소", war.Recall(army.Id));
            Wait(war);
            StringAssert.Contains("돌아오게", war.Cancel(army.Id));
            Assert.IsNull(war.Recall(army.Id));
            Assert.AreEqual(1, army.TurnsLeft);
            int troops = war.Mine.City("chenliu").Troops;
            Tidings news = Wait(war);
            Assert.AreEqual(0, war.Armies.Count);
            Assert.AreEqual((troops + 3000, 3000), (war.Mine.City("chenliu").Troops, war.Mine.City("chenliu").Weapons[Branch.Spear]));
            StringAssert.Contains("정욱 부대가 병사 3,000명", news.Marches.Single());
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "cheng_yu" && s.CityId == "chenliu"));
        }

        [Test]
        public void 내_다른_도시로_보낸_부대는_그곳에_머문다()
        {
            Campaign war = New();
            MusterOrder order = FromChenliu(war, "xuchang", 2000, 4);
            int turns = war.Plan(order).Turns, spears = war.Mine.City("xuchang").Weapons[Branch.Spear], troops = war.Mine.City("xuchang").Troops;
            Assert.IsNull(war.Send(order));
            Wait(war, turns);
            NationCity city = war.Mine.City("xuchang");
            Assert.AreEqual((troops + 2000, spears + 2000), (city.Troops, city.Weapons[Branch.Spear]));
            Assert.AreEqual("xuchang", war.Mine.Stewards.First(s => s.Officer.Id == "cheng_yu").CityId);
        }

        [Test]
        public void 내_도시로는_병사_없이_장수만_말을_타고_갈_수_있고_적에게는_못_간다()
        {
            Campaign war = New();
            NationCity chenliu = war.Mine.City("chenliu");
            (int troops, int food) = (chenliu.Troops, chenliu.Food);
            MusterPlan march = war.Plan(FromChenliu(war, "xuchang")), ride = war.Plan(FromChenliu(war, "xuchang", 0));
            Assert.IsNull(ride.Error);
            Assert.AreEqual((0, 0), (ride.Food, ride.Upkeep));
            Assert.IsTrue(ride.Turns <= march.Turns);
            Assert.IsNotNull(war.Plan(FromChenliu(war, "puyang", 0)).Error);
            Assert.IsNull(war.Send(FromChenliu(war, "xuchang", 0)));
            Assert.AreEqual((troops, food), (chenliu.Troops, chenliu.Food));
            Wait(war, ride.Turns);
            Assert.AreEqual("xuchang", war.Mine.Stewards.Single(s => s.Officer.Id == "cheng_yu").CityId);
        }

        [Test]
        public void 길에서_병량이_떨어지면_병사가_달아나고_기력이_내려간다()
        {
            Campaign war = New();
            war.Send(FromChenliu(war, food: 1));
            Army army = war.Armies.Single();
            war.Mine.City("chenliu").Food = 0; // 보급도 오지 않는다.
            Wait(war);
            Assert.AreEqual((3000, 0), (army.Troops, army.Food));
            Tidings news = Wait(war);
            Assert.IsTrue(army.Troops < 3000 && army.Morale < 75);
            Assert.AreEqual(1, news.Marches.Count(t => t.Contains("병량이 떨어져")));
        }

        [Test]
        public void 물러난_부대는_미리_본_만큼_잃고_가까운_도시로_돌아온다()
        {
            Campaign war = New();
            Battle battle = war.Front.Battle;
            BattleState field = battle.State;
            UnitState chased = field.Units.First(u => u.Id == "wei-4"), free = field.Units.First(u => u.Id == "wei-3");
            field.Units.First(u => u.FactionId == "lu").Coord = Hex.Directions.Select(d => chased.Coord + d).First(c => field.IsFree(c, chased) && Hex.Distance(c, free.Coord) > 1);
            FactionView view = battle.ViewFor("wei");
            RetreatForecast cost = view.PreviewRetreat(view.Unit("wei-4"));
            Assert.AreEqual((true, 700), (cost.Chased, cost.Loss));
            Assert.AreEqual(0, view.PreviewRetreat(view.Unit("wei-3")).Loss);
            (WorldCity home, int turns) = war.WayHome(war.Front, view.Unit("wei-3")).Value;
            Assert.AreEqual("chenliu", home.Id);
            battle.Withdraw("wei-4").Do();
            battle.Withdraw("wei-3").Do();
            Assert.IsNull(war.Settle());
            Assert.AreEqual(6300, war.Armies.First(a => a.Id == "wei-4").Troops);
            Assert.AreEqual(turns, war.Armies.First(a => a.Id == "wei-3").TurnsLeft);
            Assert.IsTrue(war.Armies.All(a => a.Returning));
            int bows = war.Mine.City("chenliu").Weapons[Branch.Bow];
            Wait(war, turns);
            Assert.AreEqual(bows + 5500, war.Mine.City("chenliu").Weapons[Branch.Bow]);
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "xiahou_yuan" && s.CityId == "chenliu"));
        }

        [Test]
        public void 혼란하거나_발이_묶이거나_행동한_부대는_물러나지_못한다()
        {
            Campaign war = New();
            Battle battle = war.Front.Battle;
            UnitState unit = battle.State.Units.First(u => u.Id == "wei-3");
            unit.Composure = Composure.Confused;
            StringAssert.Contains("혼란", battle.Withdraw(unit.Id).Error);
            unit.Composure = Composure.Steady;
            unit.Bound = true;
            StringAssert.Contains("발이 묶여", battle.Withdraw(unit.Id).Error);
            unit.Bound = false;
            unit.Acted = true;
            StringAssert.Contains("이미 행동", battle.Withdraw(unit.Id).Error);
        }

        [Test]
        public void 복양을_빼앗으면_시설과_살림을_이어받고_부대가_들어가며_여포군은_사라진다()
        {
            Campaign war = New();
            war.Send(FromChenliu(war));
            int inField = war.Front.Battle.State.Units.Count(u => u.FactionId == "wei");
            Aftermath end = TakePuyang(war);
            Assert.IsTrue(end.Taken);
            Assert.AreEqual(("puyang", "wei", "lu", inField), (end.PlaceId, end.WinnerId, end.FallenId, end.Entered));
            Assert.IsNull(war.Front);
            NationCity city = war.Mine.City("puyang");
            Assert.AreEqual(end.City, city);
            Assert.AreEqual("wei", city.Place.FactionId);
            Assert.AreEqual("market,farm,farm,barracks,smithy", string.Join(",", new[] { "market", "farm", "farm", "barracks", "smithy" }.Where(f => city.Sites.Any(s => s.Built && s.Facility.Id == f))));
            Assert.AreEqual((3000, 50), (city.Gold, city.Order));
            Assert.AreEqual(Rules.Round(6500 * .35), city.Defense);
            Assert.IsTrue(city.Troops >= 36000, "들어간 부대와 남은 수비병의 절반");
            Assert.AreEqual(9, war.Mine.Stewards.Count(s => s.CityId == "puyang"));
            Assert.IsTrue(war.Map.Posts.All(p => p.FactionId != "lu"), "창정도 넘어온다");
            Assert.IsTrue(war.Mine.LedgerOf(city).MonthlyGold > 0);
            Assert.IsTrue(city.Sites.Any(s => s.Facility?.Grown != null && war.Mine.Partners(s.Facility.Grown).Any()), "이어받은 시설도 이어지고 키울 수 있다");

            // 길에 있던 지원군은 이제 내 도시에 들어가고, 복양에서 일을 맡길 수 있다.
            Assert.IsNull(war.Mine.Begin("puyang", null, "patrol", "cao_cao"));
            Tidings news = Wait(war, 3);
            Assert.AreEqual(0, war.Armies.Count);
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "cheng_yu" && s.CityId == "puyang"));
            Assert.IsTrue(city.Defense > Rules.Round(6500 * .35), "싸움이 없으면 성벽이 고쳐진다");
        }

        [Test]
        public void 모두_물러나면_싸움이_끝나고_다시_치면_지키는_쪽이_나와_맞선다()
        {
            Campaign war = New();
            WithdrawAll(war);
            Aftermath end = war.Settle();
            Assert.IsFalse(end.Taken);
            Assert.AreEqual(("lu", 5), (end.WinnerId, end.Entered));
            Assert.IsNull(war.Front);
            Assert.AreEqual(6, war.Armies.Count);
            Assert.IsNull(war.Settle());
            Wait(war, 4);
            Assert.AreEqual(0, war.Armies.Count);

            MusterOrder again = war.Advise("chenliu", "puyang");
            MusterPlan plan = war.Plan(again);
            Assert.IsNull(plan.Error);
            Assert.IsNull(war.Send(again));
            Tidings news = Wait(war, plan.Turns);
            Assert.AreEqual(war.Front, news.Opened.Single());
            FactionView view = war.Front.Battle.ViewFor("wei");
            Assert.AreEqual(1, view.Units.Count(u => u.FactionId == "wei"));
            Assert.AreEqual(3, view.Units.Count(u => u.FactionId == "lu"));
            Assert.IsTrue(view.Castles.Single().Troops > 20000, "성에도 병사를 남긴다");
            Assert.AreEqual(0, view.Objective.LastTurn);
            Assert.AreEqual(view.Units.Count, view.Units.Select(u => u.Coord).Distinct().Count());
            for (int i = 0; i < 40 && war.Front != null; i++) Turn(war);
            Assert.IsNull(war.Front, "병량이 떨어지면 싸움이 끝난다");
        }

        [Test]
        public void 무너진_부대의_장수는_병사_없이_돌아온다()
        {
            Campaign war = New();
            UnitState unit = war.Front.Battle.State.Units.First(u => u.Id == "wei-2");
            unit.Troops = 30;
            unit.Food = 0;
            Turn(war);
            Army party = war.Armies.FirstOrDefault(a => a.Officers.Any(o => o.Id == "xiahou_dun"));
            Assert.IsNotNull(party);
            Assert.AreEqual((0, 0, "하후돈 일행"), (party.Troops, party.Food, party.Name));
            for (int i = 0; i < 4; i++) Wait(war);
            Assert.AreEqual(2, war.Mine.Stewards.Count(s => s.Officer.Id == "xiahou_dun" || s.Officer.Id == "li_dian"));
        }

        [Test]
        public void 새로_모은_병사는_기력이_낮고_훈련하면_오른다()
        {
            Nation nation = New().Mine;
            NationCity city = nation.City("xuchang");
            int barracks = city.Sites.First(s => s.Facility?.Id == "barracks").Plot.Index, troops = city.Troops;
            CivicPlan recruit = nation.PlanJob("xuchang", barracks, "recruit", "xun_yu");
            int expected = nation.MoraleWith(city, recruit.Amount);
            Assert.IsTrue(expected < 80);
            Assert.IsNull(nation.Begin("xuchang", barracks, "recruit", "xun_yu"));
            while (nation.Tasks.Count > 0) nation.Pass();
            Assert.AreEqual((troops + recruit.Amount, expected), (city.Troops, city.Morale));
            CivicPlan drill = nation.PlanJob("xuchang", barracks, "drill", "cao_hong");
            Assert.IsTrue(drill.Amount > nation.PlanJob("xuchang", barracks, "drill", "xun_yu").Amount, "훈련은 통솔을 본다");
            Assert.IsNull(nation.Begin("xuchang", barracks, "drill", "cao_hong"));
            nation.Pass();
            Assert.AreEqual(expected + drill.Amount, city.Morale);
        }

        [Test]
        public void 맡기면_보낼_수_있는_부대를_꾸리고_도시에_장수를_남긴다()
        {
            Campaign war = New();
            foreach (string id in new[] { "xuchang", "chenliu" })
            {
                MusterOrder order = war.Advise(id, "puyang");
                MusterPlan plan = war.Plan(order);
                Assert.IsNull(plan.Error, id);
                Assert.IsTrue(plan.LeftOfficers >= 1, id);
                Assert.IsTrue(plan.Lasts >= plan.Turns + 5, id);
            }
            Assert.AreEqual("cao_hong", war.Advise("xuchang", "puyang").OfficerIds[0]);
            war.Mine.City("luoyang").Troops = 500;
            Assert.IsNull(war.Advise("luoyang", "puyang"));
        }

        [Test]
        public void 같은_시드와_명령이면_같은_천하가_된다()
        {
            string Play(uint seed)
            {
                Campaign war = New(seed);
                war.Send(war.Advise("chenliu", "puyang"));
                var log = new List<string>();
                for (int i = 0; i < 14; i++)
                {
                    Tidings news = Turn(war);
                    if (i == 6 && war.Mine.Stewards.Any(s => s.CityId == "xuchang" && s.Task == null) && war.Advise("xuchang", "puyang") is MusterOrder more) war.Send(more);
                    log.Add(string.Join("/", news.Marches) + string.Join(",", war.Mine.Cities.Select(c => $"{c.Id}{c.Troops}:{c.Food}:{c.Gold}:{c.Morale}")) + war.Front?.Battle.Turn + string.Join(",", war.Armies.Select(a => a.Name + a.TurnsLeft)));
                }
                return string.Join("\n", log);
            }
            Assert.AreEqual(Play(3), Play(3));
            Assert.IsTrue(Play(3) != Play(4));
        }
    }
}
