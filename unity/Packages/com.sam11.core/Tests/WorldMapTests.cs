using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    public class WorldMapTests
    {
        private const string File = "world-196.json";

        private static WorldMap Read() => WorldMap.Read(TestFiles.ReadData(File));

        private static WorldCity City(WorldMap map, string name) => map.Cities.Single(c => c.Name == name);

        [Test]
        public void 전국_지도에는_도시_42곳이_있다()
        {
            WorldMap map = Read();
            Assert.AreEqual(42, map.Cities.Count);
            Assert.AreEqual(196, map.Year);
            // 성이 서로 겹치지 않는다. 성 하나는 너비가 40m쯤이다.
            foreach (WorldCity a in map.Cities)
                Assert.IsTrue(map.Cities.Where(b => b != a).All(b => a.At.DistanceTo(b.At) > 200), a.Name);
        }

        [Test]
        public void 도시는_실제_방향대로_놓인다()
        {
            WorldMap map = Read();
            WorldPoint puyang = City(map, "복양").At, ye = City(map, "업").At, chengdu = City(map, "성도").At, wu = City(map, "오").At;
            Assert.IsTrue(ye.Z > puyang.Z && ye.X < puyang.X, "업은 복양의 북서쪽이다");
            Assert.IsTrue(chengdu.X < puyang.X && chengdu.Z < puyang.Z && wu.X > puyang.X);
            // 같은 1도라도 중원이 변방보다 넓다.
            double Degree(double lon, double lat) => map.Project(lon, lat).DistanceTo(map.Project(lon + 1, lat));
            Assert.IsTrue(Degree(114, 34) > Degree(103, 26) * 1.6);
        }

        [Test]
        public void 중원_시나리오와_도시의_주인이_같다()
        {
            WorldMap map = Read();
            Scenario scenario = GameData.Load(TestFiles.ReadData).Scenario;
            foreach (City city in scenario.Cities)
                Assert.AreEqual(city.FactionId, map.Cities.Single(c => c.Id == city.Id).FactionId, city.Name);
            foreach (Faction faction in scenario.Factions)
                Assert.AreEqual(faction.LeaderId, map.Factions.Single(f => f.Id == faction.Id).LordId, faction.Name);
        }

        [Test]
        public void 지배_구역은_도시마다_있고_바다에는_없다()
        {
            WorldMap map = Read();
            var domain = new Domain(map);
            foreach (WorldCity city in map.Cities) Assert.AreEqual(city, domain.At(city.At), city.Name);
            var lands = new Dictionary<WorldCity, int>();
            for (int z = 0; z < domain.Depth; z++)
            for (int x = 0; x < domain.Width; x++)
            {
                WorldCity owner = domain[x, z];
                if (owner == null) continue;
                Assert.IsTrue(map.IsLand(domain.Center(x, z)), "바다는 아무도 지배하지 않는다");
                lands[owner] = (lands.TryGetValue(owner, out int n) ? n : 0) + 1;
            }
            foreach (WorldCity city in map.Cities) Assert.IsTrue(lands[city] > 120, $"{city.Name}의 땅이 너무 좁다: {lands[city]}칸");
            Assert.IsNull(domain.At(map.Project(99, 33)), "서쪽 먼 고원은 주인이 없다");
            Assert.IsNull(domain.At(map.Project(123, 34)), "황해는 주인이 없다");
        }

        [Test]
        public void 지배_구역은_산줄기에서_갈린다()
        {
            WorldMap map = Read();
            var domain = new Domain(map);
            // 진령산맥이 관중과 한중을 가른다.
            Assert.AreEqual("장안", domain.At(map.Project(108.2, 34.1)).Name);
            Assert.AreEqual("한중", domain.At(map.Project(107.6, 33.2)).Name);
            var again = new Domain(map);
            Assert.IsTrue(Enumerable.Range(0, domain.Width * domain.Depth)
                .All(i => domain[i % domain.Width, i / domain.Width] == again[i % domain.Width, i / domain.Width]), "늘 같은 결과가 나온다");
        }

        [Test]
        public void 잘못된_지도는_읽지_않는다()
        {
            string text = TestFiles.ReadData(File);
            string Error(string from, string to) => Assert.Throws<FormatException>(() => WorldMap.Read(text.Replace(from, to))).Message;
            Assert.IsTrue(Error("\"id\": \"wu\"", "\"id\": \"ye\"").Contains("두 번"));
            Assert.IsTrue(Error("\"factionId\": \"lu\"", "\"factionId\": \"nobody\"").Contains("모르는 세력"));
            Assert.IsTrue(Error("[120.65, 31.35]", "[124, 31.35]").Contains("바다"));
        }
    }
}
