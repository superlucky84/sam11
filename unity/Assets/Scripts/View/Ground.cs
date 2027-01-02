using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sam11.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using static Sam11.View.Landform;
using Terrain = Sam11.Core.Terrain;

namespace Sam11.View
{
    /// <summary>헥스 지도에서 산, 강, 길이 이어진 땅을 만든다 (DC-23).</summary>
    public sealed class Ground
    {
        public const float WaterLevel = -1.0f;
        /// <summary>바닥이 이보다 깊으면 걸어서 건너지 못하고 배로 다닌다. 여울은 이보다 얕다.</summary>
        public const float Deep = -2.2f;
        private const float Cell = .75f;
        private const int Chunk = 64;
        private const float Margin = 130f;
        /// <summary>대륙과 만나는 가장자리에서 아래로 내린 벽의 높이. 대륙은 땅이 거칠어 높이가 꼭 맞지 않는다.</summary>
        public const float Skirt = 32f;

        private readonly HexMap _map;
        /// <summary>전장의 바깥까지 아는 땅. 지도에서 떼어 만든 전장에만 있다 (DC-55).</summary>
        private readonly HexMap _around;
        private readonly int _nx, _nz;
        private readonly Vector2 _origin;
        private readonly float[] _height;
        private readonly Color[] _mask;      // 길, 모래, 산, 숲
        private readonly Vector2[] _extra;   // 성 안 흙
        /// <summary>전장에서 Rim칸 바깥까지의 지형</summary>
        private readonly Terrain[] _tiles;
        private const int Rim = 12;
        private readonly List<(float2 A, float2 B)> _roads = new List<(float2, float2)>();
        /// <summary>산이 움푹 낮아진 골. 산길이 있는 골과 없는 골을 가리지 않는다 (DC-53).</summary>
        private readonly List<(float2 A, float2 B)> _folds = new List<(float2, float2)>();
        private readonly List<float2> _castles = new List<float2>();
        private readonly List<Pass> _passes = new List<Pass>();
        private readonly List<Quay> _quays = new List<Quay>();
        /// <summary>배로 다니는 강이 있는 전장인지. 그러면 모래톱이 아닌 강둑은 가파르다 (규칙서 RL-411).</summary>
        private readonly bool _boats;

        /// <summary>전장의 관문이 선 자리. 성벽은 Along 쪽으로 뻗어 양쪽 비탈을 타고 오른다.</summary>
        public readonly struct Pass
        {
            public readonly float2 At, Along;

            public Pass(Stronghold gate)
            {
                List<float2> cells = gate.Footprint.Select(Flat).ToList();
                At = cells.Aggregate((a, b) => a + b) / cells.Count;
                (float2 a, float2 b) ends = cells.SelectMany(a => cells.Select(b => (a, b))).OrderByDescending(x => math.distance(x.a, x.b)).ThenByDescending(x => x.b.y - x.a.y).First();
                Along = math.normalizesafe(ends.b - ends.a, new float2(0, 1));
                // 칸은 한 줄씩 어긋나 있으므로 성벽은 곧은 남북이나 칸의 결을 따른다.
                if (math.abs(Along.y) > .9f) Along = new float2(0, 1);
            }

            public Vector3 Middle => new Vector3(At.x, .35f, At.y);
            /// <summary>성벽과 직각인 방향</summary>
            public Vector3 Across => new Vector3(Along.y, 0, -Along.x);

            /// <summary>성벽을 따라 잰 거리와 성벽에서 떨어진 거리</summary>
            public float2 Off(float2 p) => new float2(math.abs(math.dot(p - At, Along)), math.abs(math.dot(p - At, new float2(Along.y, -Along.x))));
        }

        /// <summary>전장의 항구가 선 자리. Front는 물 쪽이다 (규칙서 RL-415).</summary>
        public readonly struct Quay
        {
            /// <summary>항구의 가운데에서 강둑까지의 거리</summary>
            private const float Room = 14;

            public readonly float2 At, Front;

            public Quay(Stronghold port, HexMap map)
            {
                List<float2> cells = port.Footprint.Select(Flat).ToList();
                At = cells.Aggregate((a, b) => a + b) / cells.Count;
                List<float2> wet = port.Footprint.SelectMany(c => Hex.Spiral(c, 1)).Distinct().Where(c => map.TryGet(c, out Terrain t) && t == Terrain.River).Select(Flat).ToList();
                Front = math.normalizesafe(wet.Aggregate(float2.zero, (a, b) => a + b) / math.max(1, wet.Count) - At, new float2(0, 1));
                // 강둑이 거의 동서로 뻗었으면 곧게 세운다.
                if (math.abs(Front.y) > .95f) Front = new float2(0, math.sign(Front.y));
            }

            public Vector3 Out => new Vector3(Front.x, 0, Front.y);
            public Vector3 Bank => new Vector3(At.x, 0, At.y) + Out * Room;

            /// <summary>강둑을 따라 잰 거리와 물 쪽으로 잰 거리</summary>
            public float2 Off(float2 p) => new float2(math.abs(math.dot(p - At, new float2(Front.y, -Front.x))), math.dot(p - At, Front));
        }

        /// <summary>전장의 바깥을 지나는 대륙의 강 한 토막. 자리는 장면의 것이다.</summary>
        public readonly struct Stream
        {
            public readonly float2 A, B;
            public readonly float HalfA, HalfB;

            public Stream(float2 a, float2 b, float halfA, float halfB) => (A, B, HalfA, HalfB) = (a, b, halfA, halfB);

            /// <summary>강둑까지의 거리. 물이면 음수다.</summary>
            public float Bank(float2 p)
            {
                float2 ab = B - A;
                float t = math.saturate(math.dot(p - A, ab) / math.max(math.dot(ab, ab), 1e-6f));
                return math.distance(p, A + t * ab) - math.lerp(HalfA, HalfB, t);
            }
        }

        private readonly IReadOnlyList<Stream> _streams;

        /// <summary>그 자리에 전장의 바깥을 지나는 대륙의 강을 파 두었으면 참</summary>
        public bool Passes(Vector2 p) => _streams.Any(s => s.Bank(p) < 16);

        /// <summary>전국 지도에서 떼어 낸 전장이면 참. 둘레의 땅까지 지도와 같다 (규칙서 RL-448).</summary>
        public bool Mapped => _around != null;

        /// <summary>셰이더 전역 값으로만 쓰므로 여기서 붙잡아 둔다.</summary>
        private Texture2D _heights;

        /// <summary>전장의 물. 칸 표시를 여기에도 그린다 (HexPaint).</summary>
        public Material River { get; private set; }

        public Rect Area { get; }

        private GameObject _land;

        /// <summary>아주 멀리서는 자세한 땅 대신 대륙의 거친 땅이 이 자리까지 그린다.</summary>
        public void Show(bool shown)
        {
            if (_land.activeSelf != shown) _land.SetActive(shown);
        }

        /// <param name="streams">전장의 바깥을 지나는 대륙의 강. 산과 지도 바깥을 깎아 강을 이어 준다.</param>
        public Ground(Scenario scenario, IReadOnlyList<Stream> streams = null)
        {
            _map = scenario.Map;
            _around = scenario.Around;
            _streams = streams ?? new Stream[0];
            Vector3 first = Field.Center(Hex.FromOffset(0, 0));
            Vector3 last = Field.Center(Hex.FromOffset(_map.Width - 1, _map.Height - 1));
            _nx = Mathf.CeilToInt((last.x - first.x + 2 * Margin) / Cell / Chunk) * Chunk + 1;
            _nz = Mathf.CeilToInt((first.z - last.z + 2 * Margin) / Cell / Chunk) * Chunk + 1;
            _origin = new Vector2(first.x - Margin, last.z - Margin);
            Area = new Rect(_origin, new Vector2((_nx - 1) * Cell, (_nz - 1) * Cell));

            _tiles = new Terrain[(_map.Width + 2 * Rim) * (_map.Height + 2 * Rim)];
            for (int row = -Rim; row < _map.Height + Rim; row++)
            for (int col = -Rim; col < _map.Width + Rim; col++) _tiles[(row + Rim) * (_map.Width + 2 * Rim) + col + Rim] = Look(col, row);
            foreach (City city in scenario.Cities) _castles.Add(Flat(city.Coord));
            foreach (Gate gate in scenario.Gates.Where(g => g.FactionId != null))
                if (gate.IsPort) _quays.Add(new Quay(gate, _map));
                else _passes.Add(new Pass(gate));
            _boats = _quays.Count > 0 || _map.Coords.Any(c => _map[c] == Terrain.Shore);
            LinkRoads(scenario);
            foreach (IReadOnlyList<HexCoord> fold in scenario.Folds)
                for (int i = 1; i < fold.Count; i++) _folds.Add((Flat(fold[i - 1]), Flat(fold[i])));

            _height = new float[_nx * _nz];
            _mask = new Color[_height.Length];
            _extra = new Vector2[_height.Length];
            var rough = new Rough[_height.Length];
            using (var made = new NativeArray<Rough>(rough.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            {
                new RoughJob { Width = _nx, Origin = _origin, Made = made }.Schedule(rough.Length, 256).Complete();
                made.CopyTo(rough);
            }
            Parallel.For(0, _nz, z =>
            {
                for (int x = 0; x < _nx; x++) Shape(x, z, rough[z * _nx + x]);
            });
        }

        /// <summary>한 자리의 자연스러운 흔들림. 계산이 많아 지형과 나누어 Burst로 먼저 만든다.</summary>
        private struct Rough
        {
            public float2 Warp;
            public float Field, Ridge, Crag, Bank, Bed, Road;
        }

        [BurstCompile(CompileSynchronously = true)]
        private struct RoughJob : IJobParallelFor
        {
            public int Width;
            public float2 Origin;
            [WriteOnly] public NativeArray<Rough> Made;

            public void Execute(int k)
            {
                float2 p = Origin + new float2(k % Width, k / Width) * Cell;
                float2 warp = p + 5.5f * new float2(Fbm(p * .035f, 3), Fbm(p * .035f + 31, 3));
                Made[k] = new Rough
                {
                    Warp = warp, Field = .55f * Fbm(p * .030f, 4) + .10f * Fbm(p * .17f, 3) + .15f, Ridge = Ridge(warp * .0135f + 1.7f, 6),
                    Crag = 1.1f * Fbm(p * .12f, 4), Bank = .12f * Fbm(p * .08f, 3), Bed = .25f * Fbm(p * .2f, 2), Road = 1.4f * Fbm(p * .07f, 3),
                };
            }
        }

        public float Height(float x, float z)
        {
            float u = Mathf.Clamp((x - _origin.x) / Cell, 0, _nx - 1.001f), v = Mathf.Clamp((z - _origin.y) / Cell, 0, _nz - 1.001f);
            int i = (int)u, j = (int)v;
            float a = u - i, b = v - j;
            int k = j * _nx + i;
            return Mathf.Lerp(Mathf.Lerp(_height[k], _height[k + 1], a), Mathf.Lerp(_height[k + _nx], _height[k + _nx + 1], a), b);
        }

        public Color Mask(float x, float z)
        {
            int i = Mathf.Clamp(Mathf.RoundToInt((x - _origin.x) / Cell), 0, _nx - 1);
            int j = Mathf.Clamp(Mathf.RoundToInt((z - _origin.y) / Cell), 0, _nz - 1);
            return _mask[j * _nx + i];
        }

        /// <summary>성이나 관문이 서 있어 나무와 풀이 없는 자리</summary>
        public bool Built(float x, float z, float yard)
        {
            var p = new float2(x, z);
            return _castles.Any(c => math.cmax(math.abs(p - c)) < yard) || _passes.Any(g => math.all(g.Off(p) < new float2(60, 14)))
                || _quays.Any(q => math.all(math.abs(q.Off(p) - new float2(0, -3)) < new float2(23, 21)));
        }

        /// <summary>산이 움푹 낮아진 골의 바닥. 부대가 지나다 가리지 않게 나무를 비운다.</summary>
        public bool InFold(float x, float z) => _folds.Count > 0 && Near(_folds, new float2(x, z)) < 5.5f;

        public Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>땅 위, 물이면 물 위의 자리</summary>
        public Vector3 Surface(float x, float z) => new Vector3(x, Mathf.Max(Height(x, z), WaterLevel), z);

        /// <summary>화면에서 쏜 선이 땅에 닿는 곳</summary>
        public bool Raycast(Ray ray, out Vector3 hit)
        {
            hit = default;
            float t = 0, step = 1.5f;
            for (int i = 0; i < 700; i++, t += step)
            {
                Vector3 p = ray.GetPoint(t);
                if (p.y > Mathf.Max(Height(p.x, p.z), WaterLevel)) continue;
                float lo = Mathf.Max(0, t - step), hi = t;
                for (int k = 0; k < 10; k++)
                {
                    float mid = (lo + hi) / 2;
                    p = ray.GetPoint(mid);
                    if (p.y > Mathf.Max(Height(p.x, p.z), WaterLevel)) lo = mid;
                    else hi = mid;
                }
                hit = ray.GetPoint(hi);
                return Area.Contains(new Vector2(hit.x, hit.z));
            }
            return false;
        }

        public void Build(Transform parent, Material ground, Material water)
        {
            _land = new GameObject("전장의 땅");
            _land.transform.SetParent(parent, false);
            for (int cz = 0; cz < (_nz - 1) / Chunk; cz++)
            for (int cx = 0; cx < (_nx - 1) / Chunk; cx++)
            {
                var root = new GameObject($"땅 {cx},{cz}");
                root.transform.SetParent(_land.transform, false);
                var lods = new LOD[3];
                float[] limits = { .42f, .17f, 0f };
                for (int i = 0; i < 3; i++)
                {
                    var part = new GameObject($"LOD{i}");
                    part.transform.SetParent(root.transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = ChunkMesh(cx * Chunk, cz * Chunk, 1 << i);
                    var renderer = part.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = ground;
                    renderer.shadowCastingMode = ShadowCastingMode.TwoSided;
                    lods[i] = new LOD(limits[i], new Renderer[] { renderer });
                }
                LODGroup group = root.AddComponent<LODGroup>();
                group.SetLODs(lods);
                group.RecalculateBounds();
            }

            _heights = new Texture2D(_nx, _nz, TextureFormat.RFloat, false, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _heights.SetPixelData(_height, 0);
            _heights.Apply(false, true);
            Shader.SetGlobalTexture("_Heights", _heights);
            var rect = new Vector4(_origin.x - Cell / 2, _origin.y - Cell / 2, 1 / (_nx * Cell), 1 / (_nz * Cell));
            Shader.SetGlobalVector("_HeightRect", rect);
            Material river = River = new Material(water) { name = "전장의 물" };
            river.SetTexture("_Bed", _heights);
            river.SetVector("_BedRect", rect);

            var plane = new Mesh
            {
                vertices = new[]
                {
                    new Vector3(Area.xMin, WaterLevel, Area.yMin), new Vector3(Area.xMin, WaterLevel, Area.yMax),
                    new Vector3(Area.xMax, WaterLevel, Area.yMax), new Vector3(Area.xMax, WaterLevel, Area.yMin),
                },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            var surface = new GameObject("물");
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = plane;
            var waterRenderer = surface.AddComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = river;
            waterRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private Mesh ChunkMesh(int x0, int z0, int stride)
        {
            int n = Chunk / stride + 1, total = n * n + 4 * n;
            var vertices = new Vector3[total];
            var normals = new Vector3[total];
            var colors = new Color[total];
            var uv = new Vector2[total];
            var triangles = new List<int>((n - 1) * (n - 1) * 6 + 4 * (n - 1) * 6);

            void Put(int at, int i, int j, float drop)
            {
                int x = x0 + i * stride, z = z0 + j * stride, k = z * _nx + x;
                vertices[at] = new Vector3(_origin.x + x * Cell, _height[k] - drop, _origin.y + z * Cell);
                normals[at] = Normal(x, z);
                colors[at] = _mask[k];
                uv[at] = _extra[k];
            }

            void Quad(int a, int b, int c, int d)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(a); triangles.Add(c); triangles.Add(d);
            }

            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                Put(j * n + i, i, j, 0);
                if (i < n - 1 && j < n - 1) Quad(j * n + i, (j + 1) * n + i, (j + 1) * n + i + 1, j * n + i + 1);
            }
            // 이웃과 자세한 정도가 다를 때 틈이 보이지 않게 가장자리를 아래로 내린다.
            for (int side = 0; side < 4; side++)
            for (int t = 0; t < n; t++)
            {
                int i = side == 0 ? t : side == 1 ? n - 1 : side == 2 ? n - 1 - t : 0;
                int j = side == 0 ? 0 : side == 1 ? t : side == 2 ? n - 1 : n - 1 - t;
                int at = n * n + side * n + t;
                bool outer = side == 0 ? z0 == 0 : side == 1 ? x0 + Chunk == _nx - 1 : side == 2 ? z0 + Chunk == _nz - 1 : x0 == 0;
                Put(at, i, j, outer ? Skirt : 1.2f * stride);
                if (t == 0) continue;
                int previous = side == 0 ? i - 1 : side == 1 ? (j - 1) * n + i : side == 2 ? j * n + i + 1 : (j + 1) * n + i;
                Quad(at - 1, previous, j * n + i, at);
            }
            var mesh = new Mesh { vertices = vertices, normals = normals, colors = colors, uv = uv };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private Vector3 Normal(int x, int z)
        {
            float H(int i, int j) => _height[Mathf.Clamp(j, 0, _nz - 1) * _nx + Mathf.Clamp(i, 0, _nx - 1)];
            return new Vector3(H(x - 1, z) - H(x + 1, z), 2 * Cell, H(x, z - 1) - H(x, z + 1)).normalized;
        }

        private static float2 Flat(HexCoord c)
        {
            Vector3 p = Field.Center(c);
            return new float2(p.x, p.z);
        }

        /// <summary>길을 선으로 잇는다. 세 칸이 서로 붙은 곳은 한 변을 빼서 삼각형이 생기지 않게 한다.</summary>
        private void LinkRoads(Scenario scenario)
        {
            HexMap land = _around ?? _map;
            bool IsRoad(HexCoord c) => land.TryGet(c, out Terrain t) && (t == Terrain.Road || t == Terrain.Ford);
            var footprint = new Dictionary<HexCoord, HexCoord>();
            foreach (Stronghold place in scenario.Strongholds)
            foreach (HexCoord c in place.Footprint) footprint[c] = place.Coord;
            foreach (HexCoord c in land.Coords)
            {
                if (!IsRoad(c)) continue;
                for (int d = 0; d < 6; d++)
                {
                    HexCoord next = Hex.Neighbor(c, d);
                    if (d < 3 && IsRoad(next))
                    {
                        if (d == 1 && (IsRoad(Hex.Neighbor(c, 0)) || IsRoad(Hex.Neighbor(c, 2)))) continue;
                        _roads.Add((Flat(c), Flat(next)));
                    }
                    else if (land[c] == Terrain.Road && footprint.TryGetValue(next, out HexCoord castle)) _roads.Add((Flat(c), Flat(castle)));
                    // 지도 끝에서 끊기지 않게 밖으로 잇는다.
                    else if (_around == null && !_map.Contains(next) && (d == 0 || d == 3) && _map[c] == Terrain.Road)
                        _roads.Add((Flat(c), Flat(c) + (Flat(next) - Flat(c)) * 12));
                }
            }
        }

        private Terrain TileAt(int col, int row) =>
            _tiles[(math.clamp(row, -Rim, _map.Height + Rim - 1) + Rim) * (_map.Width + 2 * Rim) + math.clamp(col, -Rim, _map.Width + Rim - 1) + Rim];

        /// <summary>그 칸의 지형. 바깥을 모르는 전장이면 가장자리의 강과 산을 이어 주고, 숲은 줄무늬로 늘어나지 않게 드문드문 흩는다.</summary>
        private Terrain Look(int col, int row)
        {
            if (_around != null) return _around[Hex.FromOffset(col, row)];
            int x = math.clamp(col, 0, _map.Width - 1), y = math.clamp(row, 0, _map.Height - 1);
            Terrain edge = _map[Hex.FromOffset(x, y)];
            if (x == col && y == row || edge == Terrain.River || edge == Terrain.Mountain || edge == Terrain.Ford) return edge;
            return math.hash(new int2(col, row)) % 7 == 0 ? Terrain.Forest : Terrain.Plain;
        }

        private static float Near(List<(float2 A, float2 B)> lines, float2 p) => Near(lines, p, out _);

        /// <summary>가장 가까운 토막까지의 거리와, 그 토막에서 가장 가까운 자리</summary>
        private static float Near(List<(float2 A, float2 B)> lines, float2 p, out float2 at)
        {
            float near = 1e9f;
            at = p;
            foreach ((float2 a, float2 b) in lines)
            {
                float2 ab = b - a;
                float t = math.saturate(math.dot(p - a, ab) / math.dot(ab, ab));
                float far = math.distance(p, a + t * ab);
                if (far >= near) continue;
                near = far;
                at = a + t * ab;
            }
            return near;
        }

        private void Shape(int ix, int iz, Rough made)
        {
            var p = new float2(_origin.x + ix * Cell, _origin.y + iz * Cell);
            float2 warp = made.Warp;
            // 항구의 강둑은 돌로 곧게 쌓는다.
            foreach (Quay quay in _quays) warp = math.lerp(p, warp, Smooth(26, 44, math.cmax(math.abs(quay.Off(p)))));

            // 가까운 칸일수록 크게 쳐서 지형의 비율을 구한다.
            (int col0, int row0) = Hex.ToOffset(Field.At(warp.x, warp.y));
            float open = 1e9f;      // 산이 아닌 칸의 가운데까지 거리
            float near = 0, wide = 0, mountain = 0, massif = 0, river = 0, ford = 0, forest = 0, shore = 0;
            for (int row = row0 - 2; row <= row0 + 2; row++)
            for (int col = col0 - 2; col <= col0 + 2; col++)
            {
                float d2 = math.lengthsq(Flat(Hex.FromOffset(col, row)) - warp);
                float w = math.exp(-d2 / 46f), b = math.exp(-d2 / 420f);
                Terrain t = TileAt(col, row);
                if (t != Terrain.Mountain && (_around != null || col >= 0 && row >= 0 && col < _map.Width && row < _map.Height))
                    open = math.min(open, math.distance(Flat(Hex.FromOffset(col, row)), p));
                near += w;
                wide += b;
                if (t == Terrain.Mountain)
                {
                    mountain += w;
                    massif += b;
                }
                else if (t == Terrain.River) river += w;
                else if (t == Terrain.Ford)
                {
                    river += w;
                    ford += w;
                }
                else if (t == Terrain.Forest) forest += w;
                else if (t == Terrain.Shore) shore += w;
            }
            mountain /= near;
            massif /= wide;
            river /= near;
            ford /= near;
            forest /= near;
            shore = Smooth(.06f, .42f, shore / near);

            float north = _around != null ? 0 : Smooth(0, 90, p.y - Field.HexSize);      // 바깥을 모르면 지도 북쪽은 더 높은 산으로 막는다.
            float height = made.Field, rough = made.Ridge;
            // 부대가 설 수 있는 칸은 산에 둘러싸여 있어도 평평하게 둔다.
            float rise = Smooth(.30f, .95f, mountain) * Smooth(5f, 11.5f, open);
            float deep = Smooth(.35f, 1f, massif);
            // 남쪽에서 내려다보므로, 관문 남쪽의 봉우리는 관문과 싸움터를 가리지 않게 낮춘다.
            foreach (Pass pass in _passes) deep *= 1 - .62f * Smooth(120, 70, pass.Off(p).y) * Smooth(0, 30, pass.At.y - p.y);
            float fold = 1e9f;
            if (_folds.Count > 0 && rise > 0)
            {
                // 골의 남쪽도 낮아야 남쪽에서 내려다볼 때 골에 선 부대가 보인다.
                fold = Near(_folds, p, out float2 floor);
                deep *= 1 - .45f * Smooth(58, 30, fold) * Smooth(0, 12, floor.y - p.y);
            }
            height += rise * (2.2f + 8f * rough) + deep * deep * rise * (8f + (38f + 30f * north) * math.pow(rough, 1.25f));
            height += rise * made.Crag;

            float castle = 1e9f;
            foreach (float2 c in _castles)
            {
                float2 d = math.abs(p - c);
                castle = math.min(castle, math.max(d.x, d.y));
            }
            float yard = Smooth(25f, 18.5f, castle);
            height = math.lerp(height, .35f, Smooth(33f, 20f, castle));

            // 관문 옆의 비탈은 성벽이 타고 오르므로 모양을 정해 둔다. 대륙의 골짜기와 같은 모양이다 (art/post.py).
            foreach (Pass pass in _passes)
            {
                const float size = Outpost.InField / Castle.Grown;
                float2 off = pass.Off(p);
                // 남북으로 뻗은 성벽의 남쪽은 성벽이 끝나는 곳에서 바로 내려가, 바로 뒤에 선 부대를 가리지 않는다.
                float end = p.y < pass.At.y && pass.Along.y > .4f ? Smooth(50, 37, off.x) : Smooth(64, 46, off.x);
                height = math.lerp(height, .35f + 46 * size * Smooth(20 * size, 96 * size, off.x), Smooth(19, 9, off.y) * end);
                // 문 앞뒤는 사람과 말이 다져 흙이 드러난다.
                yard = math.max(yard, .9f * Smooth(21, 9, off.y + 2 * made.Road) * Smooth(15, 7, off.x + 2 * made.Road));
            }

            // 골은 부대 하나가 지날 만큼 평평하고, 산속으로 들어갈수록 높다.
            fold = Smooth(15, 6.5f, fold + 1.6f * made.Road);
            height = math.lerp(height, math.min(height, .6f + .24f * math.clamp(open - 7, 0, 26) + .5f * made.Crag), fold);
            rise *= 1 - .6f * fold;

            float bank = Smooth(.24f, .86f, river + made.Bank), beach = Smooth(.12f, .52f, river), low = .25f;
            if (_boats)
            {
                // 모래톱은 물까지 완만하게 내려가고, 나머지 강둑은 높고 가파르다.
                float cliff = Smooth(.40f, .64f, river + made.Bank);
                bank = math.lerp(cliff, Smooth(.16f, .92f, river + made.Bank * .5f), shore);
                beach = math.max(math.lerp(Smooth(.44f, .60f, river) * .5f, beach, shore), shore);
                low = math.lerp(1.25f, -.15f, shore);
                height = math.lerp(height, math.max(height, low), Smooth(.02f, .22f, river) * (1 - shore));
                height = math.lerp(height, math.min(height, .15f), shore);
                foreach (Quay quay in _quays)
                {
                    float2 off = quay.Off(p);
                    float floor = Smooth(27, 20, off.x) * Smooth(-30, -22, off.y) * Smooth(40, 24, off.y);
                    height = math.lerp(height, .1f, floor);
                    low = math.lerp(low, .1f, floor);
                    yard = math.max(yard, .9f * Smooth(25, 17, off.x + made.Road) * Smooth(-31, -21, off.y + made.Road) * Smooth(30, 20, off.y));
                }
            }
            float bed = math.lerp(-4.4f, -1.45f, Smooth(.35f, .75f, ford / math.max(river, .01f)));
            height = math.lerp(height, math.min(height, low), Smooth(.02f, .30f, river));
            height = math.lerp(height, bed + made.Bed, bank);

            float road = Smooth(4.2f, .8f, Near(_roads, p) + made.Road);
            height -= .10f * road * (1 - bank);

            float outside = Smooth(10, 26, open);
            if (outside > 0 && _streams.Count > 0)
            {
                float far = 1e9f;
                foreach (Stream stream in _streams) far = math.min(far, stream.Bank(p));
                far += 9 * made.Bank + 2 * made.Road;
                height = math.lerp(height, math.min(height, .8f + made.Field), outside * Smooth(46, 9, far));
                height = math.lerp(height, -4.6f + made.Bed, outside * Smooth(7, -7, far));
                beach = math.max(beach, outside * Smooth(16, 2, far));
                rise *= 1 - outside * Smooth(40, 10, far);
                forest *= 1 - outside * Smooth(20, 8, far);
            }

            int k = iz * _nx + ix;
            _height[k] = height;
            _mask[k] = new Color(road, beach, rise, Smooth(.30f, .75f, forest));
            _extra[k] = new Vector2(yard, 0);
        }
    }
}
