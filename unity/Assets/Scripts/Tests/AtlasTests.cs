using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using UnityEngine;

namespace Sam11.View.Tests
{
    /// <summary>전국 지도의 땅과 시점을 화면 없이 따진다 (RQ-34, DC-42).</summary>
    public class AtlasTests
    {
        private WorldMap _map;
        private Domain _domain;
        private Passage _ways;
        private Ground _field;
        private Continent _land;
        private GameObject _eye;
        private Camera _camera;
        private CameraRig _rig;

        [OneTimeSetUp]
        public void Prepare()
        {
            string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));
            Scenario scenario = GameData.Load(Read, "battle-puyang.json").Scenario;
            City goal = scenario.Cities[0];
            Stopwatch clock = Stopwatch.StartNew();
            _map = WorldMap.Read(Read("world-196.json"));
            _field = new Ground(scenario);
            long field = clock.ElapsedMilliseconds;
            _ways = new Passage(_map);
            long ways = clock.ElapsedMilliseconds;
            _land = new Continent(_map, _ways, _field, _map.Place(goal.Id), _map.Place(goal.Id).At, Field.Center(goal.Coord));
            long land = clock.ElapsedMilliseconds;
            _domain = new Domain(_map);
            TestContext.WriteLine($"만드는 시간: 전장 {field}ms, 길 {ways - field}ms, 대륙 {land - ways}ms, 지배 구역 {clock.ElapsedMilliseconds - land}ms");

            _eye = new GameObject("시험 카메라");
            _camera = _eye.AddComponent<Camera>();
            _camera.fieldOfView = 34;
            _camera.aspect = 1.6f;
            _rig = _eye.AddComponent<CameraRig>();
            _rig.Ground = _land;
            _rig.World = _land.Area;
            _rig.Whole = Atlas.Middle(_map, _land);
            _rig.Home = Field.Center(Hex.FromOffset(10, 8));
            Vector3 a = Field.Center(Hex.FromOffset(0, scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(scenario.Map.Width - 1, 0));
            _rig.Limit = Rect.MinMaxRect(a.x, a.z, b.x, b.z);
        }

        [OneTimeTearDown]
        public void Clean() => Object.DestroyImmediate(_eye);

        [SetUp]
        public void Home() => _rig.Look(_rig.Home, -14, 122, true);

        private void Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += 1 / 60f) _rig.Step(1 / 60f);
        }

        private void FlyOut()
        {
            _rig.Fly(_rig.Whole, 0, CameraRig.Farthest);
            Wait(5);
        }

        [Test]
        public void 전국에서_전장으로_돌아오면_처음_자리다()
        {
            Vector3 eye = _eye.transform.position;
            FlyOut();
            Assert.Greater(_rig.Distance, CameraRig.Farthest * .98f);
            _rig.Fly(_rig.Home, -14, 122);
            Wait(5);
            Assert.Less(Vector3.Distance(eye, _eye.transform.position), 1);
        }

        [Test]
        public void 끝까지_축소하면_도시가_모두_목록_옆에_보인다([Values(1.6f, 16 / 9f)] float aspect)
        {
            _camera.aspect = aspect;
            FlyOut();
            foreach (WorldCity city in _map.Cities)
            {
                Vector3 v = _camera.WorldToViewportPoint(_land.Place(city.At));
                Assert.IsTrue(v.x > .15f && v.x < .97f && v.y > .045f && v.y < .93f, $"{city.Name} ({v.x:0.00}, {v.y:0.00})");
            }
            _camera.aspect = 1.6f;
        }

        [Test]
        public void 지도에서_도시를_누르면_그_도시의_땅이다()
        {
            FlyOut();
            foreach (WorldCity city in _map.Cities)
            {
                Ray ray = _camera.ScreenPointToRay(_camera.WorldToScreenPoint(_land.Place(city.At)));
                Assert.IsTrue(_land.Raycast(ray, out Vector3 hit), city.Name);
                Assert.AreEqual(city, _domain.At(_land.ToMap(hit)), city.Name);
            }
        }

        [Test]
        public void 전장_밖에서는_가까이_가지_못한다()
        {
            WorldCity chengdu = _map.Cities.Single(c => c.Name == "성도");
            FlyOut();
            Vector2 at = _camera.WorldToScreenPoint(_land.Place(chengdu.At));
            for (int i = 0; i < 60; i++)
            {
                _rig.Zoom(.2f, at);
                Wait(.1f);
            }
            Assert.That(_rig.Distance, Is.InRange(CameraRig.Outside * .98f, CameraRig.Outside * 1.05f));
            Assert.IsTrue(_rig.Away, "전장이 아닌 곳은 가까이 봐도 전국 지도다");
            Assert.AreEqual(chengdu, _domain.At(_land.ToMap(_eye.transform.position + _eye.transform.forward * _rig.Distance)));
        }

        [Test]
        public void 전장과_대륙_사이의_틈은_벽으로_가려진다()
        {
            Rect f = _field.Area;
            float worst = 0;
            for (float t = 0; t <= 1; t += .004f)
            foreach ((Vector2 edge, Vector2 away) in new[]
            {
                (new Vector2(Mathf.Lerp(f.xMin, f.xMax, t), f.yMin), Vector2.down), (new Vector2(Mathf.Lerp(f.xMin, f.xMax, t), f.yMax), Vector2.up),
                (new Vector2(f.xMin, Mathf.Lerp(f.yMin, f.yMax, t)), Vector2.left), (new Vector2(f.xMax, Mathf.Lerp(f.yMin, f.yMax, t)), Vector2.right),
            })
            {
                Vector2 inside = edge - away * .05f, outside = edge + away * .05f;
                worst = Mathf.Max(worst, _land.Height(inside.x, inside.y) - _land.Height(outside.x, outside.y));
            }
            TestContext.WriteLine($"이음새에서 대륙이 가장 많이 꺼진 깊이 {worst:0.00}m");
            Assert.Less(worst, View.Ground.Skirt);
        }

        [Test]
        public void 도시는_물에_잠기지_않고_바다는_물이다()
        {
            foreach (WorldCity city in _map.Cities)
            {
                Vector3 at = _land.Place(city.At);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = at + Quaternion.Euler(0, i * 45, 0) * Vector3.forward * 22;
                    Assert.Greater(_land.Height(p.x, p.z), View.Ground.WaterLevel, city.Name);
                }
            }
            Assert.Less(_land.Place(_map.Project(123, 34)).y, View.Ground.WaterLevel);
        }

        [Test]
        public void 성터는_평평해서_성이_묻히거나_뜨지_않는다()
        {
            var bad = new List<string>();
            foreach (WorldCity city in _map.Cities.Where(c => c.Id != "puyang"))
            {
                Vector3 at = _land.Place(city.At);
                float over = 0, under = 0, half = Castle.Radius * Castle.Grown;
                for (float x = -half; x <= half; x += 6)
                for (float z = -half; z <= half; z += 6)
                {
                    if (x * x + z * z > half * half) continue;
                    float off = _land.Height(at.x + x, at.z + z) - at.y;
                    over = Mathf.Max(over, off);
                    under = Mathf.Max(under, -off);
                }
                // 성 안의 바닥은 땅에서 반 미터쯤 떠 있고, 성벽은 땅속으로 4m 넘게 내려간다. 강둑에서는 땅이 조금 낮다.
                if (over > .45f || under > 2) bad.Add($"{city.Name} 위로 {over:0.0}m, 아래로 {under:0.0}m");
            }
            Assert.IsEmpty(bad, string.Join(", ", bad));
        }

        [Test]
        public void 도시마다_성이_서고_성_밖은_땅을_따라간다()
        {
            var root = new GameObject("성 시험");
            try
            {
                var art = new Art();
                foreach (WorldCity city in _map.Cities)
                {
                    Assert.IsNotNull(Resources.Load<GameObject>("Models/city_" + city.Castle), city.Name);
                    Assert.IsNotNull(Resources.Load<GameObject>($"Models/city_{city.Castle}_far"), city.Name);
                    if (city.Id == "puyang") continue;
                    _ = new Castle(_map, city, _land, art, root.transform, null);
                    Transform around = root.transform.Find(city.Name).Find("성 밖");
                    Mesh mesh = around.GetComponent<MeshFilter>().sharedMesh;
                    var codes = new List<Vector2>();
                    mesh.GetUVs(1, codes);
                    Vector3[] points = mesh.vertices;
                    var boats = new HashSet<int>();
                    var land = new HashSet<int>();
                    foreach (int i in mesh.triangles)
                    {
                        int patch = Mathf.RoundToInt(codes[i].y);
                        Vector3 p = around.TransformPoint(points[i]);
                        float ground = _land.Height(p.x, p.z);
                        if (patch >= 600) boats.Add(patch);
                        if (patch >= 500) continue;
                        land.Add(patch);
                        Assert.Greater(ground, View.Ground.WaterLevel, $"{city.Name}: 물에 걸친 것이 있다");
                        // 바위(재질 19)는 절반을 묻고, 나머지는 기둥과 벽의 밑동만 묻는다. 가장 높은 것은 봉수대다.
                        Assert.That(p.y - ground, Is.InRange(Mathf.RoundToInt(codes[i].x) == 19 ? -11f : -5f, 25f), $"{city.Name} 재질 {codes[i].x}");
                    }
                    Assert.Greater(land.Count, 20, $"{city.Name}: 성 밖이 비었다");
                    string outskirts = Castle.Outskirts(_map, city);
                    if (outskirts == "river") Assert.Greater(boats.Count, 2, $"{city.Name}: 배가 없다");
                    else Assert.IsEmpty(boats, $"{city.Name}: 강이 없는데 배가 있다");
                    if (outskirts == "delta") Assert.Greater(mesh.bounds.max.x, 30, $"{city.Name}: 정문 앞이 비었다");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void 관문은_산이나_강_사이에_끼어_있고_항구는_물을_본다()
        {
            var bad = new List<string>();
            foreach (WorldPost post in _map.Posts)
            {
                Assert.NotNull(Resources.Load<GameObject>("Models/post_" + Outpost.Model(_map, post)), post.Name);
                Assert.NotNull(Resources.Load<GameObject>("Models/post_" + Outpost.Model(_map, post) + "_far"), post.Name);
                float floor = _land.Place(post.At).y;
                if (floor < Ground.WaterLevel + .5f) bad.Add($"{post.Name}: 터가 물에 잠겼다 ({floor:0.0}m)");
                if (post.Kind == PostKind.Port)
                {
                    if (!Ahead(post, 0, 20, 110).Any(y => y < Ground.WaterLevel)) bad.Add($"{post.Name}: 앞에 물이 없다");
                    continue;
                }
                foreach (int side in new[] { -90, 90 })
                {
                    float[] ground = Ahead(post, side, 30, 260).ToArray();
                    if (ground.Max() < floor + 25 && ground.Min() > Ground.WaterLevel) bad.Add($"{post.Name}: {(side < 0 ? "왼쪽" : "오른쪽")}이 트여 있다 (가장 높은 곳 {ground.Max() - floor:0}m)");
                }
                // 지나는 쪽은 트여 있어야 한다.
                foreach (int way in new[] { 0, 180 })
                {
                    float top = Ahead(post, way, 10, 90).Max() - floor;
                    if (top > 30) bad.Add($"{post.Name}: 지나는 길이 막혔다 ({top:0}m)");
                }
            }
            CollectionAssert.IsEmpty(bad, string.Join("\n", bad));

            IEnumerable<float> Ahead(WorldPost post, double turn, int from, int to)
            {
                double toward = (post.Turn + turn) * Mathf.Deg2Rad;
                for (int d = from; d <= to; d += 5)
                    yield return _land.Place(new WorldPoint(post.At.X + System.Math.Sin(toward) * d, post.At.Z + System.Math.Cos(toward) * d)).y;
            }
        }

        [Test]
        public void 시설을_짓는_땅은_그려진_땅에서도_뭍이고_너무_가파르지_않다()
        {
            var wet = new List<string>();
            var steep = new List<(string Name, float Rise)>();
            // 싸우는 동안 복양은 전장의 자세한 땅 위에 선다. 시설을 지을 때는 싸움이 없는 땅이므로 그 땅으로 본다.
            var peace = new Continent(_map, _ways, null, null, new WorldPoint(0, 0), Vector3.zero);
            foreach (WorldCity city in _map.Cities)
                foreach (Plot plot in new CityLand(_map, city).Plots)
                {
                    Continent land = city.Id == "puyang" ? peace : _land;
                    Vector3 at = land.Place(plot.At);
                    float low = at.y, high = at.y;
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 p = at + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * (float)CityLand.Inner * .9f;
                        low = Mathf.Min(low, land.Height(p.x, p.z));
                        high = Mathf.Max(high, land.Height(p.x, p.z));
                    }
                    if (low < View.Ground.WaterLevel) wet.Add($"{city.Name} {plot.Index}({plot.Land}) {low:0.0}m");
                    steep.Add(($"{city.Name} {plot.Index}({plot.Land})", high - low));
                }
            TestContext.WriteLine("가장 가파른 땅: " + string.Join(", ", steep.OrderByDescending(s => s.Rise).Take(12).Select(s => $"{s.Name} {s.Rise:0.0}m")));
            Assert.IsEmpty(wet, string.Join(", ", wet));
            Assert.Less(steep.Max(s => s.Rise), 24);
        }

        [Test]
        public void 시설의_모델이_모두_있고_땅_위에_선다()
        {
            string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));
            GameData data = GameData.Load(Read, "battle-puyang.json");
            var nation = new Nation(Read, _map, data.Officers, 1);
            foreach (string name in nation.Rules.Facilities.Select(f => f.Id).Concat(new[] { "paddy", "great_paddy", "work", "quay" }))
                Assert.IsNotNull(Resources.Load<GameObject>("Models/site_" + name), name);
            var root = new GameObject("시설 시험");
            try
            {
                var art = new Art();
                foreach (NationCity city in nation.Cities)
                {
                    // 강가마다 나루를 지어, 물가를 찾아 부두를 놓는지도 본다.
                    foreach (Site site in city.Sites.Where(s => s.Facility == null && s.Plot.Land == LandKind.Waterside).Take(1).ToList())
                    {
                        Steward hand = nation.Stewards.First(s => s.Task == null);
                        Assert.IsNull(nation.Build(city.Id, site.Plot.Index, "dock", new[] { hand.Officer.Id }), city.Name);
                        for (int i = 0; i < 20; i++) nation.Pass();
                    }
                    _ = new Estate(city, _land, art, root.transform);
                    Transform estate = root.transform.Find(city.Name + "의 땅");
                    foreach (Site site in city.Sites.Where(s => s.Facility != null))
                    {
                        Vector3 at = _land.Place(site.Plot.At);
                        Transform model = estate.Cast<Transform>().Single(t => t.name == Estate.ModelOf(site) && Vector3.Distance(t.position, at) < .1f);
                        Mesh mesh = model.GetComponent<MeshFilter>().sharedMesh;
                        var codes = new List<Vector2>();
                        mesh.GetUVs(1, codes);
                        Vector3[] points = mesh.vertices;
                        for (int i = 0; i < points.Length; i++)
                        {
                            Vector3 p = model.TransformPoint(points[i]);
                            Assert.That(p.y - _land.Height(p.x, p.z), Is.InRange(-8f, 20f), $"{city.Name} {model.name}");
                            // 이웃한 땅을 침범하지 않는다. 나뭇가지와 깃발은 조금 넘을 수 있다.
                            Assert.Less(Vector2.Distance(new Vector2(p.x, p.z), new Vector2(at.x, at.z)), CityLand.Size + 4, $"{city.Name} {model.name}");
                        }
                        if (site.Facility.Id != "dock") continue;
                        Transform quay = model.Find("quay");
                        Assert.IsNotNull(quay, $"{city.Name}: 부두가 없다");
                        Vector3 water = quay.TransformPoint(new Vector3(4, 0, 0));
                        Assert.Less(_land.Height(water.x, water.z), View.Ground.WaterLevel, $"{city.Name}: 부두가 물을 보지 않는다");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void 시설을_짓는_땅에는_성_밖의_그림이_없다()
        {
            var root = new GameObject("성 밖 시험");
            try
            {
                WorldCity city = _map.Cities.First(c => c.Name == "허창");
                var lots = new CityLand(_map, city);
                _ = new Castle(_map, city, _land, new Art(), root.transform, lots);
                Transform around = root.transform.Find(city.Name).Find("성 밖");
                Mesh mesh = around.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] points = mesh.vertices;
                foreach (int i in mesh.triangles) Assert.IsNull(lots.At(_land.ToMap(around.TransformPoint(points[i]))));
                Assert.Greater(mesh.triangles.Length, 3000, "성 밖이 비었다");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void 도시를_모두_잃은_나라는_지도에서_사라지고_땅은_남은_나라의_것이다()
        {
            WorldMap map = WorldMap.Read(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", "world-196.json")));
            // 주인은 엔진의 점령만 바꾼다. 여기서는 그림만 보므로 바로 바꾼다.
            foreach (object place in map.Cities.Where(c => c.FactionId == "lu").Cast<object>().Concat(map.Posts.Where(p => p.FactionId == "lu")).ToList())
                place.GetType().GetProperty("FactionId").SetValue(place, "wei");
            WorldFaction lost = map.Factions.First(f => f.Id == "lu");
            Assert.AreEqual(0, map.Cities.Count(c => c.FactionId == "lu"));
            var domain = new Domain(map);
            var realm = new Realm(map, domain, _land);
            Assert.AreEqual(0, realm.Share(lost));
            Assert.That(map.Factions.Sum(realm.Share), Is.EqualTo(1).Within(.01));
            Dictionary<WorldFaction, (Vector3 At, float Lift)> spots = Atlas.NameSpots(map, _land, realm);
            Assert.IsFalse(spots.ContainsKey(lost));
            Assert.AreEqual(map.Factions.Count - 1, spots.Count);
        }

        [Test]
        public void 나라_이름은_그_나라_땅에_놓이고_겹치지_않는다()
        {
            var realm = new Realm(_map, _domain, _land);
            Assert.That(_map.Factions.Sum(realm.Share), Is.EqualTo(1).Within(.01));
            FlyOut();
            // 1440×900 화면에서 글자가 차지하는 곳을 어림한다.
            Rect Around(Vector3 at, float lift, Vector2 room)
            {
                Vector3 v = _camera.WorldToViewportPoint(at);
                return new Rect(new Vector2(v.x * 1440, (1 - v.y) * 900 - lift) - room / 2, room);
            }
            var places = new List<(string Name, Rect At)>();
            Dictionary<WorldFaction, (Vector3 At, float Lift)> spots = Atlas.NameSpots(_map, _land, realm);
            foreach (WorldFaction faction in _map.Factions)
            {
                (Vector3 at, float lift) = spots[faction];
                Assert.AreEqual(faction.Id, _domain.At(_land.ToMap(at))?.FactionId, faction.Name);
                places.Add(("나라 " + faction.Name, Around(at, lift, Atlas.NameRoom(_map, faction))));
            }
            foreach (WorldCity city in _map.Cities) places.Add((city.Name, Around(_land.Place(city.At), Atlas.CityLift, Atlas.NameRoom(city))));
            var bad = new List<string>();
            for (int i = 0; i < places.Count; i++)
            for (int j = i + 1; j < places.Count; j++)
                if (places[i].At.Overlaps(places[j].At)) bad.Add($"{places[i].Name} - {places[j].Name}");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
