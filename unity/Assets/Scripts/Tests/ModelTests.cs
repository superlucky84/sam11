using System.Collections.Generic;
using NUnit.Framework;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Sam11.View.Tests
{
    /// <summary>art/에서 만든 모델이 Unity에서 앞(+z)을 보고 오른쪽이 +x인지, 뼈 번호가 맞는 부위에 붙었는지 본다.</summary>
    public class ModelTests
    {
        private const int RightArm = 3, LeftArm = 5, Weapon = 11, HorseHead = 15, FrontRight = 16, HindLeft = 23, Tail = 26;

        private static Dictionary<int, Vector3> BoneCentres(string model)
        {
            var mesh = Resources.Load<GameObject>("Models/" + model).GetComponentInChildren<MeshFilter>().sharedMesh;
            using Mesh.MeshDataArray array = MeshUtility.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData data = array[0];
            using var points = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            using var codes = new NativeArray<Vector2>(data.vertexCount, Allocator.Temp);
            data.GetVertices(points);
            data.GetUVs(1, codes);
            var sums = new Dictionary<int, (Vector3 Sum, int Count)>();
            for (int i = 0; i < points.Length; i++)
            {
                int bone = Mathf.RoundToInt(codes[i].y);
                sums.TryGetValue(bone, out (Vector3 Sum, int Count) s);
                sums[bone] = (s.Sum + points[i], s.Count + 1);
            }
            var centres = new Dictionary<int, Vector3>();
            foreach (KeyValuePair<int, (Vector3 Sum, int Count)> s in sums) centres[s.Key] = s.Value.Sum / s.Value.Count;
            return centres;
        }

        [Test]
        public void 병사의_오른팔은_오른쪽에_있다(
            [Values("spear", "halberd", "sword", "bow", "cavalry")] string branch, [Values(0, 1, 2)] int lod)
        {
            Dictionary<int, Vector3> bones = BoneCentres($"{branch}_{lod}");
            Assert.Greater(bones[RightArm].x, .1f);
            Assert.Less(bones[LeftArm].x, -.1f);
        }

        [Test]
        public void 긴_무기는_앞으로_뻗는다([Values("spear", "halberd", "cavalry")] string branch)
        {
            Assert.Greater(BoneCentres(branch + "_0")[Weapon].z, .5f);
        }

        [Test]
        public void 말은_앞을_본다([Values(0, 1, 2)] int lod)
        {
            Dictionary<int, Vector3> bones = BoneCentres($"cavalry_{lod}");
            Assert.Greater(bones[HorseHead].z, .8f);
            Assert.Less(bones[Tail].z, -.8f);
            Assert.Greater(bones[FrontRight].z, .3f);
            Assert.Greater(bones[FrontRight].x, .05f);
            Assert.Less(bones[HindLeft].z, -.3f);
            Assert.Less(bones[HindLeft].x, -.05f);
        }
    }
}
