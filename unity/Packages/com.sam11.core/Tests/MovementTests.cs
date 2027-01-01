using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class MovementTests
    {
        private sealed class TestUnit : IMapUnit
        {
            public string Id { get; set; }
            public string FactionId { get; set; }
            public HexCoord Coord { get; set; }
            public int Troops { get; set; } = 5000;
        }

        private static TestUnit Unit(string id, string faction, int col, int row) =>
            new TestUnit { Id = id, FactionId = faction, Coord = Hex.FromOffset(col, row) };

        private static HexMap Plain(int width, int height, Terrain terrain = Terrain.Plain, params (int, int)[] cells)
        {
            var map = new HexMap(width, height);
            for (int row = 0; row < height; row++)
            for (int col = 0; col < width; col++)
                map.Set(Hex.FromOffset(col, row), cells.Contains((col, row)) ? terrain : Terrain.Plain);
            return map;
        }

        private static MoveQuery Query(HexMap map, TestUnit mover, Branch branch, params TestUnit[] others) =>
            new MoveQuery
            {
                Map = map, FactionId = mover.FactionId, UnitId = mover.Id, Profile = new MoveProfile(branch),
                Units = others.Prepend(mover).ToList(),
            };

        private static HexCoord Parse(string text)
        {
            string[] parts = text.Split(',');
            return new HexCoord(int.Parse(parts[0]), int.Parse(parts[1]));
        }

        [Test]
        public void 웹판과_이동_범위와_길이_같다()
        {
            Scenario scenario = GameData.Load(TestFiles.ReadData).Scenario;
            int index = 0;
            foreach (JsonValue c in TestFiles.ReadGolden("web-v0.5-movement.json")["cases"].Items)
            {
                string label = $"{index++}번째 경우";
                var branch = (Branch)Enum.Parse(typeof(Branch), c["branch"].AsString, true);
                var query = new MoveQuery
                {
                    Map = scenario.Map,
                    FactionId = "wei",
                    UnitId = "me",
                    IgnoreZoc = c["ignoreZoc"].AsBool,
                    Profile = new MoveProfile(branch)
                    {
                        IgnoreForestPenalty = c["ignoreForestPenalty"].AsBool,
                        IgnoreFordPenalty = c["ignoreFordPenalty"].AsBool,
                        AllowMountain = c["allowMountain"].AsBool,
                        FlatCostDelta = c["flatCostDelta"].AsInt,
                    },
                    Units = c["units"].Items.Select(u => u.AsString.Split(':')).Select(p => (IMapUnit)new TestUnit
                        { Id = p[0], FactionId = p[1], Coord = Parse(p[2]), Troops = int.Parse(p[3]) }).ToList(),
                    BlockedCities = new HashSet<HexCoord>(
                        scenario.Cities.Where(city => city.FactionId != "wei").Select(city => city.Coord)),
                };

                HexCoord start = Parse(c["start"].AsString);
                IEnumerable<string> reach = Movement.Reachable(start, Movement.BaseMove(branch), query).Values
                    .Select(n => $"{n.Coord}:{n.Cost}:{n.Parent?.ToString() ?? "-"}:" +
                                 $"{(n.StoppedByZoc ? 1 : 0)}{(n.CanEndHere ? 1 : 0)}")
                    .OrderBy(s => s, StringComparer.Ordinal);
                Assert.AreEqual(c["reach"].AsString, string.Join(" ", reach), label);

                HexPath path = Movement.ShortestPath(start, Parse(c["goal"].AsString), query);
                string actual = path == null
                    ? null
                    : $"{path.Cost}:{(path.StoppedByZoc ? 1 : 0)}:{string.Join(" ", path.Steps)}";
                Assert.AreEqual(c["path"].IsNull ? null : c["path"].AsString, actual, label);
            }
            Assert.AreEqual(60, index);
        }

        [Test]
        public void 웹판과_남은_이동_비용이_같다()
        {
            Scenario scenario = GameData.Load(TestFiles.ReadData).Scenario;
            foreach (JsonValue f in TestFiles.ReadGolden("web-v0.5-movement.json")["fields"].Items)
            {
                City city = scenario.Cities.Single(c => c.Id == f["city"].AsString);
                var branch = (Branch)Enum.Parse(typeof(Branch), f["branch"].AsString, true);
                Dictionary<HexCoord, int> field =
                    Movement.TravelCostField(scenario.Map, city.Coord, new MoveProfile(branch));
                Assert.AreEqual(f["count"].AsInt, field.Count);
                Assert.AreEqual(f["sum"].AsInt, field.Values.Sum());
                Assert.AreEqual(f["mix"].AsInt, field.Sum(p => p.Value * (p.Key.Q * 31 + p.Key.R * 7)));
            }
        }

        [Test]
        public void 지배_영역에_들어서면_멈추고_옆으로_미끄러지지_못한다()
        {
            TestUnit mover = Unit("me", "wei", 3, 3);
            TestUnit enemy = Unit("e", "lu", 4, 3);
            HexCoord slip = Hex.FromOffset(4, 2);
            MoveQuery query = Query(Plain(9, 7), mover, Branch.Cavalry, enemy);

            Dictionary<HexCoord, ReachableHex> blocked = Movement.Reachable(mover.Coord, 4, query);
            Assert.IsFalse(blocked.ContainsKey(slip));
            Assert.IsTrue(blocked.ContainsKey(Hex.FromOffset(2, 3)));
            query.IgnoreZoc = true;
            Assert.AreEqual(4, Movement.Reachable(mover.Coord, 4, query)[slip].Cost);

            HexMap corridor = Plain(9, 7, Terrain.Mountain, (2, 2), (3, 2), (4, 2), (2, 4), (3, 4), (4, 4));
            TestUnit outside = Unit("me", "wei", 2, 3);
            query = Query(corridor, outside, Branch.Cavalry, Unit("e", "lu", 4, 2));
            Dictionary<HexCoord, ReachableHex> reach = Movement.Reachable(outside.Coord, 16, query);
            Assert.IsTrue(reach[Hex.FromOffset(3, 3)].StoppedByZoc);
            Assert.IsFalse(reach.ContainsKey(Hex.FromOffset(4, 3)));
        }

        [Test]
        public void 아군은_지나갈_수만_있고_멈출_수는_없다()
        {
            TestUnit mover = Unit("me", "wei", 1, 2);
            TestUnit ally = Unit("a", "wei", 2, 2);
            MoveQuery query = Query(Plain(7, 5), mover, Branch.Spear, ally);
            Assert.IsNull(Movement.ReachablePath(mover.Coord, ally.Coord, 12, query));
            Assert.AreEqual(3, Movement.ReachablePath(mover.Coord, Hex.FromOffset(3, 2), 12, query).Steps.Count);
        }
    }
}
