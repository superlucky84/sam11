using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Sam11.View
{
    /// <summary>날아가는 화살. 포물선은 셰이더가 시각만 보고 계산한다.</summary>
    public sealed class Arrows : IDisposable
    {
        private const int Most = 512;

        private readonly GraphicsBuffer _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Most * 3, 16);
        private readonly Vector4[] _data = new Vector4[Most * 3];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Material _material = Art.Load("Arrow");
        private readonly Mesh _mesh = Shaft();
        private int _next;
        private float _until;

        public Arrows()
        {
            for (int i = 0; i < Most; i++) _data[i * 3] = new Vector4(0, 0, 0, -1000);
            for (int i = 0; i < Most; i++) _data[i * 3 + 1] = new Vector4(0, 0, 1, 1);
            _buffer.SetData(_data);
            _block.SetBuffer("_Items", _buffer);
            _block.SetInteger("_First", 0);
        }

        /// <summary>멀리서도 보이도록 실제보다 굵고 길다.</summary>
        private static Mesh Shaft()
        {
            const float r = .035f, l = .75f;
            var mesh = new Mesh { name = "화살" };
            mesh.SetVertices(new[]
            {
                new Vector3(-r, 0, -l), new Vector3(r, 0, -l), new Vector3(r, 0, l), new Vector3(-r, 0, l),
                new Vector3(0, -r, -l), new Vector3(0, r, -l), new Vector3(0, r, l), new Vector3(0, -r, l),
            });
            mesh.SetNormals(new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.right, Vector3.right, Vector3.right, Vector3.right,
            });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 }, 0);
            return mesh;
        }

        /// <summary>쏜 자리마다 화살을 하나씩, 맞을 곳 가운데 아무 데나 날린다. 마지막 화살이 닿을 때까지 걸리는 시간을 돌려준다.</summary>
        /// <param name="arch">포물선의 높이. 거리에 견준 비율이다.</param>
        /// <param name="spread">첫 화살과 마지막 화살을 쏘는 때의 차이</param>
        /// <param name="size">화살의 크기</param>
        public float Volley(IReadOnlyList<Vector3> from, IReadOnlyList<Vector3> to, float arch = .22f, float spread = .45f, float size = 1)
        {
            if (from.Count == 0 || to.Count == 0) return 0;
            float flight = .55f + Vector3.Distance(from[0], to[0]) * (.010f + .027f * arch);
            foreach (Vector3 shooter in from)
            {
                Vector3 target = to[Random.Range(0, to.Count)] + new Vector3(Random.Range(-.8f, .8f), 0, Random.Range(-.8f, .8f));
                Vector3 bow = shooter + Vector3.up * 1.4f;
                _data[_next * 3] = new Vector4(bow.x, bow.y, bow.z, Time.timeSinceLevelLoad + Random.Range(0, spread));
                _data[_next * 3 + 1] = new Vector4(target.x, target.y, target.z, flight);
                _data[_next * 3 + 2] = new Vector4(arch, size, 0, 0);
                _next = (_next + 1) % Most;
            }
            _buffer.SetData(_data);
            _until = Time.timeSinceLevelLoad + spread + flight + 3;
            return spread + flight;
        }

        public void Draw()
        {
            if (Time.timeSinceLevelLoad > _until) return;
            var parameters = new RenderParams(_material)
            {
                worldBounds = new Bounds(Vector3.zero, Vector3.one * 2000), matProps = _block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true,
            };
            Graphics.RenderMeshPrimitives(parameters, _mesh, 0, Most);
        }

        public void Dispose() => _buffer.Dispose();
    }
}
