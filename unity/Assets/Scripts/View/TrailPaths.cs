using System.Collections.Generic;
using System.Linq;
using Sam11.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View
{
    /// <summary>
    /// 아는 산길을 땅 위에 끊어진 선으로 그린다 (규칙서 RL-424, DC-53). 모르는 산길은 여기에 넘어오지 않는다.
    /// </summary>
    public sealed class TrailPaths
    {
        /// <summary>선을 이루는 점 사이의 거리</summary>
        private const float Step = 1.2f;

        private readonly Ground _ground;
        private readonly HexMap _map;
        private readonly Transform _root;
        private readonly Material _ink;
        private readonly HashSet<string> _shown = new HashSet<string>();
        private readonly HashSet<HexCoord> _cells = new HashSet<HexCoord>();

        public TrailPaths(Ground ground, HexMap map, Transform parent)
        {
            _ground = ground;
            _map = map;
            _root = new GameObject("아는 산길").transform;
            _root.SetParent(parent, false);
            _ink = new Material(Art.Load("Road")) { name = "산길" };
            _ink.SetColor("_Tint", new Color(1, .84f, .46f, .95f));
            _ink.SetFloat("_Wide", .34f);
            _ink.SetFloat("_Dash", 5);
            _ink.SetFloat("_Own", 1);
        }

        /// <summary>그 칸이 아는 산길인지</summary>
        public bool Has(HexCoord cell) => _cells.Contains(cell);

        /// <summary>이미 그린 산길이면 아무 일도 하지 않는다.</summary>
        public void Show(Trail trail)
        {
            if (!_shown.Add(trail.Id)) return;
            _cells.UnionWith(trail.Cells);
            var path = new GameObject(trail.Name);
            path.transform.SetParent(_root, false);
            path.AddComponent<MeshFilter>().sharedMesh = Ribbon(Line(trail));
            var renderer = path.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _ink;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>칸의 가운데를 잇고 양 끝을 들판 쪽으로 조금 내민 부드러운 선</summary>
        private List<Vector3> Line(Trail trail)
        {
            List<Vector3> knots = trail.Cells.Select(Field.Center).ToList();
            knots.Insert(0, Out(trail.Cells[0]));
            knots.Add(Out(trail.Cells[trail.Cells.Count - 1]));
            var line = new List<Vector3>();
            for (int i = 1; i < knots.Count; i++)
            {
                Vector3 a = knots[i - 1], b = knots[i], before = knots[Mathf.Max(0, i - 2)], after = knots[Mathf.Min(knots.Count - 1, i + 1)];
                int parts = Mathf.CeilToInt(Vector3.Distance(a, b) / Step);
                for (int k = i == 1 ? 0 : 1; k <= parts; k++)
                {
                    float t = (float)k / parts;
                    Vector3 p = .5f * (2 * a + (b - before) * t + (2 * before - 5 * a + 4 * b - after) * t * t + (3 * a - before - 3 * b + after) * t * t * t);
                    line.Add(_ground.Surface(p.x, p.z));
                }
            }
            return line;
        }

        /// <summary>산길의 끝에서 가장 가까운 들판 쪽으로 반 칸 나간 곳</summary>
        private Vector3 Out(HexCoord end)
        {
            Vector3 at = Field.Center(end);
            List<Vector3> open = Hex.Directions.Select(d => end + d).Where(c => _map.TryGet(c, out Terrain t) && t != Terrain.Mountain).Select(Field.Center).ToList();
            return open.Count == 0 ? at : Vector3.Lerp(at, open.Aggregate((a, b) => a + b) / open.Count, .55f);
        }

        private static Mesh Ribbon(List<Vector3> line)
        {
            var points = new List<Vector3>();
            var sides = new List<Vector3>();
            var along = new List<Vector3>();
            var corners = new List<int>();
            float gone = 0;
            for (int i = 0; i < line.Count; i++)
            {
                Vector3 way = line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)], side = new Vector3(way.z, 0, -way.x).normalized;
                if (i > 0) gone += Vector3.Distance(line[i - 1], line[i]);
                foreach (int s in new[] { -1, 1 })
                {
                    points.Add(line[i]);
                    sides.Add(side * s);
                    along.Add(new Vector3(s, gone, 1));
                }
                if (i == 0) continue;
                int n = points.Count;
                corners.AddRange(new[] { n - 4, n - 2, n - 3, n - 3, n - 2, n - 1 });
            }
            var mesh = new Mesh { name = "산길" };
            mesh.SetVertices(points);
            mesh.SetNormals(sides);
            mesh.SetUVs(0, along);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
