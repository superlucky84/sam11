using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Sam11.Core;
using UnityEngine;
using Object = UnityEngine.Object;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View.Tests
{
    /// <summary>숨은 산길의 땅과 선, 산길을 알리는 말 (규칙서 RL-424~427, DC-53)</summary>
    public sealed class TrailViewTests
    {
        private static string Read(string name) => File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Data", name));

        private GameData _data;
        private FactionView _wei, _lu;
        private Ground _ground;

        [OneTimeSetUp]
        public void Prepare()
        {
            _data = GameData.Load(Read, "battle-hulao.json");
            var battle = new Battle(_data, 5);
            _wei = battle.ViewFor("wei");
            _lu = battle.ViewFor("lu");
            _ground = new Ground(_data.Scenario);
        }

        private float Height(HexCoord cell) => _ground.Height(Field.Center(cell).x, Field.Center(cell).z);

        [Test]
        public void 산이_낮은_골만_보고는_산길인지_알_수_없다()
        {
            List<List<HexCoord>> trails = _wei.Trails.Select(t => t.Cells.ToList()).ToList();
            Assert.AreEqual(0, _lu.Trails.Count);
            foreach (List<HexCoord> trail in trails) Assert.IsTrue(_data.Scenario.Folds.Any(f => f.SequenceEqual(trail)));
            Assert.GreaterOrEqual(_data.Scenario.Folds.Count, trails.Count * 2 + 1, "길이 없는 골이 길보다 많아야 한다");
            Assert.IsTrue(_data.Scenario.Folds.SelectMany(f => f).All(c => _data.Scenario.Map[c] == Terrain.Mountain), "지도에는 모두 산이다");
        }

        [Test]
        public void 골의_바닥은_부대가_걸어_넘을_만큼_낮고_완만하다()
        {
            foreach (IReadOnlyList<HexCoord> fold in _data.Scenario.Folds)
                for (int i = 0; i < fold.Count; i++)
                {
                    Assert.Less(Height(fold[i]), 11, $"{Hex.ToOffset(fold[i])}");
                    if (i == 0) continue;
                    Vector3 a = Field.Center(fold[i - 1]), b = Field.Center(fold[i]);
                    for (float t = 0; t < 1; t += .1f)
                    {
                        Vector3 p = Vector3.Lerp(a, b, t), q = Vector3.Lerp(a, b, t + .1f);
                        Assert.Less(Mathf.Abs(_ground.Height(p.x, p.z) - _ground.Height(q.x, q.z)) / Vector3.Distance(p, q), .8f, $"{Hex.ToOffset(fold[i - 1])}에서 {Hex.ToOffset(fold[i])}");
                    }
                }
        }

        [Test]
        public void 남쪽에서_내려다보면_산길에_선_부대가_산에_가리지_않는다()
        {
            var eye = new GameObject("시험 카메라");
            try
            {
                Camera camera = eye.AddComponent<Camera>();
                camera.fieldOfView = 34;
                camera.aspect = 1.6f;
                CameraRig rig = eye.AddComponent<CameraRig>();
                foreach (HexCoord cell in _wei.Trails.SelectMany(t => t.Cells))
                {
                    Vector3 to = _ground.On(Field.Center(cell).x, Field.Center(cell).z) + Vector3.up * 2;
                    rig.Look(Field.Center(cell), -14, 140, true);
                    Vector3 from = eye.transform.position;
                    for (float t = .02f; t < .99f; t += .004f)
                    {
                        Vector3 p = Vector3.Lerp(from, to, t);
                        Assert.Greater(p.y, _ground.Height(p.x, p.z), $"산길 {Hex.ToOffset(cell)}이(가) 산에 가린다");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(eye);
            }
        }

        [Test]
        public void 아는_산길만_땅_위에_한_번_그린다()
        {
            var root = new GameObject("시험");
            try
            {
                var paths = new TrailPaths(_ground, _data.Scenario.Map, root.transform);
                Trail trail = _wei.Trails[0];
                Assert.IsFalse(paths.Has(trail.Cells[0]));
                paths.Show(trail);
                paths.Show(trail);
                MeshFilter drawn = root.GetComponentsInChildren<MeshFilter>().Single();
                Assert.IsTrue(trail.Cells.All(paths.Has));
                Assert.IsFalse(_wei.Trails[1].Cells.Any(paths.Has));
                foreach (Vector3 p in drawn.sharedMesh.vertices) Assert.AreEqual(_ground.Height(p.x, p.z), p.y, .05f);
                Bounds box = drawn.sharedMesh.bounds;
                foreach (HexCoord cell in trail.Cells) Assert.Less(box.SqrDistance(new Vector3(Field.Center(cell).x, Height(cell), Field.Center(cell).z)), 1);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void 산길을_지나며_잃을_것과_부장이_나간_동안_잃을_것을_말한다()
        {
            KnownUnit lead = _lu.Units.First(u => u.Commander.Id == "lu_bu");
            string toll = Words.Toll(_lu, lead, 3);
            StringAssert.Contains($"{lead.Troops * 6 / 100:N0}명", toll);
            StringAssert.Contains("기력 9를", toll);
            string without = Words.Without(lead, lead.Officers[1]);
            StringAssert.Contains("지력 91→34", without);
            StringAssert.DoesNotContain("무력", without, "부장이 보태지 않던 능력은 줄지 않는다");
            StringAssert.Contains("특기", without);
        }

        [Test]
        public void 지형마다_이름이_있고_관문의_뒤를_치면_두껍지_않다고_말한다()
        {
            foreach (Terrain terrain in Enum.GetValues(typeof(Terrain))) Assert.IsNotEmpty(Words.Of(terrain));
            Assert.AreEqual("산길", Words.Of(Terrain.Trail));
            StringAssert.Contains("두껍지 않음", Words.Of(new SiegeForecast { Behind = true }).First());
            StringAssert.DoesNotContain("두껍지", Words.Of(new SiegeForecast()).First());
            StringAssert.Contains("안쪽은 두껍지 않습니다", string.Join(" ", Words.About(_lu, _lu.Castle("hulao"))));
            Assert.IsNotEmpty(Words.About(_lu, Terrain.Mountain), "모르는 쪽은 산을 누르면 소문을 본다");
            StringAssert.Contains("북쪽 산길", Words.Rumor(_wei));
            StringAssert.DoesNotContain("북쪽 산길", Words.Rumor(_lu));
        }
    }
}
