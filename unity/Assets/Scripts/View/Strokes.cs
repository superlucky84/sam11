using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace Sam11.View
{
    public enum Paint { Ink, White, Gold, Red, Dust, Blue }

    /// <summary>
    /// 전법의 궤적을 그리는 붓자국 (DC-57). 한 획은 두 점을 잇는 휜 띠이고, 붓이 지나가듯 나타났다가 마르며 사라진다. 나머지는 셰이더가 시각만 보고 그린다.
    /// </summary>
    public sealed class Strokes : IDisposable
    {
        private const int Most = 256, Steps = 20;

        private readonly GraphicsBuffer _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Most * 3, 16);
        private readonly Vector4[] _data = new Vector4[Most * 3];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Material _material = Art.Load("Stroke");
        private readonly Mesh _mesh = Ribbon();
        /// <summary>전법이 맞으면 누가 어디로 가는지 가리키는 화살표. 시간이 지나도 사라지지 않는다.</summary>
        private const int Arrows = 16;
        private readonly GraphicsBuffer _guides = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Arrows * 3, 16);
        private readonly Vector4[] _guide = new Vector4[Arrows * 3];
        private readonly MaterialPropertyBlock _guideBlock = new MaterialPropertyBlock();
        private int _pointing;
        private int _next;
        private float _until;
        private bool _dirty;

        public Strokes()
        {
            for (int i = 0; i < Most; i++) _data[i * 3] = new Vector4(0, 0, 0, -1000);
            for (int i = 0; i < Most; i++) _data[i * 3 + 1] = new Vector4(0, 0, 1, 1);
            _buffer.SetData(_data);
            _block.SetBuffer("_Items", _buffer);
            _guideBlock.SetBuffer("_Items", _guides);
            _guideBlock.SetFloat("_Guide", 1);
        }

        public void Unguide() => _pointing = 0;

        public void Guide(Vector3 from, Vector3 to, Paint paint)
        {
            if (_pointing == Arrows) return;
            _guide[_pointing * 3] = from;
            _guide[_pointing * 3 + 1] = new Vector4(to.x, to.y, to.z, 1);
            _guide[_pointing * 3 + 2] = new Vector4(1.5f, 2.2f, 4, (int)paint + .5f);
            _pointing++;
            _guides.SetData(_guide);
        }

        /// <summary>x는 좌우(-1~1), z는 획을 따라간 자리(0~1)</summary>
        private static Mesh Ribbon()
        {
            var points = new List<Vector3>();
            var faces = new List<int>();
            for (int i = 0; i <= Steps; i++)
            {
                points.Add(new Vector3(-1, 0, (float)i / Steps));
                points.Add(new Vector3(1, 0, (float)i / Steps));
                if (i < Steps) faces.AddRange(new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 });
            }
            var mesh = new Mesh { name = "붓자국" };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces, 0);
            return mesh;
        }

        /// <param name="bend">옆으로 휘는 거리. 양수면 가는 쪽의 오른쪽이다.</param>
        /// <param name="lift">위로 휘는 거리</param>
        /// <param name="delay">이만큼 뒤에 긋는다.</param>
        public void Draw(Vector3 from, Vector3 to, float width, Paint paint, float bend = 0, float lift = 0, float time = .7f, float delay = 0)
        {
            float start = Time.timeSinceLevelLoad + delay;
            _data[_next * 3] = new Vector4(from.x, from.y, from.z, start);
            _data[_next * 3 + 1] = new Vector4(to.x, to.y, to.z, time);
            _data[_next * 3 + 2] = new Vector4(width, bend, lift, (int)paint + Random.Range(.02f, .98f));
            _next = (_next + 1) % Most;
            _until = Mathf.Max(_until, start + time + .1f);
            _dirty = true;
        }

        /// <summary>한 점에서 사방으로 튄다.</summary>
        /// <param name="ahead">더 많이 튀는 쪽</param>
        public void Burst(Vector3 at, Vector3 ahead, float reach, int count, Paint paint, float delay = 0)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Quaternion.Euler(Random.Range(-38f, 4f), i * 360f / count + Random.Range(-14f, 14f), 0) * Vector3.forward;
                float far = reach * Random.Range(.4f, 1.15f) * (.75f + .45f * Vector3.Dot(way, ahead));
                Draw(at + way * far * .3f, at + way * far, paint == Paint.Dust ? Random.Range(.5f, 1.1f) : Random.Range(.07f, .24f), paint, 0, far * .12f, Random.Range(.35f, .6f), delay);
            }
        }

        public void Render()
        {
            if (_pointing > 0) Graphics.RenderMeshPrimitives(Parameters(_guideBlock), _mesh, 0, _pointing);
            if (Time.timeSinceLevelLoad > _until) return;
            if (_dirty) _buffer.SetData(_data);
            _dirty = false;
            Graphics.RenderMeshPrimitives(Parameters(_block), _mesh, 0, Most);
        }

        private RenderParams Parameters(MaterialPropertyBlock block) => new RenderParams(_material)
        {
            worldBounds = new Bounds(Vector3.zero, Vector3.one * 2000), matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
        };

        public void Dispose()
        {
            _buffer.Dispose();
            _guides.Dispose();
        }
    }
}
