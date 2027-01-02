using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View.Tests
{
    /// <summary>화살탑과 쇠사슬의 모습 (규칙서 RL-416~419, DC-51)</summary>
    public sealed class BarrierTests
    {
        private Scenario _scenario;
        private Ground _ground;

        [OneTimeSetUp]
        public void Prepare()
        {
            _scenario = GameData.Load(name => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name)), "battle-yanjin.json").Scenario;
            _ground = new Ground(_scenario);
        }

        [Test]
        public void 쇠사슬은_칸마다_말뚝을_세우고_양_끝을_강둑에_박는다()
        {
            Assert.AreEqual(2, _scenario.Narrows.Count);
            foreach (Narrow narrow in _scenario.Narrows)
            {
                List<Vector3> posts = Barriers.Posts(narrow.Cells, _scenario.Map, _ground);
                Assert.AreEqual(narrow.Cells.Count + 2, posts.Count, narrow.Name);
                foreach (Vector3 end in new[] { posts.First(), posts.Last() }) Assert.Greater(end.y, Ground.WaterLevel + .2f, $"{narrow.Name}의 끝은 뭍이다");
                foreach (Vector3 post in posts.Skip(1).Take(narrow.Cells.Count)) Assert.AreEqual(Ground.WaterLevel, post.y, .01f, $"{narrow.Name}의 가운데는 물 위다");
                for (int i = 1; i < posts.Count; i++)
                {
                    float gap = Vector3.Distance(Vector3.Scale(posts[i - 1], new Vector3(1, 0, 1)), Vector3.Scale(posts[i], new Vector3(1, 0, 1)));
                    Assert.That(gap, Is.InRange(Field.HexWidth * .3f, Field.HexWidth * 1.05f), $"{narrow.Name} {i}번째 사이");
                }
            }
        }

        [Test]
        public void 모래톱에_닿으려면_반드시_물목을_지난다()
        {
            // 물목을 막으면 그 모래톱 앞의 강 칸이 남지 않아야 쇠사슬이 뜻이 있다.
            var narrow = new HashSet<HexCoord>(_scenario.Narrows.SelectMany(n => n.Cells));
            HexCoord[] shores = _scenario.Map.Coords.Where(c => _scenario.Map[c] == Terrain.Shore).ToArray();
            foreach (Narrow one in _scenario.Narrows)
                Assert.IsTrue(one.Cells.Any(c => shores.Any(s => Hex.Distance(s, c) == 1)), $"{one.Name}은 모래톱 앞에 있다");
            HexCoord[] near = shores.Where(s => narrow.Any(n => Hex.Distance(n, s) == 1)).ToArray();
            foreach (HexCoord shore in near)
            foreach (HexCoord water in Hex.Directions.Select(d => shore + d).Where(c => _scenario.Map.TryGet(c, out Terrain t) && t == Terrain.River))
                Assert.IsTrue(narrow.Contains(water), $"모래톱 {Hex.ToOffset(shore)} 앞의 {Hex.ToOffset(water)}");
        }

        [Test]
        public void 시설의_모델은_칸을_넘지_않는다([Values("work_tower", "work_work", "work_pile")] string model)
        {
            Bounds bounds = Mesh(model).bounds;
            Assert.Less(Mathf.Max(bounds.size.x, bounds.size.z), Field.HexWidth);
            Assert.Less(Mathf.Abs(bounds.center.x) + Mathf.Abs(bounds.center.z), 2);
        }

        [Test]
        public void 통나무와_사슬은_이웃한_말뚝까지_닿는다([Values("work_boom", "work_chain")] string model)
        {
            Bounds bounds = Mesh(model).bounds;
            Assert.AreEqual(0, bounds.min.z, 1);
            Assert.AreEqual(Field.HexWidth, bounds.max.z, 1);
            Assert.Less(bounds.size.x, 4);
        }

        private static Mesh Mesh(string model) => Resources.Load<GameObject>("Models/" + model).GetComponentInChildren<MeshFilter>().sharedMesh;
    }
}
