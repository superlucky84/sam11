using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Sam11.Core.Tests
{
    /// <summary>관문과 항구, 그곳으로 모이는 길 (규칙서 RL-806~808, DC-46)</summary>
    public class PassageTests
    {
        private static readonly WorldMap Map = WorldMap.Read(TestFiles.ReadData("world-196.json"));
        private static readonly Passage Ways = new Passage(Map);

        private static WorldCity City(string name) => Map.Cities.Single(c => c.Name == name);

        private static WorldPost Post(string name) => Map.Posts.Single(p => p.Name == name);

        [Test]
        public void 길목은_가까운_도시에_딸리고_서로_겹치지_않는다()
        {
            Assert.IsTrue(Map.Posts.Count(p => p.Kind == PostKind.Pass) >= 15);
            Assert.IsTrue(Map.Posts.Count(p => p.Kind == PostKind.Port) >= 15);
            foreach (WorldPost post in Map.Posts)
            {
                IEnumerable<WorldCity> near = Map.Cities.OrderBy(c => c.At.DistanceTo(post.At)).Take(6);
                Assert.IsTrue(near.Contains(post.City), $"{post.Name}이 딸린 {post.City.Name}이 멀다");
                Assert.IsTrue(Map.Cities.All(c => c.At.DistanceTo(post.At) > 200), $"{post.Name}이 성에 붙어 있다");
                Assert.IsTrue(Map.Posts.All(p => p == post || p.At.DistanceTo(post.At) > 100), $"{post.Name}이 다른 길목에 붙어 있다");
            }
        }

        [Test]
        public void 길목_둘레는_딸린_도시의_땅이다()
        {
            var domain = new Domain(Map);
            foreach (WorldPost post in Map.Posts) Assert.AreEqual(post.City, domain.At(post.At), post.Name);
        }

        [Test]
        public void 어느_도시든_길로_이어진다()
        {
            var seen = new HashSet<WorldCity> { City("낙양") };
            for (int before = 0; before < seen.Count;)
            {
                before = seen.Count;
                foreach (Road road in Ways.Roads)
                    if (seen.Contains(road.From) || seen.Contains(road.To)) seen.UnionWith(new[] { road.From, road.To });
            }
            Assert.AreEqual(Map.Cities.Count, seen.Count);
        }

        [Test]
        public void 길목마다_지나는_길이_있다()
        {
            foreach (WorldPost post in Map.Posts) Assert.IsTrue(Ways.Roads.Any(r => r.Route.Posts.Contains(post)), post.Name);
        }

        [Test]
        public void 길은_높은_산을_넘지_않고_큰_강은_항구로만_건넌다()
        {
            foreach (Road road in Ways.Roads)
            {
                string name = $"{road.From.Name}-{road.To.Name}";
                IReadOnlyList<WorldPoint> line = road.Route.Line;
                bool Afloat(WorldPoint p) => Map.Rivers.Any(r => r.Closed && r.Gap(p) < -10);
                for (int i = 0; i < line.Count; i++)
                {
                    Assert.IsTrue(Map.IsLand(line[i]), $"{name}: 바다를 지난다");
                    // 산속을 지날 때는 늘 골짜기 안이다.
                    if (Afloat(line[i]) || Map.Ridges.All(r => !r.Closed || line[i].DistanceTo(r.Points) > r.HalfWidth * Passage.Core - 24)) continue;
                    Assert.IsTrue(Map.Posts.Any(p => p.Way != null && line[i].DistanceTo(p.Way) < Passage.WayHalf + 16), $"{name}: 산을 넘는다 {line[i].X:0}, {line[i].Z:0}");
                }
                // 물가를 스쳐 가는 곳이 있으므로, 물 위나 뭍에 확실히 있을 때만 배에 탔는지 내렸는지 따진다.
                bool afloat = false;
                for (int i = 1; i < line.Count; i++)
                {
                    double gap = Map.Rivers.Where(r => r.Closed).Min(r => r.Gap(line[i]));
                    bool now = gap < -10 || gap < 10 && afloat;
                    if (now == afloat) continue;
                    afloat = now;
                    Assert.IsTrue(Map.Posts.Any(p => p.Kind == PostKind.Port && p.At.DistanceTo(line[i]) < 140)
                        || Map.Cities.Any(c => Passage.IsHarbor(Map, c) && c.At.DistanceTo(line[i]) < 180), $"{name}: 항구가 아닌 곳에서 배를 탄다 {line[i].X:0}, {line[i].Z:0}");
                }
            }
        }

        [Test]
        public void 길목이_막히면_멀리_돌아가거나_갈_수_없다()
        {
            void Blocked(string from, string to, string post, double times)
            {
                Route open = Ways.Between(City(from), City(to)), shut = Ways.Between(City(from), City(to), Post(post));
                Assert.IsTrue(open.Posts.Contains(Post(post)), $"{from}에서 {to}로는 {post}을 지난다");
                Assert.IsTrue(shut == null || !shut.Posts.Contains(Post(post)) && shut.Length > open.Length * times, $"{post}: {open.Length:0} → {shut?.Length:0}");
            }
            Blocked("낙양", "장안", "함곡관", 1.3);
            Blocked("한중", "자동", "검각", 1.5);
            Blocked("업", "진양", "호관", 1.1);
            Blocked("진류", "복양", "연진", 1.3);
            Blocked("남해", "계양", "양산관", 1.5);
        }

        [Test]
        public void 길은_늘_같다()
        {
            var again = new Passage(Map);
            Assert.AreEqual(Ways.Roads.Count, again.Roads.Count);
            for (int i = 0; i < again.Roads.Count; i++)
            {
                Assert.AreEqual(Ways.Roads[i].From, again.Roads[i].From);
                Assert.AreEqual(Ways.Roads[i].To, again.Roads[i].To);
                Assert.IsTrue(Ways.Roads[i].Route.Length == again.Roads[i].Route.Length && Ways.Roads[i].Route.Line.Count == again.Roads[i].Route.Line.Count);
            }
        }

        [Test]
        public void 큰_강은_배가_싸울_만큼_넓고_전장에서는_좁아진다()
        {
            WorldBand yangtze = Map.Rivers.Single(r => r.Name == "장강"), yellow = Map.Rivers.Single(r => r.Name == "황하");
            yangtze.Gap(Post("적벽").At, out _, out double half);
            // 전장의 칸은 너비가 15.6m다.
            Assert.IsTrue(half * 2 > 10 * 15.6, $"적벽의 강은 너비가 {half * 2:0}m다");
            yellow.Gap(Post("맹진").At, out _, out half);
            Assert.IsTrue(half * 2 > 5 * 15.6, $"맹진의 강은 너비가 {half * 2:0}m다");
            yellow.Gap(City("복양").At, out _, out half);
            Assert.IsTrue(half < 24, "복양에서는 전장의 강과 너비가 같다");
        }
    }
}
