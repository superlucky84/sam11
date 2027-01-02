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

namespace Sam11.View
{
    /// <summary>
    /// 전장을 둘러싼 중국 전체의 거친 땅 (DC-42). 해안, 강, 산줄기는 자료에서 읽고 높이는 코드가 만든다.
    /// 전장의 자세한 땅을 제자리에 끼우고, 만나는 곳의 높이를 맞춘다.
    /// </summary>
    public sealed class Continent
    {
        private const float Cell = 8, ShoreCell = 32, Seam = 240;
        private const int Chunk = 96;

        /// <summary>강이나 산줄기 하나. 점은 모든 줄기의 것을 이어 놓은 배열에서 Start부터 Count개다.</summary>
        private struct Line
        {
            public int Start, Count;
            public float HalfWidth, Height;
            public float2 Min, Max;
        }

        private readonly Ground _field;
        private readonly Vector2 _shift;       // 장면의 자리 = 지도의 자리 + _shift
        private readonly int _nx, _nz, _sx;
        private readonly float[] _height, _shore;
        private readonly Color[] _mask;        // 길, 모래, 산, 숲
        private readonly Vector2[] _extra;     // 마른 땅, 눈(+)이나 우거진 숲(−)
        private Texture2D _heights;

        public Rect Area { get; }

        /// <param name="anchor">전장의 성이 선 자리. 지도에서 그 도시가 있는 곳과 겹친다.</param>
        public Continent(WorldMap map, Ground field, WorldCity home, Vector3 anchor)
        {
            _field = field;
            _shift = new Vector2(anchor.x - (float)home.At.X, anchor.z - (float)home.At.Z);
            _nx = Mathf.CeilToInt((float)(map.Max.X - map.Min.X) / Cell / Chunk) * Chunk + 1;
            _nz = Mathf.CeilToInt((float)(map.Max.Z - map.Min.Z) / Cell / Chunk) * Chunk + 1;
            Area = new Rect((float)map.Min.X + _shift.x, (float)map.Min.Z + _shift.y, (_nx - 1) * Cell, (_nz - 1) * Cell);
            float2 corner = Flat(map.Min);
            _sx = Mathf.CeilToInt(Area.width / ShoreCell) + 2;
            int sz = Mathf.CeilToInt(Area.height / ShoreCell) + 2;
            float2[][] coasts = map.Coasts.Select(c => c.Select(Flat).ToArray()).ToArray();
            _shore = new float[_sx * sz];
            Parallel.For(0, _shore.Length, i =>
            {
                float2 p = corner + new float2(i % _sx, i / _sx) * ShoreCell;
                float nearest = coasts.Min(c => Outline(p, c));
                _shore[i] = map.IsLand(new WorldPoint(p.x, p.y)) ? nearest : -nearest;
            });

            _height = new float[_nx * _nz];
            _mask = new Color[_height.Length];
            _extra = new Vector2[_height.Length];
            var points = new List<float2>();
            NativeArray<Line> Lines(IEnumerable<WorldBand> bands, System.Func<WorldBand, float> reach) => new NativeArray<Line>(bands.Select(band =>
            {
                float2[] line = band.Points.Select(Flat).ToArray();
                points.AddRange(line);
                return new Line
                {
                    Start = points.Count - line.Length, Count = line.Length, HalfWidth = (float)band.HalfWidth, Height = (float)band.Height,
                    Min = line.Aggregate(math.min) - reach(band), Max = line.Aggregate(math.max) + reach(band),
                };
            }).ToArray(), Allocator.TempJob);
            using NativeArray<Line> rivers = Lines(map.Rivers, _ => 160), ridges = Lines(map.Ridges, r => (float)r.HalfWidth * 2.6f + 60);
            using var all = new NativeArray<float2>(points.ToArray(), Allocator.TempJob);
            using var lakes = new NativeArray<float3>(map.Lakes.Select(l => new float3(Flat(l.At), (float)l.Radius)).ToArray(), Allocator.TempJob);
            using var cities = new NativeArray<float2>(map.Cities.Where(c => c != home).Select(c => Flat(c.At)).ToArray(), Allocator.TempJob);
            using var coast = new NativeArray<float>(_shore, Allocator.TempJob);
            using var height = new NativeArray<float>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var mask = new NativeArray<Color>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var extra = new NativeArray<Vector2>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new ShapeJob
            {
                Width = _nx, ShoreWidth = _sx, Corner = corner, Points = all, Rivers = rivers, Ridges = ridges, Lakes = lakes, Cities = cities, Shore = coast,
                Height = height, Mask = mask, Extra = extra,
            }.Schedule(_height.Length, 256).Complete();
            height.CopyTo(_height);
            mask.CopyTo(_mask);
            extra.CopyTo(_extra);
            Join();
        }

        private static float2 Flat(WorldPoint p) => new float2((float)p.X, (float)p.Z);

        /// <summary>선분까지 거리의 제곱</summary>
        private static float Segment(float2 p, float2 a, float2 b)
        {
            float2 ab = b - a;
            return math.distancesq(p, a + math.saturate(math.dot(p - a, ab) / math.max(math.dot(ab, ab), 1e-6f)) * ab);
        }

        /// <summary>끝이 이어진 테두리까지의 거리</summary>
        private static float Outline(float2 p, float2[] loop)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < loop.Length; i++) nearest = math.min(nearest, Segment(p, loop[i], loop[(i + 1) % loop.Length]));
            return math.sqrt(nearest);
        }

        /// <summary>격자에 적힌 값을 그 자리에 맞게 섞어 읽는다.</summary>
        private static float Sample(float[] grid, int width, float u, float v)
        {
            u = math.clamp(u, 0, width - 1.001f);
            v = math.clamp(v, 0, grid.Length / width - 1.001f);
            int i = (int)u, j = (int)v, k = j * width + i;
            return math.lerp(math.lerp(grid[k], grid[k + 1], u - i), math.lerp(grid[k + width], grid[k + width + 1], u - i), v - j);
        }

        /// <summary>지도의 자리를 장면의 땅 위로 옮긴다.</summary>
        public Vector3 Place(WorldPoint p) => On((float)p.X + _shift.x, (float)p.Z + _shift.y);

        public WorldPoint ToMap(Vector3 scene) => new WorldPoint(scene.x - _shift.x, scene.z - _shift.y);

        public Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>바닷가까지의 거리. 뭍이면 +, 바다면 −</summary>
        public float Shore(WorldPoint p)
        {
            Vector2 at = (new Vector2((float)p.X, (float)p.Z) + _shift - Area.min) / ShoreCell;
            return Sample(_shore, _sx, at.x, at.y);
        }

        public float Height(float x, float z) => _field.Area.Contains(new Vector2(x, z))
            ? _field.Height(x, z)
            : Sample(_height, _nx, (x - Area.xMin) / Cell, (z - Area.yMin) / Cell);

        /// <summary>화면에서 쏜 선이 땅이나 물에 닿는 곳. 높이 떠 있을수록 크게 건너뛴다.</summary>
        public bool Raycast(Ray ray, out Vector3 hit)
        {
            hit = default;
            float Gap(Vector3 p) => p.y - Mathf.Max(Height(p.x, p.z), Ground.WaterLevel);
            float last = 0;
            for (float t = 0; t < 20000;)
            {
                float gap = Gap(ray.GetPoint(t));
                if (gap > 0)
                {
                    last = t;
                    t += Mathf.Max(1.2f, gap * .5f);
                    if (ray.direction.y >= 0 && gap > 400) return false;
                    continue;
                }
                float lo = last, hi = t;
                for (int k = 0; k < 14; k++)
                {
                    float mid = (lo + hi) / 2;
                    if (Gap(ray.GetPoint(mid)) > 0) lo = mid;
                    else hi = mid;
                }
                hit = ray.GetPoint(hi);
                return Area.Contains(new Vector2(hit.x, hit.z));
            }
            return false;
        }

        // ── 땅 모양 ────────────────────────────

        /// <summary>한 자리의 높이와 땅의 재질을 정한다. 지도의 자리는 가운데가 중원이고 +y가 북쪽이다.</summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct ShapeJob : IJobParallelFor
        {
            public int Width, ShoreWidth;
            public float2 Corner;
            [ReadOnly] public NativeArray<float2> Points, Cities;
            [ReadOnly] public NativeArray<Line> Rivers, Ridges;
            [ReadOnly] public NativeArray<float3> Lakes;
            [ReadOnly] public NativeArray<float> Shore;
            [WriteOnly] public NativeArray<float> Height;
            [WriteOnly] public NativeArray<Color> Mask;
            [WriteOnly] public NativeArray<Vector2> Extra;

            /// <summary>선까지의 거리. 멀면 재지 않고 큰 값을 돌려준다.</summary>
            private float Distance(float2 p, Line line)
            {
                if (math.any(p < line.Min) || math.any(p > line.Max)) return 1e6f;
                float nearest = float.MaxValue;
                for (int i = line.Start + 1; i < line.Start + line.Count; i++) nearest = math.min(nearest, Segment(p, Points[i - 1], Points[i]));
                return math.sqrt(nearest);
            }

            private static void Flood(ref float height, ref float sand, ref float mountain, float d, float half)
            {
                height = math.lerp(math.min(height, 1), height, Smooth(half + 8, half + 120, d));
                height = math.lerp(height, -6, Smooth(half + 7, half - 7, d));
                sand = math.max(sand, Smooth(half + 20, half + 2, d));
                mountain *= Smooth(half + 5, half + 70, d);
            }

            private float ShoreAt(float2 p)
            {
                float2 at = math.clamp((p - Corner) / ShoreCell, 0, new float2(ShoreWidth, Shore.Length / ShoreWidth) - 1.001f);
                int2 i = (int2)at;
                float2 t = at - i;
                int k = i.y * ShoreWidth + i.x;
                return math.lerp(math.lerp(Shore[k], Shore[k + 1], t.x), math.lerp(Shore[k + ShoreWidth], Shore[k + ShoreWidth + 1], t.x), t.y);
            }

            public void Execute(int k)
            {
                float2 p = Corner + new float2(k % Width, k / Width) * Cell;
                float2 warp = p + 60 * new float2(Fbm(p * .0035f, 3), Fbm(p * .0035f + 31, 3));
                float shore = ShoreAt(p) + 26 * Fbm(p * .009f, 4);
                float height = 1.6f + 1.8f * Fbm(p * .0022f, 4) + .8f * Fbm(p * .012f, 3);

                // 산줄기가 아니어도 남쪽과 서쪽에는 언덕이 이어진다.
                float south = Smooth(-250, -900, p.y + .22f * p.x), west = Smooth(-500, -1700, p.x);
                float rough = Ridge(warp * .0052f + 1.7f, 5), hilly = math.max(south * .8f, west) * Smooth(-.15f, .35f, Fbm(p * .0028f + 77, 3));
                float mountain = hilly * .45f;
                height += hilly * (5 + 34 * rough);
                foreach (Line ridge in Ridges)
                {
                    float d = Distance(warp, ridge) / ridge.HalfWidth;
                    if (d > 2.6f) continue;
                    float rise = math.exp(-d * d * .95f) - .0016f;
                    height += ridge.Height * rise * (.26f + 1.15f * rough);
                    mountain = math.max(mountain, Smooth(.10f, .55f, rise));
                }

                float city = 1e6f;
                foreach (float2 c in Cities) city = math.min(city, math.distance(c, p));
                float plain = Smooth(130, 55, city);
                height = math.lerp(height, 1.2f, plain);
                mountain *= 1 - plain;

                float2 meander = p + 11 * new float2(Fbm(p * .011f + 5, 2), Fbm(p * .011f + 47, 2));
                float sand = 0;
                foreach (Line river in Rivers)
                {
                    float d = Distance(meander, river);
                    if (d < river.HalfWidth + 120) Flood(ref height, ref sand, ref mountain, d, river.HalfWidth);
                }
                foreach (float3 lake in Lakes) Flood(ref height, ref sand, ref mountain, math.distance(p, lake.xy) + 16 * Fbm(p * .012f + 9, 3), lake.z);

                height = math.lerp(math.min(height, 1.2f), height, Smooth(5, 120, shore));
                height = math.lerp(-16, height, Smooth(-45, 16, shore));
                sand = math.max(sand, Smooth(34, 8, shore));

                float dry = Smooth(1150, 2700, -.9f * p.x + .55f * p.y + 420 * Fbm(p * .0016f + 3, 3)) * (1 - .45f * mountain);
                float snow = Smooth(165, 245, height + 30 * Fbm(p * .008f, 3));
                float leafy = math.saturate((.25f + .75f * south) * mountain + south * .35f * Smooth(.05f, .4f, Fbm(p * .0045f + 11, 3))) * (1 - dry) * (1 - plain) * (1 - sand);
                var mask = new Color(0, sand, mountain * .9f, 0);
                Height[k] = height;
                Mask[k] = mask;
                Extra[k] = new Vector2(dry * .75f, snow > .01f ? snow : -leafy);
            }
        }

        /// <summary>전장과 만나는 곳을 전장의 높이와 재질에 맞추고, 전장의 자세한 땅 아래는 내려서 숨긴다.</summary>
        private void Join()
        {
            Rect f = _field.Area;
            int x0 = Mathf.FloorToInt((f.xMin - Seam - Area.xMin) / Cell), x1 = Mathf.CeilToInt((f.xMax + Seam - Area.xMin) / Cell);
            int z0 = Mathf.FloorToInt((f.yMin - Seam - Area.yMin) / Cell), z1 = Mathf.CeilToInt((f.yMax + Seam - Area.yMin) / Cell);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int k = z * _nx + x;
                var at = new Vector2(Area.xMin + x * Cell, Area.yMin + z * Cell);
                var inside = new Vector2(Mathf.Clamp(at.x, f.xMin, f.xMax), Mathf.Clamp(at.y, f.yMin, f.yMax));
                float near = 1 - Smooth(0, Seam, Vector2.Distance(at, inside));
                _height[k] = Mathf.Lerp(_height[k], _field.Height(at.x, at.y), near);
                _mask[k] = Color.Lerp(_mask[k], _field.Mask(at.x, at.y), near);
                _extra[k] *= 1 - near;
                // 가장자리에서는 조금만 내린다.
                float deep = Mathf.Min(Mathf.Min(at.x - f.xMin, f.xMax - at.x), Mathf.Min(at.y - f.yMin, f.yMax - at.y));
                if (deep > 0) _height[k] -= Mathf.Lerp(.15f, 9, Smooth(Cell * .5f, Cell * 3, deep));
            }
        }

        // ── 만들기 ────────────────────────────

        public void Build(Transform parent, Material ground, Material water)
        {
            for (int cz = 0; cz < (_nz - 1) / Chunk; cz++)
            for (int cx = 0; cx < (_nx - 1) / Chunk; cx++)
            {
                var part = new GameObject($"대륙 {cx},{cz}");
                part.transform.SetParent(parent, false);
                part.AddComponent<MeshFilter>().sharedMesh = ChunkMesh(cx * Chunk, cz * Chunk);
                part.AddComponent<MeshRenderer>().sharedMaterial = ground;
            }

            _heights = new Texture2D(_nx, _nz, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _heights.SetPixelData(_height, 0);
            _heights.Apply(false, true);
            var sea = new Material(water) { name = "바다와 강" };
            sea.SetTexture("_Heights", _heights);
            sea.SetVector("_HeightRect", new Vector4(Area.xMin - Cell / 2, Area.yMin - Cell / 2, 1 / (_nx * Cell), 1 / (_nz * Cell)));
            Rect f = _field.Area;
            var surface = new GameObject("바다와 강");
            surface.transform.SetParent(parent, false);
            surface.AddComponent<MeshFilter>().sharedMesh = Sheets(
                Rect.MinMaxRect(Area.xMin, Area.yMin, Area.xMax, f.yMin), Rect.MinMaxRect(Area.xMin, f.yMax, Area.xMax, Area.yMax),
                Rect.MinMaxRect(Area.xMin, f.yMin, f.xMin, f.yMax), Rect.MinMaxRect(f.xMax, f.yMin, Area.xMax, f.yMax));
            var renderer = surface.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = sea;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            Shader.SetGlobalVector("_WorldRect", new Vector4(Area.xMin, Area.yMin, Area.xMax, Area.yMax));
        }

        private static Mesh Sheets(params Rect[] sheets)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach (Rect r in sheets)
            {
                int n = vertices.Count;
                vertices.Add(new Vector3(r.xMin, Ground.WaterLevel, r.yMin));
                vertices.Add(new Vector3(r.xMin, Ground.WaterLevel, r.yMax));
                vertices.Add(new Vector3(r.xMax, Ground.WaterLevel, r.yMax));
                vertices.Add(new Vector3(r.xMax, Ground.WaterLevel, r.yMin));
                triangles.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var mesh = new Mesh { name = "물" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private Mesh ChunkMesh(int x0, int z0)
        {
            const int n = Chunk + 1;
            var vertices = new Vector3[n * n];
            var normals = new Vector3[n * n];
            var colors = new Color[n * n];
            var uv = new Vector2[n * n];
            var triangles = new int[Chunk * Chunk * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int x = x0 + i, z = z0 + j, k = z * _nx + x, at = j * n + i;
                vertices[at] = new Vector3(Area.xMin + x * Cell, _height[k], Area.yMin + z * Cell);
                normals[at] = Normal(x, z);
                colors[at] = _mask[k];
                uv[at] = _extra[k];
                if (i == Chunk || j == Chunk) continue;
                triangles[t++] = at; triangles[t++] = at + n; triangles[t++] = at + n + 1;
                triangles[t++] = at; triangles[t++] = at + n + 1; triangles[t++] = at + 1;
            }
            var mesh = new Mesh { name = "대륙", vertices = vertices, normals = normals, colors = colors, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private Vector3 Normal(int x, int z)
        {
            float H(int i, int j) => _height[Mathf.Clamp(j, 0, _nz - 1) * _nx + Mathf.Clamp(i, 0, _nx - 1)];
            return new Vector3(H(x - 1, z) - H(x + 1, z), 2 * Cell, H(x, z - 1) - H(x, z + 1)).normalized;
        }
    }
}
