using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View.Tests
{
    /// <summary>항구와 강을 두고 싸우는 전장 (규칙서 RL-411, RL-412, RL-415, DC-50)</summary>
    public sealed class PortTests
    {
        private static string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));

        private Scenario _scenario;
        private Ground _ground;

        [OneTimeSetUp]
        public void Prepare()
        {
            _scenario = GameData.Load(Read, "battle-yanjin.json").Scenario;
            _ground = new Ground(_scenario);
        }

        [Test]
        public void 배가_뜨는_칸은_강뿐이다()
        {
            foreach (BattleSite site in Battles.All)
            {
                Scenario scenario = GameData.Load(Read, site.File).Scenario;
                Ground ground = scenario.Id == _scenario.Id ? _ground : new Ground(scenario);
                foreach (HexCoord cell in scenario.Map.Coords)
                {
                    Vector3 at = Field.Center(cell);
                    Assert.AreEqual(scenario.Map[cell] == Terrain.River, ground.Height(at.x, at.z) < Ground.Deep,
                        $"{site.Name} {Hex.ToOffset(cell)} {Words.Of(scenario.Map[cell])}");
                }
            }
        }

        [Test]
        public void 모래톱은_완만하고_나머지_강둑은_가파르다()
        {
            List<HexCoord> port = _scenario.Gates.Single(g => g.IsPort).Footprint.ToList();
            float Steepest(HexCoord land, HexCoord water)
            {
                Vector3 a = Field.Center(land), b = Field.Center(water);
                float most = 0;
                for (float t = 0; t < 1; t += .05f)
                {
                    Vector3 p = Vector3.Lerp(a, b, t), q = Vector3.Lerp(a, b, t + .05f);
                    most = Mathf.Max(most, (_ground.Height(p.x, p.z) - _ground.Height(q.x, q.z)) / (q - p).magnitude);
                }
                return most;
            }
            var beach = new List<float>();
            var cliff = new List<float>();
            foreach (HexCoord cell in _scenario.Map.Coords.Where(c => _scenario.Map[c] != Terrain.River && port.Min(p => Hex.Distance(p, c)) > 2))
            foreach (HexCoord water in Enumerable.Range(0, 6).Select(d => Hex.Neighbor(cell, d)).Where(c => _scenario.Map.TryGet(c, out Terrain t) && t == Terrain.River))
                (_scenario.Map[cell] == Terrain.Shore ? beach : cliff).Add(Steepest(cell, water));
            Assert.Greater(beach.Count, 3);
            Assert.Greater(cliff.Count, 10);
            Assert.Less(beach.Average() * 1.5f, cliff.Average(), $"모래톱 {beach.Average():0.00}, 강둑 {cliff.Average():0.00}");
        }

        [Test]
        public void 항구의_마당은_평평하고_강둑_바로_앞에_배가_뜬다()
        {
            var quay = new Ground.Quay(_scenario.Gates.Single(g => g.IsPort), _scenario.Map);
            Vector3 front = quay.Out, along = new Vector3(front.z, 0, -front.x);
            for (float side = -14; side <= 14; side += 7)
            {
                for (float back = 6; back <= 30; back += 6)
                {
                    Vector3 p = quay.Bank - front * back + along * side;
                    Assert.AreEqual(.1f, _ground.Height(p.x, p.z), .35f, $"마당 ({side}, {back})");
                }
                Vector3 berth = quay.Bank + front * 8 + along * side;
                Assert.Less(_ground.Height(berth.x, berth.z), Ground.Deep, $"나루 앞 {side}");
            }
        }

        [Test]
        public void 항구마다_매인_배를_뺀_전장용_모델이_있다()
        {
            WorldMap map = WorldMap.Read(Read("world-196.json"));
            foreach (WorldPost port in map.Posts.Where(p => p.Kind == PostKind.Port))
                Assert.NotNull(Resources.Load<GameObject>($"Models/post_{Outpost.Model(map, port)}_field"), port.Name);
        }

        [Test]
        public void 배는_앞뒤로_길고_물에_잠기는_바닥이_얕다([Values("ship", "ship_far")] string model)
        {
            Bounds bounds = Resources.Load<GameObject>("Models/" + model).GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            Assert.Greater(bounds.size.z, bounds.size.x);
            Assert.Greater(bounds.min.y, -.7f);
            Assert.Less(bounds.size.z, Field.HexSize * 2);
        }
    }
}
