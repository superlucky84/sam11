using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sam11.View
{
    /// <summary>부대가 빠진 상태를 움직이는 입체 표식으로 보여 준다 (DC-41). 상태 하나에 도형 하나와 움직임 하나를 둔다.</summary>
    public sealed class Marks : IDisposable
    {
        public const string Confused = "혼란", Bound = "묶임", Opened = "틈", Focused = "집중";

        private const int Most = 1024;

        private sealed class Kind
        {
            public Mesh Mesh;
            /// <summary>(부대가 선 땅, 표식의 배율, 시각)으로 이번 순간의 도형들을 놓는다.</summary>
            public Action<Kind, Vector3, float, float> Place;
            public int Count;
            public readonly Vector4[] Data = new Vector4[Most * 2];
            public readonly GraphicsBuffer Buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Most * 2, 16);
            public readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

            public void Add(Vector3 at, float yaw, float size, float roll = 0)
            {
                if (Count == Most) return;
                Data[Count * 2] = new Vector4(at.x, at.y, at.z, yaw);
                Data[Count * 2 + 1] = new Vector4(size, roll, 0, 0);
                Count++;
            }
        }

        private readonly Material _material = Art.Load("Mark");
        private readonly Ground _ground;
        private readonly Dictionary<string, Kind> _kinds = new Dictionary<string, Kind>();

        public Marks(Ground ground)
        {
            _ground = ground;
            Define(Confused, Star(), new Color(1, .74f, .16f), .75f, 0, Spin);
            Define(Bound, Link(), new Color(.72f, .69f, .65f), .16f, .55f, Chain);
            Define(Opened, Pointer(), new Color(.95f, .16f, .10f), .8f, 0, Point);
            Define(Focused, Spark(), new Color(.30f, .66f, 1), 1.3f, 0, Glow);
        }

        private void Define(string state, Mesh mesh, Color tint, float glow, float metal, Action<Kind, Vector3, float, float> place)
        {
            var kind = new Kind { Mesh = mesh, Place = place };
            kind.Block.SetBuffer("_Items", kind.Buffer);
            kind.Block.SetInteger("_First", 0);
            kind.Block.SetVector("_Tint", tint.linear);
            kind.Block.SetFloat("_Glow", glow);
            kind.Block.SetFloat("_Metal", metal);
            _kinds[state] = kind;
        }

        // ── 움직임 ────────────────────────────

        /// <summary>별 다섯이 머리 위를 빙글빙글 돈다. 도는 판이 기울어 흔들린다.</summary>
        private static void Spin(Kind kind, Vector3 foot, float size, float now)
        {
            const int stars = 5;
            for (int i = 0; i < stars; i++)
            {
                float angle = now * 2.6f + i * Mathf.PI * 2 / stars;
                var at = new Vector3(Mathf.Sin(angle) * 3.4f, 4.9f + .55f * Mathf.Sin(angle + now * .9f), Mathf.Cos(angle) * 3.4f);
                kind.Add(foot + at * size, angle + now * 2.2f, .85f * size);
            }
        }

        /// <summary>쇠사슬이 발밑을 두르고 조였다 풀었다 한다.</summary>
        private void Chain(Kind kind, Vector3 foot, float size, float now)
        {
            const int links = 28;
            float radius = 6.1f + .18f * Mathf.Sin(now * 2.4f);
            for (int i = 0; i < links; i++)
            {
                float angle = i * Mathf.PI * 2 / links + now * .12f;
                Vector3 at = _ground.On(foot.x + Mathf.Sin(angle) * radius, foot.z + Mathf.Cos(angle) * radius);
                if (at.y < Ground.WaterLevel) at.y = foot.y;      // 배를 탄 부대는 갑판 높이에 두른다.
                kind.Add(at + Vector3.up * .75f, angle + Mathf.PI / 2, .95f * Mathf.Min(size, 1.4f), i % 2 * Mathf.PI / 2);
            }
        }

        /// <summary>붉은 화살표가 부대를 콕콕 찌른다.</summary>
        private static void Point(Kind kind, Vector3 foot, float size, float now) =>
            kind.Add(foot + Vector3.up * (3.2f + .9f * Mathf.Abs(Mathf.Sin(now * 3.4f))) * size, now * 1.5f, 1.15f * size);

        /// <summary>푸른 빛이 부대 둘레에서 피어오르며 작아진다.</summary>
        private static void Glow(Kind kind, Vector3 foot, float size, float now)
        {
            const int sparks = 18;
            for (int i = 0; i < sparks; i++)
            {
                float rise = Mathf.Repeat(now * .45f + i * .618f, 1), angle = i * Mathf.PI * 2 / sparks + now * .5f;
                var at = new Vector3(Mathf.Sin(angle) * 5.2f, .4f + rise * 4.6f * size, Mathf.Cos(angle) * 5.2f);
                kind.Add(foot + at, now + i, .42f * size * Mathf.Sin(Mathf.PI * Mathf.Sqrt(rise)));
            }
        }

        // ── 그리기 ────────────────────────────

        public void Add(string state, Vector3 foot, Vector3 eye)
        {
            if (!_kinds.TryGetValue(state, out Kind kind)) return;
            kind.Place(kind, foot, SizeAt(foot, eye), Time.timeSinceLevelLoad);
        }

        /// <summary>멀리서도 알아보게 키운다.</summary>
        private static float SizeAt(Vector3 foot, Vector3 eye) => Mathf.Clamp(Vector3.Distance(foot, eye) / 95, 1, 2.2f);

        /// <summary>이름표가 표식을 가리지 않는 높이</summary>
        public static float Clear(IReadOnlyCollection<string> states, Vector3 foot, Vector3 eye)
        {
            float size = SizeAt(foot, eye);
            return Mathf.Max(7.2f, states.Contains(Confused) ? 6.6f * size : states.Contains(Opened) ? 7.1f * size : 0);
        }

        public void Draw()
        {
            foreach (Kind kind in _kinds.Values)
            {
                if (kind.Count == 0) continue;
                kind.Buffer.SetData(kind.Data, 0, 0, kind.Count * 2);
                var parameters = new RenderParams(_material)
                {
                    worldBounds = new Bounds(Vector3.zero, Vector3.one * 2000), matProps = kind.Block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false,
                };
                Graphics.RenderMeshPrimitives(parameters, kind.Mesh, 0, kind.Count);
                kind.Count = 0;
            }
        }

        public void Dispose()
        {
            foreach (Kind kind in _kinds.Values) kind.Buffer.Dispose();
        }

        // ── 도형 ─────────────────────────────

        /// <summary>가운데가 도톰한 별</summary>
        private static Mesh Star()
        {
            var corners = new List<Vector3>();
            Vector3 Tip(int i) => Quaternion.Euler(0, 0, i * 36) * Vector3.up * (i % 2 == 0 ? 1 : .44f);
            for (int i = 0; i < 10; i++)
            {
                corners.AddRange(new[] { Vector3.forward * .3f, Tip(i), Tip(i + 1) });
                corners.AddRange(new[] { Vector3.back * .3f, Tip(i + 1), Tip(i) });
            }
            return Solid("별", corners);
        }

        /// <summary>앞뒤로 긴 쇠사슬 고리</summary>
        private static Mesh Link()
        {
            const int around = 14, thick = 6;
            var corners = new List<Vector3>();
            Vector3 At(int i, int j)
            {
                float a = i * Mathf.PI * 2 / around, b = j * Mathf.PI * 2 / thick, r = .40f + .13f * Mathf.Cos(b);
                return new Vector3(Mathf.Sin(a) * r, Mathf.Sin(b) * .13f, Mathf.Cos(a) * r + Mathf.Sign(Mathf.Cos(a)) * .28f);
            }
            for (int i = 0; i < around; i++)
                for (int j = 0; j < thick; j++)
                    corners.AddRange(new[] { At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j), At(i + 1, j + 1), At(i, j + 1) });
            return Solid("쇠사슬", corners);
        }

        /// <summary>아래를 가리키는 화살표. 끝이 원점이다.</summary>
        private static Mesh Pointer()
        {
            var corners = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Quaternion.Euler(0, i * 90 + 45, 0) * Vector3.forward, b = Quaternion.Euler(0, i * 90 + 135, 0) * Vector3.forward;
                Vector3 wide = Vector3.up * 1.25f, top = Vector3.up * 2.5f;
                corners.AddRange(new[] { Vector3.zero, wide + b * .95f, wide + a * .95f });
                corners.AddRange(new[] { wide, wide + a * .95f, wide + b * .95f });
                corners.AddRange(new[] { wide + a * .42f, wide + b * .42f, top + b * .42f, wide + a * .42f, top + b * .42f, top + a * .42f });
                corners.AddRange(new[] { top, top + a * .42f, top + b * .42f });
            }
            return Solid("화살표", corners);
        }

        private static Mesh Spark()
        {
            var corners = new List<Vector3>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = Quaternion.Euler(0, i * 90, 0) * Vector3.forward * .42f, b = Quaternion.Euler(0, i * 90 + 90, 0) * Vector3.forward * .42f;
                corners.AddRange(new[] { Vector3.up, a, b, Vector3.down, b, a });
            }
            return Solid("빛", corners);
        }

        /// <summary>세 점씩 한 면인 도형. 면마다 각진 빛을 받고, 바깥을 보게 법선을 맞춘다.</summary>
        private static Mesh Solid(string name, List<Vector3> corners)
        {
            var normals = new List<Vector3>();
            var order = new int[corners.Count];
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(corners[i + 1] - corners[i], corners[i + 2] - corners[i]).normalized;
                normals.AddRange(new[] { n, n, n });
                (order[i], order[i + 1], order[i + 2]) = (i, i + 1, i + 2);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetTriangles(order, 0);
            return mesh;
        }
    }
}
