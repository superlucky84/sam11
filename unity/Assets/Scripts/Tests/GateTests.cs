using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using UnityEngine;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View.Tests
{
    /// <summary>관문을 두고 싸우는 전장 (규칙서 RL-118, RL-407, DC-48)</summary>
    public sealed class GateTests
    {
        private static string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));

        private WorldMap _map;
        private Scenario _scenario;
        private Ground _ground;

        [OneTimeSetUp]
        public void Prepare()
        {
            _map = WorldMap.Read(Read("world-196.json"));
            _scenario = GameData.Load(Read, "battle-hulao.json").Scenario;
            _ground = new Ground(_scenario);
        }

        [Test]
        public void 고를_수_있는_전장은_지도에_있고_양쪽_세력이_나온다()
        {
            foreach (BattleSite site in Battles.All)
            {
                Scenario scenario = GameData.Load(Read, site.File).Scenario;
                Assert.AreEqual(site.PlaceId, scenario.Objective.CastleId, site.Name);
                Assert.IsTrue(scenario.Strongholds.Any(s => s.Id == site.PlaceId), site.Name);
                Assert.IsTrue(_map.Cities.Any(c => c.Id == site.PlaceId) || _map.Posts.Any(p => p.Id == site.PlaceId), site.Name);
                foreach ((string faction, string text) in site.Sides)
                {
                    Assert.IsTrue(scenario.Units.Any(u => u.FactionId == faction), $"{site.Name} {faction}");
                    Assert.IsNotEmpty(text);
                }
            }
        }

        [Test]
        public void 관문의_문_앞뒤는_평평하고_성벽은_양쪽_비탈을_오른다()
        {
            Vector3 pass = new Ground.Pass(_scenario.Gates.Single(g => g.FactionId != null)).Middle;
            for (float dx = -14; dx <= 14; dx += 2)
            for (float dz = -6; dz <= 6; dz += 3)
                Assert.AreEqual(.35f, _ground.Height(pass.x + dx, pass.z + dz), .6f, $"({dx}, {dz})");
            foreach (int side in new[] { -1, 1 })
            {
                float low = _ground.Height(pass.x, pass.z + side * 16), high = _ground.Height(pass.x, pass.z + side * 34);
                Assert.Greater(high - low, 6, side > 0 ? "북쪽" : "남쪽");
            }
        }

        [Test]
        public void 처음_보는_자리에서_관문_둘레의_칸이_산에_가리지_않는다()
        {
            var eye = new GameObject("시험 카메라");
            try
            {
                Camera camera = eye.AddComponent<Camera>();
                camera.fieldOfView = 34;
                camera.aspect = 1.6f;
                CameraRig rig = eye.AddComponent<CameraRig>();
                rig.Home = Field.Center(_scenario.Focus);
                Gate gate = _scenario.Gates.Single(g => g.FactionId != null);
                List<HexCoord> near = _scenario.Map.Coords.Where(c => _scenario.Map[c] != Terrain.Mountain && _scenario.Map[c] != Terrain.City
                    && !gate.Footprint.Contains(c) && gate.Footprint.Min(f => Hex.Distance(f, c)) <= 2).ToList();
                Assert.Greater(near.Count, 8);
                rig.Look(rig.Home, -14, 122, true);
                foreach (HexCoord cell in near)
                {
                    Vector3 from = eye.transform.position, to = _ground.On(Field.Center(cell).x, Field.Center(cell).z) + Vector3.up * .5f;
                    for (float t = .02f; t < .99f; t += .004f)
                    {
                        Vector3 p = Vector3.Lerp(from, to, t);
                        Assert.Greater(p.y, _ground.Height(p.x, p.z) - .3f, $"칸 {Hex.ToOffset(cell)}이(가) 산에 가린다");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(eye);
            }
        }
    }
}
