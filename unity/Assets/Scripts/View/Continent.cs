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
        private const float Cell = 10, ShoreCell = 40, Seam = 240;
        private const int Chunk = 96;

        /// <summary>강이나 산줄기 하나. 점은 모든 줄기의 것을 이어 놓은 배열에서 Start부터 Count개다.</summary>
        private struct Line
        {
            public int Start, Count;
            /// <summary>가장 넓은 곳의 반 너비</summary>
            public float HalfWidth;
            public float Height;
            /// <summary>넘지 못하는 산줄기면 참</summary>
            public bool Closed;
            public float2 Min, Max;
        }

        private readonly Ground _field;
        private readonly Vector2 _shift;       // 장면의 자리 = 지도의 자리 + _shift
        private readonly int _nx, _nz, _sx;
        private readonly float[] _height, _shore;
        /// <summary>전장의 자세한 땅 아래로 숨긴 높이. 가까이서 볼 때의 땅에만 쓴다.</summary>
        private float[] _sunk;
        private readonly Color[] _mask;        // 길, 모래, 산, 숲
        private readonly Vector2[] _extra;     // 마른 땅, 눈(+)이나 우거진 숲(−)
        /// <summary>셰이더 전역 값으로만 쓰므로 여기서 붙잡아 둔다.</summary>
        private Texture2D _heights, _shade;

        /// <summary>자세한 것부터 거친 것까지의 땅. 거리에 따라 하나만 보인다.</summary>
        private readonly GameObject[] _levels = new GameObject[3];
        private static readonly float[] LevelFrom = { 0, 3600, 7000 };

        public Rect Area { get; }

        /// <param name="field">전장의 자세한 땅. 싸움이 없으면 null이고, 온 땅을 똑같이 그린다.</param>
        /// <param name="goal">싸우는 도시나 길목. 싸움이 없으면 null</param>
        /// <param name="home">전장의 거점이 지도에서 있는 자리. 물가의 거점은 지도에 그린 자리보다 강에 가깝다.</param>
        /// <param name="anchor">장면에서 그 거점이 선 자리. home과 겹친다.</param>
        /// <param name="ways">땅에 낼 길</param>
        public Continent(WorldMap map, Passage ways, Ground field, WorldPlace goal, WorldPoint home, Vector3 anchor)
        {
            _field = field;
            _shift = new Vector2(anchor.x - (float)home.X, anchor.z - (float)home.Z);
            _nx = Mathf.CeilToInt((float)(map.Max.X - map.Min.X) / Cell / Chunk) * Chunk + 1;
            _nz = Mathf.CeilToInt((float)(map.Max.Z - map.Min.Z) / Cell / Chunk) * Chunk + 1;
            Area = new Rect((float)map.Min.X + _shift.x, (float)map.Min.Z + _shift.y, (_nx - 1) * Cell, (_nz - 1) * Cell);
            float2 corner = Flat(map.Min);
            _sx = Mathf.CeilToInt(Area.width / ShoreCell) + 2;
            int sz = Mathf.CeilToInt(Area.height / ShoreCell) + 2;
            _shore = new float[_sx * sz];
            (float2, float2)[] sides = map.Coasts.SelectMany(c => c.Select((p, i) => (Flat(p), Flat(c[(i + 1) % c.Count])))).ToArray();
            using (var coasts = new NativeArray<float4>(sides.Select(s => new float4(s.Item1, s.Item2)).ToArray(), Allocator.TempJob))
            using (var far = new NativeArray<float>(_shore.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory))
            {
                new ShoreJob { Width = _sx, Corner = corner, Coasts = coasts, Distance = far }.Schedule(_shore.Length, 64).Complete();
                far.CopyTo(_shore);
            }
            Parallel.For(0, sz, z =>
            {
                double[] crossings = map.Crossings(corner.y + z * ShoreCell);
                for (int x = 0; x < _sx; x++)
                    if (!WorldMap.IsLand(crossings, corner.x + x * ShoreCell)) _shore[z * _sx + x] *= -1;
            });

            _height = new float[_nx * _nz];
            _mask = new Color[_height.Length];
            _extra = new Vector2[_height.Length];
            var points = new List<float2>();
            var halves = new List<float>();
            NativeArray<Line> Lines(IEnumerable<WorldBand> bands, System.Func<WorldBand, float> reach) => new NativeArray<Line>(bands.Select(band =>
            {
                float2[] line = band.Points.Select(Flat).ToArray();
                points.AddRange(line);
                halves.AddRange(band.Halves.Select(h => (float)h));
                return new Line
                {
                    Start = points.Count - line.Length, Count = line.Length, HalfWidth = (float)band.HalfWidth, Height = (float)band.Height, Closed = band.Closed,
                    Min = line.Aggregate(math.min) - reach(band), Max = line.Aggregate(math.max) + reach(band),
                };
            }).ToArray(), Allocator.TempJob);
            List<WorldPost> passes = map.Posts.Where(p => p.Kind == PostKind.Pass).ToList();
            using NativeArray<Line> rivers = Lines(map.Rivers, r => (float)r.HalfWidth + 160), ridges = Lines(map.Ridges, r => (float)r.HalfWidth * 2.6f + 60);
            using NativeArray<Line> valleys = Lines(passes.Select(p => new WorldBand(p.Way, p.Way.Select(_ => Passage.WayHalf).ToList())), _ => 260);
            using var gates = new NativeArray<float2>(passes.Select(p => Flat(p.At)).ToArray(), Allocator.TempJob);
            using var ports = new NativeArray<float2>(map.Posts.Where(p => p.Kind == PostKind.Port).Select(p => Flat(p.At)).ToArray(), Allocator.TempJob);
            using var all = new NativeArray<float2>(points.ToArray(), Allocator.TempJob);
            using var wide = new NativeArray<float>(halves.ToArray(), Allocator.TempJob);
            using var lakes = new NativeArray<float3>(map.Lakes.Select(l => new float3(Flat(l.At), (float)l.Radius)).ToArray(), Allocator.TempJob);
            List<WorldCity> others = map.Cities.Where(c => c != goal).ToList();
            using var cities = new NativeArray<float3>(others.Select(c => new float3(Flat(c.At), Yard(c))).ToArray(), Allocator.TempJob);
            using var coast = new NativeArray<float>(_shore, Allocator.TempJob);
            using var height = new NativeArray<float>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var mask = new NativeArray<Color>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            using var extra = new NativeArray<Vector2>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new ShapeJob
            {
                Width = _nx, ShoreWidth = _sx, Corner = corner, Home = field == null ? new float2(1e7f, 0) : Flat(home), Points = all, Halves = wide, Rivers = rivers, Ridges = ridges, Valleys = valleys, Gates = gates, Ports = ports,
                Lakes = lakes, Cities = cities, Shore = coast,
                Height = height, Mask = mask, Extra = extra,
            }.Schedule(_height.Length, 256).Complete();
            height.CopyTo(_height);
            mask.CopyTo(_mask);
            extra.CopyTo(_extra);
            Pave(ways);
            if (field == null) _sunk = _height;
            else Join(others.Select(c => (new Vector2((float)c.At.X, (float)c.At.Z) + _shift, Yard(c))).ToList());
        }

        /// <summary>
        /// 전장의 바깥을 스쳐 가는 강. 전장의 산이 대륙의 강을 덮지 않게 전장의 땅에도 파 준다.
        /// 전장의 칸 안으로 들어오는 강은 전장이 제 칸으로 그리므로 뺀다.
        /// </summary>
        /// <param name="cells">전장의 칸이 차지하는 네모</param>
        public static List<Ground.Stream> Passing(WorldMap map, WorldPoint home, Vector3 anchor, Rect cells)
        {
            var shift = new float2(anchor.x - (float)home.X, anchor.z - (float)home.Z);
            const float inner = 27, near = 260;
            var found = new List<Ground.Stream>();
            foreach (WorldBand river in map.Rivers)
            {
                float2[] line = river.Points.Select(p => Flat(p) + shift).ToArray();
                float Out(float2 p, float grow) => math.cmax(math.max((float2)cells.min - p, p - (float2)cells.max)) - grow;
                if (line.Any(p => Out(p, -inner) < 0)) continue;
                for (int i = 1; i < line.Length; i++)
                    if (math.min(Out(line[i - 1], near), Out(line[i], near)) < 0)
                        found.Add(new Ground.Stream(line[i - 1], line[i], (float)river.Halves[i - 1], (float)river.Halves[i]));
            }
            return found;
        }

        /// <summary>성을 짓느라 평평하게 고른 땅의 반지름. 산성 둘레에는 산을 가까이 남긴다.</summary>
        private static float Yard(WorldCity city) => city.Style == "mountain" ? 95 : 125;

        /// <summary>도시 사이의 길을 흙빛으로 낸다.</summary>
        private void Pave(Passage ways)
        {
            const float half = 4, soft = 12;
            foreach (Road road in ways.Roads)
            for (int s = 1; s < road.Route.Line.Count; s++)
            {
                float2 a = (Flat(road.Route.Line[s - 1]) + (float2)_shift - (float2)Area.min) / Cell, b = (Flat(road.Route.Line[s]) + (float2)_shift - (float2)Area.min) / Cell;
                int2 from = math.max(0, (int2)math.floor(math.min(a, b) - soft / Cell)), to = math.min(new int2(_nx, _nz) - 1, (int2)math.ceil(math.max(a, b) + soft / Cell));
                for (int z = from.y; z <= to.y; z++)
                for (int x = from.x; x <= to.x; x++)
                {
                    int k = z * _nx + x;
                    _mask[k].r = Mathf.Max(_mask[k].r, Smooth(soft, half, math.sqrt(Segment(new float2(x, z), a, b)) * Cell) * .8f);
                }
            }
        }

        private static float2 Flat(WorldPoint p) => new float2((float)p.X, (float)p.Z);

        /// <summary>선분까지 거리의 제곱</summary>
        private static float Segment(float2 p, float2 a, float2 b)
        {
            float2 ab = b - a;
            return math.distancesq(p, a + math.saturate(math.dot(p - a, ab) / math.max(math.dot(ab, ab), 1e-6f)) * ab);
        }

        /// <summary>바닷가까지의 거리</summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct ShoreJob : IJobParallelFor
        {
            public int Width;
            public float2 Corner;
            [ReadOnly] public NativeArray<float4> Coasts;
            [WriteOnly] public NativeArray<float> Distance;

            public void Execute(int k)
            {
                float2 p = Corner + new float2(k % Width, k / Width) * ShoreCell;
                float nearest = float.MaxValue;
                for (int i = 0; i < Coasts.Length; i++) nearest = math.min(nearest, Segment(p, Coasts[i].xy, Coasts[i].zw));
                Distance[k] = math.sqrt(nearest);
            }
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

        /// <summary>전장의 자세한 땅 안에 드는 자리인지. 싸움을 보는 동안에는 그곳의 다른 성과 길목을 감춘다.</summary>
        public bool InField(WorldPoint p) => _field != null && _field.Area.Contains(new Vector2((float)p.X, (float)p.Z) + _shift);

        public WorldPoint ToMap(Vector3 scene) => new WorldPoint(scene.x - _shift.x, scene.z - _shift.y);

        public Vector3 On(float x, float z) => new Vector3(x, Height(x, z), z);

        /// <summary>바닷가까지의 거리. 뭍이면 +, 바다면 −</summary>
        public float Shore(WorldPoint p)
        {
            Vector2 at = (new Vector2((float)p.X, (float)p.Z) + _shift - Area.min) / ShoreCell;
            return Sample(_shore, _sx, at.x, at.y);
        }

        public float Height(float x, float z) => _field != null && _field.Area.Contains(new Vector2(x, z))
            ? _field.Height(x, z)
            : Sample(_height, _nx, (x - Area.xMin) / Cell, (z - Area.yMin) / Cell);

        /// <summary>화면에서 쏜 선이 땅이나 물에 닿는 곳. 높이 떠 있을수록 크게 건너뛴다.</summary>
        public bool Raycast(Ray ray, out Vector3 hit)
        {
            hit = default;
            float Gap(Vector3 p) => p.y - Mathf.Max(Height(p.x, p.z), Ground.WaterLevel);
            float last = 0;
            for (float t = 0; t < 30000;)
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
            public float2 Corner, Home;
            [ReadOnly] public NativeArray<float2> Points;
            /// <summary>도시의 자리와, 성을 짓느라 평평하게 고른 땅의 반지름</summary>
            [ReadOnly] public NativeArray<float3> Cities;
            [ReadOnly] public NativeArray<Line> Rivers, Ridges;
            /// <summary>관문이 있는 골짜기와 그 관문의 자리. 번호가 서로 같다.</summary>
            [ReadOnly] public NativeArray<Line> Valleys;
            [ReadOnly] public NativeArray<float2> Gates, Ports;
            /// <summary>점마다의 반 너비</summary>
            [ReadOnly] public NativeArray<float> Halves;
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

            /// <summary>강둑까지의 거리. 물이면 음수다. 멀면 재지 않고 큰 값을 돌려준다.</summary>
            private float Bank(float2 p, Line line)
            {
                if (math.any(p < line.Min) || math.any(p > line.Max)) return 1e6f;
                float nearest = float.MaxValue;
                for (int i = line.Start + 1; i < line.Start + line.Count; i++)
                {
                    float2 a = Points[i - 1], ab = Points[i] - a;
                    float t = math.saturate(math.dot(p - a, ab) / math.max(math.dot(ab, ab), 1e-6f));
                    nearest = math.min(nearest, math.distance(p, a + t * ab) - math.lerp(Halves[i - 1], Halves[i], t));
                }
                return nearest;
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
                float2 sway = new float2(Fbm(p * .0035f, 3), Fbm(p * .0035f + 31, 3)), warp = p + 60 * sway;
                float shore = ShoreAt(p) + 26 * Fbm(p * .009f, 4);
                float height = 1.6f + 1.8f * Fbm(p * .0022f, 4) + .8f * Fbm(p * .012f, 3);

                // 산줄기가 아니어도 남쪽과 서쪽에는 언덕이 이어진다.
                float south = Smooth(-320, -1200, p.y + .2f * p.x), west = Smooth(-800, -2700, p.x);
                float rough = Ridge(warp * .0052f + 1.7f, 5), hilly = math.max(south * .8f, west) * Smooth(-.15f, .35f, Fbm(p * .0028f + 77, 3));
                float mountain = hilly * .45f;
                height += hilly * (5 + 34 * rough);
                // 성 가까이의 산은 낮춘다. 그러지 않으면 늦은 오후의 긴 그늘에 성이 묻힌다.
                float low = 1;
                foreach (float3 c in Cities) low = math.min(low, math.lerp(c.z < 100 ? .5f : .2f, 1, Smooth(160, 620, math.distance(c.xy, p))));
                float wall = 0;
                foreach (Line ridge in Ridges)
                {
                    // 넘지 못하는 산줄기는 길을 막는 곳과 보이는 모양이 맞게, 덜 흔들고 가장자리를 가파르게 세운다.
                    float d = Distance(ridge.Closed ? p + 22 * sway : warp, ridge) / ridge.HalfWidth;
                    if (d > 2.6f) continue;
                    float rise = ridge.Closed ? Smooth(1.28f, .45f, d) : math.exp(-d * d * .95f) - .0016f;
                    if (ridge.Closed) wall = math.max(wall, math.lerp(low, 1, .55f) * ridge.Height * rise * (.55f + .85f * rough));
                    else height += low * ridge.Height * rise * (.26f + 1.15f * rough);
                    mountain = math.max(mountain, Smooth(.10f, .55f, rise));
                }

                // 산줄기가 만나는 곳에서 높이를 더하면 벽처럼 솟으므로 가장 높은 것만 쓴다.
                height += wall;

                // 관문이 있는 고개는 깊은 골짜기다. 관문 옆의 비탈은 성벽이 타고 오르므로 모양을 정해 둔다 (art/post.py).
                for (int i = 0; i < Valleys.Length; i++)
                {
                    float d = Distance(p, Valleys[i]);
                    if (d > 260) continue;
                    float far = math.distance(p, Gates[i]), bottom = 1.6f + 7 * math.exp(-far * far / 19600);
                    // 봉우리가 높으면 비스듬히 내려다볼 때 관문을 가린다.
                    height = math.min(height, 40 + 14 * rough + 330 * Smooth(80, 260, far));
                    height += 34 * Smooth(50, 120, d) * Smooth(260, 150, d) * Smooth(330, 120, far);
                    height = math.lerp(bottom, height, Smooth(24, 100, d));
                    height = math.lerp(height, bottom + 46 * Smooth(20, 96, d), Smooth(150, 60, far));
                    mountain = math.max(mountain * Smooth(18, 60, d), .8f * Smooth(24, 70, d) * Smooth(200, 90, far));
                }

                float plain = 0, calm = 1;
                foreach (float3 c in Cities)
                {
                    float city = math.distance(c.xy, p);
                    plain = math.max(plain, Smooth(c.z * 1.75f, c.z, city));
                    calm = math.min(calm, Smooth(130, 340, city));
                }
                foreach (float2 port in Ports)
                {
                    float d = math.distance(port, p);
                    plain = math.max(plain, Smooth(95, 52, d));
                    calm = math.min(calm, Smooth(90, 260, d));
                }
                height = math.lerp(height, 1.2f, plain);
                mountain *= 1 - plain;

                // 강은 굽이치되, 전장의 강과 이어지는 곳이나 성 옆에서는 제자리로 흐른다.
                float bend = Smooth(420, 900, math.distance(p, Home)) * calm;
                float2 meander = p + (9 + 9 * bend) * calm * new float2(Fbm(p * .011f + 5, 2), Fbm(p * .011f + 47, 2)) + 42 * bend * new float2(Fbm(p * .0034f + 13, 2), Fbm(p * .0034f + 61, 2));
                float sand = 0;
                foreach (Line river in Rivers)
                {
                    float d = Bank(meander, river);
                    if (d < 120) Flood(ref height, ref sand, ref mountain, d, 0);
                }
                foreach (float3 lake in Lakes) Flood(ref height, ref sand, ref mountain, math.distance(p, lake.xy) + 16 * Fbm(p * .012f + 9, 3), lake.z);

                height = math.lerp(math.min(height, 1.2f), height, Smooth(5, 120, shore));
                height = math.lerp(-16, height, Smooth(-45, 16, shore));
                sand = math.max(sand, Smooth(34, 8, shore));

                float dry = Smooth(1700, 3900, -.85f * p.x + .6f * p.y + 560 * Fbm(p * .0012f + 3, 3)) * (1 - .45f * mountain);
                float snow = Smooth(165, 245, height + 30 * Fbm(p * .008f, 3));
                float leafy = math.saturate((.25f + .75f * south) * mountain + south * .35f * Smooth(.05f, .4f, Fbm(p * .0045f + 11, 3))) * (1 - dry) * (1 - plain) * (1 - sand);
                var mask = new Color(0, sand, mountain * .9f, 0);
                Height[k] = height;
                Mask[k] = mask;
                Extra[k] = new Vector2(dry * .75f, snow > .01f ? snow : -leafy);
            }
        }

        /// <summary>강과 그 둘레. 물이면 1이고 물에서 90m 떨어지면 0이다.</summary>
        private float[] Wet(int x0, int x1, int z0, int z1)
        {
            const int reach = 9;
            int width = x1 - x0 + 1;
            var wet = new float[width * (z1 - z0 + 1)];
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                if (_height[z * _nx + x] > Ground.WaterLevel) continue;
                for (int dz = -reach; dz <= reach; dz++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int i = x + dx - x0, j = z + dz - z0;
                    if (i < 0 || j < 0 || i >= width || j > z1 - z0) continue;
                    wet[j * width + i] = Mathf.Max(wet[j * width + i], Smooth(reach, 2, Mathf.Sqrt(dx * dx + dz * dz)));
                }
            }
            return wet;
        }

        /// <summary>전장과 만나는 곳을 전장의 높이와 재질에 맞추고, 가까이서 쓸 땅은 전장의 자세한 땅 아래로 내려서 숨긴다.</summary>
        /// <param name="yards">이웃 성의 자리와, 성을 짓느라 평평하게 고른 땅의 반지름</param>
        private void Join(IReadOnlyList<(Vector2 At, float Radius)> yards)
        {
            Rect f = _field.Area;
            int x0 = Mathf.FloorToInt((f.xMin - Seam - Area.xMin) / Cell), x1 = Mathf.CeilToInt((f.xMax + Seam - Area.xMin) / Cell);
            int z0 = Mathf.FloorToInt((f.yMin - Seam - Area.yMin) / Cell), z1 = Mathf.CeilToInt((f.yMax + Seam - Area.yMin) / Cell);
            // 가장자리에서 거울처럼 되비추면 높이가 이어지면서도 가장자리의 모양이 바깥으로 길게 늘어나지 않는다.
            float Mirror(float v, float min, float max) => v < min ? 2 * min - v : v > max ? 2 * max - v : v;
            var raw = (float[])_height.Clone();
            _sunk = (float[])_height.Clone();
            float Raw(Vector2 p)
            {
                float fx = (p.x - Area.xMin) / Cell, fz = (p.y - Area.yMin) / Cell;
                int ix = (int)fx, n = (int)fz * _nx + ix;
                return Mathf.Lerp(Mathf.Lerp(raw[n], raw[n + 1], fx - ix), Mathf.Lerp(raw[n + _nx], raw[n + _nx + 1], fx - ix), fz - (int)fz);
            }
            float[] wet = Wet(x0, x1, z0, z1);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                int k = z * _nx + x;
                var at = new Vector2(Area.xMin + x * Cell, Area.yMin + z * Cell);
                var inside = new Vector2(Mirror(at.x, f.xMin, f.xMax), Mirror(at.y, f.yMin, f.yMax));
                var edge = new Vector2(Mathf.Clamp(at.x, f.xMin, f.xMax), Mathf.Clamp(at.y, f.yMin, f.yMax));
                float away = Vector2.Distance(at, edge), near = 1 - Smooth(0, _field.Mapped ? 90 : Seam, away);
                // 전장의 산을 되비춘 것이 이웃 성이나 강을 덮지 않게 한다. 전장에 맞닿은 곳은 그대로 맞춘다.
                float flow = wet[(z - z0) * (x1 - x0 + 1) + x - x0], open = flow;
                foreach ((Vector2 city, float yard) in yards) open = Mathf.Max(open, Smooth(yard * 1.75f, yard, Vector2.Distance(at, city)));
                near = Mathf.Min(near, Mathf.Max(1 - open, 1 - Smooth(0, Mathf.Lerp(70, 16, flow), away)));
                float reflected = _field.Height(inside.x, inside.y), rim = _field.Height(edge.x, edge.y);
                // 가장자리와 나란히 흐르는 강을 되비추면 강이 하나 더 생긴다. 가장자리를 넘어가는 강만 이어 준다.
                // 지도에서 떼어 낸 전장은 산과 강이 이미 이어져 있다. 되비추지 않고 가장자리에서 어긋난 만큼만 맞춘다.
                if (_field.Mapped)
                {
                    float was = Raw(edge);
                    reflected = raw[k] + rim - was;
                    // 뭍에서는 높이의 비로 맞춘다. 차이로 맞추면 산 옆의 낮은 땅이 물에 잠겨 없던 못이 생긴다.
                    if (raw[k] > Ground.WaterLevel && rim > Ground.WaterLevel)
                        reflected = Mathf.Max(was > 0 ? (raw[k] + 4) * (rim + 4) / (was + 4) - 4 : reflected, Mathf.Min(raw[k], 1));
                    inside = edge;
                }
                else if (_height[k] > 0 && (rim > 0 || _field.Passes(inside))) reflected = Mathf.Max(reflected, Mathf.Min(rim, 1));
                _height[k] = Mathf.Lerp(_height[k], reflected, near);
                _mask[k] = Color.Lerp(_mask[k], _field.Mask(inside.x, inside.y), near);
                _extra[k] *= 1 - near;
                // 가장자리에서는 조금만 내린다.
                float deep = Mathf.Min(Mathf.Min(at.x - f.xMin, f.xMax - at.x), Mathf.Min(at.y - f.yMin, f.yMax - at.y));
                _sunk[k] = deep > 0 ? _height[k] - Mathf.Lerp(.15f, 9, Smooth(Cell * .5f, Cell * 3, deep)) : _height[k];
            }
        }

        /// <summary>
        /// 해를 가리는 산이 있는지 미리 따진 그림자. 멀리서는 그림자를 다시 그리는 대신 이것을 쓴다.
        /// </summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct ShadeJob : IJobParallelFor
        {
            public int Width;
            /// <summary>해 쪽으로 1m 갈 때 오르는 높이</summary>
            public float Rise;
            public float2 ToSun;
            [ReadOnly] public NativeArray<float> Height;
            [WriteOnly] public NativeArray<byte> Lit;

            public void Execute(int k)
            {
                var at = new float2(k % Width, k / Width);
                float start = math.max(Height[k], Ground.WaterLevel) + 1, lit = 1;
                int rows = Height.Length / Width;
                for (float far = Cell; far < 700 && lit > 0; far += Cell * .8f)
                {
                    float2 p = at + ToSun * (far / Cell);
                    if (p.x < 0 || p.y < 0 || p.x >= Width - 1 || p.y >= rows - 1) break;
                    int2 i = (int2)p;
                    float2 t = p - i;
                    int n = i.y * Width + i.x;
                    float land = math.lerp(math.lerp(Height[n], Height[n + 1], t.x), math.lerp(Height[n + Width], Height[n + Width + 1], t.x), t.y);
                    lit = math.min(lit, math.saturate(.5f + (start + far * Rise - land) / (4 + far * .09f)));
                }
                Lit[k] = (byte)(lit * 255);
            }
        }

        private void Shade()
        {
            Vector3 sun = Mood.Sun * Vector3.back;
            var flat = new float2(sun.x, sun.z);
            using var height = new NativeArray<float>(_height, Allocator.TempJob);
            using var lit = new NativeArray<byte>(_height.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new ShadeJob { Width = _nx, Rise = sun.y / math.length(flat), ToSun = math.normalize(flat), Height = height, Lit = lit }.Schedule(_height.Length, 256).Complete();
            _shade = new Texture2D(_nx, _nz, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _shade.SetPixelData(lit, 0);
            _shade.Apply(false, true);
            Shader.SetGlobalTexture("_FarShade", _shade);
            Shader.SetGlobalVector("_FarShadeRect", new Vector4(Area.xMin - Cell / 2, Area.yMin - Cell / 2, 1 / (_nx * Cell), 1 / (_nz * Cell)));
        }

        // ── 만들기 ────────────────────────────

        public void Build(Transform parent, Material ground, Material water)
        {
            for (int level = 0; level < _levels.Length; level++)
            {
                _levels[level] = new GameObject($"대륙 {level + 1}");
                _levels[level].transform.SetParent(parent, false);
                for (int cz = 0; cz < (_nz - 1) / Chunk; cz++)
                for (int cx = 0; cx < (_nx - 1) / Chunk; cx++)
                {
                    var part = new GameObject($"{cx},{cz}");
                    part.transform.SetParent(_levels[level].transform, false);
                    part.AddComponent<MeshFilter>().sharedMesh = ChunkMesh(cx * Chunk, cz * Chunk, level + 1);
                    part.AddComponent<MeshRenderer>().sharedMaterial = ground;
                }
            }
            Follow(0);

            Shade();
            _heights = new Texture2D(_nx, _nz, TextureFormat.RFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _heights.SetPixelData(_height, 0);
            _heights.Apply(false, true);
            var sea = new Material(water) { name = "바다와 강" };
            sea.SetTexture("_Bed", _heights);
            sea.SetVector("_BedRect", new Vector4(Area.xMin - Cell / 2, Area.yMin - Cell / 2, 1 / (_nx * Cell), 1 / (_nz * Cell)));
            // 전장이 없으면 빼놓을 자리도 없다.
            Rect f = _field?.Area ?? new Rect(Area.min, Vector2.zero);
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

        /// <summary>멀리서는 한 점보다 작은 삼각형까지 그리지 않게 거친 땅으로 바꾼다.</summary>
        public void Follow(float distance)
        {
            for (int i = 0; i < _levels.Length; i++)
            {
                bool shown = distance >= LevelFrom[i] && (i == _levels.Length - 1 || distance < LevelFrom[i + 1]);
                if (_levels[i].activeSelf != shown) _levels[i].SetActive(shown);
            }
            _field?.Show(distance < LevelFrom[1]);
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

        private Mesh ChunkMesh(int x0, int z0, int stride)
        {
            int cells = Chunk / stride, n = cells + 1;
            var vertices = new Vector3[n * n];
            var normals = new Vector3[n * n];
            var colors = new Color[n * n];
            var uv = new Vector2[n * n];
            var triangles = new int[cells * cells * 6];
            int t = 0;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int x = x0 + i * stride, z = z0 + j * stride, k = z * _nx + x, at = j * n + i;
                vertices[at] = new Vector3(Area.xMin + x * Cell, stride == 1 ? _sunk[k] : Lowest(x, z, stride / 2), Area.yMin + z * Cell);
                normals[at] = Normal(x, z);
                colors[at] = _mask[k];
                uv[at] = _extra[k];
                if (i == cells || j == cells) continue;
                triangles[t++] = at; triangles[t++] = at + n; triangles[t++] = at + n + 1;
                triangles[t++] = at; triangles[t++] = at + n + 1; triangles[t++] = at + 1;
            }
            var mesh = new Mesh { name = "대륙", vertices = vertices, normals = normals, colors = colors, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>거친 땅에서 좁은 강이 끊기지 않게, 건너뛰는 자리에 물이 있으면 그 바닥의 높이를 쓴다.</summary>
        private float Lowest(int x, int z, int reach)
        {
            float here = _height[z * _nx + x], low = here;
            for (int j = Mathf.Max(0, z - reach); j <= Mathf.Min(_nz - 1, z + reach); j++)
            for (int i = Mathf.Max(0, x - reach); i <= Mathf.Min(_nx - 1, x + reach); i++) low = Mathf.Min(low, _height[j * _nx + i]);
            return low < Ground.WaterLevel ? low : here;
        }

        private Vector3 Normal(int x, int z)
        {
            float H(int i, int j) => _height[Mathf.Clamp(j, 0, _nz - 1) * _nx + Mathf.Clamp(i, 0, _nx - 1)];
            return new Vector3(H(x - 1, z) - H(x + 1, z), 2 * Cell, H(x, z - 1) - H(x, z + 1)).normalized;
        }
    }
}
