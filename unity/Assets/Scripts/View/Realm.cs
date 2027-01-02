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

namespace Sam11.View
{
    /// <summary>나라마다 지배하는 땅을 색으로 칠할 그림을 만들어 땅 셰이더에 넘긴다 (RQ-34).</summary>
    public sealed class Realm
    {
        private const float Cell = 10;
        /// <summary>그림에 담는 경계까지의 가장 먼 거리(m). 셰이더의 REALM_REACH와 같다.</summary>
        private const float Reach = 130;

        private readonly WorldMap _map;
        private readonly Continent _land;
        private readonly int _nx, _nz;
        private readonly sbyte[] _city, _owner;   // 땅이 딸린 도시와 그 주인. 아무의 땅도 아니면 −1
        private readonly float[] _inside;     // 다른 나라의 땅까지 거리(m)
        private readonly Color32[] _pixels;
        private readonly Texture2D _texture;
        /// <summary>나라마다의 땅에서 드문드문 고른 뭍의 칸</summary>
        private ILookup<int, int> _spots;
        /// <summary>이름을 놓을 수 있는 뭍의 칸. 세 칸에 하나만 보아도 자리를 고르기에는 넉넉하다.</summary>
        private int[] _dry;
        /// <summary>찾아 둔 이름 자리와 그때 가진 도시. 땅이 그대로인 나라는 다시 찾지 않는다.</summary>
        private readonly Dictionary<WorldFaction, (string Cities, Vector3 At)> _hearts = new Dictionary<WorldFaction, (string, Vector3)>();

        public Realm(WorldMap map, Domain domain, Continent land)
        {
            _map = map;
            _land = land;
            _nx = Mathf.CeilToInt((float)(map.Max.X - map.Min.X) / Cell);
            _nz = Mathf.CeilToInt((float)(map.Max.Z - map.Min.Z) / Cell);
            _city = new sbyte[_nx * _nz];
            _owner = new sbyte[_city.Length];
            _inside = new float[_owner.Length];
            _pixels = new Color32[_owner.Length];
            Dictionary<WorldCity, sbyte> number = map.Cities.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => (sbyte)x.i);
            using var waves = new NativeArray<float2>(_owner.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory);
            new WaveJob { Width = _nx, Corner = new float2((float)map.Min.X, (float)map.Min.Z), Wave = waves }.Schedule(_owner.Length, 256).Complete();
            float2[] wave = waves.ToArray();
            Parallel.For(0, _owner.Length, i =>
            {
                WorldPoint p = At(i);
                WorldCity city = domain.At(new WorldPoint(p.X + wave[i].x, p.Z + wave[i].y));
                _city[i] = city == null ? (sbyte)-1 : number[city];
            });
            Spill();
            _texture = new Texture2D(_nx, _nz, TextureFormat.RGBA32, false, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Shader.SetGlobalTexture("_Realm", _texture);
            Vector3 corner = land.Place(map.Min);
            Shader.SetGlobalVector("_RealmRect", new Vector4(corner.x, corner.z, 1 / (_nx * Cell), 1 / (_nz * Cell)));
            Recolor();
        }

        /// <summary>도시의 주인이 바뀌면 다시 칠한다.</summary>
        public void Recolor()
        {
            List<WorldFaction> factions = _map.Factions.ToList();
            sbyte[] owner = _map.Cities.Select(c => (sbyte)factions.FindIndex(f => f.Id == c.FactionId)).ToArray();
            for (int i = 0; i < _owner.Length; i++) _owner[i] = _city[i] < 0 ? (sbyte)-1 : owner[_city[i]];
            _spots = null;
            Measure();
            Choose(null);
        }

        /// <summary>네모 칸의 모서리가 드러나지 않게 경계를 조금 흔든다.</summary>
        [BurstCompile(CompileSynchronously = true)]
        private struct WaveJob : IJobParallelFor
        {
            public int Width;
            public float2 Corner;
            [WriteOnly] public NativeArray<float2> Wave;

            public void Execute(int i)
            {
                float2 q = Corner + (new float2(i % Width, i / Width) + .5f) * Cell;
                Wave[i] = 15 * new float2(noise.cnoise(q * .021f), noise.cnoise(q * .021f + 40)) + 7 * new float2(noise.cnoise(q * .06f), noise.cnoise(q * .06f + 40));
            }
        }

        private WorldPoint At(int i) => new WorldPoint(_map.Min.X + (i % _nx + .5) * Cell, _map.Min.Z + (i / _nx + .5) * Cell);

        /// <summary>바닷가에 빈 띠가 남지 않게 색을 물속까지 조금 넘긴다.</summary>
        private void Spill()
        {
            int[] edge = Enumerable.Range(_nx + 1, _owner.Length - 2 * _nx - 2).Where(i => _city[i] < 0 && Mathf.Abs(_land.Shore(At(i))) < 130).Where(i => _land.Shore(At(i)) <= 24).ToArray();
            for (int pass = 0; pass < 9; pass++)
            {
                var before = (sbyte[])_city.Clone();
                foreach (int i in edge)
                    if (before[i] < 0) _city[i] = Math.Max(Math.Max(before[i - 1], before[i + 1]), Math.Max(before[i - _nx], before[i + _nx]));
            }
        }

        private void Measure()
        {
            bool Edge(int i)
            {
                int x = i % _nx, z = i / _nx;
                return x == 0 || z == 0 || x == _nx - 1 || z == _nz - 1
                       || _owner[i - 1] != _owner[i] || _owner[i + 1] != _owner[i] || _owner[i - _nx] != _owner[i] || _owner[i + _nx] != _owner[i];
            }
            for (int i = 0; i < _inside.Length; i++) _inside[i] = Edge(i) ? 0 : 1e6f;
            void Pass(int i, int a, int b, int c, int d)
            {
                if (_inside[i] == 0) return;
                _inside[i] = Mathf.Min(_inside[i], Mathf.Min(Mathf.Min(_inside[i + a], _inside[i + b]) + Cell, Mathf.Min(_inside[i + c], _inside[i + d]) + Cell * 1.414f));
            }
            for (int i = 0; i < _inside.Length; i++) Pass(i, -1, -_nx, -_nx - 1, -_nx + 1);
            for (int i = _inside.Length - 1; i >= 0; i--) Pass(i, 1, _nx, _nx + 1, _nx - 1);
        }

        /// <summary>고른 나라만 짙게 남긴다. null이면 모두 똑같이 칠한다.</summary>
        public void Choose(WorldFaction chosen)
        {
            Color[] colors = _map.Factions.Select(f =>
            {
                Color c = Field.Parse(f.Color);
                return chosen == null || f == chosen ? c : Color.Lerp(c, new Color(.42f, .40f, .37f), .72f);
            }).ToArray();
            for (int i = 0; i < _pixels.Length; i++)
            {
                if (_owner[i] < 0)
                {
                    _pixels[i] = new Color32(70, 64, 56, 0);
                    continue;
                }
                Color c = colors[_owner[i]];
                c.a = .1f + .9f * Mathf.Min(1, _inside[i] / Reach);
                _pixels[i] = c;
            }
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
        }

        /// <summary>그 나라의 땅이 전체에서 차지하는 비율</summary>
        public float Share(WorldFaction faction)
        {
            int id = _map.Factions.ToList().IndexOf(faction);
            return (float)_owner.Count(o => o == id) / _owner.Count(o => o >= 0);
        }

        /// <summary>나라 이름을 놓을 넉넉한 자리. 경계와 도시 이름에서 떨어지고 땅의 가운데에 가까운 곳이다.</summary>
        public Vector3 Heart(WorldFaction faction)
        {
            string held = string.Join(",", _map.Cities.Where(c => c.FactionId == faction.Id).Select(c => c.Id));
            if (_hearts.TryGetValue(faction, out (string Cities, Vector3 At) kept) && kept.Cities == held) return kept.At;
            int id = _map.Factions.ToList().IndexOf(faction);
            _dry ??= Enumerable.Range(0, _city.Length).Where(i => i % _nx % 3 == 0 && i / _nx % 3 == 0 && _city[i] >= 0 && _land.Shore(At(i)) > 0).ToArray();
            _spots ??= _dry.ToLookup(i => (int)_owner[i]);
            int[] mine = _spots[id].ToArray();
            double x = mine.Average(i => At(i).X), z = mine.Average(i => At(i).Z);
            WorldPoint[] cities = _map.Cities.Select(c => c.At).ToArray();
            float Room(int i)
            {
                WorldPoint p = At(i);
                // 끝까지 물러나서 볼 때 나라 이름이 도시 이름(성의 바로 남쪽)과 겹치는 넓이를 땅의 길이로 바꾼 것이다.
                float clear = cities.Min(c => Mathf.Max(Mathf.Abs((float)(p.X - c.X)) / (CameraRig.Farthest / 15), Mathf.Abs((float)(p.Z - c.Z) + CameraRig.Farthest / 80) / (CameraRig.Farthest / 44)));
                return Mathf.Min(_inside[i], 200) - 400 * Mathf.Clamp01(1 - clear) - .16f * (float)p.DistanceTo(new WorldPoint(x, z));
            }
            Vector3 best = _land.Place(At(mine.OrderByDescending(Room).First()));
            _hearts[faction] = (held, best);
            return best;
        }
    }
}
