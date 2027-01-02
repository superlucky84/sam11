using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class CombatTests
    {
        private sealed class Fighter : ICombatant
        {
            public string Id { get; set; }
            public string FactionId { get; set; }
            public HexCoord Coord { get; set; }
            public int Troops { get; set; }
            public int MaxTroops { get; set; }
            public int Morale { get; set; }
            public UnitProfile Profile { get; set; }
            public Composure Composure => Composure.Steady;
            public bool Focused => false;
            public bool Bound => false;
            public bool Opened => false;
            public Supply Supply { get; set; }
        }

        private sealed class Wall : ICastle
        {
            public string Id => "castle";
            public string Name => "성";
            public bool IsPost => false;
            public bool IsPort => false;
            public string FactionId => "lu";
            public HexCoord Coord { get; set; }
            public IReadOnlyList<HexCoord> Cells => new[] { Coord };
            public int Troops { get; set; }
            public int Defense => 3000;
            public int MaxDefense => 3000;
            public bool Thick => false;
            public (double East, double South)? Facing => null;
            public int Towers => 0;
            public int Chains => 0;
        }

        private sealed class Ground : IBattlefield
        {
            public Rules Rules { get; set; }
            public HexMap Map { get; set; }
            public HexMap MapOf(string factionId) => Map;
            public IReadOnlyList<ICombatant> Units { get; set; }
            public IReadOnlyList<ICastle> Castles { get; set; } = Array.Empty<ICastle>();
            public IReadOnlyList<IWork> Works => Array.Empty<IWork>();
            public IReadOnlyList<Narrow> Narrows => Array.Empty<Narrow>();
        }

        [Test]
        public void 웹판과_공격_혼란_공성_결과가_같다()
        {
            GameData data = GameData.Load(TestFiles.ReadData);
            Dictionary<string, Officer> officers = data.Scenario.Officers.ToDictionary(o => o.Id);
            // 대응의 배율은 웹판의 값으로 되돌려 공식만 견준다. 흘려 물러나기는 규칙이 바뀌어 배율 없이 견준다 (규칙서 RL-211).
            ResponseRules rules = data.Rules.Response;
            (rules.CounterCounter, rules.HoldCounter, rules.HoldGuard, rules.YieldDamage) = (.8, .3, .35, 1);
            int index = 0;
            foreach (JsonValue c in TestFiles.ReadGolden("web-v0.5-combat.json")["cases"].Items)
            {
                string label = $"{index++}번째 경우";
                var map = new HexMap(15, 15);
                foreach (HexCoord cell in Hex.Spiral(default, 6)) map.Set(cell, Terrain.Plain);

                Fighter Read(string id, string faction, HexCoord at, JsonValue json)
                {
                    map.Set(at, (Terrain)Enum.Parse(typeof(Terrain), json["terrain"].AsString, true));
                    var branch = (Branch)Enum.Parse(typeof(Branch), json["branch"].AsString, true);
                    return new Fighter
                    {
                        Id = id, FactionId = faction, Coord = at, Troops = json["troops"].AsInt,
                        MaxTroops = json["maxTroops"].AsInt, Morale = json["morale"].AsInt,
                        Profile = new UnitProfile(json["officers"].Items.Select(o => officers[o.AsString]).ToList(), branch, data.Tactics),
                    };
                }

                Fighter a = Read("a", "wei", default, c["attacker"]);
                Fighter d = Read("d", "lu", new HexCoord(c["distance"].AsInt, 0), c["defender"]);
                var field = new Ground { Rules = data.Rules, Map = map, Units = new[] { a, d } };

                var responses = new Response?[] { Response.Counter, Response.Hold, Response.Yield, null };
                List<JsonValue> results = c["stances"].Items.ToList();
                for (int i = 0; i < responses.Length; i++)
                {
                    JsonValue expected = results[i];
                    AttackForecast actual = Combat.Attack(field, a, d, responses[i]);
                    string at = $"{label}, 대응 {responses[i]}";
                    JsonValue damage = responses[i] == Response.Yield ? results[3] : expected;
                    // 불굴과 철벽이 굳게 지키기를 돕는 것은 새 규칙이다 (규칙서 RL-225).
                    bool sturdier = responses[i] == Response.Hold && TraitRules.HoldGuard(d.Profile) > 0;
                    if (!sturdier)
                    {
                        Assert.AreEqual(damage["damage"].AsInt, actual.Damage, at);
                        Assert.AreEqual(damage["critDamage"].AsInt, actual.CritDamage, at);
                    }
                    Assert.IsTrue(Math.Abs(expected["crit"].AsDouble - actual.CritChance) < 1e-9, at + ": 회심 확률");
                    if (!actual.Kills && !sturdier) Assert.AreEqual(expected["counter"].AsInt, actual.CounterDamage, at);
                    JsonValue to = expected["yieldTo"];
                    HexCoord? cell = null;
                    if (!to.IsNull)
                    {
                        List<int> pair = to.Items.Select(v => v.AsInt).ToList();
                        cell = new HexCoord(pair[0], pair[1]);
                    }
                    Assert.AreEqual(cell, actual.YieldTo, at);
                }

                // 웹판의 둘째 값은 굳게 지키는 부대가 혼란에 더 잘 걸리던 옛 규칙이다.
                JsonValue confuse = c["confuse"].Items.First();
                ConfuseForecast trick = Combat.Confuse(field, a, d);
                Assert.AreEqual(confuse["cost"].AsInt, trick.MoraleCost, label);
                double chance = confuse["immune"].AsBool ? 0 : confuse["chance"].AsDouble;
                Assert.IsTrue(Math.Abs(chance - trick.Chance) < 1e-9, $"{label}: 혼란 {chance} / {trick.Chance}");

                var castle = new Wall { Coord = new HexCoord(-1, 0), Troops = c["garrison"].AsInt };
                SiegeForecast siege = Combat.Siege(field, a, castle);
                Assert.AreEqual(c["siege"]["wall"].AsInt, siege.WallDamage, label);
                Assert.AreEqual(c["siege"]["troops"].AsInt, siege.TroopsDamage, label);
                if (!siege.Falls) Assert.AreEqual(c["siege"]["counter"].AsInt, siege.CounterDamage, label);
            }
            Assert.AreEqual(240, index);
        }

        [Test]
        public void 수치가_빠진_규칙_파일은_읽지_않는다()
        {
            string text = TestFiles.ReadData("rules.json").Replace("\"critBase\": 0.08, ", "");
            string message = null;
            try { Rules.Read(JsonValue.Parse(text)); }
            catch (Exception e) { message = e.Message; }
            StringAssert.Contains("critBase", message);
        }

        [Test]
        public void 받침에_맞는_조사를_붙인다()
        {
            Assert.AreEqual("복양을", Korean.Object("복양"));
            Assert.AreEqual("여포 부대가", Korean.Subject("여포 부대"));
            Assert.AreEqual("서울로", Korean.Toward("서울"));
            Assert.AreEqual("복양으로", Korean.Toward("복양"));
            Assert.AreEqual("허도로", Korean.Toward("허도"));
        }
    }
}
