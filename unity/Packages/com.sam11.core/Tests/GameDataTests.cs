using System;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class GameDataTests
    {
        [Test]
        public void 중원_시나리오를_읽는다()
        {
            GameData data = GameData.Load(TestFiles.ReadData);
            Assert.AreEqual(5, data.Dispositions.Count);
            Assert.AreEqual(30, data.Traits.Count);
            Assert.AreEqual(48, data.Scenario.Officers.Count);
            Assert.AreEqual(6, data.Scenario.Cities.Count);
            Assert.AreEqual(768, data.Scenario.Map.Coords.Count);

            Officer guanYu = data.Scenario.Officers.Single(o => o.Id == "guan_yu");
            Assert.AreEqual("관우", guanYu.Name);
            Assert.AreEqual("맹진", guanYu.Disposition.Name);
            Assert.AreEqual(Aptitude.S, guanYu.Aptitudes[Branch.Halberd]);
            Assert.AreEqual(96, guanYu.Stats.Might);
            Assert.AreEqual(10, guanYu.Disposition.Morale[MoraleEvent.AllyFallen]);
        }

        [Test]
        public void 복양_전장을_읽는다()
        {
            Scenario battle = GameData.Load(TestFiles.ReadData, "battle-puyang.json").Scenario;
            City castle = battle.Cities.Single();
            Assert.AreEqual(7, castle.Footprint.Count);
            Assert.AreEqual(castle.Coord, castle.Footprint[0]);
            Assert.AreEqual(24 * 18, battle.Map.Coords.Count);
            Assert.AreEqual(Terrain.Ford, battle.Map[Hex.FromOffset(17, 10)]);
            Assert.AreEqual(11, battle.Units.Count);
            Assert.IsTrue(battle.Units.All(u => u.Commander.FactionId == u.FactionId));
        }

        [Test]
        public void 모든_도시는_걸어서_오갈_수_있다()
        {
            Scenario scenario = GameData.Load(TestFiles.ReadData).Scenario;
            var query = new MoveQuery { Map = scenario.Map, FactionId = "wei", Profile = new MoveProfile(Branch.Spear) };
            foreach (City from in scenario.Cities)
            foreach (City to in scenario.Cities)
                Assert.IsNotNull(Movement.ShortestPath(from.Coord, to.Coord, query), $"{from.Name} → {to.Name}");
        }

        [Test]
        public void 잘못된_데이터는_어디가_틀렸는지_모두_알린다()
        {
            FormatException error = Assert.Throws<FormatException>(() => GameData.Load(name =>
            {
                string text = TestFiles.ReadData(name);
                return name == "officers.json"
                    ? text.Replace("\"traitId\": \"supreme_command\"", "\"traitId\": \"nothing\"")
                        .Replace("\"might\": 100", "\"might\": 101")
                    : text;
            }));
            StringAssert.Contains("cao_cao: 모르는 특기 nothing", error.Message);
            StringAssert.Contains("lu_bu: 능력치 101", error.Message);
        }

        [Test]
        public void 제이슨의_글자와_숫자를_읽고_틀린_곳을_알린다()
        {
            JsonValue json = JsonValue.Parse("{\"a\": [1, -2.5e1, true, null], \"b\": \"줄\\n\\u6e96\\\"\"}");
            Assert.AreEqual(-25, json["a"].Items.ElementAt(1).AsInt);
            Assert.IsTrue(json["a"].Items.ElementAt(3).IsNull);
            Assert.AreEqual("줄\n準\"", json["b"].AsString);
            Assert.IsNull(json.Find("c"));
            StringAssert.Contains("$.a", Assert.Throws<FormatException>(() => _ = json["a"].AsString).Message);
            foreach (string bad in new[] { "", "{", "[1,]", "{\"a\":1,\"a\":2}", "[1] 2", "\"\\x\"", "nul" })
                Assert.Throws<FormatException>(() => JsonValue.Parse(bad), bad);
        }
    }
}
