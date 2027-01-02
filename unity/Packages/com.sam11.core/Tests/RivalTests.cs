using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>다른 나라도 살림을 하고 쳐들어온다 (규칙서 RL-450 ~ RL-459, DC-56)</summary>
    public class RivalTests
    {
        private static Campaign New(uint seed = 7, string player = "wei", bool delegated = false)
        {
            WorldMap map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
            Passage ways = null;
            return new Campaign(TestFiles.ReadData, map, () => ways ??= new Passage(map), seed, player) { Delegated = delegated };
        }

        private static List<Nation> Nations(Campaign war) => war.Map.Factions.Select(f => war.NationOf(f.Id)).Where(n => n != null).ToList();

        /// <summary>천하의 장수가 지금 있는 곳을 모두 센다.</summary>
        private static List<string> Everyone(Campaign war) => Nations(war).SelectMany(n => n.Stewards.Select(s => s.Officer))
            .Concat(war.Map.Factions.SelectMany(f => war.ArmiesOf(f.Id)).SelectMany(a => a.Officers))
            .Concat(war.AllFronts.SelectMany(f => f.Battle.State.Units.SelectMany(u => u.Roster))).Concat(war.Wanderers).Select(o => o.Id).ToList();

        /// <summary>다른 나라의 부대를 그곳으로 보낸다.</summary>
        private static Army Send(Campaign war, string factionId, string from, string goal, string officer, int troops, Branch branch = Branch.Spear)
        {
            Nation nation = war.NationOf(factionId);
            nation.City(from).Troops = Math.Max(nation.City(from).Troops, troops + 3000);
            nation.City(from).Food = 40000;
            if (branch != Branch.Sword) nation.City(from).Stock[branch] = troops;
            Assert.IsNull(war.Send(nation, new MusterOrder { CityId = from, GoalId = goal, OfficerIds = new[] { officer }, Branch = branch, Troops = troops, FoodTurns = 20 }));
            return war.ArmiesOf(factionId).Last();
        }

        private static Front Invade(Campaign war, out Tidings news, string officer = "zhang_xiu", int troops = 8000)
        {
            Send(war, "zhang_xiu", "wan", "xuchang", officer, troops);
            news = null;
            for (int i = 0; i < 9 && war.FrontAt("xuchang") == null; i++) news = war.Pass(war.Front);
            return war.FrontAt("xuchang");
        }

        private static Aftermath Fall(Campaign war, Front front)
        {
            BattleState field = front.Battle.State;
            CastleState castle = field.Castle(front.PlaceId);
            castle.Defense = 1;
            UnitState unit = field.Units.First(u => u.FactionId == front.AttackerId);
            unit.Coord = castle.Cells.SelectMany(c => Hex.Directions.Select(d => c + d)).First(c => field.IsFree(c, unit) && !field.Afloat(c));
            while (front.Battle.ActiveFactionId != front.AttackerId) front.Battle.EndTurn().Do();
            unit.Acted = false;
            front.Battle.Act(unit.Id, UnitAction.Siege(front.PlaceId)).Do();
            return war.Settle(front);
        }

        [Test]
        public void 모든_나라에_군주가_있고_모든_도시에_장수가_있다()
        {
            Campaign war = New();
            Assert.AreEqual(19, Nations(war).Count);
            foreach (Nation nation in Nations(war))
            {
                Officer lord = war.LordOf(nation.FactionId);
                Assert.IsNotNull(lord, nation.FactionId);
                Assert.AreEqual(nation.FactionId, lord.FactionId);
                Assert.IsTrue(nation.Aims.Count > 0 && !nation.Aims.Contains(nation.FactionId), lord.Name);
                foreach (NationCity city in nation.Cities.Where(c => c.Id != "puyang")) Assert.IsTrue(nation.Stewards.Any(s => s.CityId == city.Id), city.Name);
            }
            List<string> all = Everyone(war);
            Assert.AreEqual(all.Count, all.Distinct().Count(), "장수는 한 곳에만 있다");
            Assert.AreEqual(163, all.Count);
        }

        [Test]
        public void 천하가_여러_해_돌아가도_장수와_살림이_어긋나지_않는다()
        {
            Campaign war = New(3, delegated: true);
            int built = 0, taken = 0;
            for (int turn = 1; turn <= 60; turn++)
            {
                Tidings news = war.Pass();
                taken += news.Rumors.Concat(news.Ended).Count(e => e.Taken);
                if (turn <= 6) Assert.AreEqual("puyang", war.AllFronts.Select(f => f.PlaceId).DefaultIfEmpty("puyang").Single(), "처음 두 달은 새로 쳐들어가지 않는다");
                List<string> all = Everyone(war);
                Assert.AreEqual((163, 163), (all.Count, all.Distinct().Count()), $"{turn}턴");
                foreach (NationCity city in Nations(war).SelectMany(n => n.Cities))
                {
                    Assert.IsTrue(city.Gold >= 0 && city.Food >= 0 && city.Troops >= 0 && city.Defense >= 0 && city.Weapons.Values.All(w => w >= 0), $"{turn}턴 {city.Name}");
                    Assert.AreEqual(war.AllFronts.Any(f => f.PlaceId == city.Id), city.Besieged, city.Name);
                }
                if (turn == 12) built = Nations(war).Where(n => n.FactionId != "wei").SelectMany(n => n.Cities).Sum(c => c.Sites.Count(s => s.Built));
            }
            Campaign start = New();
            Assert.IsTrue(built > 10 + Nations(start).Where(n => n.FactionId != "wei").SelectMany(n => n.Cities).Sum(c => c.Sites.Count(s => s.Built)), "다른 나라도 시설을 짓는다");
            Assert.IsTrue(taken >= 3, $"땅의 주인이 {taken}번 바뀌었다");
        }

        [Test]
        public void 같은_시드면_다른_나라도_똑같이_움직인다()
        {
            string Play(uint seed)
            {
                Campaign war = New(seed);
                for (int i = 0; i < 16; i++) war.Pass();
                return string.Join("\n", Nations(war).SelectMany(n => n.Cities).Select(c => $"{c.Id} {c.Seat.FactionId} {c.Troops} {c.Gold} {c.Food} {c.Order}")) + string.Join(",", war.Wars.Select(w => w.Place.Id));
            }
            Assert.AreEqual(Play(5), Play(5));
            Assert.IsTrue(Play(5) != Play(6));
        }

        [Test]
        public void 나라_AI는_남의_금과_병량과_장수를_보지_않는다()
        {
            string Decide(Action<Campaign> secret)
            {
                Campaign war = New();
                while (war.Turn <= war.Mine.Rules.War.Calm) war.Pass(war.Front);
                secret(war);
                for (uint seed = 1; seed <= 12; seed++) Regent.Rule(new Outlook(war, war.NationOf("yuan_shao")), Rng.FromSeed(seed));
                return string.Join("\n", war.ArmiesOf("yuan_shao").Select(a => $"{a.Name} {a.GoalId} {a.Troops}").Concat(war.NationOf("yuan_shao").Tasks.Select(t => $"{t.CityId} {t.Plot} {t.Job?.Id ?? t.Into.Id}")));
            }
            string plain = Decide(war => { });
            Assert.IsTrue(plain.Contains("부대"), "쳐들어갈 곳이 있다");
            Assert.AreEqual(plain, Decide(war =>
            {
                foreach (Nation other in Nations(war).Where(n => n.FactionId != "yuan_shao"))
                    foreach (NationCity city in other.Cities) (city.Gold, city.Food, city.Order, city.Morale) = (99999, 0, 1, 1);
            }));
            Assert.IsTrue(plain != Decide(war =>
            {
                foreach (WorldCity city in war.Map.Cities.Where(c => c.FactionId != "yuan_shao")) war.HoldAt(city.Id).Troops = 90000;
            }), "눈에 보이는 수비병은 본다");
        }

        [Test]
        public void 남의_부대는_가까이_와야_보이고_내_땅으로_올_때만_갈_곳을_안다()
        {
            Campaign war = New();
            Army army = Send(war, "zhang_xiu", "wan", "xuchang", "zhang_xiu", 7600);
            Assert.AreEqual(0, war.Sightings.Count(s => s.ArmyId == army.Id), "떠나기 전에는 모른다");
            Tidings news = war.Pass(war.Front);
            Sighting seen = news.Sighted.Single(s => s.ArmyId == army.Id);
            Assert.AreEqual((8000, "xuchang", "장수", army.TurnsLeft), (seen.Troops, seen.Goal.Id, seen.Leader.Name, seen.Turns));
            Assert.IsTrue(seen.Ahead.Count > 1);
            Assert.AreEqual(0, war.See(war.NationOf("shi_xie")).Count, "멀리 있는 나라는 모른다");

            Campaign other = New();
            Army passing = Send(other, "zhang_xiu", "wan", "runan", "zhang_xiu", 7600);
            Sighting stranger = null;
            for (int i = 0; i < 5 && stranger == null && other.ArmiesOf("zhang_xiu").Contains(passing); i++)
            {
                other.Pass(other.Front);
                stranger = other.Sightings.FirstOrDefault(s => s.ArmyId == passing.Id);
            }
            Assert.IsNotNull(stranger);
            Assert.IsNull(stranger.Goal);
            Assert.IsNull(stranger.Ahead);
        }

        [Test]
        public void 쳐들어오면_쉬던_장수들이_나와_맞서고_성에서_더_내보낼_수_있다()
        {
            Campaign war = New();
            NationCity city = war.Mine.City("xuchang");
            Assert.IsNull(war.Mine.Begin("xuchang", null, "patrol", "xun_yu"));
            war.Mine.Tasks.Single().Left = 30;
            Front front = Invade(war, out Tidings news);
            Assert.AreEqual(front, news.Opened.Single());
            Assert.AreEqual(("zhang_xiu", "wei"), (front.AttackerId, front.Place.FactionId));
            Assert.IsTrue(war.NationOf("wei").Aims.Contains("zhang_xiu"));
            UnitState mine = front.Battle.State.Units.Single(u => u.FactionId == "wei");
            Assert.AreEqual("cao_hong", mine.Commander.Id, "일을 맡은 순욱은 나오지 않는다");
            Assert.AreEqual(city.Troops, front.Battle.State.Castle("xuchang").Troops);
            Assert.IsTrue(city.Troops > mine.Troops * 2, "절반 넘게 성에 남긴다");

            war.Mine.Stop(war.Mine.Tasks.Single());
            MusterOrder sally = war.Advise("xuchang", "xuchang");
            MusterPlan plan = war.Plan(sally);
            Assert.IsNull(plan.Error);
            Assert.AreEqual(1, plan.Turns);
            int inside = city.Troops;
            Assert.IsNull(war.Send(sally));
            Assert.AreEqual(inside - sally.Troops, front.Battle.State.Castle("xuchang").Troops);
            Assert.IsNull(war.Cancel(war.Armies.Single().Id));
            Assert.AreEqual(inside, front.Battle.State.Castle("xuchang").Troops);
            Assert.IsNull(war.Send(sally));
            string id = war.Armies.Single().Id;
            news = war.Pass(front);
            Assert.AreEqual(id, news.Field.OfType<UnitArrived>().Single().Unit.Id);
            CastleState castle = front.Battle.State.Castle("xuchang");
            Assert.IsTrue(Battlefields.Distance(front.Battle.State.Unit(id).Coord, castle) <= 3, "성 앞에 선다");
            StringAssert.Contains("이미 이곳", war.Plan(new MusterOrder { CityId = "chenliu", GoalId = "chenliu", OfficerIds = new[] { "cheng_yu" }, Troops = 2000, FoodTurns = 3 }).Error);
        }

        [Test]
        public void 에워싸인_내_도시로_간_부대는_전장_가장자리에_나타나고_장수만_가면_성에_든다()
        {
            Campaign war = New();
            Front front = Invade(war, out _);
            Assert.IsNull(war.Send(new MusterOrder { CityId = "chenliu", GoalId = "xuchang", OfficerIds = new[] { "cheng_yu" }, Branch = Branch.Spear, Troops = 3000, FoodTurns = 12 }));
            Assert.IsNull(war.Send(new MusterOrder { CityId = "chenliu", GoalId = "xuchang", OfficerIds = new[] { "xun_you" } }));
            string id = war.Armies.First(a => a.Troops > 0).Id;
            for (int i = 0; i < 6 && war.Armies.Count > 0; i++) war.Pass(front);
            BattleState field = front.Battle.State;
            UnitState relief = field.Unit(id);
            Assert.IsTrue(Hex.Directions.Any(d => !field.Map.Contains(relief.Coord + d)));
            Assert.AreEqual("xuchang", war.Mine.Stewards.Single(s => s.Officer.Id == "xun_you").CityId);
        }

        [Test]
        public void 도시를_잃으면_장수들은_다른_도시로_가고_모두_잃으면_끝난다()
        {
            Campaign war = New();
            Aftermath end = Fall(war, Invade(war, out _));
            Assert.AreEqual((true, "zhang_xiu", "wei", "zhang_xiu"), (end.Taken, end.AttackerId, end.DefenderId, end.WinnerId));
            Assert.IsNull(end.City);
            Assert.IsNull(war.Mine.City("xuchang"));
            Assert.AreEqual(Ending.None, war.Ending);
            for (int i = 0; i < 4; i++) war.Pass(war.Front);
            Assert.IsTrue(war.Mine.Stewards.Any(s => s.Officer.Id == "xun_yu") || war.Armies.Any(a => a.Officers.Any(o => o.Id == "xun_yu")), "순욱은 살아 돌아온다");

            foreach (string id in new[] { "chenliu", "luoyang" }) war.Surrender(id, "zhang_xiu");
            Assert.AreEqual(Ending.Fallen, war.Ending);
            war.Pass();
            Assert.AreEqual(0, war.Fronts.Count, "복양에 남은 부대도 흩어진다");
            Assert.AreEqual("lu", war.Map.Place("puyang").FactionId);
            for (int i = 0; i < 3; i++) war.Pass();
            Assert.AreEqual((0, 0), (war.Armies.Count, war.Sightings.Count));
            Assert.IsTrue(Everyone(war).Contains("cao_cao"), "재야로 떠났다");
        }

        [Test]
        public void 천하의_도시를_모두_얻으면_통일이다()
        {
            Campaign war = New();
            foreach (WorldCity city in war.Map.Cities.Where(c => c.FactionId != "wei").ToList()) war.Surrender(city.Id, "wei");
            Assert.AreEqual(Ending.Unified, war.Ending);
            Assert.AreEqual(1, Nations(war).Count);
            war.Pass();
        }

        [Test]
        public void 이기기_어려워진_나라는_부대를_물린다()
        {
            Campaign war = New();
            Front front = Invade(war, out _, troops: 2000);
            List<Aftermath> ends = new List<Aftermath>();
            for (int i = 0; i < 4 && war.FrontAt("xuchang") != null; i++) ends.AddRange(war.Pass(war.FrontAt("puyang")).Ended);
            Aftermath end = ends.Single();
            Assert.AreEqual(("wei", false), (end.WinnerId, end.Taken));
            Assert.IsTrue(war.ArmiesOf("zhang_xiu").Any(a => a.Returning && a.Troops > 0) || war.NationOf("zhang_xiu").Stewards.Any(s => s.Officer.Id == "zhang_xiu"));
        }

        [Test]
        public void 남의_싸움은_어디서_누가_싸우는지만_알고_끼어들지_못한다()
        {
            Campaign war = New();
            Send(war, "zhang_xiu", "wan", "xinye", "zhang_xiu", 7000);
            for (int i = 0; i < 4 && war.Wars.Count == 0; i++) war.Pass(war.Front);
            (WorldPlace place, string attacker) = war.Wars.Single();
            Assert.AreEqual(("xinye", "zhang_xiu"), (place.Id, attacker));
            Assert.IsNull(war.FrontAt("xinye"));
            Assert.AreEqual(1, war.Fronts.Count);
            Assert.IsNull(war.Send(new MusterOrder { CityId = "xuchang", GoalId = "xinye", OfficerIds = new[] { "cao_hong" }, Branch = Branch.Cavalry, Troops = 2000, FoodTurns = 20 }));
            string id = war.Armies.Single().Id;
            for (int i = 0; i < 3 && war.Wars.Count > 0 && war.Armies.Any(a => a.Id == id && !a.Returning); i++) war.Pass(war.Front);
            Assert.IsTrue(war.Wars.Count == 0 || war.Armies.Single().Returning);
        }
    }
}
