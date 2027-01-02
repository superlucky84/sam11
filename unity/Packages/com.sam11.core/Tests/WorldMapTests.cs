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
        public void 전국_지도에는_도시_46곳이_있고_서로_붙어_있지_않다()
        {
            WorldMap map = Read();
            Assert.AreEqual(46, map.Cities.Count);
            Assert.AreEqual(196, map.Year);
            // 성 밖까지의 너비가 240m쯤이므로, 이웃한 두 도시 사이에는 적어도 그만큼의 빈 땅이 남는다.
            foreach (WorldCity a in map.Cities)
                Assert.IsTrue(map.Cities.Where(b => b != a).All(b => a.At.DistanceTo(b.At) > 560), a.Name);
        }

        [Test]
        public void 성은_강에_걸치지_않고_물가의_성은_강둑에_붙는다()
        {
            WorldMap map = Read();
            foreach (WorldCity city in map.Cities)
            {
                double gap = map.Rivers.Min(r => r.Gap(city.At));
                Assert.IsTrue(gap > WorldMap.BankRoom(city) - 1, $"{city.Name}: 강둑까지 {gap:0}m");
            }
            foreach (string name in new[] { "건업", "강하", "강릉", "양양", "장사" })
            {
                WorldCity city = City(map, name);
                Assert.AreEqual("river", city.Style, name);
                WorldBand river = map.Nearest(city.At, out WorldPoint bank, out double half);
                Assert.IsTrue(river != null && city.At.DistanceTo(bank) - half < 72, $"{name}의 나루가 물에 닿는다");
            }
            // 전장의 성은 전장과 맞물려 있으므로 움직이지 않는다.
            Assert.IsTrue(City(map, "복양").At.DistanceTo(map.Project(115.05, 35.72)) < .01);
            Assert.IsTrue(map.Cities.Select(c => c.Style).Distinct().Count() == 6, "지역 양식 여섯을 모두 쓴다");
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
