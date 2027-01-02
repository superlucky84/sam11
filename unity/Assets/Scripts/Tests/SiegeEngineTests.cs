using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using Unity.Mathematics;
using UnityEngine;

namespace Sam11.View.Tests
{
    /// <summary>충차와 정란, 그리고 전장의 바깥을 지나는 강 (규칙서 RL-420, RL-421, DC-52)</summary>
    public sealed class SiegeEngineTests
    {
        private static string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));

        private static Bounds Box(string model) => Resources.Load<GameObject>("Models/" + model).GetComponentInChildren<MeshFilter>().sharedMesh.bounds;

        [Test]
        public void 충차는_앞뒤로_길고_정란은_성벽만큼_높다()
        {
            Bounds ram = Box("engine_ram"), log = Box("engine_ram_log"), belfry = Box("engine_belfry");
            Assert.Greater(ram.size.z, ram.size.x);
            Assert.Greater(log.size.z, log.size.x * 3);
            Assert.Greater(belfry.size.y, ram.size.y * 2);
            Assert.Less(Mathf.Max(belfry.size.x, belfry.size.z), Field.HexSize);
        }

        [Test]
        public void 병기의_바퀴는_둥글다([Values("engine_ram_axle", "engine_belfry_axle")] string model)
        {
            Bounds axle = Box(model);
            Assert.AreEqual(axle.size.y, axle.size.z, .05f);
            Assert.Greater(axle.size.x, axle.size.y);
        }

        [Test]
        public void 전장의_산이_바깥을_지나는_강을_덮지_않는다()
        {
            Scenario scenario = GameData.Load(Read, "battle-luoyang.json").Scenario;
            Vector3 a = Field.Center(Hex.FromOffset(0, scenario.Map.Height - 1)), b = Field.Center(Hex.FromOffset(scenario.Map.Width - 1, 0));
            float north = b.z + 70;
            var river = new[] { new Ground.Stream(new float2(a.x - 300, north), new float2(b.x + 300, north), 20, 20) };
            var plain = new Ground(scenario);
            var carved = new Ground(scenario, river);
            for (float x = a.x; x <= b.x; x += 20) Assert.Less(carved.Height(x, north), -2, $"강 {x}");
            foreach (HexCoord cell in scenario.Map.Coords)
            {
                Vector3 at = Field.Center(cell);
                Assert.AreEqual(plain.Height(at.x, at.z), carved.Height(at.x, at.z), .01f, $"전장의 칸 {Hex.ToOffset(cell)}");
            }
        }
    }
}
